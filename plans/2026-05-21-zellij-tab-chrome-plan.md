# Zellij Tab Chrome Cleanup Plan

Date: 2026-05-21
Status: Implementation applied in this task worktree; targeted Zellij SampleHost validation and broader fast-suite automated validation reported passed, final handoff checks completed, and manual UI validation still pending.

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

## Pre-Implementation Code Evidence

- At planning time, `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` hosted workspace controls directly beside `_tabButtons`, built separate select/menu/close controls per workspace, used `Content = "+ Workspace"`, and switched the same header content between horizontal top strip and vertical left rail.
- At planning time, `samples/OpenCodeAvalonia.ZellijSampleHost/HoldToCloseButton.cs` drew an idle gray ellipse before hold progress, so the ring was visible even when not holding.
- At planning time, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml` included `zellijWorkspaceSelect`, `zellijWorkspaceAction`, and `zellijWorkspaceHoldClose`; the close hover style created a button-like background/border.
- At planning time, `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` asserted the separate menu button, add-workspace text, sizing, classes, and left-rail widths.

## Scope Boundaries

- This is sample-host visual/input polish under `samples/OpenCodeAvalonia.ZellijSampleHost`, matching tests, and directly stale docs/current-state wording only.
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
   - Keep the tab bubble as a non-interactive visual container with sibling focusable controls inside it; do not nest a `HoldToCloseButton` inside another `Button`.
   - Keep the close control small enough to fit horizontal tabs and the left rail.
   - Preserve the one-workspace disable behavior and existing hold-to-remove semantics.

3. Change idle/hold close visuals.
   - In `HoldToCloseButton.Render(...)`, skip drawing any ellipse while not actively holding.
   - Draw only the active progress/completed ring during an active hold, including immediate press/keyboard-hold feedback even before measurable progress is greater than zero.
   - Treat the no-idle-ring behavior as applying consistently to all sample-host `HoldToCloseButton` usages unless implementation proves a real separate affordance is needed.
   - Guard pointer hold startup so primary/left pointer input begins a hold; right-click/middle-click must not start or capture a close hold.
   - Adjust `zellijWorkspaceHoldClose` styles so hover alone does not make an always-visible circle; hover may change `X` color, but the circular affordance must be hold-only.
   - Preserve visible keyboard focus after removing the hover/idle circle.

4. Simplify add-workspace text.
   - Change visual content from `+ Workspace` to `+`.
   - Preserve `AutomationProperties.SetName(button, "Add workspace")` and tooltip text so accessibility/test semantics remain descriptive.
   - Keep a reasonable minimum hit target/padding so the `+` button does not collapse to a tiny target.
   - Re-check horizontal and vertical widths after shortening the visual label.

5. Add separators only where requested.
   - Add a stronger separator between `BuildWorkspaceControls()` and `_tabButtons` in horizontal top-strip mode.
   - Avoid duplicate or noisy separators in the vertical left rail; use the already-present left-rail/card separation there.
   - Add subtle visual separation between unselected horizontal tabs, preferably via border/margin/classes on tab containers instead of inserting extra child controls.
   - If separator controls are inserted, they must be visual-only, non-focusable/non-hit-testable, and absent or hidden in vertical rail mode.
   - Do not add separators between vertical tabs when `_workspaceHeadersOnLeft` is true.

6. Update placement logic.
   - If a dedicated separator control is added between controls and tabs, have `ApplyWorkspaceHeaderPlacement()` switch its orientation, visibility, margin, and dimensions for top vs left rail.
   - Ensure `RenderActiveTab()` sets orientation/classes needed to distinguish horizontal vs vertical tab separators without stale classes after toggling.

7. Update tests.
   - Replace assertions for `Open workspace menu ...` buttons with assertions that the tab/select container has a context menu with Rename and Change workspace path items.
   - Preserve tests that menu/context actions for an inactive workspace target that workspace without selecting it.
   - Assert the visual add button content is `+` while accessible name remains `Add workspace`.
   - Assert there is no visible/menu `⋮` button.
   - Assert `HoldToCloseButton` remains inside each tab item and keeps compact sizing.
   - Cover right-click/middle-click not starting a hold and close-button input not selecting the tab.
   - Add/adjust tests for horizontal-only unselected-tab separator presence and no per-tab separators in vertical mode.
   - Add/adjust a `HoldToCloseButton` rendering/state test, or explicitly record final idle-ring acceptance as manual UI validation if pixel/render proof is not practical.

8. Update current-state docs.
   - Update `docs/architecture/current-state.md` wording that described the old visible workspace menu button and long add-workspace label so it matches the implemented sample-host tab chrome.

## Max-Confidence Review Synthesis

- Review lanes used: 4 read-only `investigate` lanes covering UX/accessibility, implementation coupling, input/state semantics, and tests/validation/handoff.
- Human-needed decisions: none; conservative defaults are sufficient.
- No true implementation blocker was found.
- Decided defaults before implementation:
  - Preserve sample-local scope and existing workspace behavior: left-click selects, context-menu actions target the clicked workspace without selecting it, and removal-pending guards keep their current target/all-workspace semantics.
  - Avoid nested buttons; use a visual tab bubble/container around sibling focusable select and close controls.
  - Attach the context menu to a focusable tab/select surface and preserve keyboard-accessible actions, e.g. context-menu key/Shift+F10 support where Avalonia exposes it.
  - Do not let right-click or middle-click on the close control start/capture a hold.
  - Prefer style/class/border-based separators over inserted controls; inserted separators, if used, must be visual-only and vertical-mode-hidden.
  - Treat pixel-perfect separator strength, right-click feel, and hold-ring timing as manual visual acceptance items unless explicitly delegated for UI smoke.
- Material implementation note: update affected menu tests/helpers beyond the two named chrome tests, especially workspace menu path/order tests and workspace removal hold tests.

## Validation Plan

- Run targeted sample-host tests after implementation:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState"`
- Run expanded targeted sample-host coverage for menu/right-click/rename/path/remove/hold behavior affected by removing the visible menu button.
- Run broader fast suite when code changes land:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Docs/plan validation for docs edits:
  - `git diff --check`
  - conflict-marker scan over edited Markdown.
- Manual UI validation remains required for final visual acceptance of tab spacing, right-click feel, hold ring timing, and screenshot parity unless the user explicitly delegates an app launch.

## Validation Evidence To Date

- passed: targeted filtered Zellij SampleHost tests reported by the implementation lane: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1 --filter "MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|WorkspaceContextMenuPathActionTargetsClickedWorkspaceWithoutSelecting|WorkspaceSelectSurfaceContextMenuExposesRenameAndPathActionsInOrder|WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval|WorkspaceRemovalHoldCanCompleteFromKeyboard|HoldToCloseButtonStartsPointerHoldOnlyForPrimaryInput"` (7 passed).
- passed: full Zellij SampleHost test project reported by the implementation lane with `--no-restore -m:1` (61 passed).
- passed: `git diff --check` and conflict-marker scan reported by the implementation lane.
- passed: broader fast suite reported by the validation lane: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`. Observed results: Core 15 passed, Zellij SampleHost 61 passed, Runtime 317 passed, DebugHost 22 passed, Controls 217 passed; total 632 passed, 0 failed, 0 skipped.
- passed: validation-lane `git diff --check`; no output.
- passed: validation-lane conflict-marker scan over changed source/test/docs files; `No conflict markers found.`
- passed: validation-lane post-validation status review; only expected modified files were present. Normal test outputs may have been produced.
- not run: manual UI/app smoke; still pending operator authorization/validation.
- passed: final handoff review found only expected task-scope files, no staged pre-existing changes, no unresolved conflicts, and no generated/noise files.

## Flat Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Loaded Avalonia guidance for the UI implementation plan.
- [x] Created an exclusive task worktree for the planning slice; subsequent implementation reused this task worktree.
- [x] Inspected current tab/header/close/menu implementation and relevant tests.
- [x] Recorded the requested tab chrome cleanup plan before implementation began.
- [x] Ran 4 read-only max-confidence review lanes and synthesized findings into this plan.
- [x] Implemented the sample-host tab chrome cleanup in this task worktree under sample-host code/tests and directly stale current-state docs.
- [x] Targeted filtered Zellij SampleHost tests reported passed by the implementation lane (7 passed).
- [x] Full Zellij SampleHost test project reported passed by the implementation lane (61 passed).
- [x] `git diff --check` and conflict-marker scan reported passed by the implementation lane.
- [x] Broader fast suite validation reported passed by the validation lane (632 passed, 0 failed, 0 skipped).
- [ ] Manual UI validation is pending operator authorization and has not been run.
- [x] Final validation review and task-branch handoff checks completed.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Implementation | Completed in task worktree | The planning-only blocker no longer applies; implementation changes are present but uncommitted in the existing task worktree. |
| Max-confidence review | Completed | Four read-only investigate lanes reviewed the plan; no human-needed decisions or true blockers were found. |
| Automated validation | Complete | Targeted and full Zellij SampleHost test runs were reported passed by the implementation lane; broader fast suite, `git diff --check`, conflict-marker scan, and post-validation status review were reported passed by the validation lane. |
| Manual UI smoke | Not run | Agent is not authorized to launch the UI/app for this task; visual acceptance remains pending operator-run validation unless explicitly delegated. |
| Final handoff | Complete | Final handoff review found only expected task-scope files; this task-branch commit is the durable local handoff. |
| Runtime/sidecar proof | Not applicable | Planned work is sample-host chrome/input polish, not runtime/session behavior. |
| Bypasses used | None accepted | Manual UI validation remains pending/not run and is not treated as passed or bypassed. |
