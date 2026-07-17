# Test Selection

This playbook records the current slow-test gating workflow for the measured local timing snapshot below.

The goal is faster iteration without hiding relevant regressions. Do not treat this as permission to skip risky coverage when the touched code can affect it.

Tool timeouts are not validation budgets. Set execution-tool timeouts comfortably above the expected runtime so a timeout means likely hang or severe regression, not a command that merely ran slightly longer than the last timing snapshot.

## Traits

The currently measured slow tests are tagged with:

- `Speed=Slow`: excluded from the normal fast iteration command.
- `Risk=TranscriptScroll`: transcript scroll anchoring, bottom-locking, resize, and huge mixed transcript visual stress.
- `Risk=TranscriptRendering`: long transcript realization and stable StackPanel rendering.
- `Risk=RuntimeSidecar`: exact stamped-dev startup/create/stream/cancel smoke, immutable launch-ticket/provenance checks, and every runtime route/event seam that product code expects the supported sidecar to expose.
- `Risk=RuntimeWslLifecycle`: operator-owned, Windows-native, opt-in non-GUI managed WSL runner lifecycle proof using real `wsl.exe` plus launch-scoped fake sidecars; this is lifecycle proof only, not product sidecar artifact proof and is never agent-run through WSL interop.
- `Risk=RuntimePolling`: advanced external-endpoint event-stream disconnect/fallback polling/active-run settling plus managed-topology negative proof that no polling task starts.
- `Risk=ControlRichSurface`: rich control capability/toggle surface rendering.

## When Adding Or Retagging Tests

- Keep the default suite fast. Do not add `Speed=Slow` unless the test has a measured or obvious slow/runtime/UI-layout cost.
- Add exactly the matching `Risk=<area>` trait when a slow test protects a named risk group. If a test spans multiple risk groups, either tag all relevant risks or split the test so future agents can run focused validation honestly.
- Use `Risk=RuntimeSidecar` only for tests that need the supported runnable current-RID custom sidecar path or prove fail-closed behavior around that artifact. Fake-server tests for parser/control behavior should not be tagged as live artifact proof.
- Prefer behavior-focused test names that identify the expected contract, not the implementation helper being exercised.
- When retagging, update this playbook if the available risk groups or timing expectations change. Do not silently move coverage out of a risk group to make validation cheaper.

## Fast Iteration

Run the default fast suite during normal edit loops:

```bash
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
```

The repository includes root-level `Directory.Build.rsp` and repo-wide `BuildInParallel=false` for command-line MSBuild and project-reference build serialization. Direct proof showed `Directory.Build.rsp` is consumed, but it does not override the `-maxcpucount` switch injected by this `dotnet test` route strongly enough to prevent shared project-output races. Keep the explicit `-m:1` on the command above; it is the reliable solution-level serialization for the fast suite, while `BuildInParallel=false` remains an additional repo-local project-reference guard.

In WSL, use the native shell when elapsed wall-clock time is needed:

```bash
time dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
```

An already-installed WSL-native `pwsh` may run `scripts/dotnet-test-measured.ps1`, but a WSL agent must never invoke Windows PowerShell to use that wrapper. Neither route manages process timeouts; API/tool callers must still set a wide enough timeout.

## UI Snapshot Vision

`tools/OpenCodeAvalonia.UiSnapshots` is an opt-in write-mode visual validation aid for UI-sensitive changes. It supplements deterministic tests and manual validation by generating transient Avalonia.Headless/Skia PNG captures, `manifest.json`, and a self-contained `index.html` gallery under ignored `.ui-snapshots/`.

Use `docs/playbooks/ui-snapshot-vision.md` for commands, target selection, artifact hygiene, and honest reporting. UI snapshots do not replace the fast suite, matching `Risk=<area>` tests, live runtime artifact proof, or a separately recorded operator-owned Windows UI checkpoint.

If a fast test fails, fix the issue and rerun that single failed test first:

```bash
dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ExactFailingTestName" -m:1
```

## Manual Real-Provider Headless Smoke

`tools/OpenCodeAvalonia.LiveSmoke` is an explicitly authorized manual provider workflow, not an automated test or CI gate. It can submit up to five real parent prompts, render the live `OpenCodeControl` through Avalonia.Headless, and write ignored local screenshot/evidence/profile artifacts under `artifacts/live-smoke/`.

Use `docs/playbooks/live-provider-smoke.md` for authorization, exact agent/model/variant, sidecar provisioning, security, command, and evidence rules. Deterministic tests under `tests/OpenCodeAvalonia.LiveSmoke.Tests` are part of the normal fast suite and never contact a provider or LLM.

## Risk-Targeted Slow Tests

Run only the slow risk group or exact slow test that matches the changed code. Use the sidecar-aware helper from a write-mode task worktree for all slow selection so the test environment fails closed with one verified current-RID sidecar setup:

```bash
bash scripts/run-slow-tests-with-sidecar.sh
```

The helper builds DebugHost without launching it, verifies the app-local current portable artifact-RID exact stamped development sidecar under `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/<portable-artifact-rid>/native`, and runs `dotnet test OpenCodeAvalonia.sln --filter "Speed=Slow" -m:1` by default, or the supplied `--filter`, with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to that native directory. It clears the removed legacy source-launch environment defensively. During the test step it passes `OpenCodeAvaloniaEnsureDevSidecar=false` and `OpenCodeAvaloniaPackageManagedWslSidecar=false` so the slow-suite build does not re-run sidecar provisioning unnecessarily. This provisions the sidecar even for slow UI/control risk groups that do not directly consume it; that cost is intentional so all slow WSL/Linux routes share one supported environment.

First provisioning can initialize or update `upstream/opencode`, require Git and Bun, run `bun install`/sidecar build work, write normal `bin/`/`obj/` outputs, and populate `artifacts/opencode-sidecars/...` plus the DebugHost app-local `runtimes/<portable-artifact-rid>/native` output. SidecarEnsure selects `HEAD:upstream/opencode`; after a clean local upstream commit, record the updated gitlink and aligned pins in a local parent candidate before provisioning. Remote upstream publication is not required for this local build/test step. The helper honors `bun` on `PATH`; when non-interactive WSL shells omit the user's profile PATH, it also probes `$BUN_INSTALL/bin/bun`, `$HOME/.bun/bin/bun`, `$HOME/.local/share/bun/bin/bun`, `/usr/local/bin/bun`, and `/opt/bun/bin/bun`, then prepends the discovered Bun directory to `PATH` for SidecarEnsure. Missing Bun after those checks, unavailable package/cache dependencies, submodule checkout failures, mismatched parent gitlinks, unsupported current RID, or a missing/non-executable app-local sidecar are blockers; do not substitute fake sidecars or source-only proof for `Risk=RuntimeSidecar` validation.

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
| Managed WSL runner lifecycle containment without GUI or product sidecar artifact claims | Operator-only Windows-native route: set `OPENCODE_AVALONIA_ENABLE_LIVE_WSL_RUNNER_TESTS=1` and `OPENCODE_AVALONIA_LIVE_WSL_DISTRO=<Ubuntu distro>`, then run `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeWslLifecycle" -m:1` from a Windows host process; the opt-in test exercises the production managed launcher handle/dispose liveness path, not redirected standard input, and WSL agents report this checkpoint as `not run` |
| Advanced external-endpoint SSE disconnect handling/polling settlement and managed-topology no-polling proof | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimePolling"` |
| Rich control capability/toggle display surfaces | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=ControlRichSurface"` |

`Risk=RuntimeSidecar` is strict live artifact proof. Use `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` from WSL/Linux task worktrees. The manual equivalent is to build DebugHost so SidecarEnsure stages the current portable artifact-RID exact stamped development sidecar, set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` to the resulting app-local `runtimes/<portable-artifact-rid>/native` directory or exact executable path, set `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, and set `OpenCodeAvaloniaEnsureDevSidecar=false` for later test/build commands. Runtime process creation reopens the candidate, rechecks the detached authority, and consumes a one-shot immutable launch ticket; setting the path alone is not launch authority. Use a fresh test-owned `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` for OpenCode-owned state isolation and do not set generic `HOME`/XDG roots or legacy `OPENCODE_CONFIG_DIR`, `OPENCODE_DB`, or `OPENCODE_PLUGIN_META_FILE` paths to sidecar state. The default project output path is `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/<portable-artifact-rid>/native`. An operator-run Windows launcher against a WSL checkout can place app-local output under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\debug-windows`; that is separate operator evidence, not a WSL-agent route. Missing or invalid `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is a test failure, not a skipped proof.

Current Windows launcher output includes the checkout identity before the route: `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\debug-windows`. Use the path printed/resolved by that checkout's launcher; never reuse an unkeyed or different checkout's artifact tree as validation evidence.

When the risk is narrower than the group, run the exact at-risk slow test instead of the whole group:

```bash
bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~HugeMixedTranscriptHostResizePreservesCorrectScrollMode"
```

## Current Timing Snapshot

Last measured: 2026-04-26 on a Windows task worktree after the working-block original-detail correction.

| Command | Measured wall-clock | Timeout guidance |
| --- | ---: | ---: |
| `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | `71.8s` | at least `600s` |
| `bash scripts/run-slow-tests-with-sidecar.sh` | `283.4s` plus sidecar provisioning when cold | at least `1800s`; use `3600000ms` for first/cold provisioning |

These timings are local observations, not hard limits. Runtime sidecar and headless Avalonia UI tests can vary by machine load, local custom sidecar artifact state, network conditions, and display/layout timing.

## Docs-Only Validation

Docs-only changes normally do not require product build or test commands. Use `docs/playbooks/docs-maintenance.md` for the repeatable docs validation command set.

Run product build/tests only when a docs change affects product code, public contracts, build/test files, runtime behavior, or sidecar expectations. Workflow-policy or validation-guidance docs changes need the appropriate review gate, agreement scans, and script parser checks when scripts change; if product tests are not run for a docs/script-policy change, report them as `not applicable` with that reason rather than implying they passed.

Interactive app/UI launches are not routine automated validation. A WSL agent may run a WSL-native app command only when the user explicitly authorizes that exact launch. That authorization never permits Windows `dotnet`, `run-windows.cmd`, `debug-windows.cmd`, or equivalent GUI/app commands through interop. Windows UI validation is operator-owned in a separate Windows-native context; report it as `not run` or `blocked on operator validation` from WSL.

## Timeout Budget Rules

- Do not use the default shell/tool timeout for slow suites or broad risk groups; in this environment that default has been too small for meaningful slow validation.
- For exact focused tests and fast-suite runs, use at least `600000ms` (`10m`) unless the command is known to be trivial.
- For focused risk-group commands, use the table guidance above unless the run is exploratory, unclear, or broader than the named group.
- For all-slow, full-suite, `Risk=TranscriptScroll`, combined UI-risk, broad live-runtime, or otherwise broad/uncertain commands, use at least `1800000ms` (`30m`).
- For exploratory timing runs, first runs after major test infrastructure changes, or commands whose scope is unclear, use `3600000ms` (`1h`).
- If a command times out, report it as a timeout with the configured budget and rerun with a wider budget before treating it as a product or test failure, unless there is clear evidence of a deadlock or runaway process.
- A timeout should be wide enough that stopping the command saves the repo from a likely hang, not so tight that it cuts off a run near expected completion.

## Updating Timing Information

Use WSL-native `time`, an already-installed WSL-native `pwsh` with `scripts/dotnet-test-measured.ps1`, or another native timing wrapper when measuring commands. Never fall back to Windows PowerShell from WSL. Update this playbook when:

- A normal local run differs from the snapshot by roughly `25%` or more.
- A timeout budget proves too narrow or excessively large for a command class.
- Slow-test traits, test project layout, or major headless/runtime fixtures change.
- A task explicitly optimizes or expands test coverage.

Do not edit this file for every minor focused test run. The goal is practical timing guidance, not a noisy timing ledger.

## Final Validation For Normal Work

Before committing normal work, run:

```bash
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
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
- Do not quarantine, retag, skip, or delete flaky tests as part of a feature/docs task unless the user explicitly requested test-governance work and the active plan records that scope.

## Upstream Runtime Artifact Gate

Source-checkout validation is not artifact validation. When a change adds, rebases, or consumes an upstream OpenCode route, event, service, or behavior through `OpenCodeAvalonia.Runtime`, validation must include the supported runnable sidecar path or explicitly document why the feature is disabled for that path.

Required checks for upstream-runtime seams:

- Record the upstream source commit, base tag/release line, and parent gitlink.
- Record the sidecar artifact provenance: resolver release repository/tag, app-local artifact path, or override artifact path.
- Prove the running artifact contains the seam with a live `Risk=RuntimeSidecar` test or equivalent command against the default launch path.
- If the artifact does not contain the seam, validate capability-gated or fail-closed behavior instead of claiming feature success.
- Do not count Bun/source tests or fake-server tests as proof that the supported custom sidecar exposes the seam.

When an upstream seam is only available through `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH` or a local source checkout, final validation must say so explicitly and the supported custom sidecar path must not advertise the feature as available.
