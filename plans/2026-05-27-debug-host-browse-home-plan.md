# 2026-05-27 DebugHost Browse Home Plan

## Scope

Implement the DebugHost default workspace and directory Browse initial-folder fixes requested for this thread.

Owned scope:
- Create this thread's exclusive WSL task worktree from fetched `origin/dev`.
- Default DebugHost direct settings and the Windows DebugHost launcher to the actual user home directory without changing explicit `--workspace` behavior or autostart semantics.
- Update the three existing Zellij SampleHost directory Browse flows so the initial picker folder is the adjacent text-box directory when it exists, otherwise the actual user home, otherwise no suggestion.
- Add focused tests and update directly stale docs that mention launcher/default workspace behavior.

Out of scope:
- Push, merge to `dev`, worktree cleanup, GUI/app launch validation, new browse buttons, sample orchestration, reusable `src/` API changes, or protected-root file edits beyond the allowed worktree creation metadata.

## Multi-Agent Investigation Record

Lane count: 3 read-only `gpt-5.5`/xhigh investigation lanes were supplied by the coordinator.

Lane scopes and task/session identifiers:
- Browse-directory audit, `session-id-0753`: found only three directory Browse actions, all in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, and identified their adjacent text boxes and picker call sites.
- DebugHost home default audit, `session-id-0752`: found `DebugHostSettings.CreateDefault()` using `string.Empty`, `debug-windows.cmd` forcing `%REPO_ROOT%`, and `run-windows.cmd` already resolving `%USERPROFILE%` then `%HOMEDRIVE%%HOMEPATH%`.
- Tests/seams audit, `session-id-0751`: found existing DebugHost default tests and Zellij browse failure tests, plus the need to expose initial-folder inputs through internal sample-local test delegates.

Synthesis:
- No reusable product gap was identified, so implementation stays under `samples/`, `tests/`, `docs/`, launcher script, and this plan.
- Managed home resolution should use `Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)` with a safe current-directory fallback for DebugHost settings.
- Windows launcher home resolution should mirror `run-windows.cmd` and only inject the default `--workspace` when no explicit arguments are supplied.
- Zellij Browse behavior should compute the picker suggestion from the edited adjacent text box at click time and use Avalonia `StorageProvider.TryGetFolderFromPathAsync` plus `FolderPickerOpenOptions.SuggestedStartLocation` when possible.
- Internal test delegates can accept the computed initial path without widening public product API.

## Implementation Steps

- [x] Create and verify task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-debug-browse-home` on branch `ai/debug-browse-home` from fetched `origin/dev`.
- [x] Update `DebugHostSettings.CreateDefault()` to use resolved user home and preserve `AutoStartEnabled = false`.
- [x] Update `debug-windows.cmd` no-argument launch to pass the Windows user home, preserving explicit argument behavior.
- [x] Update the three Zellij Browse flows to pass adjacent text-box values into picker helpers and set `SuggestedStartLocation` from existing adjacent directory or home fallback.
- [x] Update focused tests for DebugHost settings and Zellij Browse initial-folder selection/fallback.
- [x] Update directly stale launcher/default workspace docs.
- [x] Run focused tests, docs/diff checks, and the repo fast suite unless blocked or impractical.

## Validation Plan

- Focused DebugHost test covering `CreateDefault()` home workspace and no-autostart semantics.
- Focused Zellij tests covering pane workspace Browse, add workspace Browse, and workspace editor Browse initial-folder behavior for existing edited paths and missing/non-existent edited paths falling back to home.
- `git diff --check`.
- Conflict-marker scan for touched files.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` if focused validation is stable.
- GUI/manual launcher validation is not run by this agent because the user did not authorize app/UI launch.

## Done Ledger

- [x] Loaded `worktree-flow` and Avalonia guidance.
- [x] Read repo instructions in full.
- [x] Verified protected root was clean on `dev` before worktree creation.
- [x] Created the assigned task worktree and verified root, branch, and clean status.
- [x] Inspected the requested implementation, test, launcher, and relevant docs areas.
- [x] Implemented DebugHost home defaults, Zellij Browse initial-folder behavior, tests, and docs updates.
- [x] Focused DebugHost settings tests passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "DefaultSettingsUseUserHomeWithoutAutoStart|SettingsParserAcceptsWorkspaceStorageAndAutosaveFlags" -m:1`.
- [x] Focused Zellij Browse tests passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "WorkspaceEditorBrowseStartsFromEditedExistingPathAndFallsBackToHome|PaneWorkspaceBrowseStartsFromEditedExistingPathAndFallsBackToHome|AddWorkspaceBrowseStartsFromEditedExistingPathAndFallsBackToHome|WorkspaceEditorBrowseFailureKeepsDialogUsableAndReportsStatus|PaneWorkspaceBrowseFailureKeepsDialogUsableAndReportsStatus" -m:1`.
- [x] Fast suite passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with Core 15, Runtime 361, Controls 239, DebugHost 22, ZellijSampleHost 132, and LspBroker 13 tests passed.
- [x] Diff whitespace check passed: `git diff --check`.
- [x] Conflict-marker scan passed for `*.cs`, `*.cmd`, and `*.md`.

## Manual Blocker And Bypass Ledger

- GUI/app smoke validation: not authorized and out of scope for this implementation lane; no bypass used.
- Push/merge/worktree cleanup: explicitly out of scope; no bypass used.
- Other blockers: none currently known.
