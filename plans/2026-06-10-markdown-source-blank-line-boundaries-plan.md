# 2026-06-10 Markdown Source Blank-Line Boundaries Plan

## Status

Implementation in progress on the existing task worktree/branch after refreshing from current `origin/dev`.

Max-confidence review completed on 2026-06-10 with four read-only `investigate` lanes:

- Renderer/Markdig source-boundary feasibility.
- Selection/copy/link behavior and rich-prose regression risk.
- UX/accessibility/performance/precedent for visible Markdown rendering changes.
- Validation strategy, test coverage, workflow, and handoff durability.

Synthesis: the source blank-line/block-boundary direction is the right next route. The previous synthetic spacing branch should remain preserved but not integrated without a fresh explicit decision. Later implementation should refresh this branch from current `origin/dev` before code changes or integration, because `origin/dev` may advance after this plan-only branch was created.

The previous spacing branch is intentionally preserved but abandoned for now:

- Preserved branch: `ai/markdown-gap-selection`
- Preserved commit: `ea9eccdf8d7cc27c4105f62cb3dcf9f7825f7099`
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
- Preserve existing selectable text behavior except where source-faithful blank rows naturally become selected text separators.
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
- Later implementation should refresh from current `origin/dev` first. This plan-only branch was created from `origin/dev`, but review found the remote-tracking ref may have advanced after branch creation.

## Open Product Decisions

- Human decisions: none currently required if the defaults in this plan are accepted.
- Default: message-level copy remains raw/source-preserving through existing message copy paths.
- Default: native selected rich-prose copy should preserve explicit visible blank source boundaries as real selected text separators.
- Default: preserve explicit source blank lines only, capped to one empty rendered row for one-or-more blank source lines, not blanket CommonMark margins.
- Default: headings, paragraphs, list groups, links, quotes, tables, and code blocks receive source-aware separation uniformly only when the source gap exists, while code/table/quote/horizontal-rule/message/action boundaries remain separate selectable/rendered surfaces.
- Reopen as a human decision only if product wants visual-only blank rows while selected text remains normalized, exact multiple-blank-line fidelity beyond one empty row, or implicit blank rows between CommonMark blocks that have no source blank line.

## Acceptance Criteria For A Later Implementation

- The screenshot-style Markdown renders with the intended empty-line/block separation without blanket synthetic spacing.
- Copy behavior is tested and matches the explicit product decision above.
- Existing rich prose selection and link activation behavior remain covered by tests.
- Links do not activate from empty separator areas unless the separator is explicitly part of the link text, which should not be the default.
- Code/table/quote/message/action boundaries remain boundaries unless a later explicit selection-scope decision changes that.

## Validation Plan For This Planning Change

- `git diff --check`
- Conflict-marker scan over Markdown docs/plans
- Product build/tests: not applicable for this plan-only branch because product code is untouched.
- Manual GUI validation: not run; no UI implementation is made here.

## Validation Plan For Later Implementation

- Add parser/render tests for source blank lines across heading, paragraph, list, link, quote, table, and code fixtures.
- Add negative tests proving no blank row appears when the source has no blank line.
- Add rich-prose selected-text/keyboard-copy tests proving explicit blank boundaries copy as intended.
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
- 2026-06-10: Validation run: focused `OpenCodeMarkdownRendererTests` passed; `Risk=ControlRichSurface` passed; `Risk=TranscriptRendering` for Controls timed out at 300000 ms with no failure output before timeout after the last fixes; `git diff --check` passed.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual GUI validation | Not run / not required for this plan-only branch | Later UI proof should be operator-owned unless explicitly delegated. |
| Copy behavior decision | Defaulted | Source-faithful selected copy for explicit blank boundaries is the default; reopen only if visual-only blank rows or exact multi-blank fidelity is desired. |
| Rich-prose `\n\n` selected copy | Bypassed / needs product decision | Focused tests showed Avalonia rich-inline layout could not safely carry `\n\n` inside one `SelectableRichProseText`; this implementation preserves the visible source blank row as a real separator row but does not create a cross-control selection bridge. |
| Old spacing branch cleanup | Not performed | User explicitly asked not to delete the old branch. |
| Implementation | In progress | Implemented on `ai/markdown-source-boundaries`; validation and local handoff remain to be completed. |
| Branch freshness before implementation | Completed | Merged current `origin/dev` into the task branch before code changes. |
