# Transcript Multiline Selection Investigation Plan

## Status

- Phase: max-confidence review complete; ready for a separate implementation prompt.
- Date: 2026-05-29.
- Scope: plan only; no product code, tests, styles, or runtime behavior changed in this task.
- Current confidence: high that code blocks are the main fragmented-selection source and that the next implementation should attempt one inline-rich `SelectableTextBlock` owner per code block, after characterization tests prove text fidelity.

## Goal

Support text selection across multiple lines inside one visual transcript unit, without requiring selection across bubbles, between code and non-code content, or across unrelated controls.

User-stated boundaries:

- Needed: multiline selection within the same visual UI element, especially code blocks and text-like transcript units.
- Not needed: selection across multiple bubbles.
- Not needed: one selection that spans outside a code block and inside a code block within the same bubble.
- Still required: preserve layout/theming and prior scroll behavior as much as possible.

## Scope

- Define bounded selectable islands for same-unit selection.
- Plan code-block rendering so one code block body can be selected across lines.
- Preserve existing copy buttons, toggle buttons, transcript scroll structure, non-virtualizing transcript layout, and default selection theming.
- Add implementation-time characterization and regression tests before changing code-block visuals.

## Out Of Scope

- Cross-message, cross-bubble, or whole-transcript selection.
- A selection that crosses prose outside a code block into code inside the same bubble.
- Selection across unrelated markdown blocks unless a later user decision promotes whole-bubble prose selection.
- Replacing the transcript with a document/WebView/rich-text surface.
- Changing transcript margins, padding, spacing, line-height resources, scroll anchoring, copy buttons, toggle behavior, or virtualization policy.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Read repo instructions | Done | `AGENTS.md` reviewed before write work. |
| Loaded required workflow skill | Done | `worktree-flow` was already active in this conversation and followed for task-worktree creation/handoff. |
| Created exclusive task worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-multiline-selection-plan` on `ai/transcript-multiline-selection-plan`, branched from fetched `origin/dev`. |
| Dispatched read-only xhigh subagents | Done | Four `investigate` lanes recorded below. |
| Ran max-confidence review | Done | Four additional read-only `investigate` lanes reviewed inline feasibility, rendering architecture, validation, and UX/accessibility; synthesis recorded below. |
| Inspected relevant rendering/tests/docs | Done | `OpenCodeControl.axaml`, markdown renderer/model/highlighter, existing transcript plans, and controls tests inspected. |
| Added durable plan artifact | Done | This file. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Product code implementation | Not run | This task is an investigation/plan only. Implementation requires a separate write pass. |
| Build/test validation | Not applicable for this docs-only plan | Product code/tests/build/runtime behavior were untouched. Docs-only checks are sufficient for this task. |
| Manual UI selection proof | Not run | No GUI/sample app launch was requested or run. Future implementation should report manual smoke honestly unless explicitly delegated. |
| Avalonia inline selection proof | Open implementation prerequisite | Source/API evidence is favorable, but future implementation should add characterization tests before depending on inline-rich selectable code blocks. |
| Syntax highlighting versus plain-code fallback | Defaulted for now | Preserve syntax highlighting with one inline-rich selectable owner if feasible. If implementation proves that impossible, ask before falling back to plain code that loses colors. |
| Behavioral pointer-drag proof | Manual/implementation evidence pending | Headless API selection can prove flattened text fidelity; manual smoke remains useful for desktop pointer feel if delegated. |

## Xhigh Investigation Lanes

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Rendering structure | `session-id-0671` | Current transcript rendering and fragmentation | Code blocks are the main fragmented case because each line contains token-level `SelectableTextBlock`s. Markdown prose is also block-split, while detail fields are usually one selectable field. |
| Avalonia API feasibility | `session-id-0670` | `SelectableTextBlock`, inlines, multiline behavior | `SelectableTextBlock` inherits `TextBlock`; source/API evidence indicates selection spans inline `Run` boundaries and `LineBreak`s inside one control. |
| Validation strategy | `session-id-0669` | Tests and proof quality | Existing tests protect geometry, scroll, copy, syntax-token projection, and leaf scope but do not prove actual multiline selection inside one owner. Add characterization and structural tests. |
| Product/UX risk | `session-id-0668` | UX scope, copy, accessibility, focus | Treat selection as bounded selectable islands. Code block continuity should take priority, while preserving syntax highlighting is the preferred default if feasible. |

## Max-Confidence Review Synthesis

Additional read-only review lanes:

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Inline feasibility | `session-id-0664` | Avalonia inline-rich `SelectableTextBlock` behavior | Inline-rich path remains the right default; do not bind both `Text` and `Inlines`; blank-line and newline flattening fidelity need characterization. |
| Rendering architecture | `session-id-0663` | Data model and sequencing | Use `Code` as canonical text and `CodeLines` only for styling segmentation; prefer explicit blank-line/trailing-line tests. |
| Validation proof | `session-id-0662` | Acceptance criteria and brittleness | Acceptance should require one selectable code owner and selected text equal to original code with normalized line endings; avoid tests tied to old token `TextBlock`s. |
| UX/accessibility | `session-id-0661` | Focus/copy/manual UX | Prefer a direct `SelectableTextBlock`-derived code owner over wrappers; selected-range text must be reasonable, not just whole-block copy. |

Max-confidence defaults:

- Human decisions: none before implementation.
- Attempt the inline-rich one-owner path first.
- Prefer a direct `SelectableTextBlock`-derived/internal control over a wrapper so existing `TextBlock`/`SelectableTextBlock` styling and behavior remain applicable.
- Use `Code` as canonical plain text and `CodeLines` only to build visual token runs.
- Never bind or set both `Text` and `Inlines` on the same inline-rich selectable owner.
- Do not silently accept a fallback that loses syntax highlighting; ask only if characterization proves the inline-rich path cannot preserve selected-text fidelity.
- Treat blank lines, trailing blank lines, trailing spaces, indentation, and platform newline normalization as required test cases.

## Current Rendering Facts

- The transcript is still an explicit `ScrollViewer#TranscriptScrollViewer` containing `ItemsRepeater#TranscriptItems` with `NonVirtualizingStackLayout`; this must remain unchanged.
- Text bubbles render `TextBlocks` through an `ItemsControl` inside `Border#TranscriptTextBlock`.
- Markdown paragraph, heading, quote, and list-item leaves are individual `SelectableTextBlock`s.
- Fenced code blocks render a header plus a horizontal `ScrollViewer` containing `CodeLines`; each line renders an `ItemsControl` of tokens; each token is currently its own `SelectableTextBlock`.
- `OpenCodeTextBlockViewItem` already carries both full `Code` text and tokenized `CodeLines`, so a future code-block visual can use one selectable owner without changing projection semantics.
- Generated context, reasoning detail, original prompt, tool input/output/error, compaction recall, child-session text, and file text are generally already one selectable field per value and should not need structural consolidation unless manual testing proves otherwise.

## Problem Statement

The previous selectable-text work made individual transcript leaves selectable and improved hit testing inside those leaves. The remaining problem is selection ownership: if a visual unit is composed from several `SelectableTextBlock`s, Avalonia selection cannot naturally span those separate controls.

For code blocks, the current token-per-control structure is the likely blocker for selecting several lines in one drag. Each token owns its own selection state, so selection cannot span the code block as a single selectable unit.

## Selectable Island Definition

Use bounded selectable islands rather than global transcript selection:

- One code block body is one selectable island.
- One prose/detail value field is one selectable island.
- One generated-context body, reasoning body, original-prompt body, tool input/output/error field, compaction recall body, child-session text field, or file display text field is one selectable island.
- Structural labels, toggles, copy/open/retry buttons, status chips, diagnostics chrome, code language labels, and composer/header chrome are not selectable islands.

For markdown text bubbles, treat each existing non-code markdown block as its own island for the first implementation. Whole-bubble multi-paragraph selection is larger because preserving markdown layout and selection continuity together would require a richer inline document model.

## Options

| Option | Selection behavior | Visual/layout impact | Syntax highlighting | Risk | Verdict |
| --- | --- | --- | --- | --- | --- |
| One plain `SelectableTextBlock Text="{Binding Code}"` per code block | Selects across code lines | Minimal structure change inside existing code body, but line metrics must be revalidated | Loses token colors | Low implementation risk; medium visual regression | Fallback only. |
| One `SelectableTextBlock` per code block with `Run`/`LineBreak` inlines | Selects across lines and token boundaries inside one owner if characterization passes | Can preserve existing code block shell, monospace font, line height, no-wrap horizontal scroll | Preserved through per-token runs | Medium implementation risk; best UX/visual target | Recommended path. |
| Keep token controls and add transparent overlay selectable text | Could select full code text | High alignment/selection-highlight/accessibility risk | Preserves visible tokens underneath | High complexity | Reject for first pass. |
| Read-only multiline `TextBox` | Robust multiline selection | Template, padding, focus/caret, and accessibility differ from transcript text | No straightforward per-token colors | Medium-high visual/focus risk | Reject unless all `SelectableTextBlock` paths fail. |
| Full rich document/WebView control | Rich selection | Rewrites transcript rendering and nested scrolling | Possible | Very high | Out of scope. |

## Recommended Plan

### Phase 1: Characterize Avalonia Selection Behavior

Before replacing transcript code visuals, add narrow tests against real `SelectableTextBlock` behavior:

1. Standalone multiline `SelectableTextBlock` with `Text` containing newlines can select/copy a range across line breaks.
2. Standalone `SelectableTextBlock` with `Inlines` containing several `Run`s and `LineBreak`s flattens selected text across runs and lines correctly.
3. If public selection APIs are enough, use `SelectionStart`, `SelectionEnd`, `SelectedText`, `SelectAll`, or `Copy()`; do not fake selection by testing view-model text only.
4. If pointer-drag selection is stable in headless, add it. If not, record manual pointer smoke as manual/operator-owned.

### Phase 2: Implement One Selectable Owner For Code Blocks

Preferred implementation shape:

1. Add an internal controls-layer code visual, preferably an internal `SelectableCodeBlockText` derived from `SelectableTextBlock` rather than a wrapper.
2. Give it bindable `Code`, `CodeLines`, and styling inputs as needed.
3. Rebuild one inline collection per control instance from `CodeLines` using token `Run`s and explicit line breaks, while treating `Code` as the canonical flattened text.
4. Do not set `Text` and `Inlines` together. In inline mode, use `Inlines`; reserve plain `Text=Code` for the fallback path after clearing/avoiding inlines.
5. Preserve the original `Code` text for copy fidelity. Do not let syntax-highlighter placeholder tokens for blank lines become selected/copied spaces.
6. Set the same code classes/resources currently used for code tokens: monospace font, `FontSize=13`, `LineHeight=OpenCodeControlCodeBlockTokenLineHeight`, transparent selectable hit area, and no wrapping unless current horizontal-scroll behavior intentionally changes.
7. Keep the existing code-block header, language label, `Copy code` button, outer border, padding, horizontal `ScrollViewer`, and code-background resources.

Fallback implementation only if inline selection cannot be made correct:

- Use one plain multiline `SelectableTextBlock` bound to `Code`, preserving monospace/no-wrap/horizontal scroll and existing copy button behavior, but pause and ask before accepting the loss of syntax highlighting as a product tradeoff.

### Phase 3: Leave Non-Code Prose Conservative Initially

- Detail fields and plain body values already use one selectable owner per value; keep them unchanged unless manual testing proves they still cannot select across wrapped/newline lines.
- Existing markdown paragraph/list/quote/heading blocks remain separate islands. Do not combine whole markdown bubbles in the same pass.
- If the user later wants whole-bubble multi-paragraph selection, plan a separate richer markdown inline owner that preserves headings/lists/quotes without crossing code blocks.

## Layout, Theming, And Scroll Controls

- Do not change `ScrollViewer#TranscriptScrollViewer`, `ItemsRepeater#TranscriptItems`, or `NonVirtualizingStackLayout`.
- Do not change transcript spacing, padding, margins, code-block border/header/content padding, or line-height resources.
- Preserve code-block horizontal scrolling. The consolidated code owner should remain inside the existing horizontal code `ScrollViewer`.
- Preserve `Copy code` as the authoritative exact whole-code copy affordance.
- Preserve default selection theming and the existing transparent hit-area behavior.
- Avoid introducing focusable `TextBox` chrome, caret visuals, or new tab stops beyond the existing selectable text behavior unless explicitly required.

## Validation Plan For Future Implementation

Required focused tests:

- Characterization: `SelectableTextBlock` selection spans newline text and inline `Run`/`LineBreak` content.
- Characterization: selected text for inline-rich code normalizes or preserves newlines as expected and does not introduce placeholder spaces for blank lines.
- Code block structure: a rendered fenced code block has one selectable code-content owner under `MarkdownCodeBlock`, excluding the language label and copy button.
- Code block text fidelity: selectable code-content owner flattens to the original code text including newlines; existing `Copy code` still copies only code.
- Code block edge cases: blank middle lines, trailing blank lines, indentation, trailing spaces, and long lines.
- Syntax highlighting: if inline-rich path is used, representative keyword/number/string/comment tokens still have expected foreground brushes or equivalent visual styling.
- Layout metrics: code block line height and non-clipping bounds remain equivalent to current expectations.
- Horizontal scroll: existing code-block horizontal scrollbar/gutter behavior remains valid after replacing token controls.

Required command validation for implementation:

- Focused new tests by exact filter.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `git diff --check` and conflict-marker scan.

Manual validation if delegated:

- Select across multiple lines within one code block.
- Select across wrapped/newline lines in a normal prose/detail value.
- Confirm selection does not cross code block boundary into surrounding prose.
- Wheel-scroll over selected/selectable code and normal text.
- Confirm copy buttons and expand/collapse toggles still work.

## Risks And Open Questions

- The syntax-preserving inline approach depends on implementation-mode proof that `SelectableTextBlock` selection/copy behaves correctly across inlines and line breaks.
- Empty code lines need special handling. Current tokenization may represent blank lines as a space token; inline generation must not pollute selected/copied text with extra spaces if exact text matters.
- `LineBreak` may flatten as platform-specific newlines. Tests should normalize or verify the desired selected text behavior while keeping the existing `Copy code` button exact.
- Existing tests that search for visible `codeBlockToken` `TextBlock`s will need adaptation without weakening layout assertions.
- Pointer-drag behavior across a large inline-rich code control may still need manual smoke because headless pointer selection can be font/platform sensitive.
- A custom copy-mapping workaround that copies whole `Code` regardless of selected range would not satisfy the precision-selection requirement and should not be silently accepted.
- Whole-bubble markdown selection remains future scope unless the user promotes it explicitly.

## Human Decisions

None required before the next implementation attempt if the defaults above are accepted.

Decision needed only if the recommended inline-rich code-block path fails: choose between preserving syntax highlighting with fragmented selection, or using plain multiline code text with continuous selection.

## Final Recommendation

Implement multiline selection first for code blocks by replacing the token-per-`SelectableTextBlock` body with one selectable code-content owner. Try the syntax-preserving inline `SelectableTextBlock` path first, because it best satisfies the user need while preserving current visuals. Keep non-code prose conservative in the first pass and avoid cross-bubble or prose-to-code selection.
