# Compaction Projection Collapse Fix Plan

Date: 2026-04-29

## Scope
- Use the live SampleHost diagnostics repro to classify duplicated rows after compaction.
- Fix compaction projection so archived pre-compaction transcript content is not duplicated as top-level historical final answers after the compacted row.
- Collapse the compacted-history row as soon as route-backed compaction facts are available during compaction, even before the turn final answer exists.
- Open the compaction event section by default so the streaming/generated compaction summary is visible without expanding the archived transcript history.
- Add regression coverage and update durable docs for the changed compaction behavior.

## Live Diagnostics Finding
- Diagnostics endpoint: `http://127.0.0.1:51234/debug/diagnostic-snapshot` with token `local-debug`.
- Runtime/control projection showed one accepted compaction boundary for `turn:message-id-0003`.
- The projected top-level rows included the compacted row and then older final-answer rows such as `message-id-0001`, `message-id-0002`, and other pre-compaction final outputs.
- Root cause: compaction hidden-id filtering excluded every projectable boundary final output globally. That protected old turn finals from being hidden by the later compaction archive, duplicating content already represented by the compacted row.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Capture live diagnostics | Complete | SampleHost snapshot showed projection-level duplication, not just visual stale rows |
| Hide old finals inside compaction archives | Complete | `TranscriptHidesPriorTurnFinalOutputsInsideCompactionArchive` |
| Project compacted-history row during in-progress compaction | Complete | `TranscriptProjectsInProgressCompactionAsCollapsedArchiveWithOpenEvent` |
| Open compaction event summary by default | Complete | Existing compaction projection test updated; compaction event now exposes only the summary message by default |
| Docs updated | Complete | `current-state.md` and `control-contract.md` updated |
| Validation | Complete | Targeted compaction tests, broader controls compaction slice, build, and fast suite passed |
| Local task-branch commit | Pending | Pending |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|FullyQualifiedName~TranscriptHidesPriorTurnFinalOutputsInsideCompactionArchive|FullyQualifiedName~TranscriptProjectsInProgressCompactionAsCollapsedArchiveWithOpenEvent"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~Compaction"`
- Passed: `dotnet build "OpenCodeAvalonia.sln"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`
- Nuance: restore/build emitted existing `NU1900` package-vulnerability lookup warnings for the MyGet Discord feed, but build and tests succeeded.
