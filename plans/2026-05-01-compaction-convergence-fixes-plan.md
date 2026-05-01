# Compaction Convergence Fixes Plan

Date: 2026-05-01

## Scope

Fix two compaction convergence defects without upstream OpenCode source or sidecar changes:

- Expanded following compaction archives must not duplicate raw replay/fallback prompt source rows that are already represented by carried semantic prompt projection rows.
- Runtime live/provisional compaction boundaries must merge with existing compaction boundaries so a second live compaction appears before final `/turns` convergence.

## Assumptions And Unknowns

- The existing `/turns` route and custom sidecar contract remain unchanged.
- Runtime tests using the fake server are sufficient for this runtime-side convergence correction because no new upstream route or sidecar behavior is introduced.
- Control projection should filter by represented message ids only, not by same visible text, so unrelated same-text user prompts remain renderable.

## Done Ledger

| Item | Status | Evidence | Done when |
| --- | --- | --- | --- |
| Control prompt projection represented-id model | Complete | `OpenCodeControlViewModel` now carries `CompactionPromptProjection` with represented ids | Semantic prompt projection carries projected row plus raw ids represented by replay/source/fallback. |
| Control archive detail filtering | Complete | Focused controls compaction tests passed | Expanded following archive removes raw rows represented by carried/latest prompt projection while preserving fallback diagnostics. |
| Runtime provisional boundary merge | Complete | Focused runtime compaction tests passed | Live refresh overlays summaries and adds unrepresented provisional compactions without replacing prior boundaries. |
| Runtime stale/invalid `/turns` handling | Complete | Focused runtime invalid-facts test passed | Prior consistent compaction boundaries are preserved only when a current provisional compaction candidate exists; otherwise invalid/no-candidate remains fail-closed. |
| Focused tests | Complete | Runtime 7 passed; Controls 18 passed | New/updated control and runtime tests cover requested duplicate and second-live-compaction cases. |
| Durable docs | Complete | Docs and recent plan notes updated | `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `plans/README.md`, and relevant recent compaction plans reflect the narrowed current truth. |
| Validation | Complete | Requested validation commands passed | Requested focused tests, build, fast suite, and transcript risk groups run or blockers are recorded. |
| Local commit/handoff | Complete | This plan is included in the local task-branch handoff commit; final response records the commit hash | Changes are committed locally on the task branch and not pushed. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CompactionBoundary|FullyQualifiedName~Compaction"`
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`

## Validation Log

- Initial parallel focused test attempt hit a transient Windows compiler file lock on `OpenCodeAvalonia.Core.dll`; `dotnet build-server shutdown` was run and focused validation was retried sequentially.
- Passed after compile fix: `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CompactionBoundary|FullyQualifiedName~Compaction"` (7 passed)
- Passed after expected assertion/capability updates: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` (18 passed)
- Passed: `dotnet build OpenCodeAvalonia.sln` (0 warnings, 0 errors)
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` (Core 10, Runtime 95, SampleHost 15, Controls 151 passed)
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` (Controls 4 passed; other assemblies had no matching tests)
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` (Controls 13 passed; other assemblies had no matching tests)

## Notes

- No upstream OpenCode source, submodule gitlink, or sidecar artifact change is expected.
