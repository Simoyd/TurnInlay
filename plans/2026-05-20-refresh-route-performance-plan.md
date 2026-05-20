# Refresh Route Performance And Streaming Fast-Path Plan

Date: 2026-05-20

Branch: `ai/stream-root-diagnostics-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan`

Status: planning handoff; do not implement in this slice.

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
- [ ] Implement route-plan refresh split.
- [ ] Replace active broad polling with event-loss watchdog.
- [ ] Defer/coalesce slow ancillary routes during streaming.
- [ ] Tune live notification max-flush policy.
- [ ] Validate with focused tests, fast suite, risk tests, and live DebugHost proof.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it in this slice | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Behavior-change approval | Moving from broad refresh to route-planned refresh | User/product acceptance of route split and watchdog behavior | This slice is plan-only | Plan preserves repair/final reconcile safety gates | User requested plan | Planned | Implement in next task when authorized |
| Desktop parity proof | Desktop used as 80% reference | Source comparison and later live validation | Desktop was researched source-only, not run | Use source-derived architecture plus OpenCodeAvalonia-specific tests | Accepted as general reference | Partial | Validate behavior with DebugHost/live diagnostics |
| Diagnostic cleanup | Avoid shipping too much temporary instrumentation | Post-fix decision: keep/reduce/remove | Cleanup depends on proof after behavior fix | Runtime gating now; cleanup pass later | Not yet decided | Open | Classify diagnostics after streaming fix lands |
| Multi-agent scalability | Avoid N x fanout CPU/API blowup | Multi-session tests and sidecar-level limits | Requires implementation | Add concurrency/coalescing tests | User raised risk | Planned | Include in behavior implementation |
