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
| Repeated compactions | Complete | This agent | Controls tests | Multiple valid compactions still produce multiple archive rows and single-open expansion still works | `FullyQualifiedName~Compaction` passed | None | Each archive owns its nested summary/prompt; root keeps separate archive rows only | None | None | Not needed |
| Preserved behavior | Complete | This agent | Controls tests | Continue hidden, replay preferred, fallback diagnosed, invalid facts raw, final output visible, compaction-vs-working priority preserved | `FullyQualifiedName~Compaction` passed | None | Existing and updated assertions pass | None | None | Not needed |
| Docs | Complete | This agent | `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, `plans/README.md`, recent compaction plans | Current docs say summary and replay/fallback prompt are nested inside archive detail, not root rows | Diff review | None | Docs align with implementation | None | None | Not needed |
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
