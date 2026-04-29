# Working Duplicate No Final Fix Plan

Date: 2026-04-29

## Problem

Live/manual QA still shows expanded `Working` duplicating the same tool-use assistant content as a top-level row, with no visible final answer. The screenshot shape indicates a complete work boundary is being accepted even though the advertised final output is a tool-use preamble rather than a terminal answer.

## Scope

- Reproduce a route-backed `/turns` fact where final output points to an assistant preamble that is not a real final answer.
- Fail closed for that boundary instead of projecting `Working` plus a duplicate preamble as final output.
- Preserve existing valid final-output collapse behavior.
- Update docs and plan with the corrected terminal-final guard.

## Assumptions And Unknowns

- Assumption: upstream can omit a finish reason on assistant preamble messages before tool execution, so `text with no tool parts` is not always terminal when later tool messages exist in the same turn.
- Assumption: fail-closed raw rendering is preferable to collapsing around a bogus final output.
- Unknown: whether the custom sidecar route should also be corrected upstream later; this work protects the reusable control/runtime from consuming malformed boundary facts.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree from `origin/dev` | Complete | `ai/fix-working-duplicate-no-final` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fix-working-duplicate-no-final` |
| Reproduce duplicate/no-final boundary acceptance | Complete | `RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble` failed before the fix |
| Implement minimal runtime/control fix | Complete | Runtime and control projection reject implicit duplicate-preamble final output facts; runtime readiness ignores duplicate implicit preambles |
| Update durable docs/plan | Complete | `docs/reference/control-contract.md` and this plan |
| Validate targeted tests and fast suite | Complete | Targeted runtime/control tests, solution build, and fast suite passed |
| Commit local task branch | Pending | Commit hash pending |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Add a runtime regression for a `/turns` final output that points to an assistant tool preamble before/with later tool work.
- Run the new runtime regression and nearby work-boundary tests.
- Run `dotnet build "OpenCodeAvalonia.sln"`.
- Run `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`.

## Validation Results

- Passed: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble|FullyQualifiedName~RuntimeRejectsWorkBoundaryFinalOutputThatIsStillCallingTools|FullyQualifiedName~RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt|FullyQualifiedName~RuntimeRejectsWorkBoundaryFinalOutputAfterInterveningUserPrompt"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptDoesNotProjectWorkingRowWhenFinalOutputDuplicatesToolPreamble|FullyQualifiedName~TranscriptWorkingRowUsesFilteredHiddenIdsAndKeepsFinalOutOfDetail|FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|FullyQualifiedName~TranscriptSuppressesDuplicateWorkingProjectionForOverlappingHiddenMessages"`
- Passed: `dotnet build "OpenCodeAvalonia.sln"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`
