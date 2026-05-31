# Rich Prose Selection Max-Confidence Plan

## Status

- Phase: implementation attempt paused after rich-inline proof hang; original Option 2 remains the target
- Last updated: 2026-05-31
- Current confidence: native rich-inline selection still looks feasible, but the failed attempt must be reduced to an isolated proof before the product implementation continues
- Next action: do not accept the current plain-text fallback as final; resume implementation by isolating and fixing the rich-inline `SelectableTextBlock` path bit by bit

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
- After the first implementation attempt reported a wrapped rich-inline pointer-proof hang, the user asked for multiple read-only investigations to determine whether the hang is likely fixable and how to continue toward the original Option 2 rather than accepting the fallback prematurely.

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

None before continuing the original Option 2 implementation path.

Do not ask whether to accept the current plain-text fallback unless the isolated rich-inline proof fails again. The user now wants the plan to work toward the original rich-inline Option 2, even if that requires implementing it bit by bit.

Ask only if the next choice would require accepting visibly flatter heading styling as final, building custom selection machinery, or leaving the remaining gap unfixed.

## Current Uncommitted Partial State

The task worktree currently contains an uncommitted implementation fallback from the first attempt. Treat it as diagnostic working state, not accepted final scope.

- It groups link-free headings, paragraphs, and simple list items into one native selectable owner.
- It preserves hard boundaries around links, code blocks, quotes, horizontal rules, tool/action surfaces, and message boundaries.
- It adds `SelectableRichProseText`, but the current owner uses plain `Text` rather than rich `Run`/`LineBreak` inlines.
- It therefore flattens heading/list visual styling and does not satisfy the original Option 2 visual target.
- It broadened test helper hit-point fallback enough that direct first-heading-line drag proof is not strong enough for the original target.
- It updated docs/plans as if the fallback could land. Those doc updates must be revised before any final commit unless the user explicitly accepts the fallback after rich-inline proof fails.

The current fallback should be either replaced by the final rich-inline implementation or deliberately reverted/rewritten as part of a later implementation pass. Do not commit it as completion for this plan.

## Failure Analysis From First Attempt

The implementation agent reported that the first rich-inline owner built with wrapped `Run`/`LineBreak` content hung during headless pointer-drag proof. The exact failed code was backed out, so the cause is not proven. Four read-only investigation lanes reviewed the partial diff, Avalonia behavior, test helper design, and path forward.

| Lane | Session | Lens | Synthesis |
| --- | --- | --- | --- |
| Partial diff | `session-id-0590` | Current fallback and likely failure causes | Pause, not accept. Current fallback is native and safe-ish but not rich-inline. Likely causes include wrapped inline pointer behavior, test-helper coordinates, or a removed implementation bug. |
| Avalonia source/behavior | `session-id-0589` | `SelectableTextBlock` + `Inlines` feasibility | Native rich inline selection should be feasible. Strongest actionable suspect is mixing `Text` binding with `Inlines`; retry should mirror `SelectableCodeBlockText` and remove `Text` binding when using inlines. |
| Test harness | `session-id-0588` | Headless pointer-drag proof quality | The hang may be a wrapped-inline/headless or coordinate issue. Future tests need isolated fixtures, no hit-point fallback for strict acceptance, explicit start/end hit proof, and selected text containing heading plus body. |
| Path forward | `session-id-0587` | Decision tree under safe/simple constraints | Continue toward original Option 2 through an isolated spike. Accept plain fallback only if the user later chooses it after rich-inline proof fails. Abort custom machinery. |

### Ranked Cause Hypotheses

1. **`Text` plus `Inlines` conflict in the rich owner** — highest actionable suspicion. Avalonia treats `Text` and complex `Inlines` as alternate content modes. `SelectableCodeBlockText` succeeds by setting `Text = null` and assigning a fresh `InlineCollection`. The fallback XAML still binds `Text="{Binding DisplayText}"`; if the failed rich owner kept that binding while also rebuilding inlines, layout/selection could churn or content could be cleared/migrated during pointer operations.
2. **Wrapped inline pointer hit testing is more fragile than no-wrap code** — medium-high suspicion. Existing code selection works with syntax inlines in `SelectableCodeBlockText`, but code is inside a horizontal scroll shell and uses `TextWrapping="NoWrap"`. Rich prose needs wrapping plus line breaks, and pointer tests map drag coordinates through wrapped text layout.
3. **Mixed heading/body font metrics made the headless drag coordinates invalid** — medium suspicion. A heading run with larger size/weight inside one owner can make single-line-height coordinate math wrong. A drag starting on a line boundary or transparent area may focus the owner without mapping to the intended text index.
4. **Test helper fallback masked or avoided the failing path** — medium suspicion. The current helper can relocate a preferred hit point to a nearby point. That helps headless tolerance but weakens proof that drag really starts on the heading/title line.
5. **Avalonia/headless bug or limitation for wrapped inline selection** — possible, not proven. Native `SelectableTextBlock` supports complex inline content in principle, but this exact wrapped mixed-prose pointer path needs isolated proof.
6. **Bug in the removed first rich-inline implementation** — possible, unproven. Since the failed inline code was replaced, a local rebuild loop or property-change bug cannot be inspected directly.

## Gaps, Concerns, And Blockers

- Original Option 2 is incomplete until a native rich-inline owner preserves basic heading/list cues using `Run`/`LineBreak` inlines and passes strict no-prefocus selection proof.
- Direct no-prefocus drag from the first heading line remains unproven.
- Main proof uncertainty: desktop drag feel and visible selection highlight still require manual/operator validation after implementation.
- Do not claim whole-bubble or universal markdown selection. The intended result is compatible-prose selection only.
- Do not accept the plain-text fallback as final unless the user explicitly changes scope after rich-inline proof is isolated and fails.

## Implementation Attempt Notes

- Added `SelectableRichProseText`, a direct native `SelectableTextBlock` subclass with `StyleKeyOverride => typeof(SelectableTextBlock)` and preserved compatible block metadata.
- `CreateSelectableRenderBlocks(...)` now groups link-free headings, paragraphs, and simple list items; headings flush prior body and start a new compatible section, so later headings split islands.
- Links, quotes, horizontal rules, fenced code, tool/generated-context/reasoning surfaces, and message boundaries remain outside the compatible prose grouping.
- The owner currently uses native `Text` binding for stable pointer behavior. The planned `Run`/`LineBreak` inline rendering was attempted but not landed because it failed the safe proof gate.
- These notes describe uncommitted partial working state. Future implementation should preserve any useful grouping logic but replace the plain `Text` final shape with the original rich-inline owner if the isolated proof succeeds.

## Phased Path Back To Original Option 2

The next implementation prompt should not try to solve everything at once. It should recover the original plan in small proof-gated slices.

### Phase 0 - Stabilize The Worktree And Intent

- Re-read this plan, `AGENTS.md`, and the current uncommitted diff before editing.
- Treat the current plain-text fallback as temporary diagnostic state.
- Decide whether to build on or replace each partial hunk, but do not commit fallback docs as final current truth.
- Keep all work inside `/home/operator/source/repos/worktrees/OpenCodeAvalonia-rich-prose-selection-plan` unless a later workflow creates a fresh worktree from updated `origin/dev`.

### Phase 1 - Isolated Native Rich-Inline Characterization

Create the smallest possible headless characterization around stock/native `SelectableTextBlock` behavior before touching transcript integration further.

Required matrix, in increasing complexity:

1. Plain `Text`, `TextWrapping=Wrap`, heading/body/list text separated by newlines.
2. Top-level `Run` + `LineBreak` inlines, uniform font size/weight, `Text = null`, fresh `InlineCollection`.
3. Same inline content with heading `FontWeight=Bold` only.
4. Same inline content with modest heading font-size increase only after the bold-only proof is stable.
5. Same inline content with list prefix runs.

Each step should prove:

- `SelectAll`/`SelectedText` includes heading, body, and list in order.
- Keyboard `Ctrl+C` copies selected native text.
- No-prefocus pointer drag from an explicit heading-line point to a body/list point selects text containing both heading and body/list.
- The test fails fast with a timeout or explicit assertion; it must not hang indefinitely.

If stock/native wrapped inlines hang in isolation, stop. Do not continue into transcript integration or custom selection machinery.

### Phase 2 - Build The Rich Prose Adapter Like `SelectableCodeBlockText`

Only after Phase 1 passes, implement `SelectableRichProseText` as a direct native adapter:

- Derive directly from `SelectableTextBlock`.
- Override `StyleKeyOverride => typeof(SelectableTextBlock)`.
- Do not bind `Text` in XAML when using inlines.
- Set `Text = null` before assigning inlines.
- Build a fresh `InlineCollection` only when `Blocks` changes.
- Do not rebuild from selection, layout, inherited style changes, or `Inlines` changes.
- Use only top-level `Run` and `LineBreak` at first; avoid `Span`, `InlineUIContainer`, inline links/buttons, nested lists, and margin-like tricks.
- Keep `TextWrapping="Wrap"`, transparent background/hit area, and no trimming/max-lines.

Minimal styling sequence:

1. Uniform runs first.
2. Add heading `FontWeight` after proof.
3. Add conservative heading `FontSize` only if it does not destabilize hit testing, line metrics, or scroll/layout tests.
4. Add list prefix runs only as text, not hanging-indent layout.

### Phase 3 - Transcript Integration

- Reuse compatible grouping only for link-free `Heading`, `Paragraph`, and simple flat `ListItem` blocks.
- Preserve section rules: heading flushes prior body and starts a section; later heading starts a new island.
- Keep links, code, quotes, horizontal rules, action chrome, tool/generated-context/reasoning surfaces, and message boundaries as hard boundaries.
- Replace any XAML `Text="{Binding DisplayText}"` for the rich owner with a `Blocks`-only binding or equivalent safe property path.
- Keep code blocks entirely unchanged: `SelectableCodeBlockText`, syntax inlines, code horizontal scroll, and exact `Copy code` remain separate.

### Phase 4 - Strict Proof And Regression Guarding

- Add a rendered transcript test where no-prefocus drag starts on the heading/title line and ends in following body/list text.
- Do not use hit-point fallback in that strict acceptance test. If the preferred heading point misses, fail and inspect layout.
- Assert selected text contains both heading and following prose/list text.
- Assert keyboard `Ctrl+C` equals the selected subset.
- Preserve or add section-boundary and link-boundary tests.
- Preserve code selection/copy/syntax/horizontal-scroll tests.
- Preserve transcript scroll tests.

### Phase 5 - Docs And Manual Caveat

- Update docs only after the rich-inline implementation passes automated proof.
- Wording must say compatible same-bubble prose selection, not whole-bubble/universal markdown selection.
- Keep manual desktop drag/visible-highlight proof unclaimed unless the operator provides it.

## Retry Stop Conditions

Stop and report rather than broadening scope if any of these occur:

- Isolated stock `SelectableTextBlock` wrapped inlines hang or cannot pass no-prefocus drag proof.
- The adapter needs custom pointer/copy behavior, parent forwarding, overlays, or global selection state.
- The transcript integration requires broad markdown renderer rewrites or public contract changes.
- Code syntax/copy/horizontal scroll or transcript vertical scroll regress.
- Heading/list visual cues require per-block layout fidelity beyond simple native inline styling.
- Tests only pass by falling back to non-heading hit points or by direct `Copy()`/`SelectAll` without pointer proof.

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
- Source invariants: when rich inlines are active, the rich prose owner must not also bind or set `Text` as its rendered content. It must set `Text = null` and assign a fresh `InlineCollection` like `SelectableCodeBlockText`.
- Isolated stock/native characterization: wrapped `Run`/`LineBreak` content must pass before transcript integration is treated as product-ready.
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
| Manual desktop drag proof | Not run | Automated headless proof passed for grouped owner selection/copy boundaries, but operator desktop drag/visible-highlight proof remains unclaimed. |
| Native rich-prose visual acceptance | Caveated | Inline heading/list typography was not landed; the safe grouped owner uses native plain text to preserve selection/scroll stability. |
| Custom selection machinery | Rejected bypass | Do not use custom pointer forwarding/overlay/global selection to satisfy this optional improvement. |
| Wrapped inline rich prose owner | Blocked by safe proof | Attempted native `Run`/`LineBreak` wrapped prose hung during headless pointer proof; do not reattempt without isolating the Avalonia behavior first. |
| Plain-text fallback | Not accepted as final | Current uncommitted fallback is diagnostic only unless the user explicitly accepts flatter heading/list visuals after rich-inline proof fails again. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| User promoted safe Option 2 to max-confidence planning | Done | User accepted compatible markdown prose grouping and explicitly asked to keep it safe/simple. |
| Created planning worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-rich-prose-selection-plan` on `ai/rich-prose-selection-plan`. |
| Ran max-confidence read-only lanes | Done | Four `investigate` lanes: architecture, Avalonia feasibility, UX scope, validation/docs. |
| Synthesized plan | Done | This file. |
| First implementation attempt | Paused incomplete | Native grouped prose fallback exists uncommitted, but it flattened heading/list styling and does not meet original Option 2. Treat as diagnostic state. |
| First attempt validation | Reported by implementation lane | Build/tests reportedly passed for the fallback after the rich-inline proof was abandoned; this is not acceptance evidence for original Option 2. Independent validation still required after final implementation. |
| Post-failure investigation | Done | Four read-only lanes analyzed likely causes and recommended isolated rich-inline proof before continuing product integration. |
| Original Option 2 implementation | Pending | Resume with phased isolated native rich-inline proof, then transcript integration, then full validation. |
