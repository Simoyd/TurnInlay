# Transcript Selectable Text Hit Target Plan

## Status

- Phase: final-validation-lane-recorded
- Last updated: 2026-05-29
- Current confidence: high for the narrow option-1 class/style implementation; medium for exact perceived manual slack selection until manual UI proof or a stable behavioral pointer-selection test is added.
- Next action: coordinator/handoff lane review and local task-branch commit if accepted; this lane intentionally did not commit.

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

## Implementation Lane Addendum

Implementation lane date: 2026-05-29.

Implemented option 1 only:

- Added the explicit `transcriptSelectableHitArea` class to the existing transcript `SelectableTextBlock` leaves in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- Added one narrow style in `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`: `SelectableTextBlock.transcriptSelectableHitArea` sets only `Background="Transparent"`.
- Left transcript architecture, `ScrollViewer#TranscriptScrollViewer`, `ItemsRepeater#TranscriptItems`, `NonVirtualizingStackLayout`, scroll code, copy buttons, toggle buttons, selection theming, line-height resources, spacing, padding, margins, templates, and code renderer architecture unchanged.

Selectable leaves receiving the affordance:

- Generated-context expanded and preview text.
- Protocol notice text.
- Markdown paragraph, heading, quote, list item, and code-token selectable leaves.
- Prompt error/interrupted terminal notice text.
- Reasoning detail text.
- Original prompt text.
- Tool detail values: title, call id, status, patch phase/scope/files, input, output, error, and detail values.
- Compaction marker and compaction-summary recall notice/empty/error text.
- Child-session title/description text.
- File-part display text.

Excluded surfaces stayed excluded:

- Toggle/button chrome, copy/open/retry buttons, field labels such as `Input` and `Output`, code-block labels, top-level chrome, parent borders/panels, spacing between controls, markdown block gaps, bubble/row gaps, and code-row trailing area outside token controls.

Test proof quality:

- Updated `TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome` to assert representative markdown/code/tool selectable leaves are `SelectableTextBlock`s with the `transcriptSelectableHitArea` class and transparent background.
- The same test asserts representative non-selectable chrome stays non-selectable and does not receive the hit-area class.
- This is structural/style proof, not a behavioral drag-selection proof. A stable headless pointer-selection test was not added in this lane because exact line-height slack coordinates and selection state are font/platform dependent; manual UI proof was not delegated.

Validation results from this lane:

- `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome"`: passed; 1 controls test passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`: passed; 10 controls tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed; 15 controls tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed in the earlier implementation lane; Core 16, Controls 250, Runtime 399, DebugHost 25, ZellijSampleHost 135, LspBroker 13 tests passed.
- `git diff --check`: passed; no output.
- Conflict-marker scan over changed files: passed; no conflict markers found.
- GUI/sample app launch: not run; out of scope unless explicitly delegated.

Final validation lane evidence:

- Verdict: validated.
- Changed files observed: expected five modified tracked files and no untracked files:
  - `plans/2026-05-29-transcript-selectable-hit-target-plan.md`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs`
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`
- `git rev-parse --show-toplevel`: passed; `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selectable-hit-plan`.
- `git branch --show-current`: passed; `ai/transcript-selectable-hit-plan`.
- `git status --short --untracked-files=all`: passed; only the expected five modified tracked files listed above.
- `git diff --name-status`: passed; only the expected five modified tracked files listed above.
- `git diff --name-only --diff-filter=U`: passed; no unmerged files.
- `git diff --check`: passed; no output.
- Conflict-marker scan over changed files: passed; no output.
- `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome"`: passed; 1 test passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`: passed; 10 tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed; 15 tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: failed once due `OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval` with an Avalonia headless cross-thread access error outside the changed controls transcript files.
- `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval"`: passed on exact rerun; 1 test passed.
- GUI/sample app launch: not run; out of scope and not delegated.
- Behavioral manual drag-selection proof: not run; out of scope and not delegated.

Manual smoke checklist if delegated:

- Drag-select from line-height slack inside a wrapped transcript paragraph.
- Wheel-scroll over selectable text and slack area.
- Confirm copy buttons and expander/toggle clicks still work.
- Confirm no visible spacing/theming change.

## Current Implementation Handoff

Current handoff state:

1. Option-1 implementation has been applied in this write-mode task worktree and is summarized in the implementation lane addendum.
2. Focused structural coverage and implementation validation evidence are recorded above.
3. A stable behavioral drag-selection proof from line-height slack was not added; that residual risk remains explicit in this plan.
4. GUI/sample app launch and manual UI proof were not delegated or run.
5. Final validation lane verdict is recorded as validated, with the one-time fast-suite Zellij SampleHost failure and exact rerun pass listed separately from earlier implementation-lane evidence.
6. Remaining coordinator-owned handoff is review and local task-branch commit if accepted; this plan-only docs-fix lane intentionally did not stage or commit.

## Lifecycle Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Loaded max-confidence planning rules | Done | `max-confidence` skill loaded in this thread. |
| Created planning worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selectable-hit-plan` on branch `ai/transcript-selectable-hit-plan`. |
| Ran xhigh/read-only review lanes | Done | Four `investigate` lanes listed in Synthesized Review Findings. |
| Synthesized defaults and human decisions | Done | Human decisions: none; option-1 class/style approach selected as default. |
| Created durable plan artifact | Done | This file. |
| Implemented option-1 class/style affordance | Done | `transcriptSelectableHitArea` class on transcript selectable leaves; one scoped transparent-background style. |
| Added focused structural coverage | Done | Updated transcript selectable-text test asserts hit-area class/background on representative selectable leaves and absence from representative chrome. |
| Ran implementation validation | Done | Focused test, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Speed!=Slow`, `git diff --check`, and changed-file conflict-marker scan passed. |
| Recorded final validation lane | Done | Final verdict `validated`; fast suite failed once on unrelated Zellij SampleHost headless cross-thread access error and exact rerun passed. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Handling |
| --- | --- | --- |
| Manual UI proof | Not run | No GUI/sample app launch was delegated or run; manual UI proof remains not run and out of scope for this plan-only docs-fix lane. |
| Runtime/build/test proof | Passed with qualified fast-suite evidence | Implementation lane fast suite passed cleanly; final validation lane recorded focused, transcript rendering, transcript scroll, one-time fast-suite Zellij SampleHost failure, and exact rerun pass. |
| Exact font/platform hit-gap reproduction | Residual uncertainty | Use headless pointer proof if stable and manual smoke if explicitly delegated. |
| Behavioral pointer-selection proof | Bypassed | Structural/style proof was added instead; exact headless selection coordinates are font/platform brittle and manual UI launch was out of scope. |
