# Top Task Progress Panel Plan

## Status

- Phase: control-local implementation review fixes are applied in the assigned worktree; implementation remains uncommitted pending coordinator review and handoff commit.
- Last updated: 2026-06-09 after implementation review fix for Space activation, ledger wording, and focused validation.
- Current confidence: high for implemented control-local behavior; manual visual/screen-reader proof remains operator-owned/not run.
- Human decisions: none.
- Next action: coordinator review, optional additional visual/manual validation, and implementation handoff commit; do not change transcript `todowrite`/thinking/tool transcript rendering in this slice.

## Authority Inputs

- `AGENTS.md` and repo product boundary/worktree workflow rules.
- Existing `OpenCodeControl` control-owned UI and task progress projection.
- Existing docs that currently describe task progress as session-menu chrome and must be updated when implementation lands.
- UI precedent/design direction from user discussion plus review of existing local disclosure grammar.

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

Accepted design direction from user discussion, existing control precedent, and max-confidence review:

- Space is at a premium, so there should be no permanent duplicate summary/header row.
- The collapsed surface should be one real todo row, not a separate summary line.
- The expanded surface should be the full list, bounded enough that transcript space is not completely consumed by long lists.
- Push-down layout is preferred over overlay because it avoids obscuring transcript text, selection, scrollbar, and context-menu targets.
- The panel can be visually “click anywhere to toggle,” but it should be implemented as one accessible disclosure/toggle surface with clear automation name/help text and Enter/Space support.
- Expose expanded/collapsed state to assistive technology when the chosen Avalonia control supports it; otherwise make the state explicit in dynamic automation name/help text.
- Do not steal focus when the panel appears, hides, expands, or collapses.
- Preserve visible focus indication and theme/resource compatibility for normal, pointer-over, pressed, disabled, and keyboard-focused states.
- Rows remain read-only status rows. Avoid checkbox/complete/action semantics that imply task management.
- Use existing local disclosure grammar where possible: compact disclosure surface with `>` for collapsed and `v` for expanded. Do not invent new iconography for the first slice.
- Comparable precedent: existing transcript/detail disclosure rows in the control use compact glyph-based toggles, and standard disclosure patterns use one button-like surface with Enter/Space activation and an expanded/collapsed state.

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
- Expanded list contents:
  - show all source-order todo rows while the panel is visible, including completed/cancelled rows for context;
  - hide the whole panel only when every row is finished.
- Expansion state:
  - default collapsed;
  - preserve operator expansion across same-session todo updates while the panel remains visible;
  - reset to collapsed when hidden, session changes/resets, active session identity changes, feature toggle disables, capability becomes unsupported, or runtime/conversation reset clears active todo state.
- Session menu:
  - remove task progress from the three-dot session menu or stop rendering it there once the top panel ships, to avoid duplicate surfaces.

## Human Decisions

None. The max-confidence review found no non-obvious product, API, or UX decision that needs user input before implementation.

Defaulted choices:

- Expanded means the full source todo list while the panel is visible, not only non-finished rows.
- The surface should be an accessible disclosure/toggle, not a task-management widget.
- Keep implementation control-local and avoid new host-facing public APIs.
- Update tests/docs in the implementation slice; do not launch manual GUI validation unless explicitly authorized.

## Synthesized Max-Confidence Review Findings

Four read-only `investigate` review lanes were used:

1. UX/accessibility/density/visible affordance precedent.
2. Architecture/contracts/control-runtime integration/product boundary.
3. State transitions/status taxonomy/current-row/scroll side effects.
4. Validation strategy/test placement/docs handoff.

Material findings incorporated into this plan:

- Existing Core/Runtime todo status/capability data appears sufficient; no public API or upstream change is needed.
- Current control todo display projection likely needs to preserve normalized status/raw status, not only display text, so all-finished hiding and current-row selection are reliable.
- Expansion reset should be centralized around effective panel state to avoid reset churn from intermediate capability/task sync updates.
- Same-session active session reset/import/runtime-ready-no-active-session paths should reset expansion, not only replacing the `Session` object.
- Existing session-menu tests that assert no task-progress buttons need reinterpretation: the new panel may be one disclosure button, but rows must remain free of per-task action buttons/checkboxes/textboxes.
- Manual UI validation remains operator-owned unless explicitly authorized; headless/control tests should carry the implementation proof.

## Implementation Notes

Likely files:

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeSessionChromeViewItems.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` if a code-behind click/key handler is simpler than a bound command
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptScroll.cs`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- `docs/reference/accessibility-acceptance.md` if the new disclosure surface changes the named keyboard-reachable control checklist.

Implementation preference:

- Add a new `Auto` row between top chrome and transcript in `ChromeRoot`.
- Keep the transcript `ScrollViewer` in a star row so normal layout shrink/grow drives existing scroll anchoring.
- Use a bounded expanded height if the todo list is long; prefer a resource-backed max height so density can be tuned without template forks.
- Keep long todo content trimmed/wrapped according to density needs, with tooltip/help text carrying fuller context where useful.
- Prefer one focusable disclosure/toggle surface for the whole panel. Do not add focusable controls per todo row.
- Preserve normalized todo status in the internal view model/projection, or compute panel state before mapping to display-only rows.
- Compute panel visibility, current row, expanded rows, and expansion reset from one effective task-panel state so capability/todo sync ordering does not cause stale visibility or accidental expansion resets.
- Do not manually reset transcript interaction state or force scroll offsets from the todo panel toggle path; rely on the existing layout/scroll anchoring unless tests prove a targeted adjustment is needed.

## Acceptance Criteria

- No panel appears when task progress is unsupported, disabled, empty, or every todo row is `Completed`/`Cancelled`.
- A visible collapsed panel contains exactly one real todo row: first `InProgress`, otherwise first non-finished row in source order.
- A visible expanded panel contains all source-order todo rows, including finished rows, with no duplicate summary/header row.
- Click/pointer activation anywhere on the panel toggles expansion without adding task-editing semantics.
- Keyboard focus can reach the disclosure surface, and Enter/Space toggles expansion.
- Automation name/help text identifies the surface as read-only task progress and conveys collapsed/expanded state.
- Expansion persists across same-session todo updates while the panel remains visible.
- Expansion resets after hide, all-finished transition, feature disable, capability loss, active session/session reset, or runtime/conversation reset.
- Task progress no longer renders as a duplicate surface in the three-dot session menu.
- Rows remain read-only: no checkbox, complete button, edit textbox, assignment, reorder, persistence, or task-manager semantics.
- Long lists are vertically bounded and do not consume all transcript space; long content does not create horizontal scrolling.
- Transcript bottom-follow and off-bottom anchor behavior remain stable when the panel appears, expands, collapses, and hides.

## Test Plan

- Collapsed panel renders exactly one current todo row.
- Expanded panel renders all source-order todo rows while visible and no duplicate summary/header row.
- Clicking the panel toggles expansion.
- Enter/Space toggles expansion when focused.
- Hidden when unsupported, feature-disabled, empty, or all `Completed`/`Cancelled`.
- `Failed`/`Unknown`/raw attention statuses keep the panel visible.
- `InProgress` wins over earlier `Pending`; otherwise first non-finished row wins.
- Expansion resets when hidden/session reset/feature disabled.
- Expansion persists across same-session todo updates while the panel remains visible.
- Task progress no longer appears as a duplicate in the session menu.
- Rows remain read-only with no per-row action controls.
- The disclosure surface has automation name/help text and keyboard focus behavior.
- Narrow-width and long-content layout does not break top chrome or horizontal scrolling.
- Transcript bottom-follow and off-bottom anchor behavior remain stable when panel appears, expands, collapses, and hides.

Suggested placement:

- `OpenCodeControlTests.BaselineLayout.cs`: panel placement, collapsed/expanded row counts, no duplicate menu rendering, read-only rows, accessibility/focus/keyboard activation, narrow/long-content layout.
- `OpenCodeControlTests.TranscriptScroll.cs`: bottom-follow and off-bottom anchor behavior across appear/expand/collapse/hide; tag as `Risk=TranscriptScroll`, and mark `Speed=Slow` only if the fixture requires it.
- Later implementation validation should run relevant focused tests, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`, and risk groups such as `Risk=ControlRichSurface` or `Risk=TranscriptScroll` when touched. Manual GUI validation is not agent-run unless explicitly authorized.

## Flat Done Ledger

- [x] Read `AGENTS.md` and loaded `worktree-flow`.
- [x] Loaded `ui-precedent` before documenting visible UI affordance direction.
- [x] Ran read-only subagent investigation for layout and behavior risks.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-top-todo-panel-plan` on branch `ai/top-todo-panel-plan` from fetched `origin/dev`.
- [x] Documented the agreed plan in this file.
- [x] Ran docs-only validation checks for the prior plan-only commit.
- [x] Reviewed diff/status and created the prior local task-branch commit for the docs-only plan, not the current implementation handoff.
- [x] Ran max-confidence review with 4 read-only `investigate` lanes.
- [x] Synthesized max-confidence findings into this plan.
- [x] Implemented the top task-progress/todo disclosure panel in `OpenCodeControl` without adding host-facing public APIs.
- [x] Removed the duplicate task-progress rendering from the three-dot session menu.
- [x] Added/updated headless control tests for collapsed/current-row selection, expanded source-order rows, hidden/reset states, click and keyboard toggle paths, read-only row semantics, no duplicate menu rendering, and transcript scroll stability.
- [x] Updated current-state, control-contract, and accessibility reference docs for the new top-panel behavior.
- [x] Removed custom Space-key toggling from the panel so the `Button` owns normal Enter/Space keyboard activation.
- [x] Updated the keyboard test to exercise the full Space key-down/key-up sequence and prove Space toggles exactly once.
- [x] Corrected this ledger to distinguish the prior docs-only plan commit from the current uncommitted implementation state.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not run in the implementation slice; GUI/manual smoke commands were not authorized and remain operator-owned.
- Runtime/provider credentials: not needed for this control-local implementation slice; runtime/provider auth paths were not touched.
- Product decision: transcript rendering changes are intentionally deferred to a separate lane.
- Upstream/opencode changes: out of scope.
- Human decisions: none remain for these review fixes.

## Validation Evidence

- passed before implementation: `git diff --check`.
- passed before implementation: `rg "^(<<<<<<<|=======|>>>>>>>)" "AGENTS.md" "README.md" "docs" "plans" "samples" -g "*.md"`.
- failed during implementation, then fixed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlRendersReadOnlyTaskProgressWhenCapabilityIsEnabled|FullyQualifiedName~ControlHidesTaskProgressWhenUnsupportedOrDisabled|FullyQualifiedName~TaskProgressPanelTogglesWithKeyboardAndResetsOnlyWhenHidden|FullyQualifiedName~TaskProgressPanelLayoutChangesPreserveTranscriptScrollMode|FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows"` initially failed because Space did not toggle the panel from the headless key path.
- passed after fix: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlRendersReadOnlyTaskProgressWhenCapabilityIsEnabled|FullyQualifiedName~ControlHidesTaskProgressWhenUnsupportedOrDisabled|FullyQualifiedName~TaskProgressPanelTogglesWithKeyboardAndResetsOnlyWhenHidden|FullyQualifiedName~TaskProgressPanelLayoutChangesPreserveTranscriptScrollMode|FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll"`.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface"`.
- passed after implementation review fix: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TaskProgressPanelTogglesWithKeyboardAndResetsOnlyWhenHidden"`.
- passed after implementation review fix: `git diff --check`.
- passed after implementation review fix: conflict-marker scan for Markdown files with pattern `^(<<<<<<<|=======|>>>>>>>)`.
- not run: manual GUI/assistive-technology validation; not authorized for this implementation lane.
