# Transcript Selection Recovery Plan

## Status

- Phase: investigation and recovery planning complete; implementation not started in this plan lane.
- Date: 2026-05-29.
- Trigger: user manual screenshots after `5c42399` reported two regressions: normal transcript bubbles cannot select multiple visible lines, and fenced code blocks no longer allow pointer text selection at all.
- Scope: plan the next fix for transcript text selection inside one visual transcript unit; do not implement in this lane.
- Locked user decision, 2026-05-29: fenced code blocks must keep syntax highlighting and must become selectable. Plain-text code blocks are not an acceptable fallback; if the current inline-rich approach fails, the implementation must try another syntax-preserving design.

## Goal

Restore and improve user-visible pointer text selection in transcript content:

- Normal prose/detail text should allow selection across multiple visible/wrapped lines when those lines belong to one intended selectable island.
- Fenced code blocks should allow pointer selection across multiple code lines while preserving copy-code behavior, layout, horizontal scrolling, and syntax coloring where feasible.
- Selection does not need to cross separate transcript bubbles, unrelated controls, copy buttons, expand/collapse toggles, or host chrome.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Read repo instructions | Done | `AGENTS.md` reviewed after resume in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selection-recovery-plan`. |
| Loaded required workflow skill | Done | `worktree-flow` loaded before creating this planning worktree; `avalonia` skill and Avalonia expert rules loaded for UI guidance. |
| Created exclusive planning worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selection-recovery-plan` on `ai/transcript-selection-recovery-plan`, branched from current `origin/dev` at `5c42399`. |
| Dispatched read-only investigation agents | Done with caveat | First broad four-lane batch returned empty summaries; a second focused three-lane read-only batch returned actionable findings recorded below. |
| Inspected current selection implementation | Done | `SelectableCodeBlockText.cs`, `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, markdown renderer/view items, transcript pointer handlers, and selection tests inspected. |
| Wrote recovery plan | Done | This file records root-cause hypotheses, options, recommendation, validation, and blocker ledger. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Manual UI proof | Required for final confidence | Current evidence includes user screenshots and source/test analysis. Agents must not launch DebugHost/Zellij SampleHost unless explicitly authorized for that exact UI launch. Implementation can add headless pointer tests, but final desktop feel should still be reported as manual/operator-owned unless delegated. |
| Previous validation gap | Confirmed | Prior tests proved programmatic `SelectionStart`/`SelectionEnd`/`SelectAll` and structure, not real pointer-drag selection in the transcript. The recovery implementation must add pointer/input-oriented proof or explicitly record why headless pointer proof is blocked. |
| Syntax highlighting versus robust selection | User decision locked | Syntax highlighting is an absolute must and selection is also required. Plain-text code blocks are rejected as a fallback. If the current inline-rich selectable owner cannot support pointer selection, use another syntax-preserving design such as a selection-aware code control, an accessible layered text/visual design that keeps selected text precise, or another native/Avalonia approach that preserves token coloring. |
| Whole-bubble markdown selection | Partially promoted by user report | User specifically says normal bubble cannot select multiple lines. Implement the smallest useful same-bubble prose/detail selection island first; do not silently expand to cross-bubble or prose-to-code selection. |

## Investigation Lanes

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Code block pointer selection | `session-id-0655` | `SelectableCodeBlockText`, inlines, horizontal `ScrollViewer`, tests | Code block owner clears `Text` and uses `Inlines`; programmatic selection tests pass, but pointer selection may fail for inline-only `SelectableTextBlock` or because the horizontal `ScrollViewer` intercepts drag gestures. |
| Normal bubble selection | `session-id-0654` | Markdown block rendering and transcript structure | Normal markdown bubbles are fragmented into separate `SelectableTextBlock`s per paragraph/heading/list/quote/code block, so Avalonia cannot select across those controls. Wrapping inside one `SelectableTextBlock` is less likely to be the root cause. |
| Validation gaps | `session-id-0653` | Selection tests and missing proof | Current tests are structural/programmatic; they do not simulate pointer drag, selected-copy, visible selection, or wheel-over-selectable interaction. |

## Current Evidence

- `SelectableCodeBlockText` derives from `SelectableTextBlock`, but `RebuildInlines()` sets `Text = null` and assigns `Inlines = inlines` (`src/OpenCodeAvalonia.Controls/SelectableCodeBlockText.cs`).
- The rendered code block places `SelectableCodeBlockText` inside the existing horizontal code `ScrollViewer` (`src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`).
- The transparent hit-area style applies to `:is(SelectableTextBlock).transcriptSelectableHitArea` and should include the derived code owner (`src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`).
- Normal text bubbles render an `ItemsControl` over `TextBlocks`; each markdown block becomes a separate paragraph/heading/quote/list `SelectableTextBlock` (`src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`).
- `OpenCodeMarkdownRenderer.Render(...)` flushes paragraphs and creates distinct block specs for headings, quotes, list items, horizontal rules, and code fences; `Bind(...)` converts each block to a separate `OpenCodeTextBlockViewItem` (`src/OpenCodeAvalonia.Controls/OpenCodeMarkdownRenderer.cs`).
- `OpenCodeMessageRenderState` creates one transcript text block from a list of rendered markdown blocks and stores the original joined text as `TextForCopy` (`src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs`).
- Transcript-level pointer tunnel handlers do not appear to consume normal text selection input; `OnTranscriptPointerPressed` only records scrollbar input and does not set `Handled` (`src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs`).
- Existing tests prove `SelectableTextBlock` selected text via direct selection properties and `SelectAll`, and prove rendered code block structure/text fidelity. They do not prove pointer drag in the real transcript.

## Root-Cause Hypotheses

1. **High confidence: normal markdown bubble selection is fragmented by control ownership.** Multiple displayed lines in a normal bubble often cross separate markdown block controls. Avalonia text selection is local to one `SelectableTextBlock`, so a drag cannot produce one continuous selection across paragraph/list/quote/heading boundaries.
2. **Medium-high confidence: code block pointer selection is not equivalent to programmatic inline selection.** The current code owner uses `Inlines` only. Avalonia exposes selection APIs for inline-rich `SelectableTextBlock`, but manual pointer selection may not map correctly to inline-only content, especially across line breaks.
3. **Medium confidence: the horizontal code `ScrollViewer` contributes to code drag failure.** The code owner sits inside a horizontal `ScrollViewer`; pointer drags that look like selection gestures may be captured/treated as scroll gestures before the selectable text owner updates selection.
4. **Low confidence: transparent hit area or styling is the primary code failure.** The `:is(SelectableTextBlock)` selector should include the derived code owner, but hit-test slack and exact glyph-region behavior still need pointer tests.

## Options

| Option | Selection behavior | Visual impact | Risk | Verdict |
| --- | --- | --- | --- | --- |
| Keep current structure and add more programmatic tests | Does not fix user-visible issue | None | High false confidence | Reject. |
| Fix only code block pointer selection, leave markdown block fragmentation | Restores code, but user still cannot select multi-block normal bubbles | Small | Does not satisfy latest user report | Insufficient alone. |
| Plain `SelectableTextBlock Text=Code` for code blocks | Likely restores code pointer selection | Loses syntax colors | Violates locked user decision | Rejected as fallback. |
| Read-only multiline `TextBox` for code/prose islands | Robust native pointer selection/copy | Caret/focus/template/chrome differences, syntax loss | Medium-high | Spike only if `SelectableTextBlock` cannot be made reliable. |
| Bubble-level hidden/overlay selectable plain text over styled visuals | Can select full plain text while visuals remain styled | Alignment, selection highlight, accessibility, copy mapping risks | High | Avoid for first fix. |
| Custom selection host for transcript islands | Full control over selection and styling | Large new input/rendering surface | High | Later only if native controls fail. |
| **Recommended: explicit selectable islands with native text owners, proven by pointer tests** | Same-island pointer selection for prose/details and code; no cross-bubble requirement | Moderate; may need conservative styling concessions | Medium | Use for next implementation. |

## Recommended Path

### Phase 1: Reproduce Pointer Behavior In Headless Tests First

Add tests that fail against current behavior before changing product code when feasible:

1. Standalone `SelectableTextBlock` with `Text` and real pointer press/move/release across wrapped/multiline content.
2. Standalone `SelectableTextBlock` with `Inlines` and real pointer drag across `Run`/`LineBreak` boundaries.
3. `SelectableCodeBlockText` inside the same horizontal `ScrollViewer` shape as the product code, with pointer drag across multiple code lines.
4. Rendered transcript prose/detail text owner pointer drag, selected text, and selected copy.
5. Rendered code block pointer drag, selected text, selected copy, and wheel-scroll-over-code behavior.

If headless pointer drag cannot be made stable, add the strongest lower-level evidence available (`InputHitTest`, focus/selection after synthetic pointer events, selected-copy behavior) and record manual UI proof as required.

### Phase 2: Fix Code Blocks Without Accepting Syntax Loss Prematurely

Recommended first implementation attempts:

1. Keep `SelectableCodeBlockText` but test whether using a canonical `Text` value plus styled spans is possible without clearing `Text`, or whether Avalonia selection requires `Text` to be set for pointer selection.
2. Test whether changing the horizontal scroll container interaction is enough: keep scrollbars and wheel/trackpad behavior, but do not let drag over text be treated as horizontal scroll input.
3. If inline-only pointer selection remains broken, do **not** switch to plain text. Try another syntax-preserving route: a selection-aware code control, a layered visible-token plus precise selectable-text design with correct hit testing/accessibility, or a native Avalonia text surface that can keep token foregrounds and real selection.

Do **not** implement custom whole-code copy on arbitrary selected ranges; it would hide a broken selection model and fail the user's precision-selection need.

Do **not** treat loss of token coloring as an acceptable product tradeoff for code blocks. The fallback space is syntax-preserving alternatives, not plain code text.

### Phase 3: Fix Normal Bubble Same-Island Selection Conservatively

The latest user report promotes normal-bubble multiline selection beyond the previous code-block-only implementation. Recommended first slice:

1. Define a `SelectableTranscriptText`/similar internal control or view item for non-code same-bubble prose/detail text that owns one canonical plain text string.
2. For markdown text bubbles, flatten adjacent non-code markdown blocks within one transcript text block into one selectable prose island when doing so does not cross a code block or interactive link/open affordance.
3. Preserve obvious visual spacing and basic markdown cues where feasible, but prioritize working pointer selection over perfect per-block typography for this recovery slice.
4. Keep code blocks separate selectable islands and keep link buttons/copy buttons/toggles outside the selection owner.

For the screenshot case, this likely means one selectable owner for the normal text area that can span wrapped/newline lines such as `Workspace directory ... contains:` plus subsequent directory/file lines. It does **not** mean selecting across separate transcript bubbles or across prose into a fenced code block.

### Phase 4: Documentation Updates

During implementation, update:

- `docs/architecture/current-state.md`: replace the overconfident code-block selection statement with validated behavior and any manual-proof caveat.
- `plans/README.md`: route transcript selection recovery to this plan while keeping `plans/2026-05-29-transcript-multiline-selection-plan.md` as historical implementation evidence.
- `docs/reference/transcript-projection.md` only if the implementation changes documented transcript projection/selection semantics beyond control rendering details.

## Acceptance Criteria

Automated acceptance:

- Pointer-oriented test proves rendered code block selection produces non-empty selected text across at least two lines.
- Rendered code blocks preserve representative syntax highlighting while selection works; tests should check at least keyword/number/string or equivalent token foreground evidence after the selected implementation path.
- Pointer-oriented test proves rendered normal prose/detail selection can span multiple visible/wrapped lines inside one intended selectable island.
- Selected-copy path copies only selected text for both prose/detail and code, not the whole bubble/code block unless `SelectAll` is used.
- Copy-code button still copies exact whole code.
- Existing risk tests still pass: `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Speed!=Slow`.

Manual acceptance when delegated:

- Drag-select multiple lines inside a normal bubble like the user's screenshot.
- Drag-select multiple lines inside one fenced code block.
- Confirm selection does not need to cross bubbles or prose/code boundaries.
- Press Ctrl+C and verify selected text only.
- Wheel-scroll while hovering selected/selectable transcript text and code.
- Confirm code copy buttons, external-open buttons, expand/collapse toggles, and transcript scrolling still work.

## Out Of Scope For The Fix

- Cross-message or cross-bubble selection.
- One selection spanning prose outside a code block into the code block.
- Whole-transcript document/WebView replacement.
- Sample-host-only runtime/workaround behavior.
- Provider/runtime/session projection changes unless a reusable control model seam is proven necessary.

## Recommended Next Implementation Handoff

Start from this planning branch or a fresh worktree from current `origin/dev`, then:

1. Add failing pointer-oriented tests for current code/prose behavior.
2. Fix code-block pointer selection first, because the latest change regressed prior code selection behavior.
3. Preserve syntax highlighting as non-negotiable; if one syntax-preserving approach fails, try another rather than downgrading code blocks to plain text.
4. Add same-island normal bubble selection for non-code prose/detail text.
5. Update docs/current-state and plan routing.
6. Validate with focused tests, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Speed!=Slow`, docs checks, and manual smoke if explicitly delegated.
