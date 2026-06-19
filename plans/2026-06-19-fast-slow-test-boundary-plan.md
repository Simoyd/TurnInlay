# Fast/Slow Test Boundary And Reliability Hardening Plan

## Scope

- Implementation lane for reclassifying tests so the documented fast suite (`Speed!=Slow`) contains only fast tests and the documented slow/SOL suite (`Speed=Slow`) owns slow/live/layout-heavy tests.
- Harden known transient fast-suite and headless/runtime test infrastructure issues with test-only changes unless a real product bug is proven.
- Final full fast/slow suite proof is explicitly assigned to a later validation lane.

## Constraints

- Work only in `/home/operator/source/repos/worktrees/fast-slow-tests` on branch `ai/fast-slow-tests`.
- Do not push, merge, clean up, or create the final handoff commit.
- Do not launch interactive GUI apps.
- Treat `SOL` as the documented slow suite (`Speed=Slow`); `Risk=<area>` remains a separate focused-validation trait.

## Done Ledger

- [x] Read `AGENTS.md`, loaded `worktree-flow`, created exclusive dynamic task worktree from fetched `origin/dev`, and verified task worktree state.
- [x] Loaded Avalonia rules before touching Avalonia headless test code.
- [x] Read `docs/playbooks/test-selection.md` and first-pass inspected target runtime/control test files and shared fixtures.
- [x] Apply classification corrections with rationale.
- [x] Apply reliability hardening with test-only/product-code status recorded.
- [x] Update validation documentation where command serialization guidance is inconsistent.
- [x] Run targeted validation only; final suite proof remains for the validation lane.
- [x] Report final lane state without push/merge/cleanup/commit.
- [x] Follow-up review blocker fixed: runtime smoke sidecar state isolation now uses a versioned per-test runtime storage root/sidecar-state root instead of relying on an inherited process environment variable.
- [x] Actual validation-lane result recorded: broad fast suite passed twice; SOL/slow suite was blocked by missing runtime sidecar artifact configuration.
- [x] Follow-up targeted compile validation passed after the isolation fix.
- [x] Follow-up transient runtime fast-suite failure root cause fixed with deterministic global-hub diagnostic synchronization and valid fake SSE payloads.
- [x] Follow-up transient Zellij SampleHost fast-suite failure root cause fixed with deterministic reset-operation completion and shell-state autosave drain before persisted-state assertion.
- [x] Follow-up default shell-state recovery fast-suite failure root cause fixed with test-local autosave-loop flushing instead of unsynchronized direct test save.
- [x] Follow-up sidecar-aware slow-suite route added: `scripts/run-slow-tests-with-sidecar.sh` builds DebugHost without launching it, verifies the current-RID app-local sidecar, sets `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, disables dev source launch, and runs the slow-suite filter.
- [x] Follow-up docs updated in `AGENTS.md`, `docs/playbooks/test-selection.md`, and `docs/playbooks/agent-workflow-scripts.md` so normal all-slow/`Risk=RuntimeSidecar` validation uses the sidecar-aware route and records provisioning side effects/blockers.
- [x] Follow-up slow-suite helper RID normalization fixed: distro-specific Linux .NET RIDs such as `ubuntu.24.04-x64` now resolve to the portable sidecar artifact RID (`linux-x64`/`linux-arm64`) used by SidecarEnsure and the runtime resolver.

## Manual Blocker And Bypass Ledger

- Final broad fast/slow suite proof: intentionally out of this implementation lane per user/coordinator instruction; later validation lane owns it.
- Interactive GUI/manual UI validation: not authorized and not applicable to this test-classification/hardening lane.
- Live current-RID sidecar artifact availability: validation-lane slow/SOL execution was blocked because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was missing; runtime smoke failures in that run required the missing artifact. Do not substitute fake artifact proof.
- Live current-RID sidecar artifact provisioning side effects: the new helper intentionally builds DebugHost and may initialize/update `upstream/opencode`, require Git/Bun/package/cache availability, run Bun install/build work, write normal build/test outputs, populate `artifacts/opencode-sidecars/...`, and produce the DebugHost app-local `runtimes/<portable-artifact-rid>/native` sidecar. Missing tools/cache/network, unsupported RID, submodule/gitlink mismatch, or missing/non-executable app-local artifact remain blockers.
- Live sidecar-aware slow-suite proof: `bash scripts/run-slow-tests-with-sidecar.sh` normalized `.NET RID ubuntu.24.04-x64` to artifact RID `linux-x64` and reached DebugHost/SidecarEnsure provisioning, which initialized `upstream/opencode`, but build/provision/tests are blocked because required external tool `bun` is missing from `PATH`. Exact blocker: `[OpenCode dev sidecar] Required tool 'bun' was not found. Install it or set PATH so the DebugHost can build the repo-recorded OpenCode dev sidecar.`
- Full unfiltered suite: not run in this lane or the reported validation lane.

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
- Live `Risk=RuntimeSidecar` execution was not run in this lane because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is not set and final suite proof is assigned to a later validation lane.
- Actual validation-lane result to carry forward:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed twice.
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed=Slow" -m:1` was blocked by missing `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.
  - Controls slow/SOL validation passed.
  - Runtime smoke failures in the slow/SOL lane all required the missing sidecar artifact configuration.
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
  - Initial helper implementation validation was light script/docs hygiene only; broad/live slow-suite proof remained outstanding until the later live helper run below, which is blocked by missing Bun.
  - Light validation passed: `bash -n scripts/run-slow-tests-with-sidecar.sh`; `bash scripts/run-slow-tests-with-sidecar.sh --help`; `git diff --check`; changed-file conflict marker scan with `rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` over the edited docs/script files.
  - Follow-up RID-normalization validation passed: `bash -n scripts/run-slow-tests-with-sidecar.sh`; `bash scripts/run-slow-tests-with-sidecar.sh --help`; `bash scripts/run-slow-tests-with-sidecar.sh --dry-run`; `bash scripts/run-slow-tests-with-sidecar.sh --runtime-identifier ubuntu.24.04-x64 --dry-run`; `git diff --check`; changed-file conflict marker scan with `rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"` over the edited docs/script files.
  - Live helper validation blocked: `bash scripts/run-slow-tests-with-sidecar.sh` normalized `.NET RID ubuntu.24.04-x64` to sidecar artifact RID `linux-x64` and started DebugHost/SidecarEnsure provisioning, including `upstream/opencode` initialization, but stopped before tests because `bun` is not available on `PATH`; exact sidecar ensure blocker was `[OpenCode dev sidecar] Required tool 'bun' was not found. Install it or set PATH so the DebugHost can build the repo-recorded OpenCode dev sidecar.` A follow-up `git diff --check` passed, and no new tracked generated changes were visible.
