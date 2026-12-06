# Working on Aurora

Aurora is a Windows desktop companion app built with C# and WPF. Start from the issue or the requested behavior, then check the implementation and its tests on the branch you are changing.

## Pick up the work

- For issue work, use the authenticated GitHub CLI. Read the issue, its discussion, and relevant PRs before editing. Use the [Aurora board](https://github.com/users/Sktler/projects/2) and [milestones](https://github.com/Sktler/Aurora-os/milestones) when selecting or prioritizing work. A direct request can proceed on its own.
- Issues own scope, acceptance criteria, dependencies, and remaining work. The checkout and its tests establish what is implemented at a given revision. If they disagree, identify the difference before treating the issue as complete.
- A sandbox network failure can look like invalid GitHub credentials. Verify connectivity through the normal approval path before asking for a new login. For a failed board update, check the `project` scope and board write access.
- Use the [code map](docs/README.md) to find the owner and relevant tests. Search call sites and bindings before changing a shared setting, model, constructor, or interface. Keep changes focused and preserve unrelated behavior.

## Project rules

- Keep Windows/WPF, MVVM boundaries, and the existing package and project configuration unless the task calls for a change. Keep network and device work off the UI thread. When changing XAML, check bindings, constructor dependencies, localization, theme resources, and keyboard interaction on the affected surface.
- Preserve `IChatEngine`, per-companion provider/model selection, editable model names, and actionable provider errors. Gemini translates Aurora tool definitions and conversation roles for its REST API. Check the selected client's capabilities before adding a tool or retrying a request that can have side effects.
- Wire settings through the view, view model, persistence, and runtime service. For external integrations, report success only after the real operation succeeds. Handle missing configuration and unavailable devices without breaking startup or core chat.
- Keep local file access scoped to the granted folder or explicitly selected file. Preserve individual Windows capability controls, per-companion tool access, approval, and audit behavior when adding actions that write, send, execute, or control devices.
- Scope conversation reads and writes by profile and companion. Preserve user-renamed companions and existing data across upgrades. Use the existing credential stores for secrets. Keep credentials, recovery codes, and personal settings out of source and test artifacts.
- Tests that write settings or credentials belong in the serialized `App.Settings` collection. Create a fresh `AppSettingsTestScope` in each such test. Use synthetic credentials and isolated storage.

## Verify and hand off

Run the relevant tests and build the affected project for a code change. Use a Release app build for app behavior changes. The [verification guide](docs/verification.md) gives the exact commands for normal and sandbox tests, both WPF harnesses, and interactive checks. Inspect the diff and report what ran, including skipped or unverified cases.

When a change affects a documented command, project rule, or protocol, update the owning document in the same PR. Keep progress, acceptance evidence, and outstanding work in the linked issue or PR. Keep dated verification records tied to the revision tested.
