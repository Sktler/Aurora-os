# Verifying Aurora changes

Run commands from the repository root on Windows. Use the SDK selected by [global.json](../global.json) and the Windows Desktop runtime for WPF. The [Windows workflow](../.github/workflows/windows-build.yml) owns the CI commands.

## Build and main tests

Restore the solution on a fresh checkout. It includes the app and the main test project.

```powershell
dotnet restore Aurora.sln
dotnet build Aurora.App/Aurora.App.csproj --configuration Release --no-restore
dotnet test --project tests/AuroraUpdater.Tests/AuroraUpdater.Tests.csproj --configuration Release --no-restore
```

The repository selects Microsoft.Testing.Platform. Pass the project with `--project`. The [test script](../scripts/test.ps1) defaults to Release and accepts test-runner filters. In a workspace sandbox, use its explicit sandbox mode after restore. Choose the full suite or a relevant class.

```powershell
.\scripts\test.ps1 -Sandbox -NoRestore
.\scripts\test.ps1 -Sandbox -NoRestore -TestArguments @('--filter-class', '*ProviderCatalogTests')
```

Sandbox mode builds the test project and launches the standalone runner, avoiding the named-pipe connection used by `dotnet test`. Results go to `artifacts/test-results/`. Package restore still requires cached packages or a reachable source.

## WPF checks

- **Menus, theme brushes, contrast, or shared templates.** Run the [menu rendering harness](../tests/MenuThemeChecks/README.md). Inspect the renders in `artifacts/menu-theme/after/` when changing appearance.

  ```powershell
  dotnet run --project tests/MenuThemeChecks/MenuThemeChecks.csproj --configuration Release -- .
  ```

- **Setup, Chat windows, or settings interactions.** Run the [demo window harness](../tests/DemoWindowChecks/Program.cs). It constructs windows with disposable state and exercises setup, chat, and password controls. For other affected views, open the view and check its bindings and constructor too.

  ```powershell
  dotnet run --project tests/DemoWindowChecks/DemoWindowChecks.csproj --configuration Release -- .
  ```

## Interactive Windows checks

For automated tests that write settings or credentials, use the [settings test scope](../tests/AuroraUpdater.Tests/AppSettingsTestScope.cs). For a manual app launch, [run-test-app.ps1](../scripts/run-test-app.ps1) redirects configuration files to `artifacts/test-env`. The Windows credential vault is scoped to the Windows account independently of that directory. Use a disposable Windows account or VM for first-run, credential, recovery, or reset testing.

| Change | Exercise on the affected path |
| --- | --- |
| Provider or profile settings | Save, reopen, switch profiles, and confirm the next request uses the intended model. Use disposable credentials for a live provider check. |
| Composer, themes, or layout | Try keyboard and pointer input, focus, theme and language changes, and window resize. Check display scaling and a second monitor when placement or hit areas change. |
| Voice | With a physical microphone, try the wake phrase alone, an inline request, and manual dictation. Check the transcript, selected input, playback, and behavior after revoking permission. Record separately whether the app activated and whether the words were correct. |
| Camera or location | Exercise both Aurora consent and Windows privacy settings. Verify denial, success, and revocation while the device or request is active. For camera changes, verify the first frame and device release on close. |
| Integration or external action | Exercise the real connection with an authorized test account, device, or local test server. Check failure and cancellation as well as success. |

Record the tested revision, environment, command or manual action, and result in the task's issue or PR. Identify any step that still needs hardware, credentials, or an interactive desktop. The [demo verification record](demo-0.1.0-checklist.md) gives examples of recording those limits.
