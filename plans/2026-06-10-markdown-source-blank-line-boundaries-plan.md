# 2026-06-10 Markdown Source Blank-Line Boundaries Plan

## Status

The clarified selectable source blank-line target is implemented in the existing task worktree on `ai/markdown-source-boundaries` with a custom `SelectableRichProseText` logical source-gap layer. The implementation avoids fragile native `\n\n` layout by keeping one native newline, adding source-gap visual rows, mapping blank-row pointer selection to logical offsets, and overriding selected clipboard copy for logical `\n\n` output.

Max-confidence review completed on 2026-06-10 with four read-only `investigate` lanes:

- Renderer/Markdig source-boundary feasibility.
- Selection/copy/link behavior and rich-prose regression risk.
- UX/accessibility/performance/precedent for visible Markdown rendering changes.
- Validation strategy, test coverage, workflow, and handoff durability.

Synthesis: the source blank-line/block-boundary direction is the right next route. The previous synthetic spacing branch was later deleted after explicit cleanup approval and should not be restored or integrated without a fresh explicit decision. The implementation branch was refreshed from current `origin/dev` before product code changes.

The previous spacing branch was abandoned and then locally deleted during the 2026-06-12 obsolete-branch cleanup:

- Deleted branch: `ai/markdown-gap-selection`
- Deleted branch tip: `ea9eccdf8d7cc27c4105f62cb3dcf9f7825f7099`
- Reason to avoid integration now: it adds synthetic visual spacing inside `SelectableRichProseText`, which may solve the tightness symptom in the wrong layer and can make Markdown output look over-spaced.

Current planning branch/worktree:

- Branch: `ai/markdown-source-boundaries`
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-markdown-gap-selection`
- Base: `origin/dev`

## Problem Reframe

The visible Markdown formatting issue may not be a need for generic extra spacing. The source Markdown shown in the operator screenshot includes blank lines between logical Markdown blocks, but the rendered transcript appears to collapse those source blank-line boundaries.

Working hypothesis: OpenCodeAvalonia's Markdown projection/rendering pipeline is losing source block separation before or during conversion to selectable render blocks. A correct fix should probably preserve real Markdown/source block boundaries, not add blanket spacing between rendered prose/list/link/quote/table/code sections.

## Goals

- Investigate whether source blank lines or Markdown block boundary spans are available from the Markdig parse result.
- Identify where blank-line/block-boundary information is lost in the Controls Markdown projection path.
- Define the smallest renderer-level fix that makes the screenshot-style Markdown match source structure.
- Preserve explicit source blank-line boundaries only; do not add generic CommonMark block margins where the source has no blank line.
- Prefer compact source-faithful behavior: render one empty row for one-or-more explicit blank source lines between logical Markdown blocks, ignoring leading/trailing blank padding at message edges unless a later product decision says otherwise.
- Preserve hard rendered-surface boundaries, but keep compatible prose-to-prose source blank rows selectable inside one rich prose owner with logical selected copy.
- Keep link hit-testing fail-closed and avoid introducing fake hidden characters or invisible link targets.

## Non-Goals

- Do not integrate the `BlockSpacing`/gap-hit-testing implementation from `ai/markdown-gap-selection` without a fresh explicit decision.
- Do not add global line-height, blanket block margins, or generic visual gaps as a substitute for source-aware block separation.
- Do not create cross-control selection bridges that are not present today.
- Do not change public contracts or host responsibilities during planning.
- Do not run GUI/manual UI validation from an agent unless explicitly authorized later.

## Investigation Plan

1. Build or locate a compact Markdown formatting fixture matching the screenshot: heading, paragraph, list groups, link, blockquote, table, and code block with blank source lines between sections.
2. Inspect the Markdig AST for source line/span information around adjacent logical blocks and blank lines.
3. Characterize whether Markdig `Line`/`Column`/`Span`, `TrackTrivia`, `PreciseSourceLocation`, or a direct scan of normalized source between block spans is the least risky way to infer blank source gaps in the repo's pinned Markdig version.
4. Trace conversion from parsed Markdown blocks into `OpenCodeTextBlockViewItems` and `SelectableRichProseText` ownership/grouping.
5. Determine whether the bug is:
   - source blank lines are dropped before render-block creation,
   - adjacent block nodes are intentionally grouped with only single `\n`,
   - non-prose block boundaries lack a source-aware separator, or
   - a combination of these.
6. Propose a minimal implementation route with tests before changing product code.

## Max-Confidence Review Findings

- Current renderer/view-item models appear not to carry source-boundary metadata; later implementation likely needs source-aware separator data before render-block creation, not an after-the-fact margin in `SelectableRichProseText` only.
- Current prose grouping/rich inline rendering collapses joined blocks to a single newline separator, so preserving blank source lines inside a rich prose island probably means representing explicit source blank lines as real newline text, such as `\n\n`, rather than hidden spacing.
- Hard boundaries remain hard: code, table, quote, horizontal-rule, message, and action boundaries should not be merged or bridged for selection just to solve blank-line rendering.
- Link separators must remain neutral: blank separator rows near links should fail closed for Ctrl/Cmd-click and context-menu link operations.
- This is text projection fidelity, not new visible chrome or iconography. A full UI Affordance Precedent Brief is not required if later work only preserves source blank-line boundaries in existing Markdown text rendering. If later work adds new chrome, icons, density modes, rows outside Markdown text projection, or control-slot changes, run the UI precedent gate first.
- Implementation refreshed from current `origin/dev` first because review found the remote-tracking ref may have advanced after the original planning branch was created.

## Open Product Decisions

- Human decisions: none currently required if the defaults in this plan are accepted.
- Default: message-level copy remains raw/source-preserving through existing message copy paths.
- Default after clarified-target implementation: compatible prose-to-prose source blank gaps stay inside one owner and selected copy across the gap returns logical `\n\n`. Message-level `Copy all` remains the source-preserving path for copying complete message text with source blank boundaries.
- Default: preserve explicit source blank lines only, capped to one empty rendered row for one-or-more blank source lines, not blanket CommonMark margins.
- Default: headings, paragraphs, list groups, links, quotes, tables, and code blocks receive source-aware separation uniformly only when the source gap exists, while code/table/quote/horizontal-rule/message/action boundaries remain separate selectable/rendered surfaces.
- Reopen as a human decision only if product wants cross-control selected-copy bridging across hard boundaries, exact multiple-blank-line fidelity beyond one empty row, or implicit blank rows between CommonMark blocks that have no source blank line.

## Acceptance Criteria For A Later Implementation

- The screenshot-style Markdown renders with the intended empty-line/block separation without blanket synthetic spacing.
- Copy behavior is documented/tested and returns logical `\n\n` for compatible prose source gaps while preserving message-level raw/source copy.
- Existing rich prose selection and link activation behavior remain covered by tests.
- Links do not activate from empty separator areas unless the separator is explicitly part of the link text, which should not be the default.
- Code/table/quote/message/action boundaries remain boundaries unless a later explicit selection-scope decision changes that.

## Validation Plan For This Change

- `git diff --check`
- Conflict-marker scan over Markdown docs/plans
- Product build/tests: run focused renderer/control tests, `Risk=ControlRichSurface`, `Risk=TranscriptRendering`, and the fast suite unless blocked.
- Manual GUI validation: not run by default; operator-owned unless explicitly delegated.

## Validation Plan For Later Implementation

- Add parser/render tests for source blank lines across heading, paragraph, list, link, quote, table, and code fixtures.
- Add negative tests proving no blank row appears when the source has no blank line.
- Add rich-prose selected-text/keyboard-copy or renderer/control tests proving compatible prose source gaps copy as logical `\n\n` and message-level raw/source copy remains intact.
- Add link hit/context tests proving blank separator rows near links fail closed while actual link text still activates/copies correctly.
- Add hard-boundary tests proving code, table, quote, horizontal-rule, message, and action boundaries remain separate.
- Run focused Controls tests, then `Risk=TranscriptRendering`; add `Risk=ControlRichSurface` if link hit/context behavior changes; then run the fast suite before handoff.
- Manual GUI validation remains not run by default and should be operator-owned unless explicitly delegated.

## Flat Done Ledger

- 2026-06-10: Preserved the old spacing branch and commit without deletion.
- 2026-06-10: Reused the existing task worktree and switched to a new branch from `origin/dev`.
- 2026-06-10: Reframed the issue as source blank-line/block-boundary preservation rather than generic spacing.
- 2026-06-10: Recorded non-goals, open decisions, investigation steps, and later acceptance criteria.
- 2026-06-10: Ran four read-only max-confidence review lanes and synthesized defaults, risks, validation expectations, and implementation handoff notes.
- 2026-06-10: Refreshed `ai/markdown-source-boundaries` from current `origin/dev` with a merge commit, preserving the branch's existing plan/review commits.
- 2026-06-10: Implemented source-span scanning for explicit blank source lines between rendered Markdown blocks, capped to one rendered blank row.
- 2026-06-10: Carried source blank-line flags through Markdown block specs and text block view items instead of adding generic margins or synthetic block spacing.
- 2026-06-10: Attempted real `\n\n` inside rich prose islands, but Avalonia rich-inline layout did not expose glyph positions after the blank line in focused headless selection tests; the implementation now fails closed by splitting prose groups at explicit source blank lines and rendering a source-aware blank separator row.
- 2026-06-10: Added source-aware blank separator rows for explicit blank source lines, including prose-to-prose and hard rendered-surface boundaries.
- 2026-06-10: Updated transcript projection docs and focused Controls tests for positive/negative source gaps, selection/copy, link fail-closed behavior, and hard boundaries.
- 2026-06-10: Review timeout triage found the visible separator row was rendered as a `SelectableTextBlock` whose text was only a newline; that shape reproduced hangs in transcript headless layout tests.
- 2026-06-10: Replaced the source blank separator's newline-only selectable owner with an explicit transparent non-text separator row sized from the existing Markdown line-height resource, preserving explicit-source-only visible blank rows without hidden characters, generic margins, or source-agnostic spacing.
- 2026-06-10: Narrowed and documented selected-copy behavior at explicit source blank separators: native selected copy remains scoped to the text owner on either side, and message-level `Copy all` remains the source-preserving full-message copy path.
- 2026-06-10: Added actual separator interaction coverage proving Ctrl-click and right-click/context interaction on the separator between rich Markdown links do not open link targets or link menus, while the adjacent actual link still opens normally.
- 2026-06-10: Cleaned stale test wording by renaming the screenshot formatting selectable-island test to describe source blank-line splitting and link-label selection.
- 2026-06-10: Validation after review-blocker fixes: exact former timeout tests passed (`3/3`); focused `OpenCodeMarkdownRendererTests` passed (`22/22`); source separator link interaction tests passed (`2/2`); `Risk=ControlRichSurface` passed (`18/18`); `Risk=TranscriptRendering` passed (`50/50`) after updating stale rich-prose grouping expectations to the narrowed source-blank separator behavior; first fast suite failed one unrelated Runtime test that passed on exact rerun, and second fast suite passed all matching projects (`Core 16`, `Runtime 562`, `Controls 354`, `DebugHost 74`, `ZellijSampleHost 298`, `LspBroker 13`); `git diff --check` passed; strict conflict-marker scans passed.
- 2026-06-10: Clarified target requires prose-to-prose source blank boundaries to participate in selected copy as logical `\n\n` and blank-row clicks to anchor selection. Attempted regrouping safe prose across `SourceBlankLineBefore` and rendering the separator inside one `SelectableRichProseText` owner.
- 2026-06-10: Focused headless validation reproduced the technical blocker for actual blank lines inside a selectable owner: `Run` text with `\n\n`, plain `Text` with `\n\n`/`\r\n\r\n`, and `LineBreak` separators all caused Avalonia `TextLayout` to expose only the line before the blank boundary plus repeated zero-width blank lines; glyph positions after the boundary were unavailable, so selecting/copying from paragraph A to paragraph B could not be proven. The exploratory product/test edits were reverted rather than leaving a broken rendering path.
- 2026-06-11: Implemented the custom logical source-gap path: compatible prose/source-rich blocks now regroup across explicit source blank lines into one `SelectableRichProseText` owner; native inlines keep one layout-safe newline; the owner records logical `\n\n` source gaps, adds one visual blank row, shifts/render-maps following lines, maps blank-row pointer anchors to the logical blank-line offset, and overrides selected clipboard copy through `CopyingToClipboardEvent`.
- 2026-06-11: Updated focused renderer/control/transcript tests for prose source-gap regrouping, hard-boundary preservation, selected copy returning `\n\n`, blank-row drag copy including a newline, blank-row link fail-closed behavior, adjacent link activation, and message-level `Copy all` source preservation.
- 2026-06-11: Validation passed for focused Markdown/source-gap selection tests (`25/25`), exact source-gap link behavior tests (`2/2`), combined `Risk=ControlRichSurface|Risk=TranscriptRendering` Controls tests (`61/61`), `git diff --check`, and strict conflict-marker scan. A broad fast suite was not run per current scope/expense guidance.
- 2026-06-11: Fixed final source-gap context-routing review blockers by limiting custom pointer capture/handling to left-button logical selection, letting actual source-gap rich text use the normal transcript context route, suppressing blank source-gap row context routing, and updating stale transcript projection wording so non-text rows are no longer claimed for compatible prose gaps.
- 2026-06-11: Added source-gap rich-text right-click coverage for actual link text, actual non-link text, and blank-row fail-closed behavior. Validation passed for exact source-gap context tests (`2/2`), combined `Risk=ControlRichSurface|Risk=TranscriptRendering` Controls tests (`62/62`), `git diff --check`, and a strict conflict-marker scan (`^(<<<<<<<|>>>>>>>)|^=======$`).

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual GUI validation | Not run | UI proof remains operator-owned unless explicitly delegated; headless coverage is the agent-run validation path for this change. |
| Copy behavior decision | Implemented for compatible prose gaps | Selected copy across a compatible prose source blank boundary now returns logical `\n\n`; message-level `Copy all` remains source-preserving. Hard boundaries remain separate and are not bridged. |
| Rich-prose `\n\n` selected copy | Implemented via custom logical layer | Native `\n\n` remains avoided because Avalonia layout proof failed; the product path uses one native newline plus source-gap metadata, visual row insertion, point mapping, and clipboard override. |
| Old spacing branch cleanup | Not performed | User explicitly asked not to delete the old branch. |
| Clarified target implementation | Implemented / uncommitted by request | Product, tests, docs, and this plan are updated in the existing worktree. No stage/commit/push/merge/cleanup performed per current user instruction. |
| Branch freshness before implementation | Completed | Merged current `origin/dev` into the task branch before code changes. |
