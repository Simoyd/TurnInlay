# DebugHost Remount Probe And SampleHost Pane Reuse Plan

Date: 2026-06-08

## Status

- Phase: validation triage complete in assigned WSL task worktree; broad Zellij/fast-suite hydration timeouts reproduced, exact/subset reruns passed, and no task-caused narrow code fix was identified; uncommitted per user instruction.
- Last updated: 2026-06-08.
- Current confidence: high for focused headless coverage of review findings; broad fast-suite validation still reports order-sensitive Zellij SampleHost hydration timeouts that match pre-existing aggregate-suite flake records and pass by exact/subset rerun, and manual operator timing/visual review remains unclaimed.
- Next action: coordinator/reviewer decides whether to accept the qualified aggregate-suite evidence or run a separate SampleHost hydration-reliability task; no commit/push/merge/cleanup is performed in this lane.

## Scope

- Add a DebugHost operator-run remount performance probe from the existing `Visible Context Smoke` card.
- Keep the probe text-only, labeled `Run remount probe`, using `Button.debug-action`, with the exact tooltip/help and automation name from the UI Affordance Precedent Brief.
- The probe temporarily detaches and reattaches the same `OpenCodeControl` instance, waits through render/background scheduling, and logs elapsed time, session id, and transcript row count through existing status/debug-log paths.
- Avoid unnecessary SampleHost detach/reassignment of unchanged visible pane `OpenCodeControl` instances during add/remove/layout rerenders by reusing stable pane slot hosts keyed by pane id.
- Add focused headless tests for DebugHost probe behavior and SampleHost unchanged-pane reuse.

## Out Of Scope

- Transcript virtualization.
- DebugHost or SampleHost chrome redesign beyond the approved one DebugHost button.
- Public reusable `OpenCodeControl` API changes unless an unavoidable gap is proven.
- Interactive GUI smoke launches.
- Push, merge, cleanup, or final handoff commit.

## UI Affordance Precedent Brief Acceptance

- Brief source: user prompt summary for this implementation lane.
- Accepted local pattern: text-only DebugHost button below the existing append-visible-context row in the `Visible Context Smoke` card.
- Explicit constraints followed: no icon, no new card, no product/control toolbar chrome, existing `Button.debug-action`, exact tooltip/help text, exact automation name, keyboard-reachable default button behavior, disabled while start/reset/shutdown/probe are busy, and existing `SampleStatusText`/`DebugLogList` output.

## Implementation Notes

- DebugHost probe should preserve the same control and session references and should restore focus when feasible after remount.
- SampleHost optimization should preserve placeholder/closing/removal behavior, focus restore, toolbar updates, and stacked pane selection behavior.
- Tests may use existing headless test hooks and internal sample-host-only testing surface; no fake product APIs or reusable control shims should be added.

## Flat Done Ledger

- [x] Read repo instructions and loaded required worktree/UI/Avalonia guidance.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-remount-probe-pane-reuse`, branch `ai/remount-probe-pane-reuse`.
- [x] Created this dated plan with required ledgers.
- [x] Implement DebugHost remount probe UI and logic.
- [x] Implement SampleHost unchanged-pane host/content reuse.
- [x] Add focused DebugHost probe tests.
- [x] Add focused SampleHost pane reuse tests.
- [x] Run targeted tests and record exact results.
- [x] Address review blocker by committing non-stacked SampleHost layouts through direct stable pane slot hosts under `_paneGrid` instead of clearing/rebuilding ancestors for add/remove.
- [x] Strengthen SampleHost add/remove pane reuse test with unchanged-pane `AttachedToVisualTree`/`DetachedFromVisualTree` zero-event assertions.
- [x] Harden DebugHost remount probe reattachment with per-parent `finally` fail-safe paths and add fault-path coverage.
- [x] Include the DebugHost remount probe button in configuration/navigation busy enablement and assert disabled state during existing-session/back navigation.
- [x] Triage reported broad Zellij SampleHost/fast-suite hydration timeouts: reproduced broad failures, reran exact/subset failures, compared with historical aggregate hydration flake records, and classified as not clearly caused by this task's stable-pane/remount-probe changes.

## Validation Log

- passed: `dotnet test "tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj" --filter "FullyQualifiedName~DebugHostRemountProbePreservesControlAndSessionAndLogsTiming|FullyQualifiedName~MainWindowUsesSideBySideDebugHostLayoutWithAccessibleControls" -m:1` (2 passed).
- passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AddAndRemovePaneReuseMountedHostsForUnchangedVisibleControls" -m:1` (1 passed).
- passed: combined serial rerun of the two commands above (DebugHost 2 passed, Zellij SampleHost 1 passed).
- passed: post-cleanup rerun `dotnet test "tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj" --filter "FullyQualifiedName~DebugHostRemountProbePreservesControlAndSessionAndLogsTiming" -m:1` (1 passed).
- passed: review-fix rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AddAndRemovePaneReuseMountedHostsForUnchangedVisibleControls" -m:1` (1 passed).
- passed: review-fix rerun `dotnet test "tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj" --filter "FullyQualifiedName~DebugHostRemountProbePreservesControlAndSessionAndLogsTiming|FullyQualifiedName~DebugHostRemountProbeReattachesControlWhenSchedulingWaitFails|FullyQualifiedName~HostOwnedNavigationUsesExistingSessionResetRestartAndSingleControl" -m:1` (3 passed).
- passed: regression rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~StackedSelectedPaneChromeRenderKeepsRetainedSlotAndMountedControl|FullyQualifiedName~VisiblePaneControlStaysAttachedAcrossUnchangedChromeRenders|FullyQualifiedName~FocusedVisiblePaneControlKeepsFocusAcrossBackgroundChromeRender" -m:1` (3 passed).
- passed: review-fix rerun after placeholder-preservation fix `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~RenderTransactionCommitsPlaceholdersBeforeHydratingControls|FullyQualifiedName~CloseSaveFailureDoesNotCancelInFlightRenderHydration|FullyQualifiedName~CloseCleanupFailureRestartsRenderHydrationAfterCancel|FullyQualifiedName~PlaceholderPaneActivityUpdatesBadgesWhileHydrationIsGated" -m:1` (4 passed).
- passed: review-fix rerun after placeholder-preservation fix `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceHeaderSelectionDoesNotShiftTabBounds|FullyQualifiedName~PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap|FullyQualifiedName~FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot" -m:1` (3 passed).
- passed: final targeted rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AddAndRemovePaneReuseMountedHostsForUnchangedVisibleControls" -m:1` (1 passed).
- failed: broad `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` initially exposed Zellij SampleHost failures after the review fix and then the command timed out at the outer 240s timeout; targeted failing tests were rerun and passed after restoring fallback placeholder commits.
- failed: broad `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "Speed!=Slow" -m:1` reruns still reported order-sensitive Zellij SampleHost hydration timeouts in unrelated full-project sequencing, while the directly touched and reported failing tests pass in focused reruns.
- failed then superseded: initial non-serialized combined targeted test command hit a transient `OpenCodeAvalonia.Controls.pdb` file-in-use build error before serial rerun passed; an intermediate SampleHost test failed before host detachment handling was fixed.
- passed: `git diff --check` (rerun after review-fix edits).
- failed: triage rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "Speed!=Slow" -m:1` (600s tool timeout, command completed in about 3m3s): 258 passed, 6 failed. Failures were `WaitForRenderHydrationAsync` timeout at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:10194` in `HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose`, `CloseSaveFailureDoesNotCancelInFlightRenderHydration`, `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot`.
- passed: triage exact rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose" -m:1` (1 passed).
- failed: triage detailed rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "Speed!=Slow" -m:1 --logger "console;verbosity=detailed"` (600s tool timeout, command completed in about 1m35s): 263 passed, 1 failed. The only failure was `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot` with the same `WaitForRenderHydrationAsync` timeout at `ZellijSampleHostTests.cs:10194`; the detailed order showed the preceding two-test subset with `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`.
- passed: triage small-sequence rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap|FullyQualifiedName~FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot" -m:1 --logger "console;verbosity=detailed"` (2 passed).
- failed: triage solution fast-suite rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (600s tool timeout, command completed): Core 16 passed, Runtime 549 passed, Controls 343 passed, DebugHost 74 passed, LspBroker 13 passed, and Zellij SampleHost failed 9/264. Zellij failures were `HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose`, `AllActiveSubagentPanelsReapplyKeepsRunningPaneIdempotently`, `NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes`, `FixedRecentSubagentPanelsReorderSequentialChildDiscoveryWithoutDuplicates`, `CloseSaveFailureDoesNotCancelInFlightRenderHydration`, `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot`; all were render-hydration waits except `NewRender...`, which timed out waiting for its blocked-hydration test gate at `ZellijSampleHostTests.cs:7496` after the aggregate sequence was already degraded.
- passed: triage exact/subset rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose|FullyQualifiedName~AllActiveSubagentPanelsReapplyKeepsRunningPaneIdempotently|FullyQualifiedName~NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes|FullyQualifiedName~FixedRecentSubagentPanelsReorderSequentialChildDiscoveryWithoutDuplicates|FullyQualifiedName~CloseSaveFailureDoesNotCancelInFlightRenderHydration|FullyQualifiedName~WorkspaceHeaderSelectionDoesNotShiftTabBounds|FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap|FullyQualifiedName~FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot" -m:1` (9 passed).
- not applicable: no source/test fix was applied in triage because exact/subset reruns passed, small sequence did not reproduce, and historical plans already record the same broad Zellij headless `WaitForRenderHydrationAsync` timeout pattern as an aggregate-suite flake before this task.

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Bypass/Next Action |
| --- | --- | --- | --- |
| Manual visual validation | Not run by agent | Button placement/focus/visual state still needs operator review if required beyond headless tests. | Report as not run; do not launch GUI. |
| Clean aggregate fast-suite pass | Not achieved in this triage lane | Broad `Speed!=Slow` and broad Zellij SampleHost runs failed in order-sensitive headless hydration waits, although exact/subset reruns passed. | Coordinator may accept qualified evidence or split out SampleHost hydration reliability; do not claim a clean aggregate pass from this lane. |
| Full validation/handoff commit | Intentionally out of scope per user | Changes remain uncommitted for later review/validation/handoff lanes. | Report uncommitted worktree state and targeted/qualified validation result. |
| Live large-transcript timing proof | Operator-owned | Probe is instrumented, but performance numbers require operator to run DebugHost with a grown transcript. | Operator runs `Run remount probe` from DebugHost UI and reviews status/log output. |
