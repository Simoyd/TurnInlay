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

## Cross-Workspace Shared Sidecar And WU6 Safety Addendum

### Scope

Implement the next RC slice on the same task branch: cross-workspace one-process sharing for the built-in runtime sidecar path plus focused WU6 isolation hardening for approvals, questions, cancellation, catalog/navigation, and manager-owned event fanout.

### Guardrails

- Keep the existing `x-opencode-directory` request scoping on normal runtime HTTP clients.
- Do not add public sidecar manager APIs, sample orchestration, host tool mediation, dynamic sidecar negotiation, sidecar-pool fallback claims, or control-owned session routing UI.
- Treat upstream/global event and fake-server proof as runtime seam evidence; do not claim final live current-RID cross-workspace proof unless the selected custom sidecar validation runs successfully.
- Keep process sharing internal to `OpenCodeAvalonia.Runtime`; host apps still own tabs, panes, navigation, policy, storage, and surrounding shell composition.

### Implementation Notes

- Remove workspace path from process lease identity so compatible built-in sessions can coalesce onto one selected custom sidecar process.
- Keep per-workspace lease state for reference counts and bootstrap caches because `/provider`, `/agent`, and `/command` may be affected by workspace-scoped OpenCode configuration.
- Make the manager-owned `/global/event` hub process-level and dispatch by normalized event envelope `directory` plus `sessionID`; directoryless server events may fan out globally, while directory-bearing catalog/session/sync events must stay within the matching workspace.
- Filter route-backed catalog/get/children results to the runtime session workspace when upstream returns explicit workspace/directory metadata; mismatched explicit metadata fails closed rather than leaking a different workspace row.
- Ensure approval/question reply/reject operations only send when the request id is currently pending for the active runtime session, excluding restored snapshot-only pending requests which remain locally resolvable.
- Ensure cancellation remains tied to the active session route only.

### Addendum Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Reload instructions and verify location | Complete | Reread `AGENTS.md`; `git rev-parse --show-toplevel` returned this task worktree, branch is `ai/runtime-session-runner-foundation`, status was clean. |
| Inspect current shared-sidecar/session code | Complete | Inspected shared lease manager, global event hub, runtime session routes, bootstrap cache, fake-server tests, and upstream directory/global event seam references. |
| Update active plan/addendum | Complete | This addendum records scope, guardrails, done ledger, validation plan, manual blocker ledger posture, and validation results. |
| Implement cross-workspace process sharing | Complete | `OpenCodeSidecarLeaseKey` no longer includes workspace path; the shared lease entry tracks per-workspace lease/bootstrap state while sharing one compatible process and one global event hub. |
| Implement event/catalog/request safety hardening | Complete | `/global/event` dispatch now keys subscribers by normalized directory plus session id; catalog/get/children filter explicit mismatched workspace rows; approval/question reply/reject require the active live pending request id, while restored snapshot requests remain locally resolvable. |
| Add focused tests | Complete | Added lease manager, fake-server cross-workspace fanout/catalog isolation, approval/question fail-closed, and live current-RID sidecar cross-workspace catalog isolation coverage. |
| Update durable docs/current routing | Complete | Updated current state, shared topology decision, control contract, desktop parity seams, and plan index. |
| Run validation | Complete | Addendum validation section records focused, build, fast-suite, runtime polling, live sidecar, and diff-check results. |
| Commit task-branch handoff | Complete | Committed cross-workspace/WU6 isolation on branch `ai/runtime-session-runner-foundation` at `e70d04a`. |

### Addendum Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Addendum Validation Plan

- Focused runtime shared-sidecar tests covering cross-workspace process sharing and event/catalog isolation.
- Focused WU6 safety tests covering approval/question request-id scoping and active-session cancellation routing where feasible.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` if polling/session refresh semantics are touched.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` with the app-local current-RID dev sidecar if available.

### Addendum Validation

- Focused runtime isolation tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~ApprovalResponseFailsClosedWhenRequestIsNotPendingForActiveSession|FullyQualifiedName~QuestionResponseAndRejectFailClosedWhenRequestIsNotPendingForActiveSession"` passed: 27 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; DebugHost build confirmed the app-local dev sidecar was current under `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`.
- Fast suite first run exposed one expected test update after new explicit-workspace catalog filtering: `OpenCodeRuntimeSessionTests.RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes` expected two rows while one row now had explicit mismatched workspace metadata.
- Failed-test rerun after fixture correction: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes"` passed: 1 passed, 0 failed.
- Fast suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 167, DebugHost 20, Controls 170; 372 total passed, 0 failed.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Live cross-workspace current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSmokeTests.CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated"` passed: 1 passed, 0 failed.
- Live current-RID sidecar risk group: with the same `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 15 passed, 0 failed; other projects reported no matching tests.
- Diff whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.

## Sidecar Startup And Connection Security Addendum

### Scope

Implement RC item 3 on the same task branch: harden the built-in sidecar launch and connection path so first-RC built-in sidecars are loopback-only and use generated internal Basic auth when supported by the selected custom sidecar source/artifact.

### User-Approved Decision

- Built-in launched sidecars for first RC are loopback-only with exact hostname allowlist `127.0.0.1`, `localhost`, and `::1`.
- Built-in launched sidecars must use generated internal Basic auth when supported by the selected sidecar source/artifact.
- Advanced `ServerEndpoint` remains a host-owned external trust boundary with URI-shape validation only.
- Do not add OpenCodeAvalonia credential storage, public auth settings, `auth_token` query params, generalized auth framework, or dynamic sidecar negotiation.

### Guardrails

- Keep `x-opencode-directory` as workspace scoping only, not authentication.
- Carry generated auth through built-in per-session HTTP clients and the cross-workspace process-level `/global/event` hub.
- Generated secrets must not appear in OpenCodeAvalonia-owned public contracts/APIs, lease keys, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, or OpenCodeAvalonia-owned snapshot metadata; inherited environment visibility inside upstream-owned sidecar shell/tool/plugin execution is Desktop-equivalent runtime behavior, not an OpenCodeAvalonia RC blocker by itself.
- If live current-RID sidecar Basic auth proof fails, record the blocker/fail-closed nuance rather than claiming security while silently dropping auth.

### Implementation Notes

- Add one small internal helper for built-in hostname/port validation, endpoint shape validation, generated Basic auth credentials, and Authorization header application.
- Reject built-in empty/wildcard/DNS/ambiguous/non-loopback hostnames and invalid ports before launch.
- Validate sidecar-reported endpoints before leasing or creating the built-in HTTP client: absolute `http`, loopback allowlist host, nonzero port, no userinfo, no query/fragment, root path only, and fixed-port match when configured `Port > 0`.
- Generate per-launched-process internal Basic auth, set child process `OPENCODE_SERVER_USERNAME` / `OPENCODE_SERVER_PASSWORD` like Desktop, and attach `Authorization: Basic ...` to all built-in requests including `/global/event`.
- Validate advanced `ServerEndpoint` URI shape only and preserve host-owned trust/auth behavior because public options do not carry host auth.

### Security Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Reload instructions and verify location | Complete | Reread `AGENTS.md`; `git rev-parse --show-toplevel` returned this task worktree, branch is `ai/runtime-session-runner-foundation`, status was clean. |
| Inspect launch/transport/security seams | Complete | Inspected `OpenCodeServerProcess`, shared lease manager, global event hub, runtime transport, configuration contract, tests, and active plan. |
| Update active plan/addendum | Complete | This addendum records scope, guardrails, implementation notes, validation plan, and manual blocker ledger posture before implementation edits. |
| Add helper and built-in launch validation | Complete | Added `OpenCodeSidecarConnectionSecurity`; built-in requests normalize/validate host and port, and started/reported endpoints are validated before lease/client use. |
| Carry generated auth through built-in HTTP/SSE | Complete | Built-in launches set `OPENCODE_SERVER_USERNAME`/`OPENCODE_SERVER_PASSWORD`; built-in session HTTP clients and manager-owned `/global/event` apply `Authorization: Basic ...`. |
| Preserve advanced endpoint boundary | Complete | Advanced `ServerEndpoint` validates only URI shape and remains host-owned with no new public auth settings. |
| Add focused tests | Complete | Added manager and fake-server tests for hostname/port/endpoint rejection, advanced endpoint shape, auth/header behavior, unauthorized fail-closed behavior, and lease-key secret absence. |
| Update durable docs/current routing/decision | Complete | Added `docs/decisions/2026-05-04-sidecar-startup-connection-security.md` and updated current state, control contract, desktop parity seams, shared-topology decision, plan index, and `AGENTS.md` current truth. |
| Run validation | Complete | Focused runtime security tests passed: 37 passed. `dotnet build OpenCodeAvalonia.sln` passed. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 179, DebugHost 20, Controls 170. `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed: Runtime 2. Strict/live `Risk=RuntimeSidecar` with app-local current-RID dev sidecar passed: Runtime 15. `git diff --check` passed with normal LF-to-CRLF warnings only. |
| Commit task-branch handoff | Complete | Security implementation committed on branch `ai/runtime-session-runner-foundation` at `972a114c8689`; this row is finalized in the follow-up plan-status commit. |

### Security Validation Results

- Focused runtime security tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "OpenCodeSharedSidecarLeaseManagerTests|OpenCodeRuntimeSessionSharedSidecarTests"` passed: 37 passed.
- Build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 179, DebugHost 20, Controls 170.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed: Runtime 2; other projects reported no matching tests.
- Live current-RID sidecar risk group: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 15; other projects reported no matching tests.
- Diff whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Live validation initially exposed a shared-lease credential reuse bug: later compatible acquires generated new credentials while reusing an existing process. The fix stores credentials on the lease entry and returns the process-owned credentials for all compatible leases; focused and live validation passed after the fix.

### Security Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Security Validation Plan

- Unit tests for built-in hostname/port rejection, endpoint shape rejection, fixed-port endpoint mismatch, and advanced endpoint URI-shape validation.
- Fake-server tests proving built-in per-session requests include `Authorization` and `x-opencode-directory`, while process-level `/global/event` includes `Authorization` without borrowing one workspace's directory header.
- Fake-server tests proving `401`/`403` fail closed without unauthenticated retry.
- Tests proving generated secrets do not appear in OpenCodeAvalonia-owned public contracts/APIs, lease keys, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, or OpenCodeAvalonia-owned snapshot metadata where applicable.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"`.
- Strict/live `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` with the app-local current-RID dev sidecar.
