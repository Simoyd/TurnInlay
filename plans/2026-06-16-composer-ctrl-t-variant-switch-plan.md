# Composer Ctrl+T Variant Switch Plan

## Status

- Phase: implemented-in-task-worktree
- Last updated: 2026-06-16
- Current confidence: implementation and validation pass complete in `/home/operator/source/repos/worktrees/prompt-ctrl-t-variant` on `ai/prompt-ctrl-t-variant`; no human decisions or blockers identified
- Next action: coordinator review/local task-branch handoff decision.

## Goal

While keyboard focus is in the `OpenCodeControl` prompt composer, pressing `Ctrl+T` should let the operator change the current model variant without leaving the editor flow.

## Scope

- Add a composer-local keyboard path for `Ctrl+T` from `ComposerTextBox`.
- Use the existing model/variant capabilities and current `SetVariantAsync(string?)` path.
- Preserve the existing run-target flyout and `VariantPicker` behavior.
- Support the current `Default` variant item, which maps to `null` and must not be sent as a literal variant.
- Add focused headless control tests for the keyboard behavior and no-op/fail-closed cases.

## Out Of Scope

- Changing runtime variant contracts, sidecar protocol payloads, or model catalog semantics.
- Adding a new visible global command surface or replacing the run-target flyout.
- SampleHost-specific model default UX changes.
- Manual GUI smoke unless separately authorized by the operator.

## Authority Inputs

- `AGENTS.md` product/workflow boundary: control-owned UI behavior belongs under `src/OpenCodeAvalonia.Controls`; normal write work uses a WSL task worktree and local task-branch commit.
- `docs/architecture/current-state.md`: `OpenCodeControl` owns presentation, interaction, transcript rendering, status, and operator affordances for one active session.
- `plans/2026-05-25-variant-default-option-plan.md` and current tests: variant picker has a `Default` option mapped to `null`.
- Current code evidence:
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`: `ComposerTextBox`, `RunTargetButton`, and flyout-hosted `VariantPicker`.
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Composer.cs`: composer key handling and `OnVariantSelectionChanged` call `SetVariantAsync`.
  - `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`: `AvailableVariantItems`, `SelectedVariantItem`, `ShowVariantPicker`, and variant normalization.
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs`: existing `Default` variant expectations.

## Current Plan

1. Add a narrow composer key handler branch for exact `Ctrl+T` before Enter handling.
2. Gate the branch so it only runs when all are true:
   - composer preedit/IME composition is not active;
   - composer command suggestions are not active;
   - the control is interactive and operator input/mutation is currently allowed;
   - `ShowVariantPicker` is true;
   - `AvailableVariantItems` has a distinct next selectable item.
3. On exact `Ctrl+T` (`e.KeyModifiers == KeyModifiers.Control`, not `HasFlag`), cycle to the next `OpenCodeVariantPickerItem` in `AvailableVariantItems`, wrapping to the first item. The existing order is `Default`, then capability-provided variants.
4. Call the existing async variant path with the selected item's `Variant` value so `Default` remains `null`.
5. Mark the key event handled only when a variant change path is actually invoked; leave it unhandled when variant switching is unavailable so hosts/platform text behavior are not swallowed unnecessarily.
6. Avoid opening the run-target flyout for the first implementation slice. The requested outcome is keyboard variant changing from the prompt editor; cycling is the smallest current-scope behavior and avoids adding visible chrome or new focus management.
7. Add tests under `tests/OpenCodeAvalonia.Controls.Tests` that focus `ComposerTextBox`, send `Ctrl+T`, and assert:
   - `SetVariantAsync` receives the next variant from `Default`;
   - cycling from the last variant wraps to `Default`/`null`;
   - no call is made when variant selection is unsupported or unavailable;
   - no call is made while composer suggestions are active;
   - no call is made while IME/preedit is active;
   - no call is made for non-exact modifiers such as `Ctrl+Shift+T` or `Ctrl+Alt+T`;
   - provider variant text literally named `Default` remains distinct from the control-private `Default` row;
   - composer focus remains in the prompt editor after the shortcut.
8. Update `docs/reference/control-contract.md` with the new user-facing composer shortcut when implementation lands.

## Defaults And Decisions Made

- Default behavior: cycle variants in-place rather than open the picker/flyout.
- Default shortcut scope: composer-local only, not a global control shortcut.
- Default modifier match: exact `Control` + `T`, not `Ctrl+Shift+T` or `Ctrl+Alt+T`.
- Default item semantics: use `OpenCodeVariantPickerItem.Variant`, preserving `Default == null`.
- Default no-op behavior: do not throw, do not show a warning, and do not consume unavailable shortcuts.
- Default implementation: no public API, runtime contract, sidecar protocol, XAML layout, or visible chrome change.
- Default rapid-repeat behavior: no special pending-selection queue/autorepeat guarantee; wait for existing committed state updates between repeated changes.

## Synthesized Review Findings

- Four read-only investigate/xhigh review lanes were run on 2026-06-16:
  - Product/UX/accessibility/visible-affordance lens: `session-id-0350`.
  - Control architecture/contracts/integration lens: `session-id-0349`.
  - Keyboard/input/focus/failure-mode lens: `session-id-0348`.
  - Validation/test strategy lens: `session-id-0347`.
- Consensus: cycling variants in-place from the focused composer is the safest current-scope interpretation of "change the variant" and avoids unnecessary visible UI/flyout complexity.
- Consensus: no `UI Affordance Precedent Brief` is required for the planned no-new-visible-chrome slice. If implementation instead adds visible chrome, iconography, new rows, or layout-affecting controls, stop and use the `ui-precedent` skill first.
- Consensus: exact modifier matching is important; `HasFlag(Control)` would accidentally catch `Ctrl+Shift+T`/`Ctrl+Alt+T`.
- Consensus: the implementation should use the same mutation availability as the visible run-target/variant picker, not merely `IsInteractive`.
- Consensus: suggestions-active and preedit-active no-op tests are feasible with existing test seams and should be treated as required.
- Consensus: implementation should update `docs/reference/control-contract.md` because the shortcut becomes user-facing control behavior.

## Human Decisions

- None.

## Gaps, Concerns, And Blockers

- No true blockers identified.
- Risk note: `Ctrl+T` can be a host/app tab convention, but the user explicitly requested prompt-editor behavior. Composer-local scope and pass-through when unavailable are the mitigation.
- Residual uncertainty: no build/tests/manual GUI were run during planning. Headless routed-key proof remains implementation validation work.
- Manual visual proof is not required for the planned no-new-visible-chrome slice; keyboard behavior still needs headless input tests.

## Acceptance Criteria

- With the composer focused and variants available, `Ctrl+T` changes the selected variant through the same path as the existing picker.
- The run-target summary and future prompt submissions reflect the new variant through existing model/variant state.
- `Default` cycles as a real option and maps to `null`.
- Unsupported/no-variant states are safe no-ops.
- Existing Enter, Ctrl+J, prompt history, and suggestion key behavior remains intact.
- `Ctrl+Shift+T` and `Ctrl+Alt+T` are not consumed by this shortcut.
- Suggestions-active and preedit-active composer states keep their current behavior and do not change variants.
- The focused composer remains focused after successful cycling.

## Validation Strategy

- Focused control tests for `Ctrl+T` behavior in `OpenCodeAvalonia.Controls.Tests`, preferably using the existing routed key helper (`PressComposerKeyAsync`) and `WaitUntilAsync` rather than fixed sleeps.
- Run focused tests by exact test names after implementation, including the no-op modifier/suggestions/preedit cases.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` if implementation touches control code/XAML or shared test helpers.
- Run a matching slow risk group only if implementation expands into visible run-target rendering/XAML/toggle display behavior; none is expected for the planned no-new-visible-chrome code-behind/test/docs slice.
- Manual UI validation: not run by default; only if explicitly authorized.

## Validation Results

- passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~ComposerCtrlT" -m:1` (`7/7`).
- passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1` (`1475/1475`).
- passed: `git diff --check`.
- passed: changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` produced no output.
- not run: manual GUI smoke; not required for this no-new-visible-chrome slice and not authorized.

## Implementation Handoff

- Likely files:
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Composer.cs`
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` or nearby control test file
  - `docs/reference/control-contract.md`
- Prefer a private helper such as `TryCycleComposerVariant()` only if it improves testability/readability; otherwise keep the branch local to `OnComposerKeyDown`.
- Use existing `RunUiAction(() => SetVariantAsync(...))`; do not add public API.
- Place the branch after the existing suggestions/preedit ownership checks and before Enter handling.
- If a future implementation chooses to open the flyout instead of cycling, treat that as a plan change requiring visible/focus behavior review.

## Lifecycle Ledger

- 2026-06-16: Created draft plan from current source inspection before max-confidence review lanes.
- 2026-06-16: Ran four read-only max-confidence review lanes and revised the plan to ready-for-implementation. No human decisions or blockers remain.
- 2026-06-16: Implemented composer-local exact `Ctrl+T` variant cycling, focused headless coverage, control-contract docs, and validation in the assigned task worktree.

## Manual Blocker And Bypass Ledger

- Manual GUI validation: not required for planning; implementation should report it as not run unless the operator explicitly authorizes a GUI smoke.
- No bypasses accepted.
- Manual GUI validation after implementation: not run; still not required for the no-new-visible-chrome shortcut slice and not authorized.
