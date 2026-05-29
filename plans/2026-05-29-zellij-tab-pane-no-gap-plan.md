# Zellij Workspace Tab-To-Pane No-Gap Plan

Date: 2026-05-29
Status: Implemented with automated validation passed; local task-branch commit provides final handoff.

## Requested Outcome

Remove the visible line and small margin between the workspace tabs and the actual panes. In left-rail mode, remove the padding between tab elements and the content-facing line so each tab can run directly into the pane area.

## Scope

- Sample-local Zellij SampleHost visual/layout polish under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Matching headless structural tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- No reusable `src/` control/runtime/API changes.
- No interactive UI launch unless explicitly authorized.

## Implementation Notes

- Removed root grid row/column spacing between the workspace header card and pane grid while keeping the outer one-pixel shell margin and internal pane split gaps.
- Removed the workspace header card content-facing border in both top and left placements.
- Removed the left-rail content-facing padding by changing left placement padding from `4,4,3,4` to `4,4,0,4`.
- Kept non-content-facing padding around header controls so the controls do not jam into the shell edge.

## Validation Plan

- Run focused Zellij SampleHost tests covering compact workspace bar and header placement toggle.
- Run the full Zellij SampleHost test project.
- Run repo fast suite if focused/full sample validation passes.
- Run `git diff --check` and a conflict-marker scan over changed files.
- Manual UI validation remains not run unless separately authorized.

## Validation Evidence

- passed: focused Zellij SampleHost tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState"` passed 2/2.
- passed: full Zellij SampleHost tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` passed 137/137.
- passed: repo fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed 840 total tests across reported test assemblies, 0 failed, 0 skipped.
- passed: `git diff --check`.
- passed: conflict-marker scan over changed files.
- not run: manual UI validation; interactive UI launch was not authorized.

## Flat Done Ledger

- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-tab-pane-no-gap` on branch `ai/zellij-tab-pane-no-gap`.
- [x] Inspected current workspace header card border, padding, root spacing, and related tests.
- [x] Removed the tab-to-pane line and root spacing in top/left modes.
- [x] Removed left-rail content-facing padding.
- [x] Updated structural tests to assert the no-gap contract.
- [x] Automated validation passed.
- [x] Final diff review completed for local task-branch handoff.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Manual visual acceptance | Subjective final visual fit of tabs directly into panes | Operator screenshot/manual UI review | UI launch is not authorized in this task | Use headless structural tests and report manual UI as not run | Not requested | Pending/not run | Ask for/operator-run visual review if needed after commit. |
| Runtime/sidecar proof | None | None | Not applicable | None | Not needed | Not applicable | No action. |
| Bypasses used | None | None | None | None | Not needed | Clear | Continue normal validation. |
