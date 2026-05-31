# Zellij SampleHost Top Control Height Polish Plan

## Status

- Phase: local-handoff-ready
- Last updated: 2026-05-31
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-top-control-height-polish`
- Branch: `ai/top-control-height-polish`

## Scope

- Keep `WorkspaceChromeRowHeight = 26` as the SampleHost row/separator height.
- Make only the workspace placement toggle, `+ Pane`, and layout selector render as `24px` controls.
- Center those controls in the existing `26px` row by using a `24px` controls host with `1px` vertical margins.
- Preserve workspace tab, add-workspace, stacked-pane tab, composer, runtime, sidecar, provider, and persistence behavior.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | Created `/home/operator/source/repos/worktrees/OpenCodeAvalonia-top-control-height-polish` on `ai/top-control-height-polish` from `origin/dev`. |
| Inspect target controls and tests | Complete | Reviewed `MainWindow.cs`, `ZellijSampleChrome.Styles.axaml`, and `ZellijSampleHostTests.cs`. |
| Implement 24px targeted controls | Complete | Added a separate sample-local control height and applied it only to the placement toggle, `+ Pane`, and layout selector. |
| Preserve 26px row envelope | Complete | Kept the separator/row height at `26px` and gave the workspace-controls host a `24px` height with `1px` vertical margins. |
| Update focused tests | Complete | Updated SampleHost tests for targeted `24px` bounds, `26px` row envelope, and non-target chrome controls. |
| Validation | Complete | Focused SampleHost tests passed 3/3; `git diff --check` passed; exact DebugHost rerun passed 1/1 after one transient fast-suite failure; final fast suite rerun passed 879/879. |
| Final handoff review | Complete | Changed-file set is scoped to `MainWindow.cs`, `ZellijSampleHostTests.cs`, and this plan; no staged files or unresolved conflict paths before local handoff commit. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final subjective visual acceptance | Pixel-density request may need screenshot confirmation | Operator screenshot/manual review | UI launch/manual smoke is explicitly out of scope | Use structural headless tests for dimensions and leave screenshot review to coordinator/operator | User explicitly forbade UI launch | Open, non-blocking for implementation handoff | Run manual/screenshot review outside this lane if desired. |

## Validation Evidence

- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~MainWindowRendersStackedLayoutAsPaneLocalSubTabsWithoutRealSidecar" -m:1` passed, 3 passed, 0 failed, 0 skipped.
- passed: `git diff --check` returned no whitespace errors.
- failed then passed on exact rerun: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` attempt failed one DebugHost headless test with `The calling thread cannot access this object because a different thread owns it`; the touched Zellij SampleHost project passed 164/164 in that run.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticsSnapshotRedactsTextPathsAndToolInputsByDefault" -m:1` passed, 1 passed, 0 failed, 0 skipped.
- passed: final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` rerun passed, 879 passed, 0 failed, 0 skipped.
- passed: `git diff --name-only --diff-filter=U` returned no unresolved conflict files.
- not run: manual UI/screenshot validation, per explicit scope.
