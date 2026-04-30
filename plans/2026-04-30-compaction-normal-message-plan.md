# Compaction Normal Message Plan

Superseded on 2026-04-30 by `plans/2026-04-30-compaction-archive-restore-plan.md`. The normal-message projection shape recorded here was rejected; current compaction projection keeps the expandable `Compacted - <summary preview>` archive row before the original prompt while preserving live summary streaming behavior.

## Scope
- Make complete compaction summaries render as normal assistant messages instead of collapsible `Compacted - <summary preview>` rows.
- Remove the separate complete-compaction heading/event presentation that adds an extra left rail tier around the summary.
- Keep deterministic route-backed compaction hiding for represented archived history, original prompt display, post-compaction `Working`, and final-output visibility.

## Assumptions And Unknowns
- The user wants the visible compaction summary text to remain, but without a collapsible heading or extra bracket/rail region.
- Read-only host `RecallCompactedRangeAsync(...)` can remain available as a public method; this change only removes the built-in normal transcript disclosure row.
- No upstream OpenCode source or sidecar change is needed because this is control-side transcript projection and rendering.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Dedicated task worktree from `origin/dev` | Complete | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-normal-message` on `ai/compaction-normal-message` |
| Complete compaction summary is not collapsible | Complete | `TranscriptProjectsCompactionBoundaryWithNormalSummaryMessage` and related compaction tests assert normal summary messages and no `CompactionSummary`/`CompactionEvent` blocks |
| Extra compaction heading/event row removed for complete compactions | Complete | Focused compaction control tests passed |
| Docs aligned with new compaction UI truth | Complete | Updated current state, control contract, product boundary, accessibility note, and plan index |
| Validation run | Complete | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"`; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; `dotnet build OpenCodeAvalonia.sln` |
| Local task-branch commit | Complete | Task branch commit created after final status/diff review |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
