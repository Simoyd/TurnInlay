# Transcript Revision-Fenced Event/Snapshot Convergence Replan

Date: 2026-07-21

Status: preserved Candidate A design after repeated failures in the same transcript event/snapshot merge mechanism. Architecture selection was subsequently reopened by `plans/2026-07-21-transcript-history-architecture-investigation.md`; this file is not current implementation authority. No implementation is authorized by this documentation work. The current uncommitted idle-barrier source/test candidate remains preserved as evidence but is rejected as the final repair direction.

## Supersession Note

Do not begin implementation from this file until the active architecture investigation proves that repeated authoritative transcript-window replacement remains necessary. The current investigation first evaluates normal persisted message pagination plus a small sidecar compact-region index and Runtime/Controls-owned virtualization. If that simpler model cannot preserve current archive requirements, this revision-fenced design remains the stronger fallback.

## Goal

Preserve the event-edge architecture while replacing heuristic transcript snapshot merging with one source-revision-fenced replica. Keep direct event-driven streaming, bounded event-triggered aggregate materialization, listener-first lossless delivery, and no managed polling/replay. Remove the need to infer causality from local revision counters, pending-ID disappearance, busy state, descriptor presence, or broad content comparisons.

## Executive Verdict

The latest incident diagnosis is correct: a transcript-window HTTP response can represent source changes whose corresponding SSE events are accepted but not yet applied by the Runtime subscriber. The current uncommitted candidate addresses that observed timing by refusing compacted pending-state settlement while `_upstreamBusy` is true, then clearing selected pending state after idle. That is useful containment evidence, not a complete invariant.

The event-edge direction is not the defect. The defect is that the selected sidecar already owns one durable transcript source revision, but the normal event envelopes discard it before Runtime receives the event. Runtime parses the matching `windowRevision` from `/transcript_window` but cannot relate that value to its applied event frontier. `MergeRefreshedSnapshotWithLiveState(...)` therefore guesses with local state and has accumulated archive-specific exceptions.

Candidate A repairs that architecture with a revisioned authoritative base plus explicit event/local overlays, not another condition inside the existing merge. The active investigation may instead remove repeated authoritative-window replacement.

## Why Event-Triggered Reconciliation Remains Correct

Event-driven convergence does not require every event body to carry every aggregate. The intended managed topology remains:

1. complete message, part, status, Todo, and session facts reduce directly for low-latency projection;
2. named edges invalidate or materialize only the aggregate they own;
3. `session.transcript.reconciled` triggers one bounded authoritative `/transcript_window` read because archive descriptors and the bounded tail are aggregate facts;
4. startup/reconnect installs one listener-first baseline; and
5. no periodic managed polling, route substitution, replay service, handler retry, or Controls/sample workaround owns correctness.

A bounded read caused by a named event is part of the primary event protocol, not a fallback. The problem is that the read and the event queue currently have no shared producer frontier.

## Producer-To-Consumer Evidence

### Producer revision already exists

- `upstream/opencode/packages/core/src/event.ts` gives synchronized EventV2 payloads a durable aggregate `seq` after projector commit.
- `upstream/opencode/packages/core/src/session/projector.ts` applies synchronized `message.updated`, message/part removal, and `message.part.updated` inside the event transaction and passes that exact `event.seq` into `TranscriptWindowProjection.touch(...)`/`refresh(...)`.
- `upstream/opencode/packages/opencode/src/session/transcript-window.ts` returns the resulting `TranscriptWindowStateTable.window_revision` as `windowRevision` in a complete bounded window.
- `SessionTranscriptIndex.runIndex(...)` verifies that the current aggregate sequence still equals the indexed `window_revision` before publishing the completed index. The complete compacted window therefore has a real source fence.

### The normal transports discard that fence

- `upstream/opencode/packages/opencode/src/event-v2-bridge.ts` maps the normal global product payload to `{ id, type, properties }`, omitting `event.seq`.
- The same bridge emits `event.seq` afterward in a separate `sync` envelope, but `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs` classifies sync variants as diagnostic-only and creates no product/source-frontier delivery.
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/event.ts` also maps filtered `/event` payloads to `{ id, type, properties }`, omitting `event.seq`.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs` parses and validates `sourceGeneration`/`windowRevision`, but Runtime uses them only to fence archive recall identity. They do not govern the live snapshot merge.

### Runtime substitutes local heuristics

- `OpenCodeGlobalEventHub.Subscriber` is a lossless single-reader FIFO. Its local connection epoch/event ordinal proves hub order but is not the sidecar transcript revision represented by an HTTP response.
- `QueueRefresh(...)` starts an independent tracked refresh loop while the product subscriber continues applying events.
- `MergeRefreshedSnapshotWithLiveState(...)` compares `_liveTranscriptRevision` captured before the HTTP read with the local value at merge. That sees only events already applied by Runtime, not accepted events still waiting in the subscriber FIFO or transport.
- Pending message/part sets, removal tombstones, longer text/reasoning checks, `_upstreamBusy`, Runtime-terminal rows, and descriptor presence are then used to infer what the response did or did not include.
- The transcript-window loader still retries the HTTP read up to three times when the local revision changes. This is completion-driven retry retained from before the event-edge handoff, not a source-revision proof.

## Confirmed Failure Chain

1. The sidecar commits synchronized transcript events and advances its transcript window revision.
2. Normal event envelopes arrive without that source sequence and queue in the Runtime subscriber.
3. An independently running HTTP materialization reads a complete window that may already include or archive facts represented by queued events.
4. `_liveTranscriptRevision` remains unchanged because those events are not applied yet.
5. Runtime treats the response as no-overlap, clears or removes pending live state based on absence from the bounded tail, or broadly reinserts old state based on content heuristics.
6. A later queued part event can target a message the snapshot merge removed.
7. `TryApplyPartUpdatedAsync(...)` returns `false` for the missing prerequisite; the caller treats every false result as malformed event state and terminally faults the subscriber.
8. The final idle/reconciled edges cannot repair the transcript because the owning Runtime boundary is already faulted.

The latest complete A-G incident `ocac-7b1b333cc211458a8fc3a23a` and deterministic `CompactedWindowWaitsForIdleBarrierBeforeSettlingPendingArchivedMessage` reproducer prove this path. The evidence remains sanitized in `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`.

## Failed-Strategy History

This mechanism has crossed the repository's repeated-failure threshold. Do not continue incremental patching without the formal mechanism replan recorded here.

| Candidate | Strategy | Result |
| --- | --- | --- |
| `8c224411` | Treat a complete no-local-overlap response as settling pending rows omitted behind descriptors | Solved the pending-marker case but inferred archive ownership from absence without a source cut |
| `87a45b81` | When a descriptor-bearing complete response has zero pending IDs and no local overlap, bypass broad terminal/reasoning catch-up preservation | Solved the settled zero-pending incident; latest incident proved queued-but-unapplied state is invisible to the fence |
| Current uncommitted candidate | Require `_upstreamBusy == false`, then pre-settle missing/caught-up compacted pending state before acceptance | Contains the observed busy incident but still uses idle as freshness, clears broadly missing ordinary pending state, and mutates tracking before establishing one atomic source-revision commit |

## Post-Event-Edge Change Disposition

| Mechanism/change | Disposition |
| --- | --- |
| Listener-first selected streams, lossless per-subscriber FIFO, exact routing, terminal boundary visibility | Keep |
| Explicit `session.transcript.reconciled` edge | Keep and make revision-identifying/result-total |
| Await summary/prune structural writers before index/reconciliation publication | Keep |
| Non-prompt observed busy-to-canonical-idle settlement | Keep as lifecycle finality, not freshness |
| Archive partition, compacted-range recall, canonical nested projection, preceding source summary, copy/lifecycle ownership | Keep; orthogonal producer/projection corrections |
| Durable compaction diagnostics | Keep; they exposed the cross-channel cut defect |
| Local live-revision/no-pending/descriptor exceptions in the generic merge | Supersede with source-revision rules |
| Three-attempt transcript-window read loop | Remove when the revisioned one-edge/one-read coordinator owns convergence |
| Boolean direct-event reducers whose `false` always becomes terminal | Replace with typed dispositions |

## Candidate A Architecture

### 1. Carry source revision on normal event deliveries

Expose the existing synchronized EventV2 aggregate sequence on both selected normal product routes:

- managed `/global/event`; and
- advanced filtered `/event`.

Use one strictly validated internal field with the same numeric/string semantics as `windowRevision`. This is a merge fence, not `Last-Event-ID`, cursor replay, persisted Runtime history, or a new public host contract.

The existing companion `sync` envelope could be converted into a sequence-only internal fence, but adding the already-known sequence to the normal event is preferred: it avoids delayed event-id correlation and keeps one product disposition per source event.

Extend the post-index reconciliation result so `session.transcript.reconciled` identifies at least the completed `sourceGeneration` and `windowRevision`. A started index must produce a visible success or failure result; the current catch-and-return-false path in `SessionPrompt.reconcileTranscript(...)` can otherwise leave an event-only consumer permanently stale.

### 2. Separate the transcript replica into explicit layers

Do not let one `_liveMessages` list represent all authorities. The Runtime transcript lane should conceptually own:

1. **Authoritative base** — latest accepted complete bounded window and its `(sourceGeneration, windowRevision)`.
2. **Durable event overlay** — synchronized whole message/part/removal facts newer than the base revision.
3. **Ephemeral streaming overlay** — non-durable `message.part.delta` text/reasoning state awaiting a whole-part boundary or settled source barrier.
4. **Local overlay** — optimistic submitted prompts and Runtime-owned terminal/import presentation rows that the sidecar cannot contain.

Existing pending maps and tombstones may be reshaped into these revision-keyed overlays. Do not add a background service, persistent event log, or second transcript store.

### 3. Install snapshots by revision, not content inference

For a complete snapshot at source revision `R`:

- validate source generation/session identity and the complete bounded contract;
- replace the authoritative base atomically;
- retire durable event overlay facts represented at or before `R`;
- replay/retain durable event overlay facts newer than `R`;
- retain local overlay facts independently; and
- reconcile ephemeral deltas only through their matching whole-part event or a proven settled source boundary.

When a baseline snapshot at `R` is installed before queued product callbacks run, synchronized callbacks at or before `R` are already represented and must be idempotent. Callbacks newer than `R` apply to the overlay. This creates the required listener-first subscriber cut without replay.

When a snapshot response is older than an already-applied durable transcript event, do not content-merge it into the base. Keep the current projection stale and let the already-observed later causal boundary own the next one-read materialization. Read completion must not create a retry loop.

### 4. Treat streaming deltas as an overlay, not base authority

`message.part.delta` is intentionally non-durable and has no aggregate sequence. It provides low-latency display, not snapshot authority. A whole synchronized `message.part.updated` or terminal settled boundary must supersede/clear the matching ephemeral overlay. If a base snapshot already represents the later whole-part revision, an earlier queued delta must not permanently append duplicate text; the later represented whole-part event/fence retires that delta overlay.

Content/timing comparisons may remain inside this narrow ephemeral overlay reconciliation where the source does not expose a delta revision. They must not authorize retaining or removing unrelated transcript rows or archive partitions.

### 5. Replace boolean event application with typed disposition

Direct transcript reduction needs at least these internal results:

- `Applied`;
- `AlreadyRepresented`;
- `NeedsTranscriptMaterialization`;
- `ProtocolViolation`; and
- `LimitViolation`.

A valid part whose prerequisite message is absent is not automatically malformed. Its source revision determines whether the event is already represented by the installed snapshot, newer but repairable, or contradictory. Invalid identity/ownership/schema remains terminal; safe missing/order gaps trigger only the named transcript lane.

### 6. Make compaction edges single-purpose

- `session.compacted`: invalidate archive admission/provisional compaction projection; do not treat an early read as final indexed authority.
- canonical `session.status idle`: close the supported run/runtime-action lifecycle; do not substitute for source revision.
- `session.transcript.reconciled`: carry the settled index revision and trigger one bounded window materialization.
- transcript-index failure: publish a typed fail-visible result rather than silently omit the terminal edge.

`_upstreamBusy` remains a valid lifecycle and ephemeral-stream-settlement condition. It is not a queue-drain or snapshot-freshness fence.

### 7. Keep one tracked exact coordinator

Reuse the existing refresh coordinator, narrowed to one transcript lane debt/result rather than adding a service:

- one causal edge marks transcript materialization pending;
- equivalent edges may coalesce while one read is active;
- one read returns one revisioned result;
- merge is pure/atomic with respect to base plus overlays;
- read completion does not self-retry; and
- replacement, reconnect generation, terminal boundary, and disposal cancel stale work through existing ownership.

## Implementation Sequence If Candidate A Is Selected

1. Discard or replace the uncommitted idle-barrier product candidate; preserve its regression as failed-strategy evidence, correcting it only to express revision-fenced acceptance.
2. Add selected-sidecar event sequence to both normal event routes and make transcript reconciliation success/failure result-total with revision identity.
3. Parse and strictly validate source transcript sequence in the C# managed and advanced event paths.
4. Introduce the minimum internal authoritative-base/durable-overlay/ephemeral-overlay/local-overlay state in `OpenCodeRuntimeSession`.
5. Convert direct transcript reducers to typed disposition and source-revision idempotency.
6. Replace `MergeRefreshedSnapshotWithLiveState(...)` with one revision-driven candidate calculation and atomic commit; remove descriptor/no-pending/broad catch-up exceptions made obsolete by the new model.
7. Remove the three-attempt transcript-window retry loop and redundant early compaction materialization.
8. Update controlled docs/tests/callers directly; no compatibility path is required for the repo-selected custom-sidecar-only preview contract.
9. Build and prove the exact committed upstream gitlink/current-RID sidecar before provider/manual claims.

## Required Deterministic Proof

1. Snapshot revision ahead of queued synchronized message/part events installs once; represented callbacks are idempotent and Runtime does not fault.
2. Snapshot revision behind an already-applied durable transcript event is not installed over the newer overlay.
3. Equal-revision complete snapshot atomically replaces base and projects descriptors.
4. Queued delta before a whole-part event already represented by the installed snapshot does not duplicate text.
5. Delta and whole-part events newer than the snapshot preserve low-latency output and later settle.
6. Rapid new prompt immediately after compaction idle/reconciliation cannot be deleted or archived by the older snapshot.
7. Reconnect baseline installs at revision `R` while accepted events queue behind `server.connected`; `<=R` events are represented and `>R` events apply.
8. Complete compacted snapshot retires archive-covered durable overlay state without losing optimistic prompts or Runtime-owned terminal rows.
9. Missing prerequisite returns `NeedsTranscriptMaterialization`; contradictory identity/schema remains terminal.
10. `session.compacted` performs no final archive read; one revision-bearing `session.transcript.reconciled` result performs exactly one.
11. Transcript-index failure emits one typed fail-visible result and creates no polling/retry.
12. No managed periodic polling, three-read completion retry, route substitution, resubscribe, replay, or Controls/sample repair appears.

## End-To-End Validation For A Later Authorized Run

- focused source tests for EventV2 sequence transport, indexed revision identity, and reconciliation failure publication;
- focused Runtime tests for the twelve cases above plus existing live-removal, optimistic-prompt, Runtime-terminal, reasoning timing, and delta growth safeguards;
- focused Controls descriptor complete/stale projection and archive materialization lifecycle proof;
- solution build and canonical fast suite;
- exact selected-sidecar `Risk=RuntimeSidecar` and every matching transcript/compaction slow risk group;
- one authorized repeated-compaction Live Smoke invocation within the retained prompt ledger; and
- operator-owned Windows SampleHost reproduction after the actual source-dev host contains the final parent commit.

No validation has been run for this documentation-only replan. Prior green evidence applies only to committed candidate `87a45b81`; the failing deterministic regression applies to that candidate; no product proof applies to the current uncommitted source edit.

## Candidate A Decisions For Review

- **Preserved across candidates:** keep event-driven live convergence; no heuristic busy/idle/content freshness proof.
- **Candidate A:** source EventV2 transcript sequence and transcript-window revision are the causal merge authority.
- **Candidate A:** authoritative base plus durable, ephemeral, and local overlays; no second service/store.
- **Candidate A:** typed reducer disposition separates represented/repairable gaps from terminal protocol violations.
- **Candidate A:** `session.transcript.reconciled` is the final indexed archive materialization edge; idle is lifecycle authority only.
- **Rejected:** the current uncommitted idle-barrier candidate as the final repair.
- **Rejected:** descriptor presence, zero pending IDs, content length, or pending disappearance as a global freshness proof.
- **Rejected:** local hub watermark/queue depth as a source snapshot fence across separate SSE and HTTP transports.
- **Rejected:** holding event application across HTTP, broad refresh after every event, polling, retry loops, replay, route substitution, or Controls/sample workarounds.

## Limits, Alternate Paths, And Safe Defaults

- No new numeric limit is selected by this replan.
- Existing bounded HTTP/event payload, identity, transcript, archive, and total transport deadlines remain unchanged pending implementation proof.
- Existing managed same-route reconnect remains transport resilience; it does not become product-state retry.
- Advanced filtered `/event` remains a coequal configured topology and must carry the same source transcript sequence semantics.
- The narrow provisional assumption is one repo-selected custom sidecar version and current-RID first-RC support; no official/ambient sidecar or legacy wire compatibility is required.

## Done Ledger

- [x] Trace EventV2 synchronized sequence from transactional projector commit into transcript `windowRevision`.
- [x] Confirm both normal event routes omit the sequence while the global sync companion retains it.
- [x] Confirm C# parses the window revision but uses local applied-state heuristics for merge freshness.
- [x] Confirm hub FIFO order is intact and the defect is the missing cross-channel source cut.
- [x] Audit post-event-edge compaction/runtime changes and separate sound producer/projection repairs from heuristic merge drift.
- [x] Identify retained completion-driven transcript-window retries and boolean reducer conflation.
- [x] Define the minimum revisioned base-plus-overlay architecture without polling/replay/new service.
- [x] Define implementation order and deterministic/end-to-end proof.
- [ ] Confirm through `plans/2026-07-21-transcript-history-architecture-investigation.md` that repeated authoritative-window replacement is still required.
- [ ] Implement; not authorized by this documentation request.
- [ ] Validate final product/upstream candidate; no candidate exists yet.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Current product candidate | uncommitted and unvalidated; rejected as final direction | must not be committed or expanded as acceptance-complete merely because the focused regression may pass | none; preserve as evidence during architecture investigation |
| Architecture selection | reopened | this candidate must not be implemented merely because its internal sequence source exists | complete `plans/2026-07-21-transcript-history-architecture-investigation.md` |
| Formal implementation authorization | not part of this documentation request | source/upstream/test changes stop at planning truth | later explicit implementation prompt after architecture selection |
| Exact selected-sidecar artifact proof | not run for a revision-fenced candidate | no runtime/provider claim exists | none; required after exact gitlink commit |
| Real-provider prompt budget | prior campaign remains 6/50; no prompts consumed by this replan | Live Smoke remains deferred until deterministic/exact-sidecar proof | none |
| Windows SampleHost proof | operator-owned/not run | original supported host scenario remains unverified after a future repair | WSL-native proof may precede but cannot replace it |
| Persistent false-busy symptom | separate incident class | excluded from this transcript revision repair unless new evidence joins the mechanisms | none |

## Next Action

Resume from `plans/2026-07-21-transcript-history-architecture-investigation.md`. First prove whether ordinary persisted message pages plus a compact-region index can preserve all current archive behavior while deleting repeated authoritative-window replacement. Return here only if Candidate A is selected after that comparison. Do not run provider smoke or broad validation before architecture selection and focused deterministic proof.

## Relevant Files

- `upstream/opencode/packages/core/src/event.ts`: synchronized aggregate sequence authority.
- `upstream/opencode/packages/core/src/session/projector.ts`: transactional transcript projection at `event.seq`.
- `upstream/opencode/packages/core/src/session/transcript-window.ts`: complete bounded window and `windowRevision` producer.
- `upstream/opencode/packages/opencode/src/event-v2-bridge.ts`: managed global product envelope currently drops sequence.
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/event.ts`: advanced filtered product envelope currently drops sequence.
- `upstream/opencode/packages/opencode/src/session/transcript-index.ts`: indexed window finality and bare reconciliation event.
- `upstream/opencode/packages/opencode/src/session/prompt.ts`: current reconciliation failure suppression/no-edge path.
- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`: lossless subscriber FIFO and sync diagnostic-only classification.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs`: parsed but unused merge revision and three-attempt local retry.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`: direct reducers, refresh coordinator, local overlays, and heuristic snapshot merge.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`: current failed-strategy reproducer and future revision-fence proof owner.
- `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`: sanitized incident evidence and failed candidate history.
