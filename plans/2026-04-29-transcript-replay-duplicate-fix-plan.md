# Transcript Replay Duplicate Fix Plan

Date: 2026-04-29

## Problem

Live sample-host transcript sessions can visually repeat an older expanded `Working` span after a later prompt even though the runtime continues processing new work. The likely failure mode is synthetic work-boundary projection identity reuse: collapsed `Working` and compaction rows currently key only from `OpenCodeTranscriptWorkBoundary.WorkId`, so non-unique or reused upstream turn ids can make the control reuse stale row view/cache/expansion state for a different prompt.

## Scope

- Keep the fix inside the reusable control projection layer unless runtime parsing proves it must change.
- Preserve route-backed work-boundary behavior, dense transcript layout, and expansion persistence for genuinely stable rows.
- Add a regression test for multiple completed boundaries with reused work ids rendering distinct prompt/tool/final content.
- Update durable docs for the synthetic-row identity invariant.
- Validate with targeted control tests and a build/test slice appropriate to touched code.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect current projection/runtime mapping | Complete | Reviewed `OpenCodeControlViewModel` projection, runtime `/turns` mapping, and existing control/runtime tests. |
| Plan and blocker ledger | Complete | This plan records scope, done criteria, and clear manual blocker ledger. |
| Synthetic row identity fix | Complete | `OpenCodeControlViewModel` now keys synthetic working/compaction/original-prompt rows from work id plus start/final ids. |
| Regression coverage | Complete | `TranscriptKeepsWorkingRowsDistinctWhenRuntimeReusesWorkIds` covers reused work ids across distinct turns. |
| Durable docs | Complete | `docs/reference/control-contract.md` records the synthetic-row identity invariant. |
| Validation | Complete | Focused regression and fast solution suite passed. |
| Commit handoff | Complete | This task state is ready for local task-branch commit handoff after validation. |

## Validation

- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptKeepsWorkingRowsDistinctWhenRuntimeReusesWorkIds"` passed.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
