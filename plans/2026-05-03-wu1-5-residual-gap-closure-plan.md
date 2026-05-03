# WU1-5 Residual Gap Closure Plan

Date: 2026-05-03

## Scope

Close only the residual final xhigh WU1-5 gap-check findings after merging dependency commit `3fa9ab986e6d32b12d973d18f467b763f59d26b2` from `ai/wu1-5-final-gap-closure`.

In scope:

- start the no-active-session catalog-only managed `/global/event` subscription after any successful route-backed catalog proof from `ListSessionsAsync`, `GetSessionAsync`, or direct `ListChildSessionsAsync`;
- preserve active-session subscription precedence and avoid duplicate invalidations;
- narrow low historical-plan wildcard sidecar wording so old plans do not read as current support for arbitrary `1.14.24-avalonia.*` sidecars.

Out of scope:

- dynamic sidecar negotiation;
- `/global/capabilities`;
- cross-workspace sharing;
- experimental restore routes;
- unrelated runtime, composer, sidecar, restore, or sample features.

## Assumptions And Unknowns

- Dependency integration was conflict-free and authorized by the user.
- Catalog-only invalidation remains limited to the managed built-in shared-sidecar path with an internal global event hub; advanced external-server paths continue to use explicit catalog route calls without a managed catalog subscription.
- Direct child listing proves catalog support only after the route succeeds. Missing child routes still fail closed for direct `ListChildSessionsAsync`.
- Runtime sidecar risk validation should use the app-local repo-selected sidecar if the serial solution build produces it in this task worktree.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dependency branch integrated | Complete | `git merge --no-ff 3fa9ab986e6d32b12d973d18f467b763f59d26b2` completed without conflicts in task worktree `OpenCodeAvalonia-wu1-5-residual-gap-closure`. |
| `GetSessionAsync` starts catalog-only invalidation after first no-active proof | Complete | `GetSessionAsync` now starts the catalog-only global subscription after marking catalog support; targeted test `GetSessionWithoutActiveSessionStartsGlobalInvalidationSubscription` passed. |
| Direct `ListChildSessionsAsync` starts catalog-only invalidation after first no-active proof | Complete | Successful child-route reads now start the catalog-only global subscription after marking catalog/child support; targeted test `DirectChildListWithoutActiveSessionStartsGlobalInvalidationSubscription` passed. |
| `ListSessionsAsync` behavior remains covered | Complete | Existing coverage was retained as `ListSessionsWithoutActiveSessionStartsGlobalInvalidationSubscription` and passed. |
| Active-session precedence and duplicate avoidance preserved | Complete | Targeted validation included `GlobalSessionEventsInvalidateWorkspaceCatalogWithoutReplayCursorClaim` and `StartNewConversationClearsActiveSessionWithoutRestartingSharedSidecar`; both passed. |
| Historical wildcard sidecar wording narrowed | Complete | Four old plan lines with literal wildcard custom-family wording were narrowed or cautioned without broad historical rewrites; `plans/README.md` routes to this residual closure. |
| Validation run | Complete | Targeted catalog tests, serial solution build, fast suite, `Risk=RuntimePolling`, `Risk=RuntimeSidecar`, and `git diff --check` passed. |
| Local task-branch handoff | Complete | This implementation, docs, plan, and validation evidence are ready for the required local task-branch commit; final response records the exact tip hash. |

## Final Verification Docs-Only Follow-Up

- Dependency commit `31c649b444618dfc21fdc6b28f57e5f4e2b4039c` from `ai/wu1-5-residual-gap-closure` was merged into task branch `ai/docs-residual-shared-topology` without conflicts.
- Corrected the three final-verification shared-leasing/event-fanout stale references in the target docs so they state WU1-5 current truth: same-workspace shared leasing and manager-owned `/global/event` fanout are implemented for the managed built-in path, while cross-workspace sharing and later safety/tool/composer/release validation remain pending where applicable.
- This follow-up is docs-only; build and test commands are not required because no command or code files were edited.
- Validation evidence for this follow-up: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only; markdown conflict-marker search returned no files; requested stale-phrase search returned no files.
- Manual blocker/bypass ledger remains clear.

## Historical Plan Supersession Docs-Only Follow-Up

- Dependency commit `776b45afe448c4c221216c05adcc30cc4a4c2289` from `ai/docs-residual-shared-topology` was merged into task branch `ai/docs-residual-plan-supersession` without conflicts.
- Added current-status supersession notes to `plans/2026-05-03-shared-sidecar-topology-lock-plan.md` and `plans/2026-05-03-desktop-parity-seams-capture-plan.md` so both remain historical execution records while pointing to later WU1-5 same-workspace shared leasing and manager-owned `/global/event` implementation truth.
- Narrowed the original docs-only/shared-target wording in those two current-routed historical plans without claiming cross-workspace sharing, public manager APIs, broader shared-topology safety/tool/snapshot/provider/composer support, or release closeout.
- This follow-up is docs-only; build and test commands are not required because no code or command files were edited.
- Validation evidence for this follow-up: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only; Markdown conflict-marker search returned no files; requested stale-wording searches returned no files in the two target historical plans.
- Manual blocker/bypass ledger remains clear.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Evidence

- Initial focused catalog test attempt: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ListSessionsWithoutActiveSessionStartsGlobalInvalidationSubscription|GetSessionWithoutActiveSessionStartsGlobalInvalidationSubscription|DirectChildListWithoutActiveSessionStartsGlobalInvalidationSubscription|StartNewConversationClearsActiveSessionWithoutRestartingSharedSidecar|GlobalSessionEventsInvalidateWorkspaceCatalogWithoutReplayCursorClaim" -m:1` failed because `GetSessionWithoutActiveSessionStartsGlobalInvalidationSubscription` enumerated a non-thread-safe `List<T>` while the event callback appended to it. This was a test collector bug; the catalog invalidation collectors were changed to `ConcurrentQueue<T>`.
- Focused catalog invalidation tests rerun: same command passed, 5 passed, 0 failed.
- Whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors; it refreshed the app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 156, Controls 170, DebugHost 20; 361 total passed, 0 failed.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Runtime sidecar risk group: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wu1-5-residual-gap-closure\samples\OpenCodeAvalonia.DebugHost\bin\Debug\net8.0\runtimes\win-x64\native` and `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 14 passed, 0 failed; other projects reported no matching tests.

## Completion Audit

- Manual blocker/bypass ledger: clear.
- Clean completion is allowed only after the local task-branch commit succeeds and final status confirms the exact branch, worktree, and commit hash.
