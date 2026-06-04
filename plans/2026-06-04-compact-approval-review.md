# Session Approval Review Manager

## Scope

Replace the rejected recent-decisions-in-session-menu approach with a bounded session approvals affordance and embedded manager. The manager is approval-only, session-scoped, and backed by the smallest non-breaking optional Core/Runtime history seam. Current pending approvals remain inline in the composer; pending rows in the manager delegate through the same approval response path. Questions remain inline only and are not recorded as approval history.

Out of scope: approval-policy editing, revocation, global/cross-session auto-accept rules, questions manager, compliance/audit-log guarantees, `upstream/opencode` changes, GUI/sample app launches, push/merge/cleanup.

## Done Ledger

- [x] Read `AGENTS.md`, loaded required `worktree-flow`, loaded Avalonia guidance, and verified the assigned task worktree/branch preflight.
- [x] Removed approval/question decision row rendering from the session menu; the menu now has a single bounded `Manage approvals...` action.
- [x] Added a bounded header `Approvals` affordance with `0`/`1`/`12`/`99+` badge behavior and pending/decided accessible summary text.
- [x] Added a control-owned embedded `Session approvals` overlay with close behavior, bounded dimensions, internal scrolling, summary counts, and session approval records.
- [x] Manager content includes current pending approval plus all recorded resolved approval records for the session, with request id, permission, bounded pattern summary/details, tool/message context, and decision text/message when available.
- [x] Pending manager rows expose `Allow once`, `Always allow`, and `Reject` and delegate through the same response path as the composer.
- [x] Added non-breaking advanced Core seam `IOpenCodeApprovalHistorySession` plus `OpenCodeApprovalHistoryRecord`/status DTOs.
- [x] Implemented built-in runtime approval-history persistence under host-approved `StorageRoot` when `PersistenceOptions.Enabled` is true, independent of autosave and without snapshot schema changes.
- [x] Runtime/control history updates dedupe by approval request id and record only successfully handled built-in/control/host-bridge approval decisions.
- [x] Stopped recording question submit/dismiss outcomes as approval history.
- [x] Updated focused control tests for bounded menu, manager content beyond the old 8-row cap, `99+` badge cap, pending inline plus manager pending row, manager pending actions, host-bridge decisions, and question exclusion.
- [x] Added focused runtime storage proof that approval history survives restart/reload with autosave disabled under host-approved storage root.
- [x] Updated control contract, product boundary, current-state, and compatibility docs for the new approval manager/storage seam and non-goals.

## Validation

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ApprovalManager"`: passed, 4 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalHistoryPersistsAcrossRuntimeRestartUnderStorageRoot"`: passed, 1 test.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: initially failed on an expected updated header-layout assertion and a Zellij fixed-delay hydration race; exact reruns passed after fixes, and the final fast-suite rerun passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderApprovalAndMenuButtonsStayAdjacentToTitleAndToolbarContentRightAligned"`: passed after updating the expected title/approvals/menu adjacency.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose"`: failed before the test used render hydration instead of a fixed delay; passed after the test update.
- `git diff --check`: passed.
- Exact conflict-marker scan with `^(<<<<<<< .+|=======$|>>>>>>> .+)`: passed. A broader preliminary scan reported a Markdown heading underline false positive in `OpenCodeMarkdownRendererTests.cs`.

## Manual Blocker And Bypass Ledger

- GUI/sample app launch is out of scope and not run by this agent.
- Persistence proof uses the built-in runtime private approval-history store against the test fake HTTP server and host-approved storage root with autosave disabled. This proves storage/reload behavior, not a live custom-sidecar artifact route.
- No `upstream/opencode` changes or live sidecar route claims are included.
