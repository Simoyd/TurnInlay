# Compaction Archive Carry Forward Correction Plan

Date: 2026-05-01

## Scope

Correct the compaction archive topology after the nested-summary implementation: each valid compaction still projects one top-level `Compacted - <summary preview>` row, but a compaction's summary and replay/fallback prompt move into the following compaction archive when a following valid compaction exists. The latest compaction's summary and replay/fallback prompt remain top-level because no later archive can absorb them yet.

No upstream OpenCode source or sidecar changes are expected.

## Assumptions And Unknowns

- Route-backed valid compaction projection order is chronological by selected compaction archive anchor.
- `compaction_continue` remains runtime machinery and is hidden at root and inside projected archive detail.
- Replay/fallback prompt synthetic ids must continue to use the represented compaction projection id even when displayed inside a later archive.
- Optional post-compaction `Working` remains top-level only for the latest compaction; earlier post-compaction work is archived by later compaction detail.
- `docs/architecture/product-boundary.md` has stale compaction ordering wording but no product-boundary change is needed.

## Done Ledger

| Item | Status | Owner | File scope | Deliverable | Verification | Blocker | Done when | Manual decision/resource need | Bypass/fallback used or proposed | User confirmation state |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Projection contexts | Complete | This agent | `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs` | Ordered compaction contexts know following compaction and carried previous summary/prompt | Compaction tests passed | None | Latest summary/prompt root, previous summary/prompt carried into following archive | None | None | Not needed |
| Archive detail filtering | Complete | This agent | `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs` | Archive detail prepends previous summary/prompt and does not render raw compaction marker/replay/continue rows | Compaction tests passed | None | `compaction_continue` hidden; raw replay hidden; carried prompt id remains represented compaction id | None | None | Not needed |
| Tests | Complete | This agent | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | One-, two-, and three-compaction assertions match carry-forward topology | Targeted compaction tests passed | None | Single compaction keeps S/P root; repeated compactions prove chained carry into following archive and latest S/P at root | None | None | Not needed |
| Docs | Complete | This agent | `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md`, `plans/README.md`, `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md` | Current docs supersede self-nesting wording and describe carry-forward topology | Diff review and stale-wording grep | None | Docs align with current implementation truth | None | None | Not needed |
| Validation | Complete | This agent | Requested commands | Run targeted compaction, build, fast suite, and TranscriptScroll risk tests | Command output | None | Required commands pass or no-match projects are recorded honestly | None | None | Not needed |
| Commit | Pending | This agent | Task branch | New corrective local commit, no amend and no push | Commit script/status | None | New commit hash recorded and worktree clean | None | None | Not needed |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Log

- Passed after expected assertion updates: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` (17 passed)
- Passed: `dotnet build OpenCodeAvalonia.sln` (0 warnings, 0 errors)
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` (Core 10, Runtime 93, SampleHost 15, Controls 149 passed)
- Passed with no matching tests in Core/Runtime/SampleHost and Controls coverage run: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` (Controls 13 passed)

## Supersession Note

This plan supersedes the self-nesting interpretation in `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md`. That plan remains useful evidence for hiding raw root rows, but current topology carries each compaction's summary and replay/fallback prompt into the next valid compaction archive when one exists, leaving only the latest compaction's summary and replay/fallback prompt at root.

## Later Convergence Correction

`plans/2026-05-01-compaction-convergence-fixes-plan.md` narrows this plan's archive-detail behavior: carried/latest semantic prompt projections also carry the raw prompt ids they represent, and expanded archive detail filters those represented raw source/replay/fallback ids by id so replay/fake/continue-looking prompts do not duplicate. It also records the runtime-side merge behavior for multiple live/provisional compactions during stale or temporarily invalid `/turns` windows.
