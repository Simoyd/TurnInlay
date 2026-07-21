# Event-Edge-Only Runtime Convergence — Terminal Implementation Handoff

Date: 2026-07-19
Terminal synthesis: 2026-07-20

Status: terminal planning synthesis closed and implementation authority received. WU0/WU1 direct repairs and the approved unified Runner ownership repair are complete in clean local upstream commits `U1` and `U2`. Later user-reported acceptance gaps reopened the transcript projection path. Failed-strategy history is retained through U3, U4/U5, and U6. U6 corrected operation-owned writer finality, RC-02 corrected Runtime's authoritative bounded-window merge, U7 restored non-prompt busy-to-idle settlement plus structured archive-local projection, and U8 partitions complete multi-turn repeated archives. Clean local upstream `U9` `4e676470dc417205af545ee86b738470cd9e144f` returns the exact preceding persisted summary message separately from each later archive body. Parent implementation replaces the bounded-preview synthetic row with canonical source-summary rendering/copy and removes pending pane-operation state as an independent Zellij close blocker. Exact selected-artifact/provider proof, solution build, canonical fast suite, complete sidecar-aware slow suite, docs, and diff validation pass. Publication remains not requested. Earlier parent handoff commits remain historical checkpoints rather than final acceptance. B-01 is retired and the former B-03a/B-03b ownership paths are resolved. This handoff remains **not** claimed `planning-saturated` and does not claim an exact byte-for-byte Plan v3 restoration.

Architectural baseline: frozen Plan v3, SHA-256 `7dfc6cf3266d12bfeed4134dadd74c25e0a955866ddea8cf81d453e65e5207a1`, 106,783 bytes, 734 lines.

Review evidence source: frozen Plan v4, SHA-256 `f582ef5c27294e2698ca81ea0e3d93c7c68715f5c1ae53713efd37af960c1bcf`, 159,146 bytes, 869 lines. Plan v4 is evidence, not the architecture adopted here.

Confidence: focused upstream source, generated-contract, Runtime, selected-sidecar exact-artifact, fast-suite, slow-risk, and manual Live Smoke evidence is recorded below. Publication is not a prerequisite for these completed local phases.

Next action: create the final local handoff commit and retain the assigned worktree for separately authorized publication closeout.

## Decisions for Review

1. **V3 baseline, bounded synthesis:** preserve Plan v3’s event-edge-only topology, fallback deletion, ordered lifecycle, exact write outcomes, Runner-owned compaction, shared archive classification, and exact selected-artifact policy. This is a semantic baseline, not an exact reconstruction of unavailable V3 text.
2. **Only five accepted corrections:** F-01 through F-05 below are the complete correction set. No other Plan v4 finding or mechanism enters implementation scope.
3. **Direct repair only:** corrections must reuse existing event queues, Runner/admission ownership, synchronized projection, message/session events, and current endpoint shapes. No new API, store, background service, durable recovery protocol, retry loop, fallback, alternate executor, or technical limit is admitted.
4. **Ambiguity blocks:** remove the proposed message-GET commit header. A lost or malformed asynchronous/noReply response after dispatch remains ambiguous and blocks that invocation lane without GET-based confirmation, retry, replay, or inferred success.
5. **Review closure:** no further planning review or challenge wave will run. The plan records this as user-directed closure rather than `planning-saturated` confidence.
6. **Generator authority retained:** the tracked OpenAPI update contains 17 semantic source-owned changes, including the task descriptions/source echo plus accumulated current selected-sidecar schemas and routes. Repository generation and idempotence, rather than a hand-pruned generated file, own this output.
7. **Runner transcript-writer finality:** summary and prune effects that can structurally mutate transcript windows are awaited inside their existing Runner work before admission release, required indexing, and `session.transcript.reconciled`. Existing ignored-failure semantics remain, cancellation interrupts those effects with the run, and no retry, polling, fallback, second event owner, or new service is admitted.
8. **Authoritative bounded omission settlement:** a complete transcript window fetched with no overlapping live revision settles pre-fetch sidecar facts even when descriptor-owned source/marker rows are intentionally absent from its bounded tail. Events arriving during the fetch preserve the existing stale/race path; optimistic prompts, runtime terminal rows, removals, and incomplete windows retain their current handling.
9. **Archive-local authoritative projection:** compacted-range recall carries the same bounded turn facts already used by the current tail. Controls applies those recalled messages and facts through the existing transcript projector and recursive template; it does not infer `Working` groups from text/roles or maintain a second archive renderer.
10. **Canonical runtime-action settlement:** an idle status following an observed busy status settles the session even when no prompt terminal phase owns that busy cycle. This directly covers manual compaction and other existing non-prompt runtime actions without polling, retries, or new lifecycle state.
11. **Complete archive partition:** the first ordinary prompt after the preceding completed compaction remains the next descriptor's range start; later prompts before that descriptor's marker do not reset ownership. Each descriptor therefore recalls every ordinary turn compacted by that operation.
12. **No cross-descriptor protocol continuity:** previous summary/replay/continue rows remain compaction protocol machinery owned by their prior boundary and are not returned as ordinary messages inside the next descriptor. Descriptor-to-tail association uses the unique marker plus available tail-start fence because the archive-start source reference can precede the marker's current-tail turn.
13. **Summary continuity remains presentation-owned:** a later descriptor receives the immediately preceding descriptor's exact persisted source summary separately from its independent body, fenced by descriptor/message/marker identity and summary metadata. Controls renders that source message canonically with reasoning, Markdown, and the existing whole-message Copy action. Raw summary/replay/continue protocol rows remain excluded from recall and no second archive renderer is admitted.
14. **Close eligibility uses current session authority:** Zellij window close retains the conservative active session states and graceful-shutdown barrier, but an attached control's current `IOpenCodeSession.State` is authoritative over the event-maintained `LastKnownSessionState` cache at the close decision edge. Pending pane-operation state is absorbed by the existing shutdown generation-supersession path rather than acting as an independent close blocker. No force-close, timeout, polling, or visible bypass is admitted.

## Blockers

- **B-01 retired — deferred remote closeout:** clean local upstream `U9` is `4e676470dc417205af545ee86b738470cd9e144f` on `avalonia/event-runtime-convergence-plan`. Current `AGENTS.md` and the 2026-07-20 local-completion policy require a local parent candidate to record that gitlink and complete parent implementation/validation before publication. Remote reachability is required only before authorized parent integration/push.
- **Former B-03a resolved:** manual and automatic compaction now share the Runner owner; selected-TUI queue and Stop semantics were audited and retained.
- **Former B-03b resolved:** prompt and command preliminary effects now execute behind the same Runner owner; focused ownership tests pass.

## Human Decisions

### Approved Execution Ownership Decisions — 2026-07-20

1. Use one exclusive Runner owner for prompts, commands, automatic compaction, manual compaction, and all preliminary template/plugin/shell/message effects. Acquire ownership before effects and retain it through terminal settlement or cancellation.
2. Add no new queue. Preserve and make correct existing TUI-supported queueable behavior, including queuing a prompt immediately after manual compaction. Reject only operations invalid under the existing queue/ownership contract; audit that contract before editing it.
3. Stop intersecting compaction must match the selected TUI exactly. Audit the selected TUI before choosing cancellation, completion, rollback, or next-prompt behavior; do not guess.
4. Manual compaction uses the same owner and is normally admitted only from the TUI-equivalent idle/queueable state. Unavailable or invalid admission performs zero mutation; verify exact TUI status/response behavior.
5. Move prompt/command preliminary work behind ownership acquisition. Rejection or cancellation before ownership has zero effects; effects after acquisition belong to that owner.
6. The broken basic prompt → visible output → idle and Stop → cancelled/idle lifecycle is a separate current defect and must be repaired and proven independently.

## Pre-Compaction Implementation Checkpoint — 2026-07-20

- Human reproduction: submitting `output pong` opens an assistant response with `Response opened. No visible Content.`, leaves only Stop enabled, and Stop has no visible effect. Treat this as a basic supported-path defect, not as an expected consequence of the former B-03 blockers.
- First post-compaction priority: identify the exact Runtime/selected-sidecar build under test, then trace prompt admission → visible text events → transcript projection → terminal idle and abort request → cancellation/idle. Do not assume the unified ownership repair fixes this defect.
- Ownership implementation followed the existing queue behavior and selected-TUI manual/automatic compaction plus Stop semantics. Existing queueable TUI behavior is preserved and no queue was added.
- Trustworthy validation: the final focused event-convergence set passed 5/5; `OpenCodeRuntimeSessionSharedSidecarTests` passed 159/159; the broad advanced Runtime class passes 390 with 8 explicit managed-global-only exclusions; SidecarEnsure passes 345 with one Windows-only skip; `Risk=RuntimeSidecar` passes 64/64; reconnect/no-polling risks pass 2/2; and the final canonical fast suite passes 2,382 with 12 declared platform/topology skips.
- Local state: provisional parent `P1` is committed at `79e0a56e`, upstream `U2` remains clean at `d204b35bbbf92e5ecf241fde478b41e7e6d61047`, and no push has occurred. Authorized Live Smoke first reproduced and then proved the protocol-only `step-start` repair; a later compact-follow-up run first exposed ordinary-submit misuse while Compact was active, then passed through the existing active-run contract with visible `SETUP`, compaction summary, and `AFTER` in final evidence `artifacts/live-smoke/20260720-212248590-291b85ea`.

## Post-Handoff Region Acceptance Correction — 2026-07-20

- User evidence showed the raw pre-compaction transcript and summary still rendered instead of an actual compact archive region. The earlier Live Smoke success claim was therefore too broad.
- Baseline rerun `artifacts/live-smoke/20260720-222241239-71a6c6a4` reproduced both root symptoms: completed reasoning/tool rows remained top-level instead of one `Working` disclosure, and manual compaction left all source rows visible with no descriptor-backed `Compacted` disclosure.
- UI precedent brief `session-id-0111` requires reuse of the existing compact `+`/`-` disclosure, rails, detail slots, keyboard activation, and single-open archive behavior; no new chrome, icon, row, or visual limit is admitted.
- Root mechanism: complete `IOpenCodeTranscriptWindowSession` projection prepended descriptors and returned the tail without applying its parsed authoritative turn facts, while the selected sidecar left new compaction structural changes unindexed and could not publish a completed manual compaction manifest without a synthetic/replay continuation.
- Local upstream `U3` marks compaction structural mutations for the existing bounded index, lets the transcript-window route complete required indexing when the session is available, and publishes manual compaction at settled summary with a summary-start current tail. Live Smoke then proved Working projection/expansion but exposed the idle-refresh/admission race before descriptor publication. Local `U4` performs required indexing after admission release and publishes the explicit `session.transcript.reconciled` edge; local `U5` adds direct regression proof for index completion and event publication. Runtime consumes that edge through the configured event topology and reloads the authoritative window. Parent Controls applies authoritative turn projection to complete windows, retains non-compaction Working projection while stale, and attaches a uniquely matching descriptor to the represented compaction row so expansion uses row-local recall.
- Exact `U5` evidence `artifacts/live-smoke/20260720-230731862-31aa74d7` proved the reconciliation event was delivered and queued a window load, then recorded late summary-shaped structural events and zero Compacted regions. This was the second actual failure of the same mechanism, so incremental patching stopped. Read-only formal root-cause investigation `session-id-0110` refreshed the full producer-to-consumer map and established RC-01: initial summary, per-step summary, and prune effects were forked into service scope, allowing Runner completion, admission release, indexing, and reconciliation before those structural writers settled.
- Local upstream `U6` directly restores the required ordering by awaiting those three writers inside existing Runner work with existing ignored-failure semantics. Focused `U6` proof passed, but exact evidence `artifacts/live-smoke/20260720-234528608-cc612f85` still produced no Compacted region. Reopened root-cause analysis preserved U6 as a failed acceptance strategy and established RC-02: the complete descriptor-bearing response intentionally omitted the live compaction marker, Runtime re-added that pending marker and downgraded the complete response to stale, and Controls correctly suppressed descriptors.
- The materially different parent RC-02 candidate retires absent pre-fetch sidecar pending facts only for a complete no-overlap response. Focused proof passed: omitted-marker complete-window 1/1, Runtime overlap/removal preservation 5/5, descriptor projection/expansion 3/3, processor effect 16/16, transcript-window 13/13, Runner 28/28, and post-admission reconciliation 1/1. The complete upstream prompt file passes 52 with one skip and retains the same two 30-second interrupt-test timeouts that occur before the successful-completion reconciliation path. RC-02 is committed at `8c224411`; corrected materialization evidence counting is committed at `baf9372a`.
- The first RC-02 Live Smoke invocation `artifacts/live-smoke/20260721-000915276-61d33ba0` timed out during provider-backed compaction before compaction completion, reconciliation, or the follow-up prompt, so it did not exercise the repaired projection. The unchanged authorized rerun passed; the final evidence run `artifacts/live-smoke/20260721-001230259-c1fca7da` records `Working` 1/expanded 1, `Compacted` 1 while collapsed with materialization 0, materialization 1 after expansion, `session.transcript.reconciled`, and zero dropped Runtime events. Screenshot inspection confirms real intermediate Working rows and recalled archive content only after Compacted expansion; response meaning was not evaluated.
- Final parent validation passes: solution build with zero warnings/errors; canonical fast 2,386 passed with 12 declared skips; `Risk=RuntimeSidecar` 64/64; `Risk=TranscriptScroll|Risk=TranscriptRendering` 122/122; and all-slow Runtime 16/16 plus Controls 19/19.

## Manual Compaction Settlement And Archive Layout Regression — 2026-07-20

- User screenshots after the prior handoff established two remaining supported-path regressions. Manual compaction emitted its summary but the control remained in `Compacting context` until another prompt arrived, and the resulting descriptor-backed archive rendered recalled rows as one plain-text stream instead of the established user/message/`Working`/tool hierarchy.
- UI precedent brief `session-id-0109` confirms restoration only: retain the existing `+`/`-` descriptor disclosure, rails, density, keyboard activation, single-open ownership, and canonical recursive transcript template. No new chrome, icon, row, visual limit, alternate interaction, or archive-specific transcript design is admitted.
- Settlement root cause: `session.status` idle was discarded whenever the prompt terminal phase was already closed. A later non-prompt busy cycle therefore set `_upstreamBusy` but its canonical idle edge could not clear it. The repair accepts idle after an actually observed busy state while retaining duplicate-idle suppression.
- Layout root cause: descriptor recall already produced complete `OpenCodeMessageViewItem` data, but `ArchiveReadOnlyMessageTemplate` discarded every structured block and bound only `PlainText`. Merely switching templates restores role rails, right-aligned user rows, normal assistant/Markdown, tools, and terminal metadata, but cannot restore `Working` because compacted-range recall previously omitted authoritative turn facts.
- Clean upstream `U7` `f345bb935a3a00d72972caf08a6f8695dccf7192` adds bounded `turns` to successful compacted-range responses by reusing the existing turn builder/schema. Runtime validates and maps those facts into the recalled range. Controls applies the existing projector before the existing recursive template, preserving archived message read-only policy and current materialization/drain ownership.
- Focused proof currently passes: upstream transcript HTTP/window 14/14 with generation idempotence; Runtime compaction recall and repeated non-prompt busy/idle 5/5; Controls descriptor archive structure/lifecycle 4/4; and deterministic Live Smoke harness tests 23/23.
- Exact selected `U7` source-workspace-cold build passed. First Live Smoke `artifacts/live-smoke/20260721-011347233-8d71e0ba` proved manual compaction reached ready/not-busy and exposed `Compacted` before the follow-up, then hit a harness realization race because it checked for the nested tool immediately after the `Working` container became visible. This was tooling evidence, not a failed product repair; the harness now waits for the actual nested tool control.
- The unchanged product candidate passed the strengthened rerun at `artifacts/live-smoke/20260721-011513162-f5121c25`: pre-follow-up `after-compaction` and `before-submit` are ready/not-busy with one `Compacted`; the expanded archive has one nested `Working`, two tool rows, one expanded `Working` detail, one expanded tool detail, a right-aligned user prompt, normal assistant/footer formatting, and zero dropped Runtime events. Screenshots `frame-0013-after-compaction.png` and `frame-0022-compaction-expanded.png` confirm the restored hierarchy and tool body. Two invocations consumed six authorized provider interactions including setup, compaction, and follow-up, within the user's 50-prompt budget.
- Final parent validation passes: solution build with zero warnings/errors; SidecarEnsure 345 passed with one Windows-only skip; canonical fast rerun 2,388 passed with 12 declared skips; and complete slow suite Runtime 16/16 plus Controls 19/19. The first fast run had one race-sensitive child-activity reset failure after 1,356 Runtime passes; the exact test passed 1/1 and the complete unchanged fast rerun passed, so both results are retained. Upstream transcript route tests pass 14/14 and OpenAPI generation is idempotent. Upstream package typecheck remains failed only on the same existing MCP environment, task optional-string, and compaction fixture `registerToolCall` errors recorded before U7; no error reaches the changed route/schema/generated contract.

## Complete Multi-Turn And Repeated Archive Regression — 2026-07-20

- User evidence showed that a first manual compaction recalled only the latest file-reading turn and omitted the earlier `output pong` turn. After two more Pong turns and a second manual compaction, the second descriptor rendered `This compacted range is stale or unavailable.`
- The complete producer-to-consumer trace identified one partition defect and one coupled protocol-body defect. `SessionTranscriptIndex` reset `current.sourceMessageID` on every ordinary prompt, so each descriptor began at the last prompt before its marker. It also copied the preceding compaction's summary/replay ids into the next manifest's continuity body; Runtime parsed those rows, then Controls correctly rejected the recalled range because summary/replay/continue rows are unsafe protocol machinery rather than ordinary archive detail.
- Clean upstream `U8` `942d4abc7d6e50534dc59204f5798806451716dd` preserves the first ordinary prompt after the previous completed descriptor as the range start, partitions every ordinary message through the next marker, and writes no cross-descriptor protocol continuity. Existing bounded counts, marker/archive/revision fences, turn construction, recall transport, and fail-closed presentation checks remain unchanged.
- Parent Controls matches a descriptor to a represented compaction by its unique marker plus available tail-start fence rather than requiring the archive-start source id to equal the marker's current-tail work-boundary start. This prevents a complete earlier multi-turn descriptor from being duplicated or detached while preserving exact row-local recall echoes.
- Deterministic proof passes: upstream repeated manual compaction asserts two descriptors with complete two-turn bodies and independent recall, prior protocol rows are absent from the second body, the complete upstream transcript route file passes 14/14, Controls projects both archived turns through the canonical hierarchy, marker matching accepts an earlier archive start, and the Live Smoke harness has a dedicated four-prompt/two-compaction objective mode.
- The committed U8 parent gitlink passed a forced source-workspace-cold exact selected-sidecar build under `artifacts/sidecar-ensure-repeated-archives/app`. Exact evidence `artifacts/live-smoke/20260721-021348900-82de1ebf` completed four prompts and two manual compactions within the authorized budget: the first descriptor expanded with `output pong` plus the file-reading prompt/tool/final response; after the second compaction two descriptors remained available, the first re-expanded with the same complete content, and the second independently expanded with `output pong` plus `output pong again`. Frames `frame-0035-second-compaction-collapsed.png`, `frame-0036-first-compaction-reexpanded.png`, and `frame-0037-second-compaction-expanded.png` record the result. Final state is ready/not-busy with zero dropped Runtime or task-metadata events.
- Final validation passes: solution build has zero warnings/errors; canonical fast has 2,389 passed with 12 declared skips; complete slow has Runtime 16/16 and Controls 19/19; Live Smoke harness tests pass 24/24; and final upstream transcript routes pass 14/14. Upstream package typecheck remains failed only on the same existing MCP environment, task optional-string, and compaction fixture `registerToolCall` errors, none in the changed archive index/test files. One initial concurrent parent build/test attempt hit a shared Avalonia `obj` file lock; the serial unchanged rerun passed and all final validation used serial parent commands.

## Later-Archive Summary And Zellij Close Regression — 2026-07-21

- User evidence reopened two current supported paths: expanded non-first `Compacted` regions omit the immediately preceding compaction summary from their top, and Zellij SampleHost can retain a stale busy cache after visible runtime completion and reject window close.
- UI precedent brief `session-id-0108` requires restoration only: preserve the existing `+`/`-` disclosure, canonical recursive transcript template, pane/window close controls, conservative active-state guard, modal, save barrier, and graceful shutdown. No new chrome, icon, row, force-close route, polling, retry, or visual inference is admitted.
- Exact U8 baseline evidence `artifacts/live-smoke/20260721-112153330-01d6af5c` consumed four of the newly approved fifty prompt submissions plus two provider-backed compactions. It reproduced the archive defect: the second descriptor recalled both assigned turns, but frame `frame-0026-second-compaction-expanded.png` has no preceding summary message at the top; the first compaction summary remains outside the recalled body. Runtime terminal state was ready/not-busy.
- Archive mechanism repaired: U8 still excludes previous summary/replay/continue protocol rows from each independent range. Controls derives only the immediately preceding descriptor's bounded summary preview, prepends it as a synthetic read-only assistant message after exact recall validation, and renders it through the canonical nested transcript path. The first descriptor receives no carry, and no raw protocol row or prior body is re-owned. Focused Controls proof passes, including summary order/content and single-transport cancel/drain behavior.
- Close mechanism repaired: a one-prompt diagnostic run `artifacts/live-smoke/20260721-112655085-3029e4ad` showed Runtime and `OpenCodeControl.SessionStateChanged` both reached `Ready`, isolating the close failure to the host cache. `MainWindow.OnClosing` now uses `pane.Control.Session?.State ?? pane.LastKnownSessionState`; focused proof covers stale-ready/current-running rejection and stale-running/current-ready graceful close.
- Exact final evidence `artifacts/live-smoke/20260721-121606435-01988ec0` completed four prompts and two provider-backed compactions. Frame `frame-0027-second-compaction-expanded.png` records the first bounded summary as the second archive's first materialized message before its own independent turns. The final Runtime state is ready/not-busy, the last published control state is ready, and the state-publication count is 25. The strengthened harness verifies summary-first ordering objectively rather than relying on screenshot interpretation.
- Live budget ledger: 13/50 prompt submissions consumed in the current reopened run—four baseline, one close-state probe, four first repaired proof, and four final proof; 37 remain. Provider-backed compactions are recorded separately and do not alter the prompt count.
- Final validation passes: solution build has zero warnings/errors; canonical fast has 2,391 passed with 12 declared skips; complete sidecar-aware slow validation has Runtime 16/16 and Controls 19/19; focused Controls, Zellij, and Live Smoke tests pass; Live Smoke harness tests pass 24/24; and upstream remains clean at exact `U8`. The first broad fast run exposed one stale Controls count assertion plus two Runtime timing failures; the controlled assertion was corrected, all three exact reruns passed, and the complete serial fast rerun passed.
- Manual Blocker And Bypass Ledger: clear. Live provider use is explicitly authorized up to fifty prompts; no bypass, force-close, alternate sidecar, polling, retry, or publication action is authorized or used.

## Canonical Archive Summary/Copy Parity And Pending-Operation Close — 2026-07-21

- User screenshots prove the bounded-preview continuity message is not acceptance-complete: descriptor preview normalization removes Markdown line structure, the synthetic text-only row cannot carry authoritative compaction reasoning, and recalled rows expose no canonical message-copy button. The same report shows Zellij close still blocked on `Pane 45` because `IsOperationInProgress` remains a separate close gate after session state reaches terminal readiness.
- Updated UI Affordance Precedent Brief `session-id-0107` selects the existing `TranscriptMessageTemplate`, normal Markdown/reasoning block order, existing outline-copy message button, keyboard activation, and `Copy all` context action. It rejects a second archive renderer, invented thought text, new icons/rows/toolbars, archive runtime actions, and new close chrome.
- Archive producer-to-consumer repair implemented: selected-sidecar U9 returns the immediately preceding manifest's exact persisted summary message separately from archive N's independent body, fenced by source generation/current archive identity and the previous descriptor's summary-message and marker identities. Runtime parses and verifies that typed presentation fact under existing transcript limits; Controls prepends it only after exact recall validation and renders its authoritative reasoning/text parts through the normal nested message path. The flattened preview-only synthetic row is removed.
- Copy repair implemented: archive materialization exposes only the existing whole-message Copy action for recalled messages with textual/reasoning content. The existing button and context menu carry the concrete nested message item to one copy routine; fork/revert and other active/runtime actions remain unavailable.
- Close repair implemented: `ShutdownStartedPanesAsync` already owns both started and pending-operation panes and supersedes their operation generation before graceful control shutdown. Window close now blocks only genuinely active session states, then lets the existing save/cancel/shutdown flow absorb a stale or pending host operation instead of requiring its boolean cache to clear first. No force close, timeout, polling, process kill, or second shutdown path is added.
- Deterministic candidate proof passes: upstream transcript routes 14/14, generated OpenAPI and SDK output is idempotent, JavaScript SDK typecheck passes, focused Runtime predecessor parsing passes, focused Controls canonical reasoning/Markdown/copy and archive lifecycle tests pass, Zellij pending-operation close absorption passes, Live Smoke harness tests pass 24/24, and a serial solution build passes with zero warnings/errors. Exact selected-artifact/provider proof and broad final validation remain pending.
- Provisional parent `df2d94d8` records exact U9 and passed a forced source-workspace-cold selected-sidecar build under `artifacts/sidecar-ensure-canonical-summary/app`. The first strengthened provider run `artifacts/live-smoke/20260721-140452298-cf5b1742` completed all four prompts and both compactions at terminal ready state, then timed out before the second expanded frame because the harness combined materialization and all structure/copy predicates into one opaque wait. This is a proof-harness diagnostic gap rather than acceptance evidence; the harness now waits only for materialization and reports each canonical summary invariant separately.
- Diagnostic rerun `artifacts/live-smoke/20260721-141029732-4b2c340f` again completed all four prompts and both compactions, then identified a harness-only Markdown inspection defect: it read selectable transcript block wrappers instead of the canonical message `TextBlocks` collection used by Controls and its deterministic tests. The product and exact selected artifact remain unchanged; the parity gate now reads the canonical heading/list kinds directly.
- Final exact-artifact run `artifacts/live-smoke/20260721-141136643-ab429dd6` passed unchanged product/U9 bytes: four prompts, two provider-backed compactions, two independent descriptors, terminal ready state, and zero dropped Runtime/task-metadata events. Frame `frame-0039-second-compaction-expanded.png` shows the exact preceding source summary first with its authoritative `Thought` disclosure, Markdown heading/list structure, normal message spacing, and existing copy icon; the harness also invoked that button and verified the clipboard text against the concrete source message.
- Final parent validation passes. The serial solution build has zero warnings/errors. The first broad fast run exposed three stale test expectations for Copy's concrete message parameter and pending-operation close absorption; exact corrections passed 2/2 Controls and 1/1 Zellij, then the complete unchanged fast rerun passed 2,393 with 12 declared skips. The first all-slow run passed Runtime 16/16 and exposed one stale copy-button locator; its exact rerun passed 1/1 and the complete sidecar-aware slow rerun passed Runtime 16/16 plus Controls 19/19. Live Smoke harness tests pass 24/24, final upstream transcript routes pass 14/14, generated OpenAPI/SDK output is idempotent, and the SDK typecheck passes.
- Live budget ledger: this reopened iteration has explicit authority for 50 prompt submissions, with 12/50 consumed. The preceding repair used 13 prompts under its earlier ledger; provider-backed compactions remain recorded separately.
- Manual Blocker And Bypass Ledger: clear. No bypass was used or accepted.

## Goal And Current Authority

Make supported Runtime convergence depend on one explicit event-edge protocol per configured topology, with no automatic fallback system, while preserving correct `Working`, compaction, status, error, reconnect, pending-interaction, managed child, catalog, and archive projections.

Authority order:

1. current user instructions and higher-priority safety rules;
2. current `AGENTS.md`, decisions, product boundary, and validation policy;
3. current contracts and source at parent `bbc8056a9efa5590ad97f30645db78b3f98ab080`, selected upstream base `8f0aa6adab51a8d1004dd64414a530736794db58`, local direct-repair commit `U1` `0e23ed9ef235d29c14934fe4e35821798a368cdc`, and local ownership commit `U2` `d204b35bbbf92e5ecf241fde478b41e7e6d61047`;
4. frozen Plan v3 as architectural baseline;
5. Plan v4 and its reviews as finding evidence only.

### Required outcomes

- Remove unfiltered event substitution, periodic polling/watchdogs, broad malformed-event refresh, completion-driven refresh retries, guessed identity, pending-disappearance inference, and Controls/sample convergence workarounds.
- Repair the configured primary event edge rather than substitute another transport or read path.
- Preserve listener-first, lossless, ordered managed `/global/event` delivery and filtered active-session `/event?sessionID=...` delivery.
- Preserve `Working`, compaction/archive, status, errors, reconnect, pending interactions, and supported managed child/catalog behavior.
- Add only selected-sidecar facts that Runtime cannot obtain from existing primary event and authoritative aggregate contracts.
- Keep selected-sidecar changes narrow and exact-version/current-RID provenance intact.
- Leave visible UI, host shell policy, storage redesign, replay/history, arbitrary plugins, official/ambient sidecars, and Plan-v24 redesign out of scope.

## Evidence And Review Closure

- Plan v1, Plan v2, and Plan v3 each received one complete shared-candidate review wave. Plan v3’s complete identity is recorded above.
- Plan v4 received one comprehensive challenge and three targeted rechecks against the same frozen content:
  - `session-id-0115`: comprehensive complete, five P1 findings;
  - `session-id-0114`: targeted failed, three P1 findings;
  - `session-id-0113`: targeted failed, one P1 finding;
  - `session-id-0112`: targeted verified, no findings.
- Nine raw P1 entries reduced to seven unique mechanisms after duplicate undo/redo and route-teardown findings were merged.
- Five reachable current-scope mechanisms are accepted as F-01 through F-05.
- The proposed commit-header recovery was rejected as optional machinery. The former publication-first B-01 sequencing is superseded by current local-completion policy.
- No further review is scheduled. This terminal synthesis is deliberately not represented as a clean max-confidence challenge result.

## Final Architecture

### 1. Configured primary topologies

- Managed built-in/current-RID and managed-WSL sessions use the shared `/global/event` hub.
- Advanced external/direct-client sessions use one filtered `/event?sessionID=...` stream for active-session core facts.
- Topology is configuration-selected. Neither route substitutes for the other after failure.
- Advanced automatic child, sibling, and catalog convergence remains unsupported rather than rebuilt with extra streams or reads.

### 2. Readiness, baseline, and permits

- Public `Ready` may exist without an active session. Generation-owned `POST /session` is the only pre-active bootstrap write.
- Listener registration and the connected edge precede the authoritative baseline.
- Ordinary writes require active identity, a current listener/epoch, a successful authoritative baseline, and a current permit.
- Reconnect uses the same configured route, closes the old permit, establishes a new epoch, obtains a fresh baseline, and opens only the new permit.
- Accepted products, interruption, terminal, retirement, and disposal remain ordered in the existing queue/generation path. No terminal path bypasses an accepted prefix.

### 3. Event actions and transcript convergence

Every selected event has exactly one disposition:

- apply a complete direct fact;
- mark one named authoritative aggregate for materialization;
- perform an explicit idempotent no-op; or
- fault only the owning generation/lane.

The Runtime retains one pending transcript-window materialization per generation. Qualifying event boundaries may coalesce while a read is active, but a read completion never creates its own successor. A legal producer non-complete result is terminal for that generation; it does not poll, retry, index, reconstruct, or switch routes.

Named transcript boundaries are:

- message/part removal;
- canonical settled status or session error after transcript mutation;
- `session.compacted` after producer finality;
- `session.updated` after ordinary message/part mutation; and
- **F-01:** `session.updated` whose revert metadata changed, even when no preceding message/part event marked local dirtiness.

That last rule makes undo/revert and redo/unrevert converge from their existing authoritative session edge without a new event type or response-driven refresh.

### 4. Ordered event publication and teardown

Selected EventV2 and GlobalBus publication must repair the existing primary path directly:

- validate the selected envelope before route traversal;
- register only an open route queue and unregister it before queue closure;
- removing registration prevents future selection, while queue closure waits for every publication that already selected that queue to complete its one offer;
- traverse every listener/route present at the publication linearization point even when an unrelated observer throws;
- offer each configured route queue present at the publication linearization point exactly once and never drop a successfully accepted product;
- close later admission before teardown, then drain the already accepted prefix before interruption/terminal completion; and
- log observer defects after preserving product disposition, with no retry, replay, history, or Runtime repair read.

No generic observer-isolation framework or second publication path is planned. The direct selected publisher/route code owns this behavior.

### 5. Baseline failure

**F-02:** when an epoch’s authoritative baseline fails:

1. atomically close later product and write admission for that epoch;
2. preserve FIFO order for every product already accepted before closure;
3. consume that accepted prefix to a private no-projection failure disposition because no valid reducer base exists;
4. then publish one visible generation fault and end the generation.

There is no named public/persisted `BaselineUnavailable` state, retry, alternate read, or in-generation recovery. Explicit later host re-entry may create a fresh generation through the normal route.

### 6. Write outcome authority

Each write retains Plan v3’s H0–H4 classification:

- pre-dispatch rejection/cancellation is known zero effect;
- a wire-distinguishable pre-mutation response is a known rejection;
- after the first product/external effect, only the endpoint’s exact response or an already-supported exact row-specific authority may confirm;
- caller cancellation cannot erase possible post-dispatch effects; and
- the retained total write deadline has one atomic winner against response/allowed event authority. Once the deadline wins, later events project state but do not confirm that invocation.

Session create and fork never retry or guess generated identity. Command/shell results must correlate to the supplied request identity and owned execution ancestry. Staged context uniqueness is atomic per `(sessionID, contextID)`; same-session duplicates reject before append, while cross-session reuse remains valid.

### 7. Prompt-family ownership and exact `noReply` matrix

Reuse the existing Runner/admission path. Prompt and command work must acquire their existing processing owner before message resolution, plugin/template/shell effects, or model execution. A run consumes only inputs explicitly attached to that owner; later foreign or noReply inputs are not inferred into a run from transcript position. Do not add an external admission ordinal, durable prompt live-owner row, process-reentry recovery protocol, or second executor. If existing Runner ordering cannot prove a row, B-03 applies.

**F-05 — endpoint/result matrix:**

| Endpoint | `noReply` | Commit/result authority |
| --- | --- | --- |
| synchronous `POST /session/{id}/message` | `false` | exact `200 WithParts` for the owned cycle terminal |
| synchronous `POST /session/{id}/message` | `true` | exact `200 WithParts` for the committed user input; no model/Runner cycle is started |
| asynchronous `POST /session/{id}/prompt_async` | `false` | exact bodyless `204` after input admission/ownership; owned execution may continue |
| asynchronous `POST /session/{id}/prompt_async` | `true` | exact bodyless `204` after durable input commit and accepted `session.updated`; no model/Runner cycle is started |

A direct success never triggers a Runtime refresh. Event ordering owns local projection. If an async/noReply response is lost, malformed, or times out after dispatch, the invocation is ambiguous and its lane blocks; message existence, later events, and pending disappearance do not confirm it. Do not add `X-OpenCode-Input-Committed`, OpenAPI response-header metadata, or a message-GET recovery read.

### 8. Compaction and archive

- Explicit summarize reserves existing Runner/session admission before marker or cleanup mutation. Unavailable ownership returns the declared 409 with zero mutation.
- Automatic compaction remains owned by the prompt/command Runner that triggered it; an HTTP waiter never owns or releases the run.
- Summary-only, archive-terminal-summary, archive-synthetic-continuation, and archive-replay are explicit producer modes. Absence never selects a mode.
- One existing synchronized projector transaction establishes finality, manifest/window state, counts, and revision before `session.compacted`. Use the smallest private metadata representation supported by the existing message/part metadata and projector; add no table, public schema, or public event envelope.
- One shared classifier owns marker grammar, mode, parentage, terminal, replay/source provenance, raw frontier, semantic projection, and invalid/incomplete disposition for live projection, maintenance, recall, full/embedded turns, Runtime, and Controls.
- Raw descriptors and final tail partition persisted positions exactly once. Semantic continuity never creates additional raw ownership.
- `/compacted_range` returns the producer-owned semantic view and exact source/marker/tail/generation/archive/revision echoes. Runtime validates and never reconstructs.
- **F-04:** preserve every ordinary message row in semantic archive output even when it has zero parts. Omit an empty row only when the shared classifier proves it is compaction protocol machinery. Part count alone is never a protocol classifier.
- Explicit maintenance/import/backfill indexing remains available only through its current idle maintenance path. Runtime events never auto-index or retry.

### 9. Pending interactions, children, Controls, and samples

- Pending permission/question baseline and aggregate reads are side-effect-free.
- Manual replies require the exact current request revision and exact success response. Reply events project pending state but do not confirm a local invocation.
- Existing persisted-grant reuse may run only after the permit opens, through the existing ordinary exact-revision write owner. If that owner cannot prove one exact current-revision attempt without a new ledger, B-03 blocks automatic reuse while the manual path remains unchanged; do not add state or retry.
- Managed child routes are installed before the bounded status map and pending aggregates; newer events fence older aggregate results.
- Managed catalog remains explicit-read/invalidation-only with zero automatic materialization GETs.
- Preserve documented Controls display-only normalization and archive safety.
- Delete only Zellij SampleHost’s duplicate `SessionStateChanged`-derived pending clear; `PendingInteractionStateChanged` remains the pending-presence authority.

### 10. External contracts and provenance

- Declare summarize 409 consistently through handler, endpoint, tracked OpenAPI, generated v2 SDK, the narrow frozen-v1 summarize type amendment, Runtime, docs, and tests.
- Add compacted-range `reference.sourceMessageID` only to the current v2 contract. Do not widen the existing `/message` body contract and do not add the rejected commit header.
- Root generation owns tracked OpenAPI and v2. Apply the narrow v1 amendment before final declaration/package emission and prove idempotence.
- Create/verify upstream branch `avalonia/event-runtime-convergence-plan` at selected base `8f0aa6adab51a8d1004dd64414a530736794db58`, then produce clean upstream commit `U1`.
- Record final upstream tip `U2` in the local parent validation candidate with Runtime pin, SidecarEnsure pin, and live selected-identity docs, then complete local exact-artifact validation. Publish/verify `U2` only during separately authorized remote closeout.
- Exact-artifact proof runs only from committed `P1` and must prove selected source, gitlink, version, RID, stamp/hash, detached authority, immutable launch identity, and executed bytes.

## Accepted Finding Dispositions

| ID | Accepted current defect | Least route | Required implementation proof |
| --- | --- | --- | --- |
| F-01 | undo/revert and redo/unrevert can emit `session.updated` without a preceding dirty message/part event | treat a changed revert field in the existing session edge as a transcript boundary | undo/redo from complete and dirty states each issue one bounded materialization and converge without polling |
| F-02 | baseline failure can terminalize without an explicit accepted-prefix drain order | close later admission, drain every accepted entry to no-projection disposition, then fault | held baseline plus products before/at/after closure proves FIFO prefix handling and zero post-close acceptance |
| F-03 | publication can race route unregister/queue closure or stop traversal after an observer throw | direct linearization in existing publisher/route queue lifetime | held publish/unregister/close and throwing-observer cases prove exactly-once acceptance for each registered configured route and no abandoned accepted product |
| F-04 | semantic archive filtering can discard an ordinary zero-part message | classify protocol by proven metadata/grammar, never by part count | ordinary zero-part user/assistant rows round-trip; proven empty protocol rows remain omitted |
| F-05 | shared prompt payload permits synchronous and asynchronous `noReply:true`, but prior planning conflated their result contracts | implement and test the four-row endpoint/result matrix; ambiguous async outcomes block | exact status/body, Runner/model activity, event order, cancellation, timeout, and no-retry cases for all four rows |

Duplicate undo/redo and route-teardown reports are merged into F-01 and F-03. The commit-header proposal is rejected rather than repaired. The former B-01 publication-first stop is retired and was never product architecture.

## Rejected Plan v4 Machinery

- `X-OpenCode-Input-Committed` and its raw-response/OpenAPI/Runtime recovery path;
- GET-based confirmation of ambiguous async/noReply writes;
- an arbitrary-precision external admission coordinate as a new prompt protocol;
- prompt-specific durable live-owner rows and stale-row process-reentry recovery;
- a new public/persisted `BaselineUnavailable` state;
- a cross-reconnect automatic permission-reuse attempt ledger;
- a generic observer-isolation framework instead of repairing selected publication directly;
- an opaque-token/unbounded-successor transcript state machine beyond one existing pending event-owned materialization;
- any new table, public event envelope, persisted event history, retry/replay service, background recovery worker, route substitution, or second executor.

Compaction still requires an unambiguous private finality fact, but this handoff does not lock the V4 key/value encoding. Implementation must use the smallest existing metadata/projector surface or block the affected mode.

## Retained Limits And Alternate Paths

No new or changed numeric limit is introduced by this synthesis.

| Existing boundary | Retained semantics |
| --- | --- |
| 30-second initial acquisition/current reconnect-attempt budget | applies to response, connected edge, and baseline; breach faults the current attempt according to existing lifecycle rules |
| 30-second complete-event idle deadline | complete events reset it; comments/partial bytes do not; breach enters same-route reconnect/terminal classification |
| 1-second reconnect delay | precedes a same-route attempt; never authorizes route substitution |
| 30-second total write deadline | races exact authority once; deadline victory permanently blocks confirmation for that invocation |
| at most one existing exact ambiguity authority read | allowed only for families already having row-specific proof; async/noReply has none after header deletion |
| one bounded status-map read per managed baseline | follows child-route installation; newer events win |
| one transcript-window read per pending event-owned materialization | completion does not self-enqueue or spend a retry |

Retained alternate paths are only same-route reconnect, the two configuration-selected primary topologies, explicit host re-entry after a terminal generation fault, explicit idle maintenance/import/backfill, and existing summary-only versus archive producer modes. None is a defect fallback.

## Expected Changed Surfaces

### Selected upstream

- `packages/core/src/event.ts`
- `packages/core/src/session/maintenance.ts`
- `packages/core/src/session/projector.ts`
- `packages/core/src/session/transcript-window.ts`
- `packages/opencode/src/bus/global.ts`
- `packages/opencode/src/event-v2-bridge.ts`
- filtered/global event route handlers
- `packages/opencode/src/session/prompt.ts`
- `packages/opencode/src/session/revert.ts`
- `packages/opencode/src/session/compaction.ts`
- session HTTP groups/handlers, tracked OpenAPI, generated v2, and narrow frozen-v1 summarize typing
- matching upstream tests and current docs

### Parent repository

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- Runtime transport/protocol parsing and selected-sidecar resolver/pins
- Core contracts only where the already-selected source echo/status facts require them
- Controls archive/convergence consumers without visible UI changes
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
- matching Runtime, Controls, DebugHost, and SampleHost tests
- current-state, control-contract, transcript-projection, selected-identity, and validation docs

WU0 must replace this surface list with an exact caller/deletion inventory before edits. Discovery of an unmapped material writer, route owner, or consumer is B-03, not permission to enlarge architecture.

## Implementation Work Units

Execution order is `WU0 → WU1/local U1 → WU2/local parent candidate → WU3/P1 → WU4 → separately authorized publication`. The required later explicit implementation prompt was received before WU0.

### WU0 — Exact inventory and direct-repair gate

- Verify the assigned worktree, parent task branch, selected upstream base, and task-scoped upstream branch.
- Map every fallback, refresh, polling/watchdog, transcript materialization, write reconciliation, interaction reconciliation, Runner/admission writer, compaction writer/finalizer, event observer, route queue, generated contract, and consumer.
- Map each caller to deletion, one retained direct action/read, or B-03.
- Freeze the four-row prompt matrix and the five finding proof cases against exact source call sites.
- Do not add machinery to satisfy an unmapped row.

### WU1 — Selected upstream event, prompt, and compaction repairs

- Repair selected event traversal and route queue registration/unregister/closure for F-03.
- Make revert/unrevert’s existing `session.updated` fact sufficient for F-01 without a new event type.
- Enforce existing Runner ownership before prompt/command effects and implement F-05’s four endpoint/result rows without a commit header or recovery GET.
- Keep permission baselines read-only; preserve post-permit reuse only through an already-existing exact owner.
- Enforce atomic `(sessionID, contextID)` staged uniqueness.
- Repair compaction admission/finality, shared classification, semantic archive projection, source echo, and F-04 zero-part preservation through existing metadata/projector surfaces.
- Declare summarize 409 and update tracked/generated contracts without widening `/message` or adding the rejected header.
- Run focused upstream proof and commit clean `U1` locally.

### WU2 — Upstream source handoff

- Record `U1` branch, selected base, tip, tree, clean state, generated diffs, and validation.
- Record final local-only upstream tip `U2` in a local parent candidate and continue parent implementation, pins, docs, tests, sidecar proof, and validation without publication.
- During separate authorized closeout, verify the exact approved remote/ref shape, publish or verify `U2`, and prove remote reachability before pushing the parent.

### WU3 — Parent Runtime and consumers

- Delete fallback routes, polling/watchdogs, broad repair refreshes, completion-driven refresh retries, guessed identity, interaction disappearance confirmation, and unsupported advanced automatic features.
- Implement readiness, permits, ordered controls, F-02 baseline-failure ordering, same-route reconnect, and late-join/terminal behavior through existing queue/generation paths.
- Implement direct event dispositions and one pending event-owned transcript materialization, including F-01.
- Implement exact write outcomes and F-05 without response-driven projection or GET confirmation.
- Validate producer semantic archive/source echoes and F-04 without Runtime reconstruction.
- Preserve Controls display normalization; remove only the Zellij duplicate pending-presence inference.
- Rotate gitlink, both operational pins, and live identity docs to local `U2`, then create coherent local parent commit `P1` before publication.

### WU4 — Exact-artifact validation and durable handoff

- Run focused, fast, matching slow-risk, upstream, generated-contract, and exact-artifact validation from committed `P1`.
- Exercise both configured event topologies against exact selected bytes with deterministic objective protocol scenarios and no LLM judgment.
- Inspect final source/generated/docs diffs, outgoing history, gitlink reachability, pins, artifacts, blockers, and task-branch status.
- Commit only coherent task changes. Publication/integration remains separately authorized.

## Acceptance Criteria

- **AC-01:** no route substitution, polling/watchdog, broad refresh, completion retry, guessed identity, pending-disappearance confirmation, or Controls/sample convergence repair remains.
- **AC-02:** only create bypasses active identity; ordinary writes require listener, connected edge, baseline, and current permit.
- **AC-03:** managed and filtered topologies preserve listener-first ordered delivery, same-route reconnect, current-epoch baselines, and no cross-topology fallback.
- **AC-04:** F-02 closes admission before terminal disposition, drains every accepted prefix entry in FIFO order without projection when baseline is unavailable, and accepts nothing afterward.
- **AC-05:** F-03 proves route registration/publication/unregister/closure linearization and continued selected traversal after unrelated observer faults, with exactly one acceptance per registered configured route.
- **AC-06:** every selected event has direct action, named aggregate, no-op, or owner-local failure; event-read completion never self-enqueues.
- **AC-07:** F-01 makes undo/revert and redo/unrevert converge from changed revert metadata on the existing `session.updated` edge.
- **AC-08:** the four F-05 prompt rows have exact status/body, owner, execution/no-execution, event, cancellation, and ambiguity behavior; no commit header or recovery GET exists.
- **AC-09:** every write has exact pre/post-effect authority, deadline winner, cancellation, and generation-fence semantics; unresolved lanes block without retry.
- **AC-10:** Runner-owned compaction admits before mutation, differentiates explicit and automatic origins/modes, finalizes atomically before readiness edge, and never uses caller lifetime as owner lifetime.
- **AC-11:** one producer classifier feeds live, maintenance, recall, turns, Runtime, and Controls; raw descriptors/tail partition positions exactly once and semantic continuity adds no raw ownership.
- **AC-12:** F-04 preserves ordinary zero-part rows while proven protocol machinery remains omitted; archive counts/revision/echoes match the returned semantic body.
- **AC-13:** pending-interaction baselines issue zero writes; exact replies require exact current revision and response; no new reuse ledger or ambiguous history exists.
- **AC-14:** summarize 409, v2 source echo, generated artifacts, frozen-v1 summarize amendment, Runtime, docs, and tests agree; `/message` body and response-header contracts are not widened.
- **AC-15:** final local upstream tip `U6`, parent gitlink, Runtime/SidecarEnsure pins, live docs, committed parent candidate, and executed exact-artifact bytes identify one selected upstream commit; remote reachability is additionally required before authorized parent integration/push.
- **AC-16:** no new API, table, state machine, background service, retry/recovery system, fallback, alternate executor, technical limit, visible UI, or unrelated platform/storage/plugin redesign enters the candidate.

## Validation Strategy

### Focused deterministic proof after implementation

- held publish/unregister/queue-close and throwing-observer tests for F-03 in both topologies;
- held baseline/products/closure tests for F-02;
- undo/revert and redo/unrevert event/materialization tests for F-01;
- all four prompt endpoint/`noReply` rows across success, response loss, malformed response, cancellation, exact deadline, event order, and Runner/model activity for F-05;
- ordinary/protocol zero-part archive fixtures through classifier, recall, Runtime, and Controls for F-04;
- fallback/deleted-caller and no-header scans;
- Runner/compaction ownership, mode, failure, finality, classifier, partition, source-echo, and semantic recall tests;
- read-only pending-interaction baselines, exact reply authority, staged uniqueness, child baseline ordering, and Zellij pending-authority tests;
- OpenAPI/v2 generation, frozen-v1 summarize typing, declaration/package emission, and idempotence checks;
- upstream branch/base/tip/clean/reachability plus parent gitlink/pin/docs identity proof.

### Repository validation after implementation

- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
- every additional matching risk group selected from final touched paths, then all-slow when required
- upstream focused tests and package typechecks through repository-supported commands
- unconditional exact selected source/gitlink/version/RID/stamp/hash/detached-authority/immutable-launch/executed-byte proof
- exact-artifact managed `/global/event` and advanced filtered `/event` scenarios
- Windows-native validation only if final paths reach Windows-specific behavior; from WSL it remains operator-owned and `not run`

Planning validation status: **not run** for executable proof during planning. Focused implementation evidence follows.

## Implementation Record — 2026-07-20

### Latest integration merge

- Fetched integration authority `origin/dev` at `7ac58f42b4dbc01dfcc72a6c826c3c248db64cb7`.
- Merged it cleanly into `ai/event-runtime-convergence-plan` at parent merge commit `d593a5a339f02aea33f8aed2f024e938dabd3f25`.
- The merged parent records selected upstream `8f0aa6adab51a8d1004dd64414a530736794db58`; local upstream `U1` is based directly on that selected commit, so no additional upstream merge was required.
- The merge introduced the current local-completion policy, which supersedes every publication-first B-01 stop recorded by the earlier handoff.

### WU0 disposition

- Explicit implementation authority was received after max-confidence review closure.
- Existing event listener, GlobalBus, prompt/noReply, staged-context, and archive projection surfaces admitted direct repair.
- Exclusive pre-mutation compaction ownership/finality was converted to B-03a rather than adding a Runner lifecycle contract.
- Prompt/command ownership before all plugin/template/shell effects was converted to B-03b rather than adding the rejected admission/ticket protocol.
- F-01, F-02, parent Runtime convergence, selected-artifact proof, and exact parent contract closure remain unfinished because implementation stopped early; current policy permits and requires completing them locally without publication.

### Local upstream `U1`

| Field | Value |
| --- | --- |
| Branch | `avalonia/event-runtime-convergence-plan` |
| Selected base | `8f0aa6adab51a8d1004dd64414a530736794db58` |
| Commit | `0e23ed9ef235d29c14934fe4e35821798a368cdc` |
| Tree | `9d84367c3c7386ed470c5090f776c291139b4aa1` |
| Commit subject | `fix(opencode): harden event and async input edges` |
| Working state | clean after commit |
| Remote containment | none in current tracked remote refs; deferred closeout state, not a local implementation blocker |

`U1` contains only direct repairs: EventV2 listener fault isolation and selected-listener draining without blocking nested publication; GlobalBus synchronous observer isolation; committed-before-204 async prompts using existing `prompt(..., noReply:true)` plus the existing loop; session-scoped staged-context duplicate rejection; compacted-range source echo; ordinary zero-part archive preservation proof; and generated contract updates.

### Local upstream `U2`

| Field | Value |
| --- | --- |
| Branch | `avalonia/event-runtime-convergence-plan` |
| Parent | `0e23ed9ef235d29c14934fe4e35821798a368cdc` (`U1`) |
| Commit | `d204b35bbbf92e5ecf241fde478b41e7e6d61047` |
| Commit subject | `fix(opencode): unify session runner ownership` |
| Working state | clean after commit |
| Remote containment | none in current tracked remote refs; deferred closeout state, not a local implementation blocker |

`U2` acquires one Runner owner before prompt/command effects, attaches queued prompts and manual compaction to that owner, retains automatic compaction inside the active run, keeps noReply idle-only, and uses an internal commitment signal for exact bodyless async `204` responses. It preserves selected-TUI Stop persistence and existing transcript-backed queue behavior without adding a second queue or external confirmation API.

The tracked OpenAPI regeneration has exactly 17 semantic leaf changes: `/event` parameters; the synchronous and asynchronous prompt descriptions; six accumulated source-owned selected-sidecar routes; and eight accumulated source-owned schemas including compacted range, staged context, turns, archive descriptor, and transcript window contracts. SDK and tracked OpenAPI regeneration were content-idempotent. No forbidden commit header, recovery GET, fallback, retry, technical limit, or alternate executor was added.

### Validation

| Proof | Status | Evidence |
| --- | --- | --- |
| EventV2 focused suite | passed | 48 passed, 0 failed; includes observer defects, interruption cleanup, selected-listener drain, and nested publication |
| Global HTTP API suite | passed | 4 passed, 0 failed |
| Prompt/noReply and staged-context focus | passed | 3 passed, 0 failed; concurrent duplicate staging rerun 1 passed, 0 failed |
| Compacted-range/source-echo focus | passed | 2 passed, 0 failed |
| v2 SDK generation and TypeScript emission | passed | generator completed; second run produced identical task diff |
| Tracked OpenAPI generation | passed | second source generation produced identical semantic/content diff |
| Runner ownership focus | passed | 32 passed, 0 failed across Runner ownership, prompt queue, noReply, manual compaction, following-prompt, and Stop persistence cases |
| JavaScript SDK typecheck | passed | generated SDK typecheck completed after ownership repair |
| Upstream diff checks | passed | `git diff --check` clean before commit; committed upstream worktree clean |
| Core package typecheck | failed | only `test/environment.test.ts(9,69)` TS7053 remained; no task-file type error remained |
| OpenCode package typecheck | failed | TS2322 in `src/mcp/index.ts`, TS2322 in `src/tool/task.ts`, and missing `registerToolCall` in `test/session/compaction.test.ts` remained |
| Broader upstream test run | failed | two session-message timeout cases and full-file HTTP status failures remain outside this focused candidate proof |
| Advanced Runtime class | passed | 390 passed, 0 failed, 8 skipped; skips are explicit managed-global-only child fanout cases covered by the shared topology |
| Managed shared-sidecar class | passed | 159 passed, 0 failed |
| SidecarEnsure identity/lock focus | passed | 345 passed, 0 failed, 1 Windows-only skip from committed `P1` |
| Forced exact selected-source build | passed | source-workspace-cold forced build completed for local `U2`; app-local linux-x64 artifact and detached authority staged |
| Selected-sidecar slow risk | passed | first run found three lifecycle/test-contract defects; exact reruns passed after repair; final `Risk=RuntimeSidecar` passed 64/64 |
| Reconnect/no-polling slow risks | passed | `Risk=RuntimePolling|Risk=RuntimeLifecycle` passed 2/2 |
| Canonical fast solution suite | passed | final run passed 2,382, skipped 12 declared platform/topology cases, failed 0 |
| Complete helper-driven slow suite | passed | first run had one task-receipt provider-script timeout after 15 Runtime passes; exact rerun passed 1/1; final all-slow rerun passed Runtime 16/16 and Controls 19/19 |
| Manual basic prompt/output/idle | passed | authorized Live Smoke displayed `pong` after the protocol-only part repair |
| Manual compact/immediate follow-up | passed | first run exposed ordinary-submit misuse while Compact owned the Runner; repaired harness used existing active-run admission; final frame shows `SETUP`, compaction, and `AFTER` |
| Region acceptance baseline | failed as expected | `artifacts/live-smoke/20260720-222241239-71a6c6a4` reproduced raw completed work rows and missing compact archive projection |
| Region acceptance after `U3` | failed closed | `artifacts/live-smoke/20260720-224615125-3c0f7175` proved Working projection and expansion, then found no terminal Compacted archive region |
| `U5` focused upstream proof | passed | transcript-window 13/13, Runner 28/28, and post-admission reconciliation 1/1 |
| `U5` complete upstream prompt file | failed | 52 passed, 1 skipped, 2 interrupt tests timed out before the new successful-completion reconciliation path executes |
| Parent reconciliation and harness focus | passed | Runtime reconciliation event 1/1 and Live Smoke options 23/23; one initial parallel build collided on an Avalonia PDB and passed when rerun sequentially |
| Exact `U5` artifact and region acceptance | failed | forced exact-source build passed from provisional parent `467606bd`; `artifacts/live-smoke/20260720-230731862-31aa74d7` received reconciliation but observed late structural updates and no Compacted region |
| Formal RC-01 re-planning | passed | `session-id-0110` established escaped summary/prune fibers as the first violated finality invariant and admitted direct awaiting inside existing Runner ownership |
| `U6` transcript-writer finality focus | passed | processor effect 16/16 including held-summary finality, transcript-window 13/13, Runner 28/28, and post-admission reconciliation 1/1 |
| Exact `U6` artifact and region acceptance | failed | forced exact-source build passed from provisional parent `6521058d`; `artifacts/live-smoke/20260720-234528608-cc612f85` proved U6 ordering but still had zero Compacted regions |
| Reopened RC-02 root cause | passed | `session-id-0110` established that Runtime re-added a pending marker intentionally omitted from the complete bounded window, then manufactured stale status |
| Parent RC-02 merge focus | passed | omitted-marker complete-window 1/1, Runtime overlap/removal preservation 5/5, and descriptor projection/expansion 3/3 |
| RC-02 provider-backed compaction attempt | timed out | `artifacts/live-smoke/20260721-000915276-61d33ba0` exceeded the existing 30-second transport deadline before compaction completed; no reconciliation/follow-up/region acceptance was exercised |
| Final exact `U6` region acceptance | passed | `artifacts/live-smoke/20260721-001230259-c1fca7da`: Working 1/expanded 1; collapsed Compacted 1/materialized 0; expanded Compacted 1/materialized 1; reconciliation present; zero dropped Runtime events |
| Final solution build | passed | 0 warnings, 0 errors |
| Final canonical fast suite | passed | 2,386 passed, 12 declared platform/topology skips, 0 failed |
| Final `Risk=RuntimeSidecar` | passed | 64 passed, 0 failed against the selected current-RID artifact |
| Final transcript slow risks | passed | `Risk=TranscriptScroll|Risk=TranscriptRendering` 122 passed, 0 failed |
| Final complete slow suite | passed | Runtime 16/16 and Controls 19/19 |
| Windows-native validation | not applicable | no Windows-specific path changed |

No implementation limit or product fallback was adopted. The async endpoint uses the existing commit and loop paths as its single primary flow; response-loss ambiguity remains blocked as planned. Live Smoke's compact-follow-up mode now selects the already documented coequal active-run submission contract only while Compact still owns a running/tool-wait Runner; ordinary ready-state smoke submissions remain on the normal prompt contract.

## Implementation Handoff Order

1. Receive a separate explicit implementation prompt.
2. Reread current authority and preflight the retained task worktree.
3. Execute WU0 and stop any row that requires architecture beyond this handoff.
4. Execute WU1, validate upstream source, and commit clean local `U1`.
5. Execute WU2 by recording final local upstream tip `U2` in the parent validation candidate without publication.
6. Execute WU3 locally, then create coherent parent `P1`.
7. Run WU4 from committed `P1` and fix only direct defects within the admitted architecture.
8. Publish/verify the final selected upstream tip only during separately authorized remote closeout before pushing the parent.
9. Do not restart planning review automatically. A new material blocker returns to the user as evidence, not as another review wave.

## Done Ledger

- [x] Read current authority and worktree/max-confidence rules.
- [x] Verify the assigned worktree, branch, and plan-only status.
- [x] Preserve frozen Plan v3 identity as the architectural baseline without claiming exact restoration.
- [x] Record frozen Plan v4 as review evidence rather than adopted architecture.
- [x] Deduplicate nine raw Plan v4 P1 entries into seven unique mechanisms.
- [x] Accept only F-01 through F-05 as current-scope corrections.
- [x] Reject the commit header and other V4-only speculative machinery.
- [x] Retire B-01 as a local implementation blocker after merging current local-completion policy.
- [x] Produce this concise terminal implementation handoff.
- [x] Close further planning review by explicit user instruction.
- [x] Receive later explicit implementation authority.
- [x] Complete WU0 and initially convert the two non-admissible ownership paths to B-03a/B-03b.
- [x] Implement, validate, generate, and locally commit clean upstream `U1`.
- [x] Record the local upstream source handoff commit and focused validation.
- [x] Audit selected-TUI queue, manual/automatic compaction, and Stop semantics.
- [x] Implement, validate, generate, and locally commit unified Runner ownership as upstream `U2`.
- [x] Record exact local `U2` in the parent gitlink, Runtime pin, SidecarEnsure pin, and live selected-identity docs.
- [x] Implement GlobalHub close-admission/drain ordering and accepted-prefix failure disposition with focused proof.
- [x] Implement current-epoch event baselines and ordinary-write permits for managed-global and filtered topologies.
- [x] Remove advanced polling, unfiltered event substitution, response-driven repair reads, and pending-disappearance confirmation.
- [x] Add focused F-02 baseline-failure/no-projection and filtered reconnect write-permit proof.
- [x] Complete migration of the broad advanced Runtime test class from deleted refresh/polling assumptions; retain only explicit managed-global-only topology exclusions.
- [x] Record local `U2` in the parent validation candidate with the remaining parent implementation.
- [x] Complete local parent implementation and exact-artifact work without publication.
- [x] Classify publication as not requested and defer remote closeout until separate authority is supplied.
- [x] Reproduce and classify the post-handoff Working/Compacted region acceptance gap.
- [x] Obtain the bounded UI precedent brief and retain the existing disclosure affordance.
- [x] Implement and commit upstream descriptor publication as `U3`.
- [x] Implement and commit post-admission reconciliation plus direct regression proof as `U4`/`U5`.
- [x] Implement parent Runtime event handling and objective Live Smoke region verification.
- [x] Record `U5` in provisional parent `467606bd` and build exact selected bytes.
- [x] Stop incremental patching after the second region-strategy failure and complete formal RC-01 re-planning.
- [x] Await every identified transcript-structural summary/prune writer inside existing Runner ownership and commit clean upstream `U6`.
- [x] Record `U6` in provisional parent `6521058d` and build exact selected bytes.
- [x] Preserve U6 as failed exact acceptance and reopen root-cause analysis against its evidence.
- [x] Implement and focus-test RC-02 complete/no-overlap bounded omission settlement in Runtime.
- [x] Commit the parent RC-02 candidate.
- [x] Pass final Live Smoke Working/Compacted presence, expansion, and archive-materialization proof.
- [x] Run final parent validation and reconcile docs/ledgers.
- [x] Create the final local handoff commit.
- [x] Reopen the user-reported manual-compaction settlement and flattened archive-layout regressions.
- [x] Obtain the archive-layout UI Affordance Precedent Brief and map the preexisting recursive transcript path.
- [x] Implement and commit upstream compacted-range turn facts as `U7`.
- [x] Implement focused Runtime canonical busy/idle settlement and structured Controls archive projection.
- [x] Strengthen Live Smoke to require pre-follow-up compaction settlement plus nested archived `Working` and expandable tool detail.
- [x] Record `U7` in provisional parent `5bc5fb83` and build exact selected bytes.
- [x] Pass exact selected-artifact Live Smoke for pre-follow-up settlement and nested archive structure.
- [x] Run broad final validation, reconcile docs/ledger, and create the superseding local handoff commit.
- [x] Reopen the user-reported missing-first-turn and unavailable-second-archive regressions.
- [x] Map repeated descriptor range ownership and prior protocol continuity through upstream, Runtime, and Controls.
- [x] Commit the complete upstream partition repair as `U8`.
- [x] Add deterministic complete multi-turn, repeated recall, marker association, and dedicated Live Smoke harness coverage.
- [x] Record U8 in a parent candidate and build exact selected bytes.
- [x] Pass exact selected-artifact four-prompt/two-compaction Live Smoke within the authorized prompt budget.
- [x] Run broad final validation, reconcile docs/ledger, and create the superseding local handoff commit.
- [x] Reopen the user-reported missing preceding summary and stale Zellij close-busy regressions.
- [x] Obtain the restoration-only UI Affordance Precedent Brief and map both producer-to-consumer paths.
- [x] Add bounded preceding-summary continuity through the canonical nested transcript renderer without changing U8 recall ownership.
- [x] Use attached current session state as Zellij close authority while retaining the no-session cache fallback.
- [x] Add deterministic summary order, archive lifecycle, and stale-cache/current-session close proof.
- [x] Strengthen Live Smoke with objective summary-first and state-publication evidence.
- [x] Pass exact selected-artifact repeated-compaction proof within the 13/50 prompt ledger.
- [x] Run final build, canonical fast, complete sidecar-aware slow, docs, diff, and clean-upstream validation.
- [x] Reopen canonical source-summary rendering/copy parity and pending-operation close from user screenshot evidence.
- [x] Obtain the restoration-only UI Affordance Precedent Brief and retain the canonical renderer/copy/close surfaces.
- [x] Commit upstream exact preceding-summary transport as `U9` and regenerate the OpenAPI/SDK contract idempotently.
- [x] Implement and focus-test Runtime identity validation, canonical Controls source-summary/copy projection, and Zellij pending-operation close absorption.
- [x] Record U9 in provisional parent `df2d94d8` and build exact selected bytes.
- [x] Pass strengthened four-prompt/two-compaction provider-backed Live Smoke within the new 12/50 prompt ledger.
- [x] Run broad final validation and reconcile docs/ledger.
- [ ] Create the superseding local handoff commit and verify clean parent/upstream state.

## Manual Blocker And Bypass Ledger

| Item | Required proof/authority | Current state | Bypass |
| --- | --- | --- | --- |
| Product implementation | separate explicit implementation prompt | authority received; independent WU1 repair complete | none |
| Direct-repair-only implementation | WU0 proves existing mechanisms cover each required path | direct event/result repairs and minimum approved Runner ownership complete | no new architecture |
| Upstream publication/recoverability | separate authorization and approved-remote containment of final selected upstream tip `U9` | not requested; deferred remote closeout at local `4e676470dc417205af545ee86b738470cd9e144f` | retained worktree/local parent candidate is the required local validation state |
| Exact selected behavior | committed parent candidate plus source/artifact/runtime proof | U9 forced exact-source build, final four-prompt/two-compaction canonical reasoning/Markdown/copy Live Smoke, solution build, canonical fast, and complete sidecar-aware slow validation pass | no bypass; source-only/fake-server proof was not accepted as completion |
| Generator output | repository generation, idempotence, package/type proof | generated and idempotent; package typechecks retain the recorded non-task failures | hand-edited tracked OpenAPI is not completion |
| Windows-native behavior if reached | separate Windows-native operator run | operator-owned/not run from WSL | none |

No bypass is accepted as completion evidence.

## Residual Proof Limits

- Exact V3 text is unavailable in the active artifact; this handoff preserves its recorded architecture and identity, not its bytes.
- User-directed review closure means this plan is terminal but not `planning-saturated` under the max-confidence definition.
- Silent product-event omission under healthy heartbeats remains intentionally undetectable in Runtime; producer and exact-artifact proof own completeness.
- Windows-native platform behavior remains operator-owned and was not reached by this WSL-native change. Publication recoverability remains a separate authorized-closeout obligation; local Runtime/artifact/generated-output proof is complete.
