# Transcript Tool Row Replacement Plan

## Status

- Phase: implementation lane complete for automated scope; manual visual validation still pending
- Last updated: 2026-06-10
- Current confidence: high for implementation direction under conservative defaults; visual parity still depends on the refreshed UI Affordance Precedent Brief and manual/operator validation
- Next action: run broader transcript/rendering validation and manual visual validation when authorized
- Human decisions: none under the conservative defaults recorded below

## Goal

Replace normal transcript tool/task/`todowrite` rows with compact CLI-like doodads instead of appending extra transcript supplement rows.

The desired default transcript experience is:

- A `todowrite` tool row renders as the compact todo doodad/bubble for that tool call.
- A normal tool row renders as the compact tool-usage doodad for that tool call.
- A `task`/subagent row renders as the compact task/subagent doodad for that tool call.
- The row is collapsed/compact by default when it first appears.
- A collapsed `todowrite` doodad shows the whole read-only todo list for that tool call when row-local or deterministically attached live todo data exists.
- Clicking the compact doodad expands to reveal only the old raw tool detail data for that same row; it does not duplicate the pretty todo list inside the expansion.
- Subagent/task live progress beyond title/status is deferred; `task` doodads stay compact title/status rows backed by deterministic lifecycle facts.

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
- Update durable transcript/control docs when implementation changes current behavior.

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
7. If live `TodoItems` arrive without a visible/mapped `todowrite` row, do not append a transcript fallback row by default; leave live session todos to the existing non-transcript/top task-progress surfaces unless a later explicit product decision changes this.

## Max-Confidence Review Synthesis

Review completed on 2026-06-10 using four read-only `investigate` lanes:

- Rendering architecture and contracts: `session-id-0390`
- Todo/task state mapping and lifecycle edge cases: `session-id-0389`
- UI affordance, accessibility, and precedent: `session-id-0388`
- Validation coverage, docs obligations, and workflow handoff: `session-id-0387`

Synthesized defaults and decisions:

- Implement replacement in `OpenCodeMessageRenderState` and internal transcript block/detail view items rather than rewriting transcript projection into synthetic messages.
- Preserve one source `OpenCodeToolMessagePart` to one transcript row/doodad, retaining message order, nested `Working`/compaction placement, and existing expansion-key identity.
- Reuse stable tool expansion keys so operator-chosen expansion state still round-trips, but change the no-override default to collapsed for every replacement row, including pending/running rows.
- Keep public Core/runtime/control contracts unchanged unless implementation proves an unavoidable reusable contract gap.
- Treat session-level `TodoItems` as current/live session state, not guaranteed per-tool-call history. Every `todowrite` part still gets a compact todo doodad; parse row-local payloads first, including parseable empty `todos: []` arrays, and attach live todo list detail only to the single deterministically current/latest mapped `todowrite` row when row-local payload data is absent or unparseable.
- Always preserve old tool input/output/detail data behind expansion. Do not duplicate the pretty todo list in the expansion, and do not duplicate the same live todo list across multiple historical completed `todowrite` rows.
- Render `task`/subagent doodads only when deterministic lifecycle facts match the source tool row. If facts are absent, delayed, mismatched, or ambiguous, render that same `task` source part as a generic compact tool doodad rather than hiding it.
- Use task lifecycle data that includes finished states, not the current active-only activity supplement helper, because completed task/subagent rows must remain doodads.
- Suppress or remove `oca-todos:` and `oca-activity:` transcript supplement rows when replacement rendering covers the relevant source rows. Do not keep generic activity fallback rows by default.
- Include replacement-context data such as live todo/task lifecycle mappings in render fingerprints/cache invalidation so session-level state changes repaint rows.
- Apply replacement recursively inside nested `Working` and compaction archive render states; do not hoist nested/archived tool rows into top-level supplement messages.
- Update existing supplement-era tests by inverting assertions, not only by adding new tests.
- Update `docs/reference/transcript-projection.md` and `docs/reference/control-contract.md` after implementation because current docs describe separate active todo/activity rows and pending/running tools open by default.

Human decisions after max-confidence review: none under these conservative defaults.

Material caveat:

- Exact historical per-call todo list reconstruction is not proven by current normalized contracts. If exact completed-call todo snapshots become required, implementation must first prove parseable data exists in tool payloads or raise a new product/contract decision. The default for this plan is compact per-call todo doodads plus old tool details, with live todos attached only when deterministically mapped.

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

Brief defaults from max-confidence review:

- Use one compact disclosure row per existing tool part.
- Prefer existing local disclosure behavior: focusable button, chevron/caret collapsed/expanded indicator, compact text, click/Enter/Space toggles details.
- Avoid new icon assets by default; use text and existing chevron affordance unless the refreshed brief explicitly selects icons.
- Prefer collapsed labels shaped like `Todos — N todo(s) — Status`, `Task — <title/description> — Status`, and `Tool — <tool/title> — Status` rather than using raw `todowrite` as the primary visible wording.
- Accessibility acceptance should include automation name/help text that identifies kind, count/title, status, and collapsed/expanded meaning; status must not be color-only.

## Max-Confidence Review Questions

- Resolved: implement in `OpenCodeMessageRenderState`/internal view items rather than projection rewrite.
- Resolved: `todowrite` replacement uses the source tool part and old details always; live `TodoItems` augment only one deterministically mapped current/latest row.
- Resolved: no transcript fallback when live todo state exists without a visible/mapped `todowrite` row, unless a later explicit product decision changes this.
- Resolved: completed tool/task rows also use compact replacement doodads.
- Resolved: preserve existing expansion keys and explicit operator overrides; only the no-override default changes to collapsed.
- Resolved: replacement applies inside `Working` and compaction archive nested render states without top-level hoisting.
- Resolved: tests must prove old rows are replaced by checking compact replacement rows and absence of `oca-todos:`/`oca-activity:` supplement rows where replacement exists.
- Resolved: remove or fully gate prior synthetic supplement output for replacement-covered cases; do not keep generic transcript activity fallback rows by default.

## Acceptance Criteria

- A transcript with four `todowrite` tool parts shows four compact todo doodads, not four old `todowrite` rows plus one extra `# Todos` bubble.
- A `todowrite` doodad is collapsed/compact by default and shows the whole read-only todo list in that collapsed card when todo data exists.
- Clicking a `todowrite` doodad expands to reveal only the old raw tool detail data for that tool call; it does not render a second pretty todo list.
- Generic tool calls render as compact tool doodads and are collapsed by default, including pending/running tools.
- `task` tool calls render as compact task/subagent doodads when deterministic lifecycle facts exist; otherwise they render as generic compact tool doodads rather than disappearing.
- Running task/subagent/tool rows are visible as replacement doodads during the run.
- Completed task/subagent/tool rows remain compact replacement doodads after completion.
- No separate appended `oca-todos:` or `oca-activity:` transcript supplement row appears when a replacement row exists for the relevant tool/task/todo.
- Prompt editor, session menu/top todo UI, and host shell behavior remain unchanged.
- Replacement rows preserve explicit persisted/operator expansion state while defaulting to collapsed when no override exists.
- Render cache/fingerprints account for replacement context so live todo/task lifecycle updates repaint affected doodads.

## Validation Strategy

- Add focused controls transcript tests for `todowrite` replacement, generic tool replacement, task/subagent replacement, default collapsed state, click-to-expand old details, no duplicate supplement rows, and nested `Working`/compaction rendering.
- Add a regression matching the user's screenshot shape: multiple completed `todowrite` calls should render multiple compact todo doodads and no standalone expanded `# Todos` block.
- Add a running task/subagent test proving the replacement doodad appears while the task is running and remains compact after completion.
- Add lifecycle mismatch/delay tests proving ambiguous `task` rows fall back to generic compact tool doodads rather than disappearing.
- Add render-cache/fingerprint tests proving live `TodoItems` and task lifecycle updates repaint replacement rows.
- Add expansion snapshot round-trip tests proving explicit operator expansion state is preserved while no-override defaults are collapsed.
- Add accessibility-focused tests for automation names/help text, keyboard toggling, and non-color-only status communication where existing test infrastructure supports it.
- Update or invert supplement-era assertions that currently expect `oca-todos:`/`oca-activity:` rows or pending/running tools expanded by default.
- Run exact new/changed tests first.
- Run `Risk=TranscriptRendering` and `Risk=TranscriptScroll` because row identity/order/expansion behavior changes.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after implementation.
- Manual visual validation is required before claiming visual parity; agent-run GUI launch remains blocked unless explicitly authorized.

## Done Ledger

- [x] Captured user correction: replace old tool/task/`todowrite` rows with doodads; do not append extra rows.
- [x] Captured user correction: default collapsed/compact; click expands to old detail data.
- [x] Captured observed gap: no new tool/task doodad was visible during live task/subagent run.
- [x] Captured investigation finding: `e9bf24c` implemented supplements, not replacement.
- [x] Max-confidence review completed after compaction with four read-only `investigate` lanes.
- [x] UI Affordance Precedent Brief refreshed for replacement doodads in the implementation prompt.
- [x] Implementation plan refined after max-confidence synthesis.
- [x] Replacement rendering implemented.
- [x] Targeted controls tests added/updated.
- [x] Automated validation completed and recorded. Focused controls replacement tests, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Speed!=Slow` solution tests passed.
- [x] Review gap recorded: active plan now reflects the corrected `todowrite` behavior (collapsed full read-only list, expansion shows only old raw tool details, and subagent live progress remains title/status-only for now).
- [x] Focused review-gap validation passed on 2026-06-10 for parseable empty row-local todo arrays suppressing live fallback, plus diff hygiene.

## Manual Blocker And Bypass Ledger

- Manual visual validation is required before claiming final visual parity.
- Agent-run interactive app/UI launch validation is blocked unless explicitly authorized for that exact launch.
- No other manual blocker is known for this planning artifact.
