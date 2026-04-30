# Live Compaction Projection Timing Plan

Date: 2026-04-30

## Scope
- Fix live compaction projection so the collapsed compaction archive appears when the summary assistant envelope opens, even before summary text deltas arrive.
- Keep real upstream messages in runtime state while preventing the raw temporary `Compacted - context overflow` marker and generic empty-assistant protocol notice from appearing in that live projected state.
- Preserve final compaction projection behavior and live summary overlay once real text streams.

## Assumptions And Unknowns
- The explicit compaction marker plus summary-message parent relationship remains the earliest safe runtime signal while `/turns` refresh lags.
- A blank summary envelope should project only while it is the unfinished live tail; settled blank summary failures should remain visible/fail raw rather than being hidden indefinitely.
- No public contract shape needs to change; a neutral pending preview can be internal presentation/runtime state.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `ai/live-compaction-projection` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-live-compaction-projection` |
| Implement runtime provisional blank-envelope boundary | Complete | `OpenCodeRuntimeSession.TryCreateProvisionalStreamingCompactionBoundary` now accepts live blank summary envelopes and uses `Compacted` until real text streams |
| Preserve settled blank-summary visibility | Complete | Blank provisional projection is limited to unfinished live-tail summary messages while upstream still reports busy live transcript state |
| Suppress in-progress summary empty notice | Complete | Compaction event nested summary rendering suppresses the generic empty-assistant notice only for summary messages in that projected event path |
| Keep ordinary empty assistant notices | Complete | Existing ordinary empty-assistant tests remain unchanged and are included in targeted/fast validation |
| Add/update regression tests | Complete | Runtime and controls tests cover blank-envelope projection before summary delta and no raw marker/empty notice in the live blank projected state |
| Update durable docs/plan | Complete | `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and this plan updated |
| Validation | Complete | Focused runtime test passed after correcting the test fixture to model an unfinished blank summary envelope; focused controls tests passed; fast suite passed; `Risk=TranscriptRendering` passed |
| Local task-branch commit | Complete | This plan update is included in the local task-branch commit; final report records the hash |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Run targeted runtime test: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimeBuildsProvisionalCompactionBoundaryWhenSummaryStartsStreaming"`.
- Run targeted controls tests around in-progress compaction and empty assistant notices.
- Run fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with a timeout at or above the playbook guidance.

## Validation Results
- Initial focused runtime run failed because the existing fake summary-message helper modeled the blank envelope with `finish = "stop"`; the test fixture was corrected to use an unfinished blank summary envelope for the live case.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RuntimeBuildsProvisionalCompactionBoundaryWhenSummaryStartsStreaming"` passed: 1 passed.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptProjectsInProgressBlankSummaryCompactionWithoutRawMarkerOrEmptyNotice|FullyQualifiedName~TranscriptProjectsInProgressCompactionAsCollapsedArchiveWithOpenEvent|FullyQualifiedName~EmptyAssistant"` passed: 6 passed.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed: Core 10, Runtime 93, SampleHost 15, Controls 145.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Risk=TranscriptRendering"` passed: Controls 4; other projects reported no matching tests.
