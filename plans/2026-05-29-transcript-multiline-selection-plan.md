# Transcript Multiline Selection Investigation Plan

## Status

- Phase: implementation lane integrated with latest `origin/dev` and post-integration validation complete; coordinator review/merge/push still pending.
- Date: 2026-05-29.
- Scope: code-block-only multiline selection implementation; no cross-bubble, prose-to-code, transcript scroll, copy button, toggle, virtualization, or sample app launch work.
- Current confidence: high that the inline-rich one-owner path works for code blocks based on headless selection API tests, rendered structural tests, syntax foreground checks, and risk/fast-suite validation recorded below.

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
| Implemented one selectable code-content owner | Done | Added internal `SelectableCodeBlockText : SelectableTextBlock`; replaced the code-block body token-control tree with one owner bound to `Code` and `CodeLines`. |
| Preserved inline syntax highlighting | Done | `SelectableCodeBlockText` builds `Run` inlines with `SyntaxTokenForegroundConverter.BrushFor(...)`; rendered test asserts keyword/number/string foregrounds. |
| Proved selected-text fidelity for edge cases | Done | Rendered code-block test covers blank middle line, trailing blank line, trailing spaces, indentation, long line, whole-block selection, and range selection. |
| Retargeted layout/scroll tests | Done | Code-block line metrics and horizontal scrollbar tests now assert the single `SelectableCodeBlockText` owner rather than old token `TextBlock`s. |
| Updated active implementation evidence | Done | Implementation addendum and validation notes recorded in this plan. |
| Integrated latest `origin/dev` | Done | `git fetch origin`; `git merge origin/dev` completed cleanly with automatic merges in `OpenCodeControl.axaml` and `OpenCodeControlTests.Shared.cs`. |
| Preserved workspace startup overlap | Done | Post-merge branch-specific diff remains the intended nine-file transcript selection/docs set; dev's startup overlay/workspace selector files are present from `origin/dev` and not branch-specific. |
| Ran post-integration validation | Done | Focused selection tests, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, fast suite, and serial build rerun passed; first non-serial build hit sample-host PDB access race and is recorded below. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Product code implementation | Done in implementation lane | Code-block body rendering now uses one inline-rich selectable owner per code block. |
| Build/test validation | Done with notes | Pre-integration validation is recorded below. Post-integration focused tests, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, required fast suite, and serial solution build rerun passed. First post-integration non-serial solution build failed with sample-host PDB file-access `AVLN9999` errors, then `dotnet build OpenCodeAvalonia.sln -m:1` passed. |
| Manual UI selection proof | Not run | No GUI/sample app launch was requested or run. Future implementation should report manual smoke honestly unless explicitly delegated. |
| Avalonia inline selection proof | Done headlessly | Characterization test uses real `SelectableTextBlock` `SelectionStart`, `SelectionEnd`, `SelectedText`, `SelectAll`, and `Copy()` for multiline `Text` and inline `Run`/`LineBreak` content. |
| Syntax highlighting versus plain-code fallback | No fallback used | Inline-rich selectable owner preserves representative token foregrounds; no plain-text product tradeoff was accepted. |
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

## Implementation Addendum

Implementation lane result:

- Chosen shape: internal `SelectableCodeBlockText : SelectableTextBlock` with styled `Code` and `CodeLines` inputs. This keeps Avalonia-native selection behavior, existing `TextBlock` styling semantics, and the current code-block shell/scroll container, while removing token-per-control selection fragmentation.
- Rendering: `OpenCodeControl.axaml` now keeps `MarkdownCodeBlock`, header, language label, `Copy code` button, horizontal `ScrollViewer`, and content padding, but replaces the nested `ItemsControl`/token controls with one `<controls:SelectableCodeBlockText Classes="ocaChrome codeBlockContent transcriptSelectableHitArea" ... />`.
- Syntax highlighting: the owner builds one `InlineCollection` from `CodeLines`, using `Run` foregrounds from `SyntaxTokenForegroundConverter.BrushFor(...)` and explicit `LineBreak`s between canonical `Code` lines.
- Text fidelity: canonical text comes from `Code` with normalized line endings. `CodeLines` is used only for visual token segmentation. Blank-line placeholder tokens from the syntax highlighter are not emitted as `Run(" ")`, so selected text does not gain fake spaces on blank lines.
- Edge handling: consecutive line breaks represent blank middle lines and trailing blank lines; token text preserves indentation, trailing spaces, and long-line text; selection tests normalize platform line endings for comparison.
- Scope preserved: no transcript `ScrollViewer#TranscriptScrollViewer`, `ItemsRepeater#TranscriptItems`, `NonVirtualizingStackLayout`, copy button handler, toggle handler, code-block header/shell, scroll code, or virtualization policy changes were made.

Validation results from this lane:

- passed: focused controls tests by exact filter for `SelectableTextBlockSelectionSpansMultilineTextAndInlineRuns`, `FencedCodeBlockRendersOneSelectableOwnerWithInlineSyntaxAndExactSelectableText`, `TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome`, `CodeBlockTextUsesExplicitNonClippingLineMetrics`, and `ControlScrollSurfacesReserveScrollbarGutters`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- failed twice, then isolated reruns passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed with Avalonia headless dispatcher ownership errors in unrelated controls tests (`ControlHidesTaskProgressWhenUnsupportedOrDisabled`, then `ComposerCompactSecondaryActionsPreserveOrderWhenAttachAndAgentCannotFit`). Both exact failing tests passed when rerun individually, and `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` passed.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- not run: manual GUI pointer-drag smoke, per repo/user instruction not to launch GUI/sample apps.

## Restart Resume Checkpoint

Checkpoint reason: the operator is restarting OpenCode after model token exhaustion. This section captures the current implementation state so a fresh agent can resume safely.

Task worktree and branch:

- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-multiline-selection-plan`.
- Branch: `ai/transcript-multiline-selection-plan`.
- Previous committed plan tips before implementation: `098b2b2` (`docs: plan transcript multiline selection`) and `e2937d8` (`docs: stress-test transcript multiline selection plan`).

Current changed-file set at checkpoint:

- `plans/2026-05-29-transcript-multiline-selection-plan.md`.
- `src/OpenCodeAvalonia.Controls/SelectableCodeBlockText.cs`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.XamlHelpers.cs`.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs`.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptScroll.cs`.

Implementation state:

- The code-block body no longer renders one selectable control per syntax token.
- `OpenCodeControl.axaml` now renders one `SelectableCodeBlockText` under the existing `MarkdownCodeBlock` code-body `ScrollViewer`/padding shell.
- `SelectableCodeBlockText` derives from `SelectableTextBlock`, exposes styled `Code` and `CodeLines` properties, rebuilds inline `Run`/`LineBreak` content from token lines, preserves token foregrounds through `SyntaxTokenForegroundConverter.BrushFor`, and avoids emitting blank-line placeholder tokens as selectable spaces.
- `OpenCodeControl.Styles.axaml` adds `codeBlockContent` line-height styling and broadens the transparent hit-area selector with `:is(SelectableTextBlock)` so the derived code owner keeps the hit-area behavior.
- Tests were updated away from old `codeBlockToken` visual assumptions and toward a single `SelectableCodeBlockText` code-content owner.

Validation evidence already recorded by the implementation lane:

- Focused exact controls tests passed for multiline `SelectableTextBlock` behavior, one-owner code-block rendering, existing selectable/chrome scope, code line metrics, and horizontal scrollbar gutter behavior.
- `Risk=TranscriptRendering` passed.
- `Risk=TranscriptScroll` passed.
- The solution fast suite had two unrelated Avalonia headless dispatcher ownership failures in different controls tests; each exact failing test passed in isolation, the controls-project fast suite passed, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed.
- Manual GUI pointer-drag smoke was not run.

Recommended resume steps for the next agent:

1. Reread `AGENTS.md` and reload `worktree-flow`.
2. Use the task worktree above; do not edit the protected root.
3. Run preflight: `git rev-parse --show-toplevel`, `git branch --show-current`, `git status --short --untracked-files=all`.
4. Review the nine-file changed set listed above, especially the current-state doc update, new `SelectableCodeBlockText` implementation, and tests.
5. If time allows, run an independent review lane for layout/scroll/selection-risk before final closeout.
6. Before merge/push closeout, rerun at least `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Speed!=Slow` from the current branch tip, or honestly report any skipped validation.
7. Manual UI smoke remains useful but is operator-owned unless explicitly delegated.

## Post-Integration Addendum

Integration result:

- `git fetch origin` refreshed the documented integration authority.
- `git merge origin/dev` completed cleanly using the `ort` strategy.
- Changed-in-both files were `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` and `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs`; no manual conflict marker resolution was required.
- The merged `OpenCodeControl.axaml` keeps dev's automatic startup overlay/workspace startup additions and this branch's replacement of the code-block token-control body with a single `SelectableCodeBlockText` under the existing code block `ScrollViewer` shell.
- The merged `OpenCodeControlTests.Shared.cs` keeps dev's startup/session fake capabilities and this branch's `NormalizeNewlines(...)` test helper.
- After integration, `git diff origin/dev..HEAD --name-status` shows only this task's intended nine-file branch-specific set: this plan, `docs/architecture/current-state.md`, `SelectableCodeBlockText.cs`, `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.XamlHelpers.cs`, and the three controls test files.

Post-integration validation:

- failed, then passed on serial rerun: `dotnet build OpenCodeAvalonia.sln` failed with Avalonia `AVLN9999` PDB file-access errors in `OpenCodeAvalonia.DebugHost` and `OpenCodeAvalonia.ZellijSampleHost`; `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SelectableTextBlockSelectionSpansMultilineTextAndInlineRuns|FullyQualifiedName~FencedCodeBlockRendersOneSelectableOwnerWithInlineSyntaxAndExactSelectableText|FullyQualifiedName~TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome|FullyQualifiedName~CodeBlockTextUsesExplicitNonClippingLineMetrics|FullyQualifiedName~ControlScrollSurfacesReserveScrollbarGutters"` passed 5/5.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` passed 12/12 matching controls tests.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed 15/15 matching controls tests.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed all matching projects: LspBroker 13/13, Core 16/16, Runtime 399/399, Controls 261/261, DebugHost 25/25, ZellijSampleHost 138/138.
- not run: manual GUI pointer-drag smoke, per repo/user instruction not to launch GUI/sample apps.
