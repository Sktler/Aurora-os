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

        /// <summary>Supplies read-only PC status (provider, weather, etc.) for the phone's menu.</summary>
        public Func<Dictionary<string, string>>? StatusProvider { get; init; }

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

        public string? PairingUrl(string host) =>
            IsRunning ? $"http://{host}:{Port}/#pin={CurrentPin}" : null;

        public void Start(int port = DefaultPort)
        {
            if (_listener != null) return;
            var listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            _listener = listener;
            Port = port;
            _cts = new CancellationTokenSource();
            lock (_pinLock) RotatePinLocked();
            _ = AcceptLoopAsync(listener, _cts.Token);
        }

        public void Stop()
        {
            _cts?.Cancel();
            try { _listener?.Stop(); } catch { }
            _listener = null;
            _sessions.Clear();
            lock (_pinLock) { _pin = ""; }
            PairedDevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        public void RevokeAll()
        {
            _sessions.Clear();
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
                var ok = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(_pin), Encoding.UTF8.GetBytes(pin ?? ""));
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
                    var stream = client.GetStream();
                    var (method, path, headers, body) = await ReadRequestAsync(stream, ct);
                    var (status, contentType, payload) = await RouteAsync(method, path, headers, body);
                    var bytes = Encoding.UTF8.GetBytes(payload);
                    var head = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
                    await stream.WriteAsync(bytes, ct);
                }
                catch { }
            }
        }

        private static async Task<(string Method, string Path, Dictionary<string, string> Headers, string Body)> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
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
                if (path is "/history" or "/clear" or "/status" or "/unlink")
                {
                    var auth2 = headers.TryGetValue("Authorization", out var a2) ? a2 : "";
                    var tok = auth2.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth2[7..].Trim() : "";
                    if (!_sessions.TryGetValue(tok, out var hist))
                        return ("401 Unauthorized", "application/json", "{\"error\":\"Not paired.\"}");
                    switch (path)
                    {
                        case "/history":
                            lock (hist) return ("200 OK", "application/json", JsonSerializer.Serialize(new { messages = hist.Select(h => new { role = h.Role, content = h.Content }).ToList() }));
                        case "/clear":
                            lock (hist) hist.Clear();
                            return ("200 OK", "application/json", "{\"ok\":true}");
                        case "/unlink":
                            _sessions.TryRemove(tok, out _);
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

    internal static class PhoneLinkPage
    {
        public const string Html = """
<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Aurora</title>
<style>
:root{--fs:16px}
*{box-sizing:border-box}
body{margin:0;font-family:Segoe UI,system-ui,sans-serif;background:#0B0E14;color:#fff;display:flex;flex-direction:column;height:100dvh;font-size:var(--fs)}
header{display:flex;align-items:center;gap:10px;padding:10px 12px;background:#12161F}
header h1{flex:1;margin:0;font-size:1.15em}
.dot{width:10px;height:10px;border-radius:50%;background:#F0745C}.dot.ok{background:#6BE675}
.ib{background:#171C28;color:#fff;border:1px solid #2a3142;border-radius:10px;padding:8px 12px;font-size:1.1em}
#log{flex:1;overflow:auto;padding:12px}
.m{max-width:88%;margin:6px 0;padding:10px 12px;border-radius:14px;white-space:pre-wrap;line-height:1.4;overflow-wrap:anywhere}
.u{background:#4FD8E8;color:#0B0E14;margin-left:auto}.a{background:#171C28}
#chips{display:flex;gap:8px;overflow-x:auto;padding:6px 10px;background:#0B0E14}
.chip{flex:none;background:#171C28;color:#fff;border:1px solid #4FD8E8;border-radius:18px;padding:8px 14px;font-size:.9em}
form{display:flex;gap:8px;padding:10px;background:#12161F}
input[type=text],#pin{flex:1;min-width:0;font-size:16px;padding:12px;border-radius:10px;border:1px solid #4FD8E8;background:#171C28;color:#fff}
button{font-size:1em;padding:12px 16px;border-radius:10px;border:0;background:#4FD8E8;color:#0B0E14;font-weight:600}
button.ib,button.chip{font-weight:400}
#pair{padding:24px;text-align:center}#pair input{width:70%;text-align:center;letter-spacing:6px;font-size:24px}
#err{color:#F0745C;margin-top:10px}
#menu{position:fixed;inset:0;display:none;background:rgba(0,0,0,.6);z-index:5}
#panel{position:absolute;right:0;top:0;bottom:0;width:min(88%,360px);background:#12161F;padding:16px;overflow:auto}
#panel h2{margin:0 0 12px;font-size:1.1em}#panel h3{margin:18px 0 8px;font-size:.85em;color:#4FD8E8;text-transform:uppercase;letter-spacing:1px}
.row{display:flex;justify-content:space-between;align-items:center;padding:10px 0;border-bottom:1px solid #222a3a}
.row button{padding:8px 12px}.wide{width:100%;margin-top:8px;background:#171C28;color:#fff;border:1px solid #2a3142}
.danger{color:#F0745C!important}
.hist{font-size:.85em;color:#b8c0d0;padding:6px 0;border-bottom:1px solid #222a3a;white-space:pre-wrap}
</style></head><body>
<header><span class="dot" id="dot"></span><h1>Aurora</h1><button class="ib" id="mb" style="display:none" aria-label="Menu">☰ Menu</button></header>
<div id="pair"><p>Enter the 6-digit PIN shown on your PC.</p>
<input id="pin" inputmode="numeric" maxlength="6" autocomplete="off"><br><br><button id="go">Connect</button><div id="err"></div></div>
<div id="chat" style="display:none;flex:1;flex-direction:column;min-height:0"><div id="log"></div>
<div id="chips"><button class="chip">What's the weather?</button><button class="chip">What time is it?</button><button class="chip">Tell me a joke</button><button class="chip">Summarize my day</button><button class="chip">Help</button></div>
<form id="f"><button type="button" class="ib" id="mic" aria-label="Speak">🎤</button><input type="text" id="t" placeholder="Message Aurora" autocomplete="off"><button>Send</button></form></div>
<div id="menu"><div id="panel">
<div class="row"><h2>Menu</h2><button class="ib" id="cm">✕ Close</button></div>
<h3>PC status</h3><div id="st">Loading…</div>
<h3>Chat history</h3><div id="hist"></div>
<h3>Settings</h3>
<div class="row"><span>Text size</span><span><button class="ib" id="fm">A−</button> <button class="ib" id="fp">A+</button></span></div>
<div class="row"><span>Read replies aloud</span><button class="ib" id="tts">Off</button></div>
<h3>Actions</h3>
<button class="wide" id="clr">🗑 Clear chat</button>
<button class="wide danger" id="unl">⛔ Unlink this phone</button>
</div></div>
<script>
let token=sessionStorage.getItem('t');
const $=id=>document.getElementById(id);
const P=(p,b)=>fetch(p,{method:'POST',headers:{Authorization:'Bearer '+token},body:JSON.stringify(b||{})});
let fs=+(localStorage.getItem('fs')||16),tts=localStorage.getItem('tts')==='1';
function applySettings(){document.documentElement.style.setProperty('--fs',fs+'px');$('tts').textContent=tts?'On':'Off';localStorage.setItem('fs',fs);localStorage.setItem('tts',tts?'1':'0')}
applySettings();
function add(c,t){const d=document.createElement('div');d.className='m '+c;d.textContent=t;$('log').appendChild(d);$('log').scrollTop=1e9;return d}
function speak(t){if(tts&&window.speechSynthesis){speechSynthesis.cancel();speechSynthesis.speak(new SpeechSynthesisUtterance(t))}}
async function loadHistory(){
  try{const r=await P('/history');if(r.status==401)return unpair();const j=await r.json();
  $('log').innerHTML='';(j.messages||[]).forEach(m=>add(m.role==='user'?'u':'a',m.content));
  if(!(j.messages||[]).length)add('a','Connected. Ask me anything.');
  const h=$('hist');h.innerHTML='';(j.messages||[]).filter(m=>m.role==='user').slice(-10).reverse().forEach(m=>{const d=document.createElement('div');d.className='hist';d.textContent=m.content;h.appendChild(d)});
  if(!h.children.length)h.textContent='No messages yet.'}catch{}
}
async function loadStatus(){
  try{const r=await P('/status');const j=await r.json();
  $('dot').className='dot'+(j.aiReady==='true'?' ok':'');
  $('st').innerHTML='';
  [['AI provider',j.provider],['AI ready',j.aiReady==='true'?'Yes':'No — set a key on the PC'],['Weather',j.weather||'Auto'],['Wake word',j.wakeWord],['Local-only',j.localOnly==='true'?'On':'Off'],['Linked phones',j.pairedPhones]].forEach(([k,v])=>{const d=document.createElement('div');d.className='row';d.innerHTML='<span></span><b></b>';d.children[0].textContent=k;d.children[1].textContent=v;$('st').appendChild(d)})}catch{$('st').textContent='PC not reachable.'}
}
function unpair(){sessionStorage.removeItem('t');token=null;location.reload()}
function show(){ $('pair').style.display='none'; $('chat').style.display='flex'; $('mb').style.display='inline-block'; loadHistory(); loadStatus() }
async function pair(pin){
  const r=await fetch('/pair',{method:'POST',body:JSON.stringify({pin})});
  const j=await r.json();
  if(!r.ok){$('err').textContent=j.error||'Could not connect.';return}
  token=j.token;sessionStorage.setItem('t',token);history.replaceState(null,'',location.pathname);show();
}
async function send(t){
  if(!t)return;add('u',t);const w=add('a','…');
  try{const r=await P('/chat',{message:t});
  const j=await r.json();w.textContent=j.reply||j.error||'No reply.';if(r.status==401)return unpair();speak(w.textContent)}
  catch{w.textContent='Lost connection to your PC.'}
}
$('go').onclick=()=>pair($('pin').value.trim());
$('f').onsubmit=e=>{e.preventDefault();const t=$('t').value.trim();$('t').value='';send(t)};
document.querySelectorAll('.chip').forEach(c=>c.onclick=()=>send(c.textContent));
$('mb').onclick=()=>{$('menu').style.display='block';loadStatus();loadHistory()};
$('cm').onclick=()=>$('menu').style.display='none';
$('menu').onclick=e=>{if(e.target===$('menu'))$('menu').style.display='none'};
$('fm').onclick=()=>{fs=Math.max(12,fs-2);applySettings()};
$('fp').onclick=()=>{fs=Math.min(28,fs+2);applySettings()};
$('tts').onclick=()=>{tts=!tts;applySettings();if(tts)speak('Reading replies aloud.')};
$('clr').onclick=async()=>{if(confirm('Clear this chat?')){await P('/clear');$('menu').style.display='none';loadHistory()}};
$('unl').onclick=async()=>{if(confirm('Unlink this phone?')){await P('/unlink');unpair()}};
const SR=window.SpeechRecognition||window.webkitSpeechRecognition;
if(!SR)$('mic').style.display='none';else $('mic').onclick=()=>{const r=new SR();r.lang=navigator.language||'en-US';r.onresult=e=>send(e.results[0][0].transcript);r.onerror=()=>add('a','Voice input needs a secure (HTTPS) page on some phones. Type instead.');r.start()};
const m=location.hash.match(/pin=(\d{6})/);
if(token)show();else if(m)pair(m[1]);
</script></body></html>
""";
    }
}
