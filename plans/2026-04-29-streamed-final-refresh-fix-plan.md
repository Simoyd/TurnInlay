# Streamed Final Refresh Fix Plan

Date: 2026-04-29

## Problem

After tool execution, the final assistant answer can stream into the transcript and then disappear after the runtime refreshes from a stale server snapshot. The visible symptom is that the final response briefly appears, disappears, and the tool/working content appears duplicated or becomes the only visible output.

## Scope

- Reproduce the stale-refresh path where a live streamed terminal assistant message exists after tool output while the next full snapshot is behind.
- Keep the fix in `OpenCodeAvalonia.Runtime` unless a control projection bug is proven separately.
- Preserve route-backed work-boundary and control projection semantics already covered by the prior duplicate-tool fixes.
- Update durable contract docs only if runtime refresh semantics change.

## Assumptions And Unknowns

- Assumption: the stale snapshot is a server/event-ordering race, not an operator submitting overlapping prompts.
- Assumption: a live final text message after the latest user prompt is safer to preserve through a stale refresh than to delete merely because the runtime has become idle/ready.
- Unknown: whether the live sidecar can still emit a later explicit `message.removed` for the assistant message; any fix must not fight explicit live remove events.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree from `origin/dev` | Complete | `ai/fix-streamed-final-refresh` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fix-streamed-final-refresh` |
| Add regression for streamed final output surviving stale refresh after tool use | Complete | `ReadyRefreshDoesNotDropStreamedFinalAnswerWhenSnapshotStillShowsOnlyToolWork` |
| Implement minimal refresh merge fix | Complete | Runtime refresh merge now preserves a live terminal assistant reply for the latest user turn until refreshed `/message` catches up |
| Update durable docs/plan | Complete | `docs/reference/control-contract.md` and this plan |
| Validate targeted tests and fast suite | Complete | Targeted runtime refresh tests, solution build, and fast suite passed |
| Commit local task branch | Pending | Commit hash |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Run targeted runtime test for the new stale-refresh regression.
- Run relevant existing runtime streaming refresh tests.
- Run `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`.

## Validation Results

- Passed: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~ReadyRefreshDoesNotDropStreamedFinalAnswerWhenSnapshotStillShowsOnlyToolWork|FullyQualifiedName~FullRefreshDoesNotReplaceAccumulatedStreamingTextWithStaleSnapshot|FullyQualifiedName~MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments"`
- Passed: `dotnet build "OpenCodeAvalonia.sln"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`
- Merge closeout validation initially exposed timing sensitivity in the new regression's separate idle/ready-state wait; the test was tightened to drive one stale full refresh after setting idle status and assert the final text preservation contract after that transcript refresh is observed, then the targeted refresh tests passed again.
- During the rerun, `ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability` failed once in the full fast suite and passed on exact rerun; the full fast suite then passed on rerun.
