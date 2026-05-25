# Variant Default Option Plan

## Status

- Phase: initial hand-wave plan; no implementation in this plan.
- Last updated: 2026-05-25.
- Current confidence: medium; user requested max-confidence review after compaction.
- Branch/worktree: `ai/samplehost-model-defaults-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-samplehost-model-defaults-plan`.
- Next action: run max-confidence review, then implement in a separate pass.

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

## Proposed Behavior

1. Variant list construction:
   - If the current model supports variants, prepend a display-only `Default` row before explicit variant rows.
   - If the model has no variants, keep the existing hidden/disabled picker behavior unless implementation finds a clearer convention already used in the control.
2. Selection sync:
   - Runtime/control `CurrentVariant == null` maps to selected `Default`.
   - Runtime/control `CurrentVariant == "low"` maps to selected `low`, etc.
   - If a restored explicit variant is stale for the current model, fall back to `Default` rather than first variant.
3. User interaction:
   - Selecting `Default` calls the existing clear/null variant path.
   - Selecting an explicit variant sends that variant as today.
4. Payload semantics:
   - `Default` must omit `variant`; it must not send `"default"`, an empty string, or the first variant.

## Acceptance Criteria

- A variant-capable model with no selected variant displays `Default` selected.
- Selecting `Default` clears any previously explicit variant.
- Prompt submission with `Default` omits `variant` from the payload.
- Prompt submission with an explicit variant includes that variant as today.
- Switching to a model where the prior explicit variant is invalid selects `Default`.
- Restoring a valid explicit variant still selects that variant.
- The `RunTargetSummary`/footer wording remains clear and does not imply a literal variant named `Default` is being sent.

## Validation Strategy

- Focused control tests for:
  - null current variant displays/selects `Default`;
  - selecting `Default` clears explicit variant and omits it from submitted payload;
  - explicit variant still submits correctly;
  - stale explicit variant falls back to `Default`;
  - valid restored explicit variant remains selected.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- `Risk=ControlRichSurface` likely applies because control picker display/selection behavior changes.
- `Risk=RuntimeSidecar` should not be required unless implementation changes runtime route/payload behavior beyond preserving omitted-variant semantics.
- `git diff --check` and conflict-marker scan.
- Manual GUI validation remains operator-owned unless explicitly authorized.

## Human Decisions

None currently. User explicitly chose the `Default` label and confirmed it should be selected by default instead of a blank box.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Max-confidence review | Pending by user plan | User intends to compact, then run max-confidence before implementation. |
| Manual UI smoke | Not run | Plan-only change; no GUI launch authorized. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| User decision captured | `Default` should be the visible selected option when no variant is selected. |
| Initial plan recorded | This file captures scope, semantics, acceptance criteria, and validation expectations. |
