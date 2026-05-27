# DebugHost Desktop Size Match Plan

## Scope

Update `samples/OpenCodeAvalonia.DebugHost` so its main window uses the same precomputed desktop size and startup centering as `samples/OpenCodeAvalonia.ZellijSampleHost`.

## Investigation

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` hard-codes `DefaultWindowWidth = 1536`, `DefaultWindowHeight = 832`, and assigns `WindowStartupLocation = WindowStartupLocation.CenterScreen` with a comment that these are 80% of a 1920x1040 desktop work area.
- `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml` currently hard-codes `Width="1500"` and `Height="900"` and does not set `WindowStartupLocation`.
- `tests/OpenCodeAvalonia.DebugHost.Tests/DebugHostTests.cs` currently asserts the old DebugHost width and height in `MainWindowUsesSideBySideDebugHostLayoutWithAccessibleControls`.

## Implementation Plan

1. Change DebugHost `MainWindow.axaml` to hard-code `Width="1536"`, `Height="832"`, and `WindowStartupLocation="CenterScreen"`.
2. Update the DebugHost layout test to assert the matching sample-host size and centered startup location.
3. Run focused DebugHost tests, then the repo fast test suite if practical.
4. Inspect diff and commit the task branch.

## Done Ledger

- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-debug-host-size` on branch `ai/debug-host-size` from fetched `origin/dev`.
- [x] Investigated SampleHost and DebugHost window sizing/centering sources.
- [x] Implemented DebugHost hard-coded size and center-screen startup.
- [x] Updated matching automated test coverage.
- [x] Ran validation and recorded results.
- [x] Created local task-branch handoff commit.

## Validation

- `dotnet test "tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj" --filter "MainWindowUsesSideBySideDebugHostLayoutWithAccessibleControls" --no-restore -m:1` — passed after an initial parallel build file-lock failure was rerun serially.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1` — passed.

## Manual Blocker And Bypass Ledger

- No manual UI smoke is planned; repo policy reserves app/window launches for explicit operator authorization. Automated headless tests will cover the window property values.
- No bypasses accepted or used.
