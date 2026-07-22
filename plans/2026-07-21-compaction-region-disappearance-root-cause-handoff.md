# Compaction Region Disappearance Root-Cause Handoff

Date: 2026-07-21

Status: reopened after a second durable Windows-host/managed-WSL incident proved the first repair incomplete. Direct architectural review rejected the uncommitted idle-barrier candidate, and later TUI/Desktop comparison reopened the choice between revision-fenced window replacement and a simpler paged-history/compact-region-index model. Current routing is `plans/2026-07-21-transcript-history-architecture-investigation.md`. The deterministic reproducer and uncommitted source/test edits remain preserved but unvalidated.

## Goal

Preserve the exact evidence and code mechanism behind a successful Compact whose `Compacted` region is absent from the Avalonia control, in language that remains usable after conversation compaction. Keep this defect separate from the older persistent false-busy/close-blocked symptom.

## Plain-English Root Cause

The WSL sidecar completed compaction correctly. It returned one current transcript message plus one completed archive descriptor.

The first incident showed C# `OpenCodeAvalonia.Runtime` inside the Windows SampleHost retaining an old transcript even though no live update or pending SSE state remained. The first repair correctly accepted that settled case.

The later incident exposed the missing ordering rule. Runtime began an intermediate transcript refresh while the sidecar was still upstream-busy and earlier message events were already queued but not yet applied. The live-revision fence did not see those queued events. Runtime received a complete compacted window, cleared and removed a pending archived message too early, marked the window stale, and then faulted when a later queued part event targeted the removed message. The final idle and `session.transcript.reconciled` events could no longer converge the window.

In one sentence: **Runtime treated “no event applied during this fetch” as queue settlement, merged a compacted snapshot before the ordered idle barrier, invalidated a still-needed live message, faulted on its queued part event, and left Controls with a stale descriptor window that cannot render a `Compacted` row.**

## Component Responsibility

| Component | Observed behavior | Responsibility in this incident |
| --- | --- | --- |
| Managed-WSL OpenCode sidecar | Completed summary/index work, emitted terminal idle and reconciliation, returned a complete one-descriptor window | Correct; not the defect source |
| Shared global-event hub | Preserved ordered message, status, compacted, idle, and reconciled deliveries | Correct queue; Runtime incorrectly refreshed concurrently before the queue reached its idle barrier |
| `OpenCodeAvalonia.Runtime` in the Windows host process | First incident: retained settled archive history. Latest incident: refreshed while upstream-busy, removed pending state before queued events drained, then faulted | **Defect owner** |
| `OpenCodeControl` | Omitted archive rows because Runtime supplied a stale window | Expected behavior for its current contract; visible symptom, not root cause |
| Zellij SampleHost shell | Hosted Runtime/control and applied normal conservative close policy | Not the transcript-state producer |

“Runtime” in this record always means the C# `OpenCodeAvalonia.Runtime` code loaded into the Windows SampleHost process. It does not mean the WSL sidecar, Avalonia control, or sample shell.

## First Confirmed Incident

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

## Latest Confirmed Incident And Corrected Root Cause

The latest sanitized source-dev incident is action token `ocac-7b1b333cc211458a8fc3a23a`. Its manifest persisted through host sequence 1,164 with no persistence failure, complete A-G coverage, no omitted/dropped ranges, and `E-complete-to-stale` classification.

The sidecar again behaved correctly:

- compaction completed and published `session.compacted`;
- status reached `idle`;
- transcript indexing completed with one descriptor;
- `session.transcript.reconciled` was published through the global route; and
- the transcript window returned `Complete`, one descriptor, and one current message.

The decisive host ordering was different from the first incident:

1. Message events through ordinals 177-179 were queued before `session.compacted` ordinal 180, idle/status ordinals 182-183, and reconciliation ordinal 184.
2. An intermediate FinalReconcile refresh started before that subscriber queue drained. Its live revision remained unchanged only because the queued events had not yet entered Runtime.
3. At host sequence 1,102, Runtime evaluated the complete one-descriptor/one-message window while `_upstreamBusy` was still true and two live messages plus three live parts were pending.
4. At sequence 1,107, Runtime changed `Complete` to `Stale`, retained 13 messages, and kept the descriptor non-renderable.
5. A later queued part event targeted a message the merge had removed. Runtime then published State+Error (`kind=65`) and became `Faulted`; Controls applied a stale one-descriptor window with zero `Compacted` rows.

The exact handler exception text is intentionally absent from the sanitized incident packet. The source path plus deterministic reproducer close the mechanism: `TryApplyPartUpdatedAsync(...)` returns false when the earlier merge removed its message, the event handler treats that as invalid event state, and the shared subscriber terminates. The new regression reproduced the same outcome against committed candidate `87a45b81`: Runtime became `Faulted` immediately after the late part update.

This proves the first repair was necessary but insufficient. Zero applied revision overlap is not an event-queue fence, and pending state must not be settled against a compacted snapshot while upstream remains busy.

## Deeper Cross-Channel Root Cause

The idle-barrier explanation describes the observed incident, but it is not the complete communication invariant. The selected producer already assigns synchronized message/part events a durable aggregate `seq`, writes that same value into transcript `windowRevision`, and returns it from `/transcript_window`. Both normal event routes omit the sequence before delivery. C# Runtime parses `windowRevision` but cannot relate it to the applied subscriber frontier, so it substitutes `_liveTranscriptRevision`, pending IDs, busy state, descriptor presence, and content comparisons.

The lossless hub FIFO is intact. The current architecture lacks a deterministic cut between the ordered event replica and independently fetched HTTP snapshot. `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md` preserves the detailed source-revision solution as Candidate A. `plans/2026-07-21-transcript-history-architecture-investigation.md` is current authority for deciding whether that mutable-window merge should instead be removed in favor of normal paged history plus a compact-region index.

## Exact Code Mechanism

The mechanism is in `OpenCodeRuntimeSession.MergeRefreshedSnapshotWithLiveState(...)` in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`.

1. Runtime receives a refreshed `LiveMessageSnapshot` and computes whether old in-memory live state should be preserved.
2. `ShouldPreserveLiveStateOnRefresh(...)` can activate preservation for streaming state, a terminal assistant reply not considered caught up, reasoning not considered caught up, or Runtime-owned terminal prompt state not considered caught up.
3. Once general preservation is active, the merge iterates the entire old `_liveMessages` collection. Missing non-pending messages are inserted back into the refreshed list instead of being discarded as archived history.
4. The method compares the merged list with the authoritative refreshed list. Any difference forces the transcript window to `Stale`.
5. `ProjectTranscriptWindow(...)` in Controls suppresses archive descriptors for a stale window, and `RebuildProjectedMessages(...)` removes rows absent from that projection.

The defect is the breadth and archive-unaware meaning of the preservation decision: one “refresh may not be caught up” signal causes all old transcript rows to survive, even when the sidecar has intentionally replaced those rows with a completed archive descriptor.

## Historical Narrow Evidence Gap

The durable trace recorded the top-level merge facts but did not record which individual `ShouldPreserveLiveStateOnRefresh(...)` subcheck returned true. At the decisive merge, streaming/race and pending-message explanations are excluded by the trace: Runtime was `Ready`, the live revision was unchanged, and pending live message/part counts were zero. One of the remaining catch-up checks—terminal assistant, reasoning, or Runtime-terminal prompt state—activated broad preservation.

That missing subpredicate does **not** reopen the root mechanism: the one-message authoritative result becoming a retained six-message stale result proves the broad preservation path ran. It does constrain implementation: the repair must either reproduce the triggering subcheck deterministically or add the missing predicate facts while making the correction. Do not guess which subcheck fired from transcript content; the sanitized packet intentionally excludes that content.

## Separate Persistent-Busy Symptom

Do not conflate this root cause with the older SampleHost pane that remained `waitingfortool`/Stop for over an hour.

In this newly instrumented incident:

- Runtime accepted terminal idle with reason `ready` at host sequence 919;
- the control applied `Ready` at sequence 931;
- later control sync remained `Ready` through final sequence 975.

Therefore this incident confirms the missing `Compacted` region but does not reproduce a persistent false-busy Runtime. A close-blocked modal opened during the approximately 4.6-second real Compact can remain visible after the background state becomes Ready because the modal text is a snapshot; a newly opened modal after Ready would be a separate close-decision issue and is not proven by this packet.

## Superseded Idle-Barrier Invariant

The incident established a necessary containment rule: Runtime must not settle or remove compacted pending state while the observed run remains upstream-busy. Architectural review then established that idle is not sufficient as a general freshness proof because later events may already be accepted or in transport.

The minimum replacement invariant remains unresolved at the architecture level. If complete bounded snapshots continue replacing the live transcript base, they require either an explicit source-revision relationship or another proven deterministic cut. The active alternative removes that repeated replacement: normal persisted pages hydrate under listener-first buffer/replay, while a small sidecar compact-region index supplies durable archive metadata and Controls/Runtime own page residency and virtualization. Delay, retry, polling, descriptor presence, pending disappearance, or idle alone cannot authorize either route.

## Failed-Strategy Evidence

Committed candidate `87a45b81` treats a response as an authoritative compacted partition only when all of these facts hold together:

- the returned window is `Complete` and contains at least one archive descriptor;
- the live transcript revision did not change during the fetch; and
- no pending live SSE message or part state remains.

For that exact case, ordinary terminal-assistant and reasoning catch-up heuristics no longer activate general preservation. Runtime accepts the returned current tail and does not reinsert archived ordinary rows. This is not a broad “trust every complete response” rule: a fetch-overlapping live revision or pending SSE state retains the existing stale/preservation path. Missing Runtime-owned terminal prompt rows and their prompt pair also remain preserved, which intentionally leaves that merged window stale rather than losing Runtime-owned terminal state.

That repair remains valid for the settled zero-pending case, but the latest incident proves its pending-state branch can refresh before queue settlement and fault.

The current uncommitted candidate changes the same Runtime merge directly:

- upstream idle (`_upstreamBusy == false`) becomes the required causal barrier before compacted pending-state settlement;
- while upstream is busy, a complete compacted response may remain stale but cannot clear/remove a pending archived message needed by queued events;
- after idle, a complete descriptor-backed response with no revision overlap pre-settles only ordinary pending messages/parts that are caught up in the tail or intentionally archived;
- the authoritative partition is accepted only if no genuine pending state remains; and
- Runtime-terminal prompt pairs retain their existing stale-preservation behavior.

The candidate also adds pending counts and upstream-busy state to the merge incident record. It has not been compiled or tested after the source edit. Architectural review rejects it as the final repair because it still infers freshness from idle/local state, broadly clears missing ordinary pending rows without a deterministic cut, and mutates pending tracking before one atomic candidate acceptance. Preserve the regression and diagnostics; resume architecture selection through `plans/2026-07-21-transcript-history-architecture-investigation.md`.

## Repair Proof

1. **Passed:** a focused Runtime test starts with a six-message pre-compaction live list whose shared tail has longer live reasoning, then receives a complete one-message tail plus one descriptor with no revision overlap or pending SSE state. The result remains `Complete`, the refreshed tail is accepted, and archived rows are not reinserted.
2. **Passed:** a descriptor-bearing focused Runtime test changes live text during a stalled fetch and proves the newer live text plus missing live row remain preserved with a `Stale` window.
3. **Passed:** a focused Runtime test proves a missing Runtime-owned interrupted row and its prompt pair remain preserved as stale local state over a complete compacted response.
4. **Passed:** a Controls test proves the accepted complete descriptor produces one visible `Compacted` row and changing the same window to `Stale` suppresses it.
5. **Passed:** solution build completed with no warnings/errors; the canonical fast suite passed 2,400 with 12 expected skips; exact-selected-sidecar `Risk=RuntimeSidecar` passed 64/64.
6. **Not run:** a new real-provider `--verify-repeated-compaction-archives` run requires explicit authorization for its two exact supplied prompts. No prompt was invented or recovered from sensitive prior evidence, and the diagnostics campaign remains at 6/50 submissions.
7. **Not run/operator-owned:** a Windows SampleHost run must confirm the reported source-dev scenario because the original manual symptom occurred in the Windows host with a managed-WSL sidecar.

The six-message reproducer failed before the production repair because the window never reached `Complete`, then passed after the merge correction. The combined focused Runtime set passed 3/3, including descriptor-bearing live overlap and Runtime-terminal preservation, and the focused Controls projection test passed 1/1.

8. **Failed before replacement source edit, as intended:** `CompactedWindowWaitsForIdleBarrierBeforeSettlingPendingArchivedMessage` reproduced the latest mechanism and observed Runtime `Faulted` after the late part update.
9. **Not run after replacement source edit:** no focused, build, fast, exact-sidecar, Live Smoke, or Windows proof applies to the current uncommitted replacement candidate.

## Decisions For Review

- **Adopted:** treat the archive-unaware broad live-state preservation in C# Runtime as the confirmed root mechanism.
- **Superseded as incomplete:** accepting complete descriptor-bearing windows based only on no fetch overlap and zero pending state; the check omitted the ordered upstream-idle barrier and could mutate pending state before reaching zero.
- **Superseded as final direction:** upstream idle as the freshness barrier. It remains lifecycle/finality evidence but does not establish the HTTP snapshot's relation to accepted or queued events.
- **Candidate A only:** source EventV2 transcript sequence plus transcript `windowRevision` can govern an authoritative base with durable, ephemeral streaming, and local overlays if repeated window replacement remains required.
- **Candidate A only:** typed represented/repairable/protocol/limit dispositions accompany that layered replica.
- **Adopted for investigation:** first determine whether ordinary paged persisted history plus a small compact-region index can remove repeated authoritative-window replacement and most of this merge state.
- **Preserved alternate paths:** upstream-busy, live-revision overlap, genuine remaining pending SSE state, active submitted prompts, and Runtime-owned terminal prompt rows retain stale/preservation semantics.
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
- [x] Inspect latest complete A-G incident `ocac-7b1b333cc211458a8fc3a23a` without broad filesystem search.
- [x] Identify the queued-event/early-refresh/late-part fault mechanism.
- [x] Add and run a deterministic regression that fails against committed candidate `87a45b81` with Runtime `Faulted`.
- [x] Complete direct end-to-end architectural review of producer sequence, normal event envelopes, hub FIFO, Runtime reducer, window revision, and merge ownership.
- [x] Reject incremental idle-barrier settlement and preserve the revision-fenced replacement as Candidate A.
- [x] Reopen architecture selection after bounded TUI/Desktop comparison.
- [ ] Complete the paged-history/compact-region-index investigation before selecting implementation.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Product repair | committed repair is incomplete; idle-barrier source/test edits are uncommitted, unvalidated, and rejected as final direction | current worktree preserves failed-strategy evidence but no selected product candidate | none; resume from the architecture investigation |
| Exact incident catch-up subpredicate | not emitted by the durable trace; reasoning trigger class reproduced deterministically | the exact sanitized manual incident remains content-blind, while the same broad-failure mechanism now has direct proof | do not infer the manual incident's excluded transcript content |
| Persistent false-busy trigger | still not reproduced by the instrumented incident | remains a separate open defect; must not expand this archive-row repair by assumption | none |
| Real-provider repeated-compaction smoke | user authorized up to 50 prompts, but no new run started before the requested stop | no new provider/runtime/control end-to-end observation is claimed and the campaign remains 6/50 | run only after deterministic and exact-sidecar proof is green |
| Windows manual repair validation | operator-owned checkpoint, not run from WSL | still required for the original host scenario | deterministic and exact-sidecar checks may precede it but do not replace it |

## Next Action

Begin with `plans/2026-07-21-transcript-history-architecture-investigation.md`. Prove normal message persistence/pagination across repeated compaction and determine whether a compact-region index can preserve current archive discovery/recall without repeated transcript-window replacement. Select Candidate A only if that simpler route cannot satisfy current requirements. The Windows-native SampleHost scenario remains the final operator checkpoint after a later implementation. Do not expand into the separate persistent false-busy symptom without its own incident evidence.
