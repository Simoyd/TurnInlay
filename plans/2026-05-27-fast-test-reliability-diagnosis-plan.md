# Fast Test Reliability Diagnosis Plan

## Scope

- Create this thread's exclusive WSL task worktree for fast-test reliability work.
- Diagnose intermittent failures in `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Implement the smallest robust fast-test reliability fixes for the diagnosed build-output race and Avalonia Headless/thread-ownership failures.
- Record exact commands, pass/fail/timeout results, failure evidence, likely causes, blockers, and recommended implementation lanes.
- Original diagnosis and implementation lanes did not commit, push, merge, cleanup, or run GUI/app launch commands. The 2026-05-28 handoff lane is authorized only to create the local task-branch commit; push, merge, cleanup, and GUI/app launch commands remain out of scope.

## Worktree Ledger

- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-fast-test-reliability`
- Branch: `ai/fast-test-reliability`
- Integration ref: `origin/dev`
- Integration commit at creation: `6b1ac0569aae824de20623e6f5f310adba2b18b8`

## Done Ledger

- [x] Read `AGENTS.md` in full from the protected root.
- [x] Loaded the `worktree-flow` skill before substantive work.
- [x] Verified protected root state before creating a task worktree.
- [x] Fetched `origin` and created the exclusive task worktree from `origin/dev`.
- [x] Verified task worktree root, branch, and status before edits.
- [x] Read `docs/playbooks/test-selection.md`.
- [x] Read `plans/README.md`.
- [x] Inspect fast-test project structure and known flaky-test guidance.
- [x] Run repeated fast-suite diagnostics and record exact results.
- [x] Capture exact intermittent or suspect failure messages and source references.
- [x] Identify likely root causes and smallest implementation lanes.
- [x] Finalize this plan with diagnostic evidence and blockers.
- [x] Loaded Avalonia guidance for UI-thread/headless test work before implementation.
- [x] Added `Directory.Build.rsp` with `-m:1` so the documented fast-test command uses one MSBuild node and avoids shared output races.
- [x] Replaced per-test `HeadlessUnitTestSession` churn with shared class-fixture sessions for Controls, DebugHost, and ZellijSampleHost headless test classes.
- [x] Avoided per-test headless cleanup dispatch after Controls validation showed cleanup can re-enter headless initialization; fixture disposal owns session teardown.
- [x] Found with VSTest blame-hang that `PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard` left a pane operation guard set before close; reset it before closing so shared headless sessions do not retain a blocked window.
- [x] Fixed `RuntimeDiscoversChildSessionsFromSubtaskParts` to wait for the asserted child-session capabilities projection instead of only waiting for the transcript part.
- [x] Replaced the named-mutex testhost process lock with a file lock so release is not tied to the module-initializer thread.
- [x] Updated `docs/playbooks/test-selection.md` so future agents keep using the default fast-test command and understand the response-file serialization.
- [x] Independent review accepted the implementation with no blocking findings, no fake behavior, and only an optional wording clarification for `Directory.Build.rsp` scope.
- [x] Independent validation passed `git diff --check`, conflict-marker scan, five consecutive default fast-suite runs, and one focused ZellijSampleHost fast-suite run.
- [x] Handoff lane verified the assigned task worktree and branch before staging a local task-branch commit.

## Diagnostic Command Ledger

| # | Command | Result | Evidence |
| ---: | --- | --- | --- |
| 1 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | failed | Build/test run failed before all projects completed. `OpenCodeAvalonia.Core.Tests` passed `15`, `OpenCodeAvalonia.LspBroker.Tests` passed `13`, `OpenCodeAvalonia.Runtime.Tests` passed `367`, `OpenCodeAvalonia.Controls.Tests` passed `239`. MSBuild failed `OpenCodeAvalonia.Runtime.csproj` with `MSB4018 GenerateDepsFile`: `The process cannot access the file 'src/OpenCodeAvalonia.Runtime/bin/Debug/net10.0/OpenCodeAvalonia.Runtime.deps.json' because it is being used by another process.` |
| 2 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | failed | `OpenCodeAvalonia.Core.Tests` passed `15`, `OpenCodeAvalonia.LspBroker.Tests` passed `13`, `OpenCodeAvalonia.Runtime.Tests` passed `367`, `OpenCodeAvalonia.DebugHost.Tests` passed `25`. `OpenCodeAvalonia.Controls.Tests` failed `1`, passed `238`. `OpenCodeAvalonia.ZellijSampleHost.Tests` failed `15`, passed `117`. Failure class: `System.InvalidOperationException : The calling thread cannot access this object because a different thread owns it.` |
| 3 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | passed | All fast projects passed: Core `15`, LspBroker `13`, Runtime `367`, Controls `239`, DebugHost `25`, ZellijSampleHost `132`. |
| 4 | `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.SubmittingPromptStatusIgnoresSyntheticOriginalPromptTailUntilRealPromptArrives"` | passed | Exact rerun passed `1` matching test; nonmatching projects reported no matching tests. |
| 5 | `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.CloseSaveFailureShowsModalAndKeepsWindowOpenWithoutOverwriting"` | passed | Exact rerun passed `1` matching test; nonmatching projects reported no matching tests. |
| 6 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | passed | Serialized MSBuild/test-target variant passed all fast projects: Core `15`, Runtime `367`, Controls `239`, DebugHost `25`, ZellijSampleHost `132`, LspBroker `13`. |
| 7 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | failed | Serialized variant still failed `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces`; Controls failed `1`, passed `238`. Runtime, DebugHost, ZellijSampleHost, Core, and LspBroker passed. Failure class: Avalonia dispatcher/thread ownership during `AvaloniaHeadlessPlatform.Initialize`. |
| 8 | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` | passed | Controls project alone passed `239`. |
| 9 | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` | passed | Controls project alone passed `239` again. |
| 10 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` | failed | ZellijSampleHost project alone failed `14`, passed `118`. Same Avalonia dispatcher/thread ownership failure, mostly while constructing `MainWindow` and adding pane controls. |
| 11 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose"` | passed | Exact first-failing Zellij test from command #10 passed `1` in isolation. |
| 12 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~PaneToolbarDetailLongWorkspacePathStaysInsideSessionMenu|FullyQualifiedName~PaneWorkspaceMenuActionDismissesSessionFlyoutBeforeDialogOpens|FullyQualifiedName~HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose"` | passed | Focused nearby Zellij flyout/window sequence passed `3`; the project-level failure appears accumulated/process-lifetime related, not a simple local ordering pair. |

No diagnostic command timed out. Each command used a `600000ms` tool timeout.

## Suspect Tests And Evidence

Build/output race evidence:

- Command #1 failed in `src/OpenCodeAvalonia.Runtime/OpenCodeAvalonia.Runtime.csproj` with `MSB4018 GenerateDepsFile` writing `src/OpenCodeAvalonia.Runtime/bin/Debug/net10.0/OpenCodeAvalonia.Runtime.deps.json` while another process held it.
- The solution includes product, sample, tool, and test projects, including `OpenCodeAvalonia.Runtime` at `OpenCodeAvalonia.sln:10`, `OpenCodeAvalonia.Controls` at `OpenCodeAvalonia.sln:12`, sample projects at `OpenCodeAvalonia.sln:18` and `OpenCodeAvalonia.sln:30`, and test projects at `OpenCodeAvalonia.sln:22-40`.
- Test projects reference the same product/sample projects that are also solution roots. Examples: `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj:28`, `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj:26`, `tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj:27`, and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj:28`.
- DebugHost and ZellijSampleHost test references pass `AdditionalProperties="OpenCodeAvaloniaEnsureDevSidecar=false"` at `tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj:27` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj:28`, while the sample projects themselves default `OpenCodeAvaloniaEnsureDevSidecar` to `true` at `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj:9` and `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj:9`. This gives MSBuild multiple project instances that can converge on the same output paths during solution-level test builds.

Avalonia Headless dispatcher/session evidence:

- Commands #2, #7, and #10 failed with `System.InvalidOperationException : The calling thread cannot access this object because a different thread owns it.`
- Controls command #2 failure: `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.SubmittingPromptStatusIgnoresSyntheticOriginalPromptTailUntilRealPromptArrives` failed at `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs:449` during `Avalonia.Headless.HeadlessUnitTestSession.EnsureIsolatedApplication` and `AvaloniaHeadlessPlatform.Initialize`.
- Controls command #7 failure: `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces` failed at `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs:345` during `Avalonia.Headless.HeadlessUnitTestSession.EnsureIsolatedApplication` and `AvaloniaHeadlessPlatform.Initialize`.
- Zellij command #10 failed inside `OpenCodeAvalonia.ZellijSampleHost.MainWindow.BuildResolvedNode` at `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1231`, called from `RenderActiveTab` at `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1066` and `MainWindow` construction at `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:166`.
- Representative Zellij command #10 failures included `HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:4041-4043`, `PaneStartupAutosavePersistsExactSessionBindingWithoutClose` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:625-627`, `PaneWorkspaceBrowseStartsFromEditedExistingPathAndFallsBackToHome` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:3396-3398`, `RemoveWorkspaceBlocksInProgressPanesAndShutdownFailures` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:2908-2910`, `PaneResetAutosaveClearsRestoredSessionBindingAfterActiveSessionClears` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:649-651`, `LayoutSelectorShowsImportedLayoutsAndDisabledInvalidOptionsWithReasons` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:2353-2355`, `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:1474-1476`, and `WindowCloseBlocksPendingPanesAndThenShutsDownStartedHiddenPanes` at `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:4192-4194`.
- Controls, ZellijSampleHost, DebugHost, and Runtime test assemblies already disable xUnit intra-assembly parallelization with `[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]`; examples are `tests/OpenCodeAvalonia.Controls.Tests/AssemblyInfo.cs:1` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/AssemblyInfo.cs:1`.
- Controls and ZellijSampleHost still create and dispose a new `HeadlessUnitTestSession` per test instance: `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs:22-28` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:18-28`.
- Headless test apps use Fluent theme/style resources: `tests/OpenCodeAvalonia.Controls.Tests/HeadlessTestApp.cs:10-18` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/HeadlessZellijSampleHostTestApp.cs:10-22`. The failing stacks go through Avalonia styling/animation/media-context code, so repeated session lifetime plus style/animation infrastructure is the leading suspect.

## Likely Root Causes

- The default solution-level fast command can build the same referenced projects concurrently into the same `bin/Debug/net10.0` output paths. This causes intermittent MSBuild `GenerateDepsFile` file-lock failures. `-m:1` suppressed this specific race in the observed runs but is not a complete fast-suite reliability fix because Avalonia Headless failures still occurred.
- Avalonia Headless tests are not stable across many per-test `HeadlessUnitTestSession.StartNew(...)/Dispose()` cycles. Failures happen during headless platform initialization or while attaching controls/styles to the logical tree, and exact failing tests pass in isolation. This points to process-lifetime UI dispatcher/render-loop/media-context state leaking or being reused across per-test sessions, not to a specific product assertion.
- ZellijSampleHost has the strongest reproduction because it creates many `MainWindow` instances with Fluent theme and sample chrome styles in one test process. Once the dispatcher/session state is contaminated, many later window-construction tests fail with the same stack.
- The existing `GlobalTestHostLock` at `tests/OpenCodeAvalonia.Testing/GlobalTestHostLock.cs:12-25` may serialize whole testhost processes after module initialization, but it cannot prevent solution build/output races and does not address repeated headless-session creation inside one testhost process.

## Implementation Decisions

- Keep the documented fast command unchanged and add repo-local `Directory.Build.rsp` with `-m:1`, so command-line MSBuild invocations launched under this repo use one MSBuild node without requiring agents to remember an extra argument.
- Keep headless stabilization in test infrastructure only: use one `HeadlessUnitTestSession` per headless test class fixture for Controls, DebugHost, and ZellijSampleHost instead of creating/disposing Avalonia Headless for every test instance.
- Do not dispatch generic per-test cleanup through the shared headless session. Controls validation showed cleanup dispatch can itself re-enter headless platform initialization; tests remain responsible for closing windows they create, and fixture disposal owns session teardown.
- Replace the cross-testhost named `Mutex` with a file lock because `Mutex.ReleaseMutex()` is thread-affine and can crash when the module initializer acquires on one thread and `ProcessExit` releases on another.
- Fix test races exposed during validation instead of quarantining tests: reset the Zellij pane operation guard before closing the test window, and wait for the Runtime child-session capability projection that the test asserts.

## Implementation Command Ledger

| # | Command | Result | Evidence |
| ---: | --- | --- | --- |
| I1 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` | timed out | First shared-session attempt with generic close cleanup exceeded `600000ms`; cleanup design was rejected. |
| I2 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceDefaultModelPersistsClearsAndToleratesMalformedOptionalState" --logger "console;verbosity=detailed"` | failed | Test body passed, then testhost crashed on `GlobalTestHostLock.Release` with `Object synchronization method was called from an unsynchronized block of code`; led to file-lock replacement. |
| I3 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" --blame-hang --blame-hang-timeout 2m --blame-hang-dump-type none --logger "console;verbosity=normal"` | failed | Blame-hang identified active test `PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard`; the test left `IsOperationInProgress` true before closing the window. |
| I4 | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` | passed | ZellijSampleHost fast suite passed `132` after shared session and stuck-window fix. |
| I5 | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` | passed | Controls fast suite passed `239` after shared session without per-test cleanup dispatch. |
| I6 | `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow"` | passed | DebugHost fast suite passed `25` after shared session without per-test cleanup dispatch. |
| I7 | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"` | passed | Runtime fast suite passed `367` after child-session wait fix. |
| I8 | `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeDiscoversChildSessionsFromSubtaskParts"` | passed | Exact Runtime rerun passed `1`; nonmatching projects reported no matching tests. |
| I9 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | failed | First full fast-suite run after headless fixes exposed `RuntimeDiscoversChildSessionsFromSubtaskParts`; exact rerun passed, then the test wait was fixed. |
| I10 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | passed | Full fast suite passed: Core `15`, LspBroker `13`, Runtime `367`, Controls `239`, DebugHost `25`, ZellijSampleHost `132`. |
| I11 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | passed | Second consecutive full fast-suite pass with the same project counts. |
| I12 | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | passed | Third consecutive full fast-suite pass with the same project counts. |

## Independent Review And Validation Evidence

- Independent review verdict: accepted; no blocking findings, no fake behavior, and no required code changes. The only optional recommendation was clarifying that `Directory.Build.rsp` serializes command-line MSBuild invocations under the repo, not only solution-level builds/tests.
- Independent validation verdict: validated.
- `git diff --check`: passed.
- Conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed five consecutive runs.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"`: passed.
- Final independent validation status showed only expected task changes and no visible generated artifacts.

## Recommended Implementation Lanes

- Lane 1: Make the fast-suite build/test route deterministic. Either change the documented fast command and helper route to build once with a single MSBuild node and then test without rebuilding, or introduce a repo-owned fast-test script that runs the six test projects in a deterministic order with `--no-build` after a clean build. Validate against the default user-facing command expectation before changing `AGENTS.md` or `docs/playbooks/test-selection.md`.
- Lane 2: Stabilize Avalonia Headless session lifetime. Replace per-test `HeadlessUnitTestSession` fields in headless assemblies with a shared assembly/collection fixture or another repo-local test host abstraction that owns one stable UI dispatcher/session per test process, drains UI jobs after each test, and closes tracked windows/flyouts. Start with `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` because it reproduces alone, then apply the same pattern to `tests/OpenCodeAvalonia.Controls.Tests` and `tests/OpenCodeAvalonia.DebugHost.Tests` if validated.
- Lane 3: Add a focused reliability validation gate after implementation. Minimum proof should include repeated `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` runs plus repeated `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` runs. A stronger target is 5 to 10 consecutive fast-suite passes after the implementation point, with exact failures rerun by fully qualified name if any occur.
- Lane 4: Audit test cleanup only after the session-lifetime fix. If shared-session stabilization is insufficient, inspect tests that open flyouts, context menus, dialogs, or windows and convert them to `try/finally` cleanup plus UI dispatcher drain. Avoid quarantining, skipping, retagging, or deleting flaky tests.

## Manual Blocker And Bypass Ledger

- No manual blocker, unavailable credential, external mutation, fake shim, placeholder, temporary API, or bypass has been used.
- GUI/app launch validation is out of scope and was not run.
- DevTools setup/migration was out of scope and was not performed.
- Blame-hang generated ignored `TestResults` attachments during diagnosis; no durable artifact or blocker remains in tracked status.
- Reliability evidence includes three consecutive implementation-lane passing runs and five consecutive independent validation-lane passing runs of the exact default fast-suite command after the final implementation point.
- No independent validation blocker remains for local task-branch handoff.
