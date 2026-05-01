# Minimal Compaction Trigger Plan

## Supersession Note
- `plans/2026-04-30-compaction-replay-summary-projection-plan.md` supersedes this plan where it allowed explicit `compaction_continue` metadata alone to create an early display-only original prompt. Current projection hides `compaction_continue` text as runtime machinery, preserves the real summary row, prefers real `compaction_replay` prompt content, and uses diagnostic-marked display-only original/source fallback only for complete no-replay boundaries.

## Scope
- Implement the minimal compaction trigger rule in the control/runtime projection layer without changing upstream OpenCode source or sidecar artifacts.
- Show the synthetic display-only original prompt only after either a valid complete compaction boundary exists or explicit `compaction_continue`/`compaction_replay` metadata is visible in normalized messages for that compaction.
- Keep early live/provisional compaction as archive row plus real streaming summary assistant row, with raw replay/continue prompts hidden immediately once explicit metadata appears.

## Assumptions And Unknowns
- Current normalized message metadata already exposes `IsCompactionContinue`, `IsCompactionReplay`, and `CompactionReplaySourceMessageId`; no runtime contract change is expected.
- Incomplete compaction boundaries without replay/continue metadata are still sufficiently safe to hide represented pre-compaction archive content, but not safe enough to synthesize the original prompt.
- Duplicate same-text replay suppression should stay limited to sufficiently complete compaction boundaries so arbitrary incomplete live gaps do not hide ordinary user text.
- Stable synthetic IDs can be narrowed to compaction projections only, leaving normal non-compaction `Working` IDs unchanged.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Dedicated task worktree from `origin/dev` | Complete | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-minimal-compaction-trigger` on `ai/minimal-compaction-trigger` |
| Inspect current compaction projection and tests | Complete | Reviewed `OpenCodeControlViewModel.cs`, compaction tests, current docs, and test-selection playbook |
| Implement minimal original-prompt trigger | Complete | `AddCompactionProjection(...)` gates original prompt creation through `ShouldShowOriginalPromptAfterCompaction(...)` |
| Hide explicit replay/continue rows for provisional metadata | Complete | `GetImplicitCompactionPromptMessageIds(...)` hides explicit metadata rows without requiring final output |
| Stabilize compaction synthetic IDs across pending-to-complete | Complete | Compaction projections use `GetCompactionProjectionId(...)` keyed by work id plus compaction/summary message ids; normal non-compaction `Working` IDs are unchanged |
| Preserve raw fallback, duplicate suppression, final output, live summary/thinking, read-only recall | Complete | Focused compaction tests pass, including new provisional metadata and stable-id coverage |
| Update durable docs and plan index | Complete | Updated `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and `plans/README.md` |
| Run focused controls compaction tests | Complete | Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` |
| Run fast suite | Complete | Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` |
| Run matching risk group | Complete | Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering|Risk=ControlRichSurface"` |
| Commit local task branch without push | Complete | Local task branch commit `501e51193c93` created by `scripts/agent-commit-task.ps1`; a follow-up plan-ledger commit records this final evidence |

## Validation
- Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` with 16 passed, 0 failed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering|Risk=ControlRichSurface"` with 9 matching controls tests passed and no failures; other projects reported no matching tests for that filter.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with Core 10, Runtime 93, SampleHost 15, and Controls 148 tests passed.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
