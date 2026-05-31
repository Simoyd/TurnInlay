# Zellij Tab Session Badge, Focus Ring, And Layout Stability Plan

## Status

- Phase: ready-for-implementation
- Last updated: 2026-05-31
- Current confidence: high from source-level investigation; live visual proof still requires implementation validation and manual/operator acceptance.
- Next action: implement the sample-local tab chrome fixes under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests.

## Goal

Remove the unwanted passive `Session N` workspace-tab badge, remove the extra blue focus outline around the tab title text, and stop visible 1-2 px tab-strip layout shifts when switching tabs.

## Scope

- Sample-local Zellij tab/header polish in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` and `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`.
- Matching headless tests in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Preserve reusable `src/` control/runtime contracts unless implementation uncovers a real reusable-control gap.

## Out Of Scope

- Reusable `OpenCodeControl` API or behavior changes.
- Provider/runtime/session protocol changes.
- Sample orchestration layers or shared sample shell infrastructure.
- Agent-launched GUI smoke; visual acceptance remains manual/operator-owned unless explicitly authorized.

## Authority Inputs

- `AGENTS.md` product boundary and Zellij sample-host rules.
- `plans/README.md` plan/ledger requirements.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` workspace header creation and activity badge code.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml` tab/focus/activity styles.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` existing tab chrome assertions.

## Subagent Review Lanes

- `session-id-0652` — session badge removal lens.
- `session-id-0651` — focus outline/styling lens.
- `session-id-0650` — layout-shift/stable-measure lens.
- `session-id-0649` — validation and repo-boundary lens.

Synthesis: all lanes independently pointed to sample-local workspace tab chrome, not reusable control/runtime behavior. No human decision is needed for the requested polish; use conservative defaults below.

## Current Findings

### Passive `Session N` badge

- `BuildWorkspaceHeaderItem` creates and inserts `CreateWorkspaceActivityBadge(tab)` into the workspace tab grid at `MainWindow.cs:1387` and `MainWindow.cs:1463-1471`.
- `CreateWorkspaceActivityBadgeText` emits the unwanted fallback at `MainWindow.cs:2491-2492`: `Session {sessionCount}` based on panes with prior session activity.
- `ResolveWorkspaceActivityClass` assigns `zellijActivitySession` for that same passive fallback at `MainWindow.cs:2528`.
- The visible box styling is `Border.zellijActivityBadge` and `Border.zellijActivityBadge.zellijActivitySession` in `ZellijSampleChrome.Styles.axaml:171-202`.

### Extra blue title outline

- The selected whole-tab background/border is on the parent tab border (`ZellijSampleChrome.Styles.axaml:73-83`) and should remain.
- The unwanted inner outline is produced by the focused workspace select button and its template presenter:
  - `MainWindow.cs:1405-1418` toggles `zellijWorkspaceFocus` and assigns `FocusCueBrush`.
  - `ZellijSampleChrome.Styles.axaml:48-58` paints the button and `ContentPresenter#PART_ContentPresenter` border blue.
  - `ZellijSampleChrome.Styles.axaml:60-61` also paints focused pointer-over workspace selects blue.
- Existing test `WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct` currently asserts the unwanted blue border at `ZellijSampleHostTests.cs:2445-2446`.

### Layout shift

- Active workspace tabs change measured border thickness from inactive `0` to active `1,1,1,0` or `1,1,0,1` in `ZellijSampleChrome.Styles.axaml:63-83`.
- Horizontal divider presence changes measured width through `zellijWorkspaceDividerAfter` at `ZellijSampleChrome.Styles.axaml:85-88` and `ShouldShowWorkspaceDividerAfter` at `MainWindow.cs:1559-1574`.
- Active tabs apply a selected-only negative margin at `MainWindow.cs:1514-1518`.
- Workspace and stacked tab labels change font weight on selection at `MainWindow.cs:1391-1395` and `MainWindow.cs:1846-1852`; tests assert the workspace difference at `ZellijSampleHostTests.cs:2208-2216`.

## Defaults And Decisions Made

- Remove only the passive workspace-level `Session N` fallback and its box from workspace tabs.
- Preserve actionable workspace badges for `Approval`, `Error`, `Pending`, and `Working` because they communicate active attention/running state rather than passive session history.
- Preserve pane-level badges for now; the user-reported screenshot and wording target the workspace tab `Session N` count.
- Keep tab select buttons keyboard-focusable and operable; suppress the inner title/presenter outline instead of disabling focus.
- Use stable selected/unselected measurements: no selected-only border thickness, negative margin, divider width, or font-weight changes that alter layout.
- Prefer existing selected background/color as the active cue rather than bold text or inner focus boxes.

## Implementation Handoff

1. Remove the passive workspace-session badge fallback.
   - In `CreateWorkspaceActivityBadgeText`, return `string.Empty` after the `Working` branch instead of counting `HasPaneSessionActivity`.
   - In `ResolveWorkspaceActivityClass`, return `string.Empty` after the `Working` branch instead of returning `zellijActivitySession` for passive workspace activity.
   - Keep `_workspaceActivityBadges`, workspace badge creation/update, and actionable workspace states unless implementation proves they are now dead for all states.

2. Suppress the inner title focus outline without breaking keyboard access.
   - Remove or neutralize the `zellijWorkspaceFocus`/`FocusCueBrush` paint path for workspace select buttons.
   - Ensure `Button.zellijWorkspaceSelect:focus` and `Button.zellijWorkspaceSelect ... /template/ ContentPresenter#PART_ContentPresenter` remain transparent for the title/presenter border.
   - Keep focus restoration and keyboard context-menu behavior intact.

3. Stabilize tab measurement across selection changes.
   - Make active and inactive workspace tab borders reserve the same layout thickness, using transparent brushes for inactive/hidden states instead of changing `BorderThickness`.
   - Remove selected-only negative margins from active workspace tab items.
   - Stop using measured divider border thickness that appears/disappears around the active tab; reserve a stable divider slot or use brush/opacity only.
   - Use one font weight for workspace and stacked pane tab labels in both selected and unselected states; default to `Normal` because the selected tab already has a whole-tab visual highlight.

4. Update tests.
   - Change `WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct` so the select button remains focused but its border and template presenter border are transparent.
   - Update existing tab chrome assertions that currently expect active `SemiBold` and inactive `Normal` font weight.
   - Add a focused workspace-badge assertion that passive session activity does not show visible `Session` text or a visible workspace-session badge box.
   - Keep/update `HiddenWorkspaceSessionActivityUpdatesWorkspaceBadgeWithoutHydratingPane` for `Working` preservation, not passive `Session N`.
   - Add layout-stability assertions comparing header/tab bounds before and after workspace switching, including a three-workspace top-strip case and left-rail placement where practical.

## Acceptance Criteria

- Workspace tab headers never show passive `Session N` text or its green boxed badge.
- Clicking/focusing a tab does not draw an extra blue outline around the tab title text/presenter.
- The selected workspace tab still has a whole-tab selected state.
- Switching workspace tabs does not move the tab strip, tab labels, or adjacent pane layout by a measured pixel due to selected-state styling.
- Keyboard tab selection/context-menu behavior still works.

## Validation Strategy

- Focused first pass after implementation:
  `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~WorkspaceTabShellClickSelectsBlankTabSurfaceAndRestoresSelectFocus|FullyQualifiedName~WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct|FullyQualifiedName~HiddenWorkspaceSessionActivityUpdatesWorkspaceBadgeWithoutHydratingPane"`
- Then full Zellij sample-host tests:
  `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
- Then repo fast suite:
  `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Docs/diff checks for the plan/docs portion: `git diff --check` and conflict-marker scan.
- Manual/operator UI acceptance remains needed for subjective jank/polish: top tabs, left rail, stacked subtabs, long titles, hover/focus, and high-DPI feel.

## Human Decisions

None. Conservative defaults are recorded above.

## Gaps, Concerns, And Blockers

- No live UI was launched during planning; source-level evidence is strong, but visual acceptance remains manual after implementation.
- If the user later also wants pane-level `Session` badges removed, that is a separate scoped visual decision; current plan removes the screenshot-visible workspace `Session N` count.

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass/Handling |
| --- | --- | --- |
| Agent-launched GUI smoke | Not run by default | Manual/operator visual acceptance after implementation unless explicitly authorized. |
| Runtime sidecar/provider validation | Not applicable | Sample-local tab chrome only; no runtime/provider route changes planned. |
| Human product decision | Clear | No unresolved decision; defaults preserve actionable badges and keyboard focus. |

## Flat Done Ledger

- 2026-05-31: Loaded repo workflow and Avalonia planning context.
- 2026-05-31: Created task worktree `OpenCodeAvalonia-tab-polish-plan` on branch `ai/tab-polish-plan` from `origin/dev`.
- 2026-05-31: Ran four read-only investigate lanes covering session badge, focus outline, layout stability, and validation scope.
- 2026-05-31: Synthesized findings into this implementation handoff plan.
