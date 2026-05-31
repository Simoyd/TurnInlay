# Zellij Workspace Tab Badge Removal, Focus Ring, And Layout Stability Plan

## Status

- Phase: implemented-uncommitted
- Last updated: 2026-05-31
- Current confidence: high after implementation, source-level investigation, max-confidence review, focused sample-host validation, full sample-host validation, and repo fast-suite validation; manual/operator visual acceptance remains not run.
- Next action: coordinator handoff review, optional manual/operator visual acceptance if desired, then local task-branch commit.

## Goal

Remove all workspace-tab state badges/pills, remove the extra blue focus outline around the tab title text, and stop visible 1-2 px tab-strip layout shifts when switching tabs.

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
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` existing tab chrome and hidden-workspace activity assertions.

## Subagent Review Lanes

Initial investigation:

- `session-id-0652` — session badge removal lens.
- `session-id-0651` — focus outline/styling lens.
- `session-id-0650` — layout-shift/stable-measure lens.
- `session-id-0649` — validation and repo-boundary lens.

Max-confidence revised-scope review after the user clarified that no workspace-tab state pills are wanted:

- `session-id-0648` — complete workspace badge removal scope.
- `session-id-0647` — product/sample boundary and behavior consequences.
- `session-id-0646` — badge removal interaction with focus and layout stability.
- `session-id-0645` — validation and test-plan quality.

Synthesis: all lanes agreed this is sample-local workspace tab chrome. The revised plan removes the complete workspace activity badge feature from workspace tabs and accepts that hidden/off-workspace activity will no longer be signaled in the workspace tab strip. No remaining human decision is needed.

## Current Findings

### Workspace-tab state badges

- `BuildWorkspaceHeaderItem` creates and inserts `CreateWorkspaceActivityBadge(tab)` into the workspace tab grid at `MainWindow.cs:1387` and `MainWindow.cs:1463-1471`.
- `CreateWorkspaceActivityBadgeText` emits every workspace-tab state pill: `Approval`, `Error`, `Pending`, `Working`, and passive `Session N` at `MainWindow.cs:2460-2492`.
- `ResolveWorkspaceActivityClass` assigns visual classes for those workspace pills at `MainWindow.cs:2506-2529`.
- `_workspaceActivityBadges`, `UpdateWorkspaceActivityBadge`, `CreateWorkspaceActivityHelpText`, and the `UpdateWorkspaceActivityBadge(ownerTab)` call in `RefreshLightweightPaneActivityChrome` exist only to maintain workspace-tab activity pills.
- The user decision is no state pills in the workspace tab area at all, so the whole workspace-tab badge path should be removed rather than preserving `Working`, `Pending`, `Approval`, or `Error`.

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

- Remove all workspace-level activity badges/pills from workspace tabs, including `Session N`, `Working`, `Pending`, `Approval`, and `Error`.
- Remove the workspace badge layout column and workspace badge update/helper plumbing instead of leaving invisible controls or reserved state-pill space behind.
- Accept that hidden/off-workspace activity is no longer signaled in the workspace tab strip.
- Preserve pane-level activity badges for now; the clarified decision targets the workspace tab area, and pane/placeholder activity badges are separate UI.
- Keep tab select buttons keyboard-focusable and operable; suppress the inner title/presenter outline instead of disabling focus.
- Use stable selected/unselected measurements: no selected-only border thickness, negative margin, divider width, or font-weight changes that alter layout.
- Prefer existing selected background/color as the active cue rather than bold text or inner focus boxes.

## Implementation Handoff

1. Remove the complete workspace activity badge feature from workspace tabs.
   - Remove `activityBadge = CreateWorkspaceActivityBadge(tab)` from `BuildWorkspaceHeaderItem`.
   - Change the workspace header item grid from select + badge + close to select + close only, and move the remove button from the third column to the second column.
   - Remove `_workspaceActivityBadges` and workspace-only badge lifecycle/update plumbing when no callers remain: `CreateWorkspaceActivityBadge`, `UpdateWorkspaceActivityBadge`, `CreateWorkspaceActivityBadgeText`, `CreateWorkspaceActivityHelpText`, and `ResolveWorkspaceActivityClass`.
   - Remove the workspace update call from `RefreshLightweightPaneActivityChrome`.
   - Do not leave invisible workspace badge controls, automation names, help text, or reserved badge columns in the workspace tab area.
   - Keep generic pane-level badge helpers/styles only where still used by pane, stacked-pane, or placeholder UI.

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
   - Add focused workspace-header assertions that no `Workspace activity for ...` controls, `zellijActivityBadge` descendants, or invisible badge columns exist in workspace header items.
   - Replace `HiddenWorkspaceSessionActivityUpdatesWorkspaceBadgeWithoutHydratingPane` with coverage that hidden workspace activity does not hydrate hidden panes and does not render any workspace activity badge.
   - Add layout-stability assertions comparing header/tab bounds before and after workspace switching, including a three-workspace top-strip case and left-rail placement where practical.

## Acceptance Criteria

- Workspace tab headers show no state badge/pill of any kind: no `Session N`, `Working`, `Pending`, `Approval`, `Error`, hidden badge box, or reserved badge column.
- Clicking/focusing a tab does not draw an extra blue outline around the tab title text/presenter.
- The selected workspace tab still has a whole-tab selected state.
- Switching workspace tabs does not move the tab strip, tab labels, or adjacent pane layout by a measured pixel due to selected-state styling.
- Keyboard tab selection/context-menu behavior still works.
- Hidden/off-workspace activity still does not hydrate hidden panes, but it also no longer renders a workspace-tab activity marker.

## Validation Strategy

- Focused first pass after implementation:
  `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceFocusRestoreUsesWorkspaceIdWhenAutomationNamesAreDuplicated|FullyQualifiedName~WorkspaceTabShellClickSelectsBlankTabSurfaceAndRestoresSelectFocus|FullyQualifiedName~WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~HiddenWorkspaceSessionActivityDoesNotRenderWorkspaceBadgeOrHydratePane|FullyQualifiedName~WorkspaceHeaderSelectionDoesNotShiftTabBounds|FullyQualifiedName~StackedSubTabSelectionUsesStableTypography"`
- Then full Zellij sample-host tests:
  `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
- Then repo fast suite:
  `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Docs/diff checks for the plan/docs portion: `git diff --check` and conflict-marker scan.
- Manual/operator UI acceptance remains not run and operator-owned for subjective jank/polish: top tabs, left rail, stacked subtabs, long titles, hover/focus, and high-DPI feel.

## Validation Results

- `git diff --check`: passed.
- Conflict-marker scan over changed files: passed.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`: passed, 163/163.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed. Project summary: Core 16, LspBroker 13, Runtime 399, ZellijSampleHost 163, Controls 261, DebugHost 25.
- `Risk=` search under `tests/*.cs`: no matches found; no risk-targeted group identified.
- Agent-launched GUI/app smoke: not run by scope; manual UI acceptance remains not run.

## Human Decisions

None. The user explicitly decided that no state pills belong in the workspace tab area; the implementation should remove the complete workspace-tab badge feature.

## Gaps, Concerns, And Blockers

- No live UI was launched by the agent; source/test evidence is strong, but subjective visual acceptance remains manual/operator-owned and not run.
- If the user later also wants pane-level or stacked-pane `Session` badges removed, that is a separate scoped visual decision; current plan removes all workspace-tab state badges only.

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass/Handling |
| --- | --- | --- |
| Agent-launched GUI smoke | Not run by scope | Manual/operator visual acceptance remains not run unless explicitly authorized. |
| Runtime sidecar/provider validation | Not applicable | Sample-local tab chrome only; no runtime/provider route changes planned. |
| Human product decision | Clear | User chose no workspace-tab state pills; no replacement workspace-tab attention cue is planned. |

## Flat Done Ledger

- 2026-05-31: Loaded repo workflow and Avalonia planning context.
- 2026-05-31: Created task worktree `OpenCodeAvalonia-tab-polish-plan` on branch `ai/tab-polish-plan` from `origin/dev`.
- 2026-05-31: Ran four read-only investigate lanes covering session badge, focus outline, layout stability, and validation scope.
- 2026-05-31: Synthesized findings into this implementation handoff plan.
- 2026-05-31: User rejected all workspace-tab state badges/pills, including `Working`, `Pending`, `Approval`, and `Error`.
- 2026-05-31: Ran four max-confidence read-only review lanes for the revised no-workspace-badges scope.
- 2026-05-31: Revised this plan to remove the complete workspace activity badge feature from workspace tabs.
- 2026-05-31: Implemented sample-local workspace tab polish: removed workspace tab activity badge controls/plumbing, neutralized workspace-select focus outline paint while preserving focusability, stabilized workspace/stacked-tab typography and workspace tab border measurement, and removed selected-only workspace tab margins/dividers.
- 2026-05-31: Updated Zellij SampleHost tests for no workspace tab badges, transparent focused workspace select chrome, top/left workspace tab measurement stability, and stable stacked-subtab typography.
- 2026-05-31: Validation passed: focused Zellij tab-polish test filter, then full `OpenCodeAvalonia.ZellijSampleHost.Tests` project.
- 2026-05-31: Post-implementation validation passed: `git diff --check`, conflict-marker scan over changed files, full `OpenCodeAvalonia.ZellijSampleHost.Tests` project at 163/163, and repo fast suite `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with Core 16, LspBroker 13, Runtime 399, ZellijSampleHost 163, Controls 261, DebugHost 25.
- 2026-05-31: `Risk=` search under `tests/*.cs` found no matches, so no risk-targeted group was identified; GUI/app smoke and manual UI acceptance remained not run by scope.
