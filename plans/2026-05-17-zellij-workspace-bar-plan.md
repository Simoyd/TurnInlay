# Zellij Workspace Bar Polish Plan

Date: 2026-05-17

## Scope

Implement the requested Zellij SampleHost top-chrome simplification:

- Remove the large title/guidance header from the sample host.
- Keep a compact fixed controls rectangle in the top-left of the workspace bar.
- Add a control that toggles workspace headers between top tabs and a left-side list.
- Keep the fixed controls rectangle visually part of the workspace bar in both orientations.
- Include `+ Pane`, layout selection, and `WS` controls in that fixed rectangle.
- Remove the previous/next layout buttons from this visible sample chrome.
- Add a `WS` button to each workspace header.

This is sample-host polish under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests only unless investigation proves a reusable control/runtime gap. It does not promote final Zellij parity, persistence/recovery, provider/account UI, or runtime behavior changes into current scope.

## Subagent Investigation Plan

Requested lane count: 3 read-only `investigate` lanes with the user's requested `gpt-5.5`/`xhigh` intent included in prompts. The task tool does not expose explicit model or reasoning selectors, so the prompts state the requested high-reasoning mode directly.

| Lane | Scope | Task/session id | Status |
| --- | --- | --- | --- |
| UI structure | Current `MainWindow`/sample XAML-equivalent layout shape and minimal visual implementation path | `session-id-1074` | Complete |
| State/commands | Existing workspace/pane/layout state, command/event path, and safest behavior for the orientation toggle and `WS` buttons | `session-id-1073` | Complete |
| Tests/validation | Existing headless test coverage, missing assertions, validation commands, and accessibility names adjacent to touched UI | `session-id-1072` | Complete |

## Subagent Synthesis Notes

- All lanes agree the work should remain sample-local in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` plus matching headless tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Current chrome is built programmatically in `MainWindow.BuildToolbar()` as a full-width bordered vertical stack with title, guidance, workspace buttons, workspace path box, layout selector, previous/next buttons, and `+ Pane`.
- The smallest safe implementation is to replace that toolbar with a compact workspace bar: fixed controls block first, workspace headers rendered beside it in top mode or in a left rail in left-list mode, with existing layout selector and add-pane wiring preserved.
- Previous/next layout buttons can be removed from visible chrome while keeping `CycleLayout(int delta)` as a programmatic/test helper unless a separate cleanup is requested.
- The main open product/UX ambiguity is what `WS` should do. Existing code only has workspace tab/path concepts; the safest non-destructive interpretation is to focus/show workspace path editing, but this needs user confirmation.
- Validation should add focused headless assertions for compact controls, absent previous/next buttons, orientation toggle, per-workspace `WS` buttons, and existing `+ Pane`/layout selector behavior before broader fast-suite validation.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-workspace-bar` on branch `ai/zellij-workspace-bar` from `origin/dev`. |
| Run requested investigation lanes | Complete | Read-only lane reports recorded in the subagent investigation table and synthesis notes. |
| Ask implementation-confidence questions | Complete | User chose edit-workspace `WS`, real left rail, top tabs by default, and a modal workspace editor with typable path plus Browse button. |
| Implement compact workspace bar | Complete | `MainWindow` now uses a fixed compact controls block, top/left workspace header placement, per-header `WS`, and no title/guidance/previous-next buttons. |
| Validate focused behavior | Complete | Validation evidence below records focused tests, full sample-host tests, build, sequential fast-suite pass, and the initial parallel fast-suite failure/rerun. |
| Commit task branch handoff | Complete | Local task branch commit `82768c8` recorded the implementation handoff. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact `WS` button behavior | `WS` controls could navigate, open a workspace chooser, toggle orientation, or focus workspace state depending on user intent | User decision on what `WS` should do in the fixed rectangle and per workspace header | The screenshot/request names the buttons but not the action | Implement `WS` as an edit-workspace affordance using a modal dialog | Confirmed by user | Resolved | Done. |
| Fixed rectangle dimensions/content priority | Layout could be too wide/narrow at small window sizes | User preference for compactness if controls overflow | Agent can infer approximate density but not exact UX tolerance | Keep compact power-user density, no title/guidance, preserve accessible names | Accepted by implementation | Resolved | Done. |
| Manual visual acceptance | Screenshot-level polish may require operator judgment on Windows | User Windows smoke/screenshot review | Agent cannot see final Windows-rendered UI unless user runs it | Use headless tests/build and report manual smoke not run | Unconfirmed | Open, non-blocking | Report manual Windows smoke as not run. |

## Validation Plan

- Focused Zellij SampleHost tests that cover changed shell layout/state.
- `dotnet build OpenCodeAvalonia.sln` if project code changes.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless validation time/tooling blocks it.
- Risk-targeted slow tests only if touched code maps to a documented slow risk group.

## Validation Evidence

- Passed: focused Zellij workspace-bar tests with `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceBar|FullyQualifiedName~WorkspaceHeader|FullyQualifiedName~WorkspaceEditor|FullyQualifiedName~AddPaneButton" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`4` passed).
- Passed: full Zellij SampleHost test project with `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`31` passed).
- Passed: solution build with `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Failed then narrowed: standard parallel fast-suite command `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` produced Zellij headless cross-thread failures during parallel project execution and one runtime test failure (`RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble`, expected `Running`, actual `Ready`).
- Passed: exact runtime rerun for `RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble` with the runtime test project (`1` passed).
- Passed: sequential fast-suite rerun with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1` (Core `15`, Runtime `216`, Controls `170`, DebugHost `20`, ZellijSampleHost `31` all passed).
- Passed: `git diff --check` returned no whitespace errors.
- Conflict-marker scan: no markers found by the targeted grep-tool scans over edited C# and Markdown paths.
- Not run: Windows/manual visual smoke; requires user/operator launch and screenshot review.
