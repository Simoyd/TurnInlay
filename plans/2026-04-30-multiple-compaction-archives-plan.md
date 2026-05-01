# Multiple Compaction Archives Plan

## Scope
- Fix deterministic compaction projection so multiple separate valid route-backed compaction-bearing work boundaries can produce separate top-level expandable `Compacted - <summary preview>` archive rows.
- Preserve single-open archive expansion: opening one `Compacted` row closes any other expanded `Compacted` row without removing either row.
- Preserve compaction priority over overlapping earlier `Working` projections while allowing compaction-vs-compaction hidden-id overlap/nesting.
- Preserve replay/summary/fallback projection behavior, final-output visibility, raw marker/replay/continue suppression, and fail-closed raw transcript behavior for invalid facts.

## Assumptions And Unknowns
- No upstream OpenCode source or sidecar changes are expected; this is a control projection, tests, and docs correction over existing normalized `/turns` facts.
- Compaction marker message ids are unique anchors for valid route-backed compaction projections. If tests expose legitimate same-anchor compactions, projection grouping must become anchor-to-list; otherwise the existing anchor dictionary can remain.
- Existing expansion policy already centralizes single-open behavior for `OpenCodeCompactionSummaryViewItem`; the fix should not persist archive expansion state.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Dedicated task worktree from `origin/dev` | Complete | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-multiple-compaction-archives` on `ai/multiple-compaction-archives` |
| Inspect current compaction projection, tests, and docs | Complete | Reviewed `OpenCodeControlViewModel.cs`, compaction tests, `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `plans/README.md`, and recent compaction projection plan |
| Implement projection-aware compaction de-dupe and marker anchoring | Complete | `OpenCodeControlViewModel.cs` now de-duplicates compactions by projection identity, anchors compactions at their own marker message id, selects all valid compactions before non-compaction `Working`, and applies compaction hidden ids before `Working` selection |
| Add repeated route-backed compaction archive projection test | Complete | Added `TranscriptProjectsRepeatedRouteBackedCompactionsAsSeparateArchiveRows` in `OpenCodeControlTests.cs` |
| Preserve existing compaction-vs-working and invalid-facts guards | Complete | Exact guard tests and full compaction filter passed |
| Update durable docs and supersession routing | Complete | Updated `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `plans/README.md`, and `plans/2026-04-30-compaction-replay-summary-projection-plan.md` |
| Run required validation | Complete | See validation results |
| Commit local task branch without push | Complete | Local task-branch commit to be created by `scripts/agent-commit-task.ps1`; final handoff records the hash |

## Validation Plan
- Focused repeated-compaction, compaction-vs-working, and fail-closed tests by exact `FullyQualifiedName` filter.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`
- If transient Windows build locks occur, run `dotnet build-server shutdown` and retry.

## Validation Results
- Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsRepeatedRouteBackedCompactionsAsSeparateArchiveRows"` with 1 passed; restore repeated existing `NU1900` vulnerability-data warnings for `https://www.myget.org/F/discord-net/api/v3/index.json`.
- Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~StreamingCompactionArchiveSupersedesOverlappingPriorWorkingProjection|FullyQualifiedName~TranscriptPreservesRawCompactionContentWhenCompactionCollapseFactsAreInconsistent"` with 2 passed; same `NU1900` warnings.
- Passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` with 17 passed; same `NU1900` warnings.
- Passed: `dotnet build OpenCodeAvalonia.sln` with 0 errors and 20 `NU1900` warnings from the same MyGet vulnerability-data source; the Debug sample-host sidecar ensure step refreshed ignored dev sidecar artifacts under the task worktree.
- Initial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` hit a transient Windows file lock on `src\OpenCodeAvalonia.Controls\obj\Debug\net8.0\OpenCodeAvalonia.Controls.dll` while Core, Runtime, and Controls test assemblies otherwise reported passing results; `dotnet build-server shutdown` completed successfully.
- Passed on retry: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with Core 10, Runtime 93, SampleHost 15, and Controls 149 tests passed; same `NU1900` warnings.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` with Controls 13 tests passed; other projects had no matching tests and restore repeated the same `NU1900` warnings.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
