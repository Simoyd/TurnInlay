# Markdig Markdown Rendering Max-Confidence Plan

## Status

- Phase: review needs-changes fixes applied locally; awaiting coordinator review/handoff lane decision.
- Last updated: 2026-06-01.
- Current confidence: high for choosing Markdig and for the staged architecture; implementation confidence is high for this first Controls-layer parser/rendering slice after build, risk tests, fast-suite validation, and focused post-review regression validation passed.
- Next action: coordinator review of the local needs-changes fixes, then decide whether to add more table/callout visual polish before the separate handoff commit lane.

## Goal

Replace the current partial hand-shaped Markdown parser with a Markdig-backed parser/AST pipeline while keeping all rendering, interaction, selection grouping, safety policy, and Avalonia controls owned by OpenCodeAvalonia.

The target is not unlimited Markdown/HTML/browser parity. The target is:

> Render everything a coding LLM would reasonably output naturally in an ADE transcript, and safely preserve or visibly fall back for everything else.

Natural coding-LLM Markdown means CommonMark plus high-value GitHub-Flavored Markdown and developer-chat conventions: prose, headings, lists, code fences, inline styles, links, tables, task lists, quotes/callouts, footnotes/citations, emoji text, and safe recognition/fallback for image, math, and diagram syntax.

## Explicit Non-Goals

- Do not build a Markdown editor.
- Do not use `Markdown.ToHtml()`, HTML sanitization as a renderer, WebView, browser/document surface, JS parser/renderer, native parser, or third-party Markdown UI control.
- Do not expose Markdig types through `OpenCodeAvalonia.Core`, public control APIs, transcript snapshots, host contracts, or runtime contracts.
- Do not execute raw HTML, scripts, styles, event handlers, iframes, forms, SVG, Mermaid, TeX, media embeds, or remote resource loads.
- Do not fetch remote images or resources from transcript rendering.
- Do not add custom transcript selection engines, overlay selection, pointer forwarding, or cross-message/global selection aggregation.
- Do not merge code blocks, links/actions, tables, media, or chromed callouts into prose selection islands unless a later focused proof explicitly accepts that tradeoff.

## Authority Inputs

- `AGENTS.md`: product boundary, worktree flow, validation, docs/current-state obligations, UI/manual-smoke limits.
- `plans/2026-06-01-markdown-tokenizer-selection-expansion-plan.md`: user-promoted tokenizer/parser and text-line selection direction.
- `docs/reference/transcript-projection.md`: current transcript projection and native selection island truth.
- `docs/reference/control-contract.md`: current Markdown feature wording and public control contract.
- `docs/architecture/product-boundary.md`: control-first reusable foundation; host owns shell, resource policy, external tools, and workflow.
- Markdig research result: Markdig is the preferred managed .NET parser/AST library; avoid renderer/control packages and native/JS parser boundaries.
- Avalonia rules: keep renderer/control behavior native Avalonia, avoid WPF assumptions, use existing project patterns over generic framework preferences.

## Max-Confidence Review Lanes

| Lane | Task/session | Lens | Material outcome |
| --- | --- | --- | --- |
| 1 | `session-id-0582` | Product/user outcome and Markdown feature scope | Default to CommonMark + core GFM for natural LLM output; treat “anything” as finite render-plus-fallback scope. |
| 2 | `session-id-0581` | Architecture/control contracts/selection fit | Keep Markdig behind internal Controls adapter; do not leak AST; keep native selection island gate. |
| 3 | `session-id-0580` | Security/privacy/host-boundary risk | Raw HTML/images/Mermaid/math must be inert or host-gated; add budgets; avoid broad unsafe link schemes. |
| 4 | `session-id-0579` | UX/accessibility/performance/streaming | Preserve code block behavior, avoid `LineBreak` in rich prose, add streaming/cache/large-message caps and headless rendered proof. |
| 5 | `session-id-0578` | Sequencing/validation/docs/handoff | Stage dependency -> adapter -> model -> renderer -> selection -> docs; run fast suite and transcript risk groups later. |
| 6 | `session-id-0577` | Dependency/package/Markdig pipeline | Use Markdig 1.2.0 in Controls only; explicit pipeline; no `UseAdvancedExtensions()`; add BSD-2 notice. |

## Human Decisions

None for the conservative implementation path.

The plan defaults to safe native rendering and visible fallback for risky/rare constructs. A human decision is required later only if first-pass scope is expanded to include live Mermaid diagrams, rendered TeX/math, remote/local image loading, arbitrary raw HTML rendering, exact GitHub HTML parity, or broad non-HTTP executable link schemes.

## Scope Definition: “Natural LLM Markdown”

### Final supported/polished scope for this effort

These should be rendered natively, tested, documented, and considered part of the current product behavior after implementation:

| Construct | Expected rendering | Selection behavior |
| --- | --- | --- |
| Paragraphs | Styled text lines/runs. | Join adjacent compatible text surfaces. |
| ATX/setext headings | Styled text lines/runs with heading weight/size. | Join adjacent compatible text surfaces; heading alone is not a boundary. |
| Emphasis/strong | Inline style inside text owner. | Join within rich text owner. |
| Strikethrough | Inline text decoration. | Join within rich text owner. |
| Inline code | Inline monospace/chip-like text style, not a separate button/control. | Join only if native selectable rich owner remains reliable. If chip layout requires control chrome, boundary. |
| Soft/hard line breaks | Text newline/wrap using newline text in runs, not `LineBreak` in rich prose. | Join. |
| Ordered/unordered lists | Native text lines with markers and indentation. | Simple non-interactive list lines may join text islands; nested/complex layouts become boundaries unless rendered as pure text lines. |
| Task lists | Read-only task marker/glyph and text; no interactive checkbox. | Boundary by default if glyph/control is visually distinct; may join only if rendered as plain text marker. |
| Block quotes | Quote text with quote chrome. | Boundary while chrome is present. |
| GitHub alerts/callouts | Recognize `> [!NOTE]`, `TIP`, `IMPORTANT`, `WARNING`, `CAUTION`; render as quote/callout chrome. | Boundary. |
| Thematic breaks | Horizontal rule. | Boundary. |
| Fenced code blocks | Existing code-block shell: syntax inlines, horizontal scroll, language label, exact copy code. | Separate `SelectableCodeBlockText` boundary. |
| Indented code blocks | Existing code-block shell without language. | Code boundary. |
| Links | Host-routed external-open affordance using existing event/bridge path; show/tooltip real target. | Boundary by default; no inline clickable spans inside selectable prose in first pass. |
| Autolinks | Same as links after protocol policy filter. | Boundary by default. |
| Pipe tables | Native read-only table layout with alignment, bounds, and horizontal overflow handling. | Whole table boundary. Message/source copy remains exact; per-cell selection is not first-slice acceptance unless easy with native controls. |
| Footnotes | Message-scoped footnote refs and footnote block when Markdig exposes them cleanly; otherwise visible fallback without dropping content. | Boundary for footnote block/refs if interactive; text fallback may be selectable. |
| Emoji shortcodes | Unicode emoji pass-through; common shortcodes may render or remain readable text. | Join if rendered as text. |

### Recognize and safely preserve/fallback

These must parse without dropping content or creating unsafe behavior, but polished rich rendering is not required in the first implementation:

| Construct | Required behavior |
| --- | --- |
| Raw HTML blocks/inlines | Render literal/inert text or clearly marked unsupported text. No live tags, attributes, scripts, styles, iframes, forms, SVG, or event behavior. |
| Markdown images | Render alt text/title/target placeholder; no fetch/decode/cache. Optional host-open affordance only through safe link policy. |
| Mermaid/diagram fences | Keep as labeled code/source block with copy. Do not render diagrams. |
| Math inline/block/fences | Render literal/source text or labeled code-style fallback. Do not evaluate/render TeX. |
| Definition lists, abbreviations, citations, custom containers, grid tables, media, Jira links, YAML front matter, attributes | Visible safe fallback or unsupported boundary. Do not enable unless deliberately promoted. |

### Out of current scope unless explicitly promoted later

- Exact GitHub.com post-processing parity.
- Raw HTML safe-subset rendering beyond literal/inert display.
- Live Mermaid/PlantUML/Kroki/remote diagram rendering.
- TeX/KaTeX/MathJax/native formula rendering.
- Remote image loading, previews, caching, thumbnails, or media playback.
- Forge-specific mention/issue notification behavior.
- Markdown editor operations: link validation, rename, table editing, preview sync, export/import.

## Dependency Decision

Use Markdig as the parser/AST dependency.

Default package posture for implementation:

- Add `Markdig` `1.2.0` as a direct dependency to `src/OpenCodeAvalonia.Controls` only.
- Do not add `Markdig.Signed`, `Markdown.Avalonia`, `markdig.wpf`, `Neo.Markdig.Xaml`, `cmark-gfm`, `tree-sitter`, JS markdown packages, or renderer/highlighter packages as part of this effort.
- Add Markdig BSD-2 attribution to `NOTICE` or the repo’s dependency notice location.
- Keep dependency version pinned; do not use floating versions.
- Do not claim trimming/NativeAOT readiness until a separate publish/trim/AOT validation proves it.

## Markdig Pipeline Defaults

Use one immutable, reused pipeline instance inside the Controls-layer adapter. Do not build a pipeline per render.

Configure explicitly; do not use `UseAdvancedExtensions()`.

Recommended starting pipeline:

- default CommonMark parsing;
- `UsePreciseSourceLocation()` if source spans prove useful and cost is acceptable;
- `DisableHtml()` or equivalent safe handling so HTML nodes cannot become live UI;
- `UsePipeTables(...)` with header/column-count behavior chosen and tested;
- `UseTaskLists()`;
- `UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)` or the narrowest strikethrough-only option available;
- `UseAutoLinks()` with OpenCodeAvalonia’s own protocol filtering before creating external-open affordances;
- evaluate `UseFootnotes()` and `UseEmojiAndSmiley()` only after core adapter tests are stable.

Do not enable by default:

- media extension;
- diagrams extension;
- math extension;
- custom containers;
- generic attributes;
- grid tables;
- Jira links;
- YAML/front matter;
- Bootstrap/smarty pants/soft-line-as-hard-line behavior unless deliberately desired.

## Architecture Plan

### Target pipeline

```text
raw Markdown text
  -> Markdig MarkdownDocument AST
  -> internal OpenCodeAvalonia normalized Markdown nodes
  -> transcript render projection items
  -> text-surface/selection-boundary classifier
  -> native Avalonia controls/selectable owners
```

### Required seams

1. **Markdig adapter**
   - Owns Markdig references.
   - Converts Markdig block/inline nodes into internal records.
   - Converts unsupported nodes to safe unsupported/literal nodes.
   - Preserves source spans only as internal diagnostic/test metadata.

2. **Normalized Markdown model**
   - Internal to Controls.
   - Represents block kind, inline kind, source order, plain text, styled runs, link targets, list nesting, task state, table rows/cells/alignment, code fence info, quote/callout kind, and fallback reason.
   - Does not reference Avalonia controls or Markdig types.

3. **Projection renderer**
   - Converts normalized nodes into current transcript view item concepts or focused replacements.
   - Keeps code block behavior on existing `SelectableCodeBlockText` path.
   - Keeps link/open behavior on existing host-routed path.
   - Adds table/callout/task/footnote/fallback render item shapes only as needed.

4. **Selection classifier**
   - Replaces pattern-specific grouping with renderer-owned facts:
     - `RendersAsTextLine`
     - `HasInteractiveSurface`
     - `HasVisualChrome`
     - `OwnsScroll`
     - `RequiresSeparateCopyAction`
     - `IsCodeSurface`
     - `IsUnsupportedBoundary`
   - Groups only same-message, adjacent, non-interactive, non-chromed ordinary text lines into native rich text owners.

5. **Budget/fallback guard**
   - Caps source length, block count, inline span count, nesting depth, table rows/columns/cells, links, code-highlight tokens, and total cached rendered characters.
   - Falls back to plain selectable text or labeled unsupported text when budgets are exceeded.

## Implementation Stages

### Stage 0 - Dependency And Contract Prep

- Add Markdig package to Controls only.
- Add Markdig notice/license attribution.
- Confirm package restore/build after package addition.
- Update docs to state Markdig is internal implementation detail, not public API.
- Add baseline tests around current Markdown behavior before swapping parser where not already covered.

Exit criteria:

- Markdig dependency is present only where intended.
- Public API remains unchanged except documentation of behavior.
- Build succeeds.

### Stage 1 - Parser Adapter Fixtures

- Build internal Markdig adapter and normalized node model.
- Add fixture tests for every supported and fallback construct.
- Keep production renderer unchanged until adapter is proven.

Fixture matrix:

- paragraphs and blank lines;
- ATX and setext headings;
- soft/hard breaks;
- emphasis, strong, nested emphasis, escaped markers;
- strikethrough;
- inline code and escaped backticks;
- explicit links, reference links, autolinks;
- unsafe schemes and labels that spoof targets;
- image syntax;
- block quotes and alert/callout markers;
- ordered, unordered, nested, mixed, tight, loose, and task lists;
- fenced code, indented code, unclosed fences, tilde fences, info strings;
- pipe tables with alignment, malformed tables, large tables;
- horizontal rules;
- raw HTML inline/block;
- footnotes if enabled;
- emoji if enabled;
- Mermaid/math fences and inline math fallback;
- malformed/partial streaming Markdown.

Exit criteria:

- Adapter never drops unknown content silently.
- Unsupported/risky constructs produce visible safe fallback nodes.
- Markdig AST types do not escape adapter tests.

### Stage 2 - Preserve Current Rendering Through Markdig

- Route current Markdown parsing through the Markdig adapter for constructs already supported today.
- Preserve current code block, link affordance, quote, rule, list, heading, paragraph, raw fallback, ShowMarkdown=false, and SupportsMarkdown=false behavior unless intentionally documented.
- Keep current selection boundaries before adding new grouping features.

Exit criteria:

- Existing transcript rendering/scroll risk tests pass.
- No regressions in code copy/syntax/horizontal scroll.
- No regressions in link external-open requests.

### Stage 3 - Core CommonMark Rendering Completion

- Complete native rendering for CommonMark blocks/inlines in scope:
  - setext headings;
  - indented code;
  - reference links;
  - hard/soft breaks;
  - nested/tight/loose list representation;
  - robust escape/entity handling via Markdig text output.
- Add source-preserving fallback for raw HTML and unsupported nodes.

Exit criteria:

- CommonMark natural transcript constructs render predictably.
- Unsupported content remains visible/copyable.

### Stage 4 - Core GFM Rendering

- Add polished native strikethrough.
- Add task-list marker rendering as read-only transcript content.
- Add pipe table render item/template with alignment, bounds, and horizontal overflow.
- Add autolinks with strict protocol filtering.
- Add alert/callout rendering for GitHub-style blockquote alerts.

Exit criteria:

- GFM tables/task lists/strike/autolinks/alerts have rendered tests.
- Large or malformed tables fall back safely.
- Task markers do not become interactive controls.

### Stage 5 - Broader Natural LLM Fallbacks

- Add footnote rendering if Markdig support is straightforward and message-scoped behavior is clear.
- Add emoji shortcode rendering or readable fallback.
- Add math/Mermaid/image visible fallback tests and labels.
- Add link target display/tooltip/help text for spoofing clarity.

Exit criteria:

- Natural research/citation/dev-chat Markdown does not disappear or execute unsafe behavior.
- Risky constructs remain inert unless separately promoted.

### Stage 6 - Generalized Selection Classifier

- Replace heading-plus-paragraph style grouping with general text-line compatibility facts.
- Support text-line grouping for headings/prose/simple list permutations and inline style changes.
- Keep boundaries for links, code, tables, quotes/callouts, tasks when chromed, rules, images, raw HTML/fallback, tool/reasoning/generated-context surfaces, and messages.
- Continue using `SelectableRichProseText`/native `SelectableTextBlock`; do not use `LineBreak` in rich prose.

Exit criteria:

- Tests cover paragraph->heading, heading->heading, heading->paragraph, paragraph->list, list->paragraph, inline style changes, blank lines, boundaries, and unsupported adjacency.
- Code/link/table/callout boundaries remain intact.

### Stage 7 - Performance, Streaming, And Accessibility Hardening

- Replace count-only cache pressure if needed with character/node-aware bounds.
- Avoid active streaming-tail cache churn evicting stable older messages unnecessarily.
- Add large-message and table-dimension fallback tests.
- Add accessible names/help text for copy/open/fallback/table/callout affordances.
- Add keyboard/focus tests for link/open and copy controls where practical.

Exit criteria:

- Large/streaming Markdown remains bounded and responsive in tests.
- Obvious accessibility affordances are preserved or improved.

### Stage 8 - Docs And Final Validation

- Update `docs/reference/transcript-projection.md` with current Markdown rendering and selection behavior.
- Update `docs/reference/control-contract.md` to remove stale “full CommonMark/GFM out of scope” wording and document safe fallback behavior.
- Update `docs/architecture/current-state.md` because live implementation truth changes.
- Update `docs/architecture/repo-map.md` only if new paths materially change wayfinding.
- Run required validation and commit locally on task branch.

Exit criteria:

- Docs match product behavior.
- Validation is honestly reported.
- Local task-branch commit exists.

## Safety Policy Defaults

### Link policy

- Markdown-derived open actions must route through existing host-facing external-open events/bridge.
- Default actionable schemes: `http` and `https`.
- Local file/path behavior should preserve existing tested behavior only where the current product contract already promises it; otherwise render unknown/non-http schemes as inert text until host policy is explicit.
- Always expose the real target via tooltip/help/display context so LLM-provided labels cannot hide the destination.
- Reject or inert-render `javascript:`, `data:`, `vbscript:`, shell/process-like schemes, editor-command schemes, and unknown executable schemes by default.

### Raw HTML policy

- Raw HTML is not a UI description language for this control.
- Render literal/inert text or unsupported fallback.
- No script/style/event/form/iframe/svg/media behavior.

### Image/media policy

- Parse image syntax but do not fetch/render by default.
- Show alt/title/target placeholder.
- Optional host-open affordance may use safe link policy.

### Mermaid/math policy

- Recognize and label source where useful.
- Do not render diagrams/equations in this plan.
- Keep Mermaid fences on code block path with copy.

## Acceptance Criteria

- Markdig is the only Markdown parser dependency added, and only to Controls.
- Public/Core contracts do not expose Markdig.
- CommonMark + core GFM natural LLM constructs render natively or have explicit safe fallback.
- Code block syntax/copy/horizontal scroll behavior is unchanged.
- Link/open behavior remains host-routed and scheme-filtered.
- Tables are rendered as bounded native read-only table surfaces or safely fall back when malformed/oversized.
- Task lists are non-interactive unless a later product decision changes that.
- Raw HTML, images, Mermaid, and math do not execute, fetch, or render unsafe content.
- Text-line-compatible constructs can join native rich selection islands; interactive/chromed/code/table/non-text/unsupported/message boundaries remain boundaries.
- Existing Markdown feature toggles still work: `SupportsMarkdown` and `FeatureToggles.ShowMarkdown` remain respected.
- Parser/render caches remain bounded under streaming and large messages.
- Docs reflect implemented behavior and explicitly distinguish rendered support from safe fallback.

## Validation Strategy

Write-mode implementation should run focused tests first, then broader validation.

Required later validation:

- Parser adapter fixture tests for every supported and fallback construct.
- Projection/render item tests for CommonMark and GFM nodes.
- Selection classifier tests for compatible text-line permutations and hard boundaries.
- Avalonia headless rendered tests for:
  - headings/prose/lists/rich inline selection;
  - code block syntax/copy/horizontal scroll;
  - links/autolinks and external-open requests;
  - raw HTML/image/math/Mermaid safe fallback;
  - tables/task lists/callouts;
  - ShowMarkdown=false and SupportsMarkdown=false raw fallback;
  - large-message budget fallback;
  - streaming tail updates and scroll stability.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` when table/list/code layout or streaming reflow changes scroll behavior.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `git diff --check` and conflict-marker scan.

Manual validation:

- Manual desktop drag-selection/visible-highlight proof remains not run unless explicitly delegated.
- Formal accessibility validation remains separate; this work should only claim obvious accessibility affordances and testable automation/focus behavior.

## Risks And Mitigations

| Risk | Mitigation |
| --- | --- |
| Markdig parses more correctly than current parser, changing visible behavior. | Add current-behavior baseline tests, document intentional behavior changes, stage parser swap before new features. |
| `UseAdvancedExtensions()` silently expands behavior. | Use explicit pipeline allowlist only. |
| Raw HTML or unsafe links become active. | Disable/inert HTML, scheme-filter links before creating open affordances, test unsafe schemes. |
| Remote images/media leak privacy or add network surface. | Do not fetch/render resources; show placeholders. |
| Tables create heavy layout or bad selection. | Bound rows/columns/cells, horizontal overflow, table boundary, fallback when oversized. |
| Streaming tails cause parse/cache churn. | Reuse pipeline, parse per message, add cache budgets beyond entry count, test active-tail updates. |
| Rich inline selection regresses or hangs. | Keep native `SelectableTextBlock`; avoid `LineBreak`; test no-prefocus pointer/keyboard copy paths. |
| Dependency/API churn. | Hide Markdig behind internal adapter and normalized model. |
| Scope creep toward editor/browser parity. | Keep non-goals and safe fallback policy explicit. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Markdig package restore/build proof | Done | Initial solution build hit transient sample `obj/bin` file locks; retry passed after focused tests. |
| Markdig license notice | Done | `NOTICE` includes Markdig BSD-2 attribution. |
| Live Mermaid/math/image rendering | Out of scope | Requires explicit future product/security decision and host/resource policy. |
| Raw HTML rendering | Out of scope | Literal/inert fallback only. |
| Exact GitHub parity | Out of scope | Reevaluate `cmark-gfm` only if exact parity becomes a hard requirement. |
| Manual desktop selection proof | Not run | Operator-owned unless explicitly delegated; do not agent-launch GUI by default. |
| Formal accessibility validation | Out of scope | Preserve obvious affordances; formal pass remains separate. |
| NativeAOT/trimming proof | Not claimed | Requires separate publish/trim/AOT validation. |
| Review needs-changes findings | Done locally | Multi-block list items, markdown link target exposure, inline budget terminal truncation, and generalized safe text-line selection grouping were patched in the implementation lane. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| Broader tokenizer/selection direction captured | Done | `plans/2026-06-01-markdown-tokenizer-selection-expansion-plan.md`. |
| Online component research | Done | Markdig selected as preferred parser/AST dependency; alternatives rejected for this use. |
| Max-confidence review lanes | Done | Six read-only investigation lanes reviewed scope, architecture, security, UX/performance, validation, and dependency choice. |
| Human decisions identified | Done | None for conservative implementation; explicit opt-in needed only for live diagrams/math/images/HTML/exact parity. |
| Implementation plan artifact | Done | This file. |
| Product implementation | Done for first coherent slice | Controls uses Markdig internally with explicit pipeline, safe fallback, table boundary rendering, code-block preservation, link filtering, and focused parser tests. |
| Validation | Done for this slice | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`, `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll"`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and `dotnet build OpenCodeAvalonia.sln` passed. |
| Docs current-state/reference updates | Done for first coherent slice | Updated transcript projection, control contract, current state, NOTICE, and this implementation ledger. |
| Review finding fixes | Done locally | Added focused regressions in `OpenCodeMarkdownRendererTests`, updated rich-prose/link headless coverage, and reran focused renderer/transcript tests plus `Risk=TranscriptRendering` after fixes. No commit by instruction. |

## Implementation Handoff

Start implementation by adding Markdig to `src/OpenCodeAvalonia.Controls` in a task worktree, then build parser-adapter fixtures before altering the production renderer. Keep each stage runnable, avoid a monolithic parser/render/selection rewrite, and do not claim the full Markdown behavior until docs, feature toggles, parser fixtures, rendered tests, risk groups, fast suite, and local task-branch commit are complete.
