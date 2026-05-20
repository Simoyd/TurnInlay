# Context Header And Footer Help Removal Plan

Date: 2026-05-20
Status: Plan only; no product implementation in this branch.

## Request

Remove the bottom composer help text and move the context-size readout to the top chrome immediately left of the pane close `X`. The visible context text should omit the leading word `Context`; a normal populated value should read like `123.2K (12%)`.

## Current Findings

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` renders the top header row in `ToolbarTitleRow`; the host-provided right-side chrome is `ToolbarPresenter` at the far right.
- The Zellij sample close `X` is a `HoldToCloseButton` assigned through `pane.Control.ToolbarContent` in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, so placing the context readout immediately before `ToolbarPresenter` puts it to the left of the `X` without sample-specific layout code.
- The bottom help/context row is `ComposerHelperRow` in `OpenCodeControl.axaml`, with the help copy on the left and `ContextSizeTextBlock` on the right.
- `OpenCodeControlViewModel.RefreshContextSizeText()` currently prefixes all values with `Context`, including `Context --`, `Context 4.1K (1%)`, and `Context 6.1K (+~2K staged) (1%)`.
- Existing control tests assert the current bottom helper-row placement and prefixed context text, especially in `OpenCodeControlTests.BaselineLayout`, `OpenCodeControlTests.Composer`, and `OpenCodeControlTests.Lifecycle`.

## Implementation Plan

1. In `OpenCodeControl.axaml`, move `ContextSizeTextBlock` from `ComposerHelperRow` into the top `ToolbarTitleRow` directly before `ToolbarPresenter`.
   - Use a right-side header cluster or extra grid column so the context text is visually left of host toolbar content.
   - Preserve `x:Name="ContextSizeTextBlock"` and `AutomationProperties.Name="Context size"` for tests and accessibility.
   - Keep text trimming and muted/faint styling so narrow pane headers degrade safely.
2. Remove the bottom help text row from the composer.
   - Delete `ComposerHelperRow` if it no longer contains visible content.
   - Do not add replacement helper copy elsewhere; the user asked for the bottom help text to be removed.
3. In `OpenCodeControlViewModel.RefreshContextSizeText()`, drop only the leading `Context` label from the user-visible text.
   - Expected normal examples: `--`, `4.1K (1%)`, `123.2K (12%)`.
   - Preserve staged-context signal unless a follow-up product decision says to hide it: `6.1K (+~2K staged) (1%)`.
   - Preserve percentage calculation and compact-number formatting.
4. Update tests that encode the old placement/text.
   - Change text expectations from `Context 4.1K (1%)` to `4.1K (1%)` and from `Context 6.1K (+~2K staged) (1%)` to `6.1K (+~2K staged) (1%)`.
   - Replace bottom-helper-row layout assertions with assertions that the context readout is in the header row and appears before `ToolbarPresenter` / host toolbar content.
   - For the Zellij sample host, extend the existing toolbar-content/close-button coverage to prove the context text is rendered to the left of the hold-close button in a sample pane.
5. Review whether docs need updates.
   - No public API or product-boundary doc update is expected if the change stays internal to existing control chrome.
   - Update this plan with final validation evidence if/when implementation occurs.

## Validation Plan For Implementation

- Run targeted control tests covering the changed layout and formatting, for example:
  - `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeControlTests"`
  - `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ZellijSampleHostTests"`
- Run the repo fast suite after fixing targeted failures:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Product tests are required for implementation because this changes control XAML, layout, and user-visible text.

## Flat Done Ledger

- [x] Read repo instructions and loaded required workflow skill.
- [x] Created this plan-only task branch/worktree.
- [x] Inspected current XAML, view-model formatting, sample toolbar injection, and relevant tests.
- [x] Wrote the implementation plan without changing product code.
- [ ] Implementation not started by request.
- [ ] Product validation not run; not applicable for this plan-only change.

## Manual Blocker And Bypass Ledger

- Manual blockers: none for planning.
- Bypasses used: none.
- Unavailable resources: no manual screenshot/smoke validation requested or needed for plan-only work.
- Scope guard: implementation is intentionally blocked by the user's `don't implement` instruction.
