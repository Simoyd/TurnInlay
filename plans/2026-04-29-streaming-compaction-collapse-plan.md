# Streaming Compaction Collapse Plan

Date: 2026-04-29

## Scope
- Correct live compaction projection so real transcript collapse occurs as soon as summary-backed compaction facts are available while the summary is streaming.
- Prevent earlier `Working` projections from blocking the broader compaction archive projection when their hidden message sets overlap.
- Keep the generated summary visible without rendering a raw/fake compaction marker row as a substitute for archive collapse.
- Add focused regression coverage, update durable docs, validate, and commit the task branch locally.

## Assumptions And Unknowns
- The runtime `/turns` facts remain the authority; the control must not infer collapse from transcript shape alone.
- The observed weird compact line is treated as a projection-priority bug: a compaction marker/summary appears while older work-span projections keep the actual archive from taking over.
- No upstream source or sidecar change is expected for this correction.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `ai/streaming-compaction-collapse` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-streaming-compaction-collapse` |
| Identify projection-priority failure | Complete | Earlier `Working` projection items could claim overlapping hidden ids before the broader compaction archive item |
| Implement compaction-first overlap selection | Complete | `SelectNonOverlappingProjectionItems` now prioritizes compaction archive projections by archive breadth before normal work spans |
| Prove streaming summary collapses real archive | Complete | `StreamingCompactionArchiveSupersedesOverlappingPriorWorkingProjection` |
| Update durable docs | Complete | `current-state.md` and `control-contract.md` updated |
| Validation | Complete | Focused controls slice, broader compaction slice, full build, and fast solution suite passed |
| Local task-branch commit | Pending | Pending |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~StreamingCompactionArchiveSupersedesOverlappingPriorWorkingProjection|FullyQualifiedName~TranscriptProjectsInProgressCompactionAsCollapsedArchiveWithOpenEvent|FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~Compaction"`
- Passed: `dotnet build "OpenCodeAvalonia.sln"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`
