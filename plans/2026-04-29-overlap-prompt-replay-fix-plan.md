# Overlap Prompt Replay Fix Plan

Date: 2026-04-29

## Problem

If a prompt reaches tool activity but never receives a terminal assistant response, the runtime can settle back to `Ready` once tools are completed and `/session/status` reports idle. A later prompt can then be accepted without the operator pressing Stop. That overlap can make route-backed work-boundary projection trust stale or cross-turn `/turns` facts, causing old `Working` rows to repeat under the previous prompt while the new prompt runs in the background.

## Scope

- Keep the fix in normalized runtime/control seams, not sample-specific code.
- Prevent prompt submission when the latest visible user turn only has non-terminal assistant/tool activity after it.
- Harden `/turns` parsing so a final output after an intervening user prompt must belong to the same prompt chain before projection is enabled.
- Add focused runtime tests for the stuck-tool/no-final case and cross-turn final-output rejection.
- Update control contract docs with the overlap guard and final-output validation rule.
- Validate and commit locally on the task branch.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect submit/state/projection paths | Complete | Reviewed control submission rules, runtime submit, status polling, tool extraction, `/turns` parsing, and existing boundary tests. |
| Plan and blocker ledger | Complete | This plan records scope, done criteria, and clear manual blocker ledger. |
| Runtime busy-state guard | Complete | `OpenCodeRuntimeSession` now keeps latest non-terminal user turns in `Running` and rejects direct submit when not ready. |
| `/turns` final-output validation | Complete | Complete boundaries now reject final outputs whose parent chain crosses an intervening user prompt. |
| Regression coverage | Complete | Added targeted runtime tests for stuck tool turn and bad cross-turn final output. |
| Durable docs | Complete | Updated `docs/reference/control-contract.md`. |
| Validation | Complete | Targeted regressions and fast solution suite passed; one full-suite run exposed intermittent existing tests that passed on exact rerun and subsequent full rerun. |
| Commit handoff | Complete | Final diff reviewed; task state is ready for local task-branch commit. |

## Validation

- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt|FullyQualifiedName~RuntimeRejectsWorkBoundaryFinalOutputAfterInterveningUserPrompt"` passed.
- First `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` run failed in `ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability` and `StartupOverlayUsesPolishedNonProgressBarSpinner`; exact reruns for both failed tests passed.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "Speed!=Slow"` passed.
- Final `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
