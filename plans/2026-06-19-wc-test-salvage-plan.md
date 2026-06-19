# WC Test Branch Salvage Plan

## Scope

Salvage still-meaningful test-only coverage from the historical `ai/wc-control-repro`, `ai/wc-parser-repro`, and `ai/wc-refresh-repro` branches into the assigned `ai/wc-test-salvage` task worktree on current `origin/dev`.

## Constraints

- Work only in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wc-test-salvage`.
- Do not edit the protected root.
- Do not create another worktree.
- Do not commit, push, merge, or clean up old worktrees/branches.
- Prefer test/plan-only changes; stop and report if a non-tiny product bug blocks the tests.

## Done Ledger

- [x] Read current repo instructions and loaded `worktree-flow` before write work.
- [x] Verified assigned worktree path, branch, and clean starting status.
- [x] Inspected historical commits `f226175`, `f1d855c`, and `a934715` read-only.
- [x] Port still-meaningful parser edge tests into current runtime tests.
- [x] Rewrite the refresh repro as a positive current-behavior regression.
- [x] Port or reconcile still-meaningful control projection coverage.
- [x] Run focused Runtime and Controls validation.
- [x] Record final validation status and remaining blockers.

## Validation Ledger

| Status | Command | Notes |
| --- | --- | --- |
| failed | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~FirstCompletedPromptSubmitRefreshFetchesWorkBoundaryWithoutIdleEvent|FullyQualifiedName~RuntimeAcceptsAuthoritativeTurnsWhenImplicitFinalOutputIsPresent|FullyQualifiedName~RuntimeRejectsAuthoritativeTurnsWhenFinalOutputHasUnknownFinishReason|FullyQualifiedName~RuntimeRejectsAuthoritativeTurnsWhenCompleteTurnReferencesMissingIds|FullyQualifiedName~RuntimeRejectsAuthoritativeTurnsWhenFinalOutputParentChainDoesNotReachPrompt" -m:1` | Initial refresh rewrite still asserted the stale submit-only gap shape and timed out. |
| failed | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~FirstCompletedPromptSubmitRefreshFetchesWorkBoundaryWithoutIdleEvent" -m:1` | Submit-only/no-follow-up assertion timed out; rewritten to current positive non-idle session-refresh reconciliation. |
| passed | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~FirstCompletedPromptSubmitRefreshFetchesWorkBoundaryWithoutIdleEvent" -m:1` | Passed before final rename to `FirstCompletedPromptWithoutIdleEventFetchesWorkBoundaryOnNextSessionRefresh`. |
| passed | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptActiveToolActivityStaysSuppressedWhenToolIsHiddenByWorkBoundary|FullyQualifiedName~ToolActivityNarrowSyncUpdatesTaskReplacementNestedInWorkingRow" -m:1` | Focused controls projection coverage passed. |
| passed | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~FirstCompletedPromptWithoutIdleEventFetchesWorkBoundaryOnNextSessionRefresh|FullyQualifiedName~RuntimeAcceptsAuthoritativeTurnsWhenImplicitFinalOutputIsPresent|FullyQualifiedName~RuntimeRejectsAuthoritativeTurnsWhenFinalOutputHasUnknownFinishReason|FullyQualifiedName~RuntimeRejectsAuthoritativeTurnsWhenCompleteTurnReferencesMissingIds|FullyQualifiedName~RuntimeRejectsAuthoritativeTurnsWhenFinalOutputParentChainDoesNotReachPrompt" -m:1` | Coordinator validation: focused runtime salvage tests passed, 7 passed. |
| passed | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptActiveToolActivityStaysSuppressedWhenToolIsHiddenByWorkBoundary|FullyQualifiedName~ToolActivityNarrowSyncUpdatesTaskReplacementNestedInWorkingRow" -m:1` | Coordinator validation: focused controls salvage tests passed, 2 passed. |
| passed | `git diff --check` | Coordinator validation: no whitespace errors. |
| failed | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | Coordinator validation: one unrelated Runtime test failed, `OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch`; other projects continued/passed. Exact failure was not in the salvaged tests. |
| passed | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch" -m:1` | Coordinator validation: exact rerun of the unrelated fast-suite failure passed, 1 passed. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual UI/app launch validation | Not applicable | This is automated test salvage only; no GUI/app launch is authorized or planned. |
| Product-code changes | None | Salvage remained test/plan-only. |
| Fast-suite initial failure | Resolved/out of scope | Initial `Speed!=Slow` suite run failed in unrelated `OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch`; exact rerun passed, so the failure is classified as transient/out-of-scope for the salvaged tests. |
| Commit/push/cleanup | Coordinator-owned | Commit and requested old WC worktree/branch cleanup are handled by the coordinator after validation. |
