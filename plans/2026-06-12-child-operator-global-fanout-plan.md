# Child Operator Global Fanout Plan

## Status

- Phase: routed child approval auto-reuse safety fix complete for coordinator review; uncommitted per lane instruction
- Last updated: 2026-06-13
- Current confidence: high for the targeted child-operator repair/approval-reuse safety fix based on focused runtime validation; fast suite was not rerun in this lane
- Next action: coordinator/review lane should inspect, optionally rerun broader fast validation, then commit locally if accepted; no push, merge-to-dev, cleanup, GUI launch, or local task-branch commit was performed in this lane

## Goal

Parent sessions must receive same-directory child permission/question global events for currently safe foreground child tasks so the existing parent-routed pending approval/question runtime/control path can surface them.

Follow-up bug scope: when the child operator event arrives before the parent has refreshed the latest safe active child task truth, the parent must refresh transcript/child-task truth before selecting routed child pending state while controlled child panes remain monitor-only.

Follow-up approval-reuse safety scope: `ChildOperatorRepair` must not auto-reply to routed child approvals using stale in-memory safe child truth before refreshed transcript/child references have been applied.

## Scope

- Managed shared-sidecar global event delivery only.
- Include child `permission.*` and `question.*` events in the same-directory child fanout candidate set.
- Focused runtime tests for parent-routed child permission/question delivery and fail-closed unbound/cross-workspace behavior.
- Follow-up: child operator events schedule a child-operator repair refresh that includes transcript and child references before routed pending selection.
- Follow-up: suppress routed child persisted `Always` approval reuse during child-operator repair while preserving direct same-session approval reuse.

## Out Of Scope

- Relaxing active safe child-task routing/fail-closed checks.
- Making monitor/subagent panes actionable.
- Zellij UI affordance or layout changes.
- GUI/app launch validation.
- Push, merge-to-dev, worktree cleanup, or local task-branch commit in this lane.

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

## Manual Blocker And Bypass Ledger

- None currently. GUI/app launch validation is out of scope and will not be run.
