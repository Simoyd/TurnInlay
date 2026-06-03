# WSL Bun Path Resolution Fix Plan

## Status

- Phase: implementation
- Last updated: 2026-06-03
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-bun-bootstrap`
- Branch: `ai/wsl-bun-bootstrap`

## Goal

Fix managed WSL sidecar auto-build failures found during Windows UNC launcher proof, including `missing required WSL-side build tool: bun` when Bun is installed under a user path and tracked source archive symlink rejection for safe upstream in-tree symlinks. Follow-up runtime startup work also fixes the live managed WSL `401` caused by accepting a stale/default-port sidecar endpoint before proving generated-auth health.

## Evidence

- Operator screenshot showed SidecarEnsure reached WSL auto-build and failed on `command -v bun` inside `Ubuntu-24.04`.
- Local WSL inspection confirmed Bun is installed at `/home/operator/.bun/bin/bun` with version `1.3.14`.
- The failing SidecarEnsure path used noninteractive WSL probes and later invoked bare `bun`, which can miss user install paths that are normally added by shell startup configuration.
- Follow-up operator screenshot showed the WSL build reached source preparation and failed with `Tracked source archive contains symlinks; refusing managed WSL sidecar auto-build input.`
- The selected upstream tree has tracked Git symlinks, including shared app/web public assets and VS Code extension images, so rejecting every archive symlink blocks valid tracked source.
- Follow-up operator screenshot showed a safe in-tree directory symlink target (`packages/console/app/public/email -> ../../mail/emails/templates/static`) failed because the first materializer only accepted regular files.
- Follow-up operator screenshot showed the managed WSL build invoked the resolved absolute Bun path for `run build`, but the package build script then failed on nested bare `bun` because the resolved Bun directory was not on `PATH`.
- Follow-up live runtime report showed ManagedWsl launch against `Ubuntu-24.04` reached build success but failed during `OpenCodeRuntimeSession.EnsureHealthyAsync` with `OpenCode request failed with status 401` for existing session `session-id-0502`.
- Read-only auth analysis found generated per-launch credentials were applied by transport, but managed WSL startup accepted endpoint shape only; upstream port `0` can default to `4096`, allowing a stale forwarded/Windows sidecar with different Basic auth to satisfy readiness shape and fail later at session health.
- Follow-up validation after commit `1603198` passed `OpenCodeServerProcessLaunchTests`, but process inspection found live `tail -f /tmp/oca-runner-test.../oca-livenesscleanup.stdout` descendants from the generated-runner Linux shell test, proving the test could pass while leaving owned runner/log-reader processes alive.

## Scope

- Resolve Bun in WSL from `command -v bun`, `$BUN_INSTALL/bin/bun`, `$HOME/.bun/bin/bun`, `/usr/local/bin/bun`, or `/usr/bin/bun`.
- Use the resolved absolute WSL Bun path for install, build, version/stamp data, and tests.
- Preserve fail-closed behavior when Bun is truly missing or the version mismatches `packageManager`.
- Do not download, bootstrap, or install Bun.
- Materialize tracked source-archive symlinks only when their targets resolve to regular files or directories inside the extracted source tree.
- Continue rejecting absolute, escaping, missing-target, unsupported-target, and unmaterialized symlinks.
- Before invoking the package build, prepend the resolved Bun path directory from `$2` to `PATH` and export it so package scripts and build subprocesses can resolve nested bare `bun` without shell profiles or host `PATH`.
- For runtime-owned managed WSL launch with requested port `0`, resolve a concrete non-`4096` host-loopback port before building the runner command while preserving requested-port lease identity for shared sidecar reuse.
- Add an authenticated startup `/global/health` probe before `OpenCodeServerProcess.StartAsync(...)` returns; non-success responses fail closed with redacted error text.
- Dispose the owned process/runner immediately on startup-health failure so failed startup does not strand owned resources.
- Fix the validation-created generated-runner process leak by ensuring the product runner tracks and stops both `tail -f` log readers and the Linux shell test starts the generated runner in an owned process group with close-stdin, wait, and owned-PGID fallback cleanup.

## Done Ledger

- [x] Verified local WSL has Bun at `/home/operator/.bun/bin/bun`.
- [x] Rejected launcher best-effort bypass as the wrong fix for this report.
- [x] Patched SidecarEnsure to resolve and use absolute WSL Bun paths.
- [x] Added focused fake-runner regression coverage for user-installed Bun path resolution.
- [x] Identified tracked upstream source symlinks as the next Windows UNC launcher failure.
- [x] Patched SidecarEnsure source preparation to materialize safe in-tree archive symlinks as regular files before the final no-symlink check.
- [x] Added prepare-script assertions for safe symlink materialization and ordering.
- [x] Patched SidecarEnsure source preparation to also materialize safe in-tree directory symlinks and avoid the process-substitution loop that emitted noisy Bash context errors on failure.
- [x] Reopened for the nested package-script bare `bun` failure after the outer build used the resolved absolute Bun path.
- [x] Patched the managed WSL build shell to derive the Bun directory from `$2`, prepend/export `PATH`, and only then invoke `"$2" run build`.
- [x] Added focused fake-runner regression coverage that fails the build with `bun: command not found` unless the PATH setup appears before `"$2" run build`.
- [x] Run focused SidecarEnsure tests.
- [x] Run build/fast-suite validation for the nested bare-Bun follow-up and record the final passing fast-suite lane.
- [x] Record that the local Bun temp repro did not reproduce the operator screenshot failure because Bun `1.3.14` injected a temporary Bun path for package scripts, so it is not proof against the operator environment.
- [x] Commit local task-branch handoff for earlier fixes.
- [x] Commit local task-branch handoff for the nested bare-Bun follow-up.
- [x] Reopened for live managed WSL runtime `401` after build success.
- [x] Patched managed WSL runtime launch resolution to convert requested port `0` to a concrete non-`4096` loopback port before runner launch while preserving requested-port lease identity for shared sidecar reuse.
- [x] Patched `OpenCodeServerProcess.StartAsync(...)` to probe `/global/health` with generated Basic credentials before returning the owned process.
- [x] Ensured startup-health failure disposes the partial process through the existing startup `try`/`catch` disposal path.
- [x] Added focused tests for managed WSL concrete port selection, runner argument propagation, authenticated startup-health success, and `401` rejection/redaction/process cleanup.
- [x] Ran focused server-process launch tests for the 401/port follow-up.
- [x] Ran full fast-suite validation and diff hygiene checks for the 401/port follow-up.
- [x] Reopened for validation-created managed WSL generated-runner `tail -f` leaks after the focused launch tests passed.
- [x] Patched the generated runner script to use explicit FIFOs and track/kill/wait both `tail -f` PIDs and reader-loop PIDs during cleanup.
- [x] Patched the Linux generated-runner shell test to run the runner under `setsid`, close stdin before fallback, wait for normal cleanup, and escalate only to the owned runner process group if needed.
- [x] Run focused launch-test validation, SidecarEnsure regression validation, solution build, full fast-suite validation, diff hygiene, conflict-marker scan, and delayed process-scan proof for the leak follow-up.
- [x] Reopened handoff lane for local task-branch commit of the managed WSL generated-runner leak follow-up only; push, merge, and cleanup remain out of scope.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows UNC launcher proof | Blocked / manual | Required to prove the operator's `run-windows.cmd` path now sees `/home/operator/.bun/bin/bun`; agents do not run GUI launchers without explicit authorization. |
| Live Windows managed WSL runtime proof | Blocked / manual | Required to prove the operator's exact Windows/Ubuntu managed WSL session no longer hits stale/default-port `401`; agents do not run GUI launchers or app smoke paths without explicit authorization. |
| Installing/upgrading Bun | Out of scope | This fix only resolves existing WSL-side Bun installations; it does not bootstrap/download tools. |
| Unsafe upstream symlinks | Fail closed | Absolute, escaping, missing-target, unsupported-target, or unmaterialized source symlinks remain rejected rather than copied through the managed WSL auto-build input. |
| Local task-branch commit for leak follow-up | In scope for handoff lane | Commit only the managed WSL generated-runner leak fix and plan update; do not push, merge, or clean up. |

## Validation Plan

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1`
- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeServerProcessLaunchTests"`
- `git diff --check`
- Conflict-marker scan over touched files.

## Lifecycle Ledger

- 2026-06-03: Created after verifying the local WSL Bun install exists but SidecarEnsure relied on noninteractive bare `bun` lookup.
- 2026-06-03: Focused SidecarEnsure tests passed `35/35`; solution build passed with `0` warnings/errors; full fast suite passed cleanly.
- 2026-06-03: Reopened for the next Windows UNC launcher failure after Bun resolution: tracked upstream source archive symlinks were rejected before the WSL build could continue.
- 2026-06-03: Symlink follow-up validation passed: focused SidecarEnsure tests `35/35`; WSL-local shell materialization smoke; solution build with `0` warnings/errors; full fast suite `1096/1096`; `git diff --check`; conflict-marker scans.
- 2026-06-03: Reopened again for the next Windows UNC launcher failure: a safe in-tree directory symlink was rejected as not a regular file.
- 2026-06-03: Directory-symlink follow-up validation passed: exact shell smoke for file and directory symlinks; focused SidecarEnsure tests `35/35`; solution build with `0` warnings/errors; full fast suite `1096/1096`; `git diff --check`; conflict-marker scans.
- 2026-06-03: Reopened again for the next Windows UNC launcher failure: nested package-script bare `bun` was not visible even though the outer build used `/home/operator/.bun/bin/bun`.
- 2026-06-03: Nested bare-Bun follow-up validation passed: focused SidecarEnsure tests `35/35`; solution build with `0` warnings/errors; full fast suite `1096/1096`; `git diff --check`; conflict-marker scan over touched files. A real local Bun temp repro under `/tmp/opencode` did not reproduce the operator screenshot failure because Bun `1.3.14` injected `/tmp/bun-node-.../bun` into package-script `PATH`; treat that as not proof against the operator environment. Windows UNC launcher proof was not run because agents do not run GUI launchers without explicit authorization.
- 2026-06-03: Reopened for live managed WSL runtime `401` after build success. Implemented concrete non-`4096` managed WSL port selection before runner launch, preserved requested-port lease identity for shared sidecar reuse, and added an authenticated startup `/global/health` probe that disposes the owned process on `401`/non-success. Validation passed: focused launch tests `23/23`; full fast suite `1096/1096`; `git diff --check`; conflict-marker scans for touched source/docs/plan file types.
- 2026-06-03: Reopened for validation-created generated-runner leaks where `OpenCodeServerProcessLaunchTests` could pass while leaving `tail -f` processes under `/tmp/oca-runner-test.../oca-livenesscleanup.*`. Initial source/test fix implemented before focused validation exposed a metadata cleanup race.
- 2026-06-03: Leak follow-up validation passed after one metadata-race diagnostic failure was fixed by sharing cleanup between the liveness subprocess and parent trap. Final focused `OpenCodeServerProcessLaunchTests` passed `23/23`; post-launch-test and final delayed process scans showed no matching `oca-runner-test`, `oca-livenesscleanup`, or `managed-wsl-runner` processes except the scan commands themselves; focused `SidecarEnsureManagedWslPackageTests` passed `35/35`; solution build without sidecar packaging passed with `0` warnings/errors; full fast suite passed `1099/1099`; `git diff --check` passed; exact conflict-marker scan found no matches.
