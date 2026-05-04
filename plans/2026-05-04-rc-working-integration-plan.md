# RC Working Integration Plan

Date: 2026-05-04

## Scope

Consolidate the local RC research and implementation branches into one current RC working branch/worktree for continued pre-RC implementation.

This integration does not push to `origin/dev`, merge into `dev`, or clean up the older task worktrees. Cleanup should happen only after the single RC branch is accepted or merged through the normal closeout flow.

Follow-up credential-redaction scope on this same branch closes the straightforward sidecar startup/transport/global-event error-text gap identified by the xhigh planning lane. It stays inside `src/OpenCodeAvalonia.Runtime`, focused runtime tests, this decision record, and this plan; it does not require upstream OpenCode changes, public auth API decisions, external mutations, dynamic auth negotiation, or a broad redesign.

Follow-up live proof closure on this same branch records credential-redaction handoff commit `a4c4badcc435487a77d36d063ee1a7f589846fa7` and closes the remaining straightforward proof gaps identified after credential redaction: selected built-in sidecar Basic auth enforcement and cross-workspace shared-process directory/request/event isolation for catalog, file search, and one-shot shell behavior. It keeps product runtime code unchanged unless live proof exposes a concrete selected-sidecar or runtime bug.

Follow-up practical RC gap closure on this same branch closes the three current proof gaps selected from the xhigh plan: bracketed IPv6 loopback reported endpoint support, runtime session-runner live sidecar proof, and WU6 per-session cancellation isolation proof. Repo-local `AGENTS.md` instruction-context isolation is explicitly deferred for later user manual/live host sample validation and is not implementation scope for this pass.

Follow-up documentation wording on this same branch keeps the generated sidecar credential guardrail while aligning it with OpenCode Desktop: generated Basic-auth credentials are passed to the sidecar through `OPENCODE_SERVER_USERNAME`/`OPENCODE_SERVER_PASSWORD`, and inherited environment visibility inside upstream-owned sidecar shell/tool/plugin child execution is Desktop-equivalent runtime behavior, not an OpenCodeAvalonia RC blocker by itself.

Follow-up implementation closure on this same branch closes the two revised xhigh findings after the Desktop-aligned boundary decision: OpenCodeAvalonia-owned diagnostic raw-payload/refresh-error redaction for generated sidecar credentials, and failed-startup cleanup that releases partially acquired built-in sidecar leases before rethrowing startup errors.

## Branches Consolidated

| Branch | Commit | Integration state | Notes |
| --- | --- | --- | --- |
| `ai/rc-broad-research` | `07f238f` | Merged | Adds the completed broad research synthesis and routing updates. |
| `ai/runtime-session-runner-foundation` | `7d6b977` | Merged | Adds runtime session runner foundation, cross-workspace/WU6 isolation, sidecar startup security, docs, tests, and handoff notes. |
| `ai/cross-workspace-sidecar-isolation` | `fabf4af` | Merged as superseded parent | The branch is represented in the RC branch history with the `ours` strategy because the later cross-workspace/WU6 implementation already present in `ai/runtime-session-runner-foundation` is the selected tree content. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create single RC integration worktree | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug rc-working-integration` created branch `ai/rc-working-integration` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-working-integration`. |
| Merge broad research branch | Complete | `git merge --no-ff ai/rc-broad-research` succeeded. |
| Merge runtime implementation branch | Complete | `git merge --no-ff ai/runtime-session-runner-foundation` required docs conflict resolution in `AGENTS.md`, `docs/architecture/current-state.md`, and `plans/README.md`. |
| Reconcile current routing docs | Complete | Conflict resolution preserves the broad research synthesis route plus the newer implementation truth that runner foundation, cross-workspace/WU6 isolation, and sidecar startup security are implemented. |
| Review old cross-workspace branch | Complete | The standalone branch is superseded by the later implementation branch and was merged with the `ours` strategy to preserve the newer integrated tree while making it an ancestor of this RC branch. |
| Run validation | Complete | Conflict-marker search passed, `git diff --check` passed with normal LF-to-CRLF warnings only, build passed, the initially failed fast-suite test passed on exact rerun, and the final fast-suite rerun passed. |
| Commit single RC working branch handoff | Superseded | The RC branch remains the active implementation branch for this follow-up; the credential-redaction local commit is the current handoff surface. |
| Close sidecar credential-redaction follow-up | Complete | Shared runtime redaction now covers generated password, full Basic auth value, bare authorization token, and URL-encoded auth/password forms; transport errors use the shared helper; `/global/event` startup reason phrases are redacted; sidecar startup buffers append only redacted child output while parsing listening markers from raw lines. |
| Add focused redaction coverage | Complete | Runtime tests cover helper redaction, unauthorized response-body redaction/fail-closed behavior, global-event reason phrase redaction, and child stdout/stderr startup failure redaction. |
| Commit credential-redaction follow-up | Complete | Local task-branch commit `a4c4badcc435487a77d36d063ee1a7f589846fa7` is the credential-redaction handoff surface. |
| Align product-boundary cross-workspace wording | Complete | `docs/architecture/product-boundary.md` now says cross-workspace built-in process sharing is implemented for the managed runtime path, with broader first-RC safety closeout scoped to live event/shell/file/auth validation and later WU7/WU10/WU8/WU9/WU11 items. |
| Add live selected-sidecar auth enforcement proof | Complete | `OpenCodeRuntimeSmokeTests.SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes` launches the selected built-in sidecar path, rejects unauthenticated `/global/health`, `/session`, and `/global/event`, and proves the generated internal Basic auth succeeds for those routes. Focused live proof and full `Risk=RuntimeSidecar` validation passed. |
| Extend live cross-workspace sidecar isolation proof | Complete | `OpenCodeRuntimeSmokeTests.CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated` now also proves workspace-scoped file search, one-shot shell cwd separation, and no cross-session transcript/tool leakage while two temp workspaces share one selected sidecar process. Focused live proof and full `Risk=RuntimeSidecar` validation passed. |
| Harden URL/form credential redaction | Complete | `OpenCodeSidecarConnectionSecurity.RedactSensitiveText` now redacts URL percent-encoded password/auth forms with percent hex matched case-insensitively while preserving case-sensitive secret text matching, and full form-style `Basic+<encoded-token>` auth values. Focused startup, global-event reason phrase, unauthorized response, and helper tests passed. |
| Add built-in reported-endpoint helper coverage | Complete | `OpenCodeSidecarConnectionSecurityTests` now directly covers unsafe built-in reported endpoint URI shapes, fixed-port mismatch, and accepted loopback root HTTP endpoints through `ValidateBuiltInEndpoint(...)`; no product behavior or public API changed. |
| Normalize bracketed IPv6 loopback reported endpoints | Complete | `OpenCodeSidecarConnectionSecurity` now accepts reported URI hosts that .NET exposes as bracketed or expanded IPv6 loopback while keeping configured launch hostname validation strict; focused security tests cover accepting `http://[::1]:18080/` and rejecting `http://[::2]:18080/`. |
| Prove manager lease path accepts reported IPv6 loopback | Complete | `OpenCodeSharedSidecarLeaseManagerTests.BuiltInLeaseAcceptsReportedIpv6LoopbackEndpoint` acquires a built-in lease whose fake process reports `http://[::1]:18080/` and verifies the lease remains active on that endpoint. |
| Add live runtime session-runner proof | Complete | `OpenCodeRuntimeSmokeTests.CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider` starts through `OpenCodeRuntime.StartSessionRunnerAsync(...)` against the selected app-local current-RID sidecar, submits and streams through the fake provider, exercises cancel, and disposes the runner normally. |
| Add WU6 cancellation isolation proof | Complete | `OpenCodeRuntimeSessionSharedSidecarTests.CrossWorkspaceManagedSessionCancellationPostsOnlyTheActiveSessionAbortRoute` extends the fake multi-session server with `POST /session/{id}/abort` capture and proves two cross-workspace managed sessions post aborts only to their own active session routes. |
| Document AGENTS-context deferral | Complete | `docs/reference/desktop-parity-seams.md` now says runtime request/event/session/directory isolation is implemented, while repo-local `AGENTS.md` instruction-context isolation remains deferred for later user manual/live host sample validation and is not claimed as completed proof. |
| Align generated sidecar credential guardrail wording | Complete | Docs keep the no-public-leak/redaction guardrail for OpenCodeAvalonia-owned surfaces while excluding upstream-owned sidecar shell/tool/plugin inherited environment visibility from OpenCodeAvalonia RC-blocker scope. |
| Redact generated credentials from runtime diagnostics | Complete | `RecordDiagnosticEvent(...)` and `RecordDiagnosticRefresh(...)` now pass stored raw payload/error text through the existing generated-credential redactor; the legacy per-session SSE reason phrase path uses the same redactor as adjacent hardening. |
| Release failed-startup sidecar leases | Complete | `InitializeAsync(...)` now cleans partially initialized subscriptions, HTTP client, generated credentials, and acquired sidecar lease before rethrowing startup failures, while preserving `Faulted` state for non-cancellation startup errors. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Old task worktree cleanup | Single visible working branch/worktree hygiene | User authorization after accepting or merging the integrated branch | Cleanup deletes task worktrees/branches and should not be done implicitly during this local consolidation request | Leave stale worktrees in place and report them | Not requested | Open, non-blocking | Ask or wait for explicit cleanup/merge-to-dev instruction. |

Credential-redaction follow-up ledger posture: clear for this scoped implementation. No new provider credential, live sidecar artifact, upstream publication, external mutation, manual QA, release credential, product-policy decision, fallback, or bypass blocker was introduced; the older cleanup row remains open and non-blocking for the broader RC integration branch hygiene only.

Live proof follow-up ledger posture after validation: clear for scoped implementation. The repo-selected app-local current-RID sidecar was built under this worktree, `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was pointed at that native path for live proof, and no selected-sidecar auth or cross-workspace isolation blocker was found. The older cleanup row remains open and non-blocking for broader RC integration branch hygiene only.

URL/form credential-redaction hardening ledger posture: clear for this scoped implementation. No upstream sidecar change, public auth API decision, external mutation, dynamic auth negotiation, manual QA, provider credential, fallback, or bypass blocker was introduced; the older cleanup row remains open and non-blocking for broader RC integration branch hygiene only.

Built-in reported-endpoint helper coverage ledger posture: clear for this scoped implementation. No product-policy decision, product-code change, public API change, upstream sidecar change, external mutation, manual QA, runtime artifact dependency, fallback, or bypass blocker was introduced; the older cleanup row remains open and non-blocking for broader RC integration branch hygiene only.

Practical RC gap closure ledger posture: clear for this scoped implementation. The requested `AGENTS.md` instruction-context isolation item is explicitly deferred by user instruction, not bypassed as completed scope; the runtime runner live proof uses the selected app-local current-RID sidecar via `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; no public API, dynamic sidecar negotiation, upstream source change, external mutation, or product-policy decision was introduced. The older cleanup row remains open and non-blocking for broader RC integration branch hygiene only.

Desktop-aligned generated-credential guardrail wording ledger posture: clear for this scoped documentation update. User explicitly clarified that OpenCodeAvalonia should keep the guardrail but align it with OpenCode Desktop's environment-variable sidecar auth perspective; no upstream source/artifact change, public API, dynamic sidecar negotiation, external mutation, manual QA, or fallback was introduced. The older cleanup row remains open and non-blocking for broader RC integration branch hygiene only.

Diagnostic-redaction and failed-startup lease cleanup ledger posture: clear for this scoped implementation. The auth follow-up stayed inside OpenCodeAvalonia-owned diagnostics and did not introduce upstream source/artifact changes, transcript/tool-output scrubbing, public auth APIs, dynamic negotiation, external mutation, manual QA, or fallback behavior; the lease cleanup stayed inside runtime startup lifecycle and did not introduce public sidecar manager APIs, per-session event fallback, external process/cache mutation, or broad lifecycle redesign. The older cleanup row remains open and non-blocking for broader RC integration branch hygiene only.

## Validation Plan

- `git status --short --branch` after conflict resolution.
- Conflict-marker search for Markdown and `AGENTS.md`.
- `git diff --check`.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Focused runtime redaction tests for helper, transport body, global-event reason phrase, and startup child output paths.
- `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1` to ensure the app-local selected current-RID sidecar exists.
- Focused live selected-sidecar auth and cross-workspace proof tests with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointed at the app-local current-RID native sidecar path.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointed at the app-local current-RID sidecar when available.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `git diff --check`.
- Focused built-in reported-endpoint helper tests direct against `ValidateBuiltInEndpoint(...)`.
- Focused IPv6 reported-endpoint and manager lease tests.
- Focused WU6 cancellation isolation test.
- Focused live runtime session-runner smoke with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointed at the app-local current-RID native sidecar path.
- Focused runtime tests for diagnostics redaction and failed-startup lease release.

## Validation

- Integration status check after conflict resolution: `git status --short --branch` showed no unresolved merge once conflicts were staged and committed; after the superseded cross-workspace parent merge, only this plan had a pending update.
- Conflict-marker search: `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'` passed with no matches.
- Whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and `NU1900` warnings from the unavailable `https://www.myget.org/F/discord-net/api/v3/index.json` vulnerability-data source; the build refreshed the app-local current-RID dev sidecar with version `1.14.24-avalonia.dev`.
- Initial fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed one runtime test, `ImportedSnapshotMessagesParticipateInRuntimeActionVisibilityAndUndoTargeting`, while Core, Controls, and DebugHost tests passed. The failure was not reproduced on exact rerun.
- Exact failed-test rerun: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.ImportedSnapshotMessagesParticipateInRuntimeActionVisibilityAndUndoTargeting" -m:1` passed: 1 passed, 0 failed.
- Final fast-suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 179, Controls 170, DebugHost 20; 384 total passed, 0 failed, with the same `NU1900` warnings from the unavailable MyGet vulnerability-data source.
- Credential-redaction focused test first attempt: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSidecarConnectionSecurityTests|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionSharedSidecarTests.BuiltInRuntimeFailsClosedOnUnauthorizedWithoutUnauthenticatedRetry" -m:1` failed because the unauthorized fixture still returned the default body instead of the credential-bearing body; the test fixture was corrected before rerun.
- Credential-redaction focused test rerun: same command passed: 4 passed, 0 failed. Coverage includes helper redaction, unauthorized response-body redaction/fail-closed behavior, global-event reason phrase redaction, and child stdout/stderr startup failure redaction.
- Credential-redaction build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and `NU1900` warnings from the unavailable MyGet vulnerability-data source; the DebugHost build verified the app-local current-RID dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native/opencode.exe`.
- Credential-redaction fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 182, Controls 170, DebugHost 20; 387 total passed, 0 failed, with the same `NU1900` warnings.
- Credential-redaction `Risk=RuntimeSidecar` first attempt without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` failed 8 strict runtime smoke tests because the risk group requires an explicit current-RID runtime asset root even after the DebugHost build produced the app-local sidecar.
- Credential-redaction `Risk=RuntimeSidecar` rerun with `$env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT='C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-working-integration\samples\OpenCodeAvalonia.DebugHost\bin\Debug\net8.0\runtimes\win-x64\native'`: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed the Runtime test project risk group: 15 passed, 0 failed, with no matching tests in Core/Controls/DebugHost and the same `NU1900` warnings.
- Credential-redaction whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Live proof DebugHost build: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1` passed with 0 errors and `NU1900` warnings from the unavailable MyGet vulnerability-data source; the app-local current-RID dev sidecar was current at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native/opencode.exe`.
- Focused live proof tests with `$env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT='C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-working-integration\samples\OpenCodeAvalonia.DebugHost\bin\Debug\net8.0\runtimes\win-x64\native'`: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes|FullyQualifiedName~CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated" -m:1` passed: 2 passed, 0 failed.
- Live proof `Risk=RuntimeSidecar`: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` with the same app-local runtime asset root passed the Runtime test project risk group: 16 passed, 0 failed, with no matching tests in Core/Controls/DebugHost and the same `NU1900` warnings.
- Live proof fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 182, Controls 170, DebugHost 20; 387 total passed, 0 failed, with the same `NU1900` warnings.
- Live proof solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and `NU1900` warnings from the unavailable MyGet vulnerability-data source.
- Live proof whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- URL/form redaction focused test first attempt: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSidecarConnectionSecurityTests|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionSharedSidecarTests.BuiltInRuntimeFailsClosedOnUnauthorizedWithoutUnauthenticatedRetry" -m:1` failed 1 of 4 tests because the Windows child-output fixture emitted doubled percent signs; the fixture was corrected to emit literal percent-encoded forms.
- URL/form redaction focused test rerun: same command passed: 4 passed, 0 failed, with `NU1900` warnings from the unavailable MyGet vulnerability-data source.
- URL/form redaction solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and the same `NU1900` warnings.
- URL/form redaction fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 182, Controls 170, DebugHost 20; 387 total passed, 0 failed, with the same `NU1900` warnings.
- URL/form redaction whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Built-in reported-endpoint focused helper tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~BuiltInReportedEndpoint" -m:1` passed: 14 passed, 0 failed, with `NU1900` warnings from the unavailable MyGet vulnerability-data source.
- Built-in reported-endpoint solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and the same `NU1900` warnings; the app-local current-RID dev sidecar was already current.
- Built-in reported-endpoint fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 196, Controls 170, DebugHost 20; 401 total passed, 0 failed, with the same `NU1900` warnings.
- Built-in reported-endpoint whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Practical RC gap focused test first attempt: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~BuiltInReportedEndpoint|FullyQualifiedName~BuiltInLeaseAcceptsReportedIpv6LoopbackEndpoint|FullyQualifiedName~CrossWorkspaceManagedSessionCancellationPostsOnlyTheActiveSessionAbortRoute" -m:1` failed to compile because the new runner smoke used `Assert.NotNull(...)` as an expression; the test code was corrected before rerun.
- Practical RC gap focused test rerun: same command passed: 18 passed, 0 failed, with `NU1900` warnings from the unavailable MyGet vulnerability-data source. A transient CS1717 warning from a nullable-forgiving self-assignment was then removed before broader validation.
- Practical RC gap DebugHost build: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1` passed with 0 errors and `NU1900` warnings; the app-local current-RID dev sidecar was current at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native/opencode.exe`.
- Practical RC gap live runner smoke with `$env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT='C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-working-integration\samples\OpenCodeAvalonia.DebugHost\bin\Debug\net8.0\runtimes\win-x64\native'`: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider" -m:1` passed: 1 passed, 0 failed, with `NU1900` warnings.
- Practical RC gap `Risk=RuntimeSidecar`: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` with the same app-local runtime asset root passed the Runtime test project risk group: 17 passed, 0 failed, with no matching tests in Core/Controls/DebugHost and the same `NU1900` warnings.
- Practical RC gap fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 200, Controls 170, DebugHost 20; 405 total passed, 0 failed, with the same `NU1900` warnings.
- Practical RC gap solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and the same `NU1900` warnings; the app-local current-RID dev sidecar remained current.
- Practical RC gap whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Diagnostic-redaction/failed-startup focused tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests.DiagnosticsRedactSidecarCredentialsFromStoredRawPayloadAndRefreshErrors|FullyQualifiedName~OpenCodeRuntimeSessionTests.PerSessionEventStreamFailureRedactsCredentialsFromReasonPhrase|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.BuiltInRuntimeFailsClosedOnUnauthorizedWithoutUnauthenticatedRetry|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.ManagedGlobalEvent404FailsClosedWithoutPerSessionFallback|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.ManagedRawGlobalEventDataFailsClosedWithoutPerSessionFallback" -m:1` passed: 5 passed, 0 failed, with `NU1900` warnings from the unavailable MyGet vulnerability-data source.
- Diagnostic-redaction/failed-startup fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 202, Controls 170, DebugHost 20; 407 total passed, 0 failed, with the same `NU1900` warnings.
- Diagnostic-redaction/failed-startup `Risk=RuntimeSidecar` first attempts: solution-level and runtime-project risk commands with the app-local runtime asset root timed out while running the Runtime project; focused exact and subset reruns were used to narrow the issue.
- Diagnostic-redaction/failed-startup `Risk=RuntimeSidecar` narrowed subsets passed with the app-local runtime asset root: first create/stream/cancel smoke passed 1, runner smoke passed 1, shared/auth/catalog subset passed 4, staged/visible-context/turns subset passed 4, and resolver/provenance subset passed 7.
- Diagnostic-redaction/failed-startup detailed `Risk=RuntimeSidecar` rerun: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar" -m:1 --logger "console;verbosity=detailed"` with the app-local runtime asset root passed: 17 passed, 0 failed, total time 56.3228 seconds; the earlier timeout was not reproduced.
- Diagnostic-redaction/failed-startup solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and the same `NU1900` warnings; the app-local current-RID dev sidecar remained current.
- Diagnostic-redaction/failed-startup whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
