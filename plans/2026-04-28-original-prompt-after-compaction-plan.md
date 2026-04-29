# Original Prompt After Compaction Plan

Date: 2026-04-28

## Status
- Status: implemented and validated.
- Branch: `ai/original-prompt-after-compaction`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-original-prompt-after-compaction`
- Deliverable: make complete compaction projections show a display-only `Original prompt` row for normal and replay compactions, and prevent archived pre-compaction transcript rows from remaining above the top-level `Compacted - <summary preview>` row.

## Scope
- Correct control projection logic only when authoritative route-backed compaction-collapse facts are complete and internally consistent.
- Keep raw rendering for missing, malformed, inconsistent, disabled, or unsupported compaction facts.
- Preserve local-archive-first `Compacted` detail and row-local runtime recall semantics.
- Update current compaction design docs to remove the replay exception for `Original prompt`.

## Done Ledger
- [x] Compaction projections hide the original prompt and earlier archived visible history from the top level once those messages are represented inside the `Compacted` archive.
- [x] Replay/overflow compaction projections include the same display-only `Original prompt` row as normal synthetic-continue compactions.
- [x] Regression tests cover the replay/original-prompt shape and the no-raw-rows-above-`Compacted` shape.
- [x] Durable docs no longer say `Original prompt` is suppressed when OpenCode replays the prompt.
- [x] Targeted validation passes; local task-branch commit will be the handoff evidence for this completed work.

## Validation Result
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsSummaryRow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed before the broader projection correction.
- A parallel focused-test attempt failed from a build-output file lock caused by simultaneous writes to `OpenCodeAvalonia.Controls.dll`; this was a local test-run concurrency artifact, not a product failure.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptKeepsLaterFinalOutputVisibleWhenBoundaryIntermediateIdsAreBroad" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:UseSharedCompilation=false` then failed with missing precompiled Avalonia XAML after the lock workaround produced a bad test output state; cleaning the controls test project resolved the local output state.
- `dotnet clean tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsSummaryRow|FullyQualifiedName~TranscriptKeepsLaterFinalOutputVisibleWhenBoundaryIntermediateIdsAreBroad" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 2 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: Core 10, Runtime 85, Controls 129, SampleHost 11.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 0 warnings and 0 errors.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
