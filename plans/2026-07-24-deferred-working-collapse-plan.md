# Deferred Working Collapse And Segmented Terminal Outcomes Plan

Date: 2026-07-24

Status: **implementation plan ready; production implementation, documentation, validation, and local handoff pending**

Authority: the user's 2026-07-24 decisions in this task define the product behavior. Current repository authority remains `AGENTS.md`, `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and Candidate B in `plans/2026-07-21-transcript-history-architecture-plan-final.md`. This plan replaces the two rejected source candidates currently left uncommitted in the task worktree; it does not revive `/turns`, transcript windows, compacted-range routes, polling, replay fallback, a second transcript body store, or a public run/segment contract.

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
| D8 | Runtime owns one run-scoped lineage of every accepted root/follow-up occurrence identity and every authoritative source alias reached for those occurrences. A follow-up extends that lineage instead of replacing it. At any authoritative terminal result, Runtime retires the complete lineage and ignores later message, part, delta, removal, refresh, or replay events for those retired identities. A new root, session reset, deletion, or disposal clears the prior active lineage without affecting the retired identities still needed to reject stale events. | The user explicitly authorized this route on 2026-07-25. It fixes the reviewed failure where only the latest follow-up was protected after settlement. The lineage is internal Runtime state, not UI state, a public contract, a database, or another transcript body store. |
| D9 | Restart and reattach reconstruction use persisted ordinary messages plus D1 metadata to rebuild the complete run and its prompt/source identity lineage. A persisted successful final projects the requested segmented `Working` regions; a durable known cancellation/failure projects its exact outcome; a genuinely unfinished non-resumable run projects one deterministic `Response interrupted` outcome. Runtime rebuilds stale-event suppression from the reconstructed completed run before publishing, and Controls only renders that normalized projection. | The user explicitly authorized this recovery rule on 2026-07-25. No UI-only memory, second body store, or run journal is allowed. If an exact prior terminal cause is not durably knowable, interruption is the honest recovery outcome rather than a guessed cancellation or failure. |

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
| Root/follow-up submission and optimistic message | `OpenCodeRuntimeSession.SubmitPromptCoreAsync`, `BuildPromptPartPayloads`, `ApplyOptimisticSubmittedMessageAsync`, `SubmittedPromptTurnState` | Generate/preserve D1 under existing submission/state serialization. Failed/rejected submissions must not leave accepted run facts. |
| Prompt parser and persisted payload | `OpenCodeRuntimeSession.ProtocolParsing.ParseTextPartMetadata`, `OpenCodeTextMessagePart.Metadata` | Allowlist and validate D1; do not widen arbitrary metadata exposure. |
| Active follow-up admission and terminal race | `IOpenCodeActiveRunPromptSession`, `CanSubmitActiveRunPromptFollowUpNow`, event-application/state gates, optimistic reconciliation | Freeze root membership at accepted serialized admission. A prompt admitted after terminal settlement starts a new self-rooted run. |
| Message/part/delta reduction | `ApplyLiveTranscriptMutation`, live message/part/tombstone/delta state | Recompute one marked-run projection from coherent normalized facts; keep every marked active-run row ordinary. |
| Lower-level semantic classification | `OpenCodeTranscriptSemanticClassifier` | Remove generation-1 `incompleteAssistantMessageIds`; preserve protocol/replay/summary/revert classification as the lower-level input to one run projector. |
| Current seam and baseline convergence | `OpenCodeRuntimeSession.Windowing`, three current classifier calls, `PublishLiveTranscriptBaseline` | Apply run projection consistently on initial hydration, convergence, and live publication. Historical selected-region calls retain default lower-level behavior. |
| Run crossing compaction | compact catalog/current seam acquisition, ordinary persisted message paging, replay metadata, selected region ownership | Reacquire the complete marked current-run body from existing persisted-message authority when a compact boundary intersects it; deduplicate exact physical IDs from selected historical projection. Add no second body store or route. |
| Successful final | existing terminal assistant predicates, duplicate implicit-preamble guard, active-tool checks | Keep final output top-level; collapse only after authoritative terminal settlement and after pending deltas drain. |
| User cancellation | `_cancelledPromptMessageId`, `CancelAsync`, `MessageAbortedError`, canonical idle/status refresh | Synthesize one run-root cancellation outcome only after confirmed settlement; include partial work in segment Working rows; no raw abort text. |
| Failure | Runtime prompt failure normalization and local presentation messages | Reuse sanitized bounded failure detail and deterministic terminal identity at the run root. |
| Interruption/recovery | reattach idle-unfinished handling, terminal hub/process/session ownership, snapshot/import startup | Close only genuinely unfinished non-resumable marked runs. Detach/hide/transient reconnect remains non-terminal. Repeated recovery reconstructs the same IDs exactly once. |
| Runtime publication | `TranscriptBaseline`, combined `Messages`, state/error facts, observer notification FIFO | Publish mutually consistent transcript/state/error facts after the complete terminal projection is staged. |
| Controls projection | `OpenCodeControlViewModel.SemanticProjection`, `OpenCodeTranscriptProjectionKeys`, `OpenCodeMessageRenderState` | Group per-segment Working rows, render continuation/outcome metadata, preserve represented-message suppression and stable owner IDs. |
| Controls rendering | `OpenCodeTranscriptBlockViewItems`, `OpenCodeControl.axaml`, resources | Reuse established compact protocol/terminal templates with exact UI brief wording. |
| Collection reconciliation | `OpenCodeControlViewModel.SyncMessages`, render-state and presentation-owner inventories | Reconcile only the complete next projection; preserve focus, selection, expansion, scroll anchor, tool replacement, diagnostics, and retirement. |
| Unread completion | `OpenCodeControl.UnreadOperatorInput`, final-row identity | Only a real terminal assistant output creates completed-turn unread. Continuation/cancel/failure/interruption rows do not masquerade as successful assistant completion. |
| Snapshots/autosave/import | Runtime snapshots plus selected-sidecar persisted ordinary messages | Snapshots remain body-free. Reconstruct run facts from selected-sidecar persisted metadata/messages; do not add a second transcript body or StorageRoot run journal. |

## Implementation Sequence

### Phase 1 — Remove rejected candidate and land run provenance

- Delete generation-1 incomplete-owner/latest-prompt classification and wrapper-only settlement publication.
- Retain only independently valid candidate changes after re-verification, such as active-tool terminal gating and terminal parent correlation.
- Add D1 to optimistic and wire prompt text parts, reconciliation, parser allowlist, and marked-message validation.
- Prove root, multiple follow-ups, rejection/rollback, paging, malformed/conflicting metadata, and textless prompt carrier behavior.

### Phase 2 — Add the internal run projector

- Keep the existing semantic classifier as the protocol/revert/replay/summary layer.
- Add one internal pure/procedural projector over coherent normalized rows plus marked run facts and terminal outcome.
- While active, emit all marked current-run rows as ordinary presentation.
- At terminal, split chronologically at marked user prompts and emit per-segment Working/continuation/final outcome rows with D5 identities.
- Preserve unmarked historical behavior and both selected historical region classifier paths.

### Phase 3 — Complete terminal and recovery outcomes

- Route successful final, confirmed cancel, explicit failure, and interruption through one run-level terminal projection seam.
- Retain every accepted root/follow-up occurrence and authoritative source alias in the run-scoped D8 lineage; follow-up admission extends rather than replaces that lineage.
- On every authoritative terminal path—including an already-present outcome—retire the complete lineage before later events can mutate the settled run.
- Cover direct events, managed hub events, status refresh, MessageAborted, reattach, process/session terminal ownership, and command-failure recovery.
- Ensure pending message deltas settle before terminal projection and no later stale snapshot restores raw active rows.
- Keep visual detach, hidden controls, retained runners, and transient reconnect non-terminal.

### Phase 4 — Close compaction-crossing runs

- Use ordinary persisted message paging to recover any marked current-run prefix behind completed compact markers.
- Keep one current projection owner and exact-ID deduplication against selected historical bodies.
- Preserve descriptor, summary/predecessor, revert/unrevert, retirement, and one-selected-region contracts.
- Do not add route/window/range authority, replay polling, or another body cache.

### Phase 5 — Render compact continuation and terminal rows

- Implement the approved UI brief through existing row/template/resource families.
- Suppress empty Working/orphan continuation rows.
- Preserve role rails, copy/action permissions, focus, automation, narrow-width wrapping, one-scroll-surface behavior, and host theme overrides.
- Use existing synchronous final-projection reconciliation first; add narrow batch notification only if required proof exposes an intermediate observable state.

### Phase 6 — Documentation, validation, review, and handoff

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
| Membership and race | Root/follow-up metadata survives optimistic reconciliation and distinguishes accepted-before-terminal follow-up from accepted-after-terminal new root. |
| Parent mismatch | Assistant parent IDs remaining on the root do not merge chronological segments. |
| Cancellation | Before text, after partial text, and during tools; all partial work moves into Working and one `Response stopped by user` remains visible. Cover SSE idle, MessageAborted, and refresh-only settlement. |
| Failure/interruption | Safe detail preserved, unsafe detail sanitized/omitted, process/session terminal interruption shown once, and reattach interruption reconstructs once. |
| Run-wide retirement | Root plus multiple follow-ups retain every public/raw/authoritative source identity through settlement. After success, cancel, failure, interruption, or an already-present terminal outcome, delayed message/part/delta/removal/refresh events for any occurrence are ignored, while a new run remains unaffected. |
| Non-terminal lifecycle | Hide/detach/workspace switch and recoverable Runtime reconnect leave the run raw and active. |
| Persistence | Exact selected-sidecar round trip through prompt commit, paged reattach, ordinary compaction, overflow replay, and repeated recovery. Restart rebuilds the complete D8 lineage from D1-marked persisted messages before terminal projection and stale-event suppression. |
| Compaction | Active marked run spanning one or more compact regions remains complete and raw; terminal projection is complete; selected history has no duplicate physical rows. |
| Historical stability | Prior unmarked completed turns and selected regions retain stable row IDs/order/default collapse and revert/unrevert behavior. |
| Controls | Exact wording, no icons/actions on continuation, terminal copy eligibility, no focus theft, stable expansion/tool detail/diagnostics/unread/viewport, narrow width, and no nested scroller. |
| Atomicity | Runtime observers and Controls see one coherent terminal projection; no raw-message reappearance after recovery or stale refresh. |

## Validation Route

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

- [x] Verify retained task worktree, branch, base revision, and inherited three-file rejected candidate.
- [x] Record the user's final active/raw, follow-up segmentation, terminal outcome, and crash-recovery decisions.
- [x] Preserve both generation-1 failure receipts and root-cause barrier in the plan.
- [x] Complete a source-backed UI Affordance Precedent Brief.
- [x] Verify the exact selected sidecar's existing persisted text-part metadata carrier and compaction/replay round trip without initializing the submodule.
- [x] Select the generation-2 run-root metadata and chronological segment route.
- [x] Create this dated plan with the required manual ledger and plan routing entry.
- [x] Record the user's 2026-07-25 authorization of D8 run-wide retirement and D9 restart/reattach reconstruction for the next implementation prompt.
- [ ] Replace the rejected generation-1 source candidate.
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
| Product behavior | Correct run/segment/terminal semantics | Explicit choice for follow-up timing, cancellation, failure, interruption, recovery, run-wide stale-event retirement, and restart reconstruction | Implementation could not infer presentation or lifecycle policy from the old classifier | No bypass; user decisions are recorded in P1-P11 and D8-D9 | Confirmed in this task, including the 2026-07-25 resume authorization | Clear | Implement exactly this plan |
| Exact selected-sidecar artifact | P6-P9 persistence and recovery claims | Runnable current-RID custom sidecar and normal provisioning dependencies | Static source evidence cannot prove compiled artifact behavior | No fake/official/ambient sidecar substitute | Current repo policy already requires exact artifact proof | Pending engineering validation, not a manual blocker | Run helper-driven `Risk=RuntimeSidecar`; report exact blocker if provisioning fails |
| External provider/LLM behavior | None; response quality is not acceptance | None | Repository policy prohibits model-response evaluation tests | No bypass; deterministic provider/application proof only | Not needed | Clear | Do not contact an external provider or evaluate response meaning |
| Interactive/manual UI | Manual desktop visual/accessibility confirmation | Separate operator-owned UI checkpoint if later desired | WSL agent must not launch Windows UI or use interop; formal accessibility is later policy | Automated headless/rendering/scroll proof; no manual claim | No manual checkpoint requested | Clear for local implementation | Report manual Windows UI/accessibility as not run |
| Publication/merge/cleanup | Remote integration | Explicit later push/closeout authorization | Current request authorizes local plan/implementation only | No bypass | Not requested | Clear for local task | Keep validated work in local task commit; do not push |

Manual blocker/bypass ledger: clear for plan creation and local implementation. Exact sidecar validation remains pending engineering work, not a bypass.

## Expansion Options

- **Public run/segment API:** excluded because Runtime and Controls can own the current behavior internally. Promote only if a concrete host caller needs normalized segment/outcome data.
- **StorageRoot run journal or second body store:** excluded because selected-sidecar persisted ordinary messages plus one private metadata key are sufficient. Promote only if exact artifact proof disproves that carrier.
- **Forked-session active-run reconstruction:** not promoted by this task. If a current controlled fork caller must fork an unfinished marked run, define fork-specific root remapping in that owning scope; do not silently generalize now.
- **Formal cross-platform screen-reader/light-theme acceptance:** excluded under current pre-RC policy. Promote through the existing accessibility/release gates.

## Decisions For Review

- D1-D9 are planned and grounded in explicit user behavior plus current production/source evidence. D8-D9 are explicitly authorized resume constraints as of 2026-07-25.
- No adopted technical limit or alternate path exists.
- The fail-visible invalid-provenance rule in D3 is the only material safe default: ambiguous marked content remains visible and uncollapsed rather than being hidden or attached to a guessed run.

## 2026-07-25 Locked Resume Handoff

The next implementation prompt must resume from D8-D9 rather than rediscovering or renegotiating the terminal lineage and recovery model:

1. Runtime—not Controls—tracks every accepted prompt occurrence and authoritative source alias for the active overall run.
2. Follow-ups extend that run-wide lineage; they never replace earlier occurrence identities.
3. Authoritative settlement retires the entire lineage, and all later events for any retired identity are ignored.
4. Restart/reattach reconstructs the lineage from persisted D1-marked ordinary messages before projecting the completed run.
5. Successful final output produces segmented `Working` regions; durable known cancel/failure retains its exact outcome; genuinely unfinished non-resumable recovery produces deterministic interruption.
6. Controls remains a renderer of the normalized Runtime projection. No UI-only run state, second transcript body store, run journal, polling, or public run API is authorized.

This authorization resolves the prior human-decision blocker. Production source remains unvalidated and must still complete source repair, focused review, QA, documentation, and the normal local task commit.
