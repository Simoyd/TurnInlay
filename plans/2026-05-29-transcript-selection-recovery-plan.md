# Transcript Selection Recovery Plan

## Status

- Phase: implementation lane applied local product/test/docs changes; awaiting coordinator review, broader validation, and handoff commit.
- Date: 2026-05-29.
- Last reviewed: 2026-05-31.
- Trigger: user manual screenshots after `5c42399` reported two regressions: normal transcript bubbles cannot select multiple visible lines, and fenced code blocks no longer allow pointer text selection at all.
- Scope: restore transcript text selection inside one visual transcript unit while preserving syntax highlighting, copy actions, scrolling, and conservative selection boundaries.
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
| Created max-confidence review worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selection-max-confidence` on `ai/transcript-selection-max-confidence`, branched from current `origin/dev` at `20eb414`. |
| Ran max-confidence review lanes | Done | Five read-only `investigate` lanes reviewed code-block feasibility, prose grouping, validation, UX/scroll/copy/accessibility, and sequencing/docs. Synthesis recorded below. |
| Implemented pointer-oriented selectable code owner | Done | `SelectableCodeBlockText` now derives from `TranscriptSelectableTextBlock`, keeps inline syntax runs, and pointer drags update native selection properties without changing whole-code copy. |
| Implemented conservative prose islands | Done | `OpenCodeTranscriptBlockViewItem.RenderedTextBlocks` groups only adjacent paragraph/list blocks with no links into `SelectableProseIsland`; XAML renders those with `TranscriptSelectableTextBlock`. |
| Added product-rendered pointer tests | Done | Focused tests prove rendered code-block pointer selection and rendered prose-island pointer selection; standalone custom-owner inline pointer proof is characterization. |
| Updated current docs | Done | `docs/architecture/current-state.md`, `docs/reference/transcript-projection.md`, and `plans/README.md` now describe selectable island behavior and manual-proof caveat. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Manual UI proof | Required for final desktop-feel confidence | Headless product-rendered pointer tests now cover rendered code blocks and same-bubble prose islands. Agents must not launch DebugHost/Zellij SampleHost unless explicitly authorized for that exact UI launch; final desktop drag feel remains manual/operator-owned unless delegated. |
| Previous validation gap | Mitigated locally | Prior tests proved programmatic `SelectionStart`/`SelectionEnd`/`SelectAll` and structure only. This lane added headless pointer-drag tests against rendered transcript code and prose owners plus selected-copy checks. |
| Syntax highlighting versus robust selection | User decision locked | Syntax highlighting is an absolute must and selection is also required. Plain-text code blocks are rejected as a fallback. If the current inline-rich selectable owner cannot support pointer selection, use another syntax-preserving design such as a selection-aware code control, an accessible layered text/visual design that keeps selected text precise, or another native/Avalonia approach that preserves token coloring. |
| Whole-bubble markdown selection | Partially promoted by user report | User specifically says normal bubble cannot select multiple lines. Implement the smallest useful same-bubble prose/detail selection island first; do not silently expand to cross-bubble or prose-to-code selection. |
| Headless versus desktop pointer proof | Residual risk | Headless pointer/input tests should be attempted first and can materially improve confidence, but desktop pointer feel remains manual/operator-owned unless explicitly delegated. |

## Investigation Lanes

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Code block pointer selection | `session-id-0655` | `SelectableCodeBlockText`, inlines, horizontal `ScrollViewer`, tests | Code block owner clears `Text` and uses `Inlines`; programmatic selection tests pass, but pointer selection may fail for inline-only `SelectableTextBlock` or because the horizontal `ScrollViewer` intercepts drag gestures. |
| Normal bubble selection | `session-id-0654` | Markdown block rendering and transcript structure | Normal markdown bubbles are fragmented into separate `SelectableTextBlock`s per paragraph/heading/list/quote/code block, so Avalonia cannot select across those controls. Wrapping inside one `SelectableTextBlock` is less likely to be the root cause. |
| Validation gaps | `session-id-0653` | Selection tests and missing proof | Current tests are structural/programmatic; they do not simulate pointer drag, selected-copy, visible selection, or wheel-over-selectable interaction. |

## Max-Confidence Review Synthesis

Review lanes used on 2026-05-31:

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Code-block pointer feasibility | `session-id-0620` | Avalonia `SelectableTextBlock`, inline-rich code owner, nested `ScrollViewer` | Keep `SelectableCodeBlockText`/one-owner inline-rich path by default; do not pursue a production shape that sets both `Text` and `Inlines`; isolate whether failure is pointer routing or the horizontal scroll container before replacing the syntax-preserving owner. |
| Normal prose selection | `session-id-0619` | Markdown block structure and render grouping | Flattening adjacent non-code blocks is acceptable only as a render-local selectable island; treat headings, quotes, horizontal rules, code blocks, and link/open-affordance blocks as boundaries unless a specific failing fixture requires more. |
| Validation proof | `session-id-0618` | Automated pointer proof, acceptance criteria, manual boundary | Product-rendered pointer tests should be the gate; standalone `SelectableTextBlock` tests are characterization only. Add a current-failing prose fixture that spans adjacent non-code markdown blocks, not only one wrapped paragraph. |
| UX, copy, scroll, accessibility | `session-id-0617` | Interaction side effects | Selected-copy means native selectable-owner keyboard copy; do not change `Copy code` into selected-range copy. Preserve code horizontal scrolling, transcript scrolling, buttons/toggles, and avoid overlays that cover action chrome. |
| Sequencing and docs | `session-id-0616` | Implementation order, repo boundary, docs obligations | No public API or sample workaround is justified. Add solution build to implementation validation. Treat `docs/reference/transcript-projection.md` as likely required if selectable-island behavior changes. |

Human decisions: none before implementation. The locked decision remains that syntax highlighting and selectable code blocks are both required; if all syntax-preserving approaches fail, stop and escalate with evidence rather than accepting plain-text code blocks or fragmented selection.

Refined defaults:

- Keep code and normal-bubble work inside `src/OpenCodeAvalonia.Controls` plus controls tests/docs unless a reusable control seam is proven necessary.
- Keep `SelectableCodeBlockText` as the first code path and preserve `Code` as canonical text with `CodeLines` for syntax-colored `Run` segmentation. Do not set/bind both `Text` and `Inlines` in the production target unless Avalonia proof specifically requires and supports it.
- Attempt pointer proof in increasing realism: standalone inline `SelectableTextBlock`, `SelectableCodeBlockText` in a minimal horizontal `ScrollViewer`, rendered transcript code block, rendered prose island.
- For normal text, define the first failing fixture as adjacent non-code markdown inside one bubble, such as paragraph plus list/file lines. Use visible rendered plain text with newline separators for selected text, not raw markdown or whole-message `TextForCopy`.
- Treat markdown links/open affordances, code blocks, headings/quotes/horizontal rules unless explicitly revalidated, buttons, toggles, and side copy chrome as selectable-island boundaries.
- Preserve whole-code `Copy code`, message copy, external-open, expand/collapse, transcript vertical scroll, and code horizontal scroll behavior separately from native selected-text copy.

Residual material risk:

- Avalonia source and tests indicate inline-rich `SelectableTextBlock` selection should be possible, but the user report contradicts current desktop behavior. The remaining unknown is likely hit testing, focus/capture, nested scroll routing, or platform-specific pointer behavior; tests must distinguish those causes instead of assuming syntax-preserving inlines are impossible.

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
2. **Medium-high confidence: code block pointer selection failure is input/routing-specific, not enough evidence to abandon inline-rich selection.** The current code owner uses `Inlines` only, and Avalonia evidence suggests inline-rich selection should be possible; the likely remaining causes are hit testing, focus/capture, nested horizontal `ScrollViewer` gesture routing, or platform-specific pointer behavior.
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

1. Keep `SelectableCodeBlockText` and the inline-rich one-owner design as the first production target; use `Code` as canonical text and `CodeLines` only for syntax-colored runs. Do not set/bind both `Text` and `Inlines` as a production target unless Avalonia proof specifically requires and supports it.
2. Test whether pointer hit testing, focus/capture, or horizontal scroll container interaction is the blocker: keep scrollbars and wheel/trackpad behavior, but do not let drag over visible text be treated as horizontal scroll input.
3. If inline-only pointer selection remains broken, do **not** switch to plain text. Try another syntax-preserving route: a selection-aware code control, a layered visible-token plus precise selectable-text design with correct hit testing/accessibility, or a native Avalonia text surface that can keep token foregrounds and real selection.

Do **not** implement custom whole-code copy on arbitrary selected ranges; it would hide a broken selection model and fail the user's precision-selection need.

Do **not** treat loss of token coloring as an acceptable product tradeoff for code blocks. The fallback space is syntax-preserving alternatives, not plain code text.

### Phase 3: Fix Normal Bubble Same-Island Selection Conservatively

The latest user report promotes normal-bubble multiline selection beyond the previous code-block-only implementation. Recommended first slice:

1. Define a `SelectableTranscriptText`/similar internal control or view item for non-code same-bubble prose/detail text that owns one canonical visible plain-text string.
2. For markdown text bubbles, flatten only safe adjacent non-code, non-interactive markdown blocks within one transcript text block into one selectable prose island. Treat code blocks, link/open affordances, buttons/toggles, and action chrome as boundaries; treat headings, quotes, and horizontal rules as boundaries unless the implementation explicitly preserves their cues and tests the resulting behavior.
3. Preserve obvious visual spacing and basic markdown cues where feasible, using newline separators between flattened visual blocks. Prioritize working pointer selection for the reported plain prose/list-style case over perfect per-block typography for this recovery slice.
4. Keep code blocks separate selectable islands and keep link buttons/copy buttons/toggles outside the selection owner.

For the screenshot case, this likely means one selectable owner for the normal text area that can span wrapped/newline lines such as `Workspace directory ... contains:` plus subsequent directory/file lines. It does **not** mean selecting across separate transcript bubbles or across prose into a fenced code block.

### Phase 4: Documentation Updates

During implementation, update:

- `docs/architecture/current-state.md`: replace the overconfident code-block selection statement with validated behavior and any manual-proof caveat.
- `plans/README.md`: route transcript selection recovery to this plan while keeping `plans/2026-05-29-transcript-multiline-selection-plan.md` as historical implementation evidence.
- `docs/reference/transcript-projection.md` is likely required if selectable-island behavior changes, because selection ownership is transcript rendering behavior. Skip only if the implementation is a purely internal pointer-routing fix with no semantic rendering change.

## Acceptance Criteria

Automated acceptance:

- Pointer-oriented test proves rendered code block selection produces non-empty selected text across at least two lines.
- Rendered code blocks preserve representative syntax highlighting while selection works; tests should check at least keyword/number/string or equivalent token foreground evidence after the selected implementation path.
- Pointer-oriented test proves rendered normal prose/detail selection can span multiple visible/wrapped lines inside one intended selectable island, including a current-failing adjacent non-code markdown fixture such as paragraph plus list/file lines.
- Selected-copy path copies only selected text for both prose/detail and code through native selectable-owner copy/keyboard behavior, not the whole bubble/code block unless `SelectAll` is used.
- Copy-code button still copies exact whole code.
- Message-level copy, external-open, expand/collapse, transcript vertical scroll, and code horizontal scroll behavior remain intact.
- `dotnet build OpenCodeAvalonia.sln` passes, rerun serially if parallel build hits known Avalonia artifact races.
- Existing risk tests still pass: `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Speed!=Slow`.

Manual acceptance when delegated:

- Drag-select multiple lines inside a normal bubble like the user's screenshot.
- Drag-select multiple lines inside one fenced code block.
- Confirm selection does not need to cross bubbles or prose/code boundaries.
- Press Ctrl+C and verify selected text only.
- Wheel-scroll while hovering selected/selectable transcript text and code.
- Confirm code copy buttons, external-open buttons, expand/collapse toggles, and transcript scrolling still work.

## Implementation Evidence Added 2026-05-31

- Code-block path: `SelectableCodeBlockText` remains the syntax-preserving inline owner and now inherits pointer-drag selection behavior from `TranscriptSelectableTextBlock`; it does not bind both `Text` and `Inlines`, and `Code` remains the canonical whole-code copy text.
- Prose path: render-local `SelectableProseIsland` rows are produced only from adjacent paragraph/list markdown blocks with no links. Link/open blocks, code blocks, headings, quotes, horizontal rules, buttons, toggles, side copy chrome, and action chrome remain separate boundaries.
- Pointer proof: `RenderedTranscriptCodeBlockSupportsPointerSelectionWhileKeepingSyntaxCopyAndHorizontalScroll` and `RenderedTranscriptProseIslandSupportsPointerSelectionAcrossSafeAdjacentMarkdown` pass locally against product-rendered transcript visuals. `StandaloneTranscriptSelectableTextBlockSupportsPointerSelectionAcrossInlineLines` characterizes the custom owner used by code and prose islands.
- Manual proof: not run in this lane because GUI/sample app launch is explicitly out of scope; desktop pointer feel remains an operator-owned checkpoint unless delegated.

Validation status in this implementation lane:

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~RenderedTranscriptProseIslandSupportsPointerSelectionAcrossSafeAdjacentMarkdown|FullyQualifiedName~RenderedTranscriptCodeBlockSupportsPointerSelectionWhileKeepingSyntaxCopyAndHorizontalScroll|FullyQualifiedName~StandaloneTranscriptSelectableTextBlockSupportsPointerSelectionAcrossInlineLines"`: passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome|FullyQualifiedName~FencedCodeBlockRendersOneSelectableOwnerWithInlineSyntaxAndExactSelectableText|FullyQualifiedName~FencedCodeBlockCopyCopiesOnlyCodeContent|FullyQualifiedName~ControlScrollSurfacesReserveScrollbarGutters"`: passed.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed. Earlier non-serial build also passed after a transient parallel PDB/artifact race during test validation was avoided with `-m:1`.
- `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Risk=TranscriptRendering"`: passed.
- `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Risk=TranscriptScroll"`: passed.
- `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"`: passed on rerun. The first fast-suite run failed once in unrelated Zellij SampleHost headless app initialization/thread access; exact rerun of `QuickCloseAfterExactRestorePreservesSessionRunTargetBeforeControlTargetIsAvailable` passed, and the full fast-suite rerun passed.
- `git diff --check`: passed.
- Conflict-marker scan over changed Markdown/source/test files: passed.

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
6. Validate with build, focused tests, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Speed!=Slow`, docs checks, and manual smoke if explicitly delegated.
