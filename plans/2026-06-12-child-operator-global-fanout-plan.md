# Child Operator Global Fanout Plan

## Status

- Phase: routing-aware child permission debug copy v2 implemented, review blockers fixed, and validation complete; local handoff commit is the remaining handoff-lane action
- Last updated: 2026-06-14
- Current confidence: high that v2 validates exact child/source binding before parent/source projection, uses exact latest route target pairs, preserves bounded redaction, and passed focused plus full fast-suite validation
- Next action: create the local task-branch handoff commit; no push, merge, cleanup, or GUI launch is in scope for this lane

## Goal

Parent sessions must receive same-directory child permission/question global events for currently safe foreground child tasks so the existing parent-routed pending approval/question runtime/control path can surface them.

Follow-up bug scope: when the child operator event arrives before the parent has refreshed the latest safe active child task truth, the parent must refresh transcript/child-task truth before selecting routed child pending state while controlled child panes remain monitor-only.

Follow-up approval-reuse safety scope: `ChildOperatorRepair` must not auto-reply to routed child approvals using stale in-memory safe child truth before refreshed transcript/child references have been applied.

Follow-up child monitor action scope: user-approved UI affordance plan allows controlled child/subagent monitor panes to show/action their direct pending approval and copy focused debug info while preserving monitor-only input restrictions.

Follow-up routing-debug scope: the child/subagent permission prompt's `Copy debug info` must be upgraded from a child-local proof snapshot into a routing-aware, host-correlated diagnostic snapshot that can distinguish why a parent/source pane did not show the routed child permission prompt.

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
- Implementing routing-aware debug copy v2 during the max-confidence planning pass.
- Copying raw prompts, pattern values, metadata values, file paths, tool inputs/outputs, transcript text, raw SSE payloads, provider/account data, sidecar auth/endpoints, environment data, or broad logs.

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
- [x] Ran max-confidence read-only review lanes for the routing-aware debug copy plan: product/evidence matrix, runtime routing diagnostics, control/Zellij host integration, privacy/schema, validation strategy, and UX/accessibility affordance.
- [x] Synthesized the review lanes into the routing-aware debug copy v2 plan below.
- [x] Added `opencode-permission-debug.v2` child request/control envelope plus `PermissionDebugInfoRequested` host hook and unhandled host-context fallback.
- [x] Added Zellij SampleHost host-correlation handling for controlled child/subagent panes with source-pane task binding validation, unavailable-linkage reasons, mismatch reasons, parent/source snapshots, event/refresh snapshots, and best-effort classification.
- [x] Added bounded runtime permission debug projection for relevant operator events, normalized `sse-child-operator-event` refresh source, and permission-route target/count diagnostics.
- [x] Updated control/current-state docs and focused Controls/Zellij/Runtime tests for schema, fallback/host context, stale no-op coverage, source linkage, missing/mismatch reasons, and runtime projection.
- [x] Fixed review blocker: Zellij SampleHost now emits unavailable/rejection reasons without parent/source or event/refresh details until the exact controlled child/subagent task/activation binding is validated.
- [x] Fixed review blocker: runtime permission debug projection now matches route targets by exact `(RequestId, SessionId)` pairs and uses latest route presence separately from historical/recent presence.
- [x] Fixed review blocker: classification now distinguishes `request-stale`, `routed-selected-visible`, and `routed-selected-but-ui-suppressed`.
- [x] Fixed review blocker: added/updated focused tests and docs for invalid-binding redaction, exact route target pairs, stale/resolved classification, visible-vs-suppressed routed classification, helper methods, and redaction canaries.
- [x] Final review accepted the routing-aware permission debug v2 implementation after the `SelectedTaskKey` leak fix.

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
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~ChildMonitorApprovalCopyDebugInfo" -m:1` — passed, 2/2 tests after v2 schema/host-context changes.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions" -m:1` — failed once after the test intentionally mutated the slot reference and blocked later cleanup; the test was corrected to restore the reference.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions" -m:1` — passed, 1/1 test after restoring the mutated reference.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~PermissionDebugProjectionReportsRelevantOperatorEventsWithoutPayloads" -m:1` — passed, 1/1 test.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~ChildMonitorApprovalCopyDebugInfo" -m:1 && dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~PermissionDebugProjectionReportsRelevantOperatorEventsWithoutPayloads" -m:1` — passed, 2/2 Controls and 1/1 Runtime tests after tightening the host hook to expose only the safe request context.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions" -m:1` — passed, 1/1 test after tightening the host hook to expose only the safe request context.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~PermissionDebugProjection" -m:1` — passed, 2/2 tests after exact paired/latest route-target projection fix.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~ChildMonitorApprovalCopyDebugInfo|FullyQualifiedName~ApprovalActionsAndDebugCopyIgnoreStaleClickedRequestIdentity" -m:1` — passed, 3/3 tests after stronger redaction canaries and stale-click no-op coverage.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions|FullyQualifiedName~PermissionDebugClassificationDistinguishesVisibleSuppressedAndStaleRoutes" -m:1` — passed, 5/5 tests after invalid-binding redaction and classification fixes.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~PermissionDebugClassificationDistinguishesVisibleSuppressedAndStaleRoutes" -m:1` — passed, 4/4 tests after tightening the no-route-observed classification guard.
- `git diff --check` — passed after review-blocker fixes.
- Changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` — passed with no output after review-blocker fixes.
- Focused Controls routing-aware permission debug validation — passed, 6/6 tests.
- Focused Runtime `PermissionDebugProjection` validation — passed, 2/2 tests.
- Focused Zellij SampleHost routing-aware permission debug validation — passed, 5/5 tests.
- `git diff --check` — passed during handoff validation.
- Changed-file conflict-marker scan over changed/tracked and untracked files — passed with no conflict markers in 16 changed/untracked files during handoff validation.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` — passed, 1455/1455 tests during handoff validation.

## Manual Blocker And Bypass Ledger

- None currently. GUI/app launch validation is out of scope and will not be run.

## Routing-Aware Debug Copy v2 Max-Confidence Plan

### Status

- Phase: implementation and validation complete; local task-branch handoff commit pending in this lane.
- Review lanes: 6 read-only investigate/xhigh lanes completed on 2026-06-14.
- Human decisions: none.
- Core conclusion: the current child-local `opencode-permission-debug` payload is useful only to prove the child direct permission exists; it cannot diagnose parent routed-prompt failure without host-provided parent/source routing context.

### Goal

One click on the existing child/subagent permission prompt `Copy debug info` button should produce one bounded, redacted JSON snapshot that can classify the missing parent routed prompt into a concrete failure bucket:

1. no parent/source pane link is available,
2. parent/source pane link exists but the exact task binding is missing/stale/ambiguous,
3. parent did not observe or classify the child `permission.*` / `question.*` event,
4. parent repair/permission refresh ran but `/permission` omitted the target request,
5. parent refresh saw the target but safe routed selection rejected it,
6. parent selected routed pending but parent/control UI or host pane state suppressed it,
7. target request is already stale/resolved.

### Current Evidence

- The current copied payload is child-local only: it includes child control mode, active child session id/state, approval request id/session/permission/counts/tool/message ids, and metadata key names.
- Runtime routed prompt selection depends on parent/source task truth, exact child/session/tool/message binding, safe active child selection, and refresh/event ordering; child control state alone cannot infer those facts.
- Zellij owns pane linkage and source-pane relationships through pane state such as subagent source pane id, controlled child source pane id, and session reference; the reusable control does not know shell pane identity.
- Existing broad control/runtime diagnostics include fields that are too broad for this copy path; the v2 payload must be allowlisted and derived.

### Planned Shape

Use a versioned allowlisted envelope such as `opencode-permission-debug.v2` with these sections:

- `childRequest`: exact clicked/current request id, child session id, permission name, pattern count, tool call id, message id, metadata key names only, and stale/current boolean.
- `childControl`: interaction mode, allow-user-input flag, child monitor approval opt-in flag, active child session id, bounded session state, pending direct approval/question ids.
- `paneLink`: child pane id, pane kind, source pane id if known, controlled-navigation vs subagent-slot mode, slot index/ordinal when present, and an explicit `available=false` reason when host linkage is missing.
- `parentSource`: parent/source pane id, parent active session id, bounded parent session state, parent direct pending approval/question ids, parent routed pending approval/question ids, and resolved visible pending kind.
- `taskBinding`: expected parent/source tuple from host/task reference, exact child session/tool/message correlation, match count, selected task key/status, active/foreground/terminal/background booleans, and rejection reason for each missing/unsafe condition.
- `eventRefreshStatus`: bounded recent parent facts for relevant `permission.*` / `question.*` delivery, same-directory/global-hub classification, queued `ChildOperatorRepair`, route plan/status/counts/durations, and whether the permission route contained the target request.
- `classification`: one best-effort top-level diagnostic bucket plus supporting reasons, for example `no-source-pane-link`, `safe-binding-missing`, `child-operator-event-not-observed`, `permission-route-missing-target`, `safe-route-rejected`, `routed-selected-but-ui-suppressed`, or `request-stale`.
- `limitations`: explicit missing-source or unavailable-runtime-diagnostics notes instead of silent omission.

### Implementation Defaults

- Preserve the existing visible affordance: inline `Copy debug info` ghost text button inside the child/subagent approval card action row.
- Do not add toolbar/header chrome, panels, flyouts, icons, broad diagnostic UI, or wider button availability.
- Keep child panes `InteractionMode=Monitor` and `AllowUserInput=false`; the button remains a diagnostic/copy action only.
- Add or use a narrow reusable control-owned debug-copy hook/callback so the host can provide parent/source context; if no host handles it, preserve the existing child-local redacted fallback and mark `parentSource.available=false`.
- In Zellij SampleHost, handle the hook only for controlled child/subagent panes and validate the child request against the source pane's exact session-bound task reference before including parent/source facts.
- Add runtime/source diagnostic projection methods if needed, but project only allowlisted ids, booleans, counts, enum/status names, route labels, and rejection reasons.
- Normalize or expose `sse-child-operator-event` diagnostics clearly enough that the debug snapshot can report child-operator repair status; do not rely on an `unknown` normalized source label.
- Report permission route target presence/counts for child requests, not only active parent request count.

### Redaction Rules

- Allowed by default: opaque request/session/tool/message ids, booleans, counts, enum names, route labels/status names, durations, metadata key names, pane ids, slot indices, and explicit rejection reason codes.
- Forbidden: prompt text, permission pattern values, metadata values, workspace/file paths, tool input/output/error text, transcript text, raw event/SSE payloads, raw control/runtime diagnostic snapshots, status text, pane titles, provider/account data, model/provider secrets, sidecar endpoint/auth, tokens, environment variables, and logs.
- Do not serialize `OpenCodeSessionBoundTask` or approval request objects directly; project only safe fields.

### Validation Strategy

- Controls tests: JSON schema/version parsing, host-handled vs fallback copy behavior, exact `(SessionId, RequestId)` stale no-op, no approval side effects from copy, monitor-mode affordance preservation, and recursive redaction canaries.
- Zellij SampleHost tests: controlled subagent slot and controlled navigation pane populate source/parent context; generic/unlinked monitor panes emit explicit unavailable linkage; parent/source task binding mismatch/ambiguous/stale cases produce reason codes.
- Runtime tests: if runtime diagnostic projection changes, cover child-operator event classification, permission-route target presence, safe-route selected/rejected reasons, and operator apply discard/revision reasons.
- Hygiene: `git diff --check` and changed-file conflict-marker scan.
- Suite: run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; if the known order-sensitive Runtime aggregate failure recurs, report the suite as failed, rerun exact failing tests, and keep the caveat honest unless a separate Runtime stabilization is in scope.

### Human Decisions

- None. Default is a redacted, bounded, host-correlated diagnostic snapshot. Any future request for raw/full diagnostics, new visible UI chrome, or broader button availability would require an explicit human decision and a fresh UI/privacy review.

### Implementation Handoff

- Start from the existing task worktree and branch unless workflow state changes.
- Do not implement this during max-confidence planning.
- First implementation slice should add the narrow debug context hook and payload schema with fallback child-local output.
- Second slice should wire Zellij source-pane context and parent/source diagnostic fields.
- Third slice should add runtime diagnostic projections only where existing diagnostics cannot answer target presence, event classification, safe-route rejection, or apply-discard reasons.
- Final slice should update docs/tests and run the validation strategy above.
