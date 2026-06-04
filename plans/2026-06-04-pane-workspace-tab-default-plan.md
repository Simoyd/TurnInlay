# Pane Workspace Tab Default Reset Plan

## Scope

Implement a sample-host pane-level action that resets a pane workspace back to the owning tab's current default workspace. Keep the change sample-local unless a real reusable product gap is discovered.

## Constraints

- Work only in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-pane-workspace-tab-default` on `ai/pane-workspace-tab-default`.
- Do not touch `src/` product APIs unless a fail-closed reusable gap is found and reported.
- Do not create sample orchestration layers.
- Do not launch GUI/sample hosts.
- Do not commit, push, merge, or clean up in this lane.

## Implementation Plan

- Add pane state for the reset affordance alongside the existing workspace toolbar state.
- Add a narrow helper that determines whether a pane can be reset to the owning tab default.
- Render a compact `Tab default` action beside `Change workspace...` in the pane toolbar detail.
- Wire the action through `ChangePaneWorkspaceAsync(pane, ownerTab.Workspace)` so existing override-clearing and restart/retarget behavior stays authoritative.
- Update `UpdatePaneButtons` so reset action visibility/enabled state follows workspace edit/removal/operation guards.
- Update sample-host docs if workspace controls are documented.
- Add or update Zellij SampleHost tests for action visibility/enabled behavior, override clearing/persistence, and the tab-default-retarget case.

## Done Ledger

- Read repo instructions and loaded `worktree-flow` and `avalonia` guidance.
- Created exclusive WSL task worktree from fetched `origin/dev`.
- Verified task worktree root, branch, and status before edits.
- Reviewed plan conventions in `plans/README.md`.
- Recorded initial implementation plan before substantive code edits.
- Added sample-local pane reset button state and toolbar rendering.
- Added reset eligibility logic for explicit pane overrides and started panes still running a stale pre-tab-default-change workspace.
- Wired the `Tab default` action through `ChangePaneWorkspaceAsync(pane, ownerTab.Workspace)` instead of directly mutating pane override state.
- Updated the Zellij SampleHost README workspace-control summary.
- Added focused Zellij SampleHost tests for toolbar shape, action visibility, tab-default retargeting, override clearing, and persisted override clearing.

## Manual Blocker And Bypass Ledger

- GUI/sample-host launch validation is out of scope by user instruction; do not run `dotnet run` or equivalent UI launch commands.
- No provider credentials, sidecar artifact proof, or manual QA checkpoints are required for this sample-local toolbar action unless implementation uncovers runtime/product behavior changes.
- No bypasses were used.

## Validation Ledger

- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "PaneTabDefaultResetButton|PaneToolbarDetailUsesCompactGridAndCompactHeaderActions|StartupRequestedAndWorkspaceButtonsUpdateCurrentlyRenderedToolbarContent|RuntimeStartupFailureKeepsWorkspaceButtonVisibleAndRetargetsWithoutRestarting"` failed during build with `AVLN9999` PDB file-lock contention in `OpenCodeAvalonia.Controls`; no test assertion failures were reported.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "PaneTabDefaultResetButton|PaneToolbarDetailUsesCompactGridAndCompactHeaderActions|StartupRequestedAndWorkspaceButtonsUpdateCurrentlyRenderedToolbarContent|RuntimeStartupFailureKeepsWorkspaceButtonVisibleAndRetargetsWithoutRestarting" -m:1` passed: 5 passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 16, Runtime 510, Controls 316, DebugHost 69, ZellijSampleHost 189, LspBroker 13.

## Handoff State

- Implemented and validated locally; no commit requested for this lane.
