# Context Header And Footer Help Removal Plan

Date: 2026-05-20
Status: Max-confidence reviewed; ready for a separate implementation prompt. No product implementation in this branch.

## Request

Remove the bottom composer help text and move the context-size readout to the top chrome immediately left of the pane close `X`. The visible context text should omit the leading word `Context`; a normal populated value should read like `123.2K (12%)`.

## Current Findings

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` renders the top header row in `ToolbarTitleRow`; the host-provided right-side chrome is `ToolbarPresenter` at the far right.
- The Zellij sample close `X` is a `HoldToCloseButton` assigned through `pane.Control.ToolbarContent` in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, so placing the context readout immediately before `ToolbarPresenter` puts it to the left of the `X` without sample-specific layout code.
- The bottom help/context row is `ComposerHelperRow` in `OpenCodeControl.axaml`, with the help copy on the left and `ContextSizeTextBlock` on the right.
- `OpenCodeControlViewModel.RefreshContextSizeText()` currently prefixes all values with `Context`, including `Context --`, `Context 4.1K (1%)`, and `Context 6.1K (+~2K staged) (1%)`.
- Existing control tests assert the current bottom helper-row placement and prefixed context text, especially in `OpenCodeControlTests.BaselineLayout`, `OpenCodeControlTests.Composer`, and `OpenCodeControlTests.Lifecycle`.
- Current docs explicitly describe the old header/footer shape: `docs/architecture/current-state.md` says the normal header is status dot/title/session menu/right-edge `ToolbarContent`, and `docs/reference/control-contract.md` says compact context-size text is below the input surface.

## Max-Confidence Review

- Lane count: 3 read-only `investigate` review lanes.
- Lane scopes:
  - UI/control integration feasibility and hidden coupling, task `session-id-0951`.
  - Test coverage, validation strategy, and acceptance criteria, task `session-id-0950`.
  - User outcome, Zellij visual intent, accessibility, and product/sample boundary, task `session-id-0949`.
- Synthesis: no human-needed decisions or true blockers were found. The material refinements are to update docs during implementation, cover the `_contextSizeText` initializer, bound/truncate the header context readout so host toolbar content/close buttons stay visible, preserve accessible naming despite dropping the visible `Context` label, and expand tests to prove both absence of the bottom help row and header ordering before the host toolbar slot.

## Implementation Plan

1. In `OpenCodeControl.axaml`, move `ContextSizeTextBlock` from `ComposerHelperRow` into the top `ToolbarTitleRow` directly before `ToolbarPresenter`.
   - Use a right-side header cluster or extra grid column so the context text is visually left of host toolbar content.
   - Preserve `x:Name="ContextSizeTextBlock"` and `AutomationProperties.Name="Context size"` for tests and accessibility.
   - Keep text trimming, muted/faint styling, and a bounded width/measurement priority so narrow pane headers degrade safely and do not push `ToolbarPresenter` or a Zellij pane close `X` offscreen.
   - Add an accessibility-only affordance such as a tooltip or automation help/value text if the visible text no longer carries the `Context` word.
2. Remove the bottom help text row from the composer.
   - Delete `ComposerHelperRow` if it no longer contains visible content.
   - Do not add replacement helper copy elsewhere; the user asked for the bottom help text to be removed.
   - Tests should prove the old visible help text is absent, not merely moved.
3. In `OpenCodeControlViewModel`, drop only the leading `Context` label from the user-visible text.
   - Update both the `_contextSizeText` initializer and `RefreshContextSizeText()`.
   - Expected normal examples: `--`, `4.1K (1%)`, `123.2K (12%)`.
   - Preserve staged-context signal unless a follow-up product decision says to hide it: `6.1K (+~2K staged) (1%)`.
   - Preserve percentage calculation and compact-number formatting.
4. Update tests that encode the old placement/text.
   - Change text expectations from `Context 4.1K (1%)` to `4.1K (1%)` and from `Context 6.1K (+~2K staged) (1%)` to `6.1K (+~2K staged) (1%)`.
   - Add/update coverage for the initial `--` text and staged-only text when practical, because these are separate code paths from the normal token count.
   - Replace bottom-helper-row layout assertions with assertions that the context readout is in the header row and appears before `ToolbarPresenter` / host toolbar content.
   - For the Zellij sample host, extend the existing toolbar-content/close-button coverage to prove the context text is rendered to the left of the hold-close button in a sample pane.
5. Review whether docs need updates.
   - Update `docs/reference/control-contract.md` because it currently says compact context-size text is below the input surface.
   - Update `docs/architecture/current-state.md` if the header summary remains exhaustive after the context readout moves into the header.
   - No public API or product-boundary semantic change is expected if the change stays internal to existing control chrome.
   - Update this plan with final validation evidence if/when implementation occurs.

## Acceptance Criteria For Implementation

- Bottom composer help copy (`Enter sends...`, `/ commands`, `@ mentions`, `! shell`) is no longer visibly rendered.
- The context-size readout is visibly in the top header, immediately left of `ToolbarPresenter`; in the Zellij sample this places it left of the hold-close `X`.
- Visible context-size text drops the leading `Context` label and formats normal values like `123.2K (12%)`.
- Header layout keeps host toolbar content and close buttons visible in narrow panes by trimming/bounding the context readout.
- Accessibility preserves a clear programmatic identity for the context readout even though the visible label is implicit.
- Relevant current docs describe the new header/footer shape.

## Validation Plan For Implementation

- Run targeted control tests covering the changed layout and formatting, for example:
  - `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeControlTests"`
  - `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ZellijSampleHostTests"`
- Run `dotnet build OpenCodeAvalonia.sln` because the implementation changes XAML and bindings/layout.
- Run the matching slow risk group or exact slow test for rich control surface layout, normally `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` unless exact changed tests provide narrower equivalent proof.
- Run the repo fast suite after fixing targeted failures:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Product tests are required for implementation because this changes control XAML, layout, and user-visible text.
- Manual screenshot/Windows smoke is optional visual acceptance evidence, not a blocker, unless a later prompt asks for it.

## Flat Done Ledger

- [x] Read repo instructions and loaded required workflow skill.
- [x] Created this plan-only task branch/worktree.
- [x] Inspected current XAML, view-model formatting, sample toolbar injection, and relevant tests.
- [x] Wrote the implementation plan without changing product code.
- [x] Ran three read-only max-confidence review lanes and synthesized material refinements.
- [x] Updated this plan with review results, docs obligations, acceptance criteria, and strengthened validation.
- [ ] Implementation not started by request.
- [ ] Product validation not run; not applicable for this plan-only change.

## Manual Blocker And Bypass Ledger

- Manual blockers: none for planning.
- Bypasses used: none.
- Unavailable resources: no manual screenshot/smoke validation requested or needed for plan-only work.
- Scope guard: implementation is intentionally blocked by the user's `don't implement` instruction.
