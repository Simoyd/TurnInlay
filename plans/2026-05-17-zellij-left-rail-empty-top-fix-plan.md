# Zellij Left Rail Empty Top Fix Plan

Date: 2026-05-17

## Scope

Fix the visible empty top-right area in the Zellij SampleHost when workspace headers are toggled to the left rail.

This is a sample-host layout polish fix under `samples/OpenCodeAvalonia.ZellijSampleHost` plus matching headless tests. It does not change runtime behavior, sidecar behavior, reusable product controls, provider/account flow, persistence/recovery, or final Zellij parity claims.

## Root Cause

`MainWindow.BuildShell()` creates a two-row grid where row `0` contains the fixed workspace controls and, in top-tabs mode, the top workspace header host. `ApplyWorkspaceHeaderPlacement()` hides the top workspace header host in left-rail mode, but it still leaves the pane frame in row `1`. That makes row `0`, column `1` empty beside the fixed controls when left-rail mode is active.

## Fix Plan

- Keep the current top-tabs layout: fixed controls and top workspace headers in row `0`, pane frame in row `1` spanning both columns.
- In left-rail mode, move the pane frame to column `1`, row `0`, and span both rows so the pane frame fills the area beside the fixed controls and left rail.
- Keep the left rail in row `1`, column `0` below the fixed controls.
- Add focused headless assertions for pane-frame row/row-span placement in both modes.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-empty-top-fix` on branch `ai/zellij-empty-top-fix`. |
| Root-cause empty top area | Complete | See root-cause section above. |
| Implement row-span layout fix | Complete | `ApplyWorkspaceHeaderPlacement()` now makes the pane frame span rows `0..1` in left-rail mode and return to row `1` in top-tabs mode. |
| Add/update focused tests | Complete | Workspace bar tests assert pane-frame row/row-span/column placement in top and left modes. |
| Validate | Complete with noted rerun instability | Validation evidence below records focused pass, build pass, full sample-host pass, exact reruns, and repeated fast-suite headless instability in unrelated controls/runtime tests. |
| Commit task branch handoff | Complete | The local task branch commit for this plan records the implementation handoff. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final Windows visual acceptance | Screenshot-level layout polish needs operator eye on Windows | User Windows smoke/screenshot review | Automated headless tests can prove grid placement, not final perceived visual density | Implement and validate layout mechanics; report manual smoke as not run | Not yet provided | Open, non-blocking | User can re-run `run-windows.cmd` after handoff. |

## Validation Plan

- Focused Zellij SampleHost layout tests.
- Full Zellij SampleHost test project.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1`.

## Validation Evidence

- Passed: focused workspace layout tests with `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceBar|FullyQualifiedName~WorkspaceHeader" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`2` passed).
- Passed: full Zellij SampleHost tests with `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`34` passed).
- Passed: solution build with `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Failed then narrowed: first sequential fast-suite run with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1` had one runtime streaming timeout and headless `Dispose()` null-reference failures in unrelated Controls/DebugHost tests.
- Passed: exact reruns for the runtime timeout, the affected Controls test, and the affected DebugHost tests.
- Passed: full Controls test project rerun without the speed filter (`187` passed).
- Failed then narrowed: second sequential fast-suite run had one unrelated Controls headless `Dispose()` null-reference failure in `StartAsyncShowsStartupOverlayUntilBuiltInSessionBinds`.
- Passed: exact rerun for `StartAsyncShowsStartupOverlayUntilBuiltInSessionBinds` (`1` passed).
- Current assessment: touched Zellij SampleHost behavior is validated; broad fast-suite command remains affected by unrelated Avalonia headless disposal instability observed in non-touched Controls/DebugHost tests and narrowed by exact reruns.
- Passed: `git diff --check` returned no whitespace errors.
- Passed: targeted conflict-marker scans over C# and Markdown found no conflict markers.
