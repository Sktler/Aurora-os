using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Aurora.App.Models;

namespace Aurora.App.Services
{
    /// <summary>
    /// Opt-in Wi-Fi link for a phone. Serves a small chat web page on the local network.
    /// A phone pairs by scanning a QR code or typing a PIN; chat only, no tools or computer control.
    /// </summary>
    public sealed class PhoneLinkService : IDisposable
    {
        public const int DefaultPort = 5151;
        private const int MaxFailures = 5;
        private static readonly TimeSpan PinLifetime = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);
        private const int MaxBodyBytes = 16 * 1024;

        private readonly Func<string, IReadOnlyList<ChatMessage>, Task<string>> _chat;
        private readonly ConcurrentDictionary<string, List<ChatMessage>> _sessions = new();
        private readonly object _pinLock = new();
        private TcpListener? _listener;
        private CancellationTokenSource? _cts;
        private string _pin = "";
        private DateTimeOffset _pinExpires;
        private int _failures;
        private DateTimeOffset _lockedUntil;

        public PhoneLinkService(Func<string, IReadOnlyList<ChatMessage>, Task<string>> chat) => _chat = chat;

        public bool IsRunning => _listener != null;
        public int Port { get; private set; }
        public event EventHandler? PairedDevicesChanged;
        public int PairedDeviceCount => _sessions.Count;

        private static string AutoStartFlagPath => Path.Combine(AppSettings.ConfigDir, "phone-link.disabled");

        /// <summary>On by default; only an explicit opt-out file disables it (profile switching rewrites settings.json).</summary>
        public static bool AutoStartEnabled
        {
            get { try { return !File.Exists(AutoStartFlagPath); } catch { return true; } }
            set
            {
                try
                {
                    Directory.CreateDirectory(AppSettings.ConfigDir);
                    if (!value) File.WriteAllText(AutoStartFlagPath, "1");
                    else if (File.Exists(AutoStartFlagPath)) File.Delete(AutoStartFlagPath);
                }
                catch { }
            }
        }

        private sealed class PhoneState { public DateTimeOffset LastSeen; public bool Listening; public string Mode = "idle"; }
        private readonly ConcurrentDictionary<string, PhoneState> _states = new();
        private (int Online, int Listening) _lastActivity;
        private System.Security.Cryptography.X509Certificates.X509Certificate2? _cert;

        /// <summary>Phones that checked in within the last 10 seconds.</summary>
        public int OnlinePhoneCount => _states.Values.Count(s => DateTimeOffset.UtcNow - s.LastSeen < TimeSpan.FromSeconds(10));
        public int ListeningPhoneCount => _states.Values.Count(s => s.Listening && DateTimeOffset.UtcNow - s.LastSeen < TimeSpan.FromSeconds(10));

        private void NotifyActivityIfChanged()
        {
            var now = (OnlinePhoneCount, ListeningPhoneCount);
            if (now == _lastActivity) return;
            _lastActivity = now;
            PairedDevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task ActivityLoopAsync(CancellationToken ct)
        {
            try { while (!ct.IsCancellationRequested) { await Task.Delay(3000, ct); NotifyActivityIfChanged(); } }
            catch { }
        }

        private System.Security.Cryptography.X509Certificates.X509Certificate2 LoadOrCreateCert()
        {
            const string pw = "aurora-phone-link";
            var path = Path.Combine(AppSettings.ConfigDir, "phone-link.pfx");
            try
            {
                if (File.Exists(path))
                {
                    var existing = new System.Security.Cryptography.X509Certificates.X509Certificate2(path, pw,
                        System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.Exportable);
                    if (existing.NotAfter > DateTime.Now.AddDays(14)) return existing;
                }
            }
            catch { }
            using var rsa = RSA.Create(2048);
            var req = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=Aurora Phone Link", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var san = new System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder();
            san.AddDnsName("localhost");
            foreach (var ip in GetLanAddresses()) san.AddIpAddress(IPAddress.Parse(ip));
            req.CertificateExtensions.Add(san.Build());
            using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
            var pfx = cert.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx, pw);
            try { Directory.CreateDirectory(AppSettings.ConfigDir); File.WriteAllBytes(path, pfx); } catch { }
            return new System.Security.Cryptography.X509Certificates.X509Certificate2(pfx, pw,
                System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.Exportable);
        }

        /// <summary>Supplies read-only PC status (provider, weather, etc.) for the phone's menu.</summary>
        public Func<Dictionary<string, string>>? StatusProvider { get; init; }
        public Func<Dictionary<string, string>?, Dictionary<string, string>>? SettingsHandler { get; init; }

        public static IReadOnlyList<string> GetLanAddresses() =>
            NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && !a.ToString().StartsWith("169.254."))
                .Select(a => a.ToString())
                .Distinct()
                .OrderBy(LanRank)
                .ToList();

        // Real LAN ranges first; Tailscale/CGNAT (100.64/10) and other virtual ranges last.
        private static int LanRank(string ip)
        {
            if (ip.StartsWith("192.168.") || ip.StartsWith("10.")) return 0;
            if (ip.StartsWith("172.") && int.TryParse(ip.Split('.')[1], out var b) && b >= 16 && b <= 31) return 1;
            if (ip.StartsWith("100.") && int.TryParse(ip.Split('.')[1], out var c) && c >= 64 && c <= 127) return 3;
            return 2;
        }

        public string CurrentPin
        {
            get
            {
                lock (_pinLock)
                {
                    if (DateTimeOffset.UtcNow >= _pinExpires) RotatePinLocked();
                    return _pin;
                }
            }
        }

        private static string KeyPath => Path.Combine(AppSettings.ConfigDir, "phone-link.key");
        private static string TokensPath => Path.Combine(AppSettings.ConfigDir, "phone-link.tokens");
        private string? _linkKey;

        /// <summary>Permanent secret embedded in the QR code; never expires, so an old QR keeps working.</summary>
        public string LinkKey
        {
            get
            {
                if (_linkKey != null) return _linkKey;
                try
                {
                    if (File.Exists(KeyPath)) _linkKey = File.ReadAllText(KeyPath).Trim();
                }
                catch { }
                if (string.IsNullOrEmpty(_linkKey) || _linkKey.Length < 32)
                {
                    _linkKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                    try { Directory.CreateDirectory(AppSettings.ConfigDir); File.WriteAllText(KeyPath, _linkKey); } catch { }
                }
                return _linkKey;
            }
        }

        private void SaveTokens()
        {
            try
            {
                Directory.CreateDirectory(AppSettings.ConfigDir);
                File.WriteAllLines(TokensPath, _sessions.Keys);
            }
            catch { }
        }

        private void LoadTokens()
        {
            try
            {
                if (!File.Exists(TokensPath)) return;
                foreach (var t in File.ReadAllLines(TokensPath))
                    if (t.Length >= 32) _sessions.TryAdd(t, new List<ChatMessage>());
            }
            catch { }
        }

        public string? PairingUrl(string host) =>
            IsRunning ? $"https://{host}:{Port}/#key={LinkKey}" : null;

        public void Start(int port = DefaultPort)
        {
            if (_listener != null) return;
            var listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            _listener = listener;
            Port = port;
            _cts = new CancellationTokenSource();
            try { _cert = LoadOrCreateCert(); } catch { _cert = null; }
            lock (_pinLock) RotatePinLocked();
            LoadTokens();
            _ = AcceptLoopAsync(listener, _cts.Token);
            _ = ActivityLoopAsync(_cts.Token);
        }

        public void Stop()
        {
            _cts?.Cancel();
            try { _listener?.Stop(); } catch { }
            _listener = null;
            _sessions.Clear();
            _states.Clear();
            lock (_pinLock) { _pin = ""; }
            PairedDevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        public void RevokeAll()
        {
            _sessions.Clear();
            SaveTokens();
            _linkKey = null;
            try { File.Delete(KeyPath); } catch { }
            PairedDevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose() => Stop();

        private void RotatePinLocked()
        {
            _pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            _pinExpires = DateTimeOffset.UtcNow + PinLifetime;
        }

        /// <summary>Returns a session token when the PIN matches, otherwise null. Wrong guesses are rate limited.</summary>
        public string? TryPair(string pin)
        {
            lock (_pinLock)
            {
                if (!IsRunning || DateTimeOffset.UtcNow < _lockedUntil) return null;
                if (DateTimeOffset.UtcNow >= _pinExpires) RotatePinLocked();
                var given = Encoding.UTF8.GetBytes((pin ?? "").Trim());
                var ok = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(_pin), given)
                    | CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(LinkKey), given);
                if (!ok)
                {
                    if (++_failures >= MaxFailures)
                    {
                        _failures = 0;
                        _lockedUntil = DateTimeOffset.UtcNow + LockoutDuration;
                        RotatePinLocked();
                    }
                    return null;
                }
                _failures = 0;
                RotatePinLocked();
            }
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _sessions[token] = new List<ChatMessage>();
            SaveTokens();
            _states[token] = new PhoneState { LastSeen = DateTimeOffset.UtcNow };
            PairedDevicesChanged?.Invoke(this, EventArgs.Empty);
            return token;
        }

        private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(ct); }
                catch { return; }
                _ = Task.Run(() => HandleAsync(client, ct), ct);
            }
        }

        private async Task HandleAsync(TcpClient client, CancellationToken ct)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = client.SendTimeout = 60000;
                    Stream stream = client.GetStream();
                    var peek = new byte[1];
                    var got = client.Client.Receive(peek, SocketFlags.Peek);
                    if (got == 1 && peek[0] == 0x16)
                    {
                        if (_cert == null) return;
                        var ssl = new System.Net.Security.SslStream(stream, false);
                        await ssl.AuthenticateAsServerAsync(_cert, false, System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13, false);
                        stream = ssl;
                    }
                    var secure = stream is System.Net.Security.SslStream;
                    var (method, path, headers, body) = await ReadRequestAsync(stream, ct);
                    if (!secure && _cert != null)
                    {
                        var hostHeader = headers.TryGetValue("Host", out var h) ? h : "localhost";
                        var host = hostHeader.Split(':')[0];
                        var redirect = $"HTTP/1.1 302 Found\r\nLocation: https://{host}:{Port}/\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(redirect), ct);
                        return;
                    }
                    var (status, contentType, payload) = await RouteAsync(method, path, headers, body);
                    var bytes = Encoding.UTF8.GetBytes(payload);
                    var head = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
                    await stream.WriteAsync(bytes, ct);
                }
                catch { }
            }
        }

        private static async Task<(string Method, string Path, Dictionary<string, string> Headers, string Body)> ReadRequestAsync(Stream stream, CancellationToken ct)
        {
            var buffer = new List<byte>();
            var one = new byte[1];
            while (buffer.Count < 8192)
            {
                if (await stream.ReadAsync(one, ct) == 0) throw new IOException();
                buffer.Add(one[0]);
                var n = buffer.Count;
                if (n >= 4 && buffer[n - 4] == '\r' && buffer[n - 3] == '\n' && buffer[n - 2] == '\r' && buffer[n - 1] == '\n') break;
            }
            var lines = Encoding.ASCII.GetString(buffer.ToArray()).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            var first = lines[0].Split(' ');
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines.Skip(1))
            {
                var i = line.IndexOf(':');
                if (i > 0) headers[line[..i].Trim()] = line[(i + 1)..].Trim();
            }
            var body = "";
            if (headers.TryGetValue("Content-Length", out var len) && int.TryParse(len, out var length) && length > 0)
            {
                if (length > MaxBodyBytes) throw new IOException("Body too large");
                var data = new byte[length];
                var read = 0;
                while (read < length)
                {
                    var r = await stream.ReadAsync(data.AsMemory(read), ct);
                    if (r == 0) throw new IOException();
                    read += r;
                }
                body = Encoding.UTF8.GetString(data);
            }
            return (first[0], first.Length > 1 ? first[1] : "/", headers, body);
        }

        private async Task<(string Status, string ContentType, string Body)> RouteAsync(string method, string path, Dictionary<string, string> headers, string body)
        {
            path = path.Split('?')[0];
            if (method == "GET" && path == "/") return ("200 OK", "text/html", PhoneLinkPage.Html);
            if (method == "GET" && path == "/jsqr.js")
            {
                using var js = typeof(PhoneLinkService).Assembly.GetManifestResourceStream("jsQR.js");
                if (js == null) return ("404 Not Found", "text/plain", "Not found");
                using var rd = new StreamReader(js);
                return ("200 OK", "application/javascript", await rd.ReadToEndAsync());
            }
            if (method != "POST") return ("404 Not Found", "text/plain", "Not found");

            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                if (path == "/pair")
                {
                    var pin = doc.RootElement.TryGetProperty("pin", out var p) ? p.GetString() : "";
                    var token = TryPair(pin ?? "");
                    return token == null
                        ? ("403 Forbidden", "application/json", "{\"error\":\"Wrong or expired PIN, or too many attempts. Try again in a minute.\"}")
                        : ("200 OK", "application/json", JsonSerializer.Serialize(new { token }));
                }
                if (path is "/history" or "/clear" or "/status" or "/unlink" or "/settings" or "/sync")
                {
                    var auth2 = headers.TryGetValue("Authorization", out var a2) ? a2 : "";
                    var tok = auth2.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth2[7..].Trim() : "";
                    if (!_sessions.TryGetValue(tok, out var hist))
                        return ("401 Unauthorized", "application/json", "{\"error\":\"Not paired.\"}");
                    switch (path)
                    {
                        case "/sync":
                        {
                            var st = _states.GetOrAdd(tok, _ => new PhoneState());
                            {
                                st.LastSeen = DateTimeOffset.UtcNow;
                                st.Listening = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("listening", out var l) && l.ValueKind == JsonValueKind.True;
                                st.Mode = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("mode", out var md) ? (md.GetString() ?? "idle") : "idle";
                                NotifyActivityIfChanged();
                            }
                            var sync = StatusProvider?.Invoke() ?? new Dictionary<string, string>();
                            sync["pairedPhones"] = PairedDeviceCount.ToString();
                            lock (hist) sync["messageCount"] = hist.Count.ToString();
                            return ("200 OK", "application/json", JsonSerializer.Serialize(sync));
                        }
                        case "/settings":
                            Dictionary<string, string>? changes = null;
                            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.EnumerateObject().Any())
                                changes = doc.RootElement.EnumerateObject().Where(x => x.Value.ValueKind == JsonValueKind.String).ToDictionary(x => x.Name, x => x.Value.GetString() ?? "");
                            return ("200 OK", "application/json", JsonSerializer.Serialize(SettingsHandler?.Invoke(changes) ?? new Dictionary<string, string>()));
                        case "/history":
                            lock (hist) return ("200 OK", "application/json", JsonSerializer.Serialize(new { messages = hist.Select(h => new { role = h.Role, content = h.Content }).ToList() }));
                        case "/clear":
                            lock (hist) hist.Clear();
                            return ("200 OK", "application/json", "{\"ok\":true}");
                        case "/unlink":
                            _sessions.TryRemove(tok, out _);
                            SaveTokens();
                            _states.TryRemove(tok, out _);
                            PairedDevicesChanged?.Invoke(this, EventArgs.Empty);
                            return ("200 OK", "application/json", "{\"ok\":true}");
                        default:
                            var info = StatusProvider?.Invoke() ?? new Dictionary<string, string>();
                            info["pairedPhones"] = PairedDeviceCount.ToString();
                            return ("200 OK", "application/json", JsonSerializer.Serialize(info));
                    }
                }
                if (path == "/chat")
                {
                    var auth = headers.TryGetValue("Authorization", out var a) ? a : "";
                    var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth[7..].Trim() : "";
                    if (!_sessions.TryGetValue(token, out var history))
                        return ("401 Unauthorized", "application/json", "{\"error\":\"Not paired.\"}");
                    var message = doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : "";
                    if (string.IsNullOrWhiteSpace(message)) return ("400 Bad Request", "application/json", "{\"error\":\"Empty message.\"}");
                    if (message.Length > 4000) message = message[..4000];
                    string reply;
                    List<ChatMessage> snapshot;
                    lock (history) snapshot = history.ToList();
                    reply = await _chat(message, snapshot);
                    lock (history)
                    {
                        history.Add(new ChatMessage { Role = "user", Content = message });
                        history.Add(new ChatMessage { Role = "assistant", Content = reply });
                        if (history.Count > 20) history.RemoveRange(0, history.Count - 20);
                    }
                    return ("200 OK", "application/json", JsonSerializer.Serialize(new { reply }));
                }
            }
            catch (JsonException) { return ("400 Bad Request", "application/json", "{\"error\":\"Bad request.\"}"); }
            catch (Exception ex) { return ("500 Internal Server Error", "application/json", JsonSerializer.Serialize(new { error = ex.Message })); }
            return ("404 Not Found", "text/plain", "Not found");
        }
    }

}
