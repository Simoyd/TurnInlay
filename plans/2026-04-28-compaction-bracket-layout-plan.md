# Compaction Bracket Layout Plan

Date: 2026-04-28

## Status
- Status: implemented and validated on `ai/compaction-bracket-layout`.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/compaction-bracket-layout`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-bracket-layout`.
- Deliverable: align the expanded `Compaction` event-region bracket with `Working` group brackets and prove compaction brackets span expanded detail content.
- Validation target: focused control transcript projection test plus build/fast suite as feasible under the normal test-selection workflow.

## User Intent
- The `Compaction` disclosure region is a grouped transcript-message region like `Working`.
- Its bracket belongs in the same group rail column used by `Working`, not in the normal single-message column.
- The outer `Compacted - <summary preview>` rail remains the compacted-region container tier from the existing nested-rail design.
- Expanded compaction brackets must span the full height of the revealed compaction content, matching `Working` expanded-region behavior.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Confirm layout interpretation | Complete | Current control template and view model put compaction summary in a different bracket column than `Working`; compaction event used the default message column. |
| Fix compaction bracket column | Complete | `OpenCodeMessageViewItem.TranscriptBracketColumn` now treats `Working` and `CompactionEvent` as the same grouped disclosure rail tier while preserving the outer `Compacted` container rail. |
| Make bracket height behavior explicit | Complete | `TranscriptMessageBracket` and the vertical rail/backplate explicitly stretch vertically, preserving full expanded-region height. |
| Add regression proof | Complete | `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows` now asserts `Compaction` event rail alignment with `Working` and full bracket span over expanded compaction detail regions. |
| Durable docs | Complete | This plan records the correction; no public host contract changed. |
| Validation | Complete | Focused compaction layout test, solution build, and fast suite passed. |
| Local task-branch commit | Complete | This plan is committed with the implementation on the task branch. |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
