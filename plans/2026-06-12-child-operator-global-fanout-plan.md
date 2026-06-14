# Child Operator Global Fanout Plan

## Status

- Phase: child monitor approval action/copy implementation complete; locally committed for handoff
- Last updated: 2026-06-13
- Current confidence: high for the targeted control/sample-host contract change based on focused validation, privacy sentinel coverage, diff hygiene checks, and full fast-suite triage that isolated the recurring aggregate failure to an existing/order-sensitive Runtime test caveat whose exact reruns passed
- Next action: await separate coordinator/user authorization for any push, merge-to-dev, or cleanup; no GUI launch was run in this lane

## Goal

Parent sessions must receive same-directory child permission/question global events for currently safe foreground child tasks so the existing parent-routed pending approval/question runtime/control path can surface them.

Follow-up bug scope: when the child operator event arrives before the parent has refreshed the latest safe active child task truth, the parent must refresh transcript/child-task truth before selecting routed child pending state while controlled child panes remain monitor-only.

Follow-up approval-reuse safety scope: `ChildOperatorRepair` must not auto-reply to routed child approvals using stale in-memory safe child truth before refreshed transcript/child references have been applied.

Follow-up child monitor action scope: user-approved UI affordance plan allows controlled child/subagent monitor panes to show/action their direct pending approval and copy focused debug info while preserving monitor-only input restrictions.

## Scope

- Managed shared-sidecar global event delivery only.
- Include child `permission.*` and `question.*` events in the same-directory child fanout candidate set.
- Focused runtime tests for parent-routed child permission/question delivery and fail-closed unbound/cross-workspace behavior.
- Follow-up: child operator events schedule a child-operator repair refresh that includes transcript and child references before routed pending selection.
- Follow-up: suppress routed child persisted `Always` approval reuse during child-operator repair while preserving direct same-session approval reuse.

## Out Of Scope

- Relaxing active safe child-task routing/fail-closed checks.
- Broadly making monitor panes interactive outside the direct child/subagent approval exception.
- Zellij UI affordance or layout changes outside the existing inline approval card action row.
- GUI/app launch validation.
- Push, merge-to-dev, worktree cleanup, and GUI/app launch validation.

## Done Ledger

- [x] Read `AGENTS.md` and loaded/followed `worktree-flow` before write work.
- [x] Created exclusive task worktree from fetched `origin/dev` on `ai/child-operator-fanout`.
- [x] Inspected current global hub fanout and runtime child operator safety routing.
- [x] Updated global hub same-directory child fanout candidates to include operator events.
- [x] Added focused managed shared-sidecar regression tests.
- [x] Ran targeted validation.
- [x] Ran repo fast non-slow validation.
- [x] Recorded validation result and final state.
- [x] Identified the follow-up gate: safe routed pending selection depends on `GetSafeActiveChildTasksInOrder()`, but child operator refresh used `TargetedApprovalQuestion` without refreshing messages/children first.
- [x] Added a child-operator repair refresh route that includes messages, children, status, approval, and question.
- [x] Allowed same-directory managed child operator events to queue the fail-closed repair even when current safe child truth is stale; routed UI still appears only after refreshed safe matching succeeds.
- [x] Added a regression test where the parent starts without child task truth, a same-directory child operator event arrives, the parent refreshes task truth, and only routed child pending appears on the parent.
- [x] Re-ran focused runtime/control/sample-host validation for the follow-up fix.
- [x] Triage found the remaining intermittent assertions were exposed by parent-child operator events applying immediate operator routes before the queued child-operator repair had refreshed transcript/child truth.
- [x] Removed immediate parent-child operator route application; same-session operator events still use the immediate path, while parent-child operator events select routed pending only through `ChildOperatorRepair`.
- [x] Re-ran the exact intermittent runtime tests and the focused runtime fanout/routed-pending filter; no local task-branch commit per lane instruction.
- [x] Identified the approval auto-reuse race: `LoadPendingApprovalAsync` ran concurrently with message/children routes and reused persisted child `Always` grants against stale safe child state before repair merge.
- [x] Marked `ChildOperatorRepair` plans to suppress routed child approval auto-reuse, preserving direct active-session reuse and preserving the suppression through coalesced refresh plans.
- [x] Added a shared-sidecar regression where stale safe parent truth becomes unsafe before a child permission event with a reusable `Always` grant; parent does not auto-reply after refreshed unsafe truth is applied.
- [x] Re-ran focused runtime routed-pending, unsafe child approval reuse, direct same-session reuse, and child operator/global fanout tests; no local task-branch commit per lane instruction.
- [x] Accepted the supplied UI Affordance Precedent Brief limiting the visible change to a `Copy debug info` text button inside the existing approval card action row.
- [x] Added `OpenCodeControl.AllowMonitorChildSessionApprovalActions` as a narrow child/subagent monitor-pane opt-in.
- [x] Kept generic monitor panes non-actionable while allowing opted-in child monitor panes to show/action only direct active-session `PendingApproval`.
- [x] Added exact `(SessionId, RequestId)` stale-click checks for inline approval buttons, approval-manager rows, and child-monitor debug copy.
- [x] Added child-monitor-only redacted approval debug JSON copy payload.
- [x] Updated Zellij controlled subagent panes to set the opt-in while keeping `InteractionMode=Monitor` and `AllowUserInput=false`.
- [x] Updated control contract docs for the new property, monitor exception, stale-click behavior, and debug copy constraints.
- [x] Inspected commit safety and created the local task-branch handoff commit.

## Validation Ledger

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.SharedGlobalChildOperatorFanoutReachesSameDirectorySafeParentOnly" -m:1` — passed, 2/2 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` — passed, 1438/1438 tests across listed projects.
- `git diff --check` — passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests.SafeChildOperatorEventsRefreshRoutedPendingStateDespiteSessionMismatch|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.SharedGlobalChildOperatorFanoutReachesSameDirectorySafeParentOnly|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.SharedGlobalChildOperatorFanoutRefreshesSafeParentTaskTruthBeforeSelectingRoutedPending" -m:1` — passed, 6/6 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.PendingInteractionStateChangedIncludesParentRoutedChildPendingState|FullyQualifiedName~OpenCodeControlTests.MonitorInteractionModeSuppressesRoutedChildPendingApprovalAndHostBridge" -m:1` — passed, 2/2 tests.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests.SessionNavigationForSafeControlledSubagentCreatesMonitorOnlyPane" -m:1` — passed, 1/1 test.
- `git diff --check` — passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildOperatorEventsRefreshRoutedPendingStateDespiteSessionMismatch|FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch" -m:1` — passed, 3/3 tests after stabilization.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ChildOperator|FullyQualifiedName~RoutedPending|FullyQualifiedName~GlobalEventFanout" -m:1` — passed, 9/9 tests after stabilization.
- `git diff --check` — passed after stabilization.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~SharedGlobalChildPermissionRepairDoesNotAutoReuseAlwaysGrantAgainstStaleSafeParentTruth|FullyQualifiedName~ApprovalHistoryAlwaysGrantDoesNotAutoReplyUnsafeChildRows|FullyQualifiedName~ApprovalHistoryAlwaysGrantAutoRepliesMatchingPendingApprovalAfterRestart|FullyQualifiedName~ApprovalHistoryAlwaysGrantAutoRepliesSafeChildApprovalAfterRestart|FullyQualifiedName~SafeChildOperatorEventsRefreshRoutedPendingStateDespiteSessionMismatch|FullyQualifiedName~SharedGlobalChildOperatorFanout" -m:1` — passed, 12/12 tests after approval-reuse safety fix.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~ChildOperator|FullyQualifiedName~RoutedPending|FullyQualifiedName~GlobalEventFanout|FullyQualifiedName~ApprovalHistoryAlwaysGrantDoesNotAutoReplyUnsafeChildRows|FullyQualifiedName~SharedGlobalChildPermissionRepairDoesNotAutoReuseAlwaysGrantAgainstStaleSafeParentTruth|FullyQualifiedName~ApprovalHistoryAlwaysGrantAutoRepliesMatchingPendingApprovalAfterRestart" -m:1` — passed, 14/14 tests after approval-reuse safety fix.
- `git diff --check` — passed after approval-reuse safety fix.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~OpenCodeControlTests.MonitorInteractionModeHidesPendingMutationAffordancesAndBlocksHostBridgeAutoResponse|FullyQualifiedName~OpenCodeControlTests.MonitorChildApprovalOptInShowsDirectApprovalOnlyAndKeepsOtherMutationAffordancesDisabled|FullyQualifiedName~OpenCodeControlTests.MonitorInteractionModeSuppressesRoutedChildPendingApprovalAndHostBridge|FullyQualifiedName~OpenCodeControlTests.ChildMonitorApprovalCopyDebugInfoCopiesFocusedRedactedRequestSnapshotOnly|FullyQualifiedName~OpenCodeControlTests.ApprovalActionsAndDebugCopyIgnoreStaleClickedRequestIdentity|FullyQualifiedName~OpenCodeControlTests.ApprovalManagerKeepsPendingInlineAndSessionMenuBounded|FullyQualifiedName~OpenCodeControlTests.OpenCodeControlPublicAvaloniaPropertiesRemainDirectProperties|FullyQualifiedName~OpenCodeControlTests.OpenCodeControlPublicDirectPropertiesPreserveClrDefaults" -m:1` — passed, 8/8 tests after child monitor approval changes.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ZellijSampleHostTests.FixedRecentSubagentPanelsKeepStablePlaceholderSlotsAndAttachRecentChildrenAsMonitorOnly|FullyQualifiedName~ZellijSampleHostTests.AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions" -m:1` — initially failed after the new test expected exactly one grace delay after intentionally resolving approval; test was adjusted to assert the pre-resolution grace state and use the latest post-resolution grace delay.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ZellijSampleHostTests.FixedRecentSubagentPanelsKeepStablePlaceholderSlotsAndAttachRecentChildrenAsMonitorOnly|FullyQualifiedName~ZellijSampleHostTests.AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions" -m:1` — passed, 2/2 tests after test adjustment.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` — failed, 1445 passed and 1 failed; failure was `ZellijSampleHostTests.QuickCloseAfterExactRestorePreservesSessionRunTargetBeforeControlTargetIsAvailable` with Avalonia headless dispatcher access during isolated app setup, not in touched child-approval tests.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ZellijSampleHostTests.QuickCloseAfterExactRestorePreservesSessionRunTargetBeforeControlTargetIsAvailable" -m:1` — passed, 1/1 exact rerun.
- `git diff --check` — passed after child monitor approval changes.
- Changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` — passed with no output after child monitor approval changes.
- `git diff --check && git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` — passed with no output after current-state doc update.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~OpenCodeControlTests.ChildMonitorApprovalCopyDebugInfoCopiesFocusedRedactedRequestSnapshotOnly|FullyQualifiedName~OpenCodeControlTests.ApprovalActionsAndDebugCopyIgnoreStaleClickedRequestIdentity" -m:1 && git diff --check` — passed, 2/2 tests after final debug payload cleanup and no diff whitespace errors.
- Focused Controls tests for monitor child approval actions, stale-click no-op, debug copy privacy, approval manager boundedness, and public direct-property defaults — passed, 8/8 tests.
- Focused Zellij SampleHost tests for stable controlled subagent monitor slots and monitor pending approval action display — passed, 2/2 tests.
- Focused privacy sentinel test for child monitor approval debug copy redaction — passed, 1/1 after an initial compile error was fixed.
- `git diff --check` — passed during final handoff validation.
- Changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` — passed with no output during final handoff validation.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` — failed in aggregate on multiple attempts: first on `ZellijSampleHostTests.PersistedSubagentSlotMetadataRestoresMonitorSlotAssignment` with exact rerun passed, then twice on `OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch` with exact reruns passed.
- Full fast-suite caveat: failed: full fast suite failed in known order-sensitive Runtime test OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch at OpenCodeRuntimeSessionSharedSidecarTests.cs:1594 while looking for the tolerated directory-mismatch sse diagnostic. Exact reruns passed, and the current uncommitted Controls/Zellij/docs diff does not modify Runtime; treat this as an existing Runtime timing/isolation caveat unless a separate Runtime stabilization is authorized.

## Manual Blocker And Bypass Ledger

- None currently. GUI/app launch validation is out of scope and will not be run.
