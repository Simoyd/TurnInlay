# Zellij Pane Frame Removal Plan

Date: 2026-05-17

## Request

Remove the extra dark card/bubble around the Zellij-style panes in `samples/OpenCodeAvalonia.ZellijSampleHost` so the panes fill the available sample area and align with the workspace controls/header edge instead of being inset by an additional wrapper margin/padding.

The screenshot annotation points at the current left-edge mismatch: the compact workspace controls start at the root shell edge, while the visible pane content starts farther right because the pane layout is wrapped in a dark framed `Border` with padding.

## Scope

- Sample-host-only visual/layout polish in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- Matching headless shell/layout assertions in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- No runtime, contracts, sidecar, provider/account, persistence/recovery, archive/delete/kill, or reusable control API changes.
- No new shared sample orchestration layer.

## Current Code Observations

- `MainWindow.BuildShell()` creates `_paneFrame` as a `Border` named `Sample pane layout frame` with:
  - background `#05080D`
  - border brush `#283241`
  - corner radius `14`
  - padding `10`
  - child `_paneGrid`
- `_paneGrid` is the actual Zellij resolved layout host. Its child panes are then wrapped individually by `BuildPaneChrome()`.
- `ApplyWorkspaceHeaderPlacement()` positions `_paneFrame` differently for top-header and left-rail modes.
- Existing tests assert the presence and grid placement of `Sample pane layout frame`, so they should be updated to assert the pane grid/layout host placement instead.

## Implementation Plan

1. Replace the outer `_paneFrame` wrapper with direct placement of `_paneGrid` in the root shell grid.
   - Delete the dedicated dark `Border` allocation around `_paneGrid`.
   - Keep `_paneGrid.RowSpacing` and `_paneGrid.ColumnSpacing` for split gutters between panes unless visual review proves those gutters are part of the reported extra wrapper.
   - Keep per-pane chrome from `BuildPaneChrome()` unless the user asks to remove individual pane borders too.
2. Rename the backing field from `_paneFrame` to a more accurate layout host if needed, or eliminate the field entirely if `_paneGrid` can be positioned directly.
3. Update `ApplyWorkspaceHeaderPlacement()` to set `Grid.Row`, `Grid.RowSpan`, `Grid.Column`, and `Grid.ColumnSpan` on `_paneGrid` instead of `_paneFrame`.
4. Add an automation name to `_paneGrid` such as `Sample pane layout host` if tests need a stable accessible lookup after removing the frame border.
5. Update headless tests:
   - Assert `Sample pane layout frame` no longer exists.
   - Assert the pane layout host occupies the same grid cells previously occupied by the frame in top-header mode and left-rail mode.
   - Assert no extra wrapper border/padding remains between the shell grid cell and pane chrome.
6. Run focused Zellij SampleHost tests first, then the repo's standard code-write validation if implementation proceeds.

## Acceptance Criteria

- The extra dark framed card around all panes is gone.
- The first visible pane edge aligns with the compact workspace controls/header shell edge in top-header mode.
- Left-rail mode still positions panes to the right of the workspace list and preserves pane state across toggles.
- Zellij split spacing between panes remains intentional and limited to inter-pane gutters, not outer wrapper padding.
- Tests cover the removed frame and updated layout host placement.

## Risks And Notes

- The root shell still has its existing outer `Margin = 12`; this plan does not remove the app-wide window inset because the screenshot complaint is about the extra pane wrapper inside that shell.
- `BuildPaneChrome()` still gives each individual pane a border/background. If the desired final look is borderless individual panes too, that is a separate visual choice and should be confirmed before changing pane-level chrome.
- Manual Windows visual acceptance is still useful because Avalonia rendering, DPI, and theme resources can make small spacing differences easier to judge from a screenshot than from headless tests.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-plan-zellij-pane-card` on branch `ai/plan-zellij-pane-card` from `origin/dev`. |
| Inspect current Zellij pane layout structure | Complete | Reviewed `MainWindow.BuildShell()`, `BuildPaneChrome()`, `ApplyWorkspaceHeaderPlacement()`, and related Zellij SampleHost tests. |
| Create structured implementation plan | Complete | This file records scope, implementation steps, acceptance criteria, risks, validation, and ledgers. |
| Implement pane-frame removal | Pending | Plan-only request; implementation is intentionally not performed in this task. |
| Validate implementation | Pending | To be run when implementation proceeds. |
| Validate docs-only plan | Complete | `git diff --check`, conflict-marker scan, and status/diff review completed; see Validation Evidence. |
| Commit task branch handoff | Complete | Local task-branch commit records this plan; final response reports the commit hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact boundary between outer frame and per-pane chrome | Avoid removing more visual structure than requested | User screenshot review if individual pane borders should also disappear | The request names the dark extra card around panes, not necessarily each pane's own chrome | Remove only the outer layout frame first; keep pane chrome | Not yet confirmed beyond screenshot annotation | Open, non-blocking | Implement the outer-frame removal first; ask only if user later wants borderless panes too. |
| Manual visual proof | Pixel alignment and perceived margin in Windows-rendered sample | User/operator Windows smoke screenshot after implementation | This plan-only task does not launch the Windows UI | Use headless layout tests and report manual smoke as not run until a visual run occurs | Not requested for plan | Open, non-blocking | Run `run-windows.cmd`/screenshot review during or after implementation if requested. |

## Validation Plan

For this plan-only docs task:

- `git diff --check`
- conflict-marker scan over edited Markdown
- `git status --short` and diff/stat review before commit
- Product tests: not applicable because this task changes only a plan document.

For the later implementation:

- Focused Zellij SampleHost tests covering compact workspace/pane host layout.
- Full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`, using `-m:1` if the known headless parallelism issue appears.
- Manual Windows visual smoke: not required for headless correctness, but recommended for screenshot-level polish.

## Validation Evidence

- Passed: `git diff --check` and staged `git diff --cached --check` returned no whitespace errors.
- Passed: conflict-marker scan over the edited plan returned no marker files.
- Reviewed: `git status --short` showed only this new plan file before commit.
- Product build/tests: not applicable for this plan-only docs change.
