# Rich Prose Selection Max-Confidence Plan

## Status

- Phase: focused original Option 2 implementation proof passed; docs reconciliation and broader handoff remain pending
- Last updated: 2026-05-31
- Current confidence: focused compatible same-bubble rich prose selection is implemented with native `SelectableTextBlock` behavior, no custom selection engine, and conservative boundaries
- Next action: finish docs reconciliation, run docs-only validation, then leave broad validation and local task-branch handoff to the coordinator

## Goal

Improve transcript text selection inside one markdown bubble so compatible prose formatting can be selected together. The motivating case is selecting a markdown heading/title plus following paragraph or list lines in the same bubble.

## Scope

- Same-bubble compatible markdown prose only.
- Compatible blocks are link-free `Heading`, `Paragraph`, and simple flat `ListItem` blocks.
- Use one native Avalonia selectable owner for a compatible prose group so native selection can span formatting boundaries inside that group.
- Preserve basic heading cue, paragraph text, list prefixes, and newline-separated selected/copied text using top-level styled `Run` inlines.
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
- Earlier investigation reviewed a temporary non-rich grouping attempt and a wrapped rich-inline pointer-proof hang before the focused implementation landed the original Option 2 through styled runs.

## Max-Confidence Review Lanes

| Lane | Session | Lens | Synthesis |
| --- | --- | --- | --- |
| Architecture | `session-id-0594` | Smallest safe implementation shape | Use a contained `src/OpenCodeAvalonia.Controls` rendering change: a direct `SelectableTextBlock` rich prose adapter, grouping adjacent no-link headings/paragraphs/list items. Keep code/link/quote/hr/tool boundaries. |
| Avalonia feasibility | `session-id-0593` | Native `SelectableTextBlock` and inline styling | Feasible and reasonably safe if it stays native. `SelectableTextBlock` selection/copy uses complex inline content, and `SelectableCodeBlockText` is the repo pattern. Avoid custom pointer/clipboard behavior and exact markdown layout parity. |
| UX/product scope | `session-id-0592` | Value, limits, and abort criteria | Worth one small iteration only. Heading joins its following safe prose; later headings start new sections. Abort if custom selection machinery or broad renderer rewrites become necessary. |
| Validation/docs | `session-id-0591` | Proof quality and documentation | Add no-prefocus pointer/focus/keyboard-copy proof spanning heading+body, preserve link/code boundaries, update docs to describe compatible-prose selection limits, and keep manual desktop proof caveat. |

## Implemented Decisions

- Original Option 2 is implemented for compatible same-bubble rich prose selection, not whole-bubble or universal markdown selection.
- `SelectableRichProseText` is a small control-layer adapter deriving directly from native `SelectableTextBlock` and using `StyleKeyOverride => typeof(SelectableTextBlock)`.
- The rich owner preserves source block metadata for compatible groups, sets `Text == null`, and renders top-level styled `Run` inlines.
- Block separation uses trailing newline characters in runs. `LineBreak` elements are intentionally not used because focused proof hit an Avalonia product-template hang with that shape.
- Compatible groups include link-free headings, paragraphs, and conservative simple-flat list items. A single safe paragraph, heading, or list item remains its original block shape.
- Headings start a compatible section with following safe prose; later headings start new compatible-prose islands.
- Links/buttons, fenced code, quotes, horizontal rules, action chrome, tool/generated-context/reasoning surfaces, non-text content, and message boundaries remain selection boundaries.
- Fenced code remains separate with `SelectableCodeBlockText`, syntax highlighting, horizontal scroll, and exact whole-code `Copy code` behavior.
- No custom pointer capture, parent pointer forwarding, hidden overlay, global selection aggregation, or custom copy behavior is used.

## Historical Investigation Notes

- The first implementation pass tried richer line-separation through `LineBreak` elements and hit an Avalonia product-template/headless pointer-proof hang.
- The focused implementation resolved the original target with top-level styled `Run` inlines and newline characters inside run text, avoiding custom selection machinery.
- The max-confidence lanes remain useful historical evidence for why the final scope stays narrow, native, and boundary-conservative.

## Implementation Milestones

| Milestone | Status | Evidence |
| --- | --- | --- |
| Native rich owner | Done | `SelectableRichProseText` directly owns compatible rich prose through native `SelectableTextBlock` behavior, `Text == null`, and styled `Run` inlines. |
| Compatible grouping | Done | Same-bubble link-free headings, paragraphs, and conservative simple-flat list items can group; later headings split groups. |
| Single-block preservation | Done | A single safe paragraph, heading, or list item remains the original block rather than a rich owner. |
| Boundary preservation | Done | Links/buttons, code, quotes, horizontal rules, tool/generated-context/reasoning surfaces, non-text content, and message boundaries stay separate. |
| Code behavior preservation | Done | Code blocks remain `SelectableCodeBlockText` with syntax highlighting, horizontal scroll, and exact `Copy code`. |
| Custom machinery avoidance | Done | No custom selection engine, pointer forwarding, selected-copy path, or parent hit-test recovery was added. |

## Focused Validation Evidence

| Evidence | Result | Notes |
| --- | --- | --- |
| `NativePointerSelectionSpans` filter | Passed | Five focused tests in the assigned worktree. |
| `SelectableRichProseTextRendersHeadingAndBodyInlinesWithoutTextFallback` | Passed | Proves the rich owner uses inline content with `Text == null`. |
| `MarkdownFormattedMessagesRenderStructuredBlocks` | Passed | Preserves structured markdown rendering. |
| `RenderedTranscriptRichProseIslandGroupsHeadingAndSafeAdjacentMarkdown` | Passed | Proves compatible heading plus safe adjacent markdown grouping. |
| `RenderedTranscriptRichProseIslandKeepsAmbiguousListItemsOutOfCompatibleGroup` | Passed | Proves conservative list grouping. |
| `RenderedTranscriptCodeBlockSupportsPointerSelectionWhileKeepingSyntaxCopyAndHorizontalScroll` | Passed | Preserves code selection, syntax, copy, and scroll behavior. |
| Focused code/link rendering filter | Passed | Eight tests covering code syntax/copy/scroll and link rendering boundaries. |

## Current Caveats

- The implemented scope is compatible same-bubble rich prose selection only.
- Manual desktop drag-selection and visible-highlight validation are not run and remain operator-owned.
- Formal accessibility validation is not run and is not claimed.
- Broad validation and local task-branch commit/handoff remain pending outside this docs-only reconciliation task.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual desktop drag-selection/visible-highlight proof | Caveat, not blocker for focused automated proof | Operator desktop proof remains unclaimed until explicitly provided. |
| Formal accessibility validation | Out of scope for this slice | No formal accessibility evidence is claimed. |
| Custom selection machinery | Rejected | The implementation stays native and does not use custom pointer/copy/overlay behavior. |
| Broad validation and local handoff | Pending blocker for coordinator completion | Focused proof passed, but broader validation and local task-branch commit/handoff remain pending. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| User promoted safe Option 2 to max-confidence planning | Done | User accepted compatible markdown prose grouping and explicitly asked to keep it safe/simple. |
| Created planning worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-rich-prose-selection-plan` on `ai/rich-prose-selection-plan`. |
| Ran max-confidence read-only lanes | Done | Four `investigate` lanes: architecture, Avalonia feasibility, UX scope, validation/docs. |
| Synthesized initial plan | Done | Captured narrow native implementation strategy and manual-proof caveat. |
| Post-first-attempt investigation | Done | Four read-only lanes analyzed the `LineBreak` hang and recommended keeping the native owner while avoiding custom selection machinery. |
| Full-path max-confidence review | Done | Four additional read-only lanes reviewed implementation sequence, validation quality, and docs/handoff integrity. |
| Original Option 2 focused implementation | Done | Implemented native compatible rich owner with styled runs, conservative grouping, and preserved code/link boundaries. |
| Focused proof | Done | Validation evidence is recorded above. |
| Docs reconciliation | Done | Current-truth docs and this plan describe the implemented behavior and caveats without overclaiming manual desktop proof. |
| Broad validation and local handoff | Pending | Coordinator still needs broad validation, final status/diff review, local commit, and any later closeout the user authorizes. |
