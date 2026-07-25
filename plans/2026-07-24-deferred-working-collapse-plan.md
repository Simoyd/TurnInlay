# Deferred Working Collapse And Segmented Terminal Outcomes Plan

Date: 2026-07-24

Status: **implementation plan ready; production implementation, documentation, validation, and local handoff pending**

Authority: the user's 2026-07-24 behavior decisions and 2026-07-25 clean-reimplementation authorization in this task define the product behavior. Current repository authority remains `AGENTS.md`, `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and Candidate B in `plans/2026-07-21-transcript-history-architecture-plan-final.md`. This plan replaces the rejected source candidates currently left uncommitted in the task worktree; it does not revive `/turns`, transcript windows, compacted-range routes, polling, replay fallback, a second transcript body store, or a public run/segment contract.

The inherited dirty production candidate is reduction-review evidence only. It is approximately 3.6K net production lines across 18 files, has only merge-time build proof, and must not be patched, completed, or transplanted wholesale. The next implementation starts conceptually from the clean latest integrated production source at `9e088d675cf06ab089f2212447453d1cb3f6c1aa`, recorded on this task branch by merge commit `77278742b38cd529ab2aa3abb9ea7268434982c9`, preserves the tested Candidate-B coordinator behavior, and re-authors only changes independently justified below.

## Goal

Keep every message in the current agent run visible and scrollable while that run is active. Only after one authoritative terminal outcome should Runtime retrospectively group each user-prompt segment into the established collapsed `Working` presentation while leaving follow-up boundaries and the final outcome visible.

The completed shape is:

```text
Initial prompt
Working
Continued with follow-up
Follow-up prompt
Working
Final response
```

During that same active run, the shape remains raw:

```text
Initial prompt
Intermediate assistant/tool/reasoning messages
Follow-up prompt
Intermediate assistant/tool/reasoning messages
```

## Closed Acceptance Set

| ID | Required behavior |
| --- | --- |
| P1 | While the overall run is active, every current-run user prompt and every eligible assistant, reasoning, tool, and intermediate message remains ordinary top-level transcript content. No current-run `Working` disclosure exists. |
| P2 | User prompts divide chronological presentation segments. An accepted active-run follow-up does not collapse any earlier segment; collapse waits for the whole run to terminate. |
| P3 | At terminal completion, each segment renders as its user prompt, an optional collapsed `Working` disclosure containing that segment's intermediate work, and—except after the last segment—a passive `Continued with follow-up` row before the next prompt. |
| P4 | The final assistant output remains outside the final `Working` disclosure. Multiple follow-ups produce multiple `Working` disclosures only after terminal settlement. Empty segments never produce empty `Working` disclosures or orphan continuation rows. |
| P5 | Confirmed user cancellation, explicit failure, and authoritative interruption are terminal outcomes. Partial assistant text and unresolved tool/reasoning activity remain inside `Working`; the visible terminal notice remains outside it. |
| P6 | Terminal wording distinguishes agency and cause: `Response stopped by user`, `Response failed`, and `Response interrupted`. Failure detail is sanitized and bounded; cancellation never exposes raw abort exception text. |
| P7 | Recovery of a genuinely unfinished, non-resumable run closes it exactly once as interrupted, publishes the collapsed projection coherently, avoids duplicate notices and raw-message reappearance, clears in-flight state, and allows another prompt. |
| P8 | Visual detach, tab/workspace switching, control hiding, and recoverable same-route event reconnect do not terminate a run whose Runtime session continues. |
| P9 | If terminal settlement and follow-up acceptance race, the existing serialized authoritative admission/event order decides whether the prompt belongs to the current run or starts the next run. Timestamps and assistant `ParentMessageId` do not guess that decision. |
| P10 | Previously completed turns, unmarked preview-era history, revert/replay semantics, compaction archives, selected historical regions, stable expansion ownership, unread completion, copy/tool actions, and viewport anchoring remain unchanged except where the new marked current run is their direct controlled input. |
| P11 | The implementation stays internal to Core/Runtime/Controls. It adds no host-shell surface, public run manager, public sidecar internals, alternate sidecar, compatibility migration, retry/polling fallback, or Avalonia Developer Tools. |

## Terminology And Ownership

- **Overall run:** the accepted root prompt plus zero or more accepted active-run follow-ups, ending at one authoritative final response, confirmed cancellation, explicit failure, or interruption.
- **Prompt segment:** one user prompt and the chronological eligible work after it up to the next user prompt or the overall terminal outcome.
- **Run root:** the first accepted user message in the overall run.
- Runtime owns accepted run membership, terminal outcome, normalized transcript projection, compaction/recovery convergence, and sanitized terminal facts.
- Controls owns rendering the normalized rows, existing detail expansion, transcript focus/selection/scroll behavior, and passive status presentation.
- The selected sidecar remains an opaque persistence carrier. It does not own OpenCodeAvalonia presentation semantics.

## Strategy And Failure History

### Strategy generation 1 — rejected

1. **All nonterminal semantic owners:** marked every owner lacking terminal evidence as incomplete. Review disproved it because it changed old/ownerless history, split Runtime terminal supplements from classification, diverged on active tools, and left cancellation publication gaps.
2. **Rows after the latest user prompt:** kept exact latest-prompt assistant IDs ordinary. Review disproved it because active-run follow-ups moved the boundary forward and prematurely collapsed earlier live work; status-refresh cancellation could still leave stale rows.
3. **Root-cause barrier:** established that prompt chronology alone could not reconstruct whether a prompt was admitted before terminal settlement as an active-run follow-up after crash/reattach.

These attempts must be deleted from the candidate, not patched or relabeled.

### Human resolution and strategy generation 2

The user selected a materially different presentation contract:

- prompt chronology defines segments;
- the overall run, not one semantic owner or the latest prompt, defines when collapse occurs;
- all segments stay raw until one terminal outcome;
- terminal projection may contain multiple `Working` disclosures;
- cancellation, failure, and interruption are visible terminal rows;
- non-resumable crash recovery closes the unfinished run as interrupted.

Generation 2 is viable because the exact selected sidecar already provides one sufficient persisted text-part metadata dictionary. Static production-source tracing at pinned fork commit `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` proved that metadata survives prompt commit, database storage, paged message hydration, process restart, ordinary compaction, and overflow replay. No upstream source or gitlink change is planned.

### Reduction review and clean-reimplementation authorization

The accumulated dirty Runtime/Controls candidate overfit stale-event handling around complete alias lineage. Reduction review found approximately 3.6K net production lines across 18 files, including a large `OpenCodeRuntimeSession.MarkedRuns.cs` architecture and broad Controls ownership that are not required by P1-P11. The candidate remains useful only as evidence about reached callers, failure modes, and proof needs.

The authorized strategy is a clean minimal reimplementation from the latest integrated `9e088d67` production baseline. Preserve the existing Candidate-B coordinator and its tested current-submission behavior. Add only D1 persistence, prospective semantic admission, a small run projector, separate success and negative terminal predicates, cross-marker run-root paging, and the minimal Controls presentation required by the locked behavior. Re-author each retained concept independently; do not copy the dirty machinery as a starting point.

## Adopted Internal Decisions

| ID | Decision | Rationale and boundary |
| --- | --- | --- |
| D1 | Add one private text-part metadata key: `opencodeavalonia_run_root_prompt_id`. The root prompt stores its own message ID; every accepted active-run follow-up stores the same root ID. | One bounded string records both run membership and root/follow-up distinction. Physical message order continues to define segment chronology. No boolean pair, journal, database table, or public contract is needed. |
| D2 | Add the metadata to the first real text part; for a valid textless prompt, add one synthetic empty text carrier that remains invisible and is excluded from model content. | The selected sidecar persists metadata only on text parts. Do not copy prompt text, file paths, credentials, provider data, or telemetry into metadata. |
| D3 | Validate exactly one nonblank, structurally valid root ID per marked user message. Missing, malformed, or conflicting metadata for a purported new marked run fails visible: do not infer membership or hide content. Existing unmarked completed history retains the current classifier behavior. | Ambiguity must not collapse or lose transcript content. This is a narrow invalid-provenance boundary, not a compatibility migration. |
| D4 | Segment marked runs by chronological user prompts, not assistant `ParentMessageId`. Keep protocol parent relationships unchanged. | The sidecar may keep assistant ownership tied to the original prompt across follow-ups; that fact is not presentation segmentation. |
| D5 | Terminal outcomes use deterministic synthetic identities derived from run root/outcome kind; continuation identities derive from the follow-up prompt ID; `Working` identities derive from the segment prompt ID. | Stable, privacy-safe IDs make refresh/recovery idempotent and preserve expansion/viewport ownership without text matching. |
| D6 | Reuse existing Runtime terminal-message sanitization and Controls terminal-notice families. Add no icon, glyph, new role rail, card interaction, nested scroller, or dedicated action. | The UI precedent favors compact text, existing resources, and no new metaphor. |
| D7 | Build and publish one coherent Runtime baseline before notifying Controls. First preserve the existing synchronous UI-thread reconciliation; add a narrow batch/reset collection seam only if focused proof demonstrates an observable intermediate projection. | This satisfies no-raw-recovery behavior without pre-authorizing another collection abstraction. |
| D8 | After an authoritative terminal result, the settled run is behaviorally immutable. Before mutating run state, Runtime prospectively admits semantic events on the existing serialized lane using D1 and current normalized facts. Valid events for the active/new root apply; events proven to target a settled root are ignored; invalid D1 fails visible; an unknown first-seen alias without semantic proof is not admitted and cannot reopen or change the run. | Existing event order and durable/current semantic facts are sufficient. Do not build complete alias lineage, an alias registry, retired alias-to-root state, lineage cloning, or restart alias reconstruction. |
| D9 | Restart/reattach reconstructs marked membership, chronological prompt segments, and the durably knowable terminal outcome from persisted ordinary messages plus D1. A persisted successful final retains success; exact durable cancellation, failure, or interruption retains its meaning; a genuinely unfinished idle non-resumable marked run deterministically becomes interrupted. Transient aliases are neither reconstructed nor required, and snapshots remain body-free. | Persisted semantic facts, not transient transport identities, own recovery. No UI-only memory, second body store, run journal, or guessed terminal cause is allowed. |
| D10 | Reuse the existing coordinator, including only `SubmittedPromptTurnState` for the current submission. | Preserve tested Candidate-B submission/reconciliation behavior. Do not add a run-wide occurrence graph, retired alias-to-root map, or convergence cloning. |
| D11 | Perform prospective semantic admission before mutation on the existing serialized lane. Valid active/new-root events apply, settled-root events are ignored, invalid D1 fails visible, and unknown no-D1 aliases remain unadmitted until current or durable authority exists. | Admission prevents stale or ambiguous transport events from creating semantic state without requiring total alias knowledge. |
| D12 | Use negative-first terminal taxonomy with separate predicates. Explicit/durable cancellation, failure, and interruption settle without waiting for active-tool completion; unresolved work remains inside `Working`. Success still requires Ready, no busy state, no pending deltas, and no active tools. | Negative terminal authority must not be blocked by incomplete work, while success must not publish before all successful-work gates close. |
| D13 | Unmarked attached runs remain legacy/raw and are never retroactively absorbed into deferred-collapse grouping. Preserve the current ordinary active-follow-up contract unless a locked P1-P11 behavior directly requires change. | D1 is prospective provenance, not a compatibility migration or a reason to reinterpret preview-era/attached history. |
| D14 | `Working` is collapsed by default. If an actively focused nonempty text selection would be hidden by creation of a new `Working` group, expand only that selection's exact containing group and restore the selection. Focus without a nonempty selection falls back to the disclosure without expansion. | This is the only selection exception. Do not add general recursive selection ownership or broad tree reconciliation. |

No technical size/count/time limit or alternate execution route is introduced. The metadata value is one existing message ID validated by the existing bounded identifier grammar.

## Selected-Sidecar Carrier Evidence

The exact pinned source exposes `TextPartInput.metadata` as an opaque string-key/JSON-value record. The prompt service carries accepted text parts through validation and persistence; the session projector stores remaining part data as JSON; paged and exact message hydration spread it back into the response. Overflow replay copies text-part metadata before adding compaction provenance keys.

Parent integration is narrow:

1. include D1 metadata in the `prompt_async` text-part payload and optimistic normalized message;
2. retain the root ID through optimistic/authoritative prompt reconciliation;
3. add the private key to `ParseTextPartMetadata(...)`'s allowlist;
4. validate marked user-message facts before run projection;
5. reconstruct marked runs from root ID plus physical message order.

The selected sidecar remains unchanged. Exact current-RID artifact validation is still required because static source evidence does not prove the runnable artifact path.

## Retain, Rewrite, And Reject Boundary

### Retain conceptually, then re-author from the clean baseline

- D1 and its strict parser/validation rules.
- One small pure run projector over coherent normalized semantic rows.
- Cross-marker run-root paging through persisted ordinary-message authority.
- Deterministic run-root terminal messages for cancellation, failure, and interruption.
- Minimal continuation/outcome UI using existing row families.
- Successful-final unread behavior only.

### Rewrite narrowly

- Current-submission provenance and reconciliation around existing `SubmittedPromptTurnState`.
- Prospective semantic admission before mutation on the existing serialized lane.
- Separate negative-first and successful-final terminal predicates.
- Marked-run reconstruction from D1, chronological persisted messages, and durably knowable outcome facts.
- Selection preservation only for the D14 exact-containing-group case.

### Reject from the dirty candidate

- `OpenCodeRuntimeSession.MarkedRuns.cs` and its complete alias-lineage architecture.
- Run-wide occurrence graphs, retired alias-to-root maps, and lineage convergence cloning.
- Broad Controls-side D1 parsing, physical alias ownership, in-place collection reconciliation, and general recursive selection machinery.
- Any attempt to patch or transplant the accumulated dirty Runtime/Controls machinery wholesale.

Controls receives only coherent normalized semantic rows and stable display IDs from Runtime. It does not infer D1 membership, own transport aliases, or reconstruct runs.

## UI AFFORDANCE PRECEDENT BRIEF

### External and local precedent

- W3C/Avalonia status guidance supports concise status text that does not steal focus and avoids chatty/assertive announcements.
- Reliable exact ChatGPT/Claude visual precedent was unavailable and is not claimed.
- Local transcript precedent is authoritative: compact `Working`/protocol rows, existing neutral interruption and error terminal cards, left assistant rail hierarchy, one vertical transcript scroller, and density measured in text lines.

### Recommended presentation

| Meaning | Visible wording | Presentation |
| --- | --- | --- |
| Settled boundary before another prompt segment | `Continued with follow-up` | Passive one-line muted protocol-style text; transparent, borderless, non-focusable, no action/copy/disclosure. |
| Explicit user cancellation | `Response stopped by user` | Existing neutral/info terminal-notice family; selectable text and existing whole-message copy eligibility only. |
| Unexpected/non-user termination | `Response interrupted` | Existing neutral/info terminal-notice family; optional trustworthy sanitized detail. |
| Failure | `Response failed` | Existing error terminal-notice family with sanitized bounded detail and no redundant `Error:` prefix. |
| Successful final output | Existing assistant content | Ordinary assistant message outside the final `Working` disclosure. |

### Rejected presentation

- No arrows, reply/branch icons, stop glyphs, emoji, new rail color, status pill, card around every continuation, disclosure for a row with no hidden detail, dedicated copy button, or nested vertical scroller.
- Do not label cancellation as interruption, assign user agency to runtime failure, or render continuation as assistant-authored prose.

### Accessibility and density

- Passive continuation rows are not tab stops and have no hover/pointer/keyboard behavior.
- Terminal cards do not become new tab stops; existing selectable text and message-level context/copy routes remain the non-pointer path.
- Settlement does not move focus from composer, transcript selection, or disclosure controls.
- Use existing resource keys, compact spacing, wrapped text at narrow width, and current automation names matching the exact visible outcome.
- A polite live announcement may be admitted only if platform/headless evidence proves it is not duplicated by collection announcements. Assertive announcements are not planned.

## End-To-End Mechanism Map

| Producer-to-consumer edge | Current production surface | Planned disposition |
| --- | --- | --- |
| Root/follow-up submission and optimistic message | `OpenCodeRuntimeSession.SubmitPromptCoreAsync`, `BuildPromptPartPayloads`, `ApplyOptimisticSubmittedMessageAsync`, `SubmittedPromptTurnState` | Generate/preserve D1 under existing submission/state serialization while retaining only the current-submission coordinator. Failed/rejected submissions must not leave accepted run facts. |
| Prompt parser and persisted payload | `OpenCodeRuntimeSession.ProtocolParsing.ParseTextPartMetadata`, `OpenCodeTextMessagePart.Metadata` | Allowlist and validate D1; do not widen arbitrary metadata exposure. |
| Active follow-up admission and terminal race | `IOpenCodeActiveRunPromptSession`, `CanSubmitActiveRunPromptFollowUpNow`, event-application/state gates, optimistic reconciliation | Freeze root membership at accepted serialized admission. A prompt admitted after terminal settlement starts a new self-rooted run. Preserve the ordinary active-follow-up contract unless P1-P11 requires otherwise. |
| Prospective event admission | Existing serialized event-application lane plus current normalized message/part facts | Before mutation, apply valid active/new-root events, ignore proven settled-root events, fail visible for invalid D1, and leave unknown no-D1 aliases unadmitted until authority exists. Do not accumulate alias lineage. |
| Message/part/delta reduction | `ApplyLiveTranscriptMutation`, live message/part/tombstone/delta state | Recompute one marked-run projection from admitted coherent normalized facts; keep every marked active-run row ordinary and keep unmarked attached runs legacy/raw. |
| Lower-level semantic classification | `OpenCodeTranscriptSemanticClassifier` | Remove generation-1 `incompleteAssistantMessageIds`; preserve protocol/replay/summary/revert classification as the lower-level input to one run projector. |
| Current seam and baseline convergence | `OpenCodeRuntimeSession.Windowing`, three current classifier calls, `PublishLiveTranscriptBaseline` | Apply run projection consistently on initial hydration, convergence, and live publication. Historical selected-region calls retain default lower-level behavior. |
| Run crossing compaction | compact catalog/current seam acquisition, ordinary persisted message paging, replay metadata, selected region ownership | Reacquire the complete marked current-run body from existing persisted-message authority when a compact boundary intersects it; deduplicate exact physical IDs from selected historical projection. Add no second body store or route. |
| Successful final | existing terminal assistant predicates, duplicate implicit-preamble guard, busy/pending-delta/active-tool facts | Keep final output top-level; settle success only when Ready, not busy, no pending deltas, and no active tools. |
| Negative terminal outcomes | `_cancelledPromptMessageId`, `CancelAsync`, `MessageAbortedError`, Runtime failure normalization, process/session terminal ownership | Cancellation, failure, and interruption use separate negative-first predicates and bypass active-tool completion. Put unresolved work in Working and synthesize one sanitized deterministic run-root outcome. |
| Interruption/recovery | reattach idle-unfinished handling, terminal hub/process/session ownership, snapshot/import startup | Preserve exact durable negative outcomes; close only genuinely unfinished idle non-resumable marked runs as interrupted. Detach/hide/transient reconnect remains non-terminal. Repeated recovery reconstructs the same stable semantic IDs exactly once without aliases. |
| Runtime publication | `TranscriptBaseline`, combined `Messages`, state/error facts, observer notification FIFO | Publish mutually consistent transcript/state/error facts after the complete terminal projection is staged. |
| Controls projection | `OpenCodeControlViewModel.SemanticProjection`, `OpenCodeTranscriptProjectionKeys`, `OpenCodeMessageRenderState` | Consume coherent normalized rows and stable display IDs; group per-segment Working rows and render continuation/outcome metadata without parsing D1 or owning physical aliases. |
| Controls rendering | `OpenCodeTranscriptBlockViewItems`, `OpenCodeControl.axaml`, resources | Reuse established compact protocol/terminal templates with exact UI brief wording. |
| Selection and disclosure | Existing semantic projection, render state, and selectable-text focus/selection seams | Keep new Working groups collapsed. Only an actively focused nonempty selection expands its exact containing new group and is restored; focus-only falls back to disclosure without expansion. No general recursive selection mechanism. |
| Unread completion | `OpenCodeControl.UnreadOperatorInput`, final-row identity | Only a real terminal assistant output creates completed-turn unread. Continuation/cancel/failure/interruption rows do not masquerade as successful assistant completion. |
| Snapshots/autosave/import | Runtime snapshots plus selected-sidecar persisted ordinary messages | Snapshots remain body-free. Reconstruct membership, chronological segments, and durably knowable outcome from persisted metadata/messages; do not reconstruct aliases or add a second transcript body/StorageRoot run journal. |

## Implementation Sequence

### Phase 0 — Restore the authorized production baseline

- Preserve the committed plan and integration history, but restore every inherited dirty production path to its clean `9e088d67` content before implementation.
- Do not patch, copy, cherry-pick, or transplant `OpenCodeRuntimeSession.MarkedRuns.cs` or any other accumulated dirty candidate machinery.
- Use the dirty candidate only as reduction-review evidence for reached callers and test cases.
- Verify the tested Candidate-B coordinator remains intact before adding new behavior.

### Phase 1 — Land D1 and prospective semantic admission

- Add D1 to optimistic and wire prompt text parts, reconciliation, parser allowlist, and strict marked-message validation around existing `SubmittedPromptTurnState`.
- Admit semantic events before mutation on the existing serialized lane according to D8/D11; do not add alias registries or occurrence graphs.
- Prove root, multiple follow-ups, rejection/rollback, malformed/conflicting metadata, unknown no-D1 aliases, settled roots, and textless prompt carrier behavior.

### Phase 2 — Add the small projector and cross-marker root paging

- Keep the existing semantic classifier as the protocol/revert/replay/summary layer.
- Add one small pure/procedural projector over coherent normalized rows, marked run facts, and terminal outcome.
- While active, emit all marked current-run rows as ordinary presentation. Keep unmarked attached runs legacy/raw.
- At terminal, split chronologically at marked user prompts and emit per-segment Working/continuation/final outcome rows with D5 identities.
- Page ordinary persisted messages across compact markers when needed to recover the marked root prefix; deduplicate exact physical IDs against selected historical bodies.
- Preserve descriptor, summary/predecessor, revert/unrevert, retirement, selected-region, and current ordinary active-follow-up contracts.

### Phase 3 — Implement separate terminal and recovery predicates

- Evaluate explicit/durable cancellation, failure, and interruption before successful-final completion and without active-tool gating.
- Require Ready, no busy state, no pending deltas, and no active tools for successful settlement.
- Cover direct events, managed hub events, status refresh, MessageAborted, reattach, process/session terminal ownership, and command-failure recovery.
- Reconstruct D9 facts from persisted ordinary messages plus D1; never reconstruct transient aliases.
- Ensure no later semantically unadmitted event changes a settled run, and keep visual detach, hidden controls, retained runners, and transient reconnect non-terminal.

### Phase 4 — Render only the minimal continuation/outcome UI

- Pass only coherent normalized semantic rows and stable display IDs to Controls.
- Implement the approved UI brief through existing row/template/resource families and suppress empty Working/orphan continuation rows.
- Preserve role rails, copy/action permissions, automation, narrow-width wrapping, one-scroll-surface behavior, and host theme overrides.
- Apply only D14 selection behavior; reject broad D1 parsing, alias ownership, recursive selection machinery, and in-place collection reconciliation in Controls.
- Preserve successful-final unread; continuation/cancel/failure/interruption do not create successful unread.

### Phase 5 — Documentation, validation, review, and handoff

- Update `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md`.
- Update this plan's ledgers and `plans/README.md` with final evidence/status.
- Add deterministic focused Core/Runtime/Controls coverage, selected-sidecar artifact proof, and matching transcript/reconnect risk coverage.
- Complete diff, contract, secrets, generated-artifact, and completion-integrity review before the normal local task commit.

## Focused Proof Matrix

| Area | Required proof |
| --- | --- |
| Active raw projection | One prompt and multiple follow-ups retain every current-run row top-level; no `oca-working:` or continuation/outcome row appears before terminal settlement. |
| Terminal successful projection | One, two, and several segments produce exact prompt/Working/continuation ordering with one final assistant output outside Working. |
| Empty segments | Follow-up before assistant output yields no empty Working and no orphan continuation. |
| Coordinator and membership race | Existing `SubmittedPromptTurnState` remains current-submission-only. Root/follow-up metadata survives optimistic reconciliation and distinguishes accepted-before-terminal follow-up from accepted-after-terminal new root without an occurrence graph. |
| Prospective admission | Before mutation, valid active/new events apply, settled-root events are ignored, invalid D1 fails visible, and unknown first-seen/no-D1 aliases remain unadmitted until semantic authority exists. |
| Parent mismatch | Assistant parent IDs remaining on the root do not merge chronological segments. |
| Cancellation | Before text, after partial text, and during tools; all partial work moves into Working and one `Response stopped by user` remains visible. Cover SSE idle, MessageAborted, and refresh-only settlement. |
| Failure/interruption | Safe detail preserved, unsafe detail sanitized/omitted, process/session terminal interruption shown once, and reattach interruption reconstructs once. Negative outcomes bypass active-tool completion while unresolved work remains in Working. |
| Successful terminal | Success requires Ready, no busy state, no pending deltas, and no active tools; the successful final remains top-level and alone creates successful-final unread. |
| Settled-run immutability | After success, cancel, failure, interruption, or an already-present terminal outcome, later incremental events cannot reopen/change the run unless prospective semantic admission proves a distinct valid new root. No proof depends on complete alias lineage. |
| Non-terminal lifecycle | Hide/detach/workspace switch and recoverable Runtime reconnect leave the run raw and active. |
| Persistence | Exact selected-sidecar round trip through prompt commit, paged reattach, ordinary compaction, overflow replay, and repeated recovery. Restart reconstructs marked membership, chronological segments, and durable terminal meaning from ordinary messages plus D1; transient aliases are absent and unnecessary; snapshots remain body-free. |
| Compaction | Active marked run spanning one or more compact markers remains complete and raw through cross-marker root paging; terminal projection is complete; selected history has no duplicate physical rows. |
| Legacy/attached stability | Prior unmarked completed turns and unmarked attached runs remain legacy/raw, keep stable row IDs/order and revert/unrevert behavior, and are never retroactively grouped. Current ordinary active-follow-up behavior changes only where P1-P11 requires it. |
| Controls | Controls receives only coherent normalized semantic rows/stable display IDs. Exact wording, no icons/actions on continuation, terminal copy eligibility, tool detail/diagnostics/viewport stability, narrow width, and no nested scroller are preserved. |
| Selection exception | New Working groups are collapsed. An actively focused nonempty selection expands only its exact containing group and is restored; focus-only falls back to disclosure without expansion; unrelated groups stay collapsed. |
| Atomicity | Runtime observers and Controls see one coherent terminal projection; no raw-message reappearance after recovery or stale refresh. |

## Validation Route

The following route applies to the next production implementation. The merge-time solution build does not satisfy or mark complete any implementation validation item.

1. Focused deterministic Core tests for metadata round-trip/serialization and unchanged public contract shape.
2. Focused Runtime tests for admission, parsing, projection, cancellation/error/interruption, reattach, compaction crossing, malformed provenance, and direct/managed settlement callers.
3. Focused Avalonia headless Controls tests for active raw rendering, terminal segmented projection, exact notice wording, stable expansion/focus/scroll/unread/copy behavior, and narrow width.
4. `dotnet build OpenCodeAvalonia.sln -m:1`.
5. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
6. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` for exact current-RID selected-sidecar metadata and lifecycle proof.
7. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeReconnect"` because active-run reconnect continuity is directly touched.
8. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"` and `--filter "Risk=TranscriptScroll"` because transcript realization, detail regrouping, and viewport ownership are directly touched.
9. Because the change spans multiple named slow-risk areas and shared Runtime/Controls transcript infrastructure, finish with `bash scripts/run-slow-tests-with-sidecar.sh` unless an earlier failure blocks broad proof.
10. Run docs hygiene (`git diff --check`, conflict-marker scan, targeted stale wording) and final status/diff/staged/secret/generated-artifact review.

No external provider or LLM-response evaluation is authorized or needed. Interactive GUI launch is not routine validation. Windows-native UI/lifecycle proof remains an operator-owned later checkpoint and is reported as `not run` unless separately performed.

## Flat Done Ledger

- [x] Verify retained task worktree, branch, exact `09e1266c` pre-plan HEAD, and inherited 18-file dirty production candidate.
- [x] Merge latest `origin/dev` commit `9e088d67` into the task branch as `77278742`, restore the dirty evidence candidate, resolve the Windowing overlap, and pass `dotnet build OpenCodeAvalonia.sln -m:1` with two existing nullable warnings.
- [x] Record the user's final active/raw, follow-up segmentation, terminal outcome, and crash-recovery decisions.
- [x] Preserve both generation-1 failure receipts and root-cause barrier in the plan.
- [x] Complete a source-backed UI Affordance Precedent Brief.
- [x] Verify the exact selected sidecar's existing persisted text-part metadata carrier and compaction/replay round trip without initializing the submodule.
- [x] Select the generation-2 run-root metadata and chronological segment route.
- [x] Create this dated plan with the required manual ledger and plan routing entry.
- [x] Record the superseding 2026-07-25 authorization for behavioral D8 settled-run immutability and D9 persisted reconstruction without complete alias lineage.
- [x] Record reduction review: the approximately 3.6K-net/18-file dirty candidate is product-unvalidated evidence only and cannot be patched or transplanted wholesale.
- [x] Lock existing-coordinator reuse, prospective admission, negative-first terminal taxonomy, legacy/raw attached-run handling, and the exact selection exception.
- [ ] Restore inherited production paths to the clean latest integrated `9e088d67` source baseline while preserving the plan and merge commits.
- [ ] Re-author the minimal implementation without alias-lineage machinery.
- [ ] Implement and prove private run-root provenance across optimistic, persisted, paged, replayed, and reattached prompt paths.
- [ ] Implement the active-raw and terminal segmented run projector.
- [ ] Implement cancellation, failure, interruption, recovery, and terminal ordering across all current callers.
- [ ] Close compaction-crossing current-run reconstruction and exact-ID deduplication.
- [ ] Implement approved continuation/outcome presentation and accessibility behavior.
- [ ] Update current truth/contracts/reference documentation.
- [ ] Run focused, build, fast, matching risk, all-slow, and hygiene validation.
- [ ] Complete adversarial candidate review and consolidated repair if needed.
- [ ] Inspect final source/docs/tests/status/diff/staged state and create the normal local task-branch handoff commit.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Product behavior | Correct run/segment/terminal semantics | Explicit choice for follow-up timing, cancellation, failure, interruption, recovery, settled-run immutability, reconstruction, attached runs, and selection | Implementation could not infer presentation or lifecycle policy from the old classifier | No bypass; user decisions are recorded in P1-P11 and D8-D14 | Confirmed in this task, including the 2026-07-25 clean-reimplementation authorization | Clear | Implement exactly this plan from the clean latest integrated production baseline |
| Inherited dirty candidate | Minimal, reviewable implementation | Authorization to patch versus replace approximately 3.6K net production lines across 18 files | The accumulated candidate materially exceeds the required mechanism and has only merge-time build proof | No bypass; candidate is evidence only and wholesale transplant is rejected | User authorized clean reimplementation; latest `origin/dev` is now integrated at `9e088d67` | Clear; not an implementation candidate | Next implementation restores production paths to `9e088d67`, then re-authors only independently justified changes |
| Exact selected-sidecar artifact | P6-P9 persistence and recovery claims | Runnable current-RID custom sidecar and normal provisioning dependencies | Static source evidence cannot prove compiled artifact behavior | No fake/official/ambient sidecar substitute | Current repo policy already requires exact artifact proof | Pending engineering validation, not a manual blocker | Run helper-driven `Risk=RuntimeSidecar`; report exact blocker if provisioning fails |
| External provider/LLM behavior | None; response quality is not acceptance | None | Repository policy prohibits model-response evaluation tests | No bypass; deterministic provider/application proof only | Not needed | Clear | Do not contact an external provider or evaluate response meaning |
| Interactive/manual UI | Manual desktop visual/accessibility confirmation | Separate operator-owned UI checkpoint if later desired | WSL agent must not launch Windows UI or use interop; formal accessibility is later policy | Automated headless/rendering/scroll proof; no manual claim | No manual checkpoint requested | Clear for local implementation | Report manual Windows UI/accessibility as not run |
| Publication/merge/cleanup | Remote integration | Explicit later push/closeout authorization | Current request authorizes local plan/implementation only | No bypass | Not requested | Clear for local task | Keep validated work in local task commit; do not push |

Manual blocker/bypass ledger: clear for the authorized clean implementation route. The inherited dirty source has merge-time build proof only and must not be treated as the candidate to finish. Exact sidecar validation remains pending engineering work, not a bypass.

## Expansion Options

- **Public run/segment API:** excluded because Runtime and Controls can own the current behavior internally. Promote only if a concrete host caller needs normalized segment/outcome data.
- **StorageRoot run journal or second body store:** excluded because selected-sidecar persisted ordinary messages plus one private metadata key are sufficient. Promote only if exact artifact proof disproves that carrier.
- **Forked-session active-run reconstruction:** not promoted by this task. If a current controlled fork caller must fork an unfinished marked run, define fork-specific root remapping in that owning scope; do not silently generalize now.
- **Formal cross-platform screen-reader/light-theme acceptance:** excluded under current pre-RC policy. Promote through the existing accessibility/release gates.

## Decisions For Review

- D1-D7 remain unchanged.
- D8-D9 now lock behavioral settled-run immutability and persisted semantic reconstruction; neither requires complete transient-alias tracking, alias registries, retired alias-to-root maps, or restart alias reconstruction.
- D10 preserves the existing Candidate-B/current-submission coordinator only.
- D11 locks prospective semantic admission before mutation on the existing serialized lane.
- D12 locks separate negative-first and successful-final terminal predicates.
- D13 keeps unmarked attached runs legacy/raw and preserves the ordinary active-follow-up contract except where P1-P11 directly requires change.
- D14 locks the exact-containing-Working-group selection exception and rejects general recursive selection machinery.
- Reduction review rejects patching/transplanting the approximately 3.6K-net/18-file product-unvalidated dirty candidate; implementation re-authors the retained concepts from clean latest integrated `9e088d67` production source.
- No adopted technical limit, retry, polling route, compatibility migration, public run API, journal/second store, upstream/sidecar change, Developer Tools, or alternate execution path exists.
- The fail-visible invalid-provenance rule in D3/D11 is the only material safe default: ambiguous marked content remains visible and uncollapsed rather than being hidden or attached to a guessed run.

## 2026-07-25 Locked Resume Handoff

The next implementation prompt must use this authorization without rediscovering or renegotiating the mechanism:

1. Preserve the plan and integration commits, but conceptually restart production work from clean latest integrated source at `9e088d67`. The inherited approximately 3.6K-net/18-file dirty candidate has merge-time build proof only and remains rejected evidence; restore it away and do not patch or transplant it wholesale.
2. Preserve the tested Candidate-B coordinator. Reuse only existing `SubmittedPromptTurnState` for the current submission; add no run-wide occurrence graph, alias registry, retired alias-to-root map, or convergence cloning.
3. Persist and strictly validate D1. Before mutation on the existing serialized lane, prospectively admit valid active/new-root semantic events, ignore proven settled-root events, fail visible for invalid D1, and leave unknown no-D1 aliases unadmitted until authority exists.
4. Implement one small projector over coherent normalized semantic rows. Keep marked active runs raw; page across compact markers to the run root; on settlement project chronological segments, continuation rows, and the root outcome with stable IDs.
5. Evaluate explicit/durable cancellation, failure, and interruption before success and without active-tool completion. Keep unresolved work inside Working. Success requires Ready, no busy state, no pending deltas, and no active tools.
6. Restart/reattach reconstructs marked membership, chronological segments, and durable outcome meaning from persisted ordinary messages plus D1. Preserve exact durable success/cancel/failure/interruption; convert only genuinely unfinished idle non-resumable marked runs to deterministic interruption. Do not reconstruct transient aliases; snapshots stay body-free.
7. Keep unmarked attached runs legacy/raw and never retroactively absorb them into deferred-collapse grouping. Do not silently remove the current ordinary active-follow-up contract unless P1-P11 requires it.
8. Controls receives only coherent normalized semantic rows and stable display IDs. It does not parse D1 or own physical aliases. Keep new Working groups collapsed, except that an actively focused nonempty selection expands only its exact containing group and is restored; focus-only falls back to disclosure without expansion.
9. Retain only minimal continuation/outcome UI and successful-final unread. Add no public run API, journal/second store, polling/retry, compatibility migration, upstream/sidecar change, Developer Tools, or new technical limit.

This authorization resolves the prior human-decision blocker. No implementation or product-validation item is complete; the successful merge-time solution build proves only that the integrated dirty tree compiles. The current dirty source must not be treated as the candidate to finish; the next owner must first restore the authorized latest integrated production baseline, then re-author, test, document, validate, review, and create the normal implementation handoff commit.
