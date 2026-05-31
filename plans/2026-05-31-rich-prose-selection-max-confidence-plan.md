# Rich Prose Selection Max-Confidence Plan

## Status

- Phase: max-confidence planning, not implementation
- Last updated: 2026-05-31
- Current confidence: ready for a small implementation attempt if the user asks; stop if it stops being native/simple
- Next action: separate implementation prompt may attempt the native rich-prose owner only

## Goal

Improve transcript text selection inside one markdown bubble so compatible prose formatting can be selected together. The motivating case is selecting a markdown heading/title plus following paragraph or list lines in the same bubble.

## Scope

- Same-bubble compatible markdown prose only.
- Compatible blocks are link-free `Heading`, `Paragraph`, and simple flat `ListItem` blocks.
- Use one native Avalonia selectable owner for a compatible prose group so native selection can span formatting boundaries inside that group.
- Preserve basic heading cue, paragraph text, list prefixes, and newline-separated selected/copied text.
- Keep selection native through `SelectableTextBlock`; no custom selection engine.

## Out Of Scope

- Cross-bubble selection.
- Prose-to-code selection.
- Selection through links, external-open buttons, action chrome, toggles, tool/generated-context/reasoning surfaces, or non-text content.
- Fenced code block changes; code remains separate with syntax highlighting, horizontal scroll, and exact whole-code `Copy code`.
- Quote chrome, horizontal rules, tables, images, raw HTML, nested/task lists, exact CommonMark layout parity, or universal transcript selection.
- Custom pointer capture, parent pointer forwarding, hidden overlay selectable text, `TextBox` replacement, or global selection aggregation.

## Authority Inputs

- User reported current native-selection pivot works much better for multi-line normal prose and fenced code, but selection cannot span heading/title plus following lines.
- User accepted safe Option 2 and asked for max confidence, with emphasis on keeping it simple and avoiding complicated markdown selection.
- Current implementation truth: `docs/reference/transcript-projection.md` and `docs/architecture/current-state.md` describe island-scoped native selection.
- Existing implementation record: `plans/2026-05-31-transcript-selection-regression-investigation.md`.
- Source areas reviewed by read-only lanes: `src/OpenCodeAvalonia.Controls/OpenCodeTextBlockViewItems.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, `src/OpenCodeAvalonia.Controls/SelectableCodeBlockText.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeMarkdownRenderer.cs`, and transcript rendering tests.

## Max-Confidence Review Lanes

| Lane | Session | Lens | Synthesis |
| --- | --- | --- | --- |
| Architecture | `session-id-0594` | Smallest safe implementation shape | Use a contained `src/OpenCodeAvalonia.Controls` rendering change: a direct `SelectableTextBlock` rich prose adapter, grouping adjacent no-link headings/paragraphs/list items. Keep code/link/quote/hr/tool boundaries. |
| Avalonia feasibility | `session-id-0593` | Native `SelectableTextBlock` and inline styling | Feasible and reasonably safe if it stays native. `SelectableTextBlock` selection/copy uses complex inline content, and `SelectableCodeBlockText` is the repo pattern. Avoid custom pointer/clipboard behavior and exact markdown layout parity. |
| UX/product scope | `session-id-0592` | Value, limits, and abort criteria | Worth one small iteration only. Heading joins its following safe prose; later headings start new sections. Abort if custom selection machinery or broad renderer rewrites become necessary. |
| Validation/docs | `session-id-0591` | Proof quality and documentation | Add no-prefocus pointer/focus/keyboard-copy proof spanning heading+body, preserve link/code boundaries, update docs to describe compatible-prose selection limits, and keep manual desktop proof caveat. |

## Defaults And Decisions Made

- Implement only Option 2 if asked: native rich prose owner.
- Add a small control-layer adapter similar in spirit to `SelectableCodeBlockText`, deriving directly from `SelectableTextBlock` and using `StyleKeyOverride => typeof(SelectableTextBlock)`.
- Preserve source block metadata for grouped prose instead of flattening immediately to one `DisplayText` string. The renderer needs block kind, heading level, list prefix, and text.
- Render rich prose with simple `Run` and `LineBreak` inlines.
- Use minimal styling only:
  - paragraphs inherit normal text styling;
  - headings get basic font weight/size cue;
  - list items get existing prefix plus text;
  - block separation uses line breaks.
- Do not attempt hanging indents, nested list layout, per-block margins, exact heading line-height, inline links/buttons, inline code fidelity, tables, images, or quote chrome inside the rich owner.
- Headings start/select a section with following safe prose, not glue unrelated previous body text into the same island.
- A later heading starts a new compatible-prose island.
- Link-bearing blocks remain boundaries so external-open buttons remain separate and safe.
- Quotes and horizontal rules remain boundaries by default.
- If mixed heading/body typography clips or looks meaningfully worse, stop or simplify rather than adding custom selection machinery.

## Human Decisions

None before implementation.

Ask only if the native/simple path fails and the next choice would be accepting visibly flatter heading styling, building richer markdown selection machinery, or leaving the remaining gap unfixed.

## Gaps, Concerns, And Blockers

- No planning blocker found.
- Main technical uncertainty: mixed heading/paragraph/list layout inside one `SelectableTextBlock` may not perfectly match current per-control margins/line heights.
- Main proof uncertainty: desktop drag feel and visible selection highlight still require manual/operator validation after implementation.
- Do not claim whole-bubble or universal markdown selection. The intended result is compatible-prose selection only.

## Strict Acceptance Criteria

- A same-bubble fixture containing heading plus following paragraph/list renders as one native selectable owner for that compatible group.
- No-prefocus pointer drag can start on the heading/title and end in following prose, producing non-empty multi-line selected text.
- Keyboard `Ctrl+C` through the focused native owner copies the selected subset, not the whole bubble.
- Selected text preserves readable newline-separated order, for example `Title\nParagraph\n• item` or the existing list-prefix equivalent.
- A second later heading starts a new section/island rather than forcing unrelated previous body text into the same owner.
- Link-bearing blocks stay outside the rich owner and keep external-open affordances.
- Fenced code syntax highlighting, code horizontal scroll, exact whole-code `Copy code`, message copy, toggles, and transcript scrolling remain unchanged.

## Abort Criteria

- Abort if the implementation needs custom pointer capture, custom hit testing, parent pointer forwarding, hidden selectable overlays, global transcript selection state, or direct/faked selected-copy behavior.
- Abort if the change expands into Runtime/Core/SampleHost contracts or broad markdown-renderer rewrite work.
- Abort if code blocks, links/buttons, code copy, code scroll, or transcript scroll regress.
- Abort if no-prefocus pointer/focus/keyboard-copy proof cannot be made reliable for the narrow heading-plus-prose fixture.
- Abort if preserving heading/list visuals becomes more than a small native-inline adapter.

## Implementation Handoff

Likely touched files:

- `src/OpenCodeAvalonia.Controls/OpenCodeTextBlockViewItems.cs`
  - Replace or extend `SelectableProseIsland` data so grouped rich prose retains block metadata.
  - Include link-free headings in compatible grouping with conservative section-boundary rules.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
  - Render compatible rich prose groups through the new native selectable adapter.
- New small control under `src/OpenCodeAvalonia.Controls/`
  - Direct `SelectableTextBlock` subclass, base style key, simple inline rebuild, no pointer/copy logic.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`
  - Update old heading-boundary assertions and add heading-plus-prose selection proof.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs`
  - Only if helpers need inline-rich text flattening; do not weaken no-prefocus/keyboard-copy proof.
- `docs/reference/transcript-projection.md`
  - Update selection wording from plain prose islands to compatible rich-prose owner with explicit boundaries.
- `docs/architecture/current-state.md` and `plans/README.md`
  - Update concise routing/truth if implementation lands.

## Validation Strategy For Future Implementation

Focused automated proof:

- Source invariants: new rich prose owner derives directly from native `SelectableTextBlock`; no custom transcript selection host, parent forwarding, hidden overlay, or custom selected-copy path.
- Rendered heading-plus-prose test: one compatible selectable owner, inline text/styling present, no-prefocus drag, focus, selected text, and keyboard `Ctrl+C` copy spanning heading and following prose.
- Section-boundary test: later headings split islands conservatively.
- Link-boundary test: link-bearing block remains separate and external-open button stays visible/clickable.
- Preserve existing code tests: syntax runs, exact selectable code text, pointer selection, keyboard copy, exact `Copy code`, and horizontal scroll.
- Preserve transcript scroll tests.

Commands after implementation:

- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `git diff --check`
- conflict-marker scan
- targeted stale-wording scans for old `plain SelectableTextBlock`, `heading boundary`, and selection-limit wording.

Manual validation:

- Not required for planning.
- After implementation, manual/operator smoke should confirm drag starts on heading, continues into body/list, visible highlight is acceptable, keyboard copy works, links/buttons still work, code selection/copy/scroll still work, and transcript vertical scroll is stable.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual desktop drag proof | Not run | Planning only. Future implementation must report this as not run unless operator/delegated proof is actually provided. |
| Native rich-prose visual acceptance | Pending implementation | If heading/list visuals become visibly worse, stop before adding custom selection machinery. |
| Custom selection machinery | Rejected bypass | Do not use custom pointer forwarding/overlay/global selection to satisfy this optional improvement. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| User promoted safe Option 2 to max-confidence planning | Done | User accepted compatible markdown prose grouping and explicitly asked to keep it safe/simple. |
| Created planning worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-rich-prose-selection-plan` on `ai/rich-prose-selection-plan`. |
| Ran max-confidence read-only lanes | Done | Four `investigate` lanes: architecture, Avalonia feasibility, UX scope, validation/docs. |
| Synthesized plan | Done | This file. |
| Implementation | Not started | Requires separate explicit implementation prompt. |
