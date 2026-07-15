# Fork At End Runtime Action Fix Plan

Date: 2026-06-23
Branch/worktree: `ai/fork-at-end` at `/home/operator/source/repos/worktrees/fork-at-end`

## Scope

Fix built-in runtime `/fork`/session-level fork so no-source fork happens at the current live tail, while explicit selected-message/context fork continues to fork at the selected prompt boundary. Preserve undo behavior.

## Done Ledger

- [x] Created exclusive dynamic task worktree from fetched `origin/dev` on branch `ai/fork-at-end`.
- [x] Inspected current runtime fork/undo handling, focused runtime tests, control slash/context tests, and control contract docs.
- [x] Changed fork request construction so explicit `SourceMessageId` posts `messageID`, no-source live-tail fork posts no body, and no-source fork with an active revert boundary posts that boundary.
- [x] Left undo source fallback behavior unchanged.
- [x] Updated focused runtime tests for no-source live-tail fork, active-revert no-source fork, and explicit source fork expectations.
- [x] Updated control slash fork coverage to assert no source message id is forwarded.
- [x] Updated `docs/reference/control-contract.md` to document session-level versus selected-message fork behavior.
- [x] Ran targeted validation plus full fast-suite rerun and recorded results.
- [x] Review lane accepted the implementation: no-source live-tail fork validates a visible live user message then posts no request body/messageID; explicit/contextual fork posts the selected `messageID`; active-revert no-source fork posts `_revertMessageId`; undo fallback remains unchanged; docs/tests align.
- [x] Final handoff lane inspected status, diff, staged diff, unresolved-conflict list, and recent log before local task-branch commit; no user instruction blocks the required handoff commit.
- [x] Merged protected-root local `dev` at `0ac6441` into `ai/fork-at-end` as merge commit `95f2d3a`; the merge completed without conflicts.
- [x] Revalidated the fork behavior and full fast suite on the merged tree.

## Validation

- passed — `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimeFork" -m:1` (5 passed).
- passed — `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~RuntimeForkSlashCommandFeedsHostOwnedNavigationPath|FullyQualifiedName~DirectRuntimeActionInvocationForwardsSourceMessageContext|FullyQualifiedName~TranscriptMessageContextMenuCopiesAndInvokesSourceAwareActionsOnlyWhenAdvertised" -m:1` (3 passed).
- failed then passed after merge — first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed once in `ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions` (expected one request, observed two); exact rerun passed 1/1.
- passed after merge — full fast-suite rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (2038 passed, 4 skipped, 0 failed).
- passed — `git diff --check`.
- passed — changed-file conflict-marker scan.

## Manual Blocker And Bypass Ledger

- Manual GUI/app smoke: not run; out of scope and not authorized for this lane.
- Protected-root local `dev` merge: completed and validated on the task branch.
- Push/cleanup: not run; not requested.
- Runtime live sidecar proof: not run; current scoped proof is focused runtime/control automated coverage against existing test server, not a sidecar artifact validation lane.
