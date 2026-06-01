# Markdown Selection Tokenization Maximization Plan

## Status

- Phase: conservative first implementation slice in progress; code/docs changed and focused validation passed, pending review/handoff.
- Last updated: 2026-06-01.
- Current confidence: high after six initial investigation lanes plus six max-confidence review lanes plus focused implementation validation for the first slice. Manual desktop visible-highlight proof remains separate.
- Next action: review the first slice, then run broader validation/handoff as directed without broadening beyond rendered ordinary text-line grouping.

## Goal

Maximize transcript Markdown text selection while keeping selection native Avalonia and island-scoped.

The product rule promoted by the user is:

> Adjacent same-bubble Markdown lines should be selectable through each other whenever the rendered transcript does not draw an actual visual boundary, add interactivity, add chrome, or switch to a distinct non-text/code/scrolling surface.

This plan follows the now-landed Markdig renderer and makes the selection question exhaustive over the current Markdig token space rather than special-casing only heading/prose/list combinations.

## Explicit Non-Goals

- Do not add a custom cross-control/global selection engine.
- Do not add parent pointer forwarding, overlay selection, synthetic selection ranges, or custom clipboard aggregation.
- Do not merge selection across normalized message boundaries.
- Do not merge through tool/detail/generated-context/reasoning/file/child-session/action surfaces.
- Do not use a third-party Markdown UI control, browser/WebView, HTML renderer, or Avalonia Pro Markdown control.
- Do not make raw HTML, images, Mermaid, math, or unsafe links active while broadening selection.
- Do not broaden public/Core contracts or expose Markdig types.

## Authority Inputs

- `AGENTS.md`: WSL worktree flow, multi-agent planning, validation wording, product boundary, manual UI launch limits.
- `docs/reference/transcript-projection.md`: current transcript projection and native selection-island truth.
- `docs/reference/control-contract.md`: host-facing control/runtime contract wording.
- `docs/architecture/current-state.md`: current implementation truth.
- `plans/2026-05-31-transcript-selection-regression-investigation.md`: native-selection pivot evidence.
- `plans/2026-05-31-rich-prose-selection-max-confidence-plan.md`: original compatible rich-prose selection slice.
- `plans/2026-06-01-markdown-tokenizer-selection-expansion-plan.md`: user-promoted rendered-boundary selection philosophy.
- `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md`: landed Markdig parser/rendering implementation plan and acceptance criteria.

## Read-Only Investigation Lanes

The user explicitly requested subagents. Six useful read-only investigation lanes were completed, plus one replaced Avalonia lane that returned no substantive research.

| Lane | Task/session | Lens | Material outcome |
| --- | --- | --- | --- |
| 1 | `session-id-0576` | Current code and selection architecture | Current selection is controlled by `OpenCodeTextBlockViewItem.CreateSelectableRenderBlocks(...)`; native selection boundaries are separate `SelectableTextBlock` owners/templates. |
| 2 | `session-id-0575` | Markdig token/AST taxonomy | Current pipeline is CommonMark plus pipe tables, task lists, strikethrough, and autolinks with HTML disabled. Most inline styling is text-compatible; links/actions, code, tables, quote chrome, rules, and unsupported/chromed fallbacks are boundaries. |
| 3 | `session-id-0570` | Avalonia native selection mechanics | `SelectableTextBlock` selection is one-owner only; selection spans text/runs inside one owner but not sibling controls. Maximization means fewer/larger compatible native owners, not custom coordination. |
| 4 | `session-id-0573` | Grouping model | Use a linear rendered-surface token stream with explicit boundary facts; group contiguous ordinary prose-line tokens into one `SelectableRichProseText`. |
| 5 | `session-id-0572` | Test/proof matrix | Existing headless tests cover rich-prose grouping and code selection; gaps remain for soft/hard breaks, blank lines, ordered/task/nested list expansion, quote/table/link/fallback boundaries, and manual visible highlight. |
| 6 | `session-id-0571` | Product/security/API boundaries | Selection broadening can stay internal to Controls if public contracts do not change; link/open, unsafe content, raw HTML/image/media policy, and manual-proof wording must remain honest. |
| Superseded | `session-id-0574` | Original Avalonia lane | Returned no actionable research and was replaced by lane 3. |

## Max-Confidence Review Lanes

| Lane | Task/session | Lens | Material outcome |
| --- | --- | --- | --- |
| 1 | `session-id-0569` | Product/user outcome and scope | No human decision needed; default blank lines to rendered output, not source Markdown; keep nested/loose lists fail-closed until visible fidelity exists. |
| 2 | `session-id-0568` | Controls architecture and integration fit | Add internal facts, bind message ids late, keep grouping within transcript text blocks, and resolve single-block/rich-inline tension by allowing rich owner use when inline styling requires it. |
| 3 | `session-id-0567` | Markdown/token edge cases and fallback failure modes | Fallback/truncation/unknown/link-overflow provenance must exist before broad grouping; entity handling needs explicit proof. |
| 4 | `session-id-0566` | Validation and proof quality | Use exhaustive classifier/source tests plus representative exact headless selection/copy tests; broaden `Risk=TranscriptScroll` when grouping affects row height/wrapping/realization. |
| 5 | `session-id-0565` | Security, privacy, external-open, and public contracts | Accepted `http`/`https`/`file`/Windows/relative targets all remain link-action boundaries; images with accepted-looking targets must stay inert. |
| 6 | `session-id-0564` | Sequencing, hidden coupling, and partial delivery | Move fallback classification ahead of broadening, default first implementation to one `\n` between ordinary rendered blocks, and defer rich inline styling unless needed for selection. |

## Human Decisions

None for the conservative implementation path.

The following remain explicit future product decisions, not blockers for this plan: link-through/inline-link interaction redesign, live images/media, raw HTML rendering, live Mermaid/math rendering, exact source-blank-line preservation beyond rendered output, and cross-control/global selection.

## Defaults Locked By Max-Confidence Review

- **Fallback facts before grouping:** over-budget, parser-fallback, inline-truncation, unknown-extension, unsafe/chromed fallback, and link-budget-overflow provenance must be explicit internal classification data before any broader “ordinary paragraph joins” rule is enabled.
- **Blank-line policy:** default to the rendered output, not the raw Markdown source. Use one selectable `\n` between adjacent ordinary rendered text surfaces; use `\n\n` only when the renderer intentionally draws an empty ordinary text line. Lock the exact selected/copied text in tests.
- **Nested and loose lists:** do not join these cases until visible depth, indentation, markers, and continuation lines are represented as ordinary selectable text. Child code/table/quote/rule/link-action surfaces split even inside lists.
- **Task lists:** current read-only `[x]`/`[ ]` markers are ordinary text and may join. Any future checkbox/glyph/control promotion makes them boundaries.
- **Single ordinary blocks:** plain single blocks may stay on the existing simple templates, but any single block that needs rich inline runs should be allowed to render through the rich native owner instead of losing style fidelity.
- **Rich inline styling:** not required for the first selection-maximization slice. Flattened inline text can remain selectable; any later styling must stay native text runs and avoid chip/control chrome.
- **Grouping scope:** keep grouping inside one `OpenCodeTranscriptBlockViewItem.RenderedTextBlocks`. Do not group above the text-part flush boundary, across non-text parts, or across messages.
- **External opens:** every accepted target that creates an open affordance remains a boundary, including `http`, `https`, `file`, Windows drive paths, and relative/path-like targets. Accepted-looking image targets still do not create image/open actions unless a future product decision changes image policy.

## Current Implementation Facts

- Markdown parsing is internal to `OpenCodeAvalonia.Controls` and uses Markdig with `.DisableHtml()`, `.UsePipeTables()`, `.UseTaskLists()`, `.UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)`, and `.UseAutoLinks()`.
- The current block/view taxonomy is `Paragraph`, `Heading`, `Quote`, `ListItem`, `CodeBlock`, `HorizontalRule`, `Table`, and `SelectableProseIsland`.
- Current rich-prose grouping is conservative: only link-free headings, paragraphs, and simple flat list items enter a pending prose island.
- `SelectableRichProseText` is already the correct native primitive: it subclasses `SelectableTextBlock`, sets `Text = null`, emits top-level `Run` inlines, and uses newline characters in runs for logical block separation.
- `SelectableCodeBlockText` already proves the same native-owner principle for code: one selectable owner with syntax-colored token `Run`s and internal line breaks.
- The XAML template creates separate selection owners/templates for prose islands, single paragraphs, headings, quotes, list items, tables, code blocks, and link buttons.
- Native Avalonia selection cannot span sibling `SelectableTextBlock` controls. Selection maximization must happen by grouping all compatible text into one owner before XAML template boundaries are created.

## Core Design Conclusion

Move from **Markdown-kind grouping** to **rendered-surface grouping**.

Selection grouping should not ask "is this a heading/list/paragraph?" first. It should ask whether the next rendered surface is ordinary text in the same message bubble and whether anything between the current and next surface creates a real boundary.

Recommended internal facts:

| Fact | Meaning |
| --- | --- |
| `RendersAsOrdinaryTextLine` | The rendered output is selectable textual content, possibly styled, with no separate chrome/action/control. |
| `HasInteractiveSurface` | The rendered output owns a button, link action, checkbox, toggle, or other input target. |
| `HasVisualChrome` | The rendered output draws a quote/callout container, border, background, rule, label, card, or other boundary surface. |
| `OwnsScroll` | The rendered output has its own horizontal/vertical scrolling or clipping region. |
| `RequiresSeparateCopyAction` | The rendered output has narrower copy semantics, such as code-block copy. |
| `IsCodeSurface` | The rendered output is a fenced/indented code block with syntax/copy/no-wrap behavior. |
| `IsTableSurface` | The rendered output is a bounded table/no-wrap monospaced table surface. |
| `IsUnsupportedBoundary` | The rendered output is an unsupported/labeled fallback surface rather than literal ordinary text. |
| `IsMessageOrPartBoundary` | The rendered output crosses a normalized message, non-text part, or transcript structural boundary. |

Only adjacent same-bubble surfaces where every boundary fact is false and `RendersAsOrdinaryTextLine` is true can join one native selection island.

## Exhaustive Block Classification

Classification is by rendered output, not Markdown syntax alone.

| Markdown/Markdig block | Selection classification | Rationale and required behavior |
| --- | --- | --- |
| `MarkdownDocument` | Boundary/root only | The document is the per-message parse root, not selectable content. Never crosses message boundaries. |
| `ParagraphBlock` | Join when no accepted link/action/chromed fallback | Plain paragraph output is ordinary text. Inline style changes do not split selection. |
| ATX/setext `HeadingBlock` | Join | Heading font size/weight is style only. It should join with paragraphs, lists, other headings, soft/hard breaks, and other ordinary text. |
| `ListBlock` | Container only | The list itself is structural; classification belongs to emitted text lines and child surfaces. |
| Flat unordered `ListItemBlock` | Join | Bullet marker plus text is ordinary selectable text when rendered as text. |
| Flat ordered `ListItemBlock` | Join | Numeric marker plus text is ordinary selectable text, including non-`1` starts and consecutive ordered items. |
| Flat task `ListItemBlock` | Join if marker is plain text | Current task list marker is inert `[x]`/`[ ]` text. It should join unless promoted to an interactive checkbox/glyph control. |
| Nested list item | Join if depth is represented as text/indent inside one owner and children are ordinary text | Preserve depth/marker as text or styled runs. Child code/table/quote/link-action surfaces still split. Current renderer must first preserve list depth enough to avoid misleading output. |
| Loose/multi-paragraph list item | Join for prose-only continuations | Multiple paragraphs inside a list can still be ordinary text if rendered as marker/continuation lines in one island. Child code/table/quote/rule/link-action surfaces remain boundaries. |
| `QuoteBlock` | Boundary while quote/callout chrome is drawn | Current quote/callout renders with border/background/italic container. That visible chrome is a real boundary even if the text inside is selectable. |
| GitHub callout syntax inside quote | Boundary | `[!NOTE]`, `TIP`, `IMPORTANT`, `WARNING`, and `CAUTION` normalize into quote/callout surface with chrome. |
| `ThematicBreakBlock` | Boundary | Horizontal rule is visual non-text separator. |
| `FencedCodeBlock` | Boundary | Code surface owns syntax highlighting, no-wrap layout, horizontal scroll, language label, and `Copy code`. |
| Indented `CodeBlock` | Boundary | Same code-surface behavior without language label. |
| `Table` / pipe table | Boundary as currently rendered | Current table owns bordered/no-wrap/horizontal-scroll monospaced surface. Selection within the table may be native, but selection should not pass through the table surface. |
| `TableRow`/`TableCell` | Internal to table boundary | Table-internal text can be one selectable owner inside the table surface, but it does not join surrounding prose. |
| Link-reference definitions | Non-visual metadata | Definitions do not render as content. Reference-link uses classify as links. |
| Raw HTML block | Join only if deliberately rendered as literal ordinary text; boundary if labeled unsupported/chromed fallback | `.DisableHtml()` prevents live HTML. If visible output is just literal text with no chrome, the visual-boundary rule allows joining. If output becomes an unsupported box/label, it is a boundary. |
| Image block-like content | Join only as inert ordinary text placeholder; boundary if rendered as image/media/open surface | No fetch/decode/cache. Placeholder text can join only when it is visually ordinary text. |
| Mermaid/math fenced code | Boundary | Fences stay on the code-block path. No diagram/TeX rendering. |
| Footnote definitions | Literal/join today if not parsed; boundary if future footnote section/actions are rendered | Footnotes are not currently enabled. If enabled with refs/backrefs/section chrome, they become boundaries unless explicitly flattened to ordinary text. |
| Emoji/shortcodes | Join when rendered as text | Unicode emoji and literal shortcodes are ordinary text; a future emoji image/control would be a boundary. |
| Unknown extension/custom block | Join only if safe ordinary-text fallback; otherwise boundary | Unknown content must stay visible and inert. Do not silently drop. |
| Over-budget/parser fallback | Boundary by default | Fallback represents a safety mode. It can still be selectable, but should not merge with adjacent parsed surfaces unless a future proof makes that safe. |

## Exhaustive Inline Classification

Inline content should usually stay inside the current prose-line owner. It should split only when it creates actions, controls, or unsupported/chromed fallback.

| Markdig inline/token | Selection classification | Notes |
| --- | --- | --- |
| `LiteralInline` | Join | Plain text, escaped punctuation, and Unicode emoji. |
| `HtmlEntityInline` | Join | Entity text is ordinary text. Implementation should explicitly render decoded/transcoded entity text instead of relying on `ToString()`. |
| `CodeInline` | Join | Inline code is a styled run, not a code-block surface. Use monospace/background only if it remains native text, not a control chip. |
| `EmphasisInline` `*`/`_` | Join | Style only. |
| Strong emphasis `**`/`__` | Join | Style only. |
| Strikethrough `~~` | Join | Style/text decoration only. |
| Soft `LineBreakInline` | Join | Render as newline text or wrapping inside the same owner. |
| Hard `LineBreakInline` | Join | Visible line break is not a separate control boundary. Keep current avoidance of `LineBreak` in rich prose unless re-proven safe. |
| `LinkInline` accepted target | Boundary for now | Current renderer appends label text and creates separate external-open buttons. The button row is interactive chrome, so the whole link-bearing block remains a boundary. |
| `LinkInline` unsafe/unsupported target | Join as inert text if no action/chrome is created | Unsafe target stays visible text only. If no button is emitted, visual-boundary rule allows joining. |
| `LinkInline.IsImage` | Join as inert text placeholder only if visually ordinary | Boundary if future behavior renders media preview, image box, or host-open action. |
| Markdig `AutolinkInline` angle autolinks | Join if inert; boundary if accepted open action is added | Current renderer does not create link affordances for this separate node. If parity later adds buttons, classify like links. |
| AutoLinks extension bare URLs as `LinkInline` | Boundary when open affordance is emitted | Same as accepted links. |
| `HtmlInline` | Join only as literal text | No live HTML. Boundary if unsupported labeled/chromed fallback. |
| `TaskList` inline marker | Join when `[x]`/`[ ]` text | Boundary only if promoted to checkbox/glyph/control. |
| Footnote link inline | Literal/join today; boundary if future interactive ref/backref is rendered | Do not add inline footnote buttons without a separate design. |
| Emoji inline if extension is enabled later | Join | Text/Unicode output only. |
| Parser bookkeeping/delimiter inlines | Internal/fallback | Should resolve to text/link/emphasis or visible literal fallback; never silently drop. |
| Unknown inline extension | Join only if visible ordinary text fallback | Boundary if rendered as unsupported/chromed fallback. |

## Selection Permutation Matrix

These should become selectable through each other when all involved surfaces classify as ordinary text:

| Sequence | Target behavior |
| --- | --- |
| paragraph -> paragraph | One native prose island. |
| paragraph -> heading | One native prose island. |
| heading -> paragraph | One native prose island. |
| heading -> heading | One native prose island. |
| heading -> paragraph -> heading | One native prose island. |
| paragraph -> unordered list -> paragraph | One native prose island when list markers are text. |
| paragraph -> ordered list -> paragraph | One native prose island when list markers are text. |
| ordered list -> unordered list | One native prose island when both are ordinary text lines. |
| task list -> paragraph/list | One native prose island while task markers are inert text. |
| nested list text -> surrounding prose | One native prose island after list depth is preserved as ordinary text/indentation. |
| loose list paragraph continuations -> surrounding prose | One native prose island if continuations render as ordinary text lines. |
| soft break/hard break inside paragraphs/lists/headings | Stay inside the same owner. |
| blank line between ordinary text blocks | Use rendered-output policy: one selectable newline between adjacent ordinary rendered text surfaces; two newlines only when an empty ordinary text line is intentionally rendered. |
| emphasis/strong/strike/inline code/style changes | Stay inside the same owner. |
| unsafe link/image/html/math literal text -> ordinary prose | Can join if rendered literally with no action/chrome. |

These remain boundaries:

| Sequence | Boundary reason |
| --- | --- |
| prose -> accepted link action row -> prose | External-open buttons are interactive chrome. |
| prose -> code block -> prose | Code owns syntax/copy/no-wrap/horizontal scroll. |
| prose -> table -> prose | Table owns bounded no-wrap/horizontal scroll/chrome. |
| prose -> quote/callout -> prose | Quote/callout chrome is visible boundary. |
| prose -> horizontal rule -> prose | Rule is non-text visual separator. |
| prose -> unsupported labeled fallback -> prose | Unsupported fallback surface should fail closed. |
| markdown text part -> non-text part -> markdown text part | Normalized part boundary. |
| message -> message | Message boundary and separate native owners. |
| transcript text -> tool/detail/reasoning/generated-context/file/child-session | Distinct transcript surfaces and/or interactivity. |

## Proposed Implementation Shape

### Stage 1 - Add explicit rendered-surface and fallback classification

- Add internal selection/rendering facts to the Controls-layer Markdown projection model.
- Avoid broadening by `OpenCodeTextBlockKind` alone.
- Preserve existing public APIs and host contracts.
- Classify link-bearing, code, table, quote/callout, rule, unsupported/chromed fallback, and part/message boundaries explicitly.
- Classify parser fallback, over-budget fallback, inline truncation, unknown extensions, unsafe/chromed fallback, and link-budget overflow before broadening any grouping rule.

Exit criteria:

- Unit tests can assert why each block joins or does not join without inferring only from block kind.
- Fallback/truncation/unknown provenance cannot accidentally look like an ordinary joinable paragraph.
- Existing behavior remains unchanged before broadening.

### Stage 2 - Broaden ordinary text-line grouping

- Replace `IsSafeSelectableTextLine(...)` with a classifier such as `CanJoinSelectionIsland(...)` over rendered-surface facts.
- Allow ordinary text-line permutations across headings, paragraphs, ordered/unordered lists, read-only task markers, soft/hard breaks, the locked rendered-output blank-line policy, inline style changes, and safe literal fallback text.
- Keep accepted link action blocks as boundaries while current external-open buttons remain separate controls.
- Keep plain single ordinary text blocks as their existing shape unless consistency or tests favor always using `SelectableRichProseText`; route single blocks that need rich inline runs through the rich native owner rather than losing style fidelity.

Exit criteria:

- Source/rendered-item tests cover the full matrix above.
- Native headless drag/copy tests prove selection across representative multi-line/multi-style islands.

### Stage 3 - Preserve list fidelity before joining complex cases

- Preserve list depth/indentation and loose-list continuation identity before joining nested or multi-paragraph list content.
- Treat read-only task markers as text, not checkboxes.
- Keep nested/loose list joining disabled until selected/copied text visibly preserves indentation, marker, and continuation fidelity.

Exit criteria:

- Nested, mixed, ordered-start, loose, and task-list tests prove selected text is readable and not misleading.
- Child code/table/quote/rule/link-action surfaces still split list content.

### Stage 4 - Rich inline styling inside one owner

- Move more inline style data into `SelectableRichProseText` runs where useful: emphasis, strong, strikethrough, inline code, heading levels, list/task markers, and literal HTML/entity text.
- Continue using top-level `Run` inlines and newline characters in run text unless `LineBreak` is separately re-proven safe in project templates.
- Coalesce adjacent same-style runs to keep layout/performance bounded.
- Treat this as optional late scope for selection maximization; do not block text-selection grouping on polished inline style rendering unless the implementation intentionally changes inline visuals.

Exit criteria:

- Styled inline changes do not create new native selection owners.
- Headless selection/copy returns expected text through mixed styles.

### Stage 5 - Boundary proof and docs

- Add tests that code, tables, quote/callout chrome, accepted link buttons, horizontal rules, unsupported/chromed fallbacks, non-text parts, and message boundaries remain boundaries.
- Update `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md` only when product behavior changes.
- Keep manual desktop visible-highlight proof honestly reported separately from headless proof.

Exit criteria:

- Docs match the implemented behavior.
- Validation passes and local task-branch commit exists.

## Test And Validation Matrix

Recommended automated additions:

| Area | Proof |
| --- | --- |
| Heading/paragraph/list permutations | Renderer + headless `SelectedText`/clipboard tests. |
| Soft/hard breaks | Renderer tests for newline text plus headless drag/copy. |
| Blank-line policy | Explicit source-level expected text policy, then headless selection. |
| Ordered lists | Prefix/order tests including non-`1` starts. |
| Task lists | Read-only marker text joins ordinary prose. |
| Nested/mixed/loose lists | Preserve indentation/continuation and split only at child hard surfaces. |
| Inline styles | Emphasis/strong/strike/inline code/entities do not split native owner. |
| Unsafe links/images/raw HTML/math literals | Visible inert text and no open/fetch/execute behavior; join only if ordinary text. Include `HtmlEntityInline` decoded/transcoded text proof. |
| Accepted Markdown links/autolinks | Link-bearing block remains boundary while external-open button exists. Cover `http`, `https`, `file`, Windows drive paths, and relative/path-like targets. |
| Image targets | Images with accepted-looking `https`, `file`, Windows, or relative targets still render inert placeholder text and do not create external-open affordances. |
| Quote/callout | Quote text selectable within quote, but quote surface does not join surrounding prose. |
| Code blocks | Existing code syntax/copy/horizontal-scroll tests remain green plus boundary adjacency proof. |
| Tables | Table selectable internally and exact text copied; table does not join surrounding prose. |
| Horizontal rules | Rule splits ordinary text islands. |
| Fallback/over-budget | Visible selectable fallback; no accidental join unless deliberately classified ordinary. |
| Inline truncation/link overflow/unknown extensions | Visible fallback/provenance exists and cannot be misclassified as complete ordinary prose. |
| Non-text part/message boundary | No grouping across normalized part or message boundaries. |

Required implementation validation later:

- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` if grouping changes row height, wrapping, realized item count, list/table/code layout, scroll anchoring, or scroll surfaces.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` if implementation touches link/open/copy action rows, button visibility, message-action clusters, or external-open affordances.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `git diff --check` and changed-file conflict-marker scan.

Manual validation later:

- Drag-select across heading/prose/list/task/nested-list ordinary text and verify continuous visible highlight.
- Drag-select across soft/hard breaks and blank lines.
- Drag from prose into link button/code/table/quote/rule/message boundary and verify selection does not incorrectly include the boundary surface.
- Verify copied text order and line breaks on the target desktop platform.

## Risks And Guardrails

| Risk | Guardrail |
| --- | --- |
| Accidentally treating links/buttons as ordinary text | Keep accepted link targets boundary-classified until link interaction is redesigned. |
| Making unsafe/raw content look active | Keep HTML/images/math/Mermaid inert; only literal ordinary text can join. |
| Losing list nesting fidelity | Preserve depth/indentation before grouping nested/loose lists. |
| Native selection regresses or hangs | Keep one `SelectableTextBlock` owner, `Text = null`, top-level `Run`s, newline text separators, and no custom pointer forwarding. |
| Performance degradation from huge inline islands | Keep parse/render budgets and coalesce adjacent same-style runs. |
| Overclaiming proof | Separate headless source/selection proof from manual desktop visible-highlight proof and formal accessibility validation. |
| Public API creep | Keep all classification and Markdig/token data internal to Controls. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual desktop drag-selection/visible-highlight proof | Not run | Operator-owned unless explicitly delegated; agents must not launch GUI smoke by default. |
| Formal accessibility validation | Out of scope | Preserve obvious accessibility affordances; formal pass remains post-RC/separate. |
| Cross-control/global selection | Rejected for this plan | Would require custom selection engine or third-party document control. |
| Link-through selection | Deferred | Current external-open buttons create interactive chrome; future inline-link design needs separate proof. |
| Live image/Mermaid/math/raw HTML rendering | Out of scope | Requires future product/security/host-resource policy decision. |
| Exact one-newline vs two-newline blank-line policy | Defaulted | Use one selectable newline between adjacent ordinary rendered text surfaces; use two only when the renderer intentionally draws an empty ordinary text line. Lock exact selected/copied text in tests. |
| Nested/loose list visual indentation policy | Defaulted | Keep nested/loose list joining disabled until readable indentation, markers, and continuation lines are represented and tested. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| Markdig rendering landed | Done | `origin/dev` contains `f28c7f6 feat: render markdown with markdig`. |
| Selection maximization worktree created | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-selection-tokenization-investigation` on `ai/selection-tokenization-investigation`. |
| Multi-agent investigation | Done | Six useful read-only lanes plus one superseded lane; no product files mutated by subagents. |
| Synthesis plan artifact | Done | This file. |
| Max-confidence review | Done | Six read-only review lanes found no human-decision blocker; conservative defaults were synthesized into this plan. |
| Conservative first implementation slice | Done | Added internal rendered-surface facts, fallback/truncation/link-overflow provenance, facts-driven grouping, ordered/task list ordinary joining, and boundary tests. |
| Product implementation | Partial | First conservative code slice is implemented; later rich inline styling, complex nested/loose list fidelity, and broader validation/handoff remain separate. |
| Focused validation | Done | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"` and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed in this worktree on 2026-06-01. |
| Docs current-state/reference updates | Done for first slice | Updated `docs/architecture/current-state.md` and `docs/reference/transcript-projection.md` for facts-driven grouping, ordered/task joining, and retained boundaries. |

## Implementation Handoff

Start implementation in a new focused pass from this task branch/worktree unless it has been pushed/closed out. The first code change should introduce explicit rendered-surface classification while preserving current behavior, then broaden grouping in small proofable steps. Keep code/table/link/quote/rule/message boundaries intact until a specific later decision changes one of those boundaries.
