# Turn Footer Root Row Plan

Date: 2026-05-01

## Status
- Status: implemented and validated on `ai/turn-footer-root-row`; local task-branch commit evidence is the commit containing this plan update.
- Owner: current implementation thread.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-turn-footer-root-row`.
- Deliverable: keep completed-turn agent/model footer content unchanged, but render the footer outside the role-rail message group so the rail does not extend through the footer line.

## Assumptions And Unknowns
- The existing footer eligibility, metadata source, text, and compaction behavior remain correct.
- The requested visual change is layout-only: move the footer below the message group root, not into a separate transcript item or new data contract.
- Nested expanded `Working` and compaction archive details should inherit the same layout because they reuse the transcript message template.

## Flat Done Ledger
| Item | Status | Evidence | Verification | Blocker |
| --- | --- | --- | --- | --- |
| Move footer outside role-rail group | Implemented and validated | `TurnFooterTextBlock` is now a sibling below `TranscriptMessageGroup` inside `TranscriptMessageRoot` | Focused control test passed | None |
| Preserve footer text and eligibility behavior | Implemented and validated | No view-model/footer eligibility changes | Existing footer test passed | None |
| Add visual regression assertion for rail/footer separation | Implemented and validated | `CompletedAssistantTurnShowsAgentAndConnectorModelFooter` asserts footer is not a descendant of `TranscriptMessageGroup` and rail ends before the footer | Focused control test passed | None |
| Update durable docs | Implemented | Current-state and control-contract describe the below-rail-group placement | Docs review complete | None |
| Validate | Implemented and validated | Focused control test, build, and fast suite passed | Commands recorded below | None |
| Commit locally without push | Implemented by final task commit | Commit containing this plan update is the durable handoff | Final workflow status reports commit hash | None |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Verification Plan
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~CompletedAssistantTurnShowsAgentAndConnectorModelFooter"`.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~CompletedAssistantTurnShowsAgentAndConnectorModelFooter"` passed: 1 passed.
- `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 10, Runtime 108, SampleHost 15, Controls 157.
