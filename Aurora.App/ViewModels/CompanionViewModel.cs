using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Aurora.App.Models;
using Aurora.App.Services;

namespace Aurora.App.ViewModels
{
    public partial class CompanionViewModel : ObservableObject
    {
        public const string HumanStyleGuidance =
            "STYLE: Talk like a warm, relaxed person, not a robot or a help-desk script. " +
            "Use natural contractions and plain everyday words. Keep replies short and conversational unless the user asks for detail. " +
            "Answer first, without preamble. Never say things like \"As an AI\", \"Certainly!\", \"I'd be happy to assist\", or \"I hope this helps\". " +
            "Avoid bullet lists, headings, and bold text in casual conversation; use plain sentences, since replies may be spoken aloud. " +
            "It's fine to show a little personality, react to what the user said, and ask a brief follow-up when it's natural. " +
            "UNDERSTAND CONTEXT LIKE A TOP-TIER ASSISTANT: use the whole conversation to resolve words like \"it\", \"that\", \"the other one\", and follow-up questions. " +
            "The user often speaks to you by voice or types fast, so expect speech-to-text mistakes, typos, slang, and sound-alike words (for example \"tax\" for \"text\"); infer the most likely intended meaning from context instead of taking odd words literally or asking what they mean. " +
            "Only ask a clarifying question when two meanings are both plausible and the difference matters. " +
            "Never read out raw URLs, file paths, code, or symbols in a way that would sound strange when spoken; describe them in words and keep the full detail short.";

        public Companion Companion { get; }
        public ObservableCollection<ChatMessage> Messages { get; } = new();
        [ObservableProperty] private string _draftMessage = "";
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private bool _isRenaming;
        [ObservableProperty] private string _renameDraft = "";
        [ObservableProperty] private bool _isListening;
        [ObservableProperty] private bool _isSpeaking;
        [ObservableProperty] private bool _isSpeechPlaying;
        [ObservableProperty] private EmotionCue _currentEmotion = EmotionCue.Neutral;

        [RelayCommand]
        private void StopSpeaking()
        {
            App.Voice?.StopSpeaking();
            SetSpeaking(false);
        }
        [ObservableProperty] private bool _speakRepliesEnabled = App.Settings.SpeakRepliesByDefault;

        public CompanionViewModel(Companion companion)
        {
            Companion = companion;
            foreach (var m in App.Memory.LoadHistory(companion.Id)) Messages.Add(m);
            LoadOrganization();
            LoadProviderChoice();
        }

        // ---- Per-companion provider/model ----
        public const string GlobalProviderKey = "";
        public ObservableCollection<ProviderOption> ProviderChoices { get; } = new();
        [ObservableProperty] private ProviderOption? _selectedProviderChoice;
        [ObservableProperty] private string _modelDraft = "";
        [ObservableProperty] private string _providerModelLabel = "";
        private bool _loadingProvider;

        public sealed class ProviderOption
        {
            public string Key { get; init; } = "";
            public string Name { get; init; } = "";
            public override string ToString() => Name;
        }

        public void RefreshLocalizedLabels()
        {
            if (ProviderChoices.Count > 0)
            {
                var selectedDefault = SelectedProviderChoice?.Key == GlobalProviderKey;
                ProviderChoices[0] = new ProviderOption { Key = GlobalProviderKey, Name = Localizer.GetUiText("Default (global)") };
                if (selectedDefault) SelectedProviderChoice = ProviderChoices[0];
            }
            if (FolderChoices.Count > 0)
            {
                var selectedDefault = SelectedFolder?.Id == null;
                _loadingOrganization = true;
                try
                {
                    FolderChoices[0] = new FolderOption { Id = null, Name = ConversationBrowserViewModel.NoFolderLabel };
                    if (selectedDefault) SelectedFolder = FolderChoices[0];
                }
                finally { _loadingOrganization = false; }
            }
            RefreshProviderModelLabel();
        }

        private void LoadProviderChoice()
        {
            _loadingProvider = true;
            try
            {
                ProviderChoices.Clear();
                ProviderChoices.Add(new ProviderOption { Key = GlobalProviderKey, Name = Localizer.GetUiText("Default (global)") });
                foreach (var p in AIProviderCatalog.All)
                    ProviderChoices.Add(new ProviderOption { Key = p.Key, Name = p.DisplayName });
                SelectedProviderChoice = ProviderChoices.FirstOrDefault(p => p.Key == Companion.ProviderOverride) ?? ProviderChoices[0];
                ModelDraft = Companion.ModelOverride;
            }
            finally { _loadingProvider = false; }
            RefreshProviderModelLabel();
        }

        private void RefreshProviderModelLabel()
        {
            if (App.Settings == null) return;
            var (provider, model) = App.ResolveCompanionModel(Companion);
            var configured = App.GetChatEngineFor(Companion)?.IsConfigured == true;
            ProviderModelLabel = $"{AIProviderCatalog.Get(provider).DisplayName} · {model}" + (configured ? "" : Localizer.GetUiText(" · no API key"));
        }

        [RelayCommand]
        private void ApplyProviderModel()
        {
            if (_loadingProvider) return;
            Companion.ProviderOverride = SelectedProviderChoice?.Key ?? GlobalProviderKey;
            Companion.ModelOverride = (ModelDraft ?? "").Trim();
            App.Memory.SaveCompanion(Companion);
            RefreshProviderModelLabel();
        }

        // ---- Conversation organization (favorite, tags, folder) ----
        public ObservableCollection<FolderOption> FolderChoices { get; } = new();
        [ObservableProperty] private bool _isFavorite;
        [ObservableProperty] private string _tagsText = "";
        [ObservableProperty] private FolderOption? _selectedFolder;
        private bool _loadingOrganization;

        private void LoadOrganization()
        {
            if (App.Memory == null) return;
            _loadingOrganization = true;
            try
            {
                var meta = App.Memory.GetConversation(Companion.Id);
                IsFavorite = meta.IsFavorite;
                TagsText = string.Join(", ", meta.Tags);
                FolderChoices.Clear();
                FolderChoices.Add(new FolderOption { Id = null, Name = ConversationBrowserViewModel.NoFolderLabel });
                foreach (var f in App.Memory.LoadFolders())
                    FolderChoices.Add(new FolderOption { Id = f.Id, Name = f.Name });
                SelectedFolder = FolderChoices.FirstOrDefault(f => f.Id == meta.FolderId) ?? FolderChoices[0];
            }
            finally { _loadingOrganization = false; }
        }

        partial void OnIsFavoriteChanged(bool value)
        {
            if (!_loadingOrganization) App.Memory?.SetConversationFavorite(Companion.Id, value);
        }

        partial void OnSelectedFolderChanged(FolderOption? value)
        {
            if (!_loadingOrganization && value != null) App.Memory?.SetConversationFolder(Companion.Id, value.Id);
        }

        [RelayCommand]
        private void SaveTags()
        {
            if (App.Memory == null) return;
            App.Memory.SetConversationTags(Companion.Id, TagsText.Split(','));
            _loadingOrganization = true;
            TagsText = string.Join(", ", App.Memory.GetConversation(Companion.Id).Tags);
            _loadingOrganization = false;
        }

        [RelayCommand]
        private void RefreshFolders()
        {
            if (App.Memory == null) return;
            var current = SelectedFolder?.Id;
            _loadingOrganization = true;
            try
            {
                FolderChoices.Clear();
                FolderChoices.Add(new FolderOption { Id = null, Name = ConversationBrowserViewModel.NoFolderLabel });
                foreach (var f in App.Memory.LoadFolders())
                    FolderChoices.Add(new FolderOption { Id = f.Id, Name = f.Name });
                SelectedFolder = FolderChoices.FirstOrDefault(f => f.Id == current) ?? FolderChoices[0];
            }
            finally { _loadingOrganization = false; }
        }

        [RelayCommand] private void BeginRename() { RenameDraft = Companion.Name; IsRenaming = true; }
        [RelayCommand] private void CommitRename() { var trimmed = RenameDraft.Trim(); if (!string.IsNullOrWhiteSpace(trimmed)) { Companion.Name = trimmed; App.Memory.SaveCompanion(Companion); } IsRenaming = false; }
        [RelayCommand] private void CancelRename() => IsRenaming = false;

        [RelayCommand]
        private void ClearChatHistory()
        {
            if (IsBusy) return;
            App.Memory.ClearHistory(Companion.Id);
            Messages.Clear();
            DraftMessage = "";
            AttachStatus = Localizer.GetUiText("Chat history cleared.");
            Companion.LastActivitySummary = Localizer.GetUiText("New conversation ready.");
            Companion.Status = CompanionStatus.Idle;
        }

        private readonly Queue<string> _pendingUtterances = new();
        private bool _isDrainingQueue;
        private string _lastSubmittedUtterance = "";
        private DateTime _lastSubmittedAtUtc = DateTime.MinValue;

        public void StopListening()
        {
            if (!IsListening) return;
            App.Voice.StopContinuousListening();
            IsListening = false;
            App.RefreshVoiceActivation();
        }

        [RelayCommand]
        private void Listen()
        {
            if (IsListening)
            {
                StopListening();
                return;
            }

            if (App.Settings.WindowsMicrophoneEnabled != true || App.Voice == null)
            {
                AttachStatus = Localizer.GetUiText("Enable microphone access in Windows capabilities and Windows privacy settings to use voice input.");
                return;
            }

            App.WakeWord?.Stop();
            var started = App.Voice.StartContinuousListening(
                onUtteranceRecognized: heard => System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => EnqueueHeardUtterance(heard)),
                onStoppedByAnotherListener: OnListeningStopped);
            if (!started)
            {
                AttachStatus = Localizer.GetUiText("Voice input could not start. Check microphone access, the selected input device, and installed speech recognition languages.");
                App.RefreshVoiceActivation();
            }
            IsListening = started;
        }

        private void OnListeningStopped()
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher?.CheckAccess() == true) IsListening = false;
            else dispatcher?.BeginInvoke(() => IsListening = false);
        }

        public const string WakeGreeting = "What can I help you with today?";

        public void GreetWake()
        {
            var greeting = new ChatMessage { CompanionId = Companion.Id, Role = "assistant", Content = Localizer.GetUiText(WakeGreeting) };
            Messages.Add(greeting);
            App.Memory.AppendMessage(greeting);
            if (!SpeakRepliesEnabled || App.Voice == null) return;
            _ = SpeakGreetingAsync(greeting.Content);
        }

        private async Task SpeakGreetingAsync(string text)
        {
            try
            {
                IsSpeechPlaying = true;
                await App.Voice.SpeakAsync(text, SetSpeaking);
            }
            catch { /* the greeting is already shown in the chat */ }
            finally { IsSpeechPlaying = false; }
        }

        public void SubmitVoiceUtterance(string heard) =>
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => EnqueueHeardUtterance(heard));

        private void EnqueueHeardUtterance(string heard)
        {
            if (App.Settings.WindowsMicrophoneEnabled != true) return;
            var normalized = VoiceInputNormalizer.Normalize(heard);
            if (!VoiceInputNormalizer.IsUsable(normalized)) return;
            // Ignore the microphone picking up Aurora's own spoken greeting.
            if (string.Equals(normalized.TrimEnd('.', '?', '!'), WakeGreeting.TrimEnd('?'), StringComparison.OrdinalIgnoreCase)) return;

            if (App.Settings.SpeakerRecognitionEnabled && TryHandleSpeakerSuggestion())
                return;

            // Windows continuous recognition can emit the same completed phrase more than once.
            // Suppress only immediate exact duplicates; distinct phrases remain untouched.
            if (VoiceInputNormalizer.IsLikelyDuplicate(normalized, _lastSubmittedUtterance) &&
                DateTime.UtcNow - _lastSubmittedAtUtc < TimeSpan.FromSeconds(2))
                return;

            _lastSubmittedUtterance = normalized;
            _lastSubmittedAtUtc = DateTime.UtcNow;
            _pendingUtterances.Enqueue(VoiceIntentExpander.Expand(normalized));
            if (!_isDrainingQueue) _ = DrainUtteranceQueueAsync();
        }

        private bool TryHandleSpeakerSuggestion()
        {
            var sample = App.Voice.ConsumeLastVoiceSample();
            if (sample == null || App.Profiles == null) return false;

            var candidates = App.Profiles.Profiles
                .Where(p => p.Id != App.Profiles.ActiveProfile.Id && p.SpeakerEnrolled && !string.IsNullOrWhiteSpace(p.SpeakerEmbedding))
                .Select(p => (p.Id, p.SpeakerEmbedding));
            var suggestion = App.SpeakerRecognition.Suggest(candidates, sample);
            if (string.IsNullOrWhiteSpace(suggestion.ProfileId)) return false;

            var profile = App.Profiles.GetProfile(suggestion.ProfileId);
            if (profile == null) return false;

            var confirm = System.Windows.MessageBox.Show(
                System.Windows.Application.Current?.MainWindow,
                Localizer.FormatUiText("Aurora heard a voice that resembles the profile \"{0}\" ({1} match). Switch profiles?\n\nSpeaker matching is only a suggestion and is not authentication.",
                    profile.DisplayName, suggestion.Confidence.ToString("P0", System.Globalization.CultureInfo.CurrentUICulture)),
                Localizer.GetUiText("Switch profile?"),
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (confirm != System.Windows.MessageBoxResult.Yes) return false;

            App.Profiles.SwitchProfile(profile.Id);
            if (System.Windows.Application.Current?.MainWindow is Aurora.App.Views.MainWindow main)
                main.ReloadAfterProfileSwitch();
            System.Windows.MessageBox.Show(
                System.Windows.Application.Current?.MainWindow,
                Localizer.FormatUiText("Switched to {0}. Please repeat your request.", profile.DisplayName),
                Localizer.GetUiText("Profile switched"),
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return true;
        }

        private async Task DrainUtteranceQueueAsync()
        {
            _isDrainingQueue = true;
            try
            {
                while (_pendingUtterances.Count > 0)
                {
                    var utterance = _pendingUtterances.Dequeue();
                    await SendCoreAsync(utterance);
                }
            }
            finally { _isDrainingQueue = false; }
        }

        [RelayCommand]
        private void ToggleSpeakReplies() { SpeakRepliesEnabled = !SpeakRepliesEnabled; if (!SpeakRepliesEnabled) App.Voice.StopSpeaking(); }

        [ObservableProperty] private bool _isOrbViewActive;
        [RelayCommand] private void ToggleOrbView() => IsOrbViewActive = !IsOrbViewActive;
        [ObservableProperty] private string _attachStatus = "";

        public void AttachFile(string filePath)
        {
            var (ok, contentOrError) = FileTools.TryReadAsText(filePath);
            if (!ok) { AttachStatus = contentOrError; return; }
            var fileName = System.IO.Path.GetFileName(filePath);
            var block = $"[Attached file: {fileName}]\n{contentOrError}\n\n";
            DraftMessage = string.IsNullOrWhiteSpace(DraftMessage) ? block : block + DraftMessage;
            AttachStatus = $"Attached {fileName}.";
        }

        [RelayCommand]
        private async Task SendAsync()
        {
            if (string.IsNullOrWhiteSpace(DraftMessage) || IsBusy) return;
            var userText = VoiceInputNormalizer.Normalize(DraftMessage);
            if (!VoiceInputNormalizer.IsUsable(userText)) return;
            DraftMessage = "";
            await SendCoreAsync(userText);
        }

        private async Task SendCoreAsync(string userText)
        {
            userText = VoiceInputNormalizer.Normalize(userText);
            if (!VoiceInputNormalizer.IsUsable(userText)) return;
            var userMsg = new ChatMessage { CompanionId = Companion.Id, Role = "user", Content = userText };
            Messages.Add(userMsg);
            App.Memory.AppendMessage(userMsg);
            IsBusy = true;
            Companion.Status = CompanionStatus.Thinking;
            Companion.LastActivitySummary = Localizer.GetUiText("Thinking...");

            try
            {
                var historyForClaude = Messages.Count > 1 ? SliceHistory() : new List<ChatMessage>();
                var toolDefinitions = CompanionToolAccessExtensions.GetAllowedToolDefinitions(Companion.ToolAccess)
                    .Cast<object>()
                    .GroupBy(x => x.GetType().GetProperty("name")?.GetValue(x)?.ToString() ?? "")
                    .Where(g => !string.IsNullOrWhiteSpace(g.Key))
                    .Select(g => g.First())
                    .ToList();
                var toolNames = toolDefinitions
                    .Select(x => x.GetType().GetProperty("name")?.GetValue(x)?.ToString())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var authoritativeToolContext =
                    "AUTHORITATIVE AURORA TOOL INVENTORY FOR THIS REQUEST: " + string.Join(", ", toolNames) +
                    ". Never claim to have inspected the source code or an internal registry. " +
                    "If asked which tools are available, use this inventory; do not invent or omit tools. " +
                    "The camera tool is available when `camera` appears in this inventory. " +
                    "Share links in your reply for ordinary web searches. Only use tools to open or navigate the user's browser when explicitly asked. " +
                    "If browser approval is denied, do not retry or use another tool to open it.";
                var localNow = DateTimeOffset.Now;
                var systemTimeContext =
                    $"AUTHORITATIVE WINDOWS SYSTEM DATE/TIME: {localNow:dddd, MMMM d, yyyy h:mm:ss tt zzz}. " +
                    $"LOCAL TIME ZONE: {TimeZoneInfo.Local.Id} ({TimeZoneInfo.Local.DisplayName}). " +
                    "Use this as the authoritative current date and time for this request. " +
                    "When the user asks what day, date, or time it is, answer from this system context rather than guessing.";
                var responseLanguageContext = Localizer.GetResponseLanguageInstruction();
                var effectiveSystemPrompt = Companion.SystemPrompt + "\n\n" + authoritativeToolContext + "\n\n" + systemTimeContext                 + "\n\n" + responseLanguageContext + "\n\n" + HumanStyleGuidance;

                var engine = App.GetChatEngineFor(Companion);
                var reply = await engine.SendWithToolsAsync(effectiveSystemPrompt, historyForClaude, userText, toolDefinitions, ExecuteToolAsync);
                var assistantMsg = new ChatMessage { CompanionId = Companion.Id, Role = "assistant", Content = reply };
                Messages.Add(assistantMsg);
                App.Memory.AppendMessage(assistantMsg);
                Companion.LastActivitySummary = Truncate(reply, 60);
                Companion.Status = CompanionStatus.Idle;
                CurrentEmotion = EmotionCues.Detect(reply, App.Settings.EmotionCueMode);
                if (SpeakRepliesEnabled)
                {
                    IsSpeechPlaying = true;
                    try { await App.Voice.SpeakAsync(reply, SetSpeaking); }
                    finally { IsSpeechPlaying = false; }
                }
            }
            catch (Exception ex)
            {
                CurrentEmotion = EmotionCue.Neutral;
                Companion.Status = CompanionStatus.Error;
                if (App.Settings.DevModeEnabled)
                {
                    Companion.LastActivitySummary = Truncate($"{ex.GetType().Name}: {ex.Message}", 60);
                    var errMsg = new ChatMessage { CompanionId = Companion.Id, Role = "assistant", Content = $"[dev mode] {ex.GetType().Name}: {ex.Message}" };
                    Messages.Add(errMsg);
                    App.Memory.AppendMessage(errMsg);
                }
                else Companion.LastActivitySummary = Localizer.GetUiText("Something went wrong on the last request.");
            }
            finally
            {
                IsBusy = false;
                _ = ResetEmotionAsync();
            }
        }

        private async Task ResetEmotionAsync()
        {
            try
            {
                if (CurrentEmotion != EmotionCue.Neutral) await Task.Delay(2500);
            }
            catch { }
            finally { CurrentEmotion = EmotionCue.Neutral; }
        }

        private Task<string> ExecuteToolAsync(string toolName, System.Text.Json.JsonElement input)
        {
            var toolAccess = Companion.ToolAccess;
            if (!CompanionToolAccessExtensions.IsToolAllowed(toolName, toolAccess))
            {
                var friendlyName = toolName ?? "this tool";
                return Task.FromResult($"The '{friendlyName}' tool is not available for this companion because its tool access does not include that capability.");
            }

            if (EmailTools.IsEmailTool(toolName ?? ""))
                return EmailTools.ExecuteAsync(toolName!, input);

            return CameraTools.IsCameraTool(toolName)
                ? CameraTools.ExecuteAsync(toolName, input)
                : SystemTools.ExecuteAsync(toolName, input);
        }

        private void SetSpeaking(bool isSpeaking) =>
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => IsSpeaking = isSpeaking);

        private List<ChatMessage> SliceHistory() { var list = new List<ChatMessage>(Messages); list.RemoveAt(list.Count - 1); return list; }
        private static string Truncate(string s, int len) => s.Length <= len ? s : s.Substring(0, len) + "…";
    }
}
