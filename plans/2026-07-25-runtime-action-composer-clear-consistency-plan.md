# Runtime Action Composer Clear Consistency Plan

Date: 2026-07-25
Status: complete
Mode: control-layer behavior repair

## Decisions for Review

- none

## Blockers

- none

## Human Decisions

- none

## Requested Outcome

When the composer consumes an enabled runtime-action slash command, it clears the submitted text, attachments, and suggestions consistently whether the operator typed the exact command or selected the action from a partial autocomplete match. Runtime completion may remain asynchronous, but it must not leave consumed command text in the input box.

## Baseline And Root Cause

- `OpenCodeControl.Composer.cs` currently applies two independent decisions to a runtime-action suggestion:
  - the selected suggestion determines which action executes;
  - `TryGetExactEnabledRuntimeActionSlashCommand(...)` separately determines whether the draft remains visible until that action finishes.
- A partial token such as `/compac` selects Compact but is not an exact descriptor match, so `ExecuteSelectedRuntimeActionTransactionAsync(...)` clears immediately.
- Exact `/compact` and alias `/summarize` match the special classifier, so both `SubmitComposerDraftAsync(...)` and `ExecuteSelectedRuntimeActionTransactionAsync(...)` retain the draft until `ExecuteRuntimeActionAsync(...)` returns.
- The built-in Runtime awaits the action HTTP response. Compact can therefore visibly begin while the composer still shows `/compact`.
- The special case reaches every enabled no-argument runtime action declared by the control: Compact (`/compact`, `/summarize`), Undo, Redo, Fork, Share, and Unshare. Case variants and surrounding whitespace that parse to an exact command are included.
- The current `ComposerKeepsExactRuntimeActionSlashCommandUntilActionCompletes` test codifies the delayed behavior. Historical implementation evidence shows that immediate clearing existed previously and was later reintroduced as a special exception while composer failure restoration was being reconciled.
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
- Earliest falsifying proof: **passed**, 1/1 (`ComposerClearsExactRuntimeActionBeforeCompletionAndPreservesNewerDraft`) through `bash scripts/run-fast-tests.sh --filter ...`; the blocked exact action cleared before release and the newer draft survived completion.
- Final focused selection: **passed**, 8/8 through `bash scripts/run-fast-tests.sh --filter ...`; 0 failed, 0 skipped.
- Initial canonical fast suite: **failed**, 2,440 passed, 8 skipped, 1 failed. The only failure was the unrelated Runtime process-disposal test `StartupHealthServerDisposalCancelsHeldHeaderReadAndDrainsHandler` (expected active count 0, observed 1); all 565 Controls tests passed.
- Required exact failure rerun: **passed**, 1/1 through the fast helper. The touched control-only composer mechanism does not overlap Runtime process disposal, so no source repair or slow-risk expansion was admitted.
- Final canonical `bash scripts/run-fast-tests.sh`: **passed**, 2,441 passed, 8 skipped, 0 failed.
- Matching slow-risk suite: **not applicable**. The change is limited to control-owned composer state ordering and does not touch any `Risk=<area>` surface in `docs/playbooks/test-selection.md`.
- Runtime-sidecar/provider/Windows-native/interactive application proof: **not applicable** for the same control-only boundary; no runtime route, protocol, host, layout, or platform lifecycle changed.
- Final hygiene and scope review: **passed**. `git diff --check` was clean; unresolved-conflict, conflict-marker, removed-helper/test-name, and stale contract-wording scans found no actionable matches; the full source/test/docs diff and this complete plan were reviewed against A1-A9.
- Commit preflight: **passed**. The candidate contains only the five intended source/test/docs/plan files, no unresolved conflicts, unrelated changes, generated artifacts, credentials, private data, changed gitlinks, or staged residue; the required task-scoped local handoff commit is the final operation for this completed tree.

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
- [x] Complete final hygiene/scope/commit preflight and create the required local task-branch handoff commit as the final operation for this tree.

## Manual Blocker And Bypass Ledger

- Current manual blockers: none.
- Product or policy decisions: none.
- Credentials, provider accounts, external mutations, or custom sidecar artifacts: not required.
- Runtime/artifact proof: not applicable to this control-only ordering repair; existing fake-session proof is sufficient for the composer state mechanism and does not claim sidecar behavior.
- Windows-native or interactive UI validation: not required for acceptance; an optional operator smoke may confirm exact `/compact` clears while compaction is visibly in progress, but it is not a completion gate.
- Bypasses or fallbacks: none. The initial unrelated Runtime test failure passed its required exact rerun and the final canonical suite passed; no validation failure remains unresolved.

## Expansion Options

- none; do not add new loading indicators, command rewriting, Runtime acceptance handshakes, or general autocomplete redesign as part of this repair.
