# Prompt Alignment And Working Rails Plan

## Status
- Status: complete
- Owner: OpenCode agent in `ai/prompt-align-working-lines`
- Scope: transcript text bubble alignment, nested working message rail visibility, focused tests, and docs

## Problem
- The compact tier layout pass made user text bubbles always left-aligned. Long user prompts should still use the available transcript width, but short user prompts should sit on the right side of the user message group.
- Expanded `Working` regions must visibly reveal original assistant message groups with their normal assistant brackets/rails inside the working tier.

## Implementation Plan
1. Restore role-aware text-block alignment so user text bubbles align right while assistant/tool text remains left-aligned and all roles can still consume the available width when content wraps.
2. Tighten expanded `Working`/`Compacted` nested transcript projection styling so nested normal message rails are not clipped or hidden by the disclosure container.
3. Add focused headless layout assertions for short user bubble right alignment, long user bubble full-width behavior, and assistant rails inside expanded working details.
4. Update durable docs for the transcript alignment rule.
5. Run focused control tests plus the relevant fast/risk suites, then commit the task branch.

## Assumptions
- Right alignment applies to user text bubbles, not to the entire transcript group or bracket tier.
- Long user prompts should become effectively full-width through normal wrapping/measurement rather than through a fixed max-width cap.
- Expanded working contents should continue using the same normal transcript message template instead of a separate detail bubble.

## Validation
- Passed: `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong|TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
