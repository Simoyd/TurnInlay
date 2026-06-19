# Fast/Slow Test Boundary And Reliability Hardening Plan

## Scope

- Implementation lane for reclassifying tests so the documented fast suite (`Speed!=Slow`) contains only fast tests and the documented slow/SOL suite (`Speed=Slow`) owns slow/live/layout-heavy tests.
- Harden known transient fast-suite and headless/runtime test infrastructure issues with test-only changes unless a real product bug is proven.
- Original implementation-lane scope assigned final full fast/slow suite proof to a later validation lane; that later sidecar-aware slow-helper proof and fast-suite regression proof are now recorded in this plan.

## Current Completion Status

- Final review blocker resolved in this plan: the sidecar-aware slow helper, broad fast-suite regression, and `git diff --check` evidence are recorded below.
- The full unfiltered suite remains not run and is not claimed.
- No current manual/runtime sidecar validation blocker remains for the requested fast/slow boundary handoff; future reruns can still be blocked by missing Git/Bun/package/cache/network, unsupported RID, submodule/gitlink mismatch, or a missing/non-executable app-local artifact.

## Constraints

- Work only in `/home/operator/source/repos/worktrees/fast-slow-tests` on branch `ai/fast-slow-tests`.
- This plan-only follow-up must not stage, commit, push, merge, or clean up. The earlier no-final-handoff-commit wording was a lane constraint, not a remaining proof blocker.
- Do not launch interactive GUI apps.
- Treat `SOL` as the documented slow suite (`Speed=Slow`); `Risk=<area>` remains a separate focused-validation trait.

## Done Ledger

- [x] Read `AGENTS.md`, loaded `worktree-flow`, created exclusive dynamic task worktree from fetched `origin/dev`, and verified task worktree state.
- [x] Loaded Avalonia rules before touching Avalonia headless test code.
- [x] Read `docs/playbooks/test-selection.md` and first-pass inspected target runtime/control test files and shared fixtures.
- [x] Apply classification corrections with rationale.
- [x] Apply reliability hardening with test-only/product-code status recorded.
- [x] Update validation documentation where command serialization guidance is inconsistent.
- [x] Original implementation lane ran targeted validation only; later validation-lane proof is now recorded below.
- [x] Original implementation lane reported lane state without push/merge/cleanup/commit; this is not a remaining blocker to handoff.
- [x] Follow-up review blocker fixed: runtime smoke sidecar state isolation now uses a versioned per-test runtime storage root/sidecar-state root instead of relying on an inherited process environment variable.
- [x] Earlier validation-lane result recorded: broad fast suite passed twice; SOL/slow suite was blocked by missing runtime sidecar artifact configuration before the sidecar-aware helper fixes and final helper pass.
- [x] Follow-up targeted compile validation passed after the isolation fix.
- [x] Follow-up transient runtime fast-suite failure root cause fixed with deterministic global-hub diagnostic synchronization and valid fake SSE payloads.
- [x] Follow-up transient Zellij SampleHost fast-suite failure root cause fixed with deterministic reset-operation completion and shell-state autosave drain before persisted-state assertion.
- [x] Follow-up default shell-state recovery fast-suite failure root cause fixed with test-local autosave-loop flushing instead of unsynchronized direct test save.
- [x] Follow-up sidecar-aware slow-suite route added: `scripts/run-slow-tests-with-sidecar.sh` builds DebugHost without launching it, verifies the current-RID app-local sidecar, sets `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, disables dev source launch, and runs the slow-suite filter.
- [x] Follow-up docs updated in `AGENTS.md`, `docs/playbooks/test-selection.md`, and `docs/playbooks/agent-workflow-scripts.md` so normal all-slow/`Risk=RuntimeSidecar` validation uses the sidecar-aware route and records provisioning side effects/blockers.
- [x] Follow-up slow-suite helper RID normalization fixed: distro-specific Linux .NET RIDs such as `ubuntu.24.04-x64` now resolve to the portable sidecar artifact RID (`linux-x64`/`linux-arm64`) used by SidecarEnsure and the runtime resolver.
- [x] Follow-up slow-suite helper Bun discovery fixed: when `bun` is not on non-interactive WSL `PATH`, the helper probes common user/system install locations, exports the discovered Bun directory to `PATH`, and still fails closed if Bun is truly unavailable.
- [x] Follow-up slow-suite helper Bun PATH propagation fixed: fallback Bun discovery now updates the helper's parent shell environment before `dotnet build`, and dry-run reports the effective provisioning `PATH` lookup for Bun.
- [x] Follow-up live runtime provider-request smoke failure root cause fixed: fake-provider config now lives in the isolated sidecar config root instead of scrubbed/conflicting inherited `OPENCODE_CONFIG_CONTENT`, and the 7 previously failing provider-request runtime slow tests passed through the sidecar-aware helper filter.
- [x] Final sidecar-aware slow-helper validation passed: `bash scripts/run-slow-tests-with-sidecar.sh` completed in ~195.44s, verified the real app-local artifact under `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, exported `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to that native directory, and reported Runtime slow `Passed: 14` plus Controls slow `Passed: 19`.
- [x] Final broad fast-suite regression passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` completed in ~210.60s with 1512 fast tests.
- [x] Final docs hygiene passed: `git diff --check`; no generated tracked changes beyond intended files were reported.

## Manual Blocker And Bypass Ledger

- Final broad fast/slow suite proof: originally out of the implementation lane; later validation proof is now recorded as passed for the documented fast suite and the sidecar-aware slow helper.
- Interactive GUI/manual UI validation: not authorized and not applicable to this test-classification/hardening lane.
- Live current-RID sidecar artifact availability: resolved for the final helper run; it verified `/home/operator/source/repos/worktrees/fast-slow-tests/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` and set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to the native directory. Earlier missing-artifact and Bun/PATH failures remain historical evidence, not current blockers.
- Live current-RID sidecar artifact provisioning side effects: the helper intentionally builds DebugHost and may initialize/update `upstream/opencode`, require Git/Bun/package/cache availability, run Bun install/build work, write normal build/test outputs, populate `artifacts/opencode-sidecars/...`, and produce the DebugHost app-local `runtimes/<portable-artifact-rid>/native` sidecar. Missing tools/cache/network, unsupported RID, submodule/gitlink mismatch, or missing/non-executable app-local artifact remain blockers for future reruns, not for the now-recorded final proof.
- Full unfiltered suite: not run in this lane or the reported validation lanes; no full-unfiltered result is claimed.

## Evidence Notes

- Documented fast command: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Documented slow convention: `[Trait("Speed", "Slow")]`.
- Focused risk traits are not inherently slow; keep fast risk tests in the fast suite unless their measured/obvious cost requires `Speed=Slow`.
- Reclassified to fast: `ControlShowsThinRichSurfacesAndRespectsToggles` (focused rich-surface toggle proof; targeted run completed in under one second before retag) and `CurrentRidUsesForkReleaseMetadata` (metadata/URI assertion only, no sidecar launch).
- Reclassified to slow: `LongMessageCopyActionSticksToTranscriptViewportUntilMessageBottomScrollsOff`, `TranscriptSelectableTextPointerFocusDoesNotChangeOffBottomOffset`, and `TaskProgressPanelLayoutChangesPreserveTranscriptScrollMode` because they exercise transcript-scroll pointer/viewport/large-layout mechanics and belong with `Risk=TranscriptScroll` slow/SOL proof.
- Reliability hardening is test-only: deterministic headless close/drain for touched control tests, deterministic global-event diagnostic waits instead of fixed sleeps, per-test versioned runtime storage roots that resolve to dedicated `sidecar-state` roots for live runtime smoke sidecar launches/probes, `GlobalTestHostLock` acquisition timeout diagnostics, and serialized risk/full suite docs commands in `AGENTS.md`/`docs/playbooks/test-selection.md`.
- Targeted validation passed:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlShowsThinRichSurfacesAndRespectsToggles|FullyQualifiedName~LongMessageCopyActionSticksToTranscriptViewportUntilMessageBottomScrollsOff|FullyQualifiedName~TaskProgressPanelLayoutChangesPreserveTranscriptScrollMode|FullyQualifiedName~TranscriptSelectableTextPointerFocusDoesNotChangeOffBottomOffset" -m:1`
  - `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CurrentRidUsesForkReleaseMetadata|FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch" -m:1`
- Hygiene validation passed: `git diff --check`; changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"`.
- Live `Risk=RuntimeSidecar` execution was not run in the original implementation lane; later sidecar-aware slow-helper validation is recorded below.
- Earlier validation-lane result to carry forward as historical context:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed twice.
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed=Slow" -m:1` was blocked by missing `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.
  - Controls slow/SOL validation passed.
  - Runtime smoke failures in the slow/SOL lane all required the missing sidecar artifact configuration.
  - Full unfiltered suite was not run.
- Final validation-lane result to carry forward:
  - `bash scripts/run-slow-tests-with-sidecar.sh` passed in ~195.44s.
  - The helper verified the real app-local artifact `/home/operator/source/repos/worktrees/fast-slow-tests/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` and set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to `/home/operator/source/repos/worktrees/fast-slow-tests/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`.
  - Slow-suite results under the helper: Runtime slow `Passed: 14`; Controls slow `Passed: 19`.
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed in ~210.60s with 1512 fast tests.
  - `git diff --check` passed; no generated tracked changes beyond intended files were reported.
  - Full unfiltered suite was not run.
- Follow-up blocker-fix validation passed:
  - `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CurrentRidUsesForkReleaseMetadata" -m:1`
  - `git diff --check`
- Follow-up transient runtime failure evidence:
  - Failing broad fast-suite test: `OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch` timed out in the validation lane, while an exact rerun passed, proving an order/timing-sensitive test.
  - Root cause: the test pushed malformed `message.updated` fake events whose `info` object lacked required message fields. The runtime accepted the authoritative `sessionID`, then the session handler threw while parsing the incomplete message metadata, causing a shared-global-stream reconnect. The old assertions then relied on reconnect/refresh timing plus snapshot polling rather than the intended fanout delivery event.
  - Fix: replaced those fake `message.updated` payloads with valid `session.compacted` global events that exercise the same authoritative-session-id same-directory and directory-mismatch fanout path without malformed message parsing, and added a test-local `GlobalHubDiagnosticProbe` that subscribes to the shared hub diagnostics before each push and awaits exact `delivered`, `delivered-session-id-directory-mismatch`, and `missing-session-id` diagnostics. This keeps the assertion on product-observed hub delivery and removes sleeps/polling from the fanout proof.
  - Product code change: none; this was a test payload/synchronization defect, not a runtime ordering bug.
  - Targeted validation passed: one exact run of `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch" -m:1 --logger "console;verbosity=minimal"`, followed by 20 consecutive exact reruns with the same command in a shell loop.
- Follow-up transient Zellij SampleHost failure evidence:
  - Failing broad fast-suite test: `ZellijSampleHostTests.PaneTabDefaultResetButtonClearsOverrideAndPersistedOverrideState` failed once with the persisted pane override still pointing at the test temp override workspace, while an exact rerun passed, proving an order/isolation-sensitive persistence assertion.
  - Root cause: the test clicked the async reset button, waited only for the in-memory override fields to clear, then synchronously overwrote the configured state file with `SaveShellStateForTesting`. A previous immediate background autosave from the earlier pane retarget could still be in flight with the old override snapshot and could win the final file write under slower broad-suite scheduling.
  - Fix: keep the button-path proof, but wait until the reset workspace operation is complete (`!IsOperationInProgress`) and the applied/control workspace paths are retargeted to the tab default, then drain the real shell-state autosave with `FlushShellStateAutosaveForTestingAsync` before reading the configured state file. This validates persisted behavior through the same autosave path and removes the manual write/in-flight autosave race without sleeps or fake shims.
  - Product/sample code change: none; this was a test synchronization defect, not a sample-host behavior bug.
  - Targeted validation passed: one exact run of `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~PaneTabDefaultResetButtonClearsOverrideAndPersistedOverrideState" -m:1 --logger "console;verbosity=minimal"`, followed by 20 consecutive exact reruns with the same command in a shell loop; `git diff --check` also passed.
- Follow-up default shell-state recovery failure evidence:
  - Failing broad fast-suite test: `ZellijSampleHostTests.DefaultShellStatePersistsAndRecoveredStateWinsOverLaterDefaultWorkspace` first failed with an Avalonia UI-thread ownership exception at the dispatch boundary and then failed on exact rerun with `IOException` from `ZellijSampleShellStateStore.Save` because `shell-state.json` already existed during a new-target move.
  - Root cause: the test toggled workspace header placement, which marks shell state dirty and starts the real debounced autosave timer, then performed a direct synchronous `SaveShellStateForTesting` to the same configured path. Under slower broad-suite scheduling the timer/background save loop could enter `ZellijSampleShellStateStore.Save` while the direct test save was also writing the first state file; the losing writer observed a missing target before the other move completed and then failed at `File.Move(..., overwrite: false)`. The UI-thread ownership failure was the same leaked asynchronous save/dispatcher continuation class: test code bypassed the window's UI-thread save loop and could leave stale work crossing the per-test headless dispatcher boundary.
  - Fix: keep the same behavior proof but persist through `FlushShellStateAutosaveForTestingAsync`, which runs on the Avalonia UI thread, stops the autosave timer, forces a snapshot through the window's serialized save loop, and waits for the background write to finish before constructing the recovery window. This removes the race without sleeps, fake shims, or broadening the test.
  - Product/sample code change: none; this was a test synchronization defect caused by using a test-only direct save helper concurrently with the sample host's real autosave path. The product close/autosave paths already go through the serialized save loop and configured state-path lock.
  - Targeted validation passed: one exact run of `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~DefaultShellStatePersistsAndRecoveredStateWinsOverLaterDefaultWorkspace" -m:1 --logger "console;verbosity=minimal"`, followed by 20 consecutive exact reruns with the same command in a shell loop; `git diff --check` also passed.
- Follow-up sidecar-aware slow-suite integration evidence:
  - Helper added: `scripts/run-slow-tests-with-sidecar.sh`.
  - Helper RID resolution: reads `RID:` from `dotnet --info`, normalizes distro-specific Linux RIDs such as `ubuntu.24.04-x64` to the portable sidecar artifact RID (`linux-x64`/`linux-arm64`) used by SidecarEnsure/runtime resolver, with a narrow `uname` portable OS/architecture fallback. Supported current-RID artifact names are `opencode` for Linux/macOS and `opencode.exe` for Windows.
  - Helper artifact verification: after a DebugHost build with sidecar ensure enabled, it checks `samples/OpenCodeAvalonia.DebugHost/bin/<Configuration>/net10.0/runtimes/<portable-artifact-rid>/native` exists, verifies the expected executable exists, and requires executable permission for non-Windows RIDs before exporting `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to the native directory.
  - Product/sample behavior code change: none. DebugHost project behavior is reused as-is; the new script builds it but does not launch it.
  - Initial helper implementation validation was light script/docs hygiene only; broad/live slow-suite proof was later completed by the final helper run recorded below.
  - Light validation passed: `bash -n scripts/run-slow-tests-with-sidecar.sh`; `bash scripts/run-slow-tests-with-sidecar.sh --help`; `git diff --check`; changed-file conflict marker scan with `rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` over the edited docs/script files.
  - Follow-up RID-normalization validation passed: `bash -n scripts/run-slow-tests-with-sidecar.sh`; `bash scripts/run-slow-tests-with-sidecar.sh --help`; `bash scripts/run-slow-tests-with-sidecar.sh --dry-run`; `bash scripts/run-slow-tests-with-sidecar.sh --runtime-identifier ubuntu.24.04-x64 --dry-run`; `git diff --check`; changed-file conflict marker scan with `rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` over the edited docs/script files.
  - Historical live helper validation blocker: `bash scripts/run-slow-tests-with-sidecar.sh` normalized `.NET RID ubuntu.24.04-x64` to sidecar artifact RID `linux-x64` and started DebugHost/SidecarEnsure provisioning, including `upstream/opencode` initialization, but stopped before tests because `bun` was not available on `PATH`; exact sidecar ensure blocker was `[OpenCode dev sidecar] Required tool 'bun' was not found. Install it or set PATH so the DebugHost can build the repo-recorded OpenCode dev sidecar.` A follow-up `git diff --check` passed, and no new tracked generated changes were visible. This was resolved by the Bun discovery/PATH propagation fixes and final helper pass.
- Follow-up Bun discovery evidence:
  - Helper now resolves Bun by honoring existing `PATH` first, then checking `$BUN_INSTALL/bin/bun`, `$HOME/.bun/bin/bun`, `$HOME/.local/share/bun/bin/bun`, `/usr/local/bin/bun`, and `/opt/bun/bin/bun`. When a fallback executable is found, its directory is prepended to `PATH` for the DebugHost/SidecarEnsure build.
  - Dry-run reports the resolved Bun executable so validation lanes can prove the fallback without running the full slow suite.
  - Light validation passed: `bash -n scripts/run-slow-tests-with-sidecar.sh`; `bash scripts/run-slow-tests-with-sidecar.sh --help`; `bash scripts/run-slow-tests-with-sidecar.sh --dry-run` (reported `Resolved Bun executable=/home/operator/.bun/bin/bun`); `bash scripts/run-slow-tests-with-sidecar.sh --runtime-identifier ubuntu.24.04-x64 --dry-run`; `git diff --check`; changed-file conflict marker scan with `rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` over edited docs/script files.
- Follow-up Bun PATH propagation evidence:
  - Root cause: the helper called `ensure_bun_on_path` through command substitution (`bun_executable="$(ensure_bun_on_path)"`), so the function's `export PATH=...` ran in the command-substitution subshell. The parent helper still printed `Using Bun executable: /home/operator/.bun/bin/bun`, but `dotnet build` inherited the unmodified parent `PATH`; SidecarEnsure then read `PATH` with `Environment.GetEnvironmentVariable("PATH")` and failed closed with required tool `bun` missing.
  - Fix: `ensure_bun_on_path` now assigns the resolved executable to the parent-shell `bun_executable` variable and is invoked directly, so the fallback directory is exported in the same shell that starts `dotnet build`. Dry-run also prints `Effective provisioning PATH bun=...` using the post-export lookup.
  - Light validation passed: `bash -n scripts/run-slow-tests-with-sidecar.sh`; `bash scripts/run-slow-tests-with-sidecar.sh --help`; `PATH=/usr/bin:/bin bash scripts/run-slow-tests-with-sidecar.sh --dry-run` (reported `Resolved Bun executable=/home/operator/.bun/bin/bun` and `Effective provisioning PATH bun=/home/operator/.bun/bin/bun`); `PATH=/usr/bin:/bin bash scripts/run-slow-tests-with-sidecar.sh --runtime-identifier ubuntu.24.04-x64 --dry-run` (same Bun effective-PATH proof); `git diff --check`; changed-file conflict-marker scan over edited files.
  - Narrow provisioning preflight was not run: the helper has no provision-only mode, and running the build/provision path can initialize/update `upstream/opencode`, build the sidecar, and write sidecar artifacts. Full live provisioning and slow-suite proof were later covered by the final helper pass recorded below.
- Follow-up live provider-request smoke failure evidence:
  - Failing live helper result: the helper successfully found Bun, provisioned the real `1.16.2-avalonia.dev` sidecar, verified `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=/home/operator/source/repos/worktrees/fast-slow-tests/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`, then all 7 provider-request runtime slow tests timed out with `Captured 0 request(s)`.
  - Root cause: the sidecar process is intentionally launched with `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` for state isolation, and both the .NET launcher and upstream sidecar reject/scrub conflicting inherited config variables such as `OPENCODE_CONFIG_CONTENT`/`OPENCODE_CONFIG`. The tests wrote fake-provider configuration only to inherited `OPENCODE_CONFIG_CONTENT`, so the isolated real sidecar started without the test provider config and never sent OpenAI-compatible provider requests to the capture server.
  - Fix: provider-request smoke tests now write `opencode.json` into the per-test isolated sidecar config directory (`<environmentRoot>/sidecar-state/config/opencode.json`) and explicitly clear inherited `OPENCODE_CONFIG_CONTENT`; this preserves the live sidecar proof, keeps project config disabled, and avoids fake shims or weakened request assertions.
  - Product code change: none; this was a test/environment-isolation fixture defect, not a runtime product bug. The product launcher and fork-sidecar conflict scrub are required isolation behavior.
  - Targeted helper validation passed: `bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~CustomSidecarArtifactExposesAuthoritativeTurnBoundaries|FullyQualifiedName~CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach|FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly|FullyQualifiedName~CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider|FullyQualifiedName~CustomSidecarArtifactAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt|FullyQualifiedName~CustomSidecarArtifactAcceptsActiveRunPromptFollowUpWithFakeProvider|FullyQualifiedName~CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider" -- --logger "console;verbosity=minimal"` provisioned/verified the app-local sidecar and reported Runtime.Tests `Passed: 7, Failed: 0`.
- Final full sidecar-aware slow-helper and fast-suite evidence:
  - `bash scripts/run-slow-tests-with-sidecar.sh` passed in ~195.44s, verified the real app-local artifact `/home/operator/source/repos/worktrees/fast-slow-tests/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to `/home/operator/source/repos/worktrees/fast-slow-tests/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`, and reported Runtime slow `Passed: 14` plus Controls slow `Passed: 19`.
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed in ~210.60s with 1512 fast tests.
  - `git diff --check` passed; no generated tracked changes beyond intended files were reported.
  - Full unfiltered suite was not run and is not claimed.
