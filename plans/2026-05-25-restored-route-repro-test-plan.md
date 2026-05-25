# Restored Route Repro Test Plan

Date: 2026-05-25  
Status: narrow runtime fail-closed fix implemented; validation passed; ready for local task-branch handoff commit.
Task branch: `ai/restored-route-repro-test`  
Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-restored-route-repro-test`

## Scope

Add one automated runtime test for restored `ExistingSessionId` startup where `/session/{id}` and `/session/{id}/message` succeed with prior conversation content, while optional `/session/{id}/turns` returns HTTP 500.

Implement the narrow runtime fix so non-cancellation HTTP/transport failures from the optional authoritative work-boundary `/turns` route fail closed without masking required attach/session-info or transcript `/message` failures. Do not change SampleHost UI or shell persistence.

## Done Ledger

- [x] Read `AGENTS.md` in full from the protected root.
- [x] Loaded and followed the `worktree-flow` skill for assigned worktree handling.
- [x] Verified assigned worktree path, branch, and clean starting status.
- [x] Located existing runtime session tests and fake-server route helpers.
- [x] Add the focused restored-session reproducer test.
- [x] Add only minimal fake-server support for returning HTTP 500 from the turns route, if required.
- [x] Run the narrowest targeted test command for the new test.
- [x] Inspect final git status and diff before reporting.
- [x] Implemented the narrow runtime fix in `FetchAuthoritativeWorkBoundaryDocumentAsync` to record a turns diagnostic and return `Unknown` route state for non-cancellation HTTP/transport failures.
- [x] Preserved the focused repro test from commit `d71462d` without replacing it or weakening transcript/message restore assertions.
- [x] Ran targeted validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RestoredExistingSessionStartupSurvivesTurnsRouteServerError|FullyQualifiedName~RuntimeMapsAuthoritativeTurnsRouteWhenPresent|FullyQualifiedName~RuntimeFailsClosedWhenTurnsRouteIsUnsupported|FullyQualifiedName~RuntimeFailsClosedWhenTurnsRouteReturnsInvalidJson"` passed with 4/4 tests.
- [x] Ran targeted regression validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimeFailsClosedForUnrelatedUserMessagesInTurnFacts|FullyQualifiedName~RuntimeRecoversAuthoritativeTurnsAfterTransientInvalidFacts"` passed with 2/2 tests.
- [x] Ran fast validation once: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed due to timeout in `StaleRefreshDoesNotIntroduceAbsentItemsRemovedByLiveEvents`; exact failed-test rerun passed.
- [x] Ran aggregate fast validation rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with 766 passed, 0 failed, 0 skipped.
- [x] Ran `git diff --check`; passed.
- [x] Reviewed handoff scope for unrelated changes, secrets, build artifacts, unresolved conflicts, and stale validation ledger before local task-branch commit.

## Manual Blocker And Bypass Ledger

- No manual blockers identified at plan creation.
- Live sidecar/provider proof is intentionally out of scope; this task uses the existing runtime fake server as a focused reproducer.
- Production/runtime/sample fixes were originally out of scope for the repro commit; the follow-up implementation scope is limited to the runtime optional `/turns` fail-closed behavior.
- The original targeted validation failure was reproduced by the committed test because the restored session surfaced `LastError = "OpenCode request failed with status 500: turns transient failure"` for the optional turns route.
- No manual blockers identified for the narrow runtime fix; push, merge, and cleanup are intentionally out of scope for this handoff.
