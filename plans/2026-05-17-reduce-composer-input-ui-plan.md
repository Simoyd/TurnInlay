# Reduce Composer Input UI Plan

Date: 2026-05-17

## Scope

- Planning-only record for reducing the `OpenCodeControl` prompt composer chrome shown in the user screenshot.
- Implementation target is the reusable control under `src/OpenCodeAvalonia.Controls`, not sample hosts.
- No implementation has been started in this plan turn.

## User Intent

- Remove the outer composer bubble/double margin around the prompt input area.
- Keep the UI visually acceptable after the outer wrapper is removed.
- Move the bottom helper/context text into the root control under the input button/action row, aligned to the input/action row width.
- Remove the unused host footer slot (`FooterContent`/`FooterPresenter`) instead of preserving or relocating it.
- Ask clarifying questions before implementation to maximize confidence.

## Current Source Findings

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` has an outer composer `Border` in `ChromeRoot` `Grid.Row="4"` with `OpenCodeControlComposerPadding`, `OpenCodeControlComposerBrush`, stroke, and `CornerRadius="22"`.
- That outer `Border` contains a `StackPanel` with command palette, attachment chips, the inner composer input surface, helper/context footer row, and `FooterPresenter`.
- The inner composer input surface is another `Border` using `OpenCodeControlComposerInnerPadding`, `OpenCodeControlComposerInputBrush`, soft stroke, and `CornerRadius="16"`. It contains the pending-interaction cards, prompt `TextBox`, and the bottom action row with Attach, agent/run selectors, Stop, and Send.
- `ContextSizeTextBlock` is bound and tested by name; its name/binding should be preserved.
- Existing tests assert composer control containment, toolbar order, and context footer text behavior.

## Proposed Implementation Shape

1. Replace the outer composer `Border` at `OpenCodeControl.axaml` `Grid.Row="4"` with a non-bubble root-level layout container, likely a `StackPanel` or small `Grid`, using only spacing needed to keep the composer readable.
2. Move the existing children out of the removed outer border without renaming behavior-critical controls.
3. Preserve the inner composer input `Border` as the single visible rounded composer surface; the user confirmed the outer bubble is the only bubble to remove for the first implementation pass.
4. Do not reduce `ComposerTextBox` height or input padding in the first implementation pass; remove the outer wrapper/double margin first so the user can review the result and request specific follow-up reductions if needed.
5. Move the helper/context footer `Grid` so it lives outside the single input surface and under the action row/Send button area in the root composer area, aligned to the input/action row width.
6. Keep optional composer cards and attachment chips functional and visually clean above the input after the outer bubble is removed.
7. Remove `FooterContent` and `FooterPresenter` entirely. Two read-only investigation lanes found no sample usage and no layout/behavior tests depending on the slot; retaining an unused random host-content surface conflicts with the composer simplification goal.
8. Update public API/docs/tests that currently mention `FooterContent` so the removal is explicit rather than silently breaking the control contract.
9. Do not change prompt submission behavior, attachments, command palette behavior, approval/question/share/decision cards, suggestions, model/run selectors, or context-size binding.
10. Avoid deleting theme resource keys only because they become unused; stop using them first unless cleanup is clearly safe and desirable.

## Test And Validation Plan

- Add or update a headless layout test in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs` to prove the old double composer surface is gone and the helper/context row remains visible and positioned below the composer action row.
- Update the public API surface test that currently includes `FooterContent`, and update control-contract docs to remove the footer slot from current/planned inputs.
- Keep existing behavior tests intact; adjust only if the intended visual hierarchy changes their layout assumptions.
- Focused validation after implementation:
  - Exact/new composer layout test.
  - `ContextFooterIncludesPendingStagedContextEstimate`.
  - Existing composer toolbar order test.
- Broader repo validation after focused fixes:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` because this changes the rich control surface layout.
- Manual/screenshot smoke is useful for visual confidence but is not yet a required completion gate unless the user requests it.

## Read-Only xhigh Review

- Review lane: `session-id-1078`.
- Mode: read-only `investigate`; explicitly forbidden to mutate, fetch, build, test, restore, create files, stage, commit, push, merge, or clean up.
- Synthesis:
  - The proposed XAML-only implementation shape is sound.
  - Preserve all named controls and bindings.
  - Clarify whether the inner rounded input surface remains, whether height/padding should shrink, and how helper/context alignment should behave.
  - Do not delete resource keys solely because they become unused.
  - Add layout-focused headless proof; no architecture/current-state docs appear needed for a visual-only change that preserves public APIs.

## Read-Only Footer Slot Investigation

- Review lane 1: `session-id-1071`.
- Review lane 2: `session-id-1070`.
- Mode: read-only `investigate`; explicitly forbidden to mutate, fetch, build, test, restore, create files, stage, commit, push, merge, or clean up.
- Synthesis:
  - `FooterContent` is a public `OpenCodeControl` direct property rendered only through named `FooterPresenter`.
  - Current product XAML places `FooterPresenter` inside the outer composer border and outside the inner composer input surface after the helper/context row.
  - No sample host sets `FooterContent`; no tests inspect `FooterPresenter` layout or visibility.
  - Existing tests only protect `FooterContent` as part of the public API allowlist/editor-browsability surface.
  - Docs describe `FooterContent` as optional host-supplied content below the composer, but there is no current consumer evidence for keeping the slot.

## Clarifications To Resolve Before Implementation

1. Resolved: keep the inner rounded input surface as the one composer bubble and remove only the outer bubble.
2. Resolved: do not reduce text box height/padding in the first pass; remove the outer wrapper first, then review.
3. Resolved: align the helper/context row to the input/action row width.
4. Resolved: remove `FooterContent`/`FooterPresenter`; do not move or preserve the unused host footer slot.
5. Resolved: keep optional composer cards and attachment chips visually clean/standalone above the input once the outer bubble is gone.

## Flat Done Ledger

- Done: Loaded `worktree-flow` and used the repo-required task worktree flow.
- Done: Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-reduce-input-ui` on branch `ai/reduce-input-ui` from `origin/dev`.
- Done: Loaded Avalonia UI skill for planning bias and validation expectations.
- Done: Inspected relevant composer XAML, resources, and existing tests without implementation edits.
- Done: Ran one read-only xhigh review lane for the plan.
- Done: Recorded this planning-only durable plan.
- Done: Updated the plan with user clarification answers for inner bubble retention, no first-pass height/padding reduction, helper/context alignment, and card/attachment treatment.
- Done: Ran two read-only xhigh investigation lanes for `FooterContent`/`FooterPresenter` usage and recorded the removal decision.

## Manual Blocker And Bypass Ledger

- Blocker: none for footer-slot direction; user explicitly chose removal.
- Removed option: do not move `FooterPresenter` outside the single input surface. Remove the `FooterContent`/`FooterPresenter` surface instead.
- Bypass: None.
- Manual validation required before implementation: none.
- Manual validation likely useful after implementation: screenshot comparison or user visual review.

## Completion/Handoff State

- Planning-only state; no product code, tests, resources, or public contracts have been changed.
- Next step after user answers: implement the selected visual hierarchy in the existing task worktree, validate, and create a local task-branch handoff commit.
