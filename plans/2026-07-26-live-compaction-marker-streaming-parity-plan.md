# Live Compaction Marker And Streaming Parity Plan

Date: 2026-07-26
Status: QA complete; committed by the containing task-branch handoff commit
Scope: current live-compaction presentation only; completed compact-history authority and recall remain unchanged

## Decisions for Review

None. The user-approved behavior and exclusions are locked below.

## Blockers

None.

## Human Decisions

None.

## Locked Outcome

1. When the physical OpenCode compaction marker arrives, show the existing passive compaction divider immediately.
2. Keep all earlier current-seam transcript rows visible while compaction is still unresolved.
3. Render the physical summary assistant message below the divider and apply its reasoning/text deltas through the ordinary streaming path.
4. When a valid completed catalog descriptor arrives, let the existing coherent catalog/current-seam projection collapse the earlier region and expose the existing expandable compact-history disclosure.
5. If compaction fails or never produces a valid descriptor, keep the earlier transcript visible and retain the marker plus existing partial-output/error presentation. Do not create completed history.

## Explicit Exclusions

- No immediate pre-catalog collapse.
- No pending/provisional compact-region descriptor or catalog schema change.
- No new message, marker, part, row, or correlation identity.
- No second transcript/body authority, local archive, pending-compaction persistence, or snapshot field.
- No special compaction streaming pipeline, polling, replay, refresh fallback, retry loop, timer, or synchronization coordinator.
- No change to selected-region acquisition, catalog pagination, completed-region counts, predecessor-summary continuity, replay/continuation ownership, or one-region-at-a-time recall.
- No new icon, badge, spinner, control, transcript row chrome, nested scroller, or host-shell responsibility.
- No upstream/submodule source change unless implementation evidence disproves the established standard event stream; current source evidence says it does not.

## Baseline And Root Cause

- Upstream persists a physical compaction marker, creates an ordinary assistant message with `summary=true`, and emits ordinary `message.part.updated` and `message.part.delta` facts for reasoning and text.
- Runtime already parses, stores, accumulates, throttles, and notifies those deltas through the same path as other messages.
- The current semantic classifier suppresses every physical compaction marker and every summary message that is not yet the catalog-authorized terminal top-level summary.
- Controls render `TranscriptBaseline.CurrentRows` for history sessions, so the suppressed live message cannot reach the existing marker, reasoning, Markdown/text, or stable-item render paths.
- `compaction.catalog.changed` already triggers coherent catalog and current-seam reacquisition. That completed path correctly creates the descriptor disclosure, cuts the current seam after the marker, and retains the authoritative summary once.

The defect is therefore a current-seam semantic projection gate, not transport buffering, locking, dispatcher starvation, or catalog timing.

## UI Affordance Precedent Brief

### External precedent

- OpenCode TUI renders a passive centered `Compaction` divider as soon as the physical marker is present, then renders the ordinary assistant reasoning/text parts in normal order.
- OpenCode App/Desktop inserts its passive compaction turn divider from that same marker and continues rendering ordinary assistant parts.
- Neither precedent introduces a compaction-specific streaming route, icon, command, or pending archive.

### Local precedent and constraints

- Reuse the existing `CompactionMarkerBlock` and its current text, density, resources, automation behavior, and nonfocusable presentation.
- Reuse the ordinary reasoning/text/Markdown render path for the summary message.
- Reuse the existing completed `CompactionSummaryToggleButton` only after catalog authority exists.
- Preserve one transcript scroller, current rail alignment, theme resources, expansion/focus behavior, and host/control boundary.

### Rejected affordances

- No archive/history/compress icon, chevron, sparkle, progress card, new status row, toolbar action, or duplicate compaction control.
- No pre-completion expansion affordance; there is no completed descriptor or selected-region body authority yet.

### Accessibility and validation

- The live marker remains informational and nonfocusable, matching the current marker surface.
- The completed catalog disclosure retains its existing pointer and Enter/Space activation, automation name/help, and focus restoration.
- Verify marker and streamed content ordering, narrow-width density, theme variants, and no focus theft in headless/manual visual proof. Windows-native visual proof remains operator-owned.

## Acceptance Set

| ID | Acceptance predicate |
| --- | --- |
| LC1 | A current-seam physical compaction marker appears in `TranscriptBaseline.CurrentRows` and in the control before any catalog descriptor exists. |
| LC2 | Before catalog completion, all earlier current-seam rows remain visible and `TranscriptBaseline.Regions` remains unchanged. |
| LC3 | A summary assistant message directly owned by a visible current-seam physical marker is projected before completion; reasoning and text deltas update that same physical message/part identity at normal streaming cadence. |
| LC4 | Unrelated, selected-history, replay, continuation, and non-current summary protocol carriers remain suppressed exactly as today. |
| LC5 | A valid catalog invalidation performs the existing coherent baseline replacement: earlier rows and the physical marker leave the current seam, one completed descriptor disclosure appears, and the exact authoritative summary remains top-level once. |
| LC6 | Failed/cancelled/error summary state without a valid descriptor never collapses the earlier region or creates recall; existing partial content and error presentation remain visible. |
| LC7 | Reconnect, restart, revert/unrevert, and repeated compaction rederive the same result solely from persisted messages/parts, current catalog descriptors, and existing visibility rules. |
| LC8 | No public API, persistence schema, catalog protocol, upstream event, transport cadence, selected-body loader, or new UI affordance is added. |

## Mechanism Map

1. **Producer:** upstream compaction writes the marker message/part, then creates the summary assistant and emits standard part updates/deltas.
2. **Transport:** selected direct SSE or manager-owned global-event fanout delivers the existing message facts.
3. **Runtime reduction:** existing message/part lifecycle transitions and `TryApplyPartDeltaAsync` update `_liveMessages`, publish the baseline, and notify on the normal interval/character threshold.
4. **Current-seam classification:** the repair admits the live physical marker and only its physically parented summary message while preserving all other protocol suppression.
5. **Controls projection:** existing current-row projection and render-state reuse display the marker and incrementally update reasoning/text.
6. **Completion handoff:** the already-existing catalog invalidation barrier reloads the descriptor and current seam together; no descriptor-only intermediate state is introduced.
7. **Outcome:** completed recall remains catalog-owned; failed compaction remains ordinary visible chronology without a compact region.

## Implementation Strategy

### 1. Narrow current-seam semantic admission

Update the internal semantic classifier and its call sites so live-compaction admission is explicitly limited to current-seam classification:

- Identify physical marker messages from `OpenCodeCompactionMessagePart` already present in the visible current-seam input.
- Preserve those marker messages as ordinary semantic rows with their existing physical message IDs.
- Admit `IsSummaryMessage` assistant messages only when their physical `ParentMessageId` names a visible physical marker in that same current-seam input, then classify their terminal/nonterminal role through existing ordinary logic.
- Keep strict catalog validation for `topLevelSummaryMessageId` unchanged.
- Keep selected-region classification in strict historical mode so marker envelopes and summary protocol bodies inside recalled regions remain suppressed and descriptor semantic counts do not change.
- Express the distinction as a narrow classifier input/mode at the three current-seam call sites (convergence, live publication, coherent baseline load), not as mutable session state or a correlation map. The two selected-region call sites must retain strict behavior.

Earliest falsifier: a pure classifier test where `[ordinary rows, physical marker, live summary]` with no descriptor must return all ordinary rows plus the marker and growing summary, while the same summary without its visible parent marker and the same bodies in selected-history mode remain suppressed.

### 2. Preserve the existing streaming path

- Do not branch `message.part.delta` handling by compaction or summary role.
- Do not change streaming thresholds, flush scheduling, event coalescing, dispatcher priority, or Markdown rendering architecture.
- Verify each accepted reasoning/text delta changes the already-projected physical summary row and produces the existing transcript notification behavior.
- If a focused Controls test exposes an unrelated render-application defect, repair only that existing path; do not add a compaction-specific renderer or queue.

### 3. Preserve completed catalog transition

- Leave catalog acquisition, descriptor validation, current-seam cutting, selected-region loading, and descriptor projection unchanged.
- On catalog completion, verify the physical marker is no longer duplicated in current rows, the descriptor disclosure appears once, and the authoritative summary appears once with the same physical message ID and final content.
- Preserve repeated-region ordering, predecessor summary continuity, replay source identity, revert visibility, and selected-region demand retirement.

### 4. Preserve failure semantics

- Do not infer completion from marker presence, summary text, session idle, or timestamps.
- Without a valid catalog descriptor, do not collapse or expose recall.
- Keep the marker and any admitted physical summary parts visible through ordinary chronology; retain the existing runtime error/interruption presentation rather than inventing compaction error state.

### 5. Update current documentation

After executable behavior is proven, update:

- `docs/reference/transcript-projection.md`: pre-catalog marker and live-summary projection, completed catalog transition, and failure behavior.
- `docs/architecture/current-state.md`: live parity behavior and unchanged completed-history authority.
- `docs/reference/control-contract.md` only if its current live compaction/status wording is incomplete or contradictory after implementation; do not widen public APIs.
- `plans/README.md`: route this plan as the current live compaction marker/streaming parity implementation ledger after implementation starts.

## Proof Plan

### Gate 1 — Pure semantic proof

Add focused `OpenCodeTranscriptSemanticClassifierTests` for:

- marker visible without catalog;
- reasoning-only and growing-text summary visible when parented to that marker;
- unrelated summary still hidden;
- strict selected-region mode still hides marker/summary protocol rows;
- terminal summary before catalog does not create a region;
- catalog-authorized summary remains valid and unique.

Do not proceed to broader lifecycle work until this test falsifies the current suppression and passes with the narrow admission rule.

### Gate 2 — Runtime event-sequence proof

Use the existing fake selected-event/server harness to deliver:

1. ordinary pre-compaction rows;
2. marker message and marker part;
3. summary message and reasoning/text part starts;
4. multiple reasoning/text deltas;
5. terminal summary update with catalog still empty;
6. successful catalog descriptor plus `compaction.catalog.changed`.

Assert at every checkpoint:

- marker timing;
- no early region/collapse;
- monotonic physical summary content and normal transcript notifications;
- no HTTP repair/polling requirement;
- coherent completed replacement;
- one descriptor and one top-level summary.

Add sibling sequences for failed/error summary with no descriptor, reconnect/baseline hydration, revert visibility, and a second compaction after one completed descriptor.

### Gate 3 — Controls headless proof

Prove with the real control projection/render path:

- the existing marker block appears before catalog completion;
- earlier messages remain rendered;
- reasoning and text blocks update incrementally without replacing the physical summary row;
- no new chrome or focus target appears;
- catalog completion removes the live marker/current region and presents the existing completed disclosure without duplicate summary content;
- failure leaves earlier rows, marker, and existing error/partial content visible.

### Gate 4 — Repository validation

Run from the implementation task worktree at final source state:

1. focused Runtime and Controls tests by exact name;
2. zero-warning solution build;
3. `bash scripts/run-fast-tests.sh`;
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` because the change affects selected-sidecar live transcript claims;
5. any directly matching existing compaction/Controls slow tests identified by `docs/playbooks/test-selection.md`;
6. broader all-slow suite only if the focused risk route or reached siblings show cross-area effects.

Runtime/artifact claims require the repo-selected current-RID custom sidecar route. Fake-server and source tests are supplemental, not substitutes. Do not evaluate LLM response quality or add model-judged tests.

### Gate 5 — Visual and accessibility status

- WSL headless marker/stream/collapse transition: required.
- Windows-native interactive visual smoke: operator-owned, `not run` unless separately performed outside WSL.
- Formal accessibility validation: not required for this unchanged-affordance repair; verify existing automation/focus behavior deterministically.

## Done Ledger

| Item | Status |
| --- | --- |
| Current authority, Candidate B boundaries, and active projection reference inspected | DONE |
| Upstream TUI/Desktop marker and summary streaming precedent inspected | DONE |
| Producer-to-Control root cause traced | DONE |
| Immediate-collapse alternatives reduced and rejected | DONE |
| Final marker-first/no-early-collapse design confirmed with user | DONE |
| UI Affordance Precedent Brief completed | DONE |
| Current-seam classifier repair implemented | DONE |
| Focused semantic, Runtime, and Controls proofs implemented | DONE |
| Current docs and plan routing updated | DONE |
| Required build/fast/slow/current-RID validation passed | DONE |
| Final task-branch QA handoff commit created | DONE |

## QA Evidence

- Pure classifier proof: the first exact live marker/summary falsifier passed `1/1`; the focused classifier plus Runtime compaction sibling selection later passed `23/24` before one stale no-catalog replay expectation was corrected to require the now-visible marker, and that exact sibling then passed `1/1`.
- Runtime sequence proof: `LiveCompactionStreamsPhysicalSummaryBeforeCoherentCatalogReplacementWithoutHttpRepair` passed and observed the same summary id across reasoning and two text-delta publications, no delta-triggered HTTP reads, terminal pre-catalog retention, then one coherent descriptor and one authoritative summary.
- Failure/hydration proof: the test harness initially expected a prompt-error supplement in a chronology where the generic error event did not own that supplement. The repaired proof uses the established Runtime `LastError` contract, retains the exact pre-catalog rows with no region, and leaves rendered supplement visibility to the dedicated Controls fixture. No production fallback or error branch was added.
- Controls headless proof: the first run found only a fixture-label mismatch between non-overflow and overflow marker text. After correcting the expectation, both success and failure tests passed `2/2`, including passive marker reuse, earlier-row retention, stable summary view-item identity across reasoning/Markdown growth and catalog replacement, no marker button/focus theft, one descriptor disclosure, and visible failure supplement.
- Existing repeated-compaction, predecessor, restart/snapshot, revert/unrevert, and strict selected-history siblings remain in the focused Runtime selection and repository suites; final validation evidence is recorded below when those gates complete.

## Final Validation Evidence

| Proof | Result |
| --- | --- |
| Earliest exact classifier falsifier | PASSED, `1/1` |
| Final focused Runtime compaction selection | PASSED, `33/33` |
| Final focused Controls compaction selection | PASSED, `6/6` |
| Exact notification-settlement rerun after broad-suite race repair | PASSED, `1/1` |
| `dotnet build OpenCodeAvalonia.sln -m:1` | PASSED, `0` warnings and `0` errors |
| `bash scripts/run-fast-tests.sh` | PASSED final run: Core `36`, Runtime `1,394` with `8` expected platform skips, Controls `567`, DebugHost `85`, Zellij SampleHost `327`, LSP Broker `13`, deterministic LiveSmoke `24`, Controls shaping `5`; total `2,451` passed, `8` skipped, `0` failed |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | PASSED, current-RID app-local custom sidecar verified, Runtime `66/66` |
| Helper-driven exact `ExpandedCompactionRegionInsertAndRemovePreserveDisclosureViewportAnchor` plus `TranscriptAutoFollowsCompactionSummaryTailGrowthFromNoScrollbarToScrollable` | PASSED, Controls `2/2` |
| WSL Avalonia.Headless marker/stream/catalog/failure proof | PASSED through the focused Controls tests above |
| Windows-native interactive visual smoke | NOT RUN, operator-owned outside WSL |
| All-slow suite | NOT RUN; focused RuntimeSidecar plus the two directly reached Controls slow tests passed and exposed no cross-area mechanism requiring broader slow coverage |

The first two canonical fast attempts each failed only the new Runtime event-sequence test: the first required an observer callback before it had settled, and the second incorrectly required every intermediate text delta to produce its own notification despite the locked normal coalescing cadence. The test now waits for final observer settlement and asserts same-id monotonic observed states while preserving explicit baseline checkpoints for each delta. The exact regression and final canonical fast route passed after that test-only repair; production cadence was not changed.

## Manual Blocker And Bypass Ledger

| Item | Status | Effect | Required disposition |
| --- | --- | --- | --- |
| Windows-native visual transition smoke | NOT RUN / operator-owned | Does not block WSL implementation or deterministic headless proof; blocks any claim of Windows visual validation | Report honestly and hand the documented native route to the operator if requested |
| Bypasses or fallback behavior | NONE | No accepted proof bypass | Do not introduce one during implementation |

## Expansion Options

None. Pre-catalog collapse, pre-completion recall, pending catalog state, and new compaction lifecycle events are deliberately excluded rather than deferred obligations.

## Completion Standard

Implementation is complete only when the marker is visible before catalog completion, the physical summary visibly streams through the ordinary path, earlier rows remain until a valid descriptor exists, successful catalog completion yields the existing single collapsed region and summary, failure yields no collapse, strict historical suppression remains intact, docs are current, required validation is honestly recorded, and the complete unit is committed locally on the implementation task branch.
