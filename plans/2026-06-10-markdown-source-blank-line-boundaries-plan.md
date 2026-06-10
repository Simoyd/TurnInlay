# 2026-06-10 Markdown Source Blank-Line Boundaries Plan

## Status

Planning only. Do not implement from this branch until the renderer-level hypothesis below is investigated and the copy/selection behavior decisions are explicit.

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
- Preserve existing selectable text behavior unless an explicit product decision changes it.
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
3. Trace conversion from parsed Markdown blocks into `OpenCodeTextBlockViewItems` and `SelectableRichProseText` ownership/grouping.
4. Determine whether the bug is:
   - source blank lines are dropped before render-block creation,
   - adjacent block nodes are intentionally grouped with only single `\n`,
   - non-prose block boundaries lack a source-aware separator, or
   - a combination of these.
5. Propose a minimal implementation route with tests before changing product code.

## Open Product Decisions

- Should copying rendered Markdown preserve blank source lines between logical blocks, or should blank lines be visual-only while copied text remains normalized?
- Should the renderer preserve only explicit source blank lines, or should it normalize CommonMark block boundaries to one visual blank row even when source has no blank line?
- Should headings/lists/tables/code blocks receive source-aware separation uniformly, or only where source blank lines exist?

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

## Flat Done Ledger

- 2026-06-10: Preserved the old spacing branch and commit without deletion.
- 2026-06-10: Reused the existing task worktree and switched to a new branch from `origin/dev`.
- 2026-06-10: Reframed the issue as source blank-line/block-boundary preservation rather than generic spacing.
- 2026-06-10: Recorded non-goals, open decisions, investigation steps, and later acceptance criteria.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual GUI validation | Not run / not required for this plan-only branch | Later UI proof should be operator-owned unless explicitly delegated. |
| Copy behavior decision | Open | Needs explicit product decision before implementation. |
| Old spacing branch cleanup | Not performed | User explicitly asked not to delete the old branch. |
| Implementation | Not performed | User explicitly requested planning only. |
