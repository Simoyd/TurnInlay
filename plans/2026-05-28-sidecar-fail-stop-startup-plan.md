# Sidecar Fail-Stop Startup Plan

Date: 2026-05-28

## Scope

Implement built-in managed sidecar startup hardening for Windows handle marshalling and app-level fail-stop behavior after the first built-in sidecar startup failure. Keep `ServerEndpoint` host-owned/exempt, avoid exposing endpoint/auth/process internals, and remove Zellij SampleHost pane-level retry messaging/wiring without adding sample-host reset chrome.

## Done Ledger

- Created exclusive WSL task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-sidecar-fail-stop` on branch `ai/sidecar-fail-stop` from fetched `origin/dev`.
- Replaced Windows `PROCESS_INFORMATION` safe-handle fields with raw `IntPtr` fields and immediate managed wrapping/cleanup in `OpenCodeManagedSidecarProcessLauncher`.
- Added shared built-in sidecar startup failure latch in `OpenCodeSharedSidecarLeaseManager`, excluding caller cancellation.
- Added host-level reset API `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()` that clears only the latch.
- Removed Zellij SampleHost pane-level retry wording after startup failure and blocked failed-pane `StartupRequested` from retrying startup.
- Updated runtime and SampleHost tests for fail-stop, explicit reset, cancellation, Windows marshalling shape, and no center retry advertising.
- Updated current runtime/control contract docs and repo map wording for the new fail-stop/reset behavior.
- Fixed independent review findings: cancellation-wrapped manager-owned launch/start cancellation no longer latches fail-stop, successful in-flight distinct-key startups are rejected and disposed after another startup latches fail-stop, `OpenCodeServerProcess.CreateLaunchAsync` preserves cancellation instead of wrapping it, and Windows raw process/thread handles are wrapped before raw slots are zeroed.
- Fixed second review findings: direct launch-resolution `OperationCanceledException` now latches unless the manager-owned cancellation token was canceled, and a process that exits before lease return now latches fail-stop before entry release/disposal.
- Fixed final SampleHost review findings: added sample-local startup failure kind tracking, kept recoverable configuration/catalog/default-model blocks separate from runtime startup failures, hid workspace switching for runtime-failed panes, and kept `StartupRequested` retryable only for configuration-blocked panes.
- Fixed final fast-suite regression in `WorkspaceSwitchPathComparisonKeepsLinuxCaseSensitivePathsDistinct` by seeding the test model catalog/default before starting the fresh pane.

## Manual Blocker And Bypass Ledger

- Manual Windows GUI smoke: not run by instruction; no bypass taken.
- Real sidecar serve smoke: not run by instruction; focused tests use fake process factories or fake shell/cmd paths only.
- Commit/push/merge/cleanup: explicitly out of scope for this implementation lane.

## Validation Ledger

- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1 --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests|FullyQualifiedName~OpenCodeServerProcessLaunchTests"`.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 --filter "FullyQualifiedName~AddPaneAutoStartFailureDoesNotAdvertiseCenterRetryWithoutRealSidecar"` after fixing the test's event invocation route.
- passed: `dotnet build OpenCodeAvalonia.sln -m:1`; build emitted one pre-existing extra-certs warning and ran the repo sidecar ensure/version smoke as part of the project build.
- failed then exact rerun passed: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` failed only `OpenCodeRuntimeSessionTests.ImportSnapshotDropsInvalidWorkBoundariesAndRestoresRawTranscriptWithNotice`; exact rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1 --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests.ImportSnapshotDropsInvalidWorkBoundariesAndRestoresRawTranscriptWithNotice"` passed.
- passed: `git diff --check`.
- passed: Markdown conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)`.
- not run: `Risk=RuntimeSidecar` live sidecar serve smoke, per user instruction not to run real sidecar serve smoke in this lane.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1 --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests|FullyQualifiedName~OpenCodeServerProcessLaunchTests"` after independent review fixes.
- passed: `dotnet build OpenCodeAvalonia.sln -m:1` after independent review fixes; build ran app-local sidecar ensure/version checks and emitted no warnings or errors.
- passed: `git diff --check` after independent review fixes.
- passed: changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM | xargs -r rg -n "^(<<<<<<<|=======|>>>>>>>)"` after independent review fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1 --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` after second review fixes; 33 passed, 0 failed, 0 skipped.
- passed: `dotnet build OpenCodeAvalonia.sln -m:1` after second review fixes; build ran app-local sidecar ensure/version checks and emitted no warnings or errors.
- passed: `git diff --check` after second review fixes.
- passed: changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<<|=======|>>>>>>>)"` after second review fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 --filter "FullyQualifiedName~StartupCatalogFailureBlocksFreshPaneStartupWithoutGhostDefaults|FullyQualifiedName~StartupRequestedAfterCatalogBlockRefreshesCatalogAndStartsPane|FullyQualifiedName~DefaultSeededStartupContinuesAfterPaneFailureAndReportsAggregateStatus|FullyQualifiedName~DefaultSeededStartupReportsActualFailureWhenFreshPanesAreModelBlocked|FullyQualifiedName~AddPaneAutoStartFailureDoesNotAdvertiseCenterRetryWithoutRealSidecar|FullyQualifiedName~PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard|FullyQualifiedName~RuntimeStartupFailureHidesWorkspaceButtonAndBlocksWorkspaceChange|FullyQualifiedName~StartupRequestedAndWorkspaceButtonsUpdateCurrentlyRenderedToolbarContent"`; 8 passed, 0 failed, 0 skipped.
- passed: `git diff --check` after final SampleHost review fixes.
- passed: changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<<|=======|>>>>>>>)"` after final SampleHost review fixes.
- failed as expected before fix: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceSwitchPathComparisonKeepsLinuxCaseSensitivePathsDistinct"`; 0 passed, 1 failed.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceSwitchPathComparisonKeepsLinuxCaseSensitivePathsDistinct"`; 1 passed, 0 failed, 0 skipped.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.StartedPaneKeepsAppliedRuntimeConfigurationUntilEmptyWorkspaceSwitch|FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.RuntimeStartupFailureHidesWorkspaceButtonAndBlocksWorkspaceChange|FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceSwitchResetFailureKeepsStartedPaneAndOriginalConfiguration|FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceSwitchUsesOwningTabWorkspaceWhenActiveTabChangesDuringRestart|FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceSwitchPathComparisonKeepsLinuxCaseSensitivePathsDistinct"`; 5 passed, 0 failed, 0 skipped.
