# Second-Compaction Runtime Stall Investigation

Date: 2026-07-21

Status: reproduction campaign complete; archive disappearance reproduced, persistent false-active Runtime stall not reproduced; product, Runtime, Controls, upstream, and harness behavior fixes remain explicitly out of scope until a later user instruction.

## Goal

Reproduce the observed second-manual-compaction failure against exact selected U9 bytes with the existing real-provider Avalonia.Headless Live Smoke, preserve objective evidence, and advise on the result without implementing a repair.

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

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Runtime in-memory trace from the original process | unavailable after forced termination | prevents distinguishing complete-window non-application from later re-staling in the original run | none; persisted producer truth is retained and reproduction seeks fresh runtime evidence |
| Windows/current-RID original UI process | terminated by operator because normal close was unavailable | original live state cannot be queried further | none |
| Product repair | explicitly not authorized in this run | no source/runtime/control/upstream behavior edits may be made | none |
| Persistent false-active stall in one-control Live Smoke | not reproduced in seven attempts | exact trigger remains open; archive disappearance is independently reproduced and original sidecar-complete/Runtime-active divergence remains proven | none; do not broaden or spend the final two prompts on a non-equivalent scenario |

## Next Action

Validate and commit this reproduction-only record, then advise on the reproduced archive deletion and the still-open multi-pane/shared-sidecar trigger without implementing a fix.
