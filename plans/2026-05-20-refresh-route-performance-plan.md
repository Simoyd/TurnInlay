# Refresh Route Performance And Streaming Fast-Path Plan

Date: 2026-05-20

Branch: `ai/refresh-route-routing`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-refresh-route-routing`

Status: sidecar-level slow-lane limiter implemented and fast-suite validated; live sidecar proof remains blocked; not pushed or merged.

## Goal

Fix the remaining streaming cadence problem and audit OpenCodeAvalonia's refresh/API usage so runtime calls happen only where they are needed, when they are needed.

This is not only a one-off fix for `work-boundary`. The work must produce a route-plan model that prevents future broad-refresh regressions as more sessions and agents run concurrently.

## Research Inputs Already Captured In Repo

Use these as required context before implementation:

- `plans/2026-05-20-streaming-cadence-research-brief.md`
  - Preserves the current live timing evidence, Desktop comparison, current fanout map, upstream route-cost research, and proposed route-plan direction.
- `plans/2026-05-20-streaming-root-cause-diagnostics-plan.md`
  - Captures upstream-plus-product diagnostics, artifact-proof requirements, and validation ledgers.
- `docs/playbooks/debug-host-live-diagnostics.md`
  - Captures how to gather retained-window and diagnostic-snapshot proof.
- `docs/architecture/current-state.md`
  - Captures the current implementation truth and diagnostic-sidecar state.

Current distilled evidence:

- Live SSE/protocol deltas exist and apply fast.
- Avalonia projection/render/scroll does not currently show the one-second bottleneck.
- Broad runtime refresh fanout overlaps active streaming.
- `work-boundary` / `/session/{id}/turns` dominates refresh timing at roughly `1.7s` to `2.0s` in the repro.
- `session.messages` is materially cheaper than `work-boundary` but still not needed for every live delta when SSE is healthy.
- First-party OpenCode UI appears to use event reduction as the live transcript path and does not repeatedly broad-refresh during token streaming.

## Non-Goals

- Do not add fake typewriter smoothing as the primary fix.
- Do not hide upstream/provider burstiness by synthesizing text that did not arrive.
- Do not remove final reconciliation, event-loss recovery, approval/question correctness, stale-refresh protection, or fail-closed behavior.
- Do not use sample-host-only workarounds for reusable runtime/control behavior.
- Do not widen public host APIs unless internal diagnostics and route planning cannot satisfy the requirement.

## Performance Principles To Lock In

1. **Live events are the transcript fast path.**
   - Successful `message.part.delta`, `message.part.updated`, and `message.updated` handling should render transcript changes without waiting for broad route fanout.
2. **Refreshes must be route-planned, not all-route by default.**
   - Each refresh trigger must state exactly which data it needs and why.
3. **Slow ancillary data must not sit in the active streaming critical path.**
   - `work-boundary`, children/catalog, and most session metadata belong in slow reconcile lanes unless a specific event requires them.
4. **Polling is a fallback, not the normal healthy-stream path.**
   - Healthy SSE should suppress broad running polling; watchdog repair should replace fixed 250ms full fanout.
5. **Scalability must be explicit.**
   - Multiple active sessions/agents must not multiply into `N x full fanout x polling interval`.
6. **Diagnostics remain metadata-only and bounded.**
   - No raw prompts, outputs, tool data, auth, paths, provider/model/account names, raw payloads, or stable content hashes.

## Required Route Audit

Before behavior changes, inventory every current refresh trigger and route use in `OpenCodeRuntimeSession` and related runtime classes.

For each trigger, record:

- source event or timer;
- current refresh kind;
- routes called;
- state fields updated;
- whether the state is needed for live transcript text, operator safety, navigation/catalog, projection/collapse, recovery, or final reconciliation;
- whether Desktop/first-party UI does a similar call on the active path;
- proposed route plan;
- correctness risk if deferred;
- validation needed.

Known current routes to classify:

| Route / data | Current use | Active streaming target |
| --- | --- | --- |
| `/session/{id}/message` | Transcript snapshot/recovery | Fast repair only; not per healthy delta. |
| `/session/{id}` | session info/title/share/revert metadata | Defer except explicit info/title/lifecycle actions. |
| `/session/status` | global status repair | Use SSE status first; targeted fallback/watchdog. |
| `/permission` | operator approvals | Targeted on permission events/waiting state. |
| `/question` | operator questions | Targeted on question events/waiting state. |
| `/session/{id}/todo` | task progress | Event-driven or low-frequency while relevant; not transcript text path. |
| `/session/{id}/children` | child sessions/navigation | Slow/background reconcile. |
| `/session/{id}/turns` / `work-boundary` | authoritative turn/compaction boundaries | Defer while actively streaming; reconcile after idle/terminal/compaction-sensitive events. |

## Proposed Implementation Phases

### Phase 1: Route Plan Model And Audit Tests

- Add a narrow internal representation for route plans, such as:
  - `LiveEventOnly`;
  - `FastTranscriptRepair`;
  - `TargetedStatus`;
  - `TargetedApprovalQuestion`;
  - `TaskProgress`;
  - `SlowReconcile`;
  - `FinalReconcile`.
- Map every refresh trigger to one of these plans.
- Add tests proving common streaming events do not select slow routes.
- Add diagnostics for route plan selected, skipped routes, skip reasons, and request counts.

### Phase 2: Remove Broad Active Streaming Fanout

- Disable fixed 250ms all-route polling when SSE is healthy.
- Replace with event-loss watchdog:
  - while running and useful SSE/status events are arriving, do not poll;
  - if useful events go silent past threshold, run one `FastTranscriptRepair` and back off;
  - on reconnect/gap/parse failure/apply failure, repair immediately.
- Ensure successful live deltas do not coexist with continuous broad fanout.
- Keep final/idle reconciliation.

### Phase 3: Defer And Coalesce Slow Ancillary Routes

- Remove `work-boundary` from active streaming refresh paths.
- Preserve prior authoritative boundaries and local provisional compaction boundaries while streaming.
- Schedule `/turns` after idle/terminal/compaction-sensitive events.
- Move children/catalog/session info into slow reconcile lanes.
- Add sidecar-level concurrency limits for slow lanes so many agents do not all fan out simultaneously.

### Phase 4: Live Delta Notification Flush Policy

- Keep char-threshold coalescing but add a true max live flush interval.
- Flush first assistant text immediately.
- Flush terminal/full updates immediately.
- Measure and cap notification rate so UI stays responsive without per-character dispatcher spam.

### Phase 5: Validation Against Desktop-Informed Behavior

- Re-run live DebugHost repro.
- Compare retained diagnostics against first-party client expectations:
  - event stream drives transcript;
  - broad sync happens on lifecycle/recovery/final reconcile;
  - no repeated `/turns` while streaming.
- Keep OpenCodeAvalonia-specific correctness gates where Desktop is less strict.

## Diagnostic Code Strategy

Current diagnostic code should remain for now, but it must stay gated and reviewed before integration/release.

### Why Keep It Temporarily

- It is the only reason we can distinguish:
  - upstream/provider burstiness;
  - route fanout timing;
  - runtime apply/notify timing;
  - control render/layout timing;
  - artifact provenance.
- The next behavior change needs before/after proof.
- Removing it now would make the performance fix speculative.

### Current Risk Assessment

| Risk | Current mitigation | Residual concern | Plan |
| --- | --- | --- | --- |
| Runtime overhead when diagnostics are disabled | Debug/internal options and sidecar env gate are disabled by default | Some branch checks and code complexity remain | Measure overhead in fast tests; prune after fix if not needed. |
| Runtime overhead when diagnostics are enabled | Bounded aggregate summaries and ring buffers | Diagnostic mode can still add CPU/memory | Accept for DebugHost proof; never enable by default in normal hosts. |
| Privacy/content leakage | Metadata-only fields; raw payload export disabled; stable text hashes disabled; strict DebugHost sanitization | New fields can accidentally expand over time | Keep redaction canaries and fail-closed allowlists. |
| Public surface creep | DTOs/options are internal/debug-host oriented | Sidecar private route exists when env enabled | Keep route private, auth-protected, env-gated, and out of public SDK/OpenAPI. |
| Source complexity | Diagnostics span upstream, runtime, control, DebugHost, tests | Can make future maintenance harder | Add cleanup decision after streaming fix lands. |
| Shipping temporary diagnostics | Instrumentation may be more than product needs | Release surface should be lean | Before RC/integration closeout, classify each diagnostic as keep, reduce, or remove. |

### `#if` / Feature Flag Decision

- Do **not** introduce broad `#if DEBUG` compilation fences as the first move.
  - They make tests and release behavior diverge.
  - They can hide regressions in the exact runtime path we need to prove.
- Prefer runtime/internal gating:
  - upstream env flag `OPENCODE_AVALONIA_STREAM_DIAGNOSTICS`;
  - DebugHost/internal diagnostics enablement;
  - private authenticated sidecar route disabled by default;
  - lease identity includes diagnostic mode so diagnostic and non-diagnostic sidecars do not mix.
- After the streaming performance fix, hold a cleanup pass:
  - keep small aggregate counters that are useful permanent health diagnostics;
  - remove or narrow raw event rings and one-off proof fields;
  - keep provenance proof only where it protects sidecar correctness;
  - keep redaction tests for any remaining export.

## Acceptance Criteria

- During healthy active streaming, retained diagnostics show no repeated `work-boundary` calls in the active transcript path.
- `StreamingDeltaActiveRefreshOverlapCount` drops substantially, ideally near zero outside explicit repair/reconcile windows.
- Live notification gaps stay within the selected flush budget unless upstream/protocol gaps exceed that budget.
- `session.messages` repair runs only for explicit repair/final/reconnect/watchdog cases, not every healthy delta/tick.
- `/turns` runs after idle/terminal or explicit compaction-sensitive events and updates authoritative boundaries without disrupting live text.
- Permission/question/todo states still update promptly when their specific events occur.
- Multi-session tests prove request counts and slow-lane concurrency remain bounded.
- Existing stale-refresh, tombstone, live revision, optimistic user row, snapshot synchronization, and diagnostics redaction tests still pass.

## Validation Plan

- Focused runtime tests:
  - live delta does not trigger broad fanout;
  - active streaming skips `work-boundary`;
  - failed apply triggers fast transcript repair;
  - reconnect/gap triggers repair;
  - idle/terminal triggers final slow reconcile;
  - permission/question events trigger targeted routes;
  - multiple active sessions share bounded slow-lane concurrency.
- Focused control tests:
  - live notifications still project/render text promptly;
  - no visual regression in transcript scroll/follow behavior.
- Diagnostics tests:
  - route-plan summaries, skipped-route reasons, watchdog triggers, and slow-lane queue depth export safely.
- Suite validation:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
  - `Risk=TranscriptScroll`.
  - Matching runtime/sidecar risk groups touched by the implementation.
- Live proof:
  - run DebugHost with the instrumented current-RID sidecar;
  - send the same streaming prompt;
  - export `/debug/diagnostic-windows/latest` and diagnostic snapshot;
  - compare before/after route counts, refresh fanout, live notify gaps, and visible render timing.

## Done Ledger

- [x] Preserved prior streaming cadence research in `plans/2026-05-20-streaming-cadence-research-brief.md`.
- [x] Created this route-performance implementation plan.
- [x] Added diagnostic-code risk and keep/remove strategy.
- [x] Implemented first-pass internal route-plan refresh split with route masks, queued union coalescing, and metadata-only route-plan diagnostics.
- [x] Replaced active broad polling with a delayed transcript-repair watchdog for running sessions.
- [x] Deferred children/catalog/session-info away from fast transcript repair; failed live delta repair uses `session.messages` plus status, while snapshot-style message fallback, submitted-prompt repair for sessions with known/imported authoritative boundaries, and idle/terminal/compaction-sensitive reconciliation update `/turns` for boundary correctness.
- [x] Added a real delayed live-delta flush timer so small real deltas flush within the bounded interval without synthetic text.
- [x] Added focused fake-server tests for live-delta no-fanout, failed-delta fast repair, busy status no-todo fast repair, permission/question targeted routing, todo targeted routing, and coalesced targeted route masks.
- [x] Fixed review blockers for reconnect/watchdog operator-safety repair, watchdog keepalive during state-transition races, runtime-action route plans, delayed live-delta flush timer identity, DebugHost diagnostic fixtures, route-plan diagnostic tests, and stale current-state wording.
- [x] Fixed second-review blockers for watchdog restart-on-completion keepalive, session-info-only runtime action capability recomputation, and pending streaming flush drain before session disposal.
- [x] Added a sidecar/endpoint-scoped slow-lane limiter for `session.info`, `todo`, `children`, and `work-boundary` routes, with metadata-only diagnostics and focused multi-session proof that operator-safety routes bypass the limiter.
- [x] Fixed final review blockers for same-session operator visibility during in-flight slow refreshes and recoverable snapshot capture after completed transcript/status repair.
- [x] Fixed stale non-null operator-state overwrite by requiring approval/question refresh results to match the operator revision captured at refresh start.
- [x] Fixed successful local approval/question reply and question rejection to advance operator-state revision, clear matching live pending state, and preserve queued targeted repair.
- [x] Validate with full fast suite and matching focused tests; live DebugHost/current-RID proof remains blocked by environment prerequisites.

## 2026-05-20 Implementation Validation Notes

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "SuccessfulLiveDeltaDoesNotTriggerBroadRefreshFanout|FailedLiveDeltaTriggersFastTranscriptRepairOnly|PermissionEventsUseOperatorSafetyRoutesWithoutTranscriptFanout|TodoEventsUseTaskProgressRouteOnlyWhenPayloadNeedsFallback"`: passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "RuntimeRecoversAuthoritativeTurnsAfterTransientInvalidFacts|RuntimeClearsPriorWorkBoundariesWhenTurnsRouteBecomesUnsupported|SuccessfulLiveDeltaDoesNotTriggerBroadRefreshFanout|FailedLiveDeltaTriggersFastTranscriptRepairOnly"`: passed after restoring boundary repair for message snapshot refreshes.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "RefreshDefersRouteCapabilityChangesUntilSerializedApply|TodoEventsUseTaskProgressRouteOnlyWhenPayloadNeedsFallback|BusyStatusFastRepairDoesNotFetchTodo|FailedLiveDeltaTriggersFastTranscriptRepairOnly|CoalescedTargetedRoutesDoNotEscalateToAllRoutes"`: passed after moving the serialized route-capability test from busy status to a slow route that intentionally includes `/todo`, keeping busy status as fast transcript repair.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "SubmittedPromptInvalidCurrentTurnDoesNotDropPriorCompletedBoundaries|SuccessfulLiveDeltaDoesNotTriggerBroadRefreshFanout|FailedLiveDeltaTriggersFastTranscriptRepairOnly|BusyStatusFastRepairDoesNotFetchTodo"`: passed after preserving submitted-prompt boundary repair without adding `/todo` to fast repair.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "AutosaveEnabledWritesAtRecoverableBoundariesOnly|AutosaveRetentionAppliesAcrossSessionDirectories|RefreshDefersRouteCapabilityChangesUntilSerializedApply"`: passed after gating autosave snapshots to meaningful recoverable routes.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `301` passed.
- `dotnet build OpenCodeAvalonia.sln`: failed/blocked after runtime compilation when sample projects invoked sidecar ensure and upstream Web UI build failed under Node.js `18.19.1`; Vite requires Node.js `20.19+` or `22.12+`, producing `crypto.hash is not a function`.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "OperatorReplyKeepsWatchdogAliveUntilBusyStateIsVisible|ReconnectRepairIncludesOperatorSafetyRoutesWithoutSlowFanout|RuntimeActionRefreshUsesActionSpecificCapabilityRoutes|StreamingDeltaFlushDoesNotStrandSubThresholdCharacters|DiagnosticRefreshSummariesIncludeSafeRoutePlanMetadata|RefreshDefersRouteCapabilityChangesUntilSerializedApply|BusyStatusFastRepairDoesNotFetchTodo|FailedLiveDeltaTriggersFastTranscriptRepairOnly|CoalescedTargetedRoutesDoNotEscalateToAllRoutes"`: passed, `9` passed.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`: passed, `1` passed.
- First rerun of `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"` failed in `AutosaveRetentionAppliesAcrossSessionDirectories`; root cause was reconnect/operator-safety repair autosaving an empty snapshot before initial full refresh. The fix narrowed static autosave capture for coalesced transcript reconnect repair while preserving dynamic capture when an operator request is actually discovered.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "AutosaveRetentionAppliesAcrossSessionDirectories|ReconnectRepairIncludesOperatorSafetyRoutesWithoutSlowFanout|OperatorReplyKeepsWatchdogAliveUntilBusyStateIsVisible|DiagnosticRefreshSummariesIncludeSafeRoutePlanMetadata"`: passed, `4` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `306` passed.
- First run of `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: failed in `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.SubmitPromptAsyncRejectsBlockedSessionStates(state: Faulted)` with an Avalonia headless `HeadlessUnitTestSession.Dispose()` null reference; exact rerun passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "SubmitPromptAsyncRejectsBlockedSessionStates"`: passed, `8` passed.
- Second run of `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed across Core, Runtime, Controls, DebugHost, and Zellij SampleHost fast tests.
- `git diff --check`: passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "WatchdogKeepAliveRestartsWhenPriorPollingTaskCompletesDuringRequest|OperatorReplyKeepsWatchdogAliveUntilBusyStateIsVisible|ReconnectRepairIncludesOperatorSafetyRoutesWithoutSlowFanout|ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions|DisposeDrainsPendingStreamingDeltaFlushBeforeStateLockDisposal|StreamingDeltaFlushDoesNotStrandSubThresholdCharacters|RuntimeActionRefreshUsesActionSpecificCapabilityRoutes"`: passed, `7` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "WatchdogKeepAliveRestartsWhenPriorPollingTaskCompletesDuringRequest|ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions|DisposeDrainsPendingStreamingDeltaFlushBeforeStateLockDisposal"`: passed, `3` passed after making the intentional dropped scheduled-flush cancellation explicit.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `309` passed.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`: passed, `1` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed across Core, Runtime, Controls, DebugHost, and Zellij SampleHost fast tests.
- `git diff --check`: passed.
- First run of `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SharedSlowLaneLimitsAncillaryRouteConcurrencyAcrossManagedSessions|FullyQualifiedName~OperatorSafetyRefreshBypassesSharedSlowLaneWhenAncillaryRoutesAreSaturated"`: failed because the new fake-server concurrency tracker incorrectly classified `/session/status` as a per-session slow route. Product code already kept `session.status` outside the slow lane; the test harness was narrowed to only `session.info`, `todo`, `children`, and `work-boundary`.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SharedSlowLaneLimitsAncillaryRouteConcurrencyAcrossManagedSessions|FullyQualifiedName~OperatorSafetyRefreshBypassesSharedSlowLaneWhenAncillaryRoutesAreSaturated"`: passed, `2` passed.
- First rerun of `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: failed after submit/message snapshot fallbacks were made too narrow; boundary and autosave tests proved `/turns` is still required for snapshot-style message fallback and submitted-prompt repair when prior/imported boundaries exist.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "SubmittedPromptInvalidCurrentTurnDoesNotDropPriorCompletedBoundaries|DiagnosticRefreshSummariesIncludeSafeRoutePlanMetadata"`: passed, `2` passed after making submitted-prompt repair conditional on existing/imported boundary facts.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FailedLiveDeltaTriggersFastTranscriptRepairOnly|RuntimeRecoversAuthoritativeTurnsAfterTransientInvalidFacts|RuntimeClearsPriorWorkBoundariesWhenTurnsRouteBecomesUnsupported|SubmittedPromptInvalidCurrentTurnDoesNotDropPriorCompletedBoundaries"`: passed, `4` passed after keeping failed live deltas fast while preserving snapshot-style fallback boundary repair.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `311` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed across Core, Runtime, Controls, DebugHost, and Zellij SampleHost fast tests.
- `git diff --check`: passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SameSessionOperatorEventBecomesVisibleBeforeSlowRefreshCompletes|FullyQualifiedName~WatchdogTranscriptStatusRepairCapturesRecoverableAutosaveBoundary"`: passed, `2` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `313` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed across Core, Runtime, Controls, DebugHost, and Zellij SampleHost fast tests.
- `git diff --check`: passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SameSessionStaleSlowRefreshDoesNotRestoreOlderOperatorState|FullyQualifiedName~SameSessionOperatorEventBecomesVisibleBeforeSlowRefreshCompletes|FullyQualifiedName~OperatorSafetyRefreshBypassesSharedSlowLaneWhenAncillaryRoutesAreSaturated|FullyQualifiedName~PermissionEventsUseOperatorSafetyRoutesWithoutTranscriptFanout|FullyQualifiedName~ReconnectRepairIncludesOperatorSafetyRoutesWithoutSlowFanout|FullyQualifiedName~OperatorReplyKeepsWatchdogAliveUntilBusyStateIsVisible"`: passed, `6` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `314` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed across Core, Runtime, Controls, DebugHost, and Zellij SampleHost fast tests.
- `git diff --check`: passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ApprovalReplyPreventsStaleSlowRefreshFromRestoringResolvedApproval|FullyQualifiedName~QuestionReplyPreventsStaleSlowRefreshFromRestoringResolvedQuestion|FullyQualifiedName~QuestionRejectPreventsStaleSlowRefreshFromRestoringResolvedQuestion|FullyQualifiedName~SameSessionStaleSlowRefreshDoesNotRestoreOlderOperatorState|FullyQualifiedName~SameSessionOperatorEventBecomesVisibleBeforeSlowRefreshCompletes|FullyQualifiedName~OperatorSafetyRefreshBypassesSharedSlowLaneWhenAncillaryRoutesAreSaturated|FullyQualifiedName~PermissionEventsUseOperatorSafetyRoutesWithoutTranscriptFanout|FullyQualifiedName~ReconnectRepairIncludesOperatorSafetyRoutesWithoutSlowFanout|FullyQualifiedName~OperatorReplyKeepsWatchdogAliveUntilBusyStateIsVisible"`: passed, `9` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`: passed, `317` passed after the local reply/reject stale-state regressions were added.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed across Core, Runtime, Controls, DebugHost, and Zellij SampleHost fast tests after the local reply/reject stale-state regressions were added.
- `git diff --check`: passed after the local reply/reject stale-state regressions were added.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it in this slice | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Behavior-change approval | Moving from broad refresh to route-planned refresh | User/product acceptance of route split and watchdog behavior | Implementation is in this branch but not pushed, merged, or live-sidecar proved | Route split preserves repair/final reconcile safety gates and is covered by focused fake-server tests plus fast suites | User requested implementation in this branch | Closed for local implementation scope | Keep live DebugHost/current-RID proof blocked until environment prerequisite is available |
| Desktop parity proof | Desktop used as 80% reference | Source comparison and later live validation | Desktop was researched source-only, not run | Use source-derived architecture plus OpenCodeAvalonia-specific tests | Accepted as general reference | Partial | Validate behavior with DebugHost/live diagnostics |
| Diagnostic cleanup | Avoid shipping too much temporary instrumentation | Post-fix decision: keep/reduce/remove | Cleanup depends on proof after behavior fix | Runtime gating now; cleanup pass later | Not yet decided | Open | Classify diagnostics after streaming fix lands |
| Multi-agent scalability | Avoid N x fanout CPU/API blowup | Live multi-agent/current-RID proof | This branch now implements a shared slow-lane limiter for compatible managed sessions and endpoint-keyed direct sessions, but current-RID live multi-agent proof is still blocked by the sidecar build/runtime prerequisite | Focused fake-server multi-session limiter and fast-route bypass tests; no fake live proof claimed | User raised risk and requested this closure | Locally implemented; live proof blocked | Re-run current-RID live multi-agent proof after Node/current-RID sidecar prerequisite is available |
| Full fast-suite closure | Existing route-capability expectations vs new fast route mask | Decide whether status-driven busy repair may include todo or tests should move to todo/final triggers | Follow-up implementation moved the stale test trigger to a todo-bearing route and kept busy status cheap | No broad active fanout or `/todo` in busy status fast repair | Resolved in this lane | Closed | Keep focused route tests with handoff review |
| Solution build / live sidecar proof | Build, `Risk=RuntimeSidecar`, and DebugHost live proof | Node.js 20.19+ or 22.12+ for upstream Web UI sidecar build, plus current-RID artifact proof resource | Current environment has Node.js 18.19.1; build fails in sidecar ensure before sample validation | No fake live proof used | Not yet decided | Blocked | Re-run build/live proof after Node/current-RID sidecar prerequisite is available |
