# SampleHost Tab Close Last-Workspace Guard Plan

Date: 2026-06-08

## Status

- Phase: minimal touched-test close cleanup applied; focused validation passes, but SampleHost project fast validation still hits shared `WaitForRenderHydrationAsync` timeouts; uncommitted per user instruction.
- Last updated: 2026-06-08.
- Current confidence: high for focused SampleHost tab-close behavior; indeterminate for shared SampleHost headless hydration stability under project-suite ordering.
- Next action: coordinator/reviewer should decide whether to accept focused/exact rerun proof or open a separate broader SampleHost headless hydration harness lane before handoff commit.

## Scope

- Make SampleHost workspace-tab closeability count-based: any tab can be removed while more than one workspace exists, including the original first tab.
- Preserve the existing compact `X` `HoldToCloseButton` slot, style classes, margins, and hold-to-close behavior.
- Keep final-workspace removal blocked in UI state and backend guards.
- Repair persisted primary-workspace state when the current primary workspace is removed.
- Update directly related tests and current-state docs.

## Out Of Scope

- Push, merge, cleanup, amend, rebase, reset, force, or GUI/sample-host app launches.
- New chrome, icons, rows, layout density changes, or workspace-delete/archive/runtime-kill semantics.
- `src/` product API changes unless a real reusable gap blocks the fix.

## UI Affordance Precedent Brief Acceptance

- Brief source: user prompt summary for this implementation lane.
- Accepted pattern: keep the existing visible `X` button in the same workspace-tab close slot for every workspace; enable it iff more than one workspace exists and removal is not pending; disable it for the sole remaining workspace.
- Explicit constraints followed: no icon/glyph change, no new chrome/rows, no style/margin/density changes, retain hold-to-close and keyboard Space/Enter behavior, and expose final-workspace disabled semantics through existing automation naming.

## Implementation Notes

- `MainWindow.RemoveWorkspaceAsync` should reject only final-workspace removal, pending operations, in-progress panes, stale removals, changed targets, and shutdown failures; it should no longer reject the primary workspace just because it is primary.
- When the removed workspace is `_primaryWorkspaceId`, reassign `_primaryWorkspaceId` to the deterministic remaining tab at the removed index or previous last tab.
- Tests should prove second-tab existence makes the original tab closeable, closing it leaves the remaining workspace disabled/final-guarded, and exported primary state no longer points at a removed tab.

## Flat Done Ledger

- [x] Read repo instructions and loaded required worktree/UI/Avalonia guidance.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-sample-tab-close-last`, branch `ai/sample-tab-close-last`.
- [x] Created this dated plan with required ledgers.
- [x] Removed primary-workspace removal block from workspace header button enablement/tooltips/automation.
- [x] Removed primary-workspace backend removal block while keeping both final-workspace guards.
- [x] Reassigned `_primaryWorkspaceId` deterministically after primary workspace removal.
- [x] Updated directly related SampleHost tab-close tests.
- [x] Added exact restored one-workspace/add-second/remove-original/final-guard headless coverage.
- [x] Added a small touched-test-only close helper that awaits `Closed` and drains the dispatcher, then adopted it in the tab-close tests touched by this task.
- [x] Updated `docs/architecture/current-state.md` and SampleHost README stale primary-removal wording.
- [x] Run focused validation and record exact results.
- [x] Re-ran SampleHost project fast validation after the cleanup and recorded remaining blocker evidence.

## Validation Log

- passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval|FullyQualifiedName~RemoveWorkspaceSelectsDeterministicNeighborAndKeepsActiveWorkspaceWhenRemovingBeforeIt" -m:1` (4 passed).
- passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~RestoredSingleWorkspaceCanAddSecondRemoveOriginalThenFinalRemovalIsBlocked" -m:1` (1 passed).
- passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~RestoredSingleWorkspaceCanAddSecondRemoveOriginalThenFinalRemovalIsBlocked|FullyQualifiedName~WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval|FullyQualifiedName~RemoveWorkspaceSelectsDeterministicNeighborAndKeepsActiveWorkspaceWhenRemovingBeforeIt" -m:1` (5 passed) after touched-test close helper adoption.
- failed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "Speed!=Slow"` (259 passed, 6 failed). All failures were `WaitForRenderHydrationAsync` timeouts: `FixedRecentSubagentPanelsReorderSequentialChildDiscoveryWithoutDuplicates`, `CloseSaveFailureDoesNotCancelInFlightRenderHydration`, `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot`.
- passed: exact rerun of the 6 SampleHost project-fast failures with `-m:1` (6 passed), supporting an order/shared-headless-hydration instability rather than deterministic tab-close failure.
- passed: `git diff --check`.
- not run: broad `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; not useful in this lane after the required SampleHost project fast suite still failed on shared hydration/order timeouts.
- not run: manual visual review; GUI launch is out of scope for this agent lane.

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Bypass/Next Action |
| --- | --- | --- | --- |
| Manual visual validation | Not run by agent | Visual disabled/enabled state was not manually inspected in the running app. | Keep manual UI review operator-owned unless explicitly authorized. |
| SampleHost project fast validation | Blocked/failed on shared headless hydration/order instability | Required project fast suite still failed despite focused tab-close tests and exact failed-test reruns passing. | Open a separate broader SampleHost headless hydration harness lane or accept narrowed focused/exact rerun proof before handoff. |
| Handoff commit | Intentionally out of scope per user | Changes remain uncommitted for later review/validation/handoff lane. | Coordinator/reviewer may commit after review and accepted validation. |
