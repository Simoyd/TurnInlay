# Deterministic Control Shutdown Plan

Date: 2026-04-26

## Goal
Make host-app close use an explicit deterministic shutdown path for the reusable `OpenCodeControl` without adding timeout-based abandonment, while adding debug-only timing diagnostics that do not materially lengthen shutdown.

## Non-Goals
- Do not add bounded shutdown timeouts.
- Do not skip owned runtime or session disposal.
- Do not make visual-tree detach automatically dispose sessions.
- Do not change the host-provided session ownership rule.
- Do not add a public logging or telemetry dependency.

## Current Findings
- `ResetAsync()` is the only control API that detaches and disposes control-owned sessions.
- `OnDetachedFromVisualTree` only stops visual timers and clears the startup snapshot.
- `StartAsync()` accepts a caller token, but the sample host starts without a close-owned token.
- The sample host does not currently run control cleanup from window close.
- Debug logs already exist in the sample host, but control shutdown timing should stay product-side and release-free.

## Implementation Plan

1. Add a terminal `OpenCodeControl.ShutdownAsync(CancellationToken)` method.
   - Cancel control-owned startup/lifecycle work before waiting on startup serialization.
   - Reset UI/session state through the existing reset path.
   - Await any in-flight built-in startup through the existing `_startGate` serialization.
   - Dispose the detached session only when the control owns it.
   - Preserve the existing rule that host-provided sessions are detached but not disposed.

2. Make built-in startup observe control shutdown.
   - Link `StartAsync(...)` to a control-owned shutdown cancellation token.
   - Reject new built-in starts after shutdown has been requested.
   - Preserve cleanup-on-bind-failure semantics for sessions that complete startup after shutdown starts.

3. Add debug-only shutdown timing logs.
   - Use `#if DEBUG` guarded `Stopwatch` timing inside the control.
   - Emit a single `Debug.WriteLine(...)` summary containing segment durations and total duration.
   - Keep release builds free of timing allocation, string formatting, and writes.

4. Wire sample-host close to the control shutdown path.
   - Intercept first close, cancel immediate window close, run shutdown asynchronously, then close again.
   - Disable sample controls and log the close path in the sample debug log.
   - Also dispose the sample-only compaction fixture during close.

5. Add proof tests.
   - Control shutdown disposes owned sessions and clears UI state.
   - Control shutdown does not dispose host-provided sessions.
   - Control shutdown cancels in-flight built-in startup and prevents binding the completed session.
   - Sample host close invokes the shutdown path.

6. Update durable docs.
   - Document `ShutdownAsync()` in the control contract lifecycle section.
   - Update current-state and repo-map live truth for the new shutdown path.

## Validation
- Passed `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowCloseRunsDeterministicControlShutdown"`.
- Passed `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ShutdownAsync"` after rerunning serially because the first parallel focused run hit a transient PDB file lock between test-project builds.
- Passed `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Passed `dotnet build OpenCodeAvalonia.sln`.
- Passed `git diff --check` with only existing line-ending normalization warnings.

## Implementation Notes
- Added `OpenCodeControl.ShutdownAsync(...)` as a terminal lifecycle path for host app close or control disposal.
- Linked built-in startup to control-owned shutdown cancellation so close can cancel startup even when the host did not pass a startup token.
- Preserved the ownership rule: control-owned sessions are disposed; host-provided sessions are detached but not disposed.
- Added `#if DEBUG` guarded `Debug.WriteLine(...)` timing summaries for shutdown segment and total durations with no release-build logging allocation or writes.
- Wired sample-host window close to cancel the first close, run control shutdown and sample fixture disposal, then resume close.

## Status
- Implemented and validated locally.
