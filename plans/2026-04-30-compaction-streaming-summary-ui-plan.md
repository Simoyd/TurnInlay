# Compaction Streaming Summary UI Plan

Superseded/narrowed on 2026-05-01 by `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md`, `plans/2026-05-01-compaction-archive-carry-forward-correction-plan.md`, and `plans/2026-05-01-compaction-convergence-fixes-plan.md` where this plan preserves the real summary row at top level or assumes singleton live/provisional boundary refresh. Current valid compaction projection keeps separate archive rows, carries non-latest summaries/prompts into following archive detail, filters represented raw prompt ids from expanded detail, and merges unrepresented live/provisional compactions with still-consistent existing compaction boundaries during stale `/turns` windows.

Date: 2026-04-30

## Scope
- Render active/incomplete compaction summary streaming as the real assistant summary message instead of a synthetic default-open `Compaction` event wrapper.
- Keep the separate collapsed `Compacted - <summary preview>` archive row for compacted history.
- Hide pre-compaction rows and the raw compaction marker during the incomplete projection, while preserving the real summary row at top level.
- Normalize only the live summary row's inline activity text from `Waiting for final response` to `Thinking`.

## Assumptions And Unknowns
- Complete compaction behavior can keep the existing archive row plus separate `Compaction` event row unless focused tests prove a direct conflict.
- The summary message's normalized `IsSummaryMessage` metadata is the correct control-layer signal for the scoped inline text normalization.
- Runtime contracts do not change; this is a control projection/rendering adjustment over existing normalized messages and work-boundary facts.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `ai/compaction-streaming-summary-ui` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-streaming-summary-ui` |
| Keep real summary row for incomplete compaction | Complete | `OpenCodeControlViewModel.GetHiddenMessageIds` no longer hides `SummaryMessageId` for incomplete compaction boundaries |
| Skip synthetic live compaction event wrapper | Complete | `AddCompactionProjection` creates `OpenCodeCompactionEventMessagePart` only for complete boundaries |
| Preserve archive row | Complete | `CreateCompactionSummaryMessage(...)` still runs for incomplete and complete compaction projections |
| Scope inline text normalization | Complete | `OpenCodeMessageViewItem.IsSummaryMessage` flows from render state and `SyncInlineThinkingIndicator` maps live summary `Waiting for final response` to `Thinking` |
| Preserve blank summary suppression | Complete | Focused blank-summary control test keeps the real blank summary tail with no generic protocol notice |
| Add/update focused controls tests | Complete | In-progress projection, blank summary, refresh, and inline thinking placement/text tests updated |
| Update durable docs | Complete | `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `plans/README.md` updated |
| Validation | Complete | Focused controls tests, solution build, fast suite, and `Risk=ControlRichSurface` passed |
| Local task-branch commit | Complete | This plan is included in the local task-branch commit; final report records the hash |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Run focused controls tests for in-progress compaction projection, blank streaming summary suppression, refresh behavior, and inline thinking placement/text.
- Rerun every focused test that fails after fixing it.
- Run `dotnet build OpenCodeAvalonia.sln`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with the playbook timeout budget.

## Validation Results
- Initial focused controls run failed in `TranscriptProjectsInProgressCompactionAsCollapsedArchiveWithLiveSummaryMessage` because the test queried all named inline-text blocks whose own `IsVisible` remained true even under non-visible parent indicator cards. The assertion was narrowed to the visible indicator card's data context.
- `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptProjectsInProgressCompactionAsCollapsedArchiveWithLiveSummaryMessage|FullyQualifiedName~TranscriptProjectsInProgressBlankSummaryCompactionWithoutRawMarkerOrEmptyNotice|FullyQualifiedName~TranscriptInProgressCompactionRefreshesLiveSummaryMessageText|FullyQualifiedName~StreamingCompactionArchiveSupersedesOverlappingPriorWorkingProjection"` passed: 4 passed.
- `dotnet build "OpenCodeAvalonia.sln"` passed: 0 warnings, 0 errors.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed: Core 10, Runtime 93, SampleHost 15, Controls 145.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Risk=ControlRichSurface"` passed: Controls 5; other projects reported no matching tests.
