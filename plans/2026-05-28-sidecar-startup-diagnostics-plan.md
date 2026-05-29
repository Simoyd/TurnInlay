# Sidecar Startup Diagnostics Plan

Date: 2026-05-28

Status: Review/validation fixes implemented and validated in the worktree on `ai/sidecar-startup-diagnostics`; local commit handoff is in progress, while push/merge/cleanup remain out of scope.

## Goal

Fix the observed multi-pane startup failure mode where concurrent compatible built-in starts each run sidecar launch resolution/version validation before shared lease reuse, and make startup failures visible enough for an operator to report without relying on invisible SampleHost status text.

## Scope

- Coalesce only in-flight launch resolution in `OpenCodeSharedSidecarLeaseManager`; final process sharing remains keyed by `OpenCodeSidecarLeaseKey`.
- Preserve generated credential secrecy and existing redaction boundaries.
- Improve runtime startup diagnostics for readiness timeout, early exit, and Windows containment failures.
- Add SampleHost per-pane startup failure dialogs and one aggregate seeded-startup failure dialog.
- Keep SampleHost behavior sample-local and avoid public product API expansion.

## Out Of Scope

- Linux/macOS supervisor implementation.
- Stale PID cleanup or sidecar reattach.
- Windows Job Object containment strategy changes beyond diagnostic wording.
- GUI launch or real sidecar launch proof in this implementation lane.
- Push, merge, or cleanup.

## Design Inputs

| Lane | Session | Accepted Direction |
| --- | --- | --- |
| Runtime design | `session-id-0707` | Add pre-lease in-flight launch resolution coalescing in `OpenCodeSharedSidecarLeaseManager`; keep final `_entries` keyed by `OpenCodeSidecarLeaseKey`; improve process/Windows launcher diagnostics. |
| Sample UI design | `session-id-0706` | Use the existing SampleHost modal path; manual failures show one per-pane modal with Copy Details; seeded parallel failures show one aggregate modal after all attempts complete. |

## Implementation Notes

- The launch-resolution key includes normalized loopback host, port, pure mode, stream diagnostics state, a private launch environment fingerprint, the runtime asset override, and the workspace path only when explicit dev-source fallback is enabled because that fallback can resolve relative to the workspace.
- Waiter cancellation uses per-waiter `WaitAsync`; one canceled waiter does not cancel shared resolution while other waiters remain. When all waiters leave before resolution completes, the resolution token is canceled.
- All-waiter launch-resolution cancellation abandons and removes the in-flight entry under lock before canceling the shared token, so a fresh acquire cannot reuse a canceled unresolved task and cancellation-token disposal remains single-owner safe.
- Completed and failed resolution entries are removed in `finally`, so retries create a fresh launch resolution task.
- SampleHost details include pane title/id, owning workspace, workspace paths, app base path, storage/config basics, the failure message, and exception text supplied by runtime/control paths. Actual seeded startup failures still surface an aggregate dialog when other fresh panes are model-blocked.

## Validation Plan

- Targeted runtime lease manager tests for launch-resolution coalescing, waiter cancellation, failure retry, and completed-entry removal.
- Targeted runtime process launch diagnostics tests where feasible without real sidecar launch.
- Targeted Zellij SampleHost tests for manual per-pane dialog, aggregate seeded dialog, and dynamic add-pane dialog details.
- `dotnet build OpenCodeAvalonia.sln -m:1` if signatures/XAML/build-affecting code changed.
- `git diff --check`.

## Validation Run

| Command | Result | Notes |
| --- | --- | --- |
| `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests\|FullyQualifiedName~OpenCodeServerProcessLaunchTests"` | failed | First run failed 3 assertions because pre-existing quick-resolution tests were incorrectly tightened to require coalescing after resolution had already completed. |
| `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests\|FullyQualifiedName~OpenCodeServerProcessLaunchTests"` | passed | 32 tests after narrowing assertions to true in-flight launch resolution cases. |
| `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~DefaultSeededStartupContinuesAfterPaneFailureAndReportsAggregateStatus\|FullyQualifiedName~AddPaneAutoStartFailureKeepsRetryFallbackWithoutRealSidecar\|FullyQualifiedName~PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard\|FullyQualifiedName~WorkspaceButtonShowsAfterStartupFailureAndValidatesTypedPathBeforeApplying"` | failed | First run exposed missing `Avalonia.Input.Platform` import for clipboard copy. |
| `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~DefaultSeededStartupContinuesAfterPaneFailureAndReportsAggregateStatus\|FullyQualifiedName~AddPaneAutoStartFailureKeepsRetryFallbackWithoutRealSidecar\|FullyQualifiedName~PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard\|FullyQualifiedName~WorkspaceButtonShowsAfterStartupFailureAndValidatesTypedPathBeforeApplying"` | failed | Second run exposed a test setup omission for dynamic add-pane modal capture. |
| `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~DefaultSeededStartupContinuesAfterPaneFailureAndReportsAggregateStatus\|FullyQualifiedName~AddPaneAutoStartFailureKeepsRetryFallbackWithoutRealSidecar\|FullyQualifiedName~PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard\|FullyQualifiedName~WorkspaceButtonShowsAfterStartupFailureAndValidatesTypedPathBeforeApplying"` | passed | 4 targeted SampleHost dialog/startup tests; rerun after test cleanup also passed 4 tests. |
| `dotnet build OpenCodeAvalonia.sln -m:1` | passed | 1 warning for missing `/usr/local/share/ca-certificates/opencode-llm-proxy.crt`. The build unexpectedly invoked repo sidecar ensure/version-smoke targets and refreshed ignored app-local Linux sidecar artifacts; no GUI app or `opencode serve` was run. |
| `git diff --check` | passed | No whitespace errors; rerun after final docs/test cleanup also passed. |
| `git diff --name-only -- '*.cs' '*.md' \| xargs -r rg -n '^(<<<<<<<\|=======\|>>>>>>>)'` | passed | No conflict markers in changed C#/Markdown files; rerun after final docs/test cleanup also passed. |
| `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSidecarConnectionSecurityTests.StartupFailureRedactsCredentialsFromChildOutput\|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests.AllCancelledLaunchResolutionWaitersAbandonEntryBeforeFreshAcquire\|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests.CancelledLaunchResolutionWaiterDoesNotCancelRemainingWaiters"` | passed | 3 focused runtime regression tests for redacted startup output and launch-resolution cancellation/abandonment. |
| `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests.WorkspaceSwitchPathComparisonKeepsLinuxCaseSensitivePathsDistinct\|FullyQualifiedName~ZellijSampleHostTests.DefaultSeededStartupContinuesAfterPaneFailureAndReportsAggregateStatus\|FullyQualifiedName~ZellijSampleHostTests.DefaultSeededStartupReportsActualFailureWhenFreshPanesAreModelBlocked"` | passed | 3 focused SampleHost regression tests for non-visible modal path and aggregate seeded failure details. |
| `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests\|FullyQualifiedName~OpenCodeSidecarConnectionSecurityTests\|FullyQualifiedName~OpenCodeServerProcessLaunchTests"` | passed | 59 targeted runtime tests. |
| `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests"` | passed | 109 targeted SampleHost tests. |
| `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` | passed | Serial fast suite: 827 total tests across Core, Runtime, Controls, DebugHost, ZellijSampleHost, and LspBroker test projects. |
| `git diff --check` | passed | Rerun after review fixes; no whitespace errors. |
| `git diff --name-only -- '*.cs' '*.md' \| xargs -r rg -n '^(<<<<<<<\|=======\|>>>>>>>)'` | passed | Rerun after review fixes; no conflict markers in changed C#/Markdown files. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| GUI launch/manual modal inspection | Blocked/not run | User explicitly excluded GUI launch. Headless tests verified dialog data path only. |
| Real sidecar launch proof | Blocked/not run for `serve` | User explicitly excluded real sidecar launch. Runtime tests use fake process/fake lease paths only. `dotnet build` unexpectedly ran repo sidecar ensure `opencode --version` smoke as a build side effect, but no real server sidecar launch was run. |
| Windows containment live proof | Blocked/not run | WSL lane cannot prove Windows Job Object runtime behavior; this slice only improves diagnostics. |
| Push/merge/cleanup | Blocked by scope | Current handoff scope is local task-branch commit only. |

## Flat Done Ledger

- 2026-05-28: Read repo instructions and loaded `worktree-flow` plus Avalonia guidance.
- 2026-05-28: Verified assigned worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-sidecar-startup-diagnostics` on branch `ai/sidecar-startup-diagnostics` was clean before edits.
- 2026-05-28: Inspected runtime launch/lease files, SampleHost startup/modal code, tests, current-state docs, and the managed sidecar containment plan.
- 2026-05-28: Implemented in-flight launch-resolution coalescing in `OpenCodeSharedSidecarLeaseManager` with per-waiter cancellation isolation and retry cleanup.
- 2026-05-28: Improved `OpenCodeServerProcess` readiness/early-exit diagnostics and Windows containment native stage/error messages.
- 2026-05-28: Added SampleHost startup failure details, Copy Details modal support, per-pane manual/add-pane failure dialogs, and aggregate seeded-startup failure dialog.
- 2026-05-28: Updated current-state docs for runtime coalescing/diagnostics and SampleHost modal startup behavior.
- 2026-05-28: Added/updated focused runtime and SampleHost tests and ran targeted validation plus solution build and diff check.
- 2026-05-28: Fixed review lane issues by abandoning canceled launch-resolution entries under lock, keeping aggregate actual failure details visible when fresh panes are model-blocked, updating redacted startup output assertions, and suppressing real owner modal display when the SampleHost window is not visible.
- 2026-05-28: Ran exact failed tests, new focused regressions, targeted runtime/SampleHost test groups, serial fast suite, diff whitespace check, and conflict-marker scan; all passed.
- 2026-05-28: Handoff lane updated stale commit-scope ledger wording before creating the requested local task-branch commit.
