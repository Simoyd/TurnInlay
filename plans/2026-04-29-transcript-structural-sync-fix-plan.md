# Transcript Structural Sync Fix Plan

## Problem

Live diagnostics on 2026-04-29 showed the runtime messages, `/turns` work boundaries, and projected control rows were correct after a tool-using turn, but the live visual tree still contained the pre-collapse tool message as a standalone row and did not surface the final answer row.

Root cause: `OpenCodeControlViewModel.SyncMessages` used a mixed `ObservableCollection` mutation sequence (`Insert`, `Move`, tail `RemoveAt`) when authoritative work-boundary projection replaced `[tool-message, final-message]` with `[Working-row, final-message]`. Avalonia `ItemsRepeater` could keep stale realized visuals through that structural replacement even though the view-model collection ended correct.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Diagnose live failure | Complete | Diagnostics showed raw messages, work boundaries, projection rows correct; UI Automation showed stale standalone tool row in the visible tree. |
| Patch structural sync | Complete | Non-structural streaming still applies in place, append-only updates still append, structural projection changes rebuild the collection with a reset. |
| Regression coverage | Complete | Added test for delayed work-boundary projection replacing a standalone tool row with a collapsed `Working` row while keeping final answer visible. |
| Validation | Complete | Targeted control regression, incremental-update guard tests, runtime snapshot stabilization test, runtime fast suite, solution build, and final fast suite passed. |
| Handoff | Complete | This plan is included in the local task-branch commit; push only when requested. |

## Validation Plan

- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptRebuildsVisualRowsWhenWorkBoundaryReplacesToolRowWithWorkingRow"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~LongTranscriptStreamingUpdatesReuseStableItemsWithoutCollectionReset|FullyQualifiedName~CompactionHeavyTranscriptAppendsIncrementallyWithoutResettingExistingItems"`
- Passed: `dotnet build "OpenCodeAvalonia.sln"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "Speed!=Slow"`

Validation nuance:

- The first fast-suite attempt hit a transient .NET build-output lock on `OpenCodeAvalonia.Controls.pdb`; the immediately repeated fast-suite command passed.
- During merge-to-dev validation, `ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability` failed when the full runtime fast suite ran because the fake server's default empty `/turns` payload could race with the imported snapshot boundary. The test now seeds matching fake-server messages and `/turns` facts after creating the fresh session so live refreshes cannot overwrite the restored boundary during the assertion.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
