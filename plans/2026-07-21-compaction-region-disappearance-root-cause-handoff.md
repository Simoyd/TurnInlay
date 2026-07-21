# Compaction Region Disappearance Root-Cause Handoff

Date: 2026-07-21

Status: root mechanism confirmed from a durable Windows-host/managed-WSL incident; later-authorized narrow Runtime repair implemented and validated locally; real-provider repeated-compaction and Windows operator proof remain not run.

## Goal

Preserve the exact evidence and code mechanism behind a successful Compact whose `Compacted` region is absent from the Avalonia control, in language that remains usable after conversation compaction. Keep this defect separate from the older persistent false-busy/close-blocked symptom.

## Plain-English Root Cause

The WSL sidecar completed compaction correctly. It returned one current transcript message plus one completed archive descriptor.

The C# `OpenCodeAvalonia.Runtime` inside the Windows SampleHost then decided that some in-memory live content might be newer than the sidecar response. Its safety merge did not preserve only that possibly-new content. It retained the entire old six-message in-memory transcript, including messages that the sidecar had intentionally moved behind the archive descriptor.

The retained six-message transcript no longer matched the sidecar's authoritative one-message compacted tail. Runtime therefore changed the sidecar result from `Complete` to `Stale`. The control intentionally does not render archive descriptors while the Runtime window is `Stale`, so the `Compacted` region disappeared or never appeared.

In one sentence: **Runtime mistook a successfully compacted transcript for an incomplete refresh, kept pre-compaction rows that should have been represented by the archive, marked the completed result stale, and caused the control to hide the archive row.**

## Component Responsibility

| Component | Observed behavior | Responsibility in this incident |
| --- | --- | --- |
| Managed-WSL OpenCode sidecar | Completed summary/index work, emitted terminal idle and reconciliation, returned a complete one-descriptor window | Correct; not the defect source |
| Shared global-event hub | Selected, queued, delivered, completed, and watermarked compacted/status/reconciled events | Correct; not the defect source |
| `OpenCodeAvalonia.Runtime` in the Windows host process | Accepted terminal idle and became `Ready`, but retained the old transcript during refresh merge and rewrote `Complete` to `Stale` | **Defect owner** |
| `OpenCodeControl` | Omitted archive rows because Runtime supplied a stale window | Expected behavior for its current contract; visible symptom, not root cause |
| Zellij SampleHost shell | Hosted Runtime/control and applied normal conservative close policy | Not the transcript-state producer |

“Runtime” in this record always means the C# `OpenCodeAvalonia.Runtime` code loaded into the Windows SampleHost process. It does not mean the WSL sidecar, Avalonia control, or sample shell.

## Confirmed Incident

The most recent sanitized source-dev incident at investigation time used action token `ocac-6b2b73c2928846159b6bbce9`. The matching Windows host manifest reports:

- persisted through host sequence 975;
- no persistence failure;
- complete A-G coverage;
- no omitted or dropped ranges;
- `E-complete-to-stale` classification.

No prompt, transcript, reasoning, tool content, credential, provider identity, raw product identity, or user path is retained in this record.

### Producer and delivery proof

The managed-WSL sidecar fragment proves:

- sequence 43: terminal status set to `idle`;
- sequence 50: transcript indexing completed with `complete=true` and one descriptor;
- sequences 51-55: `session.transcript.reconciled` passed EventV2, bridge, GlobalBus, and global-route enqueue;
- sequence 56: summarize returned;
- sequences 65-67: repeated transcript-window loads returned `status=complete`, one descriptor, and one current message.

The Windows host trace proves the same idle event and reconciliation were selected and delivered through the shared hub. There is no event-loss explanation for the missing region.

### Runtime and control proof

The decisive final merge is host sequences 958-969:

1. Runtime started a transcript-window refresh with live revision 95.
2. The sidecar returned `Complete`, one descriptor, and one current message.
3. Runtime accepted the response; the live revision had not changed.
4. Runtime reported zero pending live messages and zero pending live parts.
5. Runtime nevertheless retained six messages and changed the window to `Stale` (`completeToStale=true`).
6. Runtime remained correctly `Ready`; this incident did not retain a false busy state.
7. The control applied the stale one-descriptor window with zero projected `Compacted` rows.

This proves the visible disappearance is not eventual provider failure, failed compaction, lost reconciliation, hub loss, or a control binding delay. The first bad semantic decision is the Runtime merge from a complete authoritative compacted window to a stale retained-live window.

## Exact Code Mechanism

The mechanism is in `OpenCodeRuntimeSession.MergeRefreshedSnapshotWithLiveState(...)` in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`.

1. Runtime receives a refreshed `LiveMessageSnapshot` and computes whether old in-memory live state should be preserved.
2. `ShouldPreserveLiveStateOnRefresh(...)` can activate preservation for streaming state, a terminal assistant reply not considered caught up, reasoning not considered caught up, or Runtime-owned terminal prompt state not considered caught up.
3. Once general preservation is active, the merge iterates the entire old `_liveMessages` collection. Missing non-pending messages are inserted back into the refreshed list instead of being discarded as archived history.
4. The method compares the merged list with the authoritative refreshed list. Any difference forces the transcript window to `Stale`.
5. `ProjectTranscriptWindow(...)` in Controls suppresses archive descriptors for a stale window, and `RebuildProjectedMessages(...)` removes rows absent from that projection.

The defect is the breadth and archive-unaware meaning of the preservation decision: one “refresh may not be caught up” signal causes all old transcript rows to survive, even when the sidecar has intentionally replaced those rows with a completed archive descriptor.

## Remaining Narrow Evidence Gap

The durable trace recorded the top-level merge facts but did not record which individual `ShouldPreserveLiveStateOnRefresh(...)` subcheck returned true. At the decisive merge, streaming/race and pending-message explanations are excluded by the trace: Runtime was `Ready`, the live revision was unchanged, and pending live message/part counts were zero. One of the remaining catch-up checks—terminal assistant, reasoning, or Runtime-terminal prompt state—activated broad preservation.

That missing subpredicate does **not** reopen the root mechanism: the one-message authoritative result becoming a retained six-message stale result proves the broad preservation path ran. It does constrain implementation: the repair must either reproduce the triggering subcheck deterministically or add the missing predicate facts while making the correction. Do not guess which subcheck fired from transcript content; the sanitized packet intentionally excludes that content.

## Separate Persistent-Busy Symptom

Do not conflate this root cause with the older SampleHost pane that remained `waitingfortool`/Stop for over an hour.

In this newly instrumented incident:

- Runtime accepted terminal idle with reason `ready` at host sequence 919;
- the control applied `Ready` at sequence 931;
- later control sync remained `Ready` through final sequence 975.

Therefore this incident confirms the missing `Compacted` region but does not reproduce a persistent false-busy Runtime. A close-blocked modal opened during the approximately 4.6-second real Compact can remain visible after the background state becomes Ready because the modal text is a snapshot; a newly opened modal after Ready would be a separate close-decision issue and is not proven by this packet.

## Repair Invariant

> When the sidecar returns a complete compacted window, no live revision changed during the fetch, and no pending live message or part remains, Runtime must accept the archive descriptor/current-tail partition instead of reinserting pre-compaction rows merely because a broad catch-up heuristic fired.

The repair must still preserve genuinely newer overlapping live updates and Runtime-owned synthetic terminal rows. It must not hide a real race by blindly trusting every complete response.

## Implemented Repair

After the documentation-only handoff was committed, the user explicitly authorized continuation. `MergeRefreshedSnapshotWithLiveState(...)` now treats a response as an authoritative compacted partition only when all of these facts hold together:

- the returned window is `Complete` and contains at least one archive descriptor;
- the live transcript revision did not change during the fetch; and
- no pending live SSE message or part state remains.

For that exact case, ordinary terminal-assistant and reasoning catch-up heuristics no longer activate general preservation. Runtime accepts the returned current tail and does not reinsert archived ordinary rows. This is not a broad “trust every complete response” rule: a fetch-overlapping live revision or pending SSE state retains the existing stale/preservation path. Missing Runtime-owned terminal prompt rows and their prompt pair also remain preserved, which intentionally leaves that merged window stale rather than losing Runtime-owned terminal state.

The deterministic reproducer established the previously unlogged trigger class without inspecting excluded incident content: a longer in-memory reasoning part on the shared tail message activates `HasLiveReasoningNotCaughtUpByRefresh(...)`, and the former broad path reinserted all five missing archived rows. The repair eliminates that breadth for the authoritative compacted case.

## Repair Proof

1. **Passed:** a focused Runtime test starts with a six-message pre-compaction live list whose shared tail has longer live reasoning, then receives a complete one-message tail plus one descriptor with no revision overlap or pending SSE state. The result remains `Complete`, the refreshed tail is accepted, and archived rows are not reinserted.
2. **Passed:** a descriptor-bearing focused Runtime test changes live text during a stalled fetch and proves the newer live text plus missing live row remain preserved with a `Stale` window.
3. **Passed:** a focused Runtime test proves a missing Runtime-owned interrupted row and its prompt pair remain preserved as stale local state over a complete compacted response.
4. **Passed:** a Controls test proves the accepted complete descriptor produces one visible `Compacted` row and changing the same window to `Stale` suppresses it.
5. **Passed:** solution build completed with no warnings/errors; the canonical fast suite passed 2,400 with 12 expected skips; exact-selected-sidecar `Risk=RuntimeSidecar` passed 64/64.
6. **Not run:** a new real-provider `--verify-repeated-compaction-archives` run requires explicit authorization for its two exact supplied prompts. No prompt was invented or recovered from sensitive prior evidence, and the diagnostics campaign remains at 6/50 submissions.
7. **Not run/operator-owned:** a Windows SampleHost run must confirm the reported source-dev scenario because the original manual symptom occurred in the Windows host with a managed-WSL sidecar.

The six-message reproducer failed before the production repair because the window never reached `Complete`, then passed after the merge correction. The combined focused Runtime set passed 3/3, including descriptor-bearing live overlap and Runtime-terminal preservation, and the focused Controls projection test passed 1/1.

## Decisions For Review

- **Adopted:** treat the archive-unaware broad live-state preservation in C# Runtime as the confirmed root mechanism.
- **Adopted:** accept only complete descriptor-bearing compacted windows with no fetch overlap and no pending SSE state as authoritative over ordinary catch-up heuristics.
- **Preserved alternate paths:** live-revision overlap, pending SSE state, and Runtime-owned terminal prompt rows retain the existing visible stale/preservation semantics.
- **Not adopted:** a compatibility path, retry, polling loop, timeout, forced refresh, or control-side workaround.
- **Not adopted:** treating the persistent false-busy symptom as fixed or as the same proven mechanism.

## Done Ledger

- [x] Inspect only the exact Windows and managed-WSL source-dev incident directories.
- [x] Match the newest host and sidecar fragments by action token.
- [x] Prove sidecar completion, event delivery, Runtime Ready convergence, complete-to-stale merge, and zero-row projection.
- [x] Identify the owning C# Runtime merge and explain it without sidecar/control/host ambiguity.
- [x] Preserve the unlogged subpredicate as an explicit evidence gap rather than guessing.
- [x] Preserve repair invariants and focused proof obligations without implementing a fix.
- [x] Reproduce the reasoning catch-up trigger class deterministically after later implementation authorization.
- [x] Implement the narrow authoritative compacted-window merge rule.
- [x] Prove ordinary archived rows are dropped while live overlap and Runtime-owned terminal rows remain protected.
- [x] Prove Controls renders complete descriptors and suppresses stale descriptors.
- [x] Pass solution build, canonical fast tests, and exact-selected-sidecar Runtime risk validation.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Product repair | later authorized and implemented | Runtime now accepts only the fenced complete compacted case over ordinary catch-up heuristics | no retry, timeout, polling, forced refresh, or control workaround added |
| Exact incident catch-up subpredicate | not emitted by the durable trace; reasoning trigger class reproduced deterministically | the exact sanitized manual incident remains content-blind, while the same broad-failure mechanism now has direct proof | do not infer the manual incident's excluded transcript content |
| Persistent false-busy trigger | still not reproduced by the instrumented incident | remains a separate open defect; must not expand this archive-row repair by assumption | none |
| Real-provider repeated-compaction smoke | not run; exact supplied prompts were not authorized in this continuation | no new provider/runtime/control end-to-end observation is claimed and the campaign remains 6/50 | exact-selected-sidecar risk proof and deterministic tests do not replace an authorized provider smoke |
| Windows manual repair validation | operator-owned checkpoint, not run from WSL | still required for the original host scenario | deterministic and exact-sidecar checks may precede it but do not replace it |

## Next Action

Inspect and commit the parent candidate, then hand the exact-prompt real-provider repeated-compaction run and Windows-native SampleHost scenario to the operator. Do not restart broad discovery from the provider or sidecar, and do not expand this repair into the separate persistent false-busy symptom without its own incident evidence.
