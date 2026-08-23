# Controls Headless Layout Synchronization Plan

**Status:** Controls proof accepted and fresh on the workflow-oracle successor; coordinator targeted re-review pending
**Date:** 2026-08-22
**Outcome:** Replace layout-readiness sleeps in Avalonia headless Controls tests with deterministic dispatcher/layout synchronization, preserve tests that intentionally measure time, and unblock the canonical fast suite without changing product behavior.

## Decisions for Review

- Reuse the existing Controls-local `WaitForLayoutAsync` barrier; add no second readiness helper and do not modify cross-project `SharedHeadlessTestSession`.
- Migrate all 341 fixed sleeps classified as layout/render/event readiness, not only the currently failing test or the 157 immediate-show subset.
- Preserve exactly 11 elapsed-time observations and two deadline-polling sleeps because time is part of their tested contract.
- Use four Render/Background passes for the migrated readiness boundary: fewer passes are not accepted because the cold falsifier did not prove them; four is the first proven current precedent; more passes must not become a retry or hidden timeout.
- Keep specialized published-render-tree input synchronization and delayed initial-transcript-follow behavior with their existing owners.

## Human Decisions

- none. The user explicitly authorized the separate Controls test-harness synchronization work.

## Blockers

- None for Controls proof freshness or the local additive handoff. Coordinator-owned targeted re-review of the workflow-oracle successor remains pending and is not self-certified here.

## User Outcome And Constraints

- Fix the headless test synchronization quirk as a separate, explicit scope.
- Replace arbitrary waits used only for Avalonia layout/render readiness with a deterministic barrier.
- Preserve genuine timing, animation, debounce, timeout, and lifecycle-delay tests where elapsed time is the behavior under test.
- Do not weaken assertions, add retries, increase sleeps/timeouts, or make the fast suite probabilistically pass.
- Do not add Avalonia Developer Tools or change product behavior merely to satisfy tests.
- Preserve the existing workflow correction candidate, its terminal subtraction, local `dev_local` authority, and no-agent-remote-mutation boundary.
- Do not push, integrate, clean up the assigned worktree, or invoke Windows interoperability during this work.

## Scope

- The failing Controls test `ReasoningTraceRendersBeforeAssistantOutput`.
- The adjacent same-fixture test `ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction`.
- The shared `CreateRich` headless fixture family and its current layout/readiness helpers.
- Every Controls test matching the same semantic mechanism: show a window or mutate headless UI/session state, sleep for dispatcher/layout/render/event readiness, then inspect state.
- The complete classified migration set of 341 readiness sleeps across `OpenCodeControlTests.Api.cs`, `BaselineLayout.cs`, `Composer.cs`, `Lifecycle.cs`, `Reasoning.cs`, `SelectableTextBlockCharacterization.cs`, `TranscriptProjection.cs`, and `TranscriptRendering.cs`.
- The existing Controls-local `WaitForLayoutAsync` barrier; no new helper is required.
- Narrow durable test guidance in `docs/playbooks/test-selection.md` distinguishing UI readiness barriers from genuine elapsed-time tests.
- Focused Controls proof, the canonical fast suite, and the active workflow plan/blocker ledger needed to resume the workflow QA candidate.

## Exclusions

- Product Controls/runtime behavior changes unless investigation proves the production mechanism itself violates an existing assertion independently of test scheduling.
- Tests where elapsed time is the subject of the assertion, including intentional timer, animation, debounce, cancellation, timeout, hold, or delayed-lifecycle behavior.
- Blanket replacement without classification, retry loops, larger delays, polling thresholds, or a new dispatcher/test framework.
- The 11 elapsed-time observations and two deadline-polling waits listed below.
- UI redesign, visible affordance work, Avalonia Developer Tools, Windows UI smoke, and provider/LLM behavior.
- Remote publication, `dev_local` integration, worktree cleanup, or unrelated workflow-policy changes.

## Applicable Authority

- Repository workflow and test policy: `AGENTS.md`.
- Current test-selection route: `docs/playbooks/test-selection.md`.
- Current Controls test helpers and concrete test callers are behavioral evidence.
- The active workflow correction plan remains the dependency ledger: `plans/2026-08-22-dev-local-workflow-scope-correction-plan.md`.
- OpenCodeAvalonia's no-Avalonia-Developer-Tools decision remains locked.

## Provisional Evidence And Assumptions

- The canonical fast suite currently fails one unchanged Controls test while 2,579 tests pass and 8 platform tests skip.
- Exact cold reruns of `ReasoningTraceRendersBeforeAssistantOutput` fail after a fixed 75 ms delay because transcript realization remains queued.
- Replacing only that delay with the existing `WaitForLayoutAsync(4)` barrier passed while preserving the behavior assertions; that diagnostic edit was reverted.
- The adjacent same-mechanism test also fails in cold isolation.
- Prior QA counted 148 immediate `Window.Show()` plus fixed-delay matches, including 45 in the `CreateRich` fixture family; source inventory confirmed both counts and classified the complete caller set.
- Controls production source, the failing test, and shared harness are currently byte-equal to local `dev_local`; the known failure is therefore provisionally classified as headless test synchronization, not product rendering order.
- The existing dirty workflow repair must remain intact during planning and later sequential implementation.
- `SharedHeadlessTestSession.Dispatch(...)` drains the dispatcher only after the test delegate returns, so that final drain cannot make assertions inside the delegate ready.
- `OpenCodeControlTests.WaitForLayoutAsync(...)` is already the Controls-local deterministic readiness owner: each pass awaits Render then Background dispatcher priorities, and 502 existing callers use it.
- Static inventory confirmed 262 fixed 75/100 ms waits: 260 are readiness/settling waits and two intentionally observe elapsed behavior.
- The retained elapsed-time waits are the thinking-dot animation observation loop and the automatic-startup hold assertion.
- The 148 exact `window.Show()` plus 75/100 ms count and 45 CreateRich-family count are accurate; the broader immediate identifier-`Show()` count is 157.
- Existing deterministic precedent already includes 164 immediate `Show()` plus `WaitForLayoutAsync(...)` callers.
- Complete follow-up classification found 92 non-75/100 ms waits: 81 readiness waits, nine elapsed-time waits, and two polling waits.
- The complete literal-delay inventory is therefore 354 calls: 341 readiness waits, 11 elapsed-time observations, and two polling waits.
- Readiness migration by source is test-only; no product, AXAML, public contract, or shared cross-project test-session change is currently required.

## Known Mechanism Work Areas

1. **Window startup:** `Window.Show()` admits Avalonia work but does not itself prove transcript controls are realized.
2. **Dispatcher/layout handoff:** foreground binding and background/render work may require more than one dispatcher/layout turn.
3. **Test readiness owner:** the existing Controls-local `WaitForLayoutAsync` owns deterministic Render/Background handoff before in-delegate assertions.
4. **Caller classification:** all literal-delay callers are closed as readiness, intentional elapsed behavior, or deadline polling.
5. **Proof:** demonstrate cold exact tests, reached same-fixture siblings, complete affected Controls tests, and canonical fast stability without retries.

## Resolved Investigation Questions

- `WaitForLayoutAsync` awaits Render then Background dispatcher work per pass and is already used throughout the Controls partial test class.
- A new show helper is unnecessary: direct `Show()` followed by the existing barrier already has 164 precedents and minimizes new surface.
- All 354 literal-delay sites are classified; no same-mechanism caller remains unknown.
- The first cold falsifier and its adjacent rich-message sibling pass with four existing layout passes in the prior temporary diagnostic.
- Published input geometry retains `PublishHeadlessInputState`; condition completion retains `WaitUntilAsync`; initial transcript follow retains its production-aligned 125 ms wait.
- Test-selection guidance should gain one concise headless-readiness rule because this migration changes durable test-writing expectations.

## Retained Delay Manifest

### Elapsed-time behavior — retain 11

- `TranscriptRendering.cs`: the thinking-dot animation observation loop (`10 × 100 ms` maximum) retains its 100 ms sampling delay.
- `Composer.cs`: `FirstPromptSubmissionAwaitsAutomaticStartupAndSubmitsOnce` retains the 100 ms unresolved-startup hold assertion.
- `Shared.cs`: `WaitForInitialTranscriptFollowAsync` retains 125 ms between layout barriers because production owns delayed 75/100 ms follow corrections.
- `UnreadOperatorInput.cs`: two 80 ms and six 180 ms waits retain unread-input dwell/timer boundary checks.

### Deadline polling — retain two

- `OpenCodeControlTests.Shared.cs`: the 25 ms cadence inside `WaitUntilAsync`.
- `OpenCodeStreamingMarkdownRenderCoordinatorTests.cs`: the 25 ms cadence inside its local `WaitUntilAsync`.

Any other literal `Task.Delay` remaining in `tests/OpenCodeAvalonia.Controls.Tests` after implementation is a scope defect until classified in this plan.

## Reduction Check

| Route | Disposition |
| --- | --- |
| Patch the two failing tests only | Rejected: leaves 339 readiness siblings and the same scheduling defect under other durations. |
| Replace classified sleeps with the existing Controls-local barrier | **Selected:** removes timing dependence without a new owner or product change. |
| Add a new show helper or modify `SharedHeadlessTestSession` | Rejected for current evidence: duplicates an existing owner or broadens across test projects without need. |
| Increase sleeps, poll, or retry | Rejected: hides scheduler ordering and makes proof probabilistic. |

## Current Decisions And Blockers

- Selected baseline: deterministic Avalonia dispatcher/layout synchronization; no sleep enlargement or retry fallback.
- Selected ownership: reuse the existing Controls-local `WaitForLayoutAsync(4)` for all 341 classified readiness sites.
- Initial-show and post-mutation readiness use the same owner. Callers requiring published input geometry retain the existing specialized render-tick helper.
- Shared cross-project headless infrastructure and product code remain unchanged unless the earliest falsifier disproves the selected owner; that result would require plan revision rather than an implicit fallback.
- Current blockers: none for Controls proof freshness or local commit construction.

## Selected Implementation Shape

1. **Preserve the inherited workflow candidate.** Reverify the exact ten dirty workflow-owned paths plus this untracked plan before editing; do not reset, stash, discard, partially commit, integrate, or clean up.
2. **Prove the owner before broad migration.** Replace the initial 75 ms readiness waits in `ReasoningTraceRendersBeforeAssistantOutput` and `ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction` with `WaitForLayoutAsync(4)`. Replace the latter test's post-cancel readiness wait as well, while retaining its animation sampling loop. Run both exact cold tests.
3. **Prove non-show consumers.** Use the thinking-indicator cancel path from step 2 as the post-mutation/event falsifier, then convert one geometry caller and one asynchronous command-state caller to the same barrier and run their exact tests. Existing candidates are selectable rich prose rendering and composer command execution.
4. **Migrate the closed set.** Replace every remaining classified readiness sleep with `WaitForLayoutAsync(4)` across the eight reached partial test files. Do not edit the 13 retained waits or unrelated delays outside the Controls project.
5. **Audit the terminal test shape.** Directly inspect every remaining `Task.Delay` under `tests/OpenCodeAvalonia.Controls.Tests`; the exact terminal set is 11 elapsed-time calls plus two polling calls from the retained manifest. Preserve `PublishHeadlessInputState`, `WaitUntilAsync`, and `WaitForInitialTranscriptFollowAsync` ownership.
6. **Reconcile guidance and ledgers.** Add concise headless-readiness guidance to `docs/playbooks/test-selection.md`; update this plan with execution evidence; update the workflow correction plan to resolve its Controls blocker once canonical proof passes.
7. **Run focused and broad proof.** Run the exact failures, Controls fast project, canonical fast suite, and both reached slow risk groups. A failure does not authorize increasing passes, sleeps, timeouts, or retries; diagnose the specific readiness consumer and revise the plan if the selected owner is insufficient.

## Earliest Falsifiers

- **Initial realization:** `ReasoningTraceRendersBeforeAssistantOutput` must pass cold with four dispatcher/layout passes and unchanged ordering assertions.
- **Adjacent rich message:** `ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction` must realize its indicator/copy geometry, observe real dot animation through the retained time loop, and hide after cancel through deterministic layout synchronization.
- **Post-mutation/event:** converted cancel, snapshot, or session-change callers must settle without elapsed waits.
- **Geometry/input:** selectable rich prose geometry must pass without replacing the specialized published-render-tree path used by hit testing.
- **Command/state:** a converted composer command/event test must publish its expected state without a fixed wait.
- **Terminal inventory:** any unclassified literal `Task.Delay` remaining in the Controls project falsifies closure.

## Acceptance Criteria

- All 341 classified readiness waits use the existing deterministic Controls-local barrier.
- Exactly 13 literal delays remain: 11 intentional elapsed-time observations and two deadline-polling cadences, matching the retained manifest.
- The two original cold failures and representative post-mutation, geometry, and command-state tests pass with unchanged behavioral assertions.
- No retry, larger timeout, blanket polling, new readiness helper, shared headless-session change, product/AXAML change, Avalonia Developer Tools reference, or test skip/retag is introduced.
- Controls fast tests, the canonical fast suite, `Risk=TranscriptRendering`, and `Risk=ControlRichSurface` pass on the final tree.
- Product/runtime/sample/SidecarEnsure/gitlink surfaces remain equal to their inherited state; no product slow risk beyond the two reached Controls groups is promoted.
- `docs/playbooks/test-selection.md`, this plan, and the workflow correction plan accurately describe the final mechanism, proof, and remaining operator-only limitations.
- The complete dependency unit is committed additively on the retained task branch; no push, `dev_local` integration, protected-root sync, or cleanup occurs.

## Validation Plan

1. Exact cold tests through `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~<ExactTest>"` for both original failures and any implementation-time failure.
2. Focused Controls fast project: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`.
3. Canonical fast suite: `bash scripts/run-fast-tests.sh`.
4. Reached slow rendering group: `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`.
5. Reached rich-surface group: `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=ControlRichSurface"`.
6. Static terminal-delay inventory, `git diff --check`, conflict/secrets/generated-noise scans, exact excluded-tree/gitlink equality, local metadata/no-upstream proof, and final clean status/history.
7. Postcommit rerun of the first cold falsifier and final status check before returning to workflow targeted review.

Use exact result labels: `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`. Sidecar provisioning required by the slow helpers is validation infrastructure, not evidence of a runtime/product change.

## Owner Reconciliation

- The original request is closed by one semantic test-harness mechanism: assertions ran before Avalonia's queued Render/Background work completed.
- The complete literal-delay sibling set is classified; implementation scope includes all 341 readiness manifestations and excludes the 13 time-owned manifestations.
- The selected route reuses the existing owner and deletes timing dependence; it does not introduce architecture, compatibility, retries, or product behavior.
- Current callers and proof span initial show, post-mutation/event publication, geometry, command state, fast Controls, canonical fast, and reached slow rendering/rich-surface groups.
- The inherited workflow candidate was a required sequential dependency, not unrelated user state; the Controls prerequisite now unblocks its canonical completion and both mechanisms share one additive local handoff.

## QA Execution And Validation

- Provisional QA commit `fbc1085827945f29e6d8754d5e86c69640b1c653` contained the exact migration but its proof/docs closure was invalidated by barrier-2 workflow-fixture and ledger findings. Barrier 2 found no distinct viable production/test-synchronization route; the user explicitly authorized direct same-strategy fixture/ledger repair and renewed execution. Prior reported test results were treated as unusable.
- Terminal inventory: `passed`. Exact source-position comparison against parent `1629b3d8fb554bc5e1d377b418ac2693039b9264` proves only 341 in-place readiness-delay replacements across the eight files: API 63, BaselineLayout 16, Composer 85, Lifecycle 24, Reasoning 1, SelectableTextBlockCharacterization 22, TranscriptProjection 86, and TranscriptRendering 44. Exactly 13 `Task.Delay` calls remain: two 25 ms polling cadences, two 80 ms and six 180 ms dwell/timer checks, two 100 ms elapsed observations, and one 125 ms initial-follow delay.
- Focused execution: `passed`. `ReasoningTraceRendersBeforeAssistantOutput`, `ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction`, `SelectableRichProseTextRendersHeadingAndBodyInlinesWithoutTextFallback`, and `ComposerExecutesSlashAndShellCommandsThroughRuntimeSeams` passed 4/4 through `scripts/run-fast-tests.sh`; the full Controls fast project passed 608/608.
- Broad execution: `passed`. Canonical fast passed 2,580 with eight expected platform skips. Sidecar-aware `Risk=TranscriptRendering` passed 126/126 and `Risk=ControlRichSurface` passed 38/38. Current-RID sidecar provisioning passed; NU1900 feed-availability warnings were non-failing.
- Scope/equality: `passed`. No product/shared-harness/new-helper/retry/timeout/skip/retag/Developer-Tools change exists. `src`, samples, SidecarEnsure, Runtime tests, slow helper, `opencode.json`, and final gitlink remain equal to `dev_local` `bb71c64c6ab911ec7ff37d8ab98725d1ef016208`; final gitlink remains `66744099780f2a379219f23a4eb972e73a91a00f`.
- Workflow dependency: `passed` owner proof for `WF-RC2-PROOF-01`. The successor changes only `tests/AgentLocalWorkflow.Tests.sh`, `tests/WorkflowScripts.Tests.ps1`, and the paired plan/index ledgers. It does not touch Controls files, shared harnesses, project/solution selection, canonical fast/slow scripts, or sidecar selection, so the accepted targeted 4/4, Controls 608/608, canonical 2,580/8, `TranscriptRendering` 126/126, and `ControlRichSurface` 38/38 results remain fresh. Early and full workflow harness routes pass; native PowerShell/Windows remain `not run`; `.opencode/` remains an ignored unknown/tool-owned cleanup-only blocker.

## Flat Done Ledger

- [done] Captured the user-authorized Controls synchronization outcome and constraints.
- [done] Recorded the current canonical failure, successful temporary barrier falsifier, provisional sibling counts, and workflow-candidate dependency.
- [done] Inventoried the shared session, Controls-local layout barrier, fixture families, and all fixed 75/100 ms callers.
- [done] Classified all 262 fixed 75/100 ms waits: 260 readiness-only and two intentional elapsed-time observations.
- [done] Selected the existing Controls-local layout barrier as the smallest ownership hypothesis and recorded first cold, adjacent, post-mutation, geometry, and command-state falsifiers.
- [done] Classified all 92 non-75/100 ms waits and expanded the closed readiness migration from 260 to 341 sites.
- [done] Defined the exact migration, retained-delay manifest, proof gates, slow-risk coverage, documentation, additive commit, and workflow-resumption route.
- [done] Preserved `fbc108582` and barrier-2 history, accepted the user-authorized no-distinct-route repair, and treated all earlier execution claims as stale.
- [done] Reproved the exact 341/13 inventory and confirmed source-position equality with no product/shared-harness/helper/retry/timeout/DevTools expansion.
- [done] Renewed both original cold falsifiers, representative geometry/command proof, Controls 608/608, canonical 2,580/8, TranscriptRendering 126/126, and ControlRichSurface 38/38.
- [done] Preserved Controls freshness across the WF-RC2-PROOF-01 test/docs-only successor by proving no freshness-sensitive surface changed.

## Manual Blocker And Bypass Ledger

| Item | State | Bypass | Completion effect |
| --- | --- | --- | --- |
| Native PowerShell/Windows workflow proof | outside this Controls mechanism | no WSL interoperability | Does not substitute for Controls headless proof; retain prior `not run` status |
| Current OpenCode session restart | unrelated existing workflow limitation | none | Does not block planning or Controls tests |
| Fixed-delay replacement | classification complete | no unclassified blanket replacement | Completion requires exactly the retained 11 elapsed and two polling waits |
| Product behavior change | excluded and equality-proven | no test-only product workaround | No product defect was reached; any future evidence would require separate authority |
| Ignored `.opencode/` directory | retained unknown/tool-owned state; contents not inspected | no deletion or general disposable classification | Does not block QA; blocks eventual cleanup pending later explicit disposition |
| Coordinator targeted workflow re-review | pending after additive handoff | Controls proof is carried only because freshness-sensitive surfaces are unchanged | Does not block Controls freshness; blocks coordinator acceptance of the workflow-oracle repair |

## Expansion Options

- Strengthen the Controls-local barrier with a forced headless render tick only if a focused geometry/input falsifier proves Render/Background turns insufficient.
- Change linked `SharedHeadlessTestSession` only if evidence reaches multiple test projects; that would require all-slow validation and a plan revision.
- Product behavior repair only if deterministic synchronization still exposes a real current assertion failure independent of scheduling.
