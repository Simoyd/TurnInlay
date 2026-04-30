# Live Empty Response Rendering Plan

## Scope

- Fix the transcript placeholder that shows `Response opened. No visible Content.` while the current assistant response is still live and may still receive content.
- Preserve the placeholder for settled empty assistant protocol envelopes after the run moves on or ends.
- Keep the change inside the control projection/rendering path with focused tests and docs.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Investigate current rendering path with requested xhigh subagent | Complete | Subagent identified unconditional empty assistant notice in `OpenCodeControlViewModel.cs` and recommended live-tail suppression. |
| Implement live-tail suppression | Complete | Added session-state and projected-tail context to message render state creation/cache key. |
| Preserve settled empty assistant notice | Complete | Existing settled test remains and targeted live/settle/later-message coverage added. |
| Update durable docs | Complete | Updated current state/control contract wording for live-tail behavior. |
| Validate | Complete | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~EmptyAssistant"` passed before and after cleanup; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed. |
| Commit task branch | Complete | This plan is included in the local task-branch handoff commit. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Notes

- The live-tail condition is deterministic control state, not provider/manual runtime proof.
- The suppression follows the existing inline-thinking states: initializing, running, waiting for tool, and cancelling. Settled states and approval waits render the notice.
