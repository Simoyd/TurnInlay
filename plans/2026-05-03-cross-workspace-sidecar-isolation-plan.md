# Cross-Workspace Sidecar Isolation Plan

Date: 2026-05-03

## Scope

Implement the pre-RC cross-workspace one-process sidecar isolation slice from `plans/2026-05-03-rc-prioritization-plan.md` and Work Unit 6A in `plans/2026-05-03-first-release-parity-implementation-plan.md`.

This work stays under `src/` and `tests/`; it must not add host tabs, sample orchestration, sidecar pools as a substitute claim, dynamic sidecar-version negotiation, or public sidecar manager APIs.

## Parity Intake

| Item | Decision |
| --- | --- |
| Upstream source of truth | OpenCode instance request scoping through `x-opencode-directory`/directory query plus `/global/event` envelopes containing `directory` and `payload`. |
| Normalized OpenCodeAvalonia contract | Compatible built-in runtime sessions may share one validated custom sidecar process across different normalized workspace directories while each `OpenCodeRuntimeSession` remains one active session surface. |
| Capability/toggle gate | No public toggle; built-in custom-sidecar path either proves directory/session isolation or fails closed through existing route/error behavior. |
| App/TUI code not copied | Do not port upstream Desktop/app shell routing, native IPC, pane/tab logic, or TUI event demux code. |
| Tests proving delegation | Fake server tests must assert request directory headers/query, one `/global/event` stream, per-directory fanout, workspace-scoped bootstrap/catalog state, and approval/question/cancel command guards; live `Risk=RuntimeSidecar` must prove the selected current-RID sidecar path. |

## Assumptions And Unknowns

- The selected custom sidecar honors per-request directory headers for instance routes and directory query filtering for session catalog list.
- `/global/event` is global enough to carry events for more than one directory from one server process; live validation must prove this before support is claimed.
- Direct session get/children routes may not always return directory metadata; explicit mismatches must fail closed, while missing directory metadata remains tolerated when request scoping is otherwise used.
- Approval and question reply routes are request-id shaped upstream, so the runtime must reject replies that do not match the current pending request for the active session before posting.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree from `origin/dev` | Complete | Branch `ai/cross-workspace-sidecar-isolation`, worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-cross-workspace-sidecar-isolation`. |
| Record active plan and ledger | Complete | This file. |
| Split process lease identity from workspace state | Complete | `OpenCodeSidecarLeaseKey` no longer includes workspace; lease entries keep per-workspace reference counts and per-workspace `OpenCodeRuntimeBootstrapCache` instances while sharing one process-compatible entry. |
| Make `/global/event` hub multi-directory and per-subscriber scoped | Complete | `OpenCodeGlobalEventHub` now opens one directoryless `/global/event` stream per process lease and filters subscribers by normalized directory plus session id. |
| Scope catalog list/get and existing-session attach by workspace | Complete | Runtime session catalog list/get/children calls include `directory` query, explicit mismatches are filtered or rejected, and session-info workspace mismatches fail closed. |
| Harden approval/question replies against mismatched pending requests | Complete | Approval/question reply/reject paths require the request id to match the current pending live request before posting upstream. |
| Add fake-server isolation tests | Complete | Focused runtime tests cover cross-workspace one global stream, per-workspace bootstrap/catalog facts, event filtering, request directory headers/query, shell/file/cancel scoping, and pending approval/question guards. |
| Add or update live current-RID sidecar proof | Complete | `CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndIsolateCatalogs` exercises the selected app-local current-RID sidecar path. |
| Update durable docs | Complete | Updated AGENTS, README, current-state, product-boundary, control-contract, desktop parity seams/decision, compatibility/versioning, release-readiness, shared-topology decision, plan index, RC prioritization, and first-release implementation routing. |
| Validate build, fast tests, runtime risk tests | Complete | Validation section records focused tests, solution build, fast suite, `Risk=RuntimePolling`, and live current-RID `Risk=RuntimeSidecar`. |
| Commit local task-branch handoff | Pending | Not committed yet. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Focused runtime tests for shared sidecar manager and shared runtime session cross-workspace isolation.
- Focused runtime session tests for approval/question guards if not covered through shared-sidecar tests.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `Risk=RuntimePolling` because event/poll reconciliation paths are touched.
- `Risk=RuntimeSidecar` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the app-local current-RID custom sidecar produced by the build.

## Validation Results

- Focused shared sidecar tests: `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` passed: 25 passed, 0 failed. Rerun after the lease-cache lock correction also passed: 25 passed, 0 failed.
- Initial fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed only `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes` because the old expectation did not account for explicit workspace filtering. The test was updated to create a same-workspace row and a different-workspace row and expect only the same-workspace row.
- Exact failed-test rerun: `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes"` passed: 1 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 8 `NU1900` warnings from the unavailable MyGet vulnerability-data source and 0 errors; the DebugHost build target refreshed the app-local current-RID dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 159, Controls 170, DebugHost 20; 364 total passed, 0 failed, with the same `NU1900` warnings.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1` passed: Runtime 2 passed, 0 failed; other projects had no matching tests, with the same `NU1900` warnings.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 15 passed, 0 failed; other projects had no matching tests, with the same `NU1900` warnings. This includes cross-workspace one-process process coalescing and catalog isolation against the repo-selected current-RID dev sidecar.
