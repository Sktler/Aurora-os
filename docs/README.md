# Aurora code map

Use this guide to find the implementation and tests for the task. Start with the [repository instructions](../AGENTS.md). Use the [Windows verification guide](verification.md) to choose a check.

| Task | Where to start | What to trace |
| --- | --- | --- |
| Startup, setup, or settings | [App.xaml.cs](../Aurora.App/App.xaml.cs), [SetupWindow](../Aurora.App/Views/SetupWindow.xaml.cs), [AppSettings](../Aurora.App/Services/AppSettings.cs) | Startup detects the first run, initializes profiles, opens the welcome and setup flow, and constructs services. First-run setup passes `restartOnSave: false`. Trace a changed setting through its editor, save path, and active client. |
| Chat, providers, and tools | [CompanionViewModel](../Aurora.App/ViewModels/CompanionViewModel.cs), [AIProviderCatalog](../Aurora.App/Services/AIProviderCatalog.cs), [provider settings](../Aurora.App/ViewModels/ProviderSettingsViewModel.cs) | Follow a send through `App.GetChatEngineFor`, the selected [IChatEngine](../Aurora.App/Services/IChatEngine.cs) client, and the tool callback. Check global and companion overrides, local-only mode, lockdown, and the budget wrapper when changing routing. |
| Profiles, settings, or history | [ProfileManager](../Aurora.App/Services/ProfileManager.cs), [AppSettings](../Aurora.App/Services/AppSettings.cs), [MemoryStore](../Aurora.App/Services/MemoryStore.cs) | The default config directory is `%AppData%\Aurora`. Settings and profile snapshots use JSON. Provider credentials use Windows Credential Vault. SQLite uses the configured database path and filters conversation history by active profile and companion. Exercise profile switching and reopening. |
| Windows actions, files, or integrations | [CompanionViewModel](../Aurora.App/ViewModels/CompanionViewModel.cs), [FileTools](../Aurora.App/Services/FileTools.cs), [ActionApprovalCenter](../Aurora.App/Services/ActionApprovalCenter.cs), [service clients](../Aurora.App/Services/) | Follow the tool from its definition through dispatch, permission checks, approval, and the service call. Check grant revocation and actual connection results. For Google, distinguish OAuth sign-in from an implemented Gmail or Drive operation. |
| WPF windows, settings navigation, or resources | [Views](../Aurora.App/Views/), [view models](../Aurora.App/ViewModels/), [shared resources](../Aurora.App/App.xaml) | Follow the control's binding or event handler to its view model. Settings embeds shared views, including the provider editor and Tools. Check other windows that consume the same control or resource. |
| Speech input or playback | [WakeWordService](../Aurora.App/Services/WakeWordService.cs), [VoiceService](../Aurora.App/Services/VoiceService.cs), [speech probe](../tests/WhisperDictationProbe/README.md) | Trace wake recognition, command dictation, and reply playback separately. Production recognition uses Windows speech. Playback can send reply text to the selected cloud speech provider or use a local Windows voice. The standalone Whisper probe has its own verification procedure. |

## Phone connections

For the phone browser page, start with [PhoneLinkService](../Aurora.App/Services/PhoneLinkService.cs), [PhoneLinkPage](../Aurora.App/Services/PhoneLinkPage.cs), and the [Tools controls](../Aurora.App/Views/CapabilitiesView.xaml.cs). App startup attempts to start the LAN listener before first-run setup. Tools shows the address, QR code, and PIN, and provides controls to stop the listener and disconnect paired phones. Check both startup and Tools when changing its lifecycle. [Phone Link tests](../tests/AuroraUpdater.Tests/PhoneLinkServiceTests.cs)

For signed peer pairing, trusted device identity, and encrypted envelopes, use the [Windows–Android connector contract](android-connector-protocol.md) and its [security tests](../tests/AuroraUpdater.Tests/AuroraConnectorSecurityTests.cs).

## Finding tests and evidence

Search the [main test project](../tests/AuroraUpdater.Tests/) for the service name, view model, or feature. For example, provider changes have separate coverage for the catalog, settings editor, and companion overrides. The [0.1.0 demo record](demo-0.1.0-checklist.md) contains dated Windows and device observations. Use the owning issue for current acceptance work.
