# Test Selection

This playbook records the current slow-test gating workflow for the measured local timing snapshot below.

The goal is faster iteration without hiding relevant regressions. Do not treat this as permission to skip risky coverage when the touched code can affect it.

Repository-owned watchdogs are part of the canonical routes. API/tool callers should still set their own execution timeout above the route deadline so the repository route can emit its stage identity, terminate its process group, and return the diagnostic status first.

## Traits

The currently measured slow tests are tagged with:

- `Speed=Slow`: excluded from the normal fast iteration command.
- `Risk=TranscriptScroll`: transcript scroll anchoring, bottom-locking, resize, and huge mixed transcript visual stress.
- `Risk=TranscriptRendering`: long transcript realization and stable StackPanel rendering.
- `Risk=RuntimeSidecar`: exact stamped-dev startup/create/stream/cancel smoke, immutable launch-ticket/provenance checks, and every runtime route/event seam that product code expects the supported sidecar to expose.
- `Risk=RuntimeWslLifecycle`: operator-owned, Windows-native, opt-in non-GUI managed WSL runner lifecycle proof using real `wsl.exe` plus launch-scoped fake sidecars; this is lifecycle proof only, not product sidecar artifact proof and is never agent-run through WSL interop.
- `Risk=RuntimeLifecycle`: long in-process runtime lifecycle/convergence cases that do not require the live sidecar artifact.
- `Risk=BuildIntegration`: real nested MSBuild evaluation of sample build/publish validation targets.
- `Risk=ControlRichSurface`: rich control capability/toggle surface rendering.

The retired V1 `Risk=RuntimeReconnect` group has no current native test members. Native same-route reconnect/fresh-baseline and terminal-failure checks are fast `NativeLifecycleActionTests`; select that family rather than reporting an empty old risk selection as proof.

## When Adding Or Retagging Tests

- Keep the default suite fast. Do not add `Speed=Slow` unless the test has a measured or obvious slow/runtime/UI-layout cost.
- Add exactly the matching `Risk=<area>` trait when a slow test protects a named risk group. If a test spans multiple risk groups, either tag all relevant risks or split the test so future agents can run focused validation honestly.
- Use `Risk=RuntimeSidecar` only for tests that need the supported runnable current-RID custom sidecar path or prove fail-closed behavior around that artifact. Fake-server tests for parser/control behavior should not be tagged as live artifact proof.
- Prefer behavior-focused test names that identify the expected contract, not the implementation helper being exercised.
- When retagging, update this playbook if the available risk groups or timing expectations change. Do not silently move coverage out of a risk group to make validation cheaper.

## Fast Iteration

Native V2 regressions are consolidated into `tests/OpenCodeAvalonia.Runtime.Tests`; there is no separate native test project. A bounded native fast check is `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeAvalonia.Runtime.Tests.Native&Speed!=Slow" -m:1` with the same 90-second no-dump supervision. This is supplemental, not the full canonical fast route. Native tool-fact tests retain the `OpenCodeToolPresentationFactParsingTests` family name.

The native clean break retires V1 fake servers/scenario implementations, not required product behavior. The [validation history](../architecture/2026-11-01-sidecar-validation-history.md) preserves the finite A–H mapping, bounded repairs and final integrated proof; [current state](../architecture/current-state.md) records remaining review, not an unfinished test migration. `NativeArtifactTests` owns context/recall, held-provider Stop/successor/shared lifecycle, direct permissions/Forms/actions and fresh/resumed/background child ownership/routed interactions. `NativeChildTests` adds deterministic race proof, not artifact substitution. Retained identity/provenance/resolver/provisioner cases still matter: 79 affected selected cases are not 79 live providers. Do not infer acceptance from counts alone. Task-bounded WSL QA sets `TMPDIR` under its assigned worktree's ignored `artifacts/`. Artifact fixtures scope `OPENCODE_CONFIG_PROJECT_DISABLE=true` and restore it afterward so nested temporary workspaces cannot discover the repository's real MCP integrations. This is test isolation, not product PureMode/configuration change.

E/deep-F artifact partials now add failed/interrupted compaction (`NativeCompactionArtifactTests.cs`), complete >80 MiB live/ordinary/selected HTTP bodies and multiple summaries (`NativeLargeBodyArtifactTests.cs`), and persisted retry recovery/cancellation/nonretryable failure (`NativeRetryArtifactTests.cs`). They still belong to `NativeArtifactTests` and `Risk=RuntimeSidecar`. `NativeHistoryTests`/`NativeRetryTests` own deterministic malformed-body, held-read, sequence, retirement and retry-action cases. General retry exhaustion is proven by the unchanged upstream `packages/core/test/session-runner-retry.test.ts` under TestClock, not by widening the live artifact deadline to wait through ten backoffs. Provider-input SSE bounds are separate from complete sidecar transcript events; large fixtures stream ordinary provider chunks and synthetic canonical import content rather than allocating body-sized test JSON strings.

Run the default fast suite during normal edit loops:

```bash
bash scripts/run-fast-tests.sh
```

The helper runs the exact solution selection `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`, adds VSTest's `90s` per-test deadline (renewed for each xUnit test), disables hang dumps with `--blame-hang-dump-type none`, and places the whole restore/build/test route inside an `8m` process-group watchdog. The direct `dotnet test` expression remains the selection contract for filters and external tooling, but it is not the canonical supervised route.

The repository includes root-level `Directory.Build.rsp` and repo-wide `BuildInParallel=false` for command-line MSBuild and project-reference build serialization. Direct proof showed `Directory.Build.rsp` is consumed, but it does not override the `-maxcpucount` switch injected by this `dotnet test` route strongly enough to prevent shared project-output races. Keep the explicit `-m:1` on the command above; it is the reliable solution-level serialization for the fast suite, while `BuildInParallel=false` remains an additional repo-local project-reference guard.

The dedicated Controls shaping test project uses Avalonia.Headless with the Skia drawing backend plus test-only `Avalonia.Fonts.Inter` 12.0.1, `.WithInterFont()`, and collection-qualified `fonts:Inter#Inter`. Proof is intentionally split: package-controlled real Inter shaping covers exhaustive objective ranking, zero-glyph/default-ignorable content, Regular/Bold distinct-typeface multi-run seams, inherited RTL, and mixed BiDi; a deterministic real `ShapedBuffer`/`ShapedTextRun` source formatted by Avalonia covers an explicit multi-character cluster through the production collapse consumer. This keeps both platform shaping integration and cluster-boundary behavior independent from host font inventories without asserting that a particular package font forms a particular ligature. Both are noninteractive headless proof; they do not replace snapshot inspection or operator-owned Windows UI validation.

Headless UI readiness uses deterministic dispatcher/layout barriers owned by the test fixture before in-delegate assertions. Fixed delays remain only when elapsed time, animation sampling, dwell behavior, or a polling cadence is the behavior under test; do not use sleeps as layout/render/event readiness substitutes.

In WSL, use the native shell when elapsed wall-clock time is needed:

```bash
time bash scripts/run-fast-tests.sh
```

An already-installed WSL-native `pwsh` may run `scripts/dotnet-test-measured.ps1`; it defaults to the same fast selection, `90s` VSTest per-test deadline, no-dump policy, and `8m` process-tree deadline. Positional and remaining arguments bind to `DotnetTestArgs`, while `-TimeoutSeconds` is named-only. The wrapper recognizes separate-token and `--name=value` hang options only before the `--` RunSettings boundary, inserts repository-owned options before that boundary, rejects pre-boundary dump types other than `none`, preserves quoted argument boundaries through `ProcessStartInfo.ArgumentList`, and gives forced tree cleanup `15s` before reporting cleanup failure. `-TimeoutSeconds` may narrow a focused measurement when its expected duration is already known. A WSL agent must never invoke Windows PowerShell to use that wrapper.

## UI Snapshot Vision

`tools/OpenCodeAvalonia.UiSnapshots` is an opt-in write-mode visual validation aid for UI-sensitive changes. It supplements deterministic tests and manual validation by generating transient Avalonia.Headless/Skia PNG captures, `manifest.json`, and a self-contained `index.html` gallery under ignored `.ui-snapshots/`.

Use `docs/playbooks/ui-snapshot-vision.md` for commands, target selection, artifact hygiene, and honest reporting. UI snapshots do not replace the fast suite, matching `Risk=<area>` tests, live runtime artifact proof, or a separately recorded operator-owned Windows UI checkpoint.

If a fast test fails, fix the issue and rerun that single failed test first:

```bash
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~ExactFailingTestName"
```

Arguments supplied to the fast helper are appended to `dotnet test`; a `--filter` supplied before `--` overrides the helper default. Filter-shaped arguments after `--` are RunSettings/application tokens and do not suppress `Speed!=Slow`.

## Manual Real-Provider Headless Smoke

`tools/OpenCodeAvalonia.LiveSmoke` is an explicitly authorized manual provider workflow, not an automated test or CI gate. It can submit up to five real parent prompts, render the live `OpenCodeControl` through Avalonia.Headless, and write ignored local screenshot/evidence/profile artifacts under `artifacts/live-smoke/`.

Use `docs/playbooks/live-provider-smoke.md` for authorization, exact agent/model/variant, sidecar provisioning, security, command, and evidence rules. Deterministic tests under `tests/OpenCodeAvalonia.LiveSmoke.Tests` are part of the normal fast suite and never contact a provider or LLM.

## Risk-Targeted Slow Tests

Run only the slow risk group or exact slow test that matches the changed code. Use the sidecar-aware helper from a write-mode task worktree for all slow selection so the test environment fails closed with one verified current-RID sidecar setup:

```bash
bash scripts/run-slow-tests-with-sidecar.sh
```

The helper gives RID/Bun/external preflight a `30s` watchdog and sidecar provisioning/build a separate `5m` phase watchdog, then verifies the app-local current portable artifact-RID exact stamped development sidecar under `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/<portable-artifact-rid>/native`, and runs `dotnet test OpenCodeAvalonia.sln --filter "Speed=Slow" -m:1` by default, or the supplied `--filter`, inside a `6m` slow-test phase watchdog plus a `90s` VSTest per-test deadline and no-dump policy, with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to that native directory. It clears the removed legacy source-launch environment defensively. During the test step it passes `OpenCodeAvaloniaEnsureDevSidecar=false` and `OpenCodeAvaloniaPackageManagedWslSidecar=false` so the slow-suite build does not re-run sidecar provisioning unnecessarily. This provisions the sidecar even for slow UI/control risk groups that do not directly consume it; that cost is intentional so all slow WSL/Linux routes share one supported environment.

First provisioning can initialize or update `upstream/opencode`, require Git and Bun, run `bun install`/sidecar build work, write normal `bin/`/`obj/` outputs, and populate `artifacts/opencode-sidecars/...` plus the DebugHost app-local `runtimes/<portable-artifact-rid>/native` output. SidecarEnsure selects `HEAD:upstream/opencode`; after a clean local upstream commit, record the updated gitlink and aligned pins in a local parent candidate before provisioning. Remote upstream publication is not required for this local build/test step. The helper honors `bun` on `PATH`; when non-interactive WSL shells omit the user's profile PATH, it also probes `$BUN_INSTALL/bin/bun`, `$HOME/.bun/bin/bun`, `$HOME/.local/share/bun/bin/bun`, `/usr/local/bin/bun`, and `/opt/bun/bin/bun`, then prepends the discovered Bun directory to `PATH` for SidecarEnsure. Missing Bun after those checks, unavailable package/cache dependencies, submodule checkout failures, mismatched parent gitlinks, unsupported current RID, or a missing/non-executable app-local sidecar are blockers; do not substitute fake sidecars or source-only proof for `Risk=RuntimeSidecar` validation.

The slow helper enables `--logger "console;verbosity=detailed"` before its existing RunSettings `--` delimiter so canonical output includes completed case names/durations and project progress when diagnosing aggregate timeouts. Extra arguments remain after that delimiter; they are not a way to set CLI logging or override the no-dump policy. This observability-only change adds no alternate route, selection change or deadline knob. `tests/TestRouteScripts.Tests.sh` verifies the logger boundary, default selection/serialization, per-test no-dump options and all three watchdog durations with unchanged TERM/15-second KILL handling.

For lock-authoritative SidecarEnsure changes, run the focused source/identity/route tests before broad validation:

```bash
dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1
```

Also force one real selected-source build so a new disposable exact-gitlink workspace is materialized and frozen Bun install actually runs. Verify the selected checkout remains unchanged and the disposable manifest/lock workspace requests use the commit selected by the original lock. Report this as **source-workspace-cold** when package downloads may use an existing Bun cache; dependency-cache-cold proof requires a separately isolated empty dependency cache and must not be inferred from `--force`.

The executable task-worktree route for that forced exact-selected-source build is:

```bash
repo_root="$(git rev-parse --show-toplevel)"
dotnet run --project "$repo_root/tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj" -c Debug -- --target-dir "$repo_root/artifacts/sidecar-ensure-cumulative/app" --configuration Debug --repo-root "$repo_root" --force
```

### Historical One-Off Cumulative Merge Route

The one-off cumulative route below was consumed for exact parent content `d524aa5140a016e7a8c43c96723145271b2adee0` plus `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` before local merge `b49bd35920761a1d119f7e431086ef772521c75e`. The merge tree is content-preserving relative to that accepted and validated content, so this historical evidence applies to the merge; it is not a reusable extra gate for later work:

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1`
3. the forced exact-selected-source command above, recorded as source-workspace-cold unless the dependency cache is separately isolated and proven empty;
4. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
5. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
6. verify `HEAD:upstream/opencode`, the runtime resolver pin, and the SidecarEnsure source pin all remain `737a16a012f4c08a5234e00b2d77ac1fd883fccf`, the selected release identity remains `1.16.2-avalonia.20260608.1`, the selected submodule is clean/aligned, and final diff/conflict/stale-wording/path-scope hygiene passes.

The initial exact solution build failed only because existing Bun `1.3.14` was absent from `PATH`; the candidate was unchanged. With Bun on `PATH`, build, boundary 119/119, SidecarEnsure 323 passed/1 Windows-only skip, and the forced source build passed; the fast suite then found one deterministic message-contract failure after 1,985 passes/1 skip, so `Risk=RuntimeSidecar` was not run and the candidate was remediated. The final candidate passed full `-t:Rebuild` with 0 warnings/errors in 33.02s; the exact prior failure 1/1 in 4.37s; boundary 119/119 in 14.49s; SidecarEnsure 323 passed/1 Windows-only skip in 16.22s; forced exact-source build in 24.67s; fast 1,986 passed/1 skipped/0 failed in 180.54s; and `Risk=RuntimeSidecar` 52/52 in 54.30s. Final source, process, path, pin, release-identity, and submodule checks passed. This is local dev-artifact/runtime proof, not release, OAuth/provider, UI, or live Windows/managed-WSL proof.

The pre-merge evidence/docs reconciliation completed before `b49bd35920761a1d119f7e431086ef772521c75e`. The subsequent reconciliation edits are docs-only: they do not mutate product code, contracts, build/test files, runtime behavior, or sidecar expectations and therefore do not stale the product evidence. Product test reruns are `not applicable` to this docs-only mutation.

This section is retained only as historical evidence for `b49bd35920761a1d119f7e431086ef772521c75e`, not as reusable test policy. Current reusable guidance remains the focused SidecarEnsure command, forced exact-selected-source build, fast suite, and matching `Risk=RuntimeSidecar` route above and below.

| Changed area | Command |
| --- | --- |
| Transcript scroll anchoring, bottom-locking, resize/reflow, detail expansion, huge transcript fixtures | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"` |
| Long transcript item realization or transcript panel selection | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"` |
| Runtime sidecar resolver, current-RID custom sidecar provenance, packaged runtime startup, session create/submit/cancel smoke, or any product feature that calls a runtime route/event added or changed in upstream OpenCode | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` |
| Managed WSL runner lifecycle containment without GUI or product sidecar artifact claims | Operator-only Windows-native route: set `OPENCODE_AVALONIA_ENABLE_LIVE_WSL_RUNNER_TESTS=1` and `OPENCODE_AVALONIA_LIVE_WSL_DISTRO=<Ubuntu distro>`, then run `pwsh -NoLogo -NoProfile -File scripts/dotnet-test-measured.ps1 -TimeoutSeconds 180 OpenCodeAvalonia.sln --filter "Risk=RuntimeWslLifecycle" -m:1` from a Windows host process. The reviewed `180s` route cap covers the test's reached `20s` startup/readiness operations, the renewed `90s` per-test fuse, and finite process cleanup without permitting an unbounded Windows route; WSL agents report this checkpoint as `not run`. |
| Native advanced external-endpoint SSE reconnect/fresh baseline and owned terminal failure | `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~NativeLifecycleActionTests"`; include affected native artifact/hub proof when shared transport or producer behavior changes |
| Rich control capability/toggle display surfaces | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=ControlRichSurface"` |

`Risk=RuntimeSidecar` is strict live artifact proof. Use `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` from WSL/Linux task worktrees. The manual equivalent is to build DebugHost so SidecarEnsure stages the current portable artifact-RID exact stamped development sidecar, set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to the resulting app-local `runtimes/<portable-artifact-rid>/native` directory or exact executable path, set `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, and set `OpenCodeAvaloniaEnsureDevSidecar=false` for later test/build commands. Runtime process creation reopens the candidate, rechecks the detached authority, and consumes a one-shot immutable launch ticket; setting the path alone is not launch authority. Use a fresh test-owned `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` for OpenCode-owned state isolation and do not set generic `HOME`/XDG roots or legacy `OPENCODE_CONFIG_DIR`, `OPENCODE_DB`, or `OPENCODE_PLUGIN_META_FILE` paths to sidecar state. The default project output path is `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/<portable-artifact-rid>/native`. An operator-run Windows launcher against a WSL checkout can place app-local output under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\debug-windows`; that is separate operator evidence, not a WSL-agent route. Missing or invalid `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is a test failure, not a skipped proof.

Current Windows launcher output includes the checkout identity before the route: `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\debug-windows`. Use the path printed/resolved by that checkout's launcher; never reuse an unkeyed or different checkout's artifact tree as validation evidence.

When the risk is narrower than the group, run the exact at-risk slow test instead of the whole group:

```bash
bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~HugeMixedTranscriptHostResizePreservesCorrectScrollMode"
```

## Current Timing Snapshot

Phase-one measurement (2026-11-05): two unchanged 360-second all-slow test-stage watchdogs timed out with Runtime 74/74 passing in 244–250 seconds, before Controls completed. Separate helper-driven Controls 21/21 took 130 seconds. After the observability-only logger change, one canonical aggregate **passed** 95/95 and completed every remaining project: 348.819s test stage, 359.247s whole route; Runtime VSTest 218.490s and Controls 98.244s. The [phase-one QA record](../../plans/2026-11-04-tui-samplehost-parity-plan.md#canonical-aggregate-observability-and-final-qa-candidate) preserves exact logs, both timeouts and proof limits. This closes the missing aggregate result, not the unproven cause of timing variation; it grants no deadline expansion, test retagging or split substitution. Historical timings below are not a prediction for the expanded 95-case selection.

Last measured: 2026-07-24 in the WSL task worktree for the bounded-completion pass. Raw TRX/timing evidence remains ignored; these are sanitized wall-clock observations.

| Command/stage | Measured wall-clock | Repository deadline |
| --- | ---: | ---: |
| Restore only, cold task-worktree outputs | `2.52s` | part of fast route `480s` total |
| Initial solution build including current-RID sidecar source build | `78.22s`; final warm build `6.93s` | part of fast route `480s` total |
| Canonical fast selection before reclassification/repair | `254.18s`, then `217.45s` with reliability failures | fast route `480s`; per-test `90s` |
| Forced exact-selected source-workspace-cold provision (shared dependency caches retained) | `44.48s` | provision `300s` operational cap |
| Final helper-driven all-slow | `200.48s` total (`2.44s` warm provision; Runtime 19 in `79s`; Controls 21 in `105s`) | preflight `30s`; provision `300s`; tests `360s`; per-test `90s` |
| Final canonical fast route | `183.33s`, `186.70s` (`1.84%` variance) | fast route `480s`; per-test `90s` |

The final fast per-project phases were Core `0.16–0.17s`, Runtime `45s`, Controls `57–58s`, DebugHost `5–6s`, Zellij `60–62s`, LSP Broker `0.10s`, and deterministic LiveSmoke `1s`. One nested-MSBuild test consumed `17.5–18.7s` and was moved to `Speed=Slow`/`Risk=BuildIntegration`; two headless rendering/layout tests consuming `~5.0s` and `~2.9s` moved to their existing rendering/scroll risks. These are local observations, not performance assertions.

## Docs-Only Validation

Docs-only changes normally do not require product build or test commands. Use `docs/playbooks/docs-maintenance.md` for the repeatable docs validation command set.

Run product build/tests only when a docs change affects product code, public contracts, build/test files, runtime behavior, or sidecar expectations. Workflow-policy or validation-guidance docs changes need the appropriate review gate, agreement scans, and script parser checks when scripts change; if product tests are not run for a docs/script-policy change, report them as `not applicable` with that reason rather than implying they passed.

Interactive app/UI launches are not routine automated validation. A WSL agent may run a WSL-native app command only when the user explicitly authorizes that exact launch. That authorization never permits Windows `dotnet`, `run-windows.cmd`, `debug-windows.cmd`, or equivalent GUI/app commands through interop. Windows UI validation is operator-owned in a separate Windows-native context; report it as `not run` or `blocked on operator validation` from WSL.

## Timeout Budget Rules

- `scripts/run-fast-tests.sh` owns an `8m` whole-route deadline. Below it, normal output and exit status pass through; at/above it, GNU `timeout` sends `TERM` to the command process group, sends `KILL` after `15s` if needed, reports `stage=fast-suite`, and exits nonzero.
- `scripts/run-slow-tests-with-sidecar.sh` bounds `slow-preflight` at `30s`, `slow-sidecar-provision` at `5m`, and `slow-test-suite` at `6m`, with the same `TERM`/`15s`/`KILL` cleanup and stage-qualified nonzero result. RID/Bun discovery and `dotnet --info` therefore run only under supervision; a hung preflight or cold provision cannot consume the later phase budget.
- Both canonical routes pass `--blame-hang-timeout 90s --blame-hang-dump-type none`. Installed SDK help defines this as a per-test deadline renewed after every xUnit test case, not a no-progress or whole-host timer. At the deadline VSTest terminates the test host without a hang dump; the route watchdog remains the whole-command bound.
- Shared test infrastructure bounds the cross-process global host lock at `2m` and in-process headless-session acquisition at `30s`. Once a headless dispatch is accepted, caller cancellation is not allowed to report completion while the delegate remains active: the action and dispatcher drain settle before reuse, disposal finishes before the process-global lease is released, and a non-cooperative delegate is isolated by VSTest terminating that host at `90s` rather than by a false in-process cancellation claim.
- Reached finite child-process operations use one operation deadline for parent exit plus redirected-stream EOF (`5–30s` by command class). Multi-stage RuntimeSmoke tests also own a `75s` aggregate deadline; their ordinary provider/request/readiness stages retain `60s` local bounds, while the measured task-parity path retains `45s` stages after a `~33s` observed run. The forty-call nested-MSBuild test owns a `45s` aggregate over its `5s` calls after a `16.7s` observed run. These aggregates leave at least `15s` for test cleanup before the renewed `90s` host fuse. Timeout or caller cancellation kills the owned tree, then gives reap/drain `5s`; cleanup failure is part of the thrown timeout/cancellation diagnostic. Linux uses a dedicated process group; Windows finite test commands reuse runtime Job Object containment so descendants retaining pipes remain killable after direct-parent exit. Test HTTP handlers/clients are tracked, canceled/closed, and drained within the existing `5s` cleanup class before fixture disposal returns.
- Tool/API timeouts must be above the repository route limit (normally `600000ms` for fast and `900000ms` for all-slow) so repository diagnostics win. Do not widen and rerun a repository watchdog timeout merely because it fired; diagnose the named stage/test.

## Updating Timing Information

Use WSL-native `time`, an already-installed WSL-native `pwsh` with `scripts/dotnet-test-measured.ps1`, or another native timing wrapper when measuring commands. Never fall back to Windows PowerShell from WSL. Update this playbook when:

- A normal local run differs from the snapshot by roughly `25%` or more.
- A timeout budget proves too narrow or excessively large for a command class.
- Slow-test traits, test project layout, or major headless/runtime fixtures change.
- A task explicitly optimizes or expands test coverage.

Do not edit this file for every minor focused test run. The goal is practical timing guidance, not a noisy timing ledger.

## Final Validation For Normal Work

For final direct-build/QA acceptance of code changes, run the following before the completed-work commit. A coordinated source pass may make safe provisional candidate commits with its permitted source diagnostics and explicit required QA starting issues; these commits do not claim final validation or waive this gate. Documentation-only changes use `docs/playbooks/docs-maintenance.md` instead.

```bash
bash scripts/run-fast-tests.sh
```

Also run:

- Every test that failed at any point in the session, by exact test name after the fix.
- Every slow risk group or exact slow test that matches the changed code, through `scripts/run-slow-tests-with-sidecar.sh`; the documented Windows lifecycle route remains a separate operator-owned checkpoint and is not agent-run from WSL.
- Full validation means the canonical fast suite plus helper-driven all-slow coverage. Run it when the change spans multiple slow risk groups, changes shared test/product infrastructure, supports release evidence, or the user explicitly asks for full validation.

Do not use `Speed!=Slow` as the only validation when the touched code can affect one of the tagged slow risk groups.

## Flaky Or Intermittent Failures

- Treat an intermittent-looking failure as a real validation result until investigated. Do not dismiss it because a later broad run happens to pass.
- First rerun the exact failing test by fully qualified name after checking whether the failure has an obvious environment blocker, timeout, or missing sidecar artifact.
- If the exact rerun passes, record both the original failure and the rerun evidence in the active plan or final response, and run any matching risk group when the touched code overlaps that area.
- If the exact rerun fails again, investigate and fix when in scope; otherwise report `failed` or `blocked` with the exact blocker.
- Do not quarantine, retag, skip, or delete flaky tests as part of a feature/docs task unless the user explicitly requested test-governance work and that authorized scope is recorded in owning repository documentation, or an existing plan when the active role may maintain it.

## Upstream Runtime Artifact Gate

Source-checkout validation is not artifact validation. When a change adds, rebases, or consumes an upstream OpenCode route, event, service, or behavior through `OpenCodeAvalonia.Runtime`, validation must include the supported runnable sidecar path or explicitly document why the feature is disabled for that path.

Required checks for upstream-runtime seams:

- Record the upstream source commit, base tag/release line, and parent gitlink.
- Record the sidecar artifact provenance: resolver release repository/tag, app-local artifact path, or override artifact path.
- Prove the running artifact contains the seam with a live `Risk=RuntimeSidecar` test or equivalent command against the default launch path.
- If the artifact does not contain the seam, validate capability-gated or fail-closed behavior instead of claiming feature success.
- Do not count Bun/source tests or fake-server tests as proof that the supported custom sidecar exposes the seam.

When an upstream seam is only available through `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH` or a local source checkout, final validation must say so explicitly and the supported custom sidecar path must not advertise the feature as available.
