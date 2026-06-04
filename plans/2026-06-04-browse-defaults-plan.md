# Browse Dialog Defaults Plan

## Scope

Implement consistent picker initial-location behavior for audited local and managed WSL browse entry points. Local browse starts from existing current text/workspace and falls back to the current-platform home directory. Managed WSL browse starts from the current absolute Linux path converted to WSL UNC, then the selected distro default user's Linux home converted to WSL UNC, and fails closed instead of opening unseeded when no WSL start folder resolves.

## Done Ledger

- [x] Created WSL task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-browse-defaults` on branch `ai/browse-defaults` from fetched `origin/dev`.
- [x] Audited the requested picker call sites in Controls, SampleHostCommon, Zellij SampleHost, Runtime, and existing tests.
- [x] Added a narrow internal Controls helper for existing-directory picker start locations.
- [x] Updated `OpenCodeControl` composer attach and workspace browse picker options to intentionally supply start locations.
- [x] Added runtime managed WSL default-user home resolution through the existing command-runner seam without sidecar/provisioning commands.
- [x] Updated shared managed WSL picker candidate ordering and fail-closed behavior.
- [x] Updated Zellij local browse start-location resolution to retry home when the preferred storage folder cannot be resolved.
- [x] Added/updated focused tests for local and managed WSL browse-default behavior.
- [x] Ran targeted validation and recorded exact results.
- [x] Reviewed pre-commit diff/status and staged only the intended browse-default implementation, tests, and plan files.
- [x] Integrated fetched `origin/dev` into `ai/browse-defaults`, preserving sticky-message-copy integration changes and browse-default changes.
- [x] Fixed composer attach browse so native file picker invocation resumes on the Avalonia UI thread after start-location resolution.
- [x] Ran post-integration review-fix validation and recorded exact results.
- [x] Fixed final review issue by gating workspace Browse on `StorageProvider.CanPickFolder`, matching the folder-picker handler.
- [x] Triaged the Zellij stale manual WSL target failure to a test race against asynchronous render hydration, then replaced the fixed delay with the existing render-hydration wait.
- [x] Ran final focused and fast-suite validation after the final review fixes and recorded exact results.
- [x] Integrated current `origin/dev` `ad740f7a369561ca4e746404de8c9c7b7a20c33a` into `ai/browse-defaults`, producing merge commit `616289ef220143e32af46f09e52ee94b1de80032` with no conflicts and preserving the transcript selection-scroll integration work.
- [x] Ran latest post-integration diff-scope, ancestry, whitespace, and fast-suite validation and recorded exact results.
- [x] Recorded final handoff validation evidence for final-review accepted HEAD `9462e4f87f5fc45fc22a0afa3fa65d721f25032a`, including the transient runtime fast-suite failure, isolated rerun, runtime-project pass, and final full fast-suite rerun.

## Validation Ledger

- [passed] `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --no-restore --filter "FullyQualifiedName~DebugHostManagedWslTests" -m:1` after fixing a new assertion issue; `45` passed.
- [passed] `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore --filter "FullyQualifiedName~StoragePickerStart" -m:1`; `3` passed after adding resolver-retry coverage.
- [passed] `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore --filter "FullyQualifiedName~BrowseStartsFromEditedExistingPathAndFallsBackToHome|FullyQualifiedName~WorkspaceEditorBrowseFailureKeepsDialogUsableAndReportsStatus|FullyQualifiedName~WorkspaceEditorStartLocationRetriesHomeWhenEditedFolderCannotResolve" -m:1`; `5` passed after adding resolver-retry coverage.
- [passed] `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; final rerun passed across Core, Runtime, Controls, DebugHost, ZellijSampleHost, and LspBroker tests.
- [passed] Post-review follow-up `git diff --check` after integrating `origin/dev` and fixing composer attach UI-thread picker invocation.
- [passed] Post-review follow-up `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; passed across Core (`16`), Runtime (`510`), Controls (`320`), DebugHost (`72`), ZellijSampleHost (`190`), and LspBroker (`13`) tests.
- [passed] Final review fix `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore --filter "FullyQualifiedName~WorkspaceBrowseAvailabilityUsesFolderPickerCapability" -m:1`; `1` passed on serial rerun.
- [passed] Final review fix `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore --filter "FullyQualifiedName~WorkspaceAndPaneMenusDropStaleManualWslTargetToLocal" -m:1`; `1` passed.
- [passed] Final review fix `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore --filter "FullyQualifiedName~WorkspaceAndPaneMenusShowManagedWslTargetAuthorityAndServerPath" -m:1`; `1` passed.
- [passed] Final review fix `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; passed across Core (`16`), Runtime (`510`), Controls (`321`), DebugHost (`72`), ZellijSampleHost (`190`), and LspBroker (`13`) tests.
- [passed] Final review fix `git diff --check`; no whitespace errors.
- [passed] Final review fix conflict-marker scan for `<<<<<<<`/`>>>>>>>`; no matches.
- [passed] Latest integration `git diff --check` after merging `origin/dev` `ad740f7a369561ca4e746404de8c9c7b7a20c33a`; no whitespace errors.
- [passed] Latest integration `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; passed across Core (`16`), Runtime (`510`), Controls (`322`), DebugHost (`72`), ZellijSampleHost (`190`), and LspBroker (`13`) tests.
- [passed] Latest integration `git merge-base --is-ancestor origin/dev HEAD`; exit code `0`, proving `origin/dev` is contained in the task branch.
- [passed] Latest integration `git diff --name-status origin/dev..HEAD`; limited to browse-default implementation files, browse tests, and `plans/2026-06-04-browse-defaults-plan.md`, with transcript selection-scroll files absent from the task diff.
- [failed] Final handoff first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` run failed `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions` with Expected `1` Actual `2`; treated as transient/runtime flake because follow-up validation passed.
- [passed] Final handoff isolated rerun of `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions` passed.
- [passed] Final handoff runtime-project validation passed after the transient runtime flake.
- [passed] Final handoff final full fast-suite rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed with `1123` passed.
- [failed] Initial `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DebugHostManagedWslTests"` hit an Avalonia/MSBuild PDB file-lock build error before test execution; rerun serially passed.
- [failed] Parallel focused test execution reproduced the same Avalonia/MSBuild PDB file-lock build error for Controls before test execution; serial rerun passed.
- [failed] One fast-suite run failed in `PaneTabDefaultResetButtonClearsOverrideAndPersistedOverrideState`; exact rerun passed and the final fast-suite rerun passed.
- [failed] Final parallel focused controls/Zellij validation attempt hit an Avalonia/MSBuild PDB file-lock build error for Controls before test execution; serial controls rerun passed.

## Manual Blocker And Bypass Ledger

- [x] GUI app launch/manual smoke is intentionally not run; user explicitly excluded GUI launches and repo policy makes UI smoke manual/operator-owned.
- [x] Upstream `opencode` submodule initialization is not needed for this picker-default implementation.
- [x] Avalonia DevTools migration guidance was loaded as required by tooling guidance, but DevTools package/tool changes are out of scope for this browse-default task and were not applied.
