# Top Task Progress Panel Plan

## Scope

Replace the hidden session-menu-only task progress surface with a compact expandable panel below the normal top chrome and above the transcript.

The intended behavior is:

- show nothing when there is no active/non-finished todo state;
- collapsed state is exactly one line: the current todo row;
- expanded state is the full read-only todo list;
- clicking the panel toggles collapsed/expanded;
- keyboard activation with Enter/Space also toggles collapsed/expanded;
- the panel participates in layout and pushes the transcript down rather than overlaying transcript content;
- hide and reset expansion when every todo is finished;
- leave transcript/tool-row rendering unchanged for this slice.

Out of scope: transcript `todowrite` history rendering, OpenCode CLI-style thinking/tool/task transcript polish, task editing/completing/reordering, task persistence, new host-facing public APIs, upstream/opencode changes, sample-host-only workaround, push/merge/cleanup.

## UI Affordance Precedent Brief

Accepted design direction from user discussion and read-only investigation:

- Space is at a premium, so there should be no permanent duplicate summary/header row.
- The collapsed surface should be one real todo row, not a separate summary line.
- The expanded surface should be the full list, bounded enough that transcript space is not completely consumed by long lists.
- Push-down layout is preferred over overlay because it avoids obscuring transcript text, selection, scrollbar, and context-menu targets.
- The panel can be visually “click anywhere to toggle,” but it should still be implemented as one accessible disclosure/toggle surface with clear automation name/help text and Enter/Space support.
- Rows remain read-only status rows. Avoid checkbox/complete/action semantics that imply task management.
- Use existing disclosure grammar where possible; do not invent new iconography for the first slice.

## Proposed Behavior Details

- Data source: existing control `TodoItems` projection backed by `IOpenCodeTaskProgressSession.TodoItems` and `OpenCodeSessionCapabilities.TodoItems`.
- Visibility:
  - hidden when task progress is unsupported, feature-disabled, or there are no todos;
  - hidden when all todos are clearly finished;
  - visible for `InProgress`, `Pending`, `Failed`, `Unknown`, or raw/other attention statuses.
- Finished statuses for hiding: `Completed` and `Cancelled`.
- Current row selection:
  1. first `InProgress` item in source order;
  2. otherwise first non-finished item in source order;
  3. otherwise hide the panel.
- Expansion state:
  - default collapsed;
  - preserve operator expansion across same-session todo updates while the panel remains visible;
  - reset to collapsed when hidden, session changes/resets, feature toggle disables, or capability becomes unsupported.
- Session menu:
  - remove task progress from the three-dot session menu or stop rendering it there once the top panel ships, to avoid duplicate surfaces.

## Implementation Notes

Likely files:

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeSessionChromeViewItems.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` if a code-behind click/key handler is simpler than a bound command
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`

Implementation preference:

- Add a new `Auto` row between top chrome and transcript in `ChromeRoot`.
- Keep the transcript `ScrollViewer` in a star row so normal layout shrink/grow drives existing scroll anchoring.
- Use a bounded expanded height if the todo list is long.
- Keep long todo content trimmed/wrapped according to density needs, with tooltip/help text carrying fuller context where useful.

## Test Plan

- Collapsed panel renders exactly one current todo row.
- Expanded panel renders all current visible todo rows and no duplicate summary/header row.
- Clicking the panel toggles expansion.
- Enter/Space toggles expansion when focused.
- Hidden when unsupported, feature-disabled, empty, or all `Completed`/`Cancelled`.
- `Failed`/`Unknown`/raw attention statuses keep the panel visible.
- Expansion resets when hidden/session reset/feature disabled.
- Task progress no longer appears as a duplicate in the session menu.
- Narrow-width and long-content layout does not break top chrome or horizontal scrolling.
- Transcript bottom-follow and off-bottom anchor behavior remain stable when panel appears, expands, collapses, and hides.

## Flat Done Ledger

- [x] Read `AGENTS.md` and loaded `worktree-flow`.
- [x] Loaded `ui-precedent` before documenting visible UI affordance direction.
- [x] Ran read-only subagent investigation for layout and behavior risks.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-top-todo-panel-plan` on branch `ai/top-todo-panel-plan` from fetched `origin/dev`.
- [x] Documented the agreed plan in this file.
- [x] Run docs-only validation checks.
- [x] Review diff/status and create local task-branch commit.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not applicable for this docs-only plan. Future implementation should report manual UI validation separately unless explicitly authorized.
- Runtime/provider credentials: not needed for this docs-only plan.
- Product decision: transcript rendering changes are intentionally deferred to a separate lane.
- Upstream/opencode changes: out of scope.

## Validation Evidence

- passed: `git diff --check`.
- passed: `rg "^(<<<<<<<|=======|>>>>>>>)" "AGENTS.md" "README.md" "docs" "plans" "samples" -g "*.md"`.
