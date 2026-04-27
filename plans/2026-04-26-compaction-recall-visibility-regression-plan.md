# Compaction Recall Visibility Regression Plan

## Status
- Status: active emergency correction
- Branch: `ai/fix-compaction-recall-visibility`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fix-compaction-recall-visibility`

## Root Cause
- Commit `243e99f` moved expanded `Working` and `Compacted` detail regions out of the content lane into full-width six-column hosts to remove the negative nested margin.
- The existing `Show compacted range` recall button was moved with the compaction detail region.
- The new `CompactionSummaryDetailRegion` and `WorkingTranscriptDetailRegion` hosts were placed as siblings of the kind-specific content stack, not under their original `Kind=CompactionSummary` or `Kind=Working` visibility guards.
- On non-compaction blocks, bindings such as `CompactionSummary.IsExpanded` and `CompactionSummary.CanRecall` do not have a valid source object. Avalonia can leave target visibility at the default visible value, causing recall-button templates to appear on unrelated transcript blocks.

## Correction
- Keep the full-width nested rail layout.
- Add explicit full-width kind-guard wrappers around `WorkingTranscriptDetailRegion` and `CompactionSummaryDetailRegion`.
- Keep the recall button only inside the compaction-summary guarded detail host.
- Add regression coverage that visible `Show compacted range` buttons are not generated for unrelated text/tool/working rows when compaction details are expanded.
- Replace brittle fixed-delay question decision-review assertions with explicit waits after the broad suite exposed existing asynchronous timing sensitivity during validation.

## Validation
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|FullyQualifiedName~DecisionReviewRecordsQuestionSubmitAndDismissWithoutHostBridgePolicyChanges"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|FullyQualifiedName~TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
