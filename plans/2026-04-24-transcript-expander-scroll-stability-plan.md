# 2026-04-24 Transcript Expander Scroll Stability Plan

## Status
Completed

## Problem
Opening some transcript details can move the virtualized transcript unexpectedly. The reported symptom is that opening tool output, and especially a reasoning trace, can jump the transcript upward to older messages instead of keeping the clicked detail under the operator.

## Root Cause
- Tool detail expanders only pause bottom-follow after the expander has already changed state, leaving a window where layout changes can be interpreted as non-user drift.
- Reasoning trace expanders do not currently use the transcript detail interaction hooks at all, so opening reasoning can still trigger bottom-follow/layout correction as if it were passive transcript growth.
- Expansion inside a virtualized list changes realized item heights. Without preserving the clicked expander as a viewport anchor, Avalonia layout/virtualization corrections can shift the visible transcript even when bottom-follow is paused.

## Fix Plan
1. Treat both tool-detail and reasoning-trace expander opens as operator inspection actions before the expansion layout change.
2. Pause transcript bottom-follow immediately on the expander pointer/key interaction, not only after expansion/collapse is raised.
3. Capture the clicked expander's position relative to the transcript `ScrollViewer` before expansion and restore that anchor after layout settles.
4. Preserve existing tool expansion-state behavior across refresh/recycle.
5. Add focused control regression coverage for reasoning expansion so future changes do not reintroduce bottom-follow snapping during operator inspection.
6. Update durable docs to describe the refined expander scroll behavior.

## Validation Plan
- Run focused `OpenCodeAvalonia.Controls.Tests` coverage.
- Run `dotnet build OpenCodeAvalonia.sln`.
- Run `dotnet test OpenCodeAvalonia.sln`.

## Work Board
- [x] status: completed | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: root-cause inspection | verification: reviewed transcript follow, layout, reasoning, and tool expander paths | blocker: none | done-when: bug mechanism is identified
- [x] status: completed | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, control tests, docs | deliverable: expansion scroll stability fix | verification: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ReasoningTraceExpansionPausesTranscriptAutoFollow|FullyQualifiedName~TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom|FullyQualifiedName~ToolDetailExpansionSurvivesTranscriptRefresh"`; `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: opening reasoning/tool details is treated as operator inspection and no longer triggers bottom-follow snapping

## Implementation Notes
- Reasoning trace expanders now share the transcript detail interaction hooks used by tool-detail expanders.
- Pointer and keyboard interaction capture the clicked expander position before expansion and pause bottom-follow immediately.
- Expansion/collapse restores the captured expander anchor over two queued layout passes so virtualization and delayed extent corrections do not move the operator away from the clicked detail.
- Tool-detail expansion state remains preserved through the existing stable message/tool identity path.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ReasoningTraceExpansionPausesTranscriptAutoFollow|FullyQualifiedName~TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom|FullyQualifiedName~ToolDetailExpansionSurvivesTranscriptRefresh"` passed with `3` tests.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln --no-build` passed with `109` tests.
