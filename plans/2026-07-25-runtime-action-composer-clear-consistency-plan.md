# Runtime Action Composer Clear Consistency Plan

Date: 2026-07-25
Status: complete after deterministic-proof and targeted plan-truthfulness QA repairs
Mode: control-layer behavior repair with plan-only QA completion

## Decisions for Review

- none

## Blockers

- none

## Human Decisions

- none

## Requested Outcome

When the composer consumes an enabled runtime-action slash command, it clears the submitted text, attachments, and suggestions consistently whether the operator typed the exact command or selected the action from a partial autocomplete match. Runtime completion may remain asynchronous, but it must not leave consumed command text in the input box.

## Historical Stable Baseline And Root Cause

- At original stable baseline `299cfffcc68fc39d6e24ec5737b02099515682d8`, `OpenCodeControl.Composer.cs` applied two independent decisions to a runtime-action suggestion:
  - the selected suggestion determined which action executed;
  - `TryGetExactEnabledRuntimeActionSlashCommand(...)` separately determined whether the draft remained visible until that action finished.
- At that baseline, a partial token such as `/compac` selected Compact but was not an exact descriptor match, so `ExecuteSelectedRuntimeActionTransactionAsync(...)` cleared immediately.
- At that baseline, exact `/compact` and alias `/summarize` matched the special classifier, so both `SubmitComposerDraftAsync(...)` and `ExecuteSelectedRuntimeActionTransactionAsync(...)` retained the draft until `ExecuteRuntimeActionAsync(...)` returned.
- Because the built-in Runtime awaited the action HTTP response, Compact could visibly begin while the composer still showed `/compact`.
- The baseline special case reached every enabled no-argument runtime action declared by the control: Compact (`/compact`, `/summarize`), Undo, Redo, Fork, Share, and Unshare. It also included case variants and surrounding whitespace that parsed to an exact command.
- The baseline test `ComposerKeepsExactRuntimeActionSlashCommandUntilActionCompletes` codified that delayed behavior. Historical implementation evidence showed that immediate clearing had existed previously and was later reintroduced as a special exception while composer failure restoration was being reconciled. The classifier and that delayed-behavior test are absent from the repaired implementation.
- Read-only comprehensive root-cause review `session-id-0035` confirmed the mechanism, sibling scope, and deletion route against repository commit `299cfffcc68fc39d6e24ec5737b02099515682d8`.

## Acceptance Criteria

1. An enabled exact no-argument runtime-action command clears consumed composer text, attachments, and suggestions before the runtime-action task completes.
2. Exact and partial autocomplete execution have the same clearing behavior through Enter, Tab, and the shared suggestion-application path.
3. Direct composer submission of an exact runtime action, including Send or Enter after suggestions are dismissed, follows the same transaction rule.
4. If runtime-action execution fails and the composer has not changed since its immediate clear, the captured text and attachments are restored and the existing error path remains authoritative.
5. If the operator starts a new draft while the runtime action is pending, later success or failure never clears or overwrites that newer draft and never restores stale attachments into it.
6. The shared behavior covers all current exact enabled runtime-action names and aliases, not only Compact.
7. Disabled, hidden, unavailable, unknown, and argument-bearing runtime-action-looking text retains the existing normal prompt/fallback behavior.
8. `/new`, ordinary runtime slash commands, shell submissions, mentions, command-palette actions, message actions, and public direct runtime-action APIs retain their existing semantics unless they already traverse the repaired composer transaction.
9. No Runtime route, sidecar protocol, public API, host-shell behavior, or visual layout contract changes.

## Implementation Plan

1. **Unify the composer transaction in `OpenCodeControl.Composer.cs`.**
   - Remove the exact-runtime-action draft-retention decision and its delayed-success clear branches from both direct composer submission and selected runtime-action suggestion execution.
   - Remove `TryGetExactEnabledRuntimeActionSlashCommand(...)` when its production callers are gone.
   - Preserve the existing transaction source of truth: capture the submitted draft, clear the consumed UI state on the UI thread, record the post-clear draft version, dispatch once, and conditionally restore only on failure when that version remains current.
   - Preserve automatic-startup admission and its version guard so text typed while startup is pending remains a newer draft rather than being cleared by the submitted operation.

2. **Keep all submission classification and fallback boundaries unchanged.**
   - Continue executing only capability-backed, enabled, no-argument runtime actions through `IOpenCodeRuntimeActionSession`.
   - Keep partial runtime-action suggestions executing their selected action directly without first rewriting the composer to the canonical command.
   - Keep disabled, unknown, hidden, unsupported, and argument-bearing slash text on the existing prompt/fallback path.

3. **Update focused control tests in `OpenCodeControlTests.Composer.cs`.**
   - Replace the delayed-clear expectation with a delayed-action test proving exact `/compact` is empty before the fake action is released.
   - In the same earliest falsifying proof, type a next-draft character while Compact is blocked, release the action, and prove the newer draft survives.
   - Cover direct submission separately from selected autocomplete execution so both production callers of the removed exception are closed.
   - Cover Enter and Tab through the shared suggestion path, with representative canonical `/compact` and alias `/summarize` cases; use compact data-driven coverage for the remaining runtime-action descriptors if it improves sibling closure without duplicating the transaction test.
   - Retain or strengthen failure proof for unchanged-draft text/attachment restoration and newer-draft preservation.
   - Re-run existing fallback coverage for disabled actions, unknown commands, `/compact` with arguments, automatic startup, prompt history exclusion, and partial runtime-action autocomplete.

4. **Reconcile the public control behavior documentation.**
   - Update `docs/reference/control-contract.md` so the transaction contract states that an admitted composer operation releases the consumed editor state before remote completion, while guarded failure restoration preserves the submitted draft only when no newer draft exists.
   - Keep historical plans historical. Update `docs/architecture/current-state.md` only if implementation changes or existing text makes the timing contract materially stale; do not broaden this repair into general composer documentation cleanup.

5. **Gap-check the repaired mechanism.**
   - Confirm the deleted exact-action helper has no remaining production or test references.
   - Confirm all current runtime-action descriptors use the single transaction policy.
   - Confirm success has no late composer clear and failure has no unconditional restore.
   - Confirm no new helper, state flag, compatibility branch, retry, or Runtime acceptance protocol was added.

## Earliest Falsifying Proof

Before expanding tests or documentation, run one delayed fake-session control test that enters exact `/compact`, blocks `ExecuteRuntimeActionAsync(...)`, and asserts the composer is already empty. Then type a new draft, release the action, and assert the new draft remains. Failure of either assertion disproves the proposed ownership/order model and requires repairing the single composer transaction before further work.

## Reduction Check

- **No change:** preserves the reported exact-versus-partial inconsistency and allows stale exact command text to remain editable during long actions.
- **Patch the exception:** would require more timing/state rules around exact commands and would retain two composer transaction policies.
- **Selected route — subtract optional machinery:** delete the exact-action retention classifier and reuse the existing immediate-clear plus version-guarded failure-restoration transaction. This removes the implicated causal element and predicts immediate parity without Runtime changes.

## Validation Plan

1. Focused Controls tests for:
   - exact runtime-action immediate clear while blocked;
   - direct and selected-suggestion entry paths;
   - Enter/Tab parity;
   - failure restoration and newer-draft preservation;
   - fallback classifications.
2. Rerun every test that fails during the task by exact fully qualified name after repair.
3. Run the canonical fast suite:
   - `bash scripts/run-fast-tests.sh`
4. Run `git diff --check`, conflict-marker checks, targeted stale-wording/reference scans, and final source/test/docs scope review.
5. Runtime-sidecar, provider, Windows-native UI, and interactive application proof are not required because this repair changes only control-owned composer state ordering and does not change a runtime route, sidecar artifact, visual layout, or platform lifecycle.

Validation results must be recorded as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`; no skipped route may be reported as passed.

## Implementation And QA Outcome

- The exact-action retention classifier and both late-success clear branches were removed. Direct composer submission and runtime-action suggestion application now use capture -> immediate clear -> post-clear draft version -> one dispatch -> version-guarded failure restoration.
- Focused proof covers exact `/compact` while the fake action is blocked, direct Send, Enter/Tab/click suggestion application, partial matching, the `/summarize` alias, text/attachment/suggestion clearing, unchanged failure restoration, newer-draft/newer-attachment preservation, startup/history behavior, and fallback classifications.
- `docs/reference/control-contract.md` now states that owned consumed composer state is released before remote completion and restored after failure only when no newer draft mutation owns the editor. `docs/architecture/current-state.md` had no stale transaction-timing claim and did not require change.
- Logical attempt 1 earliest proof: **passed**, 1/1 (`ComposerClearsExactRuntimeActionBeforeCompletionAndPreservesNewerDraft`), but the follow-up QA review classified its success-completion edge **partial/vacuous-risk** because it released a `RunContinuationsAsynchronously` gate and awaited only one Avalonia layout drain rather than the transaction task.
- Logical attempt 1 focused selection: **passed**, 8/8, but the same review classified the two success-completion cases partial; the remaining handler, failure, startup/history, and fallback assertions retained their narrower evidence value.
- Initial canonical fast suite: **failed**, 2,440 passed, 8 skipped, 1 failed. The only failure was the unrelated Runtime process-disposal test `StartupHealthServerDisposalCancelsHeldHeaderReadAndDrainsHandler` (expected active count 0, observed 1); all 565 Controls tests passed.
- Required exact failure rerun: **passed**, 1/1 through the fast helper. The touched control-only composer mechanism does not overlap Runtime process disposal, so no source repair or slow-risk expansion was admitted.
- Logical attempt 1 final canonical `bash scripts/run-fast-tests.sh`: **passed**, 2,441 passed, 8 skipped, 0 failed. This broad result did not repair the success-completion proof gap.
- Matching slow-risk suite: **not applicable**. The change is limited to control-owned composer state ordering and does not touch any `Risk=<area>` surface in `docs/playbooks/test-selection.md`.
- Runtime-sidecar/provider/Windows-native/interactive application proof: **not applicable** for the same control-only boundary; no runtime route, protocol, host, layout, or platform lifecycle changed.
- Logical attempt 1 final hygiene and commit preflight were valid for commit `b85aa49aa5babc4d029df36525e90d763da483be`, but the later review disproved the completion claim for A8/A9 proof completeness.

## QA Follow-Up After Counted Completion-Claim Failure

- A fresh complete QA review directly disproved the logical-attempt-1 A9 proof claim and partially disproved A8. Both success tests released `RuntimeActionRelease` and then awaited only `WaitForLayoutAsync(1)`. Because the gate uses `TaskCreationOptions.RunContinuationsAsynchronously`, draining Avalonia queues did not await the thread-pool continuation or its owning composer transaction, so the tests could assert and dispose while success completion was still in flight.
- Classification: direct disproof of a canonical completion claim; material counted failure 1 in strategy generation 1. Logical attempt 1 is closed. Logical attempt 2 uses the coordinator-selected corrected proof route; no root-cause investigation barrier applies.
- Corrected proof route: `InvokeNonPublicTaskHandlerAsync(...)` now returns the actual reflected private `Task`. `ComposerClearsExactRuntimeActionBeforeCompletionAndPreservesNewerDraft` directly invokes `ExecuteSelectedRuntimeActionTransactionAsync(...)`; `ComposerDirectSubmitClearsExactRuntimeActionBeforeCompletion` directly invokes `SubmitComposerDraftAsync()`. Each test retains that task, proves it is incomplete while the fake action is blocked, verifies immediate text/attachment/suggestion clearing, creates newer text and attachment state, releases the fake, awaits the retained transaction task with a bounded `WaitAsync(...)`, and only then verifies the newer state survives.
- Handler proof remains separate: existing Enter, Tab, click, and Send tests continue to prove input wiring and immediate clear without treating their fire-and-forget handlers as completion barriers.
- Causal falsifier: under the removed exact-action retention branch, the blocked-action immediate-clear assertions deterministically fail because exact text/attachments remain owned by the old transaction until completion. Awaiting the actual transaction task also guarantees any removed late-success branch would finish before the post-success assertions or disposal; no transaction remains in flight. The old version guard would preserve a genuinely newer draft, so the decisive old-code failure is the pre-release immediate-clear assertion rather than an invented unguarded overwrite.
- Production source was preserved unchanged in logical attempt 2; deterministic proof exposed no production defect.
- Logical attempt 2 earliest proof: **passed**, 1/1, through `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~ComposerClearsExactRuntimeActionBeforeCompletionAndPreservesNewerDraft"`; 0 failed, 0 skipped.
- Logical attempt 2 focused selection: **passed**, 8/8, through the canonical fast helper with exact OR filters for `ComposerShowsRuntimeActionsAsBuiltinSlashCommands`, both repaired success tests, `ComposerAppliesRuntimeActionSuggestionsThroughTabAndClick`, `ComposerExactRuntimeActionSlashFailurePreservesDraftAndAttachments`, `FirstComposerSubmitPreservesNewerDraftTypedWhileAutomaticStartupIsPending`, `ComposerFallsBackToPromptForUnknownDisabledOrHiddenSlashAndShellText`, and `FirstAutomaticComposerRuntimeActionDoesNotEnterPromptHistory`; 0 failed, 0 skipped.
- Logical attempt 2 canonical `bash scripts/run-fast-tests.sh`: **passed**, 2,441 passed, 8 skipped, 0 failed. Controls passed 565/565. No failure required an exact rerun.
- Logical attempt 2 matching slow-risk/runtime-sidecar/provider/Windows-native/interactive proof: **not applicable**. The follow-up is test-only transaction synchronization plus this execution record; production/runtime/protocol/layout/platform boundaries did not change.
- Reduction Check: **not triggered**. The correction is a test-only direct completion barrier using the existing reflection pattern and adds no production owner, lifecycle, synchronization, fallback, retry, alternate path, or public API.
- Product/test candidate `8fa30f781a1b6ceeea435fa94342ce2d384c7580` completed A1-A7 and A9 with deterministic focused proof, canonical fast proof, and final Git hygiene. Its parent `b85aa49aa5babc4d029df36525e90d763da483be` records the product, contract, and initial test repair; `8fa30f78` records the deterministic transaction-task proof follow-up. Both local handoff commits already exist.

## Targeted Plan Truthfulness QA

- A fresh complete QA review accepted A1-A7 and A9 at `8fa30f78` but directly disproved its new canonical A8 completion claim: this plan still labeled the removed exact-action classifier and delayed-behavior test as current, described the already-created deterministic-proof commit as the immediate next operation, and understated that completed commit in the flat ledger.
- Active-plan truthfulness logical attempt 1 is therefore closed as counted failure 1 for this separate documentation mechanism. Direct documentation logical attempt 2 repaired only those historical/current-state and handoff-state claims; the causal fact was already resolved, no investigator barrier applied, and no product source, tests, contract, current-state document, or other historical plan changed.
- A8 is **present** after the targeted plan-only repair: baseline behavior is explicitly historical, completed handoff state is recorded without a recursive exact-HEAD reference, the flat ledger records all completed work, and both semantic-mechanism failure histories remain visible.
- Docs-only validation for this repair is the final plan diff, `git diff --check`, targeted stale-wording and conflict-marker scans, unresolved-index and path-scope checks, and commit/status/history inspection. Product build/tests and slow/runtime/provider/Windows/interactive proof are **not applicable** because this repair changes only this execution record; the accepted product/test evidence at `8fa30f78` remains current.
- Reduction Check: **not triggered**. This is a direct wording repair with no new owner, machinery, lifecycle, synchronization, fallback, limit, alternate path, public contract, or product behavior.
- Composer/proof mechanism history remains strategy generation 1: logical attempt 1 at `b85aa49a` was directly disproved by vacuous success synchronization and counted as failure 1; logical attempt 2 at `8fa30f78` repaired both success tests and completed A1-A7/A9. This plan-only repair does not increment that mechanism's counter.
- The task-branch history includes the product, deterministic-proof, and targeted plan-truthfulness handoff commits. No push, merge, protected-root sync, or cleanup is part of this plan completion.

## Flat Done Ledger

- [x] Read repository workflow, plan-routing, Avalonia, and validation authority.
- [x] Trace exact and partial command paths from key input through suggestion selection, composer transaction, and Runtime action completion.
- [x] Close the same-mechanism sibling set across current runtime-action descriptors and composer entry paths.
- [x] Review current tests, contract wording, and relevant behavior history.
- [x] Obtain comprehensive independent read-only root-cause challenge.
- [x] Select the subtraction/direct-repair route and identify its earliest falsifying proof.
- [x] Create this implementation-ready plan in the assigned planning worktree.
- [x] Implement the unified immediate-clear transaction.
- [x] Update focused deterministic control tests.
- [x] Reconcile affected control-contract documentation.
- [x] Run focused proof and canonical fast validation.
- [x] Complete logical-attempt-1 hygiene/scope/commit preflight and create its required local task-branch handoff commit.
- [x] Record the follow-up QA direct disproof, counted-failure classification, and logical-attempt-1 closure without erasing prior evidence.
- [x] Repair both success tests to await the actual selected/direct transaction tasks before post-success assertions and disposal.
- [x] Rerun the repaired earliest falsifier, full eight-test focused selection, and canonical fast suite for logical attempt 2.
- [x] Complete composer/proof logical-attempt-2 final hygiene/scope/commit preflight and create deterministic-proof commit `8fa30f781a1b6ceeea435fa94342ce2d384c7580`.
- [x] Record the fresh A8 plan-truthfulness direct disproof as counted failure 1 for that separate documentation mechanism without changing composer/proof failure accounting.
- [x] Repair the designated plan's historical baseline wording, finalized handoff state, status, outcome, and ledger in direct documentation logical attempt 2.
- [x] Complete docs-only validation and record the targeted plan-truthfulness repair in additive task-branch history.

## Manual Blocker And Bypass Ledger

- Current manual blockers: none.
- Product or policy decisions: none.
- Credentials, provider accounts, external mutations, or custom sidecar artifacts: not required.
- Runtime/artifact proof: not applicable to this control-only ordering repair; existing fake-session proof is sufficient for the composer state mechanism and does not claim sidecar behavior.
- Windows-native or interactive UI validation: not required for acceptance; an optional operator smoke may confirm exact `/compact` clears while compaction is visibly in progress, but it is not a completion gate.
- Bypasses or fallbacks: none. The logical-attempt-1 unrelated Runtime test failure passed its required exact rerun; logical attempt 2 had no test failure, and its canonical suite passed. No validation failure remains unresolved.

## Expansion Options

- none; do not add new loading indicators, command rewriting, Runtime acceptance handshakes, or general autocomplete redesign as part of this repair.
