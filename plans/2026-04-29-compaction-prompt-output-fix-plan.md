# Compaction Prompt Output Fix Plan

Date: 2026-04-29

## Status
- Status: implemented, validated, and committed.
- Branch: `ai/compaction-prompt-output-fix`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-prompt-output-fix`.
- Deliverable: after deterministic compaction projection, the original prompt is visible exactly once and the final assistant output remains visible.

## User-Visible Symptom
- A compacted turn can show the original prompt twice: once in the display-only `Original prompt` row and once again as a raw top-level `User` group.
- The final assistant output can disappear from the visible transcript after compaction.

## Scope
- Correct control transcript projection for complete route-backed compaction-collapse facts.
- Preserve fail-closed raw rendering when facts are missing, malformed, unsupported, disabled, or inconsistent.
- Keep local-archive-first expanded `Compacted` detail and row-local recall behavior unchanged.
- Update current docs only for durable behavior wording that changes or is clarified.

## Done Ledger
- [x] Determine why compaction projection leaves a duplicate top-level original prompt.
- [x] Determine why the route-backed final output is hidden or omitted after compaction.
- [x] Implement the smallest projection fix that shows original prompt exactly once and final output once.
- [x] Add focused regression coverage for duplicate original prompt prevention and final output visibility.
- [x] Update durable docs/plan status for the corrected behavior.
- [x] Run targeted validation and the fast non-slow suite or document any blocker honestly.
- [x] Commit completed work to the task branch as local handoff evidence.

## Handoff
- Local task branch commit evidence exists on `ai/compaction-prompt-output-fix`; use `git log` for the current branch tip.

## Implementation Notes
- The control now keeps all route-backed final output message ids visible even if compaction hiding logic would otherwise include them.
- The control suppresses same-text user replay prompts that appear between a compacted marker and the final output for a complete route-backed compaction turn, so the display-only `Original prompt` row is the single visible copy.

## Validation Result
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptHidesUnlistedDuplicateReplayPromptAndKeepsFinalOutputAfterCompaction|FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsSummaryRow|FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 3 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: Core 10, Runtime 85, Controls 130, SampleHost 11.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 0 warnings and 0 errors.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
