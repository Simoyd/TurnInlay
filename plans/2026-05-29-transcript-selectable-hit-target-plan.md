# Transcript Selectable Text Hit Target Plan

## Status

- Phase: ready-for-implementation
- Last updated: 2026-05-29
- Current confidence: high for a narrow option-1 implementation; medium until headless/manual input proof confirms the exact perceived gap.
- Next action: implement only the transparent-background hit-test affordance for existing transcript selectable leaves.

## Goal

Make clicks and drags in the vertical line-height slack inside a single selectable transcript text control start text selection, without changing visible text spacing, layout, theming, scrolling, copy buttons, or transcript structure.

## Scope

- Add a transparent hit-test background to existing safe transcript `SelectableTextBlock` leaves.
- Keep the fix limited to selection gaps inside the bounds of one selectable text control.
- Add focused regression coverage for representative hit-target behavior and unchanged layout constraints.
- Update the earlier selectable-text investigation record only if implementation evidence materially changes the plan or validation record.

## Out Of Scope

- Gaps between separate controls, markdown blocks, bubbles, rows, or parent `StackPanel.Spacing`.
- Code-line trailing whitespace outside a token `SelectableTextBlock`.
- Cross-message, cross-element, or whole-document selection.
- Padding, margin, negative-margin, line-height, spacing, template, `TextBox`, code-renderer, or custom pointer-forwarding changes.
- Selection theming changes.
- GUI/sample app launch unless explicitly delegated.

## Authority Inputs

- User accepted option 1 only: transparent hit-test affordance for intra-control line slack.
- `AGENTS.md`: protected-root/worktree workflow, plan ledger requirements, docs currentness, validation reporting.
- `worktree-flow` skill: write work must use an exclusive task worktree and task-branch handoff.
- `max-confidence` skill: planning uses read-only investigate/xhigh review lanes and stops before implementation.
- Existing investigation: `plans/2026-05-29-transcript-selectable-text-investigation.md`.
- Current transcript code: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.Resources.axaml`, `OpenCodeControl.Transcript.cs`.
- Current tests: `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`, `OpenCodeControlTests.Shared.cs`, `OpenCodeControlTests.Composer.cs`, `OpenCodeControlTests.TranscriptScroll.cs`.

## Current Plan

1. Preserve the current transcript architecture: `ScrollViewer#TranscriptScrollViewer`, `ItemsRepeater#TranscriptItems`, and `NonVirtualizingStackLayout` stay unchanged.
2. Add a narrow transcript-selectable-leaf class, for example `transcriptSelectableHitArea`, to the existing `SelectableTextBlock` leaves that are already selectable transcript text.
3. Add one scoped style for that class that sets `Background="Transparent"`.
4. Do not set background on parent borders, panels, toggles, buttons, labels that remained non-selectable, or all `TextBlock`/`.ocaChrome` controls.
5. Do not change any layout-affecting properties: `LineHeight`, `FontSize`, `FontFamily`, `TextWrapping`, `TextTrimming`, `Margin`, `Padding`, `MinHeight`, `Spacing`, alignment, borders, brushes, selection brushes, or templates.
6. Add focused tests:
   - Prefer a headless pointer test that starts selection from line-height slack inside a wrapped `SelectableTextBlock` and asserts non-empty selected text or changed selection bounds.
   - Also assert representative transcript selectable leaves have the transparent hit-area class/background while toggle/button/field-label chrome remains outside the class and non-selectable.
   - Keep existing geometry assertions for line height and bubble height unchanged.
7. Run validation listed below and record any unrelated fast-suite flake honestly.

## Defaults And Decisions Made

- Human decisions: none.
- Default fix: transparent `Background` on existing transcript selectable leaves only.
- Default implementation shape: use an explicit class plus one scoped style instead of a broad `SelectableTextBlock` style or broad `:is(TextBlock)` style.
- Default fallback if the behavioral headless pointer test is too font/platform brittle: keep a structural style/hit-target invariant test plus existing rendering/scroll tests, and report manual UI smoke as not run unless delegated.
- Default no-go paths: no padding/negative margins, wrappers with pointer forwarding, custom subclass, read-only `TextBox`, code-line rewrite, or spacing changes in this slice.

## Synthesized Review Findings

Max-confidence review lanes used:

- Product/scope lane `session-id-0681`.
- Avalonia hit-testing lane `session-id-0680`.
- Validation/proof lane `session-id-0679`.
- Layout/theming/scroll lane `session-id-0678`.

Material synthesis:

- Avalonia generally needs a hit-testable render area before pointer input reaches a control. A transparent `Background` is expected to make the full arranged bounds of a `TextBlock`/`SelectableTextBlock` participate in hit testing without changing measure or arrange.
- Once pointer input reaches `SelectableTextBlock`, Avalonia's text hit-testing is expected to map points inside line boxes to text positions; the likely current failure is initial hit testing missing transparent/empty areas.
- A parent `Border` or wrapper background alone is not sufficient because pointer input would target the wrapper, not the `SelectableTextBlock`, unless custom forwarding is added.
- Broad styling is riskier than an explicit transcript-leaf class because it could change hit behavior for future selectable text or non-transcript surfaces.
- The transparent background will cover only the selectable leaf's bounds. It will not cover external margins, parent spacing, markdown-block gaps, or trailing code-row space outside token controls.
- Existing scroll tunnel handlers and transcript scroll code should remain untouched; scroll risk is low if the implementation only changes `Background` on selectable leaves, but wheel/drag behavior still deserves validation.

## Human Decisions

None.

The user already chose option 1 only and accepted that this does not fix gaps between separate controls. Manual UI smoke is useful but not required unless explicitly delegated; report it honestly either way.

## Gaps, Concerns, And Blockers

- No true blockers found.
- Residual uncertainty: the exact perceived click gap is UI/font/platform dependent, so headless proof may not perfectly model the user's manual experience.
- A behavioral test with magic coordinates could be brittle; prefer computed bounds and `InputHitTest`/actual pointer movement over direct event invocation.
- A test that only checks `Background="Transparent"` is weaker than a pointer-selection test; use it only as a fallback or supplemental invariant.
- Touch panning and manual desktop feel remain outside automated proof unless the user delegates manual UI launch.

## Acceptance Criteria

- Existing transcript layout, text spacing, line heights, margins, padding, copy/toggle behavior, and scroll architecture are unchanged.
- Representative wrapped transcript text can start selection when pointer input begins in line-height slack inside the `SelectableTextBlock` bounds, if a stable headless test can prove it.
- Representative selectable transcript leaves have the transparent hit-test affordance.
- Toggle/button/field-label chrome remains non-selectable and does not receive the transcript selectable hit-area class.
- Gaps between separate controls remain explicitly out of scope.

## Validation Strategy

Required implementation validation:

- `git diff --check`.
- Conflict-marker scan over changed files.
- Focused new/updated hit-target test, preferably by exact test-name filter.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; exact-rerun unrelated flakes once and report both results.

Not required unless explicitly delegated:

- GUI/sample app launch.
- Full unfiltered solution suite.

Manual smoke checklist if delegated:

- Drag-select from line-height slack inside a wrapped transcript paragraph.
- Wheel-scroll over selectable text and slack area.
- Confirm copy buttons and expander/toggle clicks still work.
- Confirm no visible spacing/theming change.

## Implementation Handoff

Recommended implementation sequence:

1. Start from this plan in a write-mode task branch/worktree.
2. Add the explicit selectable-hit-area class to current transcript `SelectableTextBlock` leaves only.
3. Add the scoped transparent background style for that class.
4. Add the focused test(s), starting with a real headless pointer path if stable.
5. Run focused, rendering, scroll, and fast-suite validation.
6. Update this plan or the earlier investigation record with final validation evidence if implementation proceeds.
7. Commit the implementation on the task branch for handoff.

## Lifecycle Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Loaded max-confidence planning rules | Done | `max-confidence` skill loaded in this thread. |
| Created planning worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selectable-hit-plan` on branch `ai/transcript-selectable-hit-plan`. |
| Ran xhigh/read-only review lanes | Done | Four `investigate` lanes listed in Synthesized Review Findings. |
| Synthesized defaults and human decisions | Done | Human decisions: none; option-1 class/style approach selected as default. |
| Created durable plan artifact | Done | This file. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Handling |
| --- | --- | --- |
| Manual UI proof | Not run | Planning only; no GUI/sample app launch. Later implementation may report manual smoke as not run unless delegated. |
| Runtime/build/test proof | Not run | Planning only; implementation validation strategy is recorded above. |
| Exact font/platform hit-gap reproduction | Residual uncertainty | Use headless pointer proof if stable and manual smoke if explicitly delegated. |
