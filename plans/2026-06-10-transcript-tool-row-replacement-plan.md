# Transcript Tool Row Replacement Plan

## Status

- Phase: planning; max-confidence review pending after compaction
- Last updated: 2026-06-10
- Current confidence: medium; user-visible goal is clear, implementation shape needs max-confidence review before edits
- Next action: run max-confidence review and refine this plan before implementation
- Human decisions: none known before max-confidence review

## Goal

Replace normal transcript tool/task/`todowrite` rows with compact CLI-like doodads instead of appending extra transcript supplement rows.

The desired default transcript experience is:

- A `todowrite` tool row renders as the compact todo doodad/bubble for that tool call.
- A normal tool row renders as the compact tool-usage doodad for that tool call.
- A `task`/subagent row renders as the compact task/subagent doodad for that tool call.
- The row is collapsed/compact by default when it first appears.
- Clicking the compact doodad expands to reveal the old detailed data for that same row.
- The old detail content remains available, but it is never expanded by default.

## User Observation That Triggered This Plan

The first implementation at `e9bf24c` added an extra `# Todos` transcript bubble after the existing `todowrite` rows. The screenshot showed:

- existing `> todowrite - N todos - Completed` rows still visible;
- one additional expanded `# Todos` bubble;
- no visible new tool/task activity doodad during a live subagent/task run;
- the existing task row expanded while running and collapsed after completion, as before.

The user clarified that this is not the desired behavior. The desired behavior is replacement, not supplementation: each tool/task/`todowrite` line should itself become the new compact doodad, with old details behind click-to-expand behavior.

## Scope

Plan a follow-up implementation that changes transcript rendering semantics for tool-like rows.

In scope:

- Replace `OpenCodeToolMessagePart` rendering for `todowrite` with the todo doodad for that same tool part.
- Replace normal tool rendering with compact tool-usage doodads.
- Replace `task` tool rendering with compact task/subagent doodads when deterministic task lifecycle facts exist, and fail closed to a generic compact tool doodad when they do not.
- Preserve existing detail data behind the doodad expansion path.
- Default all replacement doodads to collapsed/compact, including pending/running tools.
- Add tests that prove old standalone tool rows and separate appended todo supplements are not shown for replacement cases.

Out of scope:

- Do not change prompt editor/composer layout, visibility, sizing, Send/Stop behavior, or active-run follow-up UX.
- Do not change the session menu, top pop-down todo list, provider/account UI, host shell chrome, DebugHost shell layout, or Zellij SampleHost shell layout.
- Do not add editable todo controls, checkboxes, reorder controls, completion actions, or new public toggles.
- Do not broaden Core/runtime public contracts unless max-confidence review finds an unavoidable reusable gap.
- Do not launch GUI/manual UI validation from an agent unless explicitly authorized for that exact launch.

## Current Implementation Facts To Review

- Existing tool parts render as `OpenCodeToolDetailViewItem` blocks in `OpenCodeMessageRenderState.Create`.
- `OpenCodeToolDetailViewItem.Create` currently sets `IsExpandedByDefault` to `true` for `Pending` or `Running` tools.
- The `e9bf24c` todo/activity work added synthetic transcript supplement messages through `ProjectTranscriptSupplements`.
- Todo supplements use `OpenCodeTodoBlockMessagePart` and render as separate `oca-todos:` messages.
- Activity supplements use `OpenCodeActivityRowMessagePart` and render as separate `oca-activity:` messages.
- Runtime `ToolActivities` are derived from transcript tool parts, so activity supplements only appear while a live tool part has `Pending` or `Running` status.
- Task/subagent rows currently require deterministic child lifecycle facts; otherwise task tool activity can fail closed and no separate activity supplement appears.

## Required Direction Change

The follow-up implementation should stop treating todo/tool/task parity as extra transcript content. It should treat parity as the primary rendering for the relevant existing tool part.

Expected replacement model:

1. Build one compact replacement view item per tool part.
2. Classify the replacement kind from the tool part:
   - `todowrite` -> todo doodad;
   - `task` with deterministic child lifecycle -> task/subagent doodad;
   - all other tool parts -> generic tool-usage doodad.
3. Keep the existing tool detail model available as the expansion/detail payload.
4. Default replacement rows to collapsed, even when the underlying tool status is `Pending` or `Running`.
5. Remove or gate the supplemental `# Todos`/activity rows so they do not duplicate replacement rows.
6. Preserve the ability to render live normalized `TodoItems`, but bind them to the relevant `todowrite` replacement row instead of appending a separate bubble when a `todowrite` row exists.
7. If live `TodoItems` arrive without a visible/mapped `todowrite` row, max-confidence review should decide whether a fallback todo doodad is still allowed; default should be conservative and non-duplicating.

## UI Affordance Gate

Visible implementation must refresh the UI Affordance Precedent Brief before editing because the previous brief supported a separate read-only todo block, not replacement doodads with click-to-expand old detail data.

The refreshed brief must cover:

- compact collapsed row/doodad shape for tool/task/todo rows;
- expansion behavior and default collapsed state;
- how old tool detail content is revealed;
- `todowrite` count/status wording;
- task/subagent wording during running and after completion;
- accessibility names/help text for collapsed and expanded states;
- density, narrow-width, and theme behavior.

## Max-Confidence Review Questions

- Should replacement be implemented in `OpenCodeMessageRenderState`/block view items, or as a projection rewrite before render-state creation?
- Should `todowrite` replacement use live `TodoItems`, tool metadata, old tool details, or a deterministic merge of all three?
- What exact fallback should occur when live todo state exists but no visible/mapped `todowrite` tool part exists?
- Should completed tool/task rows also use the new doodad forever, or only active/pending/running rows? User wording indicates all tool/task/todo rows should use the doodad.
- How should existing persisted expansion overrides migrate when a tool row becomes a replacement doodad?
- How should replacement interact with `Working` and compaction archive nested messages?
- What tests prove the old row is replaced rather than supplemented?
- Should the prior `e9bf24c` synthetic supplement implementation be removed entirely, kept only as fallback, or reshaped into replacement view items?

## Acceptance Criteria

- A transcript with four `todowrite` tool parts shows four compact todo doodads, not four old `todowrite` rows plus one extra `# Todos` bubble.
- A `todowrite` doodad is collapsed/compact by default.
- Clicking a `todowrite` doodad expands to reveal the old detail data and todo list/details for that tool call.
- Generic tool calls render as compact tool doodads and are collapsed by default, including pending/running tools.
- `task` tool calls render as compact task/subagent doodads when deterministic lifecycle facts exist; otherwise they render as generic compact tool doodads rather than disappearing.
- Running task/subagent/tool rows are visible as replacement doodads during the run.
- Completed task/subagent/tool rows remain compact replacement doodads after completion.
- No separate appended `oca-todos:` or `oca-activity:` transcript supplement row appears when a replacement row exists for the relevant tool/task/todo.
- Prompt editor, session menu/top todo UI, and host shell behavior remain unchanged.

## Validation Strategy

- Add focused controls transcript tests for `todowrite` replacement, generic tool replacement, task/subagent replacement, default collapsed state, click-to-expand old details, no duplicate supplement rows, and nested `Working`/compaction rendering.
- Add a regression matching the user's screenshot shape: multiple completed `todowrite` calls should render multiple compact todo doodads and no standalone expanded `# Todos` block.
- Add a running task/subagent test proving the replacement doodad appears while the task is running and remains compact after completion.
- Run exact new/changed tests first.
- Run `Risk=TranscriptRendering` and `Risk=TranscriptScroll` because row identity/order/expansion behavior changes.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after implementation.
- Manual visual validation is required before claiming visual parity; agent-run GUI launch remains blocked unless explicitly authorized.

## Done Ledger

- [x] Captured user correction: replace old tool/task/`todowrite` rows with doodads; do not append extra rows.
- [x] Captured user correction: default collapsed/compact; click expands to old detail data.
- [x] Captured observed gap: no new tool/task doodad was visible during live task/subagent run.
- [x] Captured investigation finding: `e9bf24c` implemented supplements, not replacement.
- [ ] Max-confidence review completed after compaction.
- [ ] UI Affordance Precedent Brief refreshed for replacement doodads.
- [ ] Implementation plan refined after max-confidence synthesis.
- [ ] Replacement rendering implemented.
- [ ] Targeted controls tests added/updated.
- [ ] Validation completed and recorded.

## Manual Blocker And Bypass Ledger

- Manual visual validation is required before claiming final visual parity.
- Agent-run interactive app/UI launch validation is blocked unless explicitly authorized for that exact launch.
- No other manual blocker is known for this planning artifact.
