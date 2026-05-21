# Zellij Tab Chrome Cleanup Plan

Date: 2026-05-21
Status: Planned only; no implementation in this task per user request.

## Requested Outcome

Clean up the Zellij SampleHost workspace tab strip so it behaves and reads like tabs instead of a cluster of separate controls:

- Remove the visible vertical triple-dots workspace menu button.
- Move workspace actions to a right-click context menu on the tab itself.
- Put the hold-to-close `X` visually inside the tab bubble.
- Change `+ Workspace` to `+` while keeping an accessible name/tooltip for adding a workspace.
- Show the circular hold/progress ring around the `X` only while the user is actively holding/clicking it; do not show an idle ring.
- Add visible separation between unselected horizontal tabs.
- Add a stronger separator between the corner controls and the tabs.
- Preserve the existing vertical rail separation and do not add separators between tabs when workspace headers are vertical.

## Current Code Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
  - `_workspaceHeaderContent` currently hosts `BuildWorkspaceControls()` followed directly by `_tabButtons` with `Spacing = WorkspaceChromeGap`.
  - `BuildWorkspaceHeaderItem(...)` currently creates three sibling controls per workspace: select button, `⋮` menu button, and `HoldToCloseButton` in a `StackPanel`.
  - `CreateAddWorkspaceButton()` currently uses `Content = "+ Workspace"`.
  - `ApplyWorkspaceHeaderPlacement()` switches the same header content between horizontal top strip and vertical left rail.
- `samples/OpenCodeAvalonia.ZellijSampleHost/HoldToCloseButton.cs`
  - `Render(...)` currently draws an idle gray ellipse before hold progress, so the ring is visible even when not holding.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`
  - Existing button styles include `zellijWorkspaceSelect`, `zellijWorkspaceAction`, and `zellijWorkspaceHoldClose`; the close hover style currently creates a button-like background/border.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`
  - `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome` and `WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState` assert the current separate menu button, add-workspace text, sizing, classes, and left-rail widths.

## Scope Boundaries

- This is sample-host visual/input polish under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests only.
- Do not change reusable control/runtime contracts under `src/` unless implementation later exposes a real reusable gap.
- Do not add sample orchestration or shared sample infrastructure.
- Do not launch UI/app smoke commands from an agent unless explicitly authorized for that exact launch; visual acceptance remains manual/operator-owned.
- Do not implement archive/reopen, destructive retention, provider/account, persistence, fork/select-turn parity, or other deferred Zellij parity work in this slice.

## Implementation Plan

1. Reshape the top/left workspace header item.
   - Replace the current per-tab `StackPanel` of select/menu/close siblings with a single tab bubble container that owns the select area and the close button.
   - Attach the existing `ContextMenu` to the tab bubble or select button so right-click opens Rename / Change workspace path.
   - Remove the `⋮` menu button and its automation/tooltip expectations.
   - Keep left-click selecting the workspace and keep removal-pending disablement consistent with the current behavior.

2. Put the `X` inside the tab bubble.
   - Make the tab bubble layout include title text and `HoldToCloseButton` as internal content.
   - Keep the close control small enough to fit horizontal tabs and the left rail.
   - Preserve the one-workspace disable behavior and existing hold-to-remove semantics.

3. Change idle/hold close visuals.
   - In `HoldToCloseButton.Render(...)`, skip drawing any ellipse when `_progress <= 0`.
   - Draw only the active progress/completed ring during an active hold.
   - Adjust `zellijWorkspaceHoldClose` styles so hover alone does not make an always-visible circle; hover may change `X` color, but the circular affordance must be hold-only.

4. Simplify add-workspace text.
   - Change visual content from `+ Workspace` to `+`.
   - Preserve `AutomationProperties.SetName(button, "Add workspace")` and tooltip text so accessibility/test semantics remain descriptive.
   - Re-check horizontal and vertical widths after shortening the visual label.

5. Add separators only where requested.
   - Add a stronger separator between `BuildWorkspaceControls()` and `_tabButtons` in horizontal top-strip mode.
   - Avoid duplicate or noisy separators in the vertical left rail; use the already-present left-rail/card separation there.
   - Add subtle visual separation between unselected horizontal tabs, likely via narrow border/margin on tab containers or an inserted separator between non-active tab bubbles.
   - Do not add separators between vertical tabs when `_workspaceHeadersOnLeft` is true.

6. Update placement logic.
   - If a dedicated separator control is added between controls and tabs, have `ApplyWorkspaceHeaderPlacement()` switch its orientation, visibility, margin, and dimensions for top vs left rail.
   - Ensure `RenderActiveTab()` sets orientation/classes needed to distinguish horizontal vs vertical tab separators without stale classes after toggling.

7. Update tests.
   - Replace assertions for `Open workspace menu ...` buttons with assertions that the tab/select container has a context menu with Rename and Change workspace path items.
   - Assert the visual add button content is `+` while accessible name remains `Add workspace`.
   - Assert there is no visible/menu `⋮` button.
   - Assert `HoldToCloseButton` remains inside each tab item and keeps compact sizing.
   - Add/adjust tests for horizontal-only unselected-tab separator presence and no per-tab separators in vertical mode.
   - Add/adjust a `HoldToCloseButton` rendering/state test if practical, or at minimum cover state/class behavior and leave final visual ring proof to manual UI validation.

## Validation Plan

- Run targeted sample-host tests after implementation:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState"`
- Run broader fast suite when code changes land:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Docs/plan validation for this planning-only task:
  - `git diff --check`
  - conflict-marker scan over edited Markdown.
- Manual UI validation remains required for final visual acceptance of tab spacing, right-click feel, hold ring timing, and screenshot parity unless the user explicitly delegates an app launch.

## Flat Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Loaded Avalonia guidance for the future UI implementation plan.
- [x] Created an exclusive task worktree for this planning-only write.
- [x] Inspected current tab/header/close/menu implementation and relevant tests.
- [x] Recorded the requested tab chrome cleanup plan without implementing UI changes.
- [ ] Implementation changes are intentionally not started in this task.
- [ ] Automated product/sample validation is intentionally not run for implementation behavior in this task.
- [ ] Manual UI validation is pending future implementation and operator authorization.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Implementation | Blocked by current user instruction | User explicitly requested a plan MD only and said not to implement. |
| Manual UI smoke | Not run | Agent is not authorized to launch the UI/app for this task; future visual acceptance should be operator-run unless explicitly delegated. |
| Runtime/sidecar proof | Not applicable | Planned work is sample-host chrome/input polish, not runtime/session behavior. |
| Bypasses used | None | No implementation or product validation bypass was used. |
