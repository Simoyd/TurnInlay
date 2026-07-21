# Second-Compaction Runtime Stall Investigation

Date: 2026-07-21

Status: historical reproduction and diagnostic-design record; durable diagnostics were subsequently implemented and the archive-disappearance root mechanism was confirmed in `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`; the persistent false-active Runtime trigger remains separately open.

## Goal

Reproduce the observed second-manual-compaction failure against exact selected U9 bytes with the existing real-provider Avalonia.Headless Live Smoke, preserve objective evidence, and advise on the result without implementing a repair.

## Supersession Note

The diagnostics described below as absent or proposed were later implemented by `plans/2026-07-21-compaction-incident-trace-implementation.md`. A subsequent Windows SampleHost/managed-WSL source-dev incident proved the archive-disappearance mechanism: C# Runtime broadly retained the old pre-compaction transcript over a complete compacted tail, rewrote the window to stale, and caused Controls to omit the archive row. Use `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md` for current root-cause and future-repair authority. This record remains authoritative only for the earlier reproduction campaign and the still-open persistent false-busy evidence.

## Decisions For Review

- Use the existing `--verify-repeated-compaction-archives` scenario first because it submits four bounded prompts, executes two real manual compactions, requires one region after the first compact and two after the second, and independently recalls both archives.
- Count only provider prompt submissions against the user-authorized 30-prompt ceiling. Each repeated-compaction invocation consumes four prompts; at most seven invocations (28 prompts) are authorized.
- Do not add delays, polling, retries, fallback state, product instrumentation, or a repair. Existing evidence capture and post-run read-only database inspection are allowed.

## Incident Evidence

### User-visible state

- After a second manual Compact, the second summary rendered inline rather than becoming a `Compacted` region.
- The previously committed first `Compacted` region disappeared.
- The affected pane retained the `Stop` affordance for more than one hour instead of returning to `Send`.
- Sanitized SampleHost diagnostics captured at `2026-07-21T18:50:43.0667771+00:00` reported one `waitingfortool` session, fourteen ready sessions, one faulted session, no pending SampleHost pane operation, and no active subagent slots. The affected pane visibly retained `Stop`.

### Persisted sidecar truth

The affected pane used the managed-WSL `source-dev` state store. Read-only post-termination SQLite inspection used an opaque rank (`S1`) and did not read or record prompts, message text, tool inputs, credentials, raw identifiers, provider identifiers, or workspace paths.

- `S1` was created at `2026-07-21T17:32:26Z`.
- The first manual compaction marker and completed summary were persisted at `17:32:45Z`.
- The second manual compaction marker and completed summary were persisted at `17:34:40Z`.
- The second summary was an assistant summary with terminal finish `stop`, no error, no tool part, and complete step/reasoning/text/finish parts.
- The final transcript window is `complete` at revision `124` with exactly two descriptors and one current-tail message.
- Archive ordinal 0 owns eight messages/nineteen parts; ordinal 1 owns four messages/eight parts.
- Exactly two committed manifest rows exist. Staging is empty. No maintenance row, index owner, cursor, or index state remains.
- Therefore the provider, compaction processor, archive producer, and transcript index had completed by approximately `17:34:46Z`, while SampleHost still presented the Runtime as `waitingfortool` at `18:50:43Z`.

### Code-path findings

- `OpenCodeRuntimeSession.ApplyLiveTranscriptMutation()` publishes a bounded `Stale` transcript window for each live transcript mutation and refreshes provisional compaction boundaries (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`).
- `MergeRefreshedSnapshotWithLiveState()` rewrites an otherwise complete refreshed window to `Stale` when live revision overlap, pending SSE state, or a merged-message difference remains.
- `ProjectTranscriptWindow()` deliberately omits archive descriptors and compaction-collapse boundaries while the window is `Stale` (`src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Projection.cs`).
- `RebuildProjectedMessages()` removes every existing row absent from that stale projection, which explains the first archive region disappearing and the second raw summary remaining inline (`src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`).
- `session.compacted` and `session.transcript.reconciled` both call `QueueTranscriptWindowMaterialization()`.
- Despite its `FinalReconcile` label, that method requests only `RuntimeRefreshRoute.Messages`; it does not independently refresh authoritative status. A lost, ignored, or badly ordered terminal idle edge can therefore leave Runtime active after sidecar completion.

### Last-unit delta assessment

U9 added exact predecessor-summary identity/recall and canonical rendering inside later expanded archives. It did not change live status application, final event routing, stale-window descriptor suppression, or top-level archive row identity. The exact affected U9 sidecar persisted both descriptors correctly. Current evidence therefore identifies a pre-existing Runtime convergence/presentation defect exposed during the U9 run, not an archive-producer regression introduced by U9.

## Proven Versus Open

### Proven

- The sidecar completed the second compaction and committed two independent archive descriptors.
- Runtime/SampleHost did not converge to terminal ready presentation for more than one hour.
- A stale control projection removes committed archive rows.
- Existing successful Live Smoke waits for eventual region counts and does not assert that region count remains at least one throughout the second compaction.

### Open

- Whether the failed Runtime never applied the complete U9 transcript-window response or applied it and then rewrote it to stale.
- Which exact terminal idle/status delivery or Runtime acceptance edge was absent or rejected. Runtime diagnostic windows are memory-only and were lost when the hung Windows process was terminated.
- Which original SampleHost multi-pane/shared-sidecar condition turned the reproduced transient archive disappearance into a persistent false-active state. The existing one-control Live Smoke did not reproduce that terminal stall in seven attempts.

## Next-Prompt Diagnostic Design Handoff

No diagnostic implementation is authorized or present in this record. The next prompt should choose the narrowest capture design that can distinguish the remaining Runtime paths when the persistent stall happens again.

### Existing reusable seams

- `OpenCodeControl.ExportDiagnosticSnapshotAsync(...)` already combines session summary, message/work-boundary shape, projection decisions, Runtime event/refresh history, control sync events, presentation events, and scroll events.
- `OpenCodeControl.ExportDiagnosticTraceWindowsAsync(...)` already exposes bounded Runtime trace windows with refresh summaries, live-revision overlap, pending-live counts, merge outcome, route timing, global-hub receive state, subscriber count, and event-loss classification.
- Runtime already retains bounded event and refresh queues (`MaxDiagnosticEvents = 500`) plus richer completed trace windows. These are memory-only.
- DebugHost already maps these internal snapshots into sanitized exports with local correlation tokens and redaction controls. That mapping is precedent; SampleHost must not serialize internal raw identifiers or status/error text directly.
- Zellij SampleHost's `Ctrl+Alt+Shift+D` currently captures only sample-local pane/render/process counters, copies them to the clipboard, writes no file fallback, and explicitly reports Runtime/global-hub internals as omitted.

### Minimum diagnostic packet needed on the affected pane

The capture must correlate one compact action from producer through presentation using process-local opaque tokens and monotonic sequence/timestamp facts:

1. **Compact action lifecycle:** action accepted, command request started/completed/failed, active run generation, terminal result, and whether the control still exposes Stop.
2. **Status state machine:** every safe status fact (`busy`, `idle`, waiting/tool/error classification), receipt sequence, session match, pre/post `_upstreamBusy`, pre/post public `State`, terminal-phase classification, `ObserveRunIdle` acceptance/rejection outcome, and any early-return reason.
3. **Compaction edges:** receipt/parse/delivery/application for `session.compacted` and `session.transcript.reconciled`, including event-loop generation, session match, directory match, and the refresh source/route actually queued.
4. **Refresh queue ownership:** queued source, requested kind, selected routes, coalescing count, queue/start/complete sequence, refresh/live generations, cancellation/failure reason class, and whether another refresh remained queued after completion.
5. **Transcript-window route result:** request start/finish, safe HTTP/result classification, source generation/window revision tokens, status, descriptor count, tail count, work-boundary count, parse acceptance, and exact reason a complete result was rejected or downgraded.
6. **Refresh merge decision:** started/completed live revisions, pending live message/part counts before and after, authoritative-complete-without-overlap decision, preserve-live-state reasons, merge outcome, and every predicate that rewrites a complete window to `Stale`.
7. **Runtime state at capture:** public state/busy/cancelability, `_upstreamBusy`, terminal phase, current transcript-window status/revision/descriptor count, queued refresh state, active refresh state, pending-live counts, and last accepted status/compaction/reconciliation sequences.
8. **Projection transition:** prior/new window status and descriptor count, prior/new projected Compacted-row count, projection path (`complete`, `stale`, or ineligible), rebuild/apply/append choice, and opaque identities of descriptor rows removed or restored. Raw transcript text is unnecessary.
9. **Shared global-hub fanout:** event type, hub receive sequence, subscriber count, target subscriber delivery result, bounded lane/coalescing/drop facts, session/directory match, and disconnect/reconnect generation. This is required to isolate the original multi-pane/shared-sidecar-only trigger.
10. **Producer comparison:** safe sidecar provenance plus current transcript-window status/revision/descriptor count and terminal summary/error/tool-presence facts, so a producer-complete/consumer-stale mismatch is visible before process termination without reading SQLite afterward.

### Capture and redaction requirements

- One capture must include the active pane's SampleHost state, control snapshot, Runtime trace windows, and producer comparison under one process-local correlation token map.
- Preserve relative ordering across event receipt, Runtime application, refresh, control sync, and projection; separate uncorrelated reports are insufficient.
- Exclude prompts, transcript/output text, tool inputs/outputs, credentials, auth headers, endpoints, paths, provider/account/model identifiers, raw payloads, raw status/error text, raw process arguments, and stable/raw session/message/part IDs.
- Retain only safe enums, booleans, counts, lengths, durations, generation/sequence numbers, reason classifications, and process-local opaque tokens.
- Report truncation/drop counters and the first omitted sequence for every bounded collection. A green-looking truncated capture must not claim event completeness.
- Capture must remain useful after forced process termination. The current clipboard-only, memory-only route is insufficient for the hour-long hang unless the operator manually captures before termination.

### Open human-reviewable diagnostic decisions

Do not choose these values implicitly during implementation:

- Manual hotkey export, event-defined automatic anomaly capture, or both.
- Active-pane-only capture versus a bounded all-started-pane hub/fanout summary. The original trigger may require sibling-pane context, but full per-pane transcript snapshots are unnecessary.
- Persistence destination, retention lifetime, cleanup ownership, and whether operator copy remains the only export route.
- History/event/window/report byte limits and exact below/at/above truncation behavior.
- Whether an event-defined anomaly should be `complete producer window + nonterminal Runtime`, `descriptor count regression`, `Ready + stale window`, or a conjunction; no timeout threshold should be invented merely to detect the bug.
- Whether existing DebugHost sanitization DTOs can be reused directly or need a narrower SampleHost-specific combined packet.

### Diagnostic acceptance target

On the next persistent reproduction, one sanitized capture must answer all of these without a dump or post-termination database inference:

1. Did the sidecar publish terminal idle, `session.compacted`, and `session.transcript.reconciled`?
2. Did the shared hub receive and deliver each edge to the affected Runtime instance?
3. Did Runtime accept or reject each edge, and why?
4. Which refresh routes ran, what complete window was returned, and why did Runtime remain active or stale?
5. Which exact projection transition removed the committed archive rows?
6. Were any required records truncated or dropped?

## Live Smoke Reproduction Result

Seven serial exact-U9 `--verify-repeated-compaction-archives` invocations consumed 28/30 authorized prompt submissions. No product, Runtime, Controls, upstream, or harness source changed between attempts.

| Run | Terminal | Maximum/final regions | Zero-region frames after first compact | Zero-region Ready frames | Dropped Runtime/task events |
| --- | --- | --- | ---: | ---: | --- |
| `20260721-194432492-63425ecb` | ready | 2/2 | 6 | 2 | 0/0 |
| `20260721-194520112-0105f062` | ready | 2/2 | 4 | 2 | 0/0 |
| `20260721-194603581-bb00465d` | ready | 2/2 | 5 | 3 | 0/0 |
| `20260721-194624465-38c54378` | ready | 2/2 | 3 | 1 | 0/0 |
| `20260721-194645608-3144b8d3` | ready | 2/2 | 4 | 2 | 0/0 |
| `20260721-194707670-d7345e64` | ready | 2/2 | 4 | 2 | 0/0 |
| `20260721-194728980-5473bdc1` | ready | 2/2 | 4 | 2 | 0/0 |

Every run delivered two `session.compacted` edges, two `session.transcript.reconciled` edges, and thirty `session.status` deliveries through the managed global-event route. Every run ultimately rendered and independently expanded both descriptors.

The campaign nevertheless reproduced one core incident invariant in every attempt: after the first completed descriptor existed, later live activity temporarily rebuilt the transcript with zero visible `Compacted` regions. Representative run `20260721-194520112-0105f062` recorded one region at `first-compaction-collapsed`, zero at later running and terminal/Ready frames, restoration to one after the prompt capture, and two only after the second compaction settled. The successful eventual-count wait therefore masks repeated `1 -> 0 -> 1` archive deletion, including frames where Runtime already reported Ready.

The campaign did not reproduce the original terminal divergence. Unlike the original SampleHost incident, all seven one-control runs received the complete lifecycle edge set and converged to Ready. The persistent `waitingfortool` failure remains proven by the original SampleHost/persisted-sidecar mismatch but requires the multi-pane/shared-sidecar condition or another as-yet-unisolated event-consumer condition.

## Reproduction Contract

A run reproduces the incident only when all applicable objective facts hold:

1. The first compact reaches one rendered `Compacted` region.
2. The second manual compaction begins after two additional completed prompts.
3. The Runtime remains active/non-terminal or the rendered region count regresses from one to zero instead of converging to two.
4. Persisted run-local sidecar truth shows the second summary terminal with no active tool/error and two complete committed archive descriptors, or equivalent retained Runtime diagnostics prove the complete producer state.
5. The failure is observed before the invocation timeout and is not inferred from response wording.

A normal terminal-ready run with two independently expandable archives is a non-reproduction. A provider failure, catalog mismatch, missing exact sidecar, or first-compaction failure is operationally inconclusive rather than this incident.

## Prompt Ledger

Authorized ceiling: 30 provider prompt submissions.

| Attempt | Evidence | Prompts | Cumulative | Outcome |
| --- | --- | ---: | ---: | --- |
| 1 | `20260721-194432492-63425ecb` | 4 | 4/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |
| 2 | `20260721-194520112-0105f062` | 4 | 8/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |
| 3 | `20260721-194603581-bb00465d` | 4 | 12/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |
| 4 | `20260721-194624465-38c54378` | 4 | 16/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |
| 5 | `20260721-194645608-3144b8d3` | 4 | 20/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |
| 6 | `20260721-194707670-d7345e64` | 4 | 24/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |
| 7 | `20260721-194728980-5473bdc1` | 4 | 28/30 | archive disappearance reproduced; terminal stall not reproduced; final ready with two regions |

Two authorized prompt submissions remain unused. They are insufficient for another four-prompt repeated-compaction invocation and were not spent on a different scenario.

## Validation And Evidence Ledger

- [x] Preserve sanitized user-visible and post-termination sidecar evidence.
- [x] Separate proven producer completion from the open Runtime-edge detail.
- [x] Freeze a reproduction-only, no-fix scope.
- [x] Run exact selected U9 repeated-compaction Live Smoke within 30 prompts.
- [x] Inspect objective frames/evidence and, on a hang, sanitized run-local persisted state.
- [x] Record reproduction result and advise without implementing a repair.
- [x] Run docs validation and prepare the local research handoff commit.
- [x] Preserve the next-prompt diagnostic requirements, existing seams, missing facts, redaction contract, and open limit/persistence decisions.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Runtime in-memory trace from the original process | unavailable after forced termination | prevents distinguishing complete-window non-application from later re-staling in the original run | none; persisted producer truth is retained and reproduction seeks fresh runtime evidence |
| Windows/current-RID original UI process | terminated by operator because normal close was unavailable | original live state cannot be queried further | none |
| Product repair | explicitly not authorized in this run | no source/runtime/control/upstream behavior edits may be made | none |
| Persistent false-active stall in one-control Live Smoke | not reproduced in seven attempts | exact trigger remains open; archive disappearance is independently reproduced and original sidecar-complete/Runtime-active divergence remains proven | none; do not broaden or spend the final two prompts on a non-equivalent scenario |
| Diagnostic persistence/history/scope choices | deliberately undecided for the next prompt | implementation must not invent filesystem retention, automatic triggers, all-pane breadth, or technical limits | none |

## Next Action

Use this record as the next prompt's authority for a diagnostics-only design/implementation decision. Do not begin the product repair until fresh persistent-reproduction evidence closes the Runtime edge/merge ambiguity or the user explicitly authorizes a repair with that limitation.
