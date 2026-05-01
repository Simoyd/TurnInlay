# Compaction Replay Summary Projection Plan

Superseded/narrowed on 2026-05-01 by `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md` where this plan describes the real summary message or replay/fallback prompt as separate root rows. Current valid compaction projection nests the real summary and replay/fallback prompt inside the expanded `Compacted` archive detail.

## Scope
- Correct deterministic compaction projection so complete compactions keep the archive row and the real assistant summary row visible.
- Prefer real `compaction_replay` prompt content as the post-summary prompt anchor, including differences from the original source prompt.
- Keep `compaction_continue` hidden as runtime machinery and prevent it alone from creating an early fake/original prompt.
- Add display-only diagnostics when projection must fall back to the original/source prompt because no replay prompt exists.
- Preserve final assistant output, optional post-compaction `Working`, represented-row hiding, duplicate replay suppression, raw fallback for invalid facts, live summary/thinking behavior, recall read-only semantics, and stable synthetic archive/original ids.

## Supersession Note
- `plans/2026-04-30-multiple-compaction-archives-plan.md` narrows the projection selection behavior for repeated valid route-backed compactions: archive/replay/summary/fallback row shape from this plan remains current, but compaction projections are now de-duplicated by compaction projection identity and anchored at their own compaction marker so separate valid compactions can remain projected simultaneously under the existing single-open expansion policy.

## Assumptions And Unknowns
- No upstream OpenCode source or sidecar changes are expected; this is a control projection, tests, and docs correction over existing normalized messages and `/turns` facts.
- The real summary assistant message remains a runtime transcript message and should be re-added after the synthetic archive row for both complete and incomplete compaction projections.
- A replay prompt is runtime truth and should supply projected prompt text when present before post-summary assistant output.
- Fallback original/source prompt projection is acceptable only when a complete deterministic boundary needs a readable prompt anchor and no replay prompt is available; it must be visibly diagnostic-marked as display-only projection metadata, not a real runtime message.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Dedicated task worktree from `origin/dev` | Complete | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-replay-summary-projection` on `ai/compaction-replay-summary-projection` |
| Inspect current compaction projection and tests | Complete | Reviewed `OpenCodeControlViewModel.cs`, controls compaction tests, current docs, previous compaction plans, and test-selection playbook |
| Preserve archive and real summary rows | Complete | `AddCompactionProjection(...)` now re-adds the real summary message after the archive row for complete and incomplete compactions; focused tests assert the summary row remains visible after complete projection |
| Prefer runtime replay prompt content | Complete | Replay helper selects real `compaction_replay` prompts before post-summary assistant output; tests assert replay text differs from source and is the projected prompt text |
| Hide continue without early fallback | Complete | `compaction_continue` rows remain hidden by implicit prompt hiding, but no longer trigger incomplete fallback prompt projection; focused test asserts archive plus summary only |
| Add fallback provenance diagnostics | Complete | Complete no-replay fallback prompts carry `Projection` diagnostics stating display-only/non-runtime provenance; focused test asserts the diagnostic metadata |
| Preserve final output, optional post-working, duplicate suppression, raw fallback, live summary/thinking, recall, and stable ids | Complete | Focused compaction suite passes after updates and still covers final output, post-working, duplicate replay suppression, invalid raw fallback, live summary/thinking, read-only recall, and stable synthetic ids |
| Update durable docs and supersession routing | Complete | Updated `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `plans/README.md`, and supersession notes in recent compaction plans |
| Run required validation | Complete | Build, focused compaction tests, fast suite, and `Risk=TranscriptScroll` passed; warning nuance recorded below |
| Commit local task branch without push | Complete | Local task branch commit `23375e7853f2` created by `scripts/agent-commit-task.ps1`; final plan-evidence update is committed in a follow-up commit |

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`
- Rerun any failed test by exact name after fixing it.

## Validation Results
- Initial focused compaction run failed `TranscriptProjectsOverflowReplayCompactionBoundaryAsArchiveRow` because replay prompts still carry timestamp diagnostics, so the assertion was corrected to reject only projection/fallback diagnostics; exact rerun passed.
- Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsArchiveRow"`.
- Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` with 16 passed.
- Passed: `dotnet build OpenCodeAvalonia.sln` with 0 errors and 9 `NU1900` warnings caused by inability to load vulnerability data from `https://www.myget.org/F/discord-net/api/v3/index.json`; the Debug sample-host sidecar ensure step refreshed the repo-local ignored dev sidecar under the task worktree.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with Core 10, Runtime 93, SampleHost 15, and Controls 148 tests passed; restore repeated the same `NU1900` vulnerability-data warnings.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` with Controls 13 tests passed; other projects had no matching tests and restore repeated the same `NU1900` vulnerability-data warnings.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
