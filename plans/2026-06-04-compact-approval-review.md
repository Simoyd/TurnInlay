# Session Approval Review Manager

## Scope

Replace the rejected recent-decisions-in-session-menu approach with a bounded session approvals affordance and embedded manager. The manager is approval-only, session-scoped, and backed by the smallest non-breaking optional Core/Runtime history seam. Current pending approvals remain inline in the composer; pending rows in the manager delegate through the same approval response path. Questions remain inline only and are not recorded as approval history.

Out of scope: approval-policy editing, revocation, global/cross-session auto-accept rules, questions manager, compliance/audit-log guarantees, `upstream/opencode` changes, GUI/sample app launches, push/merge/cleanup.

## Done Ledger

- [x] Read `AGENTS.md`, loaded required `worktree-flow`, loaded Avalonia guidance, and verified the assigned task worktree/branch preflight.
- [x] Removed approval/question decision row rendering from the session menu; the menu now has a single bounded `Manage approvals (N)` action with the current approval count.
- [x] Removed the added header/title-row `Approvals` affordance and count badge so approvals management is exposed through the existing session menu instead of top chrome.
- [x] Added a control-owned embedded `Session approvals` overlay with close behavior, bounded dimensions, a scrollable/virtualized record list, summary counts, and session approval records.
- [x] Manager content includes current pending approval plus all recorded resolved approval records for the session, with request id, permission, bounded pattern summary/details, tool/message context, and decision text/message when available.
- [x] Pending manager rows expose `Allow once`, `Always allow`, and `Reject` and delegate through the same response path as the composer.
- [x] Added non-breaking advanced Core seam `IOpenCodeApprovalHistorySession` plus `OpenCodeApprovalHistoryRecord`/status DTOs.
- [x] Implemented built-in runtime approval-history persistence under host-approved `StorageRoot` when `PersistenceOptions.Enabled` is true, independent of autosave and without snapshot schema changes.
- [x] Runtime/control history updates dedupe by approval request id and record only successfully handled built-in/control/host-bridge approval decisions.
- [x] Added fail-closed runtime reuse for persisted safe `AlwaysAllowed`/`Always` approval history after restart, scoped to the same session/workspace storage identity with exact ordinal permission and pattern-sequence matching.
- [x] Auto-reused approvals now POST the current pending request with sidecar `reply = once` before hiding it, then record the current request as OCA-local `Always` with an automatic reuse message; failed or uncertain reuse leaves the pending approval visible.
- [x] Changed manual `Always allowed` and OCA auto-reuse to avoid creating upstream sidecar `always` approved rules: OCA records/displays/reuses `Always allowed` locally, but always replies to `/permission/{id}/reply` with sidecar `once` for those grants.
- [x] Stopped recording question submit/dismiss outcomes as approval history.
- [x] Updated focused control tests for no header approvals button, bounded count-bearing menu action, menu action opening the manager, manager content beyond the old 8-row cap, scrollable manager list structure, pending inline plus manager pending row, manager pending actions, host-bridge decisions, and question exclusion.
- [x] Added focused runtime storage proof that approval history survives restart/reload with autosave disabled under host-approved storage root.
- [x] Added focused runtime proof for matching restart auto-reuse and fail-closed behavior for different permission, different pattern sequence, non-Always history, and disabled persistence.
- [x] Updated control contract, product boundary, current-state, and compatibility docs for the new approval manager/storage seam and non-goals.
- [x] Added `/new`/new-conversation reset behavior that clears control-visible approval manager history and built-in in-memory/persisted approval history for the previous active session before the runtime drops that session id.
- [x] Added focused control and runtime tests proving `/new` clears manager-visible approval records and prevents persisted `Always allowed` grant reuse after restart.
- [x] Added approval-history load invalidation so delayed loads started before `/new` cannot repopulate manager-visible history, with a focused delayed-load control regression test.
- [x] Documented that already-created upstream sidecar approved rules from older builds or external policies are outside the OCA approval manager and may require sidecar restart or host policy changes because no verified sidecar clear/delete route was found in scope.

## Validation

- 2026-06-04 revision for local-only `Always allowed` sidecar replies:
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalHistory"`: passed, 8 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)$`: passed.
- 2026-06-04 revision for delayed approval-history load invalidation after `/new`:
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerNewIgnoresDelayedApprovalHistoryLoadFromPreviousConversation|FullyQualifiedName~ComposerNewClearsApprovalManagerHistoryForControlOwnedSession|FullyQualifiedName~ComposerExecutesNew"`: passed, 4 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ApprovalManager"`: passed, 5 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)$`: passed.
- 2026-06-04 revision for `/new` approval clearing:
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerNewClearsApprovalManagerHistoryForControlOwnedSession|FullyQualifiedName~ComposerExecutesNew"`: passed, 3 tests. A parallel focused run emitted one transient MSBuild copy retry warning while another test project was building `OpenCodeAvalonia.Runtime.dll`; the command recovered and passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalHistoryAlwaysGrantClearedByStartNewConversationBeforeRestart|FullyQualifiedName~ApprovalHistoryAlwaysGrantAutoRepliesMatchingPendingApprovalAfterRestart"`: passed, 2 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalHistory"`: passed, 8 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ApprovalManager|FullyQualifiedName~ComposerNewClearsApprovalManagerHistoryForControlOwnedSession"`: passed, 5 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)$`: passed.
- 2026-06-04 revision for persisted `Always allowed` grant reuse:
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalHistory"`: passed, 7 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ApprovalManager"`: passed, 4 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)$`: passed.
- 2026-06-04 revision for corrected session-menu approvals action:
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ApprovalManager"`: initially failed because `ListBox` does not expose `HorizontalContentAlignment`; passed after removing that invalid XAML property, 4 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderMenuButtonStaysAdjacentToTitleAndToolbarContentRightAligned"`: passed, 1 test.
- Runtime persistence test for `ApprovalHistoryPersistsAcrossRuntimeRestartUnderStorageRoot`: not applicable for this revision because no runtime or approval persistence files changed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)$`: passed.
- Historical validation for commit `2e690d2f6c445398d30fef45fb75c0e7c4202021`:
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ApprovalManager"`: passed, 4 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalHistoryPersistsAcrossRuntimeRestartUnderStorageRoot"`: passed, 1 test.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: initially failed on an expected updated header-layout assertion and a Zellij fixed-delay hydration race; exact reruns passed after fixes, and the final fast-suite rerun passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderApprovalAndMenuButtonsStayAdjacentToTitleAndToolbarContentRightAligned"`: passed for the previous header layout assertion before this revision removed that approvals header control.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceAndPaneMenusShowManagedWslTargetAuthorityAndServerPath"`: failed before the test used render hydration instead of a fixed delay; passed after the test update.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)`: passed. A broader preliminary scan reported a Markdown heading underline false positive in `OpenCodeMarkdownRendererTests.cs`.

## Manual Blocker And Bypass Ledger

- GUI/sample app launch is out of scope and not run by this agent.
- Persistence proof uses the built-in runtime private approval-history store against the test fake HTTP server and host-approved storage root with autosave disabled. This proves storage/reload behavior, not a live custom-sidecar artifact route.
- No `upstream/opencode` changes or live sidecar route claims are included.
- OCA no longer creates new upstream sidecar `always` approved rules for manual `Always allowed` or OCA auto-reuse, but approved rules already created by older builds or external sidecar policy remain outside the OCA manager; clearing them is blocked on sidecar restart, host policy, or a future verified sidecar clear route.
