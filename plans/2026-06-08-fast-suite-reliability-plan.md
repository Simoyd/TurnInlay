# Fast Suite Reliability Plan

Date: 2026-06-08

## Scope

Investigate the reported `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` consistency/flakiness/ordering problem, reproduce or identify the root cause when possible, and implement the minimal reliability fix without hiding product failures behind sleeps, retries, skips, or order-dependent assumptions.

## Done Ledger

- [x] Read `AGENTS.md`, loaded `worktree-flow`, and created the exclusive WSL task worktree from fetched `origin/dev` on branch `ai/fast-suite-reliability`.
- [x] Read `docs/playbooks/test-selection.md` and `plans/README.md` before test investigation.
- [x] Inspect fast-suite failures and likely shared-state/order-sensitive tests.
- [x] Reproduce the instability or identify a deterministic ordering/shared-state cause.
- [x] Implement the minimal reliability fix.
- [x] Run focused validation for reproduced failing tests.
- [x] Run the fast suite validation command and record the result.
- [x] Review changed files and leave implementation lane uncommitted as requested.
- [x] Record foundational validation-workflow review lanes, coordinator synthesis, and gate status.
- [x] Correct stale current fast-suite command references and response-file wording before handoff.
- [x] Record final independent review and validation evidence before local task-branch handoff.

## Manual Blocker And Bypass Ledger

- None currently. GUI/sample-app manual validation is out of scope and not required unless the investigation uncovers a UI-only manual proof need.

## Foundational Validation-Workflow Review Gate

- Lane count: 3 read-only `investigate`/xhigh review lanes were available before handoff for the semantic validation-command change.
- `session-id-0425`: initial response-file semantics review; rejected root `msbuild.rsp` as the repo-level auto-response hook and accepted Zellij `PerTest` isolation as reasonable.
- `session-id-0424`: foundational validation-policy review; accepted the explicit `-m:1` fast-suite direction and required stale-doc, response-file-comment, and plan-gate fixes.
- `session-id-0423`: technical final review; accepted final response-file/command handling and Zellij `PerTest`, with only minor future risk noted for other solution-level commands.
- Coordinator synthesis/gate status: explicit `-m:1` on the fast-suite route is accepted as the minimal reliability fix after direct proof. Current docs/comments and this ledger must be corrected before handoff. Other solution-level commands remain future cleanup/out of current scope unless separately requested.

## Notes

- No pushes, merges, worktree cleanup, protected-root feature edits, GUI/sample app launches, or `upstream/opencode` changes are in scope.
- Initial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` reproduced the suite-level build reliability problem with `MSBUILD : Avalonia error AVLN9999` on `src/OpenCodeAvalonia.Controls/obj/Debug/net10.0/OpenCodeAvalonia.Controls.pdb`, matching a shared output file-lock race while multiple test projects build referenced products.
- Explicit `-m:1` avoided the build race but exposed Zellij SampleHost order/leak behavior: whole-project runs produced `WaitForRenderHydrationAsync` timeouts and one shell-state `File.Move(... overwrite: false)` race, while the exact tests passed individually.
- Minimal fix: keep root `Directory.Build.rsp`, document the directly proven response-file behavior, make the official fast-suite command pass `-m:1` explicitly, and switch the Zellij SampleHost headless fixture from `AvaloniaTestIsolationLevel.PerAssembly` to `PerTest` so tests no longer share contaminated headless dispatcher/window state.
- Follow-up response-file proof: temporarily putting `-oca-response-file-probe-invalid-switch` in root `msbuild.rsp` did not affect either `dotnet test OpenCodeAvalonia.sln --no-build --filter "FullyQualifiedName~__OCA_RESPONSE_PROBE__"` or `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~__OCA_RESPONSE_PROBE__"`; the commands still enumerated/built test projects and reported no matching tests.
- Follow-up response-file proof: temporarily putting `-oca-directory-build-response-probe-invalid-switch` in root `Directory.Build.rsp` made `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~__OCA_RESPONSE_PROBE__"` fail immediately with `MSBUILD : error MSB1001: Unknown switch` and `Switches appended by response files: '-oca-directory-build-response-probe-invalid-switch' came from '/home/operator/source/repos/worktrees/OpenCodeAvalonia-fast-suite-reliability/Directory.Build.rsp'`.
- Follow-up reliability proof: restoring normal `Directory.Build.rsp` and running `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` still failed with `MSB4018 GenerateDepsFile` on `src/OpenCodeAvalonia.Core/bin/Debug/net10.0/OpenCodeAvalonia.Core.deps.json`, proving `Directory.Build.rsp` consumption alone is not sufficient for this `dotnet test` route because the route injects its own `-maxcpucount` switch. The final documented route therefore keeps explicit `-m:1`.
- `Directory.Build.rsp` wording is intentionally limited to a secondary response-file guard; it no longer claims to serialize the solution-level fast-suite route by itself.
- Resume validation exposed one transient Avalonia headless initialization failure after an earlier passed serialized clean suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed once in `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.FailedSnapshotImportPreservesExistingPresentationExpansionState` with `DefaultRenderLoop.Add` / dispatcher ownership mismatch before the test body. Focused Controls and Zellij reruns, three repeated Controls project runs, a repeat serialized solution run, and a clean serialized solution run all passed afterward, so no additional code change was made without a reproducible failing seam.
- Follow-up investigation found the deterministic setup flaw behind the remaining headless dispatcher/thread ownership failures: Avalonia headless `PerTest` isolation recreates the application/dispatcher between dispatched test actions, while `SharedHeadlessTestSession` exposed the raw long-lived `HeadlessUnitTestSession`. Test actions commonly queued render/layout/background continuations and then returned immediately to the headless isolation boundary. The observed failures happened at the next `Dispatch` before test bodies ran (`DefaultRenderLoop.Add` and later `AvaloniaSynchronizationContext.Ensure`), which matches stale dispatcher/compositor work crossing into the next isolated application setup.
- Rejected mitigation: creating and disposing a fresh `HeadlessUnitTestSession` for every `Dispatch` deterministically made Controls fail with many `AvaloniaSynchronizationContext.Ensure` dispatcher ownership errors during session disposal/startup. Rejected mitigation: making all headless tests `PerAssembly` avoided dispatcher recreation but reintroduced Zellij state/hydration timeouts and caused one Controls selection geometry failure. Final minimal fix keeps `PerTest` isolation and routes test code through `SharedHeadlessTestSession.Dispatch(...)`, which delegates to the raw session and deterministically drains queued UI-thread background work before the isolation boundary can tear down or recreate the headless dispatcher.
- Review blocker: the first dispatcher-drain wrapper left non-generic `SharedHeadlessTestSession.Dispatch` overloads passing async non-result lambdas to the raw headless session. Avalonia.Headless documents raw dispatch shapes for `Action`, `Func<T>`, and `Func<Task<T>>`; without a documented `Func<Task>` raw overload, non-generic async lambdas could bind as async-void or Task-as-result and fail to await the test action/drain deterministically. Minimal fix: route both non-generic wrappers through the documented generic `Func<Task<bool>>` raw path and discard the dummy result.
- Review blocker: exact-test examples in `docs/playbooks/test-selection.md` still used solution-level `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~..."` without explicit `-m:1`. Both solution-level exact-test examples now include `-m:1` to keep them consistent with the proven serialized solution route.
- Final independent review evidence: `session-id-0422` accepted the final diff if validation passes and reported no blockers.

## Validation

- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` before fixes: failed with `AVLN9999`/shared `OpenCodeAvalonia.Controls.pdb` access during build.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` before fixes: timed out at `600000ms`; showed Zellij SampleHost failures including `ResetShellStateMovesExistingStateAsideBeforeSavingFreshState`, `AllActiveSubagentPanelsReapplyKeepsRunningPaneIdempotently`, and `NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes`.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ResetShellStateMovesExistingStateAsideBeforeSavingFreshState" -m:1`: passed.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~AllActiveSubagentPanelsReapplyKeepsRunningPaneIdempotently|FullyQualifiedName~NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes" -m:1`: passed.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` before the Zellij isolation fix: failed with three `WaitForRenderHydrationAsync` timeouts.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" -m:1` after the Zellij isolation fix: passed, 264 tests.
- Superseded evidence: `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` and a repeat `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed earlier in the lane, but the response-file follow-up proved the root `msbuild.rsp` was not consumed and later reproduced a clean-build file-lock race without explicit `-m:1`; those earlier passes were not retained as proof of default-command reliability.
- `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~__OCA_RESPONSE_PROBE__"` with temporary invalid `Directory.Build.rsp`: failed as expected with `MSB1001`, proving `Directory.Build.rsp` consumption by the documented command route.
- `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with normal `Directory.Build.rsp` and no explicit `-m:1`: failed as expected with a shared-output `GenerateDepsFile` file-lock race, proving the response file alone is not reliable for this route.
- `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after the response-file correction: passed, all fast test projects.
- `git diff --check`: passed.
- Changed-file conflict-marker scan for `^(<<<<<<<|=======$|>>>>>>>)`: passed.
- Follow-up consistency `git diff --check`: passed.
- Follow-up changed-file conflict-marker scan over `AGENTS.md`, `Directory.Build.rsp`, `docs/playbooks/test-selection.md`, `docs/architecture/current-state.md`, `docs/reference/release-readiness.md`, `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`, and this plan: passed.
- Follow-up current-doc stale fast-command scan over `AGENTS.md`, `docs/playbooks/test-selection.md`, `docs/architecture/current-state.md`, and `docs/reference/release-readiness.md`: passed with no old un-serialized command references.
- Resume focused validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~StackedSelectedPaneChromeRenderKeepsRetainedSlotAndMountedControl" -m:1`: passed.
- Resume project validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 264 tests.
- Resume serialized solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: failed once in `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.FailedSnapshotImportPreservesExistingPresentationExpansionState` with `System.InvalidOperationException: The calling thread cannot access this object because a different thread owns it` from `Avalonia.Rendering.DefaultRenderLoop.Add` during headless app initialization.
- Resume focused Controls validation: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 343 tests.
- Resume repeated Controls validation: three consecutive runs of `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 343 tests each run.
- Resume repeat serialized solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, all fast test projects.
- Resume clean serialized solution validation: `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, all fast test projects.
- Resume `git diff --check`: passed.
- Resume changed-file conflict-marker scan for `^(<<<<<<<|=======$|>>>>>>>)`: passed.
- Follow-up reproduction attempt before the dispatcher-drain fix: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, so the original intermittent `DefaultRenderLoop.Add` failure did not reproduce in that run.
- Rejected per-dispatch-session mitigation validation: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: failed with 289 dispatcher/thread ownership failures, including `AvaloniaSynchronizationContext.Ensure` from `HeadlessUnitTestSession.EnsureSharedApplication` and a `NullReferenceException` in `HeadlessUnitTestSession.Dispose`.
- Rejected all-`PerAssembly` mitigation validation: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 343 tests; `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" -m:1`: failed with six `WaitForRenderHydrationAsync` timeouts, so Zellij still needs per-test isolation.
- Dispatcher-drain fix focused validation: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~FailedSnapshotImportPreservesExistingPresentationExpansionState" -m:1`: passed.
- Dispatcher-drain fix focused validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~StackedSelectedPaneChromeRenderKeepsRetainedSlotAndMountedControl" -m:1`: passed.
- Dispatcher-drain fix project validation: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 343 tests.
- Dispatcher-drain fix project validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 264 tests.
- Dispatcher-drain fix project validation: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 74 tests.
- Dispatcher-drain fix serialized solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, all fast test projects.
- Dispatcher-drain fix repeated serialized solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed again, all fast test projects.
- Dispatcher-drain fix clean serialized solution validation: `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, all fast test projects.
- Dispatcher-drain fix `git diff --check`: passed.
- Dispatcher-drain fix changed-file conflict-marker scan for `^(<<<<<<<|=======$|>>>>>>>)`: passed.
- Review-blocker focused validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~DefaultCorruptShellStateQuarantinesStateRootEntriesAndPreservesBackupDirectories" -m:1`: passed.
- Review-blocker doc scan: `rg -n "dotnet test OpenCodeAvalonia\.sln --filter \"FullyQualifiedName~" docs/playbooks/test-selection.md`: passed with both exact-test examples showing trailing `-m:1`.
- Review-blocker serialized solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, all fast test projects.
- Review-blocker repeated serialized solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed again, all fast test projects.
- Review-blocker `git diff --check`: passed.
- Review-blocker changed-file conflict-marker scan for `^(<<<<<<<|=======$|>>>>>>>)`: passed.
- Final independent validation: `dotnet clean OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, 184s.
- Final independent validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, 135s.
- Final independent validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, 314s.
- Final independent validation: `git diff --check`: passed.
- Final independent status review: tracked status after validation matched preflight; no new tracked source/doc changes.
