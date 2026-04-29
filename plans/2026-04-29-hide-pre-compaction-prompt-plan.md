# Hide Pre-Compaction Prompt Plan

Date: 2026-04-29

## Status
- Status: implemented, validated, and committed.
- Branch: `ai/hide-pre-compaction-prompt`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-hide-pre-compaction-prompt`.
- Deliverable: complete compaction projections must not leave any top-level raw prompt or visible-history group before the `Compacted - <summary preview>` row.

## User-Visible Symptom
- A compacted transcript can show a raw top-level `User` group before the `Compacted` row, while the display-only `Original prompt` row also appears after compaction.
- The desired shape is that the first top-level row represented by the compaction is `Compacted - <summary preview>`; prior visible history belongs inside the expanded compaction detail.

## Scope
- Correct control transcript projection for complete route-backed compaction-collapse facts only.
- Preserve fail-closed raw rendering for incomplete, malformed, disabled, or inconsistent facts.
- Keep runtime contracts, sidecar policy, local-archive-first detail, and row-local recall behavior unchanged.
- Update durable docs only where the corrected behavior needs clarified current-truth wording.

## Done Ledger
- [x] Identify the projection path that can leave a raw prompt before `Compacted`.
- [x] Implement the smallest control-side projection fix.
- [x] Add focused regression coverage for replacing/removing raw pre-compaction prompt groups.
- [x] Update current docs/plan status for the corrected behavior.
- [x] Run targeted validation and fast non-slow validation, or document blockers honestly.
- [x] Commit completed work to the task branch as local handoff evidence.

## Implementation Notes
- Compaction projections now anchor at the earliest represented source message instead of assuming the route boundary start id is also the visible top-level insertion point.
- Synthetic or replay start messages that are represented by a complete compaction projection are hidden from the top-level transcript, while the display-only `Original prompt` row still uses the nearest user-authored prompt before the compaction when the route start is synthetic.
- Expanded `Compacted` detail keeps pre-compaction `Working` content even when the boundary start id is not present before the compaction marker.

## Validation Result
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAnchorsCompactionBeforeAnyRepresentedPromptWhenBoundaryStartIsSynthetic|FullyQualifiedName~TranscriptHidesUnlistedDuplicateReplayPromptAndKeepsFinalOutputAfterCompaction|FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 3 tests.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 0 warnings and 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: Core 10, Runtime 85, Controls 131, SampleHost 11.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 4 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 13 tests.

## Merge-To-Dev Integration Notes
- During `push` closeout, `origin/dev` advanced twice with transcript rail cleanup and duplicate original-prompt copy removal. The first script run merged one remote tip but then blocked because remote advanced during validation; the second run hit a real docs conflict in `docs/reference/control-contract.md`.
- Conflict resolution preserved this branch's compaction-anchor guarantee while adopting `origin/dev` rail terminology and right-side user-rail contract.
- Post-resolution validation passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`; focused compaction projection tests, 4 passed; rerun exact transient runtime failure `ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability`, 1 passed; rerun fast suite, Core 10, Runtime 85, Controls 131, SampleHost 11 passed; `Risk=TranscriptRendering`, 4 passed; `Risk=TranscriptScroll`, 13 passed.
- One solution-level fast-suite run before the exact rerun failed once in `ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability`; the exact failed test and the full fast suite both passed on rerun, so no product code change was required for that transient failure.

## Handoff
- Local task branch commit evidence exists on `ai/hide-pre-compaction-prompt`; use `git log` for the current branch tip.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
