# Compaction Activity Recency Plan

Date: 2026-05-01

## Scope

Fix the activity wording regression where `Compacting context` can remain stuck after compaction when later work continues in the same turn.

## Assumptions And Unknowns

- Current normalized message order is sufficient to decide latest same-turn activity; no upstream event/schema, `/turns`, sidecar, or public API change is expected.
- Pending approval/question and pending/running `ToolActivities` keep top-level precedence before current-turn message fallback wording.
- Compaction marker, summary, replay, continue, and visible-context messages are still excluded from prompt-anchor selection; the latest real user-authored prompt remains the turn anchor.
- Validation found only one test expectation nuance: the running-tool case must allow the existing `WaitingForTool` state because pending/running `ToolActivities` keep top-level precedence while still showing `Using tools`.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree from fetched `origin/dev` | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug compaction-activity-recency` created `ai/compaction-activity-recency` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-activity-recency`. |
| Runtime status resolver uses latest relevant current-turn activity | Complete | `OpenCodeRuntimeSession.ResolveLatestTurnActivityStatusText` now scans current-turn messages in reverse order and classifies the latest relevant assistant, compaction, replay, or continue activity. |
| Control legacy/display fallback uses same recency rule | Complete | `OpenCodeControlViewModel.ResolveActivityStatusTextFromMessages` mirrors the runtime recency scan for legacy `Waiting for final response` normalization. |
| Runtime focused tests cover compaction latest, later text, later reasoning, later running tool, later completed tool/replay/continue/ambiguous continuation, and previous-turn compaction isolation | Complete | Added focused runtime tests and reran them successfully after correcting the running-tool state expectation. |
| Control focused tests cover visible fallback/inline indicator when archive summary remains visible but later assistant row owns activity | Complete | Added `LegacyCompactionFallbackUsesLatestPostCompactionAssistantActivity`; existing live-summary test still passes. |
| Durable docs document latest-activity-scoped compaction wording | Complete | Updated `docs/architecture/current-state.md` and `docs/reference/control-contract.md`. |
| Validation recorded | Complete | See validation evidence below. |
| Local task branch commit created without push | Complete | This completed plan state is included in the local task-branch commit; final handoff records the commit hash. |
| Integrate latest `origin/dev` before push | Complete | Merge-to-dev closeout fetched newer `origin/dev`; the only content conflict was `docs/reference/control-contract.md`, resolved by preserving the incoming current-contract compaction projection wording plus this task's latest-activity-scoped activity wording. |

## Validation Evidence

- `dotnet test "tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RuntimeShowsCompactingContextForCurrentTurnCompactionActivity|FullyQualifiedName~RuntimeUsesLatestPostCompactionAssistantTextForBusyStatus|FullyQualifiedName~RuntimeUsesLatestPostCompactionReasoningForBusyStatus|FullyQualifiedName~RuntimeUsesLatestPostCompactionRunningToolForBusyStatus|FullyQualifiedName~RuntimeUsesWorkingForPostCompactionContinuationWaits|FullyQualifiedName~RuntimeDoesNotUsePreviousTurnCompactionForLaterRealUserPrompt"` initially failed only because the new running-tool assertion expected `Running`; runtime correctly used `WaitingForTool` with `Using tools` due top-level `ToolActivities` precedence.
- `dotnet test "tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj" --no-restore --filter "FullyQualifiedName~RuntimeShowsCompactingContextForCurrentTurnCompactionActivity|FullyQualifiedName~RuntimeUsesLatestPostCompactionAssistantTextForBusyStatus|FullyQualifiedName~RuntimeUsesLatestPostCompactionReasoningForBusyStatus|FullyQualifiedName~RuntimeUsesLatestPostCompactionRunningToolForBusyStatus|FullyQualifiedName~RuntimeUsesWorkingForPostCompactionContinuationWaits|FullyQualifiedName~RuntimeDoesNotUsePreviousTurnCompactionForLaterRealUserPrompt"` passed: 9 passed, 0 failed.
- `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptProjectsInProgressCompactionWithLiveSummaryMessage|FullyQualifiedName~LegacyCompactionFallbackUsesLatestPostCompactionAssistantActivity"` passed: 2 passed, 0 failed.
- `dotnet build "OpenCodeAvalonia.sln" -m:1` passed with 0 errors and 8 warnings. Warnings were NU1900 vulnerability-data fetch failures for `https://www.myget.org/F/discord-net/api/v3/index.json`; the Debug build also refreshed the allowed worktree-local dev sidecar/app-local sample-host sidecar.
- `dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow"` passed: Core 10, Runtime 107, SampleHost 15, Controls 155; 287 total passed, 0 failed.
- During push closeout, `scripts/agent-merge-to-dev.ps1` initially blocked at `integrate-origin-dev` because newer `origin/dev` conflicted in `docs/reference/control-contract.md`; two read-only xhigh investigation lanes reviewed origin-dev and task-branch intent, and the conflict was resolved in the task worktree before revalidation.
- Post-integration `dotnet build "OpenCodeAvalonia.sln" -m:1` passed with 0 errors and NU1900 vulnerability-data fetch warnings for the MyGet feed.
- Post-integration `dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow"` initially had one Controls test fail during Avalonia Headless disposal (`FooterOpenMessageTargetIsRemovedButInlineLinkAndFileOpenRemain`); exact rerun of that test passed, and a full fast-suite rerun then passed: Core 10, Runtime 107, SampleHost 15, Controls 155; 287 total passed, 0 failed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
