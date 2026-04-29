# Working Duplicate Final Output Fix Plan

Date: 2026-04-29

## Problem

The live transcript can show duplicate `Working` blocks and no final assistant answer after tool use. The first two fixes improved synthetic row identity and overlapping prompt submission, but the current runtime still accepts a `/turns.finalOutputMessageID` that points to any later assistant message. If that id points to a pre-tool assistant planning message or other non-terminal assistant message, the control can project the tool span as complete without a real final answer. The control also creates expanded working detail from raw `IntermediateMessageIds` rather than the already-filtered hidden ids, and it does not reject overlapping projection items that hide the same messages.

## Scope

- Harden runtime `/turns` parsing so complete work boundaries require a terminal assistant final output, not just any assistant message.
- Harden control projection to build `Working` detail from filtered hidden ids and fail closed for overlapping duplicate hidden spans.
- Add regression coverage for non-terminal final output and duplicate hidden-span projection.
- Update docs to record the final-output and overlap invariants.
- Validate targeted tests and fast suite, then commit locally.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect runtime/control route-backed projection | Complete | Reviewed upstream `/turns`, runtime parse validation, and control projection filtering. |
| Plan and blocker ledger | Complete | This plan records scope, done criteria, and clear manual blocker ledger. |
| Runtime terminal-final validation | Complete | `/turns` complete boundaries now require a terminal assistant answer, rejecting `tool-calls` final ids. |
| Control duplicate projection hardening | Complete | `Working` detail uses filtered hidden ids and overlapping hidden-span projections are suppressed. |
| Regression coverage | Complete | Added runtime/control tests for malformed final output, final-in-hidden filtering, and duplicate hidden spans. |
| Durable docs | Complete | Updated `docs/reference/control-contract.md`. |
| Validation | Complete | Targeted runtime/control tests and fast solution suite passed. |
| Commit handoff | Complete | Final diff reviewed; task state is ready for local task-branch commit. |

## Validation

- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RuntimeRejectsWorkBoundaryFinalOutputThatIsStillCallingTools"` passed.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptWorkingRowUsesFilteredHiddenIdsAndKeepsFinalOutOfDetail|FullyQualifiedName~TranscriptSuppressesDuplicateWorkingProjectionForOverlappingHiddenMessages"` passed.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
