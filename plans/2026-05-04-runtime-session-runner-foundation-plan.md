# Runtime Session Runner Foundation Plan

Date: 2026-05-04

## Scope

Implement the RC runtime session-runner foundation under `src/OpenCodeAvalonia.Runtime` as a small composition layer over the existing `OpenCodeRuntimeSession` startup path.

The xhigh planning result supplied by the user is evidence for this slice, not authority over current repo state. Current authority remains `AGENTS.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/reference/control-contract.md`, `plans/README.md`, and the current runtime/session implementation.

## Product Guardrails

- Preserve existing runtime startup behavior by delegating runner start to `OpenCodeRuntime.StartSessionAsync(...)`.
- Do not refactor `OpenCodeRuntimeSession` lifecycle, sidecar leasing, bootstrap, catalog, autosave, or `ExistingSessionId` handling.
- Detach means hidden observation only; it must not dispose the runtime session or release its lease.
- Runner disposal is the close/off primitive for this slice and releases the owned session/lease.
- Do not implement delete/archive/destructive close semantics, cross-workspace lease-key changes, sidecar security, sample orchestration, host shell contracts, or selected-turn fork parity.
- Do not change `OpenCodeControl.Session` attach behavior unless a tiny helper proves necessary.

## Implementation Notes

- Add `OpenCodeRuntimeSessionRunner` and focused notification args/kind types in `OpenCodeAvalonia.Runtime`.
- Add an `OpenCodeRuntime.StartSessionRunnerAsync(...)` convenience factory only if it improves normal runtime construction without adding a host shell contract.
- Hidden notifications are raised only while detached and are de-duplicated for busy-to-ready, busy-to-faulted/error, pending approval/question, and session catalog invalidation.
- Tests should prove start delegates to the normal startup route, detach does not dispose, disposal does dispose, and hidden notifications are minimal and de-duplicated.

## Assumptions And Unknowns

- Hosts and future sample panes will continue to bind visible UI by assigning `OpenCodeControl.Session` to `runner.Session`; this slice does not require a control API change.
- Runner notifications are runtime-level signals for hidden/offscreen sessions, not durable OS notifications or host shell UI policy.
- `OpenCodeRuntimeSessionRunner` can expose the owned `IOpenCodeSession` directly because `IOpenCodeSession` is already the normalized runtime/control adapter contract.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree from `origin/dev` | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug runtime-session-runner-foundation` created branch `ai/runtime-session-runner-foundation` at worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-runtime-session-runner-foundation`. |
| Inspect current runtime/session truth | Complete | Read current docs and runtime/session/test files before editing. |
| Add runtime session runner | Complete | Added `OpenCodeRuntimeSessionRunner`, hidden notification args/kind types, and `OpenCodeRuntime.StartSessionRunnerAsync(...)`; runner composes the existing startup path and does not change `OpenCodeRuntimeSession`. |
| Add focused tests | Complete | Added `OpenCodeRuntimeSessionRunnerTests` plus API guard coverage for the new mainline runtime runner factory. |
| Update durable docs/current routing | Complete | Updated current state, control contract, product boundary, repo map, and plan index. |
| Run validation | Complete | Validation section records focused, shared-manager, build, fast-suite, and runtime risk results. |
| Commit task-branch handoff | Complete | This task-branch commit records the implementation, docs, plan, and validation evidence. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Focused runtime runner tests.
- Relevant runtime shared-manager tests when runner start/dispose touches lease lifetime.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Relevant runtime risk groups if touched code maps to existing tagged risk tests.

## Validation

- Focused runner/API guard tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionRunnerTests|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeSessionConstructorsAreAdvancedWhileStartFactoryRemainsMainline"` passed: 7 passed, 0 failed.
- Runner plus shared-manager tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionRunnerTests|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` passed: 28 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; the DebugHost build target refreshed the app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 162, DebugHost 20, Controls 170; 367 total passed, 0 failed.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Live current-RID sidecar risk group: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 14 passed, 0 failed; other projects reported no matching tests.
- Diff whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
