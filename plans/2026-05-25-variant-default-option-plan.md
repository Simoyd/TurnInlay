# Variant Default Option Plan

## Status

- Phase: max-confidence reviewed; ready for separate implementation prompt.
- Last updated: 2026-05-25.
- Current confidence: high for implementation direction; runtime/provider behavior still requires normal implementation validation.
- Branch/worktree: `ai/samplehost-model-defaults-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-samplehost-model-defaults-plan`.
- Next action: implement the reviewed control-side display/semantic split in a separate pass.

## Goal

Make the model variant picker show an explicit `Default` option instead of a blank selected value when no variant is selected.

Expected user outcome: when a model supports variants but no explicit variant is selected, the variant dropdown visibly reads `Default`; submitting still omits the variant so OpenCode/provider default behavior is preserved.

## Scope

- Add a top `Default` option to the variant picker UI.
- Select `Default` whenever the current variant is `null`, blank, or otherwise omitted.
- Selecting `Default` clears the explicit variant and sends no variant in runtime prompt/command payloads.
- Keep explicit variants (`low`, `medium`, `high`, etc.) working as they do today.
- Preserve restored/session/persisted explicit variants when valid.
- Keep behavior in the reusable control/runtime where the picker semantics live; SampleHost should not special-case variant display.
- Update `docs/reference/control-contract.md` if implementation changes the documented status of UI-driven variant clearing.

## Out Of Scope

- Changing provider default model selection.
- Adding an effective OpenCode default-run-target sidecar seam.
- Making unsupported models such as `gpt-5.5-pro` runnable for account types that reject them.
- Error visibility/working-stuck handling for provider/account failures.
- Treating `Default` as a literal variant string unless upstream proves that is required.
- Auto-selecting the first available variant.

## Current Understanding

- Upstream OpenCode represents default/no-explicit-variant behavior by omitting the variant.
- Some provider/model request builders may apply default options internally when variant is omitted.
- Current UI shows the omitted state as a blank combo-box value, which is confusing.
- The desired UX is a visible `Default` row that maps to the existing omitted/null variant semantics.
- Current implementation uses string-based picker state; implementation must not solve this by adding a literal string variant named `Default` to runtime/session capability data.

## Proposed Behavior

1. Variant list construction:
   - If the current model supports variants, expose a control-only display item for `Default` before explicit variant rows.
   - Keep the display item semantically distinct from provider variant strings so a real provider variant named `Default` or `default` cannot be confused with the no-explicit-variant option.
   - If the model has no variants, keep the existing hidden/disabled picker behavior unless implementation finds a clearer convention already used in the control.
2. Selection sync:
   - Runtime/control `CurrentVariant == null` maps to selected `Default`.
   - Runtime/control `CurrentVariant == "low"` maps to selected `low`, etc.
   - If a restored explicit variant is stale for the current model, fall back to `Default` rather than first variant.
   - Opening/syncing the picker while already on null/default must not call `SetVariantAsync(null)` just because the UI selected item was synchronized.
3. User interaction:
   - Selecting `Default` calls the existing clear/null variant path.
   - Selecting an explicit variant sends that variant as today.
4. Payload semantics:
   - `Default` must omit `variant`; it must not send `"default"`, an empty string, or the first variant.
   - `Default` must not be persisted into snapshots, SampleHost shell state, recent model defaults, `OpenCodeRunTarget`, `OpenCodeModelSelection`, or capability DTOs.

## Acceptance Criteria

- A variant-capable model with no selected variant displays `Default` selected.
- Selecting `Default` clears any previously explicit variant.
- Prompt submission with `Default` omits `variant` from the payload.
- Prompt submission with an explicit variant includes that variant as today.
- Switching to a model where the prior explicit variant is invalid selects `Default`.
- Restoring a valid explicit variant still selects that variant.
- The `RunTargetSummary`/footer wording remains clear and does not imply a literal variant named `Default` is being sent.
- Opening/synchronizing the picker in default/null state does not issue a redundant session variant change.
- Snapshots, autosaves, and SampleHost persisted run targets never record `"Default"` as a variant.
- `docs/reference/control-contract.md` is updated if UI-driven clearing becomes current control behavior rather than future/host-only behavior.

## Validation Strategy

- Focused control tests for:
  - null current variant displays/selects `Default`;
  - selecting `Default` clears explicit variant and omits it from submitted payload;
  - explicit variant still submits correctly;
  - stale explicit variant falls back to `Default`;
  - valid restored explicit variant remains selected;
  - opening/syncing a null/default picker does not call `SetVariantAsync(null)` merely because the selected item is synchronized;
  - a real explicit provider variant string is not confused with the control-only default item.
- Focused runtime tests should cover clear-after-explicit behavior if implementation touches or depends on runtime payload guarantees:
  - `SetVariantAsync(null)` after an explicit variant, then prompt submission omits `variant`;
  - if command payload semantics remain in scope, command payloads also omit `variant` after clearing.
- Persistence/snapshot proof should cover that `"Default"` is never written as a semantic variant; this can be through targeted control/runtime/SampleHost tests depending on final implementation shape.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- `Risk=ControlRichSurface` likely applies because control picker display/selection behavior changes.
- `Risk=RuntimeSidecar` should not be required unless implementation changes runtime route/payload behavior beyond preserving omitted-variant semantics.
- `git diff --check` and conflict-marker scan.
- Manual GUI validation remains operator-owned unless explicitly authorized.

## Human Decisions

None currently. User explicitly chose the `Default` label and confirmed it should be selected by default instead of a blank box.

## Max-Confidence Review Synthesis

Review lanes used: `3` read-only `investigate` lanes with xhigh intent.

| Lane | Task/session | Scope | Material synthesis |
| --- | --- | --- | --- |
| Control UX/state integration | `session-id-0784` | Picker binding, view model state, composer handler, reusable-control boundary | Current picker binds raw strings to nullable `SelectedVariant`, so a literal string row is unsafe and also would not select for null unless selection state is split. Use a control-only display item and avoid redundant clear calls during sync. |
| Runtime/session/persistence semantics | `session-id-0783` | Runtime payload omission, run target summaries, snapshots, SampleHost shell-state persistence | Preserve null/omitted semantics in all contracts. Do not let `Default` enter capabilities, selections, snapshots, SampleHost state, summaries, or runtime payloads. |
| Validation/test/handoff completeness | `session-id-0782` | Tests, docs, workflow, handoff sufficiency | Add control tests for no-op sync and semantic/default split, consider runtime clear-after-explicit payload tests, update `docs/reference/control-contract.md` if UI clearing is now current behavior. |

Synthesized default: implement `Default` as a private control display concept with semantic value `null`, not as a string added to existing runtime/session variant collections.

True blockers: none.

Dangerous ambiguity resolved by default: the phrase “prepend a display-only `Default` row” must mean “prepend a display item with null semantic value,” not “prepend the string `Default` to `AvailableVariants`.”

## Implementation Handoff

- Start in the control layer where the variant picker binds and selection changes are handled.
- Expect existing string-only picker state to need a small display/semantic split, for example a private picker item shape with a label and nullable variant value.
- Keep runtime/core/session DTOs and SampleHost persistence unchanged unless a test reveals an existing leak; the desired semantic is already null/omitted.
- Map the control-only default item to `SetVariantAsync(null)` only on genuine user selection/change from an explicit variant.
- Keep summaries/footers on existing null grammar: `provider · model`, not `provider · model · Default`.
- Add or update contract docs if the control now exposes UI-driven clearing as supported behavior.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Max-confidence review | Completed | Three read-only investigate lanes completed on 2026-05-25; no human decisions or blockers remain. |
| Manual UI smoke | Not run | Plan-only change; no GUI launch authorized. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| User decision captured | `Default` should be the visible selected option when no variant is selected. |
| Initial plan recorded | This file captures scope, semantics, acceptance criteria, and validation expectations. |
| Max-confidence review completed | Three read-only investigate lanes reviewed control UX, runtime semantics, and validation/handoff; synthesis recorded above. |
