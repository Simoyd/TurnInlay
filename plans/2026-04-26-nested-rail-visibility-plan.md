# Nested Rail Visibility Plan

## Status
- Status: complete
- Owner: OpenCode agent in `ai/nested-rail-visibility`
- Scope: transcript rail visual contrast only, tests, and docs

## Problem
- The compact/working/message tier alignment is now correct, but nested colored rails can disappear visually inside expanded gray `Compacted` and `Working` regions.
- The intended geometry must not change: compacted brackets remain outermost, working brackets stay one tier inside, and original message brackets stay on the shared message column.

## Implementation Plan
1. Keep the existing bracket columns, margins, and message alignment unchanged.
2. Add a small dark contrast backplate behind each rail/cap and make the colored rail stroke slightly thicker so nested user/assistant/working rails stay visible over gray expanded regions.
3. Add focused headless assertions that nested rails retain their x-position while using the stronger visible stroke/backplate.
4. Update durable docs to lock visibility as a transcript rendering rule.
5. Run focused transcript tests plus the relevant fast/risk suites, then commit the task branch.

## Validation
- Passed: `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong"`
- Initial fast-suite run failed in `ComposerForwardsCommandFilePartsAndKeepsShellAttachmentsUnconsumed` due fixed-delay async waits around file suggestions/submit clearing; the test was tightened to wait for actual suggestion, invocation, and clear states.
- Passed after tightening: `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "ComposerForwardsCommandFilePartsAndKeepsShellAttachmentsUnconsumed"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
