# Zellij Percent Layout Fix Plan

## Scope
- Fix the Zellij sample host layout sizing bug where `size="60%"` in a sibling split renders as `60*` beside an unsized `1*` sibling, compressing the remaining panes into a tiny strip.
- Keep the work limited to sample-host layout behavior and docs/tests that describe that sample-local subset.
- Do not add draggable splitters, persisted split state, product-control contracts, runtime behavior, sidecar behavior, sample orchestration, or broader Zellij semantics.

## Root Cause
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` defines the built-in `stacked` layout as `Lead size="60%"` plus `pane { children; }`.
- `ZellijLayoutParser` preserves `size="60%"` as `SizePercent = 60`; parsing is not the bug.
- `ZellijLayoutEngine` expands `children` into remaining panes with a parent placeholder whose `SizePercent` is null; resolution is not the bug.
- `MainWindow.BuildResolvedNode` currently converts each child size independently.
- `GridLengthFromPercent(60)` returns `60*`, while `GridLengthFromPercent(null)` returns `1*`; Avalonia star sizing therefore gives the lead row about `60 / 61` of the height instead of the intended `60 / 40` split.

## Intended Semantics
- In the sample-host `swap_tiled_layout` subset, `size="N%"` is a sibling-local percentage hint.
- Explicit percent siblings claim their stated share.
- Unsized siblings divide the remaining share when the explicit total is below 100.
- If all siblings are unsized, keep equal `1*` sizing.
- If all siblings are explicitly sized, keep their explicit star weights.
- If explicit sizes are over-constrained and unsized siblings remain, keep all panes visible with deterministic fallback sizing for unsized siblings instead of zero-height or zero-width panes.

## Implementation Checklist
| Item | Status | Owner | File scope | Deliverable | Verification | Blocker | Done when | Manual decision/resource need | Bypass/fallback used or proposed | User confirmation state |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Plan technical fix | Complete | xhigh investigate lane | SampleHost code/tests/docs | Root cause and implementation plan | Read-only report `session-id-1119` | None | Plan is captured here | None | Not needed |
| Implement sibling-aware sizing | Complete | general implementation lane | `samples/OpenCodeAvalonia.ZellijSampleHost` | Sample-only sizing helper wired into `MainWindow` | Focused and project tests passed | None | `60% + unsized` renders as `60* / 40*` | None | Not needed |
| Add regression tests | Complete | general implementation lane | `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` | Unit and headless coverage for sibling percent sizing | Focused and project tests passed | None | Tests cover helper cases and rendered stacked split | None | Not needed |
| Update docs | Complete | general implementation lane | `docs/`, `plans/README.md`, sample README | Current docs describe percent-aware sibling sizing | Diff review | None | Docs align with implementation truth | None | Not needed |
| Validate and commit | Complete | coordinator | Task worktree branch | Local task-branch commit | Validation commands below passed | None | Commit exists on `ai/zellij-percent-layout-fix` | None | Not needed |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ZellijLayoutSizingTests|FullyQualifiedName~MainWindowRendersStackedLayoutAsSixtyFortyRowsWithoutStartingSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`

## Validation Evidence
- Passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ZellijLayoutSizingTests|FullyQualifiedName~MainWindowRendersStackedLayoutAsSixtyFortyRowsWithoutStartingSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`6` passed).
- Passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`19` passed).
- Passed: `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`440` passed across listed test projects).
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Nuance: one final full `OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` rerun failed once in existing test `StartedPaneKeepsAppliedRuntimeConfigurationUntilResetStagesNextStart` with Avalonia Headless dispatcher thread ownership during test-session setup; the exact failed test then passed (`1` passed), and a subsequent full project rerun passed (`19` passed).
