# Markdown Tokenizer And Selection Expansion Plan

## Status

- Phase: precursor planning record; component research and max-confidence implementation planning are now captured by `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md`.
- Last updated: 2026-06-01.
- Current confidence: superseded for implementation routing by the Markdig max-confidence plan; this file remains evidence for the selection-boundary philosophy.
- Next action: follow `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md` for implementation.

## Goal

Move transcript Markdown rendering and selection from the current partial, hand-shaped Markdown path toward a better-defined parser/tokenizer-backed pipeline. The target selection UX is broader than the first rich-prose slice:

> Adjacent text-rendered Markdown lines in the same transcript bubble should generally be selectable through each other. Selection boundaries should come from rendered UI objects, interactivity, chrome, or non-text surfaces, not from Markdown semantics alone.

The motivating user examples are:

- heading/title followed by prose, which is now implemented for the narrow compatible case;
- prose followed by heading/title;
- heading followed by heading;
- prose, heading, prose, and list combinations that visually render as ordinary text lines;
- any other CommonMark/GFM text-only formatting combinations that are visually just adjacent text, including cases the current hand-rolled renderer does not understand yet.

The longer-term goal is not universal cross-message selection. It is a complete, predictable same-bubble text selection model for the Markdown subset this control chooses to support.

## User Direction Captured

- Headings should not be selection boundaries merely because they are headings.
- A Markdown construct should become a selection boundary only when the rendered transcript draws something other than ordinary text, adds interactive behavior, adds chrome, or becomes a distinct non-text surface.
- The analysis must eventually consider every CommonMark/GFM block and inline kind rather than only the previously implemented heading-plus-following-prose pattern.
- The current Markdown path is considered half-baked: it supports enough for AI answers but does not have a mature tokenizer/AST-driven foundation.
- The desired next research step is to evaluate a Markdown tokenizer/parser component, not to hand-write the full Markdown grammar.

## Current State

- `docs/reference/transcript-projection.md` is current truth for transcript projection and selection behavior.
- `plans/2026-05-31-rich-prose-selection-max-confidence-plan.md` records the implemented narrow Option 2 slice.
- Current rich selection support groups compatible same-bubble, link-free headings, paragraphs, and conservative simple-flat list items into `SelectableRichProseText` when they form a multi-block group.
- That rich owner is native Avalonia `SelectableTextBlock`-based, uses `Text == null`, and renders styled `Run` inlines with newline separators inside runs.
- Single safe blocks remain their original block shape.
- Code blocks remain separate through `SelectableCodeBlockText` with syntax highlighting, horizontal scroll, and exact `Copy code`.
- Links/buttons, code, quotes, horizontal rules, tool/generated-context/reasoning surfaces, non-text content, and message boundaries remain hard boundaries.
- The current renderer does not represent all CommonMark or GFM constructs with enough fidelity to classify every selection case confidently.

## Problem Statement

The current Markdown renderer mixes three concerns that should be separated:

1. **Markdown parsing/tokenizing** — deciding what the input means according to a Markdown dialect.
2. **Transcript projection** — deciding which parsed constructs become text lines, interactive controls, code surfaces, chrome, or unsupported safe text.
3. **Selection grouping** — deciding which adjacent rendered text constructs can share one native selectable owner.

Because parsing is currently partial, selection logic has to infer meaning from a small hand-shaped set of render items. That made the first rich-prose improvement intentionally conservative, but it will not scale cleanly to exhaustive Markdown patterns.

## Product Selection Rule

The desired product rule is:

> Within one transcript bubble, adjacent Markdown content may be grouped into one native selectable rich text owner when every rendered piece is ordinary text and no intervening piece draws a distinct visual, interactive, or non-text surface.

Selection boundaries should remain at:

- message boundaries;
- code blocks and any block with separate code affordances;
- links or link-bearing regions when rendered with external-open affordances or interactive behavior;
- buttons, toggles, task checkboxes, copy actions, and other interactive controls;
- quotes or callouts when they draw visual chrome;
- horizontal rules/thematic breaks;
- tables when rendered as grid/table layout rather than plain text;
- images/media/non-text surfaces;
- raw HTML or unsupported constructs unless deliberately rendered as safe text;
- tool/generated-context/reasoning surfaces;
- any construct whose layout owns scrolling, clipping, selectable subregions, or side actions separately.

Selection should not break merely because text style changes between:

- paragraph text;
- headings;
- emphasis/strong emphasis;
- strikethrough, if rendered as text decoration;
- inline code, if rendered as inline text styling only and not as a separate control;
- ordered/unordered list text when rendered as text lines without interactive controls;
- soft/hard line breaks;
- consecutive headings;
- heading/prose/list permutations that are visually adjacent text.

## Markdown Scope Framing

Markdown is not one universal product behavior. CommonMark gives a strong core, while GitHub Flavored Markdown adds important AI/developer-facing extensions and many edge cases. For this product, the likely useful target is:

- CommonMark core for standard Markdown behavior;
- selected or full GFM support only where it creates clear transcript value;
- conservative boundaries for unsupported, unknown, interactive, or specially rendered constructs.

High-value AI/dev transcript constructs:

- fenced code blocks with language tags;
- inline code;
- headings;
- paragraphs;
- ordered and unordered lists;
- emphasis and strong emphasis;
- links and autolinks;
- block quotes;
- thematic breaks;
- tables;
- task lists;
- strikethrough.

Lower-priority or policy-heavy constructs:

- raw HTML;
- images;
- footnotes;
- math;
- Mermaid or rendered diagrams;
- admonitions/callouts;
- obscure GFM edge cases that matter mainly for spec-perfect GitHub compatibility.

## Parser/Tokenizer Direction

The preferred architecture is to use a mature Markdown parser/tokenizer to produce an AST/token stream, while keeping OpenCodeAvalonia's custom Avalonia renderer.

Reasons to prefer a tokenizer/parser over a full third-party renderer:

- The control already has custom transcript layout, side actions, message rails, copy affordances, runtime/tool rows, and code block behavior.
- Code blocks need custom syntax highlighting, horizontal scroll, and exact whole-code copy.
- Links need product-specific external-open behavior and safety boundaries.
- Selection islands need native Avalonia `SelectableTextBlock` behavior and strict grouping rules.
- Host apps own shell behavior; the reusable control should keep its renderer predictable and embeddable.

The future component research should evaluate parser/tokenizer libraries, not UI renderer controls first. The research should answer:

- Which .NET Markdown parser has the best CommonMark/GFM coverage?
- Can it expose a stable block/inline AST with source order, nesting, and extension metadata?
- Can it parse GFM tables, task lists, strikethrough, autolink literals, and raw HTML distinctly?
- Can unsupported extensions be ignored or preserved as safe text without unsafe rendering?
- What dependency, license, performance, trimming/AOT, and maintenance risks does it introduce?
- Can OpenCodeAvalonia keep all Avalonia rendering and selection grouping in its own code?

Candidate research later selected Markdig as the preferred parser/AST dependency; see `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md` for the active implementation plan.

## Proposed Pipeline

The desired future pipeline is:

```text
raw Markdown text
  -> Markdown parser/tokenizer AST
  -> normalized transcript Markdown nodes
  -> render projection items
  -> selection grouping classifier
  -> Avalonia controls/native selectable owners
```

### Parser/tokenizer AST

External library output. Should represent CommonMark/GFM block and inline constructs without product UI decisions.

### Normalized transcript Markdown nodes

OpenCodeAvalonia-owned data model that shields the renderer from third-party AST churn. It should preserve:

- source order;
- block kind;
- inline kind;
- text content;
- link targets and titles;
- list type, nesting, and task-list state;
- code fence info string/language;
- table structure if supported;
- raw HTML/unknown nodes as safe unsupported nodes;
- enough source/span identity for tests and future diagnostics when available.

### Render projection items

Current concepts such as heading, paragraph, list item, code block, quote, link, rule, and unsupported safe text should come from normalized nodes rather than ad hoc parsing.

### Selection grouping classifier

One narrow classifier should decide whether adjacent rendered items can join one selectable owner. Avoid pattern-specific code like `heading + paragraph` whenever a general text-line rule works.

Suggested shape:

```text
CanJoinSelectionIsland(previous, current, context)
  returns true only when both render as ordinary text in the same bubble
  and no visual/interactive/non-text boundary intervenes.
```

This classifier should operate on renderer-owned facts such as `RendersAsTextLine`, `HasInteractiveSurface`, `HasVisualChrome`, `OwnsScroll`, and `RequiresSeparateCopyAction`, not raw Markdown names alone.

## Classification Draft

This table is a draft for future investigation. It should be validated against the chosen parser and actual renderer behavior before implementation.

| Markdown construct | Likely render behavior | Likely selection behavior |
| --- | --- | --- |
| Paragraph | Text line(s) | Join through adjacent text lines. |
| ATX heading | Styled text line | Join through adjacent text lines. |
| Setext heading | Styled text line | Join through adjacent text lines. |
| Emphasis/strong | Inline text style | Join within same rich text owner. |
| Strikethrough | Inline text decoration | Join if rendered as text decoration. |
| Inline code | Inline text style | Join if rendered as inline text, boundary only if promoted to a separate control. |
| Soft line break | Text newline/wrap | Join. |
| Hard line break | Explicit text line break | Join. |
| Ordered list item | Text line with marker | Join if non-interactive and not specially indented/chromed. |
| Unordered list item | Text line with marker | Join if non-interactive and not specially indented/chromed. |
| Nested list | Text with indentation/layout | Investigate; likely join only when rendered as text lines inside same rich owner without complex layout. |
| Task list item | Text plus checkbox state | Boundary if checkbox is interactive or visually distinct; may join only if rendered as plain text marker. |
| Link | Styled/interactive text | Boundary by default because links own external-open behavior. Future research can consider inline selectable link text if interaction remains safe. |
| Autolink | Link-like text | Boundary if interactive. |
| Image | Non-text surface | Boundary. |
| Fenced code block | Separate code surface | Boundary; keep `SelectableCodeBlockText`. |
| Indented code block | Separate code surface | Boundary if rendered as code block. |
| Block quote | Text plus quote chrome | Boundary while quote chrome is rendered. Could join only if quote is deliberately flattened to text. |
| Thematic break | Horizontal rule | Boundary. |
| Table | Grid/table layout | Boundary if rendered as table; plain-text fallback can be selectable as text only if intentionally rendered that way. |
| Raw HTML | Unsafe/unsupported or special UI | Boundary or safe text fallback until explicit policy exists. |
| Footnote | Extension/special surface | Boundary until supported. |
| Math | Extension/special text or rendered surface | Boundary until supported. |
| Mermaid/diagram fence | Code or rendered diagram | Code boundary unless rendered diagram becomes non-text boundary. |

## Exhaustive Analysis Needed Later

The future investigation should enumerate every block and inline kind from the chosen CommonMark/GFM parser and classify each into one of:

1. **Text-line compatible** — can join a native rich text selection island.
2. **Inline text style compatible** — can live inside a compatible text-line island.
3. **Interactive boundary** — link/button/checkbox/affordance behavior breaks the island.
4. **Visual-chrome boundary** — quote, rule, table grid, callout, or other drawn container breaks the island.
5. **Non-text boundary** — image/media/diagram or UI widget breaks the island.
6. **Code boundary** — code block owns syntax/highlight/copy/scroll behavior.
7. **Unsupported/unknown boundary** — fail closed as safe text or boundary until deliberately implemented.

The analysis should include permutations, not only individual node types:

- paragraph -> heading;
- heading -> heading;
- heading -> paragraph -> heading;
- paragraph -> list -> heading;
- list -> paragraph;
- ordered list -> unordered list;
- nested list transitions;
- task list transitions;
- inline style changes inside all text-line blocks;
- blank lines between text blocks;
- soft/hard line break behavior;
- link-adjacent text before/after link boundaries;
- quote/table/code adjacency;
- unsupported/HTML adjacency.

## Implementation Strategy

Do not implement full CommonMark/GFM support as one monolithic task. Split work into proof-gated stages.

### Stage 1 - Component Research

- Evaluate parser/tokenizer candidates.
- Compare CommonMark/GFM coverage, API shape, license, maintenance, performance, and .NET/Avalonia fit.
- Decide whether the parser is product dependency or optional/internal implementation detail.
- Produce a decision record or follow-up plan before adding dependencies.

### Stage 2 - Renderer Capability Audit

- Map current renderer behavior to CommonMark/GFM constructs.
- Identify what is currently parsed, partially parsed, flattened, ignored, or rendered as safe text.
- Add fixtures documenting current behavior before changing parser internals.

### Stage 3 - Normalized Markdown Node Model

- Add internal normalized node records if needed.
- Keep the model independent of Avalonia controls.
- Preserve enough metadata for selection grouping, code rendering, link behavior, and tests.

### Stage 4 - Parser Adapter

- Convert parser AST to normalized nodes.
- Fail closed for unsupported nodes.
- Preserve current behavior where feasible; document intentional changes.

### Stage 5 - Text-Line Selection Classifier

- Replace pattern-specific grouping with a general text-line compatibility classifier.
- Keep hard boundaries for interactive, chromed, code, non-text, unsupported, and cross-message cases.
- Prove permutations with rendered tests.

### Stage 6 - Incremental GFM Features

- Add high-value GFM support in separate slices: tables, task lists, strikethrough, and autolink literals.
- Each feature must define rendering, interaction, selection boundary, and copy behavior.

### Stage 7 - Manual And Accessibility Follow-Up

- Manual desktop drag/visible-highlight checks remain operator-owned unless explicitly delegated.
- Formal accessibility validation remains separate and should not be claimed by parser/selection tests alone.

## Simplicity Guardrails

- Do not hand-write a full Markdown parser unless research proves all parser options are unacceptable.
- Do not import a full Markdown UI control unless it can preserve OpenCodeAvalonia's custom transcript layout, code surfaces, link affordances, and native selection grouping.
- Do not broaden selection across message boundaries.
- Do not merge code blocks into prose selection islands.
- Do not make links selectable-through until interaction/copy/open behavior is deliberately designed and tested.
- Do not turn unsupported Markdown into current product promises.
- Do not add custom selection engines, overlays, or global selection aggregation to solve Markdown grouping.
- Keep parser dependency hidden behind internal projection seams so it can be replaced later.

## Acceptance Criteria For Future Work

- A selected parser/tokenizer choice is documented with license, coverage, API, and risk rationale.
- Current Markdown support is audited against CommonMark/GFM constructs.
- Unsupported constructs are explicitly classified and fail closed.
- Text-line-compatible constructs can join one native `SelectableTextBlock`-based rich owner in same-bubble selection islands.
- Tests cover representative permutations of headings, paragraphs, lists, inline styles, blank lines, and boundaries.
- Existing code block syntax/copy/horizontal-scroll behavior remains unchanged.
- Link and other interactive boundaries remain safe unless intentionally redesigned.
- Docs distinguish implemented current behavior from future Markdown roadmap.

## Validation Strategy For Later Implementation

- Parser adapter tests with CommonMark/GFM fixtures for every supported construct.
- Renderer projection tests for supported and unsupported constructs.
- Selection classifier unit tests for every compatibility/boundary class.
- Avalonia rendered tests for high-value permutations.
- Regression tests for code selection/copy/syntax/horizontal scroll.
- Regression tests for link affordances and hard boundaries.
- Transcript scroll tests after any rendered layout changes.
- `dotnet build OpenCodeAvalonia.sln` and fast suite after implementation slices.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Markdown parser/tokenizer choice | Resolved in follow-up plan | Markdig is selected by `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md`; this precursor plan intentionally did not select a component. |
| Full CommonMark/GFM completeness | Future scope | This plan frames the target but does not promote spec-complete rendering as immediate work. |
| Manual desktop selection proof | Not run | Manual drag/visible-highlight validation remains operator-owned until explicitly requested. |
| Full accessibility validation | Out of scope | Selection and parser work should preserve obvious accessibility affordances, but formal validation is separate. |
| Unsupported Markdown behavior | Conservative boundary | Unknown/unsupported constructs should fail closed as safe text or boundaries until implemented. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| User identified broader selection patterns | Done | User noted prose->heading, heading->heading, and other visually-adjacent text patterns should likely be selectable-through. |
| User clarified selection-boundary philosophy | Done | Boundaries should come from rendered non-text/interactive/visual surfaces, not Markdown semantics alone. |
| User raised Markdown completeness concern | Done | Current renderer is considered partial; future decisions need a parser/tokenizer-backed basis. |
| Parser/tokenizer direction captured | Done | Plan records preference for tokenizer/parser plus custom Avalonia renderer. |
| Component research | Done in follow-up | Markdig research and max-confidence implementation planning are captured by `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md`. |
| Implementation | Pending | No code changes are included in this planning slice. |
