# Stream Diagnostics Instrumentation Plan

Date: 2026-05-19

Branch: `ai/stream-diagnostics`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-diagnostics`

Status: implemented; validation passed; local handoff is the task-branch commit containing this update.

## Goal

Add minimal structured diagnostics to prove streaming cadence across runtime delta handling and control session sync without changing streaming semantics or logging prompt/model output text by default.

## Scope

- Add runtime diagnostic fields/events for `message.part.delta` receipt handling, applied/rejected outcome, delta length, pending streaming character counters, notify decision, and elapsed time since the previous streaming delta notification.
- Add control diagnostic entries for session-changed, queued-sync, flush, and sync-apply cadence through the existing internal control diagnostic snapshot path.
- Add focused runtime tests for applied fast-path delta diagnostics and rejected-delta diagnostics without raw text.

## Out Of Scope

- No protected-root edits.
- No new worktree.
- No push, merge, cleanup, rebase, amend, reset, or force.
- No smoothing/typewriter behavior or product streaming semantics changes.
- No default raw prompt/model output logging.
- No `upstream/opencode` changes.

## Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Verified assigned worktree and branch before editing.
- [x] Inspected existing runtime/control diagnostic snapshot plumbing.
- [x] Implement runtime streaming-delta diagnostic fields/events.
- [x] Implement control sync diagnostic cadence entries.
- [x] Add focused runtime diagnostics tests.
- [x] Suppress raw diagnostic storage for matched `message.part.delta` SSE receive events.
- [x] Strengthen delta diagnostics tests to prove sentinel delta text is absent from all exported raw payloads while stream-delta metadata remains available.
- [x] Run focused tests or record why not run.
- [x] Run fast-suite validation.
- [x] Prepare local task-branch handoff commit.

## Validation Ledger

- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticsRecordAppliedStreamingDeltaCadenceWithoutRawText|FullyQualifiedName~DiagnosticsRecordRejectedStreamingDeltaReasonWithoutRawText"`
- failed: initial concurrent `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.Api"` hit an Avalonia file lock while DebugHost tests built the same Controls assembly concurrently; no product/test assertion failed.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticsSnapshotRedactsTextPathsAndToolInputsByDefault"`
- not run: repeated `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.Api"` compiled the touched Controls assembly but matched no tests.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlsPublicExportSurfaceMatchesAllowlist"`
- passed: `git diff --check`
- passed: review-finding rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticsRecordAppliedStreamingDeltaCadenceWithoutRawText|FullyQualifiedName~DiagnosticsRecordRejectedStreamingDeltaReasonWithoutRawText"`
- passed: review-finding rerun `git diff --check`
- passed: final validation `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticsRecordAppliedStreamingDeltaCadenceWithoutRawText|FullyQualifiedName~DiagnosticsRecordRejectedStreamingDeltaReasonWithoutRawText"`; 2/2 passed.
- passed: final validation `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticsSnapshotRedactsTextPathsAndToolInputsByDefault|FullyQualifiedName~DiagnosticsLogExportRedactsBearerToken|FullyQualifiedName~DiagnosticsLogExportRedactsStructuredPathFieldsWhenPathInclusionIsDisabled|FullyQualifiedName~DiagnosticsLogExportPreservesStructuredPathFieldsWhenPathInclusionIsEnabledButRedactsToken"`; 4/4 passed.
- passed: final validation `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlsPublicExportSurfaceMatchesAllowlist"`; 1/1 passed.
- passed: final validation `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; 512 tests passed across Core, Runtime, Controls, DebugHost, and ZellijSampleHost test projects.
- passed: final validation `git diff --check`.
- blocked then passed by fallback: `rg` conflict-marker scan was unavailable in the shell; `git grep --untracked -n -E '^(<{7}|={7}|>{7})'` over edited files found no conflict markers.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live streaming cadence proof | Determining whether one-second streaming chunks come from provider/sidecar/runtime/control in a real session | Run DebugHost/sample streaming session and export diagnostics during lorem ipsum output | Requires live sidecar/provider/operator scenario, not available in this implementation turn | Add diagnostics now; live proof remains a follow-up use of the new snapshot data | User requested instrumentation first | Deferred, not a blocker for instrumentation | Run live session and inspect runtime `stream-delta` events plus control `SyncEvents` cadence |
