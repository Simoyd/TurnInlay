# Routed Child Permission Safe-Route Diagnosis Plan

## Status

- Phase: review blockers fixed; focused runtime and hygiene validation passed for follow-up.
- Last updated: 2026-06-17.
- Current confidence: high that H1 was the live failure: multi-row child permission ambiguity in runtime routed selection.
- Next action: coordinator review and handoff commit; no push/merge/cleanup/protected-root work in this follow-up.
- Branch/worktree: `ai/child-operator-fanout` in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-child-operator-fanout`.
- Push status: do not push, merge, cleanup, or touch protected root per current implementation request.

## Implementation Update — 2026-06-17

- Added runtime regression coverage for one safe active child task with multiple pending approval rows for the same child session. The fixed behavior selects unique exact `(SessionId, RequestId)` approvals in permission-route order instead of selecting none.
- Added runtime proof that child approval tool/message ids differing from parent source tool/message ids do not reject routing when the child session is safely bound.
- Added duplicate-active-task characterization/regression: duplicate active task rows for the same child session remain fail-closed and now diagnose `duplicate-child-session` in the runtime safe-task projection.
- Changed runtime routed approval/question selection to preserve the strict safe child-task filter, then select all unique matching child-session requests per safe child task. This fixes the H1 `matches.Length == 1` rejection while preserving exact `(SessionId, RequestId)` response checks and stale no-op safety.
- Extended `opencode-permission-debug.v2`/runtime projection with bounded redacted fields: selected-target containment, latest relevant route apply status, target-session request/id counts, duplicate request/session id counts, runtime target safe-task candidate/rejection counts, and child-operator repair route state.
- Updated Zellij classification so selected-target containment is not treated as rejection, discarded operator-state apply status reports `apply-discarded`, and runtime safe-task rejection reasons can produce specific `safe-route-rejected:<reason>` classifications.
- Updated `docs/architecture/current-state.md` and `docs/reference/control-contract.md` for the routed-selection behavior and debug payload field additions.
- Follow-up review-blocker fix: permission-debug export now snapshots queued child-operator repair state under `_refreshSync` before taking `_diagnosticSync`, then builds the bounded debug projection without taking `_refreshSync` inside the diagnostic lock. This removes the `_diagnosticSync` -> `_refreshSync` half of the inversion while preserving queued/coalesced/completed repair projection semantics.

## Goal

Use the new live `opencode-permission-debug.v2` payloads to stop guessing and plan the next code change for the still-broken parent routed child permission prompt.

The next implementation should make the parent/source pane surface valid child permissions when all safety facts are present, or produce a precise internal rejection reason if the route is truly unsafe.

## Scope

- Runtime routed child approval/question selection.
- Runtime permission-route diagnostics only when required to prove a selector path.
- Zellij debug classification only where it misrepresents runtime truth.
- Focused source-level regression tests before any product-code fix.

## Out Of Scope

- Pushing, merging, cleanup, or protected-root mutation.
- GUI/app launch by an agent.
- Broad log dumping or raw sidecar/SSE payload capture.
- Reworking child monitor approval UI; the child prompt workaround is functioning.
- Relaxing safe parent/child binding checks for cross-workspace, terminal, background, ambiguous, or unbound children.

## Live Evidence From User Payloads

Three copied payloads from the latest branch show the same shape:

- Child direct approval exists and is current.
- Child controls are monitor-only but opted into child approval actions.
- Pane linkage is available for each child subagent slot.
- Parent/source pane is the expected source pane and active parent session.
- Host task binding is available, unique, active, foreground, running, and has no rejection reasons.
- Parent runtime saw relevant events and `/permission` contained each target request:
  - `childOperatorEventObserved: true`
  - `sameDirectoryGlobalHubCandidateObserved: true`
  - `permissionRouteObserved: true`
  - `permissionRouteContainedTarget: true`
  - `permissionRouteRequestCount: 9`
- Parent selected no routed approvals:
  - `parentSource.routedPendingApprovalIds: []`
  - `eventRefreshStatus.routedSelectedRequestCount: 0`
  - `classification: safe-route-rejected`

Important inference: this is no longer a UI visibility problem, not a child prompt existence problem, not a pane-link problem, and not a raw `/permission` target absence problem. The failure is inside or immediately around runtime safe routed selection.

## Subagent Review Lanes

- Runtime safe-route selector lane: `session-id-0341`.
- Event/repair queue lane: `session-id-0340`.
- Permission-row ambiguity lane: `session-id-0339`.
- Host/runtime task-binding divergence lane: `session-id-0338`.
- Next-fix strategy lane: `session-id-0337`.

All lanes were read-only. No source or docs were changed by subagents.

## Ranked Theories

### H1 — Most Likely: Multiple raw permission rows per child session make routed selection fail closed

Runtime routed approval selection appears to match raw approval rows to safe child tasks by child session only and requires exactly one matching request. If `/permission` returns multiple rows for one child session, runtime selects none for that child.

Why this fits the live payload:

- The live run has three child panes and `permissionRouteRequestCount: 9`; that strongly suggests multiple pending permission rows per child session.
- Each child pane debug copy reports only its direct `PendingApproval`, but direct child selection can show one current row while the parent route sees all rows.
- The parent route contains each target but selected zero, exactly matching fail-closed multi-match behavior.

Code evidence to inspect in implementation:

- `/permission` rows are loaded into a global request list in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` around the pending approval load path.
- Direct active approval selection takes a single matching request for the active child session.
- Routed selection uses safe child tasks, then requires `matches.Length == 1` for matching requests by child session.
- Routed matching does not currently use the child approval request id, tool call id, or message id to disambiguate multiple rows for the same child session.

Predictions:

- A runtime test with one safe active child task and two pending approval rows for that child session will reproduce: raw permission route contains the target, but parent `RoutedPendingApproval` remains null and selected count is zero.
- Reducing raw rows to exactly one for the child session will route successfully.
- Differing child permission tool/message ids should not by itself cause rejection; existing shared-sidecar tests already route mismatched child permission tool/message ids when there is only one row.

Planned response if confirmed:

- Change routed request selection to select all unique safe approval requests for a safe child session, not reject the whole child when `matches.Length > 1`.
- Preserve safety by keeping the safe child-task predicate strict and preserving exact `(SessionId, RequestId)` response handling.
- Order selected requests deterministically by safe child task order and permission route order.

### H2 — Plausible: Host task binding and runtime safe-task truth diverge

The Zellij debug payload validates host/source pane linkage. Runtime safe routing uses its own live message/capability truth and can reject cases the host binding accepts.

Possible divergence cases:

- Duplicate active parent task rows for the same child session.
- Stale or missing runtime `_liveMessages` child references at the permission selection instant.
- Host activation-registry fallback reports a binding that runtime would not treat as a current safe task.

Why this is less likely for the current live run:

- The three copied child session ids are distinct.
- Host `selectedTaskStatus` is `Running`, not a host-activation-only fallback.
- The same `sourcePaneId`/parent session linkage is consistently available.

Predictions:

- A runtime test with duplicate active task rows for one child session would reproduce `routedSelectedRequestCount: 0` even with one permission row.
- If runtime task truth is stale, a permission route before child-task refresh can select zero; a later messages/children repair plus another permission route would select.

Planned response if H1 does not explain the issue:

- Add a focused runtime test for duplicate active task rows per child session.
- Keep duplicate active child-session routing fail-closed unless product policy explicitly accepts choosing one task.
- If needed, extend debug with runtime safe-task rejection reasons, not broad logs.

### H3 — Plausible but lower priority: `ChildOperatorRepair` queue status is a diagnostic false negative or coalescing blind spot

The payload says `childOperatorRepairQueued: false`, while `childOperatorEventObserved: true`. Review found the flag may only recognize completed refresh summaries with exact `Source == sse-child-operator-event` and `RoutePlan == ChildOperatorRepair`. Coalescing can rewrite the route plan, and queued-but-not-completed repair may not be represented.

Why this matters:

- Recent refreshes are all `watchdog` and selected `session.messages,session.status,permission,question`.
- Watchdog-style refreshes do not necessarily include `children`, while child-operator repair is supposed to include child task/reference truth.

Why this is not first to fix:

- Host and source panes already show valid active bindings.
- The raw permission route contains the target repeatedly.
- Even a completed permission refresh selects zero; H1 explains that without requiring a repair scheduling failure.

Planned response:

- Do not start by adding more diagnostics.
- If H1/H2 tests do not reproduce, add a narrow field for refresh apply/plan truth: queued/in-flight/completed repair and selected routes including `children`.
- Update `childOperatorRepairQueued` semantics only after a test proves it misclassifies a real routed-selection failure.

### H4 — Plausible diagnostic gap: permission route apply was discarded by operator-state revision

Runtime can record raw permission route diagnostics while passing an empty selected routed list if the operator state revision changed before apply.

Predictions:

- Internal permission-route `ApplyStatus` would be `discarded:operator-state-revision` or similar.
- Raw target presence would be true, selected count zero, and parent routed arrays unchanged.

Planned response:

- Do not add this diagnostic first.
- If H1/H2 tests fail to reproduce, expose existing route apply status in v2 debug and add a source test for discard behavior.

### H5 — Possible classification weakness: target-selected membership is not explicit

Current debug includes raw route target containment and selected count, but not whether the selected routed requests contained the clicked target.

Why it is low priority for the live payload:

- `routedSelectedRequestCount` is zero, so target-selected membership is definitely false.

Planned response:

- Add `routedSelectedContainedTarget` only if future payloads show positive selected count while parent visible/routed ids omit the clicked request.

## Next Implementation Plan

### Phase 1 — Add source-level repro tests before product fixes

1. Add a runtime test for H1:
   - Parent has one safe active child task.
   - `/permission` returns two or more pending approvals for the same child session, including the copied target.
   - Current code should reproduce target-contained / selected-zero behavior.
   - Desired behavior should be parent routed pending includes at least the first unique safe child request and debug selected count is greater than zero.

2. Add a runtime test proving mismatched child permission tool/message ids are not the rejection cause:
   - Parent task source tool/message ids differ from the child approval's tool/message ids.
   - With one raw request row, routing should still work.

3. Add a duplicate-active-task characterization test for H2:
   - Same child session appears under multiple active parent task keys.
   - Decide in the test whether this remains fail-closed with explicit diagnostic or routes once only after a policy decision. Current default: keep fail-closed for duplicate active task ambiguity.

4. Add no new live diagnostics in Phase 1 unless the tests cannot reproduce target-contained / selected-zero.

### Phase 2 — Fix the first confirmed selector bug

If H1 is confirmed, update runtime routed request selection:

- Keep strict safe child task filtering.
- For each safe child session, select all unique approval requests whose `SessionId` matches the child session instead of rejecting when there is more than one.
- Deduplicate by exact `(SessionId, RequestId)`.
- Preserve route order and existing routed interaction ordering.
- Preserve exact request-id response handling so stale duplicate clicks cannot apply to newer permissions.

Expected product effect:

- The parent/source pane will show one routed child approval at a time from the routed list.
- After approving/rejecting one exact request, refresh should expose the next pending child approval if any remain.
- The child monitor prompt remains available as a fallback/workaround.

### Phase 3 — Only if H1 is not enough, close runtime task-truth gaps

If H1 tests pass but live-shaped tests still fail:

- Test permission-route timing where permissions load before messages/children child-task truth.
- Confirm `ChildOperatorRepair` includes messages/children before permission selection in the relevant path.
- Add only narrow debug fields if needed:
  - latest route apply status,
  - runtime safe task candidate count/rejection reason,
  - child-operator repair queued/in-flight/completed status including selected routes.

### Phase 4 — Documentation and debug classification cleanup

- If selector behavior changes to allow multiple pending child approvals, update `docs/architecture/current-state.md` and `docs/reference/control-contract.md`.
- If duplicate child-session task ambiguity remains fail-closed, document that explicitly and expose a reason code only if needed.
- Keep debug v2 redaction rules unchanged.

## Validation Strategy For Implementation

Focused runtime:

```bash
dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RoutedPending|FullyQualifiedName~ChildOperator|FullyQualifiedName~PermissionDebugProjection" -m:1
```

Focused controls if routed interaction or debug payload shape changes:

```bash
dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~RoutedChild|FullyQualifiedName~ChildMonitorApprovalCopyDebugInfo|FullyQualifiedName~ApprovalActionsAndDebugCopyIgnoreStaleClickedRequestIdentity" -m:1
```

Focused Zellij if classification or host binding wording changes:

```bash
dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~PermissionDebug|FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions" -m:1
```

Repo-required fast suite:

```bash
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
```

Docs/hygiene:

```bash
git diff --check
```

Run a changed-file conflict-marker scan.

## Acceptance Criteria

- Source-level tests reproduce the live `permissionRouteContainedTarget=true` + `routedSelectedRequestCount=0` state before the fix.
- After the fix, a safe child session with multiple pending approval rows produces routed parent pending approval(s) instead of an empty routed selection.
- Unsafe/ambiguous child task routing remains fail-closed.
- Parent approval responses remain exact `(SessionId, RequestId)` scoped.
- Child monitor direct approval still works.
- No raw debug payloads, paths, command text, metadata values, or tool input/output are added.
- Fast suite passes or any failure is classified with exact rerun evidence and a clear blocker/caveat.

## Human Decisions

- None required for the default plan.
- Default policy: multiple pending approvals for one already-safe child session should be routable as distinct exact request-id approvals. Duplicate active task rows for one child session remain unsafe unless a future explicit decision changes that fail-closed policy.

## Done Ledger

- [x] Read `AGENTS.md` and verified the assigned task worktree/branch.
- [x] Cancelled push path per user instruction; no push/merge/cleanup performed.
- [x] Collected live debug evidence from three user-provided `opencode-permission-debug.v2` payloads.
- [x] Ran five read-only subagent investigation lanes.
- [x] Synthesized ranked theories and a next implementation/test plan.
- [x] Wrote this analysis-only plan file.
- [x] Added focused runtime H1/H2/mismatched-origin tests.
- [x] Implemented safe routed selection of all unique requests per safe child session.
- [x] Added bounded/redacted runtime/control debug projection fields and Zellij classification updates.
- [x] Updated current-state/control-contract docs for behavior and debug payload changes.
- [x] Validation passed: focused runtime `RoutedPending|ChildOperator|PermissionDebugProjection` filter.
- [x] Validation passed: focused controls `ChildMonitorApprovalCopyDebugInfo|stale` filter.
- [x] Validation passed: focused Zellij `PermissionDebug|MonitorApproval` filter.
- [x] Validation initially found one stale public-export allowlist expectation and one runtime shared-sidecar fanout failure that passed on exact rerun; fixed the allowlist and reran the repo fast suite successfully.
- [x] Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- [x] Validation passed: `git diff --check`.
- [x] Validation passed: changed-file conflict-marker scan.
- [x] Follow-up review blocker fixed: permission-debug export no longer acquires `_refreshSync` while holding `_diagnosticSync`.
- [x] Follow-up validation passed: focused runtime `RoutedPending|ChildOperator|PermissionDebugProjection` filter after the lock-order fix.
- [x] Follow-up validation passed: `git diff --check` and changed-file conflict-marker scan after the lock-order/status-header edits.

## Manual Blocker And Bypass Ledger

- No manual blocker for source-level implementation.
- Manual GUI/live proof remains operator-owned and should not be agent-run unless explicitly authorized for that exact launch.
