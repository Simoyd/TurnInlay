# 2026-06-03 run-windows build-target startup plan

## Scope

Implement the max-confidence-reviewed `run-windows.cmd` warm-start optimization after the plan-only and review handoff.

The target outcome is a Windows launcher path that still verifies current source/build/sidecar outputs, but avoids redundant work so a warm already-built Zellij SampleHost starts in seconds instead of spending nearly a minute in duplicate SDK/MSBuild/sidecar/package work.

## User Decisions Captured

- Do not add debug/phase timing instrumentation.
- Do not add an unsafe "if the exe exists, just launch it" shortcut.
- Keep build-time safety: changed source, project references, package state, and sidecar/package provenance must still be checked by authoritative build/provenance mechanisms.
- Make the build target authoritative for sidecar/package staging so IDE/developer builds keep producing the required app-local runtime assets.
- Remove launcher/build duplication rather than weakening build targets.

## Read-Only Investigation Evidence

- Coordinator read-only inspection found `run-windows.cmd` pre-runs `SidecarEnsure` with `--include-managed-wsl-package`, then launches Zellij through `dotnet run` with `-p:OpenCodeAvaloniaPackageManagedWslSidecar=true` (`run-windows.cmd:43-58`).
- Zellij SampleHost build target `PackageOpenCodeManagedWslSidecar` runs after `Build` when package staging is enabled and invokes `SidecarEnsure --managed-wsl-package-only` (`samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj:42-54`).
- `debug-windows.cmd` already uses the better launcher shape for DebugHost: build first, then launch the built exe directly (`debug-windows.cmd:55-71`).
- `SidecarEnsure` current-RID sidecar has app-local/cache stamp fast paths (`tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:117-141`).
- Managed WSL packaging still resolves/default-builds the package source and then always rewrites the archive/manifest (`tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:280-311`, `890-929`, `938-967`).
- Managed WSL default source resolution validates the upstream checkout before checking the stamped Linux cache (`tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:359-389`, `405-437`).
- Existing tests cover managed WSL package cold/warm fake paths and failure cases in `tests/OpenCodeAvalonia.Runtime.Tests/SidecarEnsureManagedWslPackageTests.cs`.
- Read-only subagent lanes used for the investigation:
  - `session-id-0483`: current launcher/SidecarEnsure/sample-host flow and quick wins.
  - `session-id-0482`: .NET/MSBuild startup technology and incremental-build options.
  - `session-id-0481`: Windows launcher technology, measurement strategy, and operational risks.

## Max-Confidence Review Synthesis

Review lanes on 2026-06-03:

- `session-id-0480`: launcher/MSBuild authority and incremental build correctness.
- `session-id-0479`: SidecarEnsure provenance, managed WSL fast-path safety, and fail-closed behavior.
- `session-id-0478`: validation strategy, tests, acceptance criteria, and proof quality.
- `session-id-0477`: Windows `.cmd` launcher operations, argument handling, UNC/mapped-drive behavior, and startup reliability.

Human decisions needed before implementation: none.

Conservative defaults resolved by review:

- `run-windows.cmd` should keep the build target authoritative by removing explicit prewarm, running `dotnet build`, and launching the built exe only after successful build and exe existence proof.
- Use an explicit `start` title with `/wait`, preserve `pushd`/`popd`, preserve no-argument home default and explicit argument pass-through, and do not forward a literal `--` to the built exe.
- Remove the obsolete `OpenCodeAvaloniaEnsureDevSidecar=false` launcher state from the new `run-windows.cmd` route; it conflicts with build-target authority after explicit prewarm is removed.
- Keep `debug-windows.cmd` as follow-up scope by default unless implementation evidence proves a same-slice edit is trivial and safe.
- Resolve stale app-output package behavior to: repackage when source/provenance is available; fail clearly only when source/provenance cannot be proven or regeneration is unsafe.
- All managed WSL package warm shortcuts must respect `--force` by bypassing the shortcut.
- Treat package-current proof as runtime-equivalent validation: manifest identity, archive file name/hash, archive entry safety, executable entry hash, and resolved source executable hash must all agree before skipping repackaging.
- Phase 4 must not silently remove current submodule clean/HEAD validation. If an early Linux-cache return cannot be proven safe from identity/hash evidence, defer that phase rather than weakening safety.
- Existing launcher tests and docs encode the old duplication and must be updated during implementation.

Material evidence added by review:

- Runtime package validation already checks manifest identity, archive hash, safe archive contents, executable path, and executable hash; SidecarEnsure's package-current shortcut should match that safety level rather than only trusting manifest/archive hashes (`src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs`).
- Existing launcher tests currently expect both launchers to contain `--include-managed-wsl-package`; implementation must update that expected behavior for `run-windows.cmd`.
- Current docs still describe both Windows launchers as pre-running SidecarEnsure; implementation must update those docs when behavior changes.

## Recommended Implementation Plan

### Phase 1: Make `run-windows.cmd` build-target authoritative

1. Remove the explicit pre-build `dotnet run --project tools\OpenCodeAvalonia.SidecarEnsure\... --include-managed-wsl-package` from `run-windows.cmd`.
2. Change `run-windows.cmd` to call `dotnet build` for `samples\OpenCodeAvalonia.ZellijSampleHost\OpenCodeAvalonia.ZellijSampleHost.csproj` with the same artifact root/configuration and with build targets enabled:
   - `OpenCodeAvaloniaEnsureDevSidecar=true`
   - `OpenCodeAvaloniaPackageManagedWslSidecar=true`
3. After build succeeds, verify the expected app executable exists under the artifact output and launch that executable directly with `start /wait`, mirroring the `debug-windows.cmd` shape.
4. Preserve existing default workspace behavior and argument forwarding behavior unless a separate explicit argument-fidelity task is promoted.
5. Preserve managed WSL build distro validation/pass-through behavior. The validation can remain in the launcher so invalid env input fails before MSBuild/SidecarEnsure, but the build target remains the only runtime-asset staging authority.
6. Remove the now-obsolete `OpenCodeAvaloniaEnsureDevSidecar=false` environment state from `run-windows.cmd` because the build target, not a prewarm pass, owns sidecar staging.
7. Launch with an explicit `start` title and `/wait`; do not add a literal `--` separator when launching the built exe directly because `--` only belonged to `dotnet run` command-line separation.

Expected result: warm launches still run MSBuild's incremental build checks and build-target sidecar/package checks, but avoid the current duplicate SidecarEnsure/package pass and avoid `dotnet run` app-launch overhead.

### Phase 2: Keep project build targets, but make their work internally fast

1. Do not remove or bypass `EnsureOpenCodeDevSidecar` / `PackageOpenCodeManagedWslSidecar` from the sample host project files for normal builds.
2. Keep target-level behavior safe for IDE and developer builds: if the target runs, it must validate provenance and produce the app-local assets or fail clearly.
3. Prefer improving `SidecarEnsure` fast exits over adding timestamp-only MSBuild `Inputs`/`Outputs` unless the output stamp fully represents identity and hash freshness.

Expected result: IDE/developer builds remain authoritative and safe; speed comes from accurate no-op work inside the tool, not from skipping validation.

### Phase 3: Add managed WSL package app-output current check

Add a `SidecarEnsure` fast path before repackaging that returns early only when `--force` is not set and all of these are true:

- expected package directory exists under target output
- `opencode-runtime/linux-x64/opencode-linux-x64-baseline.tar.gz` exists
- `opencode-runtime/linux-x64/opencode-wsl-sidecar.manifest.json` exists
- manifest identity matches expected schema/version/runtime/repository/fork commit
- manifest executable hash matches the resolved package source executable hash
- manifest archive hash matches the existing archive file hash
- archive file name/path matches the runtime provisioner's expected asset contract
- archive contents pass runtime-equivalent validation, including safe single executable entry shape and executable entry hash matching the manifest/source expectation

This is not a timestamp shortcut; it is a manifest/hash/provenance shortcut.

If the app-output package exists but fails this current check, the default behavior is to repackage when the package source/provenance is available. Fail clearly only when source/provenance cannot be proven or safe regeneration is impossible.

Expected result: warm builds stop rewriting the tar.gz and manifest when the app-output package is already current.

### Phase 4: Move managed WSL default cache fast path earlier where safe

Investigate and implement a cheap managed WSL identity/cache check before `EnsureUpstreamCheckoutMatchesParentGitlinkAsync` when all required identity input files are already present and `--force` is not set.

Safe shape:

1. Read parent gitlink.
2. Verify required upstream identity input files are present.
3. Create expected Linux sidecar identity from repo-selected inputs.
4. If repo-local Linux cache stamp/executable are current by identity/hash, return the cached executable without submodule update/status probes.
5. If any input is missing, stale, mismatched, or unreadable, fall back to today's strict submodule/update/status path.
6. If implementation cannot prove this early return preserves the intended safety level, defer Phase 4 instead of weakening the current submodule update/status/HEAD-vs-gitlink validation.

Expected result: warm managed WSL package staging avoids WSL git/submodule probes when the repo-local Linux sidecar cache is already stamp/hash-current.

### Phase 5: Consider direct `debug-windows.cmd` alignment only after `run-windows.cmd`

After the Zellij launcher plan lands and is proven, review whether `debug-windows.cmd` should receive the same build-target-authority treatment if it still does duplicate explicit prewarm plus package target work. Keep this as a follow-up unless the implementation evidence shows the same duplication is trivial and safe to remove in the same slice.

## Explicit Non-Goals

- No debug timing instrumentation.
- No unsafe launch-only fast path based solely on executable existence.
- No default `--no-build` or `--no-restore` route.
- No weakening sidecar provenance, hash, version, runtime identifier, expected fork commit, or package manifest checks.
- No removal of build-target runtime asset staging from IDE/developer builds.
- No Windows UI launch by agents unless the operator explicitly authorizes that exact launch for that task.
- No PowerShell/native launcher rewrite unless argument-fidelity problems are separately promoted.

## Validation Plan For Implementation

Minimum source-level validation after implementation:

1. Focused unit tests for `SidecarEnsure` managed WSL fast paths, including:
   - warm app-output package skips archive rewrite only when runtime-equivalent package validation passes and manifest/archive/source hashes are current
   - stale source executable hash repackages
   - stale archive hash repackages when source/provenance is available
   - stale/wrong identity repackages or fails clearly
   - `--force` bypasses warm app-output and default-cache shortcuts
   - warm default Linux cache avoids WSL process requests and submodule/status probes only when identity inputs and stamp are current
   - missing identity inputs fall back to strict path
2. Focused launcher/source review for `run-windows.cmd`:
   - no explicit duplicate prewarm remains
   - build target properties keep sidecar/package staging enabled
   - executable existence is checked only after successful build
   - launch preserves no-argument home workspace behavior and explicit argument forwarding
   - launch uses an explicit `start` title and does not forward a `dotnet run`-only `--` separator
3. Update existing launcher static tests that currently require `--include-managed-wsl-package` in both launchers; after implementation, `run-windows.cmd` should prove package staging through the build target instead.
4. Update launcher docs that currently say both Windows launchers pre-run `SidecarEnsure`.
5. Run targeted tests covering modified `SidecarEnsure` behavior.
6. Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for code changes unless a precise blocker is recorded.
7. Run docs/script hygiene checks appropriate to touched files.
8. Slow risk groups are not required by default if implementation is limited to `run-windows.cmd`, `SidecarEnsure`, static tests, and docs. Run matching `Risk=<area>` groups only if runtime managed WSL launch/provisioning or current-RID runtime sidecar resolver/provenance behavior changes.

Manual/operator validation after implementation:

- A Windows PowerShell `run-windows.cmd` smoke remains manual/operator-owned unless explicitly delegated.
- Manual evidence should distinguish cold/stale and warm/current cases, but does not require agent-added timing instrumentation.

## Risks And Mitigations

- **Risk: stale app launched if direct exe path is introduced incorrectly.** Mitigate by requiring successful `dotnet build` before direct exe launch; never use exe-exists as the build freshness proof.
- **Risk: IDE builds stop staging runtime assets.** Mitigate by keeping sample project build targets authoritative and enabled by default.
- **Risk: timestamp-based MSBuild skip misses provenance changes.** Mitigate by preferring `SidecarEnsure` manifest/hash/stamp checks over target-level `Inputs`/`Outputs` until complete identity coverage is proven.
- **Risk: managed WSL package fast path skips needed submodule validation.** Mitigate by only allowing early return when required identity inputs and repo-local cache stamp/hash are current; otherwise fall back to today's strict validation.
- **Risk: argument forwarding edge cases remain in `.cmd`.** Accepted for this scope; promote a separate PowerShell/.NET launcher only if concrete argument corruption is observed.

## Open Questions Before Implementation

None. Current user decisions are sufficient to implement the recommended plan.

## Flat Done Ledger

- [x] Created plan-only task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-run-windows-build-target-plan` on branch `ai/run-windows-build-target-plan` from `origin/dev`.
- [x] Recorded the user's clarified requirements: no timing instrumentation, no safety-reducing shortcuts, build target authoritative, duplicate work removed.
- [x] Captured read-only investigation evidence and subagent lane identifiers.
- [x] Drafted implementation phases, non-goals, validation plan, risks, and open-question status.
- [x] Prepared this plan-only handoff for local task-branch commit.
- [x] Ran max-confidence review with four read-only investigate lanes and recorded the synthesized conservative defaults.
- [x] Updated `run-windows.cmd` to remove the explicit SidecarEnsure pre-run, run `dotnet build` with sidecar/package build targets enabled, verify the expected Zellij exe, and launch the built exe directly with `start /wait`.
- [x] Added SidecarEnsure app-output managed WSL package current validation gated by `!Force`, requiring manifest identity, archive filename/hash, safe archive contents, executable entry hash, and resolved source executable hash before skipping repackaging.
- [x] Kept stale app-output behavior safe: stale source hash, stale/corrupt archive, wrong identity, unreadable package proof, or `--force` repackages when source/provenance is available.
- [x] Implemented the Phase 4 early default Linux cache shortcut only for the stamped, hash-current identity-input case before submodule/status probes; stale or missing identity evidence still falls back to strict submodule clean/HEAD validation.
- [x] Updated launcher/package tests for the new `run-windows.cmd` behavior, app-output package fast path, stale source/archive repackaging, `--force` bypasses, and default-cache shortcut semantics.
- [x] Updated launcher/runtime docs in `docs/playbooks/agent-workflow-scripts.md`, `docs/architecture/current-state.md`, and `README.md`.
- [x] Fixed independent review findings: Phase 4 cheap identity creation now falls back to strict source validation when identity inputs are missing, malformed, unreadable, or otherwise cannot produce cheap identity; added focused tests for missing/malformed identity fallback and wrong manifest identity repackaging.

## Manual Blocker And Bypass Ledger

- Windows UI launch/manual smoke is not run for this implementation task by repo/user policy. It remains a manual/operator validation route for `run-windows.cmd` cold/stale and warm/current cases.
- No unsafe exe-exists/no-build/no-restore shortcut, timing instrumentation, `debug-windows.cmd` behavior change, push, merge, cleanup, amend, rebase, or extra worktree/branch was added.
