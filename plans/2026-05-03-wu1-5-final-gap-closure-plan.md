# WU1-5 Final Gap Closure Plan

Date: 2026-05-03

## Scope

Close only the remaining Work Unit 1-5 gap bundle after integrating dependency branch `ai/live-session-catalog-proof` at commit `c9d0084d7d96edac138329df80b40d938f434782`.

In scope:

- prevent imported snapshot preferred model, preferred variant, restored capability model rows, and restored message metadata from becoming executable current model/variant when current provider bootstrap has zero `AvailableModels`;
- start a catalog-only managed `/global/event` subscription after the first successful route-backed catalog read even when there is no active session, suspend it when an active-session subscription starts, and re-enable it after `/new` when catalog support is already proven;
- make direct `ListChildSessionsAsync(id)` fail closed when `/session/{id}/children` is missing/404 while active transcript refresh remains resilient and keeps transcript-discovered child references;
- remove stale future/incomplete wording around implemented shared leasing, global event fanout, catalog/children behavior, and wildcard sidecar identity wording.

Out of scope:

- dynamic sidecar negotiation;
- `/global/capabilities`;
- cross-workspace sharing;
- experimental restore routes;
- unrelated session, catalog, composer, provider, or sidecar features.

## Assumptions And Unknowns

- The dependency merge was mechanical and conflict-free.
- The no-active catalog invalidation path is supported only for the managed built-in shared-sidecar path with an internal `OpenCodeGlobalEventHub`; advanced external `ServerEndpoint` paths continue to discover catalog data on explicit route calls without a managed global-event hub.
- Missing `/session/{id}/children` is treated as a separate child-listing unsupported state and must not downgrade broader `GET /session` or `GET /session/{id}` catalog support.
- Runtime sidecar live proof should use the app-local repo-selected dev sidecar if the build can produce it in the task worktree.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dependency branch integrated | Complete | `git merge --no-ff c9d0084d7d96edac138329df80b40d938f434782` completed without conflicts in task worktree `OpenCodeAvalonia-wu1-5-final-gap-closure`. |
| Stale imported model/variant cannot execute when current bootstrap has zero models | Complete | `OpenCodeRuntimeSession` now clears current/preferred model projection when current `AvailableModels` is empty and prompt/context/command/shell/action fallback selection uses only current executable models. |
| Snapshot stale-model regression test | Complete | `ImportedSnapshotPreferredModelIsNotExecutableWhenCurrentBootstrapHasNoModels` asserts prompt body omits stale `model` and `variant`. |
| No-active catalog invalidation subscription | Complete | `ListSessionsAsync` starts a catalog-only managed global-event subscription after route support is proven; active-session startup disposes the catalog-only subscription; `/new` re-enables it when support is known. |
| No-active catalog invalidation test | Complete | `CatalogReadWithoutActiveSessionStartsGlobalInvalidationSubscription` proves route-backed catalog read without an active session opens `/global/event` and receives same-directory invalidation. |
| `/new` catalog re-enable and duplicate avoidance test | Complete | `StartNewConversationClearsActiveSessionWithoutRestartingSharedSidecar` now proves one invalidation before `/new` and one after `/new`, without duplicate delivery. |
| Child route missing fail-closed direct call | Complete | `ListChildSessionsAsync` throws `NotSupportedException` for missing/unsupported `/children` while refresh uses a resilient empty route result. |
| Child route 404 regression test | Complete | `DirectChildSessionListingFailsClosedWhenChildrenRouteIsMissingButCatalogRemainsSupported` proves direct child listing fails closed while list/get catalog support and transcript-discovered child refs remain. |
| Docs updated | Complete | Updated `AGENTS.md`, current-state, control contract, compatibility, desktop parity seams, desktop seam decision, shared topology and sidecar decisions, docs-maintenance sidecar wording, plan index, and first-release parity plan. |
| Validation run | Complete | Focused gap tests, runtime session regression, solution build, fast suite, `Risk=RuntimePolling`, and `Risk=RuntimeSidecar` all passed after rerunning the sidecar suite with an absolute app-local sidecar path. |
| Local task-branch handoff | Complete | This implementation, docs, plan, and validation evidence are committed on the local task branch; final response records the exact tip hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Evidence

- Focused gap regression tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ImportedSnapshotPreferredModelIsNotExecutableWhenCurrentBootstrapHasNoModels|CatalogReadWithoutActiveSessionStartsGlobalInvalidationSubscription|DirectChildSessionListingFailsClosedWhenChildrenRouteIsMissingButCatalogRemainsSupported|StartNewConversationClearsActiveSessionWithoutRestartingSharedSidecar"` passed: 4 passed, 0 failed.
- Runtime session regression: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` passed: 150 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors; it produced/refreshed the app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 154, Controls 170, DebugHost 20; 359 total passed, 0 failed.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Initial live sidecar risk group attempt failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was set to a relative path and smoke tests resolved it from the test bin directory. This was an environment selection error, not a product-code failure.
- Live sidecar risk group rerun: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wu1-5-final-gap-closure\samples\OpenCodeAvalonia.DebugHost\bin\Debug\net8.0\runtimes\win-x64\native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 14 passed, 0 failed; other projects reported no matching tests.

## Completion Audit

- Manual blocker/bypass ledger: clear.
- Clean completion is allowed only after the local task-branch commit succeeds and final status confirms the exact branch, worktree, and commit hash.
