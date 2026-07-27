# Streaming UI Input Responsiveness Plan

Date: 2026-07-26

## Status

- Phase: the implementation/test candidate and its automated proof were accepted by the complete fresh review. Closeout was later authorized; current `origin/dev` at `97cfa251c10b119e432ec467a13e7ceef8c363d0` was integrated by merge commit `c6f62d36d7f04ef0768d335e6c4919296f06cf70`, two reached proof-fixture defects were repaired, and final integrated validation passed. The final closeout commit, push, root sync, and cleanup outcome belong to the external handoff rather than being self-certified here.
- Production/test assessment: the complete fresh review accepted requirements 1-14, including deterministic history-Markdown, inter-batch input ordering, multi-control fairness, hidden-presentation, exact render identity, terminal-cache behavior, selected-compaction retirement settlement, and test-resource cleanup. It failed requirement 15 only for `QA-LEDGER-01` before this repair. Windows-native perceptual proof remains separately operator-owned.
- Current plan path: `plans/2026-07-26-streaming-ui-input-responsiveness-plan.md`.
- Handoff state: closeout is authorized and the integrated candidate is validated. Final commit identity, push containment, protected-root sync, and cleanup belong to the external closeout handoff. Operator-owned Windows perceptual validation remains a separate later action.

## Decisions for Review

- None block implementation.
- The existing Runtime cadence values remain unchanged. Any later change to timing, frame, concurrency, or latency limits requires measured evidence and explicit review rather than an invented threshold.
- Gate B passed with two independently replenished controls. The existing one-pending-background-request-per-control pumps remain the scheduler; the conditional shared scheduler was not authorized or added.

## Blockers

- None for implementation or automated validation.
- None for this plan-ledger repair; `QA-LEDGER-01` is repaired by evidence classification and is not a manual/operator blocker.
- Operator-owned Windows interaction proof is not yet available. It is required before claiming the original desktop typing/scrolling symptom is perceptually resolved, but it does not block the local implementation and deterministic proof unit.

## Outcome

Keep typing, pointer input, scrolling, tab switching, and interaction in one pane responsive while one or several other panes stream output, without making streaming visibly jerky and without dropping semantic response content.

Batching and yielding are separate requirements:

1. Coalesce redundant intermediate visual revisions while retaining the latest cumulative semantic session state.
2. Apply one bounded transcript presentation batch.
3. Return completely from that dispatcher callback.
4. When more streaming work is pending, post a new callback below input priority instead of draining again inline.
5. If keyboard, pointer, or scroll work is pending, let it run before the next streaming callback.
6. Across multiple controls, prevent one hot stream or the aggregate of many streams from monopolizing the dispatcher.

The implementation must not add artificial idle delay when no input is pending. Smooth visible streaming should continue at the existing Runtime cadence.

## User-Visible Acceptance

- A continuously replenished stream cannot keep the UI dispatcher inside one callback or an immediately continued drain loop.
- Pending input runs before the next transcript-only/background batch, including when the next batch was queued reentrantly by the preceding batch.
- Multiple simultaneously streaming controls remain fair: a hot control cannot starve input or indefinitely prevent another visible control from advancing.
- Streaming remains visually progressive rather than pausing until completion.
- Every semantic delta remains represented in authoritative session state. Only superseded cumulative visual snapshots may be skipped.
- Completion, error, cancellation, reset, session replacement, and history hydration converge to the exact latest transcript with no stale background render publication.
- A detached or effectively hidden control does not continue doing avoidable transcript parse/layout/scroll work; it catches up once when presentation becomes visible again while preserving required host-facing state and events.
- Approval, question, error, state, cancellation, and other urgent operator facts are not delayed behind transcript prettiness work.

## Current Baseline And Verified Regression

The batching/yielding design still exists; this is not a wholesale restoration of deleted machinery:

- Runtime retains cumulative delta accumulation, character/time cadence, adjacent event coalescing, and bounded observer delivery.
- `OpenCodeControl.QueueSyncFromSession(...)` merges pending scopes.
- `FlushQueuedSyncFromSession(...)` applies one scope and calls `RepostQueuedSyncIfNeeded()` after returning from the apply body.
- Transcript-only work posts at `DispatcherPriority.Background`; urgent/mixed scopes may use the foreground lane.
- Existing Controls tests prove one-control input priority and reentrant repost behavior.
- The streaming Markdown coordinator still provides one in-flight parse per message/block, latest-pending coalescing, background parsing, and stale-result suppression.

The current production regression is narrower and concrete:

- Both `OpenCodeControlViewModel.SyncMessages(...)` and `SyncTaskActivityTranscriptRows(...)` set `streamingMarkdownMessageId` to `null` for every `IOpenCodeTranscriptHistorySession`.
- The canonical built-in `OpenCodeRuntimeSession` implements that interface.
- Its live assistant Markdown therefore bypasses the existing single-flight coordinator and can use the synchronous full Markdown render path during UI-thread transcript sync.
- `ResolveStreamingMarkdownMessageId(...)` already contains the desired semantic guard: Markdown enabled, a live assistant-tail state, and only the latest incomplete assistant Markdown message.

Additional reached amplifiers are in scope for proof and narrow repair:

- Each control owns an independent pending background pump; current tests do not prove sustained aggregate fairness across several controls.
- Streaming Markdown completion, presentation diagnostics, transcript auto-follow, and visibility lifecycle are sibling background-post paths that must not bypass the inter-batch yield contract.
- Detached or inactive controls can remain subscribed to session changes even after transcript-presentation detachment.
- Full projection diagnostics, visual-tree tail scans, repeated auto-follow correction, and nonvirtualizing layout can amplify each update. They are measured follow-ups, not presumed first redesign targets.

## Locked Behavioral Contract

- Runtime/session state remains the lossless semantic source of truth. Do not coalesce or drop raw semantic deltas, completion/error boundaries, approvals, questions, cancellation, or lifecycle facts.
- Intermediate visual states are disposable when a newer cumulative state for the same control/message is already retained.
- Avalonia-bound collections, view items, property notifications, controls, layout, focus, and scroll mutations remain on the UI thread.
- Pure Markdown parsing and other safe immutable computation may run off-thread with version/generation checks before UI publication.
- Transcript-only streaming/prettiness work is lower priority than input. Urgent/mixed operator state retains foreground escalation.
- A yield means the current callback ends and remaining work is newly posted. `Task.Yield()` or another continuation inside the same logical drain is not accepted as the fairness mechanism.
- Hidden presentation suppression must not stop or reset sessions, lose host-visible unread/task/approval facts, or create a SampleHost-only runtime workaround.
- No public API expansion is expected. No Avalonia Developer Tools are permitted.

## Reduction Check

### Preferred: patch the current mechanism

- Remove the two history-interface eligibility exclusions and reuse the existing semantic live-message selector and single-flight coordinator.
- Close deterministic gaps in the existing one-batch/repost contract and route all transcript-only sibling callbacks through the same below-input behavior.
- Suppress detached/hidden transcript presentation work with one authoritative catch-up on reattachment.

Prediction: when an input checkpoint becomes pending after one streaming apply, it executes before every subsequently reposted transcript-only apply; final transcript state still converges exactly.

### Subtract optional work

- Avoid duplicate per-update presentation diagnostics, visual-tree scans, or auto-follow posts when their observable result is unchanged.
- Avoid hidden transcript render/layout work rather than adding more scheduling machinery to process it.

Prediction: measured dispatcher occupancy falls without changing streaming semantics or host contracts.

### Contingent reimplementation

- Do not add a new shared scheduler merely because multiple controls exist.
- Add an internal dispatcher-scoped fair scheduler only if the earliest multi-control proof demonstrates that independent one-pending-per-control pumps still permit aggregate starvation after transcript-only paths are correctly classified.
- If required, that scheduler owns one latest pending presentation request per control, services controls fairly, applies at most one control batch per dispatcher callback, returns, and reposts below input priority. Concrete helper/class placement remains revisable.

Prediction: under sustained load from several controls, input runs between callbacks and every non-retired control receives bounded service opportunities without semantic loss.

## Implementation Work Units

### WU1 — Restore the existing live Markdown path

1. In both full transcript sync and task-activity transcript-row sync, remove the blanket `IOpenCodeTranscriptHistorySession` exclusion.
2. Use `ResolveStreamingMarkdownMessageId(...)` as the single eligibility authority for the latest incomplete live assistant Markdown message.
3. Preserve ready/history/completed rendering behavior and current render-cache bounds.
4. Verify coordinator generation/retirement behavior for completion, error, cancellation, reset, session replacement, detach, and history hydration.
5. Ensure the terminal transition reuses a current cached/background result where possible; do not introduce a one-time synchronous terminal reparse regression. Repair this only if focused proof shows the current cache transition misses.

Likely production surfaces:

- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Rendering.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeStreamingMarkdownRenderCoordinator.cs` only if lifecycle proof exposes a real gap

### WU2 — Make inter-batch yielding an explicit enforced contract

1. Audit every transcript-only streaming entry into `QueueSyncFromSession`, Markdown render availability, presentation diagnostics, and auto-follow.
2. Preserve one coalesced apply per background callback, then return before reposting remaining work.
3. Remove or redirect any transcript-only inline flush, synchronous continuation, foreground escalation, or parallel callback path that bypasses the background pump.
4. Preserve foreground escalation only for state/error/approval/question/capability/cancellation and other genuinely urgent mixed scopes.
5. Do not add a delay or tune Runtime cadence as a substitute for dispatcher fairness.

Likely production surfaces:

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Rendering.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs` only for a proven sibling bypass

### WU3 — Close multi-control and inactive-presentation behavior

1. Prove sustained fairness with at least two independently replenished controls, not only one control with one pending update.
2. First retain the existing per-control pumps if they satisfy the multi-control proof after WU1/WU2.
3. If that proof fails, introduce the minimum internal Controls-owned shared fairness mechanism described in the Reduction Check; do not expose it through host APIs or a DI/global-shell contract.
4. For detached or effectively hidden controls, continue required session/lifecycle/host-output synchronization but suppress transcript parse/render/layout/scroll work.
5. Mark hidden transcript presentation dirty by generation/state rather than queueing every intermediate revision, and apply one latest authoritative catch-up when visible/attached.
6. Preserve exact unread, approval/question, task, title, state, and session replacement behavior across hidden/visible transitions.

Likely production and proof surfaces:

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
- internal Controls scheduling helper only if the falsification test requires it
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Lifecycle.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeStreamingMarkdownRenderCoordinatorTests.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptScroll.cs`
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` for inactive-tab/pane catch-up behavior

### WU4 — Measure and remove only reached residual work

After WU1-WU3 proof, use existing diagnostics plus narrow internal counters/timing to separate:

- dispatcher queue residence and callback duration,
- Markdown parse/highlight duration and stale-result count,
- projection/render-state apply duration,
- layout/auto-follow/tail-bound diagnostic duration,
- visible versus hidden control update counts,
- per-control service order under simultaneous streaming.

If the original symptom remains, repair the first measured dominant reached cost in this order:

1. redundant full projection diagnostics or render-state scans,
2. repeated unchanged auto-follow/tail visual scans,
3. hidden presentation work not covered by WU3,
4. shared parser concurrency or shared dispatcher fairness if multi-control evidence requires it.

Do not change the intentional `NonVirtualizingStackLayout`, invent an incremental Markdown parser, alter Runtime protocol/cadence, or redesign the global event hub in this unit without a separately promoted evidence-backed plan.

## Earliest Falsification Proofs

### Gate A — Production history-session Markdown path

Create a Controls integration test using the existing history-capable fake session in a live state and a controlled blocking Markdown-render seam. Prove:

- the live parse starts outside the UI thread,
- an input-priority checkpoint completes while the parse is blocked,
- repeated text revisions result in one in-flight parse plus only the latest pending revision,
- the final visible Markdown converges exactly,
- reset/session replacement prevents stale publication.

This test should fail before WU1. If it does not, re-check the assumed production render path before changing source.

### Gate B — Sustained inter-batch input fairness

Create a deterministic Avalonia.Headless test in which a transcript apply requeues more transcript work and at least two controls continue producing updates. Post an input-priority checkpoint only after the first stream batch has applied. Prove the order is:

1. one stream batch,
2. pending input checkpoint,
3. later stream batches.

Also prove both controls eventually display their latest cumulative text and that only one pending background request per owner is retained. Do not use wall-clock smoothness as the automated assertion; bounded waits may guard test completion only.

If the current per-control pump passes this proof, do not add a shared scheduler. If it fails after transcript-only path classification is corrected, the shared fair scheduler becomes authorized current-scope repair.

### Gate C — Hidden presentation suppression

With a control detached or effectively invisible, issue repeated transcript-only changes and prove no Markdown parse/render/layout/scroll presentation work occurs. Then reattach/show it and prove one latest-state catch-up, exact transcript convergence, and preserved required state/unread/task events.

## Proof Matrix

| Requirement | Deterministic proof | Broader proof |
| --- | --- | --- |
| Live history session uses single-flight Markdown | Controlled renderer integration test | `Risk=TranscriptRendering` |
| Input runs between replenished batches | Input-priority ordering test after first apply | Multi-pane operator smoke |
| Several streams are fair | Two-or-more-control service-order/final-state test | Zellij multi-pane operator smoke |
| No semantic loss | Exact final transcript/order assertions through completion/error/cancel | Existing Runtime/Controls fast suites |
| Urgent state is not delayed | Existing and extended escalation tests | Controls rendering risk group |
| Hidden panes avoid presentation churn | Detached/invisible no-render plus one-catch-up test | Inactive workspace-tab operator smoke |
| Scroll remains operator-owned | Headless wheel/keyboard/thumb and anchor siblings | `Risk=TranscriptScroll` and operator smoke |
| Lifecycle rejects stale renders | completion/error/cancel/reset/replacement tests | Controls fast/risk suites |

## Implementation And QA Execution

- WU1 complete: both full transcript and task-activity-row synchronization now use `ResolveStreamingMarkdownMessageId(...)` for history-capable live incomplete assistant Markdown.
- WU2 complete: transcript-only pump, Markdown completion, diagnostics, thinking, focus, follow, anchor, detail, and scroll presentation callbacks are background/lifetime-bound and return/repost rather than draining inline.
- WU3 complete: one presentation lifetime plus one pending fact suppress hidden/detached transcript work while required foreground/host outputs remain live; show/attach establishes a fresh lifetime and one cumulative catch-up.
- Coordinator identity complete: publication verifies message, block, text, generation, epoch, lifetime, and slot incarnation. Remove/clear/rebind and trim-pressure proof rejects stale work and protects completed-undisplayed current slots.
- Terminal cache repair complete: an exact accepted live result enters the existing Markdown cache before message invalidation, preventing a synchronous full terminal reparse on the UI thread.
- Selected-compaction retirement repair complete: transition and invalidation operations register with the existing presentation lifetime, retirement cancels once and awaits their non-faulting settlement chain, and the lifetime CTS is disposed only after owned work stops using it. A fresh visible owner receives a distinct token and cannot be canceled by the retired owner.
- Test-resource cleanup complete: the controlled render helpers release and drain active renders before disposing every `ManualResetEventSlim`; direct ViewModel/session tests use `try/finally`; mounted-control cleanup attempts every reset, window drain, and host-owned session disposal even when an earlier cleanup step fails.
- Gate A passed through the production history-session path with controlled blocked A, hidden B→C turnover, urgent state, fresh catch-up, input ordering, stale A rejection, and exact C publication.
- Gate B passed with two continuously replenished controls: input ran after the first apply and before later background batches, both controls reached revision 4, and each retained only its existing pending background request. No shared scheduler was added.
- Gate C passed for effectively invisible and detached controls: presentation and scroll diagnostics did not advance while hidden, mixed urgent outputs remained current, and reattach performed the latest catch-up.
- Consolidated focused helper route passed 23/23 after exact failure reruns. Included reset, shutdown, attach/detach, selected-compaction drain, single-control priority, urgent escalation, and reentrant repost siblings.

### Failure And Rerun History

1. Earliest helper route failed at compile because an inherited optional-parameter method group did not convert to `Action`; explicit wrapping repaired it.
2. The next compile exposed one direct test caller using the old `SyncFromSession` signature; the controlled caller was updated with presentation ownership.
3. The first focused group passed 11 and failed 4: three test-observation/fixture assumptions and one trim fixture that never marked pressure results displayed. Exact reruns passed after making those fixtures exercise semantic revisions and the actual task/todo replacement seam.
4. The task-row test failed twice while its generic activity fixture remained outside the task/todo replacement route; it passed after using the real `todowrite` replacement facts. No production strategy changed.
5. The first consolidated group passed 20 and failed 3 because preexisting fairness tests used detached controls; mounting them made their visible-presentation precondition explicit. Their exact rerun passed 3/3, and the consolidated rerun passed 23/23.
6. The prior QA owner first ran the mixed urgent falsifier against a candidate that still published transcript presentation too early; it failed, was repaired without changing the selected pump strategy, and then passed. That specifically scoped owner also produced passing focused, build, fast, targeted-slow, all-slow, and project rerun evidence, but later final-review findings required production/test cleanup, so that owner's receipts remained partial and non-accepting for the final tree. This statement does not classify other older production-history receipts.
7. The fresh final owner’s first exact selected-compaction ownership run compiled but failed 0/1 by timing out at the fresh selection checkpoint. The restored projection had legitimately retained expanded disclosure state, so the test clicked it closed instead of starting a fresh load. The fixture now explicitly converges to collapsed before requesting the fresh selection.
8. The second exact run reached and settled the fresh operation but failed 0/1 because it asserted that the old summary object stayed empty after the current projection legitimately reused that object for fresh-owner content. The test already proved emptiness after old-owner settlement and before fresh work; the vacuous post-fresh identity assertion was removed. The third exact run passed 1/1.
9. No repository watchdog timed out during the fresh final-repair run. Current evidence does not establish a separate older timed-out command or test; any disputed older timeout identity remains `UNKNOWN`, so none is invented here.
10. After integrating current `origin/dev`, the first canonical fast run failed the code-block pointer-selection test because its helper aborted on a direct one-tick compositor `InputHitTest`; the exact test and one later fast rerun passed, but the rendering group reproduced the failure. Two preparation-only experiments were removed after they failed the group falsifier. Root-cause review established that Avalonia Headless's supported mouse path pumps compositor work and the direct precondition was redundant beside focus, multiline selection, and keyboard-copy assertions. Removing only that precondition passed the exact test and `Risk=TranscriptRendering` 121/121.
11. The first integrated all-slow run and exact rerun failed the current-sidecar Task parity smoke even though Runtime and ViewModel projection were current. A render-pump experiment was removed after it failed. Root-cause review found the smoke queried `Grid.Row=1` on the child activity `TextBlock`, while the current shared template assigns row 1 to its parent `DockPanel`. Selecting the matching semantic `toolActivityText` passed the exact sidecar test 1/1, `Risk=RuntimeSidecar` 66/66, and the complete slow suite.

### Evidence Classification And Strategy History

Evidence classes used for this accounting:

- **Durable repository evidence:** base `7baa8ba5e9623cd5b984e2a0ac9bf365d937679e`, implementation commit `a9fb7bb9035d4d93d555cfc528b87dfadb229c11`, and first documentation reconciliation `40a457e70420053ea5351bb5eb0401bd83671905`. The latter changes only this plan after the implementation commit.
- **Current QA transfer/review evidence:** the complete fresh review accepted requirements 1-14 for the implementation/test candidate and identified only `QA-LEDGER-01` under requirement 15. It also establishes the two documentation completion-claim failures and ROOT-CAUSE Barrier 1 described below.
- **Unresolved retained history:** exact older production/source strategy-generation numbering, canonical completion-failure count, barrier chronology, owner-return classification beyond the specifically scoped receipt above, and any separate older watchdog timeout are `UNKNOWN` because retained accounts conflict and no durable noncontradictory receipt establishes one account. This plan selects neither account.

The accepted direct production strategy reused the existing per-control pump and Markdown coordinator, preserved urgent foreground facts, made hidden/ancestor catch-up and exact publication/cache ownership explicit, and proved empty-session convergence, stale-publication cancellation, reset/rebind, scroll/focus/diagnostic/thinking behavior, selected-compaction settlement, and two-control fairness. The repair did not add a scheduler, lifecycle state machine, retry, timer, threshold, Runtime seam, cadence/protocol change, public API, layout change, or virtualization mechanism. No disputed older production generation or failure count is assigned to that strategy.

The current documentation accounting is separate and exact:

1. Documentation strategy generation 1 completion claim 1 was disproved because the plan in implementation commit `a9fb7bb9` still described a pending local commit/handoff state.
2. Documentation strategy generation 1 completion claim 2 for reconciliation commit `40a457e7` was disproved by the complete fresh review because unsupported definitive older-history assertions remained.
3. Those are two counted failures in the prior documentation strategy generation. Specifically scoped partial/non-accepting owner returns and ordinary compile/test reruns are not counted as documentation completion failures.
4. ROOT-CAUSE Barrier 1 identified provenance-blind narrative synthesis: the prior strategy patched the latest sentence while retaining neighboring assertions that did not distinguish durable repository facts, current retained review evidence, and unresolved history.
5. Documentation strategy generation 2, logical attempt 1, uses the selected subtractive evidence-classification strategy: preserve accepted production/test and current commit/proof facts, remove unsupported older production chronology, and classify conflicts as `UNKNOWN`. Its focused falsifier rejects any definitive strategy-generation, count, or barrier assertion that lacks one of the named evidence classes above.

### Validation Results

- Earlier focused owner-turnover falsifier: `passed`, 1/1.
- Earlier exact failure reruns: `passed` (coalescing 1/1, trim 1/1, task-row/terminal cache 1/1, two-control fairness 1/1, visible pump siblings 3/3).
- Earlier consolidated focused helper route: `passed`, 23/23.
- Fresh exact selected-compaction route: `failed` 0/1 by fresh-start timeout, then `failed` 0/1 on the invalid post-fresh identity assertion, then `passed` 1/1 after the fixture repairs above.
- Fresh lifecycle/fairness/Markdown/resource group: `passed`, 13/13.
- Fresh coordinator class route covering A→B→C behavior, slot incarnation, trim pressure, block ordinal, stale cancellation, and renderer cleanup: `passed`, 12/12.
- Fresh direct ViewModel/cache/session and compaction-drain cleanup group: `passed`, 5/5.
- Final compaction ownership/drain sibling rerun after the last production mutation: `passed`, 3/3.
- `dotnet build OpenCodeAvalonia.sln`: `passed`, 0 warnings and 0 errors.
- `bash scripts/run-fast-tests.sh`: `passed`, 2,466 passed and 8 skipped. Project counts: Core 36/36; Runtime 1,394 passed with 8 skipped; Controls 582/582; DebugHost 85/85; Zellij 327/327; LSP Broker 13/13; deterministic LiveSmoke 24/24; Controls Shaping 5/5.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`: `passed`, Controls 121/121.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"`: `passed`, Controls 19/19.
- `bash scripts/run-slow-tests-with-sidecar.sh`: `passed`, Runtime 19/19 and Controls 21/21.
- Implementation-candidate hygiene and committed review: `passed` (`git diff --check`, staged `--check`, unresolved-path check, conflict/stale/perceptual-wording scans, status/name/stat/full-delta review, Zellij absence, and generated/temp artifact review). The exact documented 20-file implementation/test/docs unit is committed locally as `a9fb7bb9035d4d93d555cfc528b87dfadb229c11` (`fix: keep streaming transcript presentation responsive`), with no subsequent product or test change.
- Complete fresh review of the implementation/test candidate: requirements 1-14 `passed`; requirement 15 `failed` only for `QA-LEDGER-01` before this repair. This record does not claim external post-commit acceptance of the plan-only repair.
- Product build/tests for this plan-only ledger repair: `not applicable`; no production, test, contract, build, Runtime, sample, or configuration content changed, and the unchanged implementation tree retains the receipts above.
- Windows multi-pane interaction/perception: `not run`, operator-owned Windows-native route; nonblocking for deterministic local handoff but still blocks wording that the original perceptual desktop symptom is resolved.

Post-integration closeout validation on the final production and proof-fixture tree:

- Current `origin/dev` integration: `passed`, merge commit `c6f62d36d7f04ef0768d335e6c4919296f06cf70`; the five overlapping paths merged automatically and retained both task-row and streaming-responsiveness behavior.
- Initial combined streaming/task-state overlap group: `passed`, 12/12.
- Final task-row integration sibling group: `passed`, 3/3.
- Corrected code-block pointer-selection exact proof: `passed`, 1/1.
- Corrected current-sidecar Task parity exact proof: `passed`, 1/1.
- `dotnet build OpenCodeAvalonia.sln`: `passed`, 0 warnings and 0 errors.
- `bash scripts/run-fast-tests.sh`: `passed`, 2,478 passed and 8 skipped. Project counts: Core 36/36; Runtime 1,394 passed with 8 skipped; Controls 590/590; DebugHost 89/89; Zellij 327/327; LSP Broker 13/13; deterministic LiveSmoke 24/24; Controls Shaping 5/5.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`: `passed`, Controls 121/121.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"`: `passed`, Controls 19/19.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`: `passed`, Runtime 66/66 against the repo-selected current-RID sidecar.
- `bash scripts/run-slow-tests-with-sidecar.sh`: `passed`, Runtime 19/19 and Controls 21/21.

Fresh focused commands, in execution order:

```bash
# Failed 0/1, failed 0/1, then passed 1/1 after the two fixture repairs.
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~SelectedCompactionOperationRetiresWithOldOwnerAndFreshOwnerRemainsIsolated"

# Passed 13/13 (the renderer-failure theory contributes two cases).
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~SelectedCompactionOperationRetiresWithOldOwnerAndFreshOwnerRemainsIsolated|FullyQualifiedName~VisibleMixedUrgentChangePublishesOperatorFactsBeforeTranscriptPresentation|FullyQualifiedName~EffectiveAncestorVisibilitySuppressesMarkdownUntilOneLatestCatchUp|FullyQualifiedName~VisibilityOwnerTurnoverRejectsStaleMarkdownAndYieldsToInputAfterCatchUpBatch|FullyQualifiedName~DetachedMixedUrgentScopeKeepsOutputsLiveWithoutConsumingLatestTranscriptCatchUp|FullyQualifiedName~EmptySessionPresentationCatchUpSettlesWithoutReposting|FullyQualifiedName~ResetAndRebindSameMessageIdRejectsBlockedRenderFromPriorSession|FullyQualifiedName~LiveHistoryMarkdownRendererFailureConvergesToExactPlainText|FullyQualifiedName~HistoryTaskActivitySyncUsesBackgroundMarkdownAndTerminalTransitionReusesAcceptedResult|FullyQualifiedName~TranscriptOnlySessionChangeFromUiThreadYieldsToInputPriorityBeforeApplying|FullyQualifiedName~ReentrantTranscriptChangeDuringStateSyncAppliesAfterYieldBoundary|FullyQualifiedName~TwoContinuouslyReplenishedControlsYieldToInputAndBothReachLatestState"

# Passed 12/12.
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~OpenCodeStreamingMarkdownRenderCoordinatorTests"

# Passed 5/5.
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~MarkdownToggleFallsBackToRawParagraphRendering|FullyQualifiedName~MarkdownAndMessageRenderCachesRemainBounded|FullyQualifiedName~PresentationOwnerInventoryTracksOnlyRenderedSemanticOwnersAcrossLiveAndSnapshotState|FullyQualifiedName~SelectedCompactionRegionLoadsOnlyWhileExpandedAndDrainPurgesBody|FullyQualifiedName~SwitchingDescriptorArchivesKeepsOnlyLatestRuntimeSelectionProjection"

# Passed 3/3 after the last selected-reset ownership mutation.
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~SelectedCompactionOperationRetiresWithOldOwnerAndFreshOwnerRemainsIsolated|FullyQualifiedName~SelectedCompactionRegionLoadsOnlyWhileExpandedAndDrainPurgesBody|FullyQualifiedName~SwitchingDescriptorArchivesKeepsOnlyLatestRuntimeSelectionProjection"
```

## Validation Route

Run from the retained task worktree after implementation, never from the protected root:

1. Focused deterministic tests through the canonical helper, using exact fully qualified filters for the new Markdown, fairness, lifecycle, hidden-presentation, and scroll cases:
   - `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~<focused-test>"`
2. Build if production signatures or XAML/bindings change:
   - `dotnet build OpenCodeAvalonia.sln`
3. Canonical fast suite:
   - `bash scripts/run-fast-tests.sh`
4. Matching slow risk group:
   - `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`
5. Also run when scroll/visibility/layout behavior changes:
   - `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"`
6. Final source/diff checks:
   - `git diff --check`
   - conflict-marker and unresolved-file checks

Runtime-sidecar risk proof is not required unless implementation crosses into Runtime event/protocol/cadence behavior, which is currently out of scope.

Operator-owned Windows validation must use a separate Windows-native context. The representative scenario is simultaneous long streaming in multiple panes/workspaces while continuously typing, scrolling a different pane, dragging its scrollbar, and switching tabs. Capture existing dispatcher-delay/control diagnostics if available. Do not claim this checkpoint from headless tests or source inspection.

## Documentation And Contract Updates

Implementation/QA should update only reached current truth:

- `docs/reference/control-contract.md` for the explicit inter-batch yield, live-tail single-flight, and hidden-presentation catch-up contract.
- `docs/architecture/current-state.md` after the behavior and proof land.
- `docs/playbooks/test-selection.md` only if new risk routing or test ownership changes.
- `plans/README.md` to route this dated plan as the current streaming UI responsiveness implementation/QA ledger.
- This plan's ledgers with implementation, validation, manual-proof, and handoff status.

## Expansion Options

Not current scope unless the gates above produce evidence:

- A shared dispatcher-scoped round-robin scheduler after Gate B failure.
- Shared bounded Markdown parser concurrency after measured cross-pane CPU contention.
- Dirty-tail or immutable off-thread transcript diff computation after measured projection cost.
- Transcript virtualization only under a separate plan that preserves variable-height extent, selection, focus, anchoring, and scroll behavior.
- New public diagnostics APIs, global event-hub redesign, Runtime cadence changes, or host persistence policy changes.

## Flat Done Ledger

- [x] Read current repository authority and plan routing.
- [x] Loaded the protected-root worktree procedure and allocated one exclusive planning worktree from fetched `origin/dev`.
- [x] Preserved the clarified symptom: visible streaming is smooth, but input is not serviced between updates.
- [x] Consolidated current producer-to-consumer, historical batching/yield, Avalonia scheduling, proof-design, and independent challenge evidence.
- [x] Verified the current single-control pump, priority tests, live-Markdown history-session exclusion, and existing single-flight coordinator in source.
- [x] Completed the Reduction Check and gated new shared scheduling machinery on the earliest multi-control falsification proof.
- [x] Created this implementation-ready plan artifact.
- [x] Restore live history-session Markdown eligibility through the existing semantic selector.
- [x] Enforce and test one-batch/return/repost behavior for all transcript-only sibling paths.
- [x] Close sustained multi-control fairness and hidden-presentation catch-up behavior.
- [x] Add deterministic lifecycle, semantic-convergence, input, fairness, and scroll proof.
- [x] Repair terminal transition to reuse the exact accepted Markdown result through the existing cache.
- [x] Update current docs and plan routing.
- [x] Run focused, build, fast, and matching/all slow-risk validation on the final production/test tree.
- [x] Record operator-owned Windows proof as honestly not run.
- [x] Review final unstaged diff/status, remove task-owned temporary results, and verify the intended 20-file inventory with the Zellij test absent.
- [x] Stage and inspect only the complete 20-file unit with no unstaged task change.
- [x] Create the local task-branch handoff commit and preserve the worktree until normal closeout authority exists.
- [x] Evidence-classify the plan ledger, preserve the accepted implementation/proof record, remove unsupported older production generation/count/barrier assertions, and record disputed older chronology as `UNKNOWN`.
- [x] Record the two evidenced documentation completion-claim failures, ROOT-CAUSE Barrier 1, and documentation strategy generation 2 logical attempt 1 without self-certifying external post-commit acceptance.
- [x] Run focused stale-wording/falsifier scans and docs-only hygiene for the plan-ledger repair; product build/tests remain not applicable.
- [x] Integrate current `origin/dev` inside the task branch after explicit closeout authorization and inspect all overlapping paths.
- [x] Remove the suite-order-sensitive direct compositor hit-test precondition while preserving observable native pointer focus, multiline selection, and keyboard-copy proof.
- [x] Repair the current-sidecar Task parity smoke to select the semantic activity `TextBlock` rather than applying its parent panel's row ownership to the child.
- [x] Run final integrated focused, build, fast, TranscriptRendering, TranscriptScroll, RuntimeSidecar, and complete slow validation.

## Manual Blocker And Bypass Ledger

| Item | Status | Required handling |
| --- | --- | --- |
| Windows multi-pane perceived responsiveness | Not run / operator-owned | Run from a separate Windows-native context after automated proof; do not invoke Windows interop from WSL. |
| Exact numeric input/frame budget | No blocker; intentionally undecided | Use structural ordering for deterministic acceptance and measured distributions for tuning. Any finite product threshold requires explicit review. |
| Real provider/LLM response | Not required for deterministic correctness | Synthetic cumulative streams prove scheduling and semantic convergence; a real-provider operator smoke may supplement perception only and must not judge response content. |
| Runtime cadence change | Not authorized | Retain current cadence unless later evidence and review promote a change. |
| Shared scheduler | Not authorized; Gate B passed | Existing per-control pumps passed deterministic aggregate fairness; no shared scheduler was added. |
| Hidden session shutdown or persistence disablement | Rejected as a performance bypass | Keep sessions and required host state alive; suppress only avoidable presentation work. |
| Bypasses used | None | Do not treat skipped GUI proof, source-only proof, or lower dispatcher priority alone as completion evidence. |

## Handoff

The implementation/test candidate accepted by the complete fresh review remains in the retained task worktree. The first documentation reconciliation failed `QA-LEDGER-01`; the evidence-classified repair superseded it. Closeout was subsequently authorized, current `origin/dev` was integrated, two reached proof-fixture defects were repaired, and final integrated validation passed. The final closeout commit, push, root sync, and cleanup are reported externally:

- Worktree: `/home/operator/source/repos/worktrees/streaming-ui-yield-plan`
- Branch: `ai/streaming-ui-yield-plan`
- Base: `7baa8ba5e9623cd5b984e2a0ac9bf365d937679e`
- Accepted implementation/test commit: `a9fb7bb9035d4d93d555cfc528b87dfadb229c11` (`fix: keep streaming transcript presentation responsive`).
- Failed first documentation reconciliation: `40a457e70420053ea5351bb5eb0401bd83671905` (`docs: reconcile streaming responsiveness handoff`); it corrected pending-commit wording but retained unsupported definitive history claims.
- Accepted plan-ledger repair: `01e11dd06f4565f24ce06e10f9d409d52f510abf` (`docs: classify streaming responsiveness QA history`).
- Integrated `origin/dev`: `c6f62d36d7f04ef0768d335e6c4919296f06cf70` (`Merge remote-tracking branch 'origin/dev' into ai/streaming-ui-yield-plan`).
- Final closeout proof/ledger commit: its SHA and message are reported by the external closeout handoff rather than guessed inside its own content.
- Task delta relative to integrated `origin/dev` is 21 files: nine Controls production files; seven Controls test files; one Runtime smoke test file; this plan; `plans/README.md`; `docs/reference/control-contract.md`; and `docs/architecture/current-state.md`. The Zellij test file remains intentionally absent, and no production file changed after `a9fb7bb9`.
- Production files: `OpenCodeControl.Diagnostics.cs`, `OpenCodeControl.SelectedCompactionRegion.cs`, `OpenCodeControl.SessionLifecycle.cs`, `OpenCodeControl.StartupOverlay.cs`, `OpenCodeControl.Transcript.cs`, `OpenCodeControl.axaml.cs`, `OpenCodeControlViewModel.Rendering.cs`, `OpenCodeControlViewModel.cs`, and `OpenCodeStreamingMarkdownRenderCoordinator.cs` under `src/OpenCodeAvalonia.Controls/`.
- Controls test files: `OpenCodeControlTests.Api.cs`, `OpenCodeControlTests.Lifecycle.cs`, `OpenCodeControlTests.Shared.cs`, `OpenCodeControlTests.TranscriptProjection.cs`, `OpenCodeControlTests.TranscriptRendering.cs`, `OpenCodeControlTests.TranscriptScroll.cs`, and `OpenCodeStreamingMarkdownRenderCoordinatorTests.cs` under `tests/OpenCodeAvalonia.Controls.Tests/`.
- Runtime smoke test file: `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`.
- Push/root sync/cleanup: authorized closeout in progress; final outcome belongs to the external handoff.

Final commit identity, remote containment, root sync, and cleanup belong to the external closeout handoff and are not self-certified in this plan record.
