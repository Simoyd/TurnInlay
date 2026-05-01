# Compaction Archive Nested Summary Prompt Plan

Date: 2026-05-01

## Scope

Correct deterministic compaction projection so valid compaction-bearing boundaries expose only the expandable `Compacted - <summary preview>` archive row at top level, plus optional post-compaction `Working` and final output rows, while nesting the real summary message and replay/fallback prompt inside the expanded archive detail.

No upstream OpenCode source or sidecar changes are expected.

## Assumptions And Unknowns

- Route-backed compaction-collapse facts remain the source of truth for valid archive projection.
- `compaction_continue` remains runtime machinery and should not be rendered as primary UI content.
- Existing `OpenCodeOriginalPromptMessagePart` can represent nested replay/fallback prompt detail without template changes.
- Live summary thinking may move with the nested summary row; if tests expose a loss of required indicator behavior, the archive row or nested summary detail will carry enough visible state without reintroducing a root summary row.

## Done Ledger

| Item | Status | Owner | File scope | Deliverable | Verification | Blocker | Done when | Manual decision/resource need | Bypass/fallback used or proposed | User confirmation state |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Projection shape | Complete | This agent | `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs` | Root projection excludes real summary and synthetic original/replay prompt rows for valid compactions; archive detail includes them in deterministic order | `FullyQualifiedName~Compaction` passed | None | Root ids exclude `msg-summary*` and `oca-original-prompt:*`; expanded archive detail contains summary and replay/fallback prompt | None | None | Not needed |
| Repeated compactions | Superseded | This agent | Controls tests | Multiple valid compactions still produce multiple archive rows and single-open expansion still works | `FullyQualifiedName~Compaction` passed at the time | None | Superseded by the carry-forward correction plan; archives no longer own their own nested summary/prompt | None | None | Not needed |
| Preserved behavior | Complete | This agent | Controls tests | Continue hidden, replay preferred, fallback diagnosed, invalid facts raw, final output visible, compaction-vs-working priority preserved | `FullyQualifiedName~Compaction` passed | None | Existing and updated assertions pass | None | None | Not needed |
| Docs | Superseded | This agent | `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, `plans/README.md`, recent compaction plans | Same-day carry-forward correction supersedes this plan's self-nesting docs | Diff review | None | See `plans/2026-05-01-compaction-archive-carry-forward-correction-plan.md` for current docs/implementation truth | None | None | Not needed |
| Validation | Complete | This agent | Test/build commands | Run requested validation commands | Command output | None | Required commands pass or no-match projects are recorded honestly | None | `dotnet build-server shutdown` retry was not needed | Not needed |
| Commit | Complete | This agent | Task branch | Local task-branch commit without push | `git status`, commit script, final handoff | None | Commit hash recorded in final handoff and worktree status clean | None | None | Not needed |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Log

- Passed after one expected test-adjustment iteration: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` (17 passed)
- Passed: `dotnet build OpenCodeAvalonia.sln` (0 warnings, 0 errors)
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` (Core 10, Runtime 93, SampleHost 15, Controls 149 passed)
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` (Controls 13 passed; other test assemblies had no matching tests)

## Supersession Note

This plan narrows the recent compaction projection records where they describe root-level real summary rows or root-level replay/fallback original prompt rows after the archive row. The current target shape nests those rows in the expanded `Compacted` archive detail.

## Later Correction

`plans/2026-05-01-compaction-archive-carry-forward-correction-plan.md` supersedes this plan's self-nesting interpretation. Current projection carries each non-latest compaction's summary and replay/fallback prompt into the following compaction archive, while the latest compaction's summary and replay/fallback prompt remain root rows because no later archive can absorb them yet.

## Later Convergence Correction

`plans/2026-05-01-compaction-convergence-fixes-plan.md` further narrows compaction archive detail: semantic replay/fallback prompt projections carry represented raw ids, and archive detail filters represented raw prompt source/replay/fallback rows by id instead of relying on same-text de-duplication. It also supersedes singleton live/provisional runtime boundary behavior by merging unrepresented provisional compactions with still-consistent existing compaction boundaries.
