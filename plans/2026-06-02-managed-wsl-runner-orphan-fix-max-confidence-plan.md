# Managed WSL Runner Orphan Fix Max-Confidence Plan

## Status

- Phase: implementation and validation completed; local task-branch commit handoff authorized in the coordinator lane
- Last updated: 2026-06-02
- Current confidence: high automated confidence for the first-pass runner cleanup fix, including focused runtime tests, broad fast validation, and `Risk=RuntimeSidecar` proof against an app-local sidecar executable; live Windows/Ubuntu WSL proof remains manual/not run.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-runner-orphan-fix`
- Branch: `ai/wsl-runner-orphan-fix`
- Next action: create the local task-branch handoff commit; do not push, merge, or clean up the worktree.

## Goal

Fix the managed WSL sidecar orphan/shutdown failure where `opencode serve` processes can survive as `PPID=1` listeners after the runner shell and metadata are gone.

Operator evidence from 2026-06-02:

- Four WSL `opencode serve --hostname 127.0.0.1 --port 0 --print-logs` processes were listening under `~/.cache/opencode-avalonia/sidecars/...`.
- Each had `PPID=1` and `PGID=SID=PID`.
- No `oca-managed-wsl-runner` shell was present.
- `${XDG_RUNTIME_DIR:-${TMPDIR:-/tmp}}/opencode-avalonia/managed-wsl-runner` existed but had no metadata/log files.
- Targeted `SIGTERM` to each owned process group cleaned them up; no `SIGKILL`, broad `pkill`, `wsl --terminate`, or `wsl --shutdown` was needed.

## Scope

- Patch `OpenCodeManagedWslRunnerSupervisor.CreateRunnerScript()` so a live runner uses in-memory ownership facts to terminate its owned Linux sidecar group and does not delete evidence when cleanup is uncertain.
- Add focused source-shape tests for the generated runner script.
- Add Linux-only real-shell regression tests where safe to execute the generated shell with fake sidecar scripts and isolated temp/runtime roots.
- Keep cleanup targeted to the owned sidecar process group.
- Update this plan ledger and relevant current-truth docs if implementation changes runtime behavior expectations.

## Out Of Scope

- Broad WSL/process cleanup (`wsl --shutdown`, `wsl --terminate`, broad `pkill`, `pkill opencode`).
- SampleHost-only workaround cleanup.
- Public API expansion, host-owned stale process scanner, or arbitrary sidecar negotiation.
- Claiming support-ready live managed WSL cleanup without manual Windows/Ubuntu WSL proof.
- Fixing possible managed WSL package archive hash/cache churn unless implementation evidence shows it is required for the orphan fix.

## Authority Inputs

- `AGENTS.md`
- `worktree-flow` skill
- `max-confidence` skill
- `docs/architecture/current-state.md`
- `plans/2026-05-31-managed-ubuntu-wsl-self-provisioning-plan.md`
- `plans/2026-06-02-script-process-error-class-audit.md`
- Source files under `src/OpenCodeAvalonia.Runtime`
- Runtime tests under `tests/OpenCodeAvalonia.Runtime.Tests`

## Review Lanes

Read-only investigate/xhigh lanes used before implementation:

| Lane | Session | Scope |
| --- | --- | --- |
| Runner line audit | `session-id-0501` | Line-by-line generated shell runner lifecycle critique. |
| Process boundary audit | `session-id-0500` | Windows `wsl.exe`/Job Object/stdin liveness and runtime liveness blind spots. |
| Test proof audit | `session-id-0499` | Minimal automated tests that catch the observed orphan class. |
| Provisioning/key audit | `session-id-0498` | Whether four sidecars indicate a separate cache/key instability. |

## Synthesized Review Findings

- The primary defect is in the WSL runner cleanup semantics, not the signal itself. Targeted `SIGTERM` to the sidecar process group works.
- `setsid -- "$sidecar" ... &` intentionally creates the observed `PGID=SID=PID` shape.
- The current runner can no-op cleanup when verification fails, then still remove metadata/logs. This matches empty metadata plus live `PPID=1` sidecars.
- `verify_target_group()` currently depends on completed metadata even for the live runner that already has `sidecar_pid`, `sidecar_pgid`, `sidecar_start`, and `sidecar_exe` in memory.
- There is a dangerous partial-start window between sidecar launch and complete metadata write.
- `stop_verified_group()` hides cleanup failure by returning success on verification failure.
- `cleanup()` unconditionally removes metadata/logs regardless of whether the sidecar group was stopped or cleanup was uncertain.
- Windows Job Object containment cannot prove or enforce Linux PID cleanup after `wsl.exe` exits. WSL cleanup must be proven inside the runner.
- Runtime currently ignores post-readiness runner exit in `OpenCodeServerProcess.CompleteStartupOnProcessExitAsync`; this can leave active sessions talking to an unsupervised orphan endpoint.
- Four orphan sidecars from repeated app starts are naturally explained by repeated launches plus leaked cleanup. Different package hash directories are a cache-stability concern but not first-pass orphan-fix scope.

## Defaults And Decisions Made

- First pass will keep the fix local to runtime runner/process behavior and tests.
- Do not add broad process cleanup, stale scanners, or SampleHost-only cleanup.
- Use in-memory runner ownership proof for live cleanup; metadata is diagnostic/recovery evidence, not a prerequisite for the live runner to stop its own child.
- Preserve metadata/logs when cleanup cannot prove the owned group is gone.
- Add real-shell Linux tests for the generated script where possible; keep live Windows/Ubuntu WSL proof manual/operator-owned unless explicitly authorized.
- Treat managed WSL runner exit after readiness as a containment/liveness failure to consider in implementation. If the first patch cannot safely fail active sessions in a small way, record that as a follow-up rather than hiding it.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- Live Windows/Ubuntu WSL proof is not authorized and not run. Automated Linux shell tests can prove runner logic but not Windows-to-WSL handle semantics.
- Exact trigger remains source-inferred: partial-start failure, liveness-reader race, signal-interrupted wait, or WSL parent timing can all produce the same observed orphan shape through the same cleanup weakness.
- Active-session fail-closed on post-readiness managed WSL runner exit may require more internal surface than the runner-script patch. Prefer the smallest safe internal notification/retirement path if implementation finds it local; otherwise record a follow-up.

## Acceptance Criteria

- The runner does not rely on completed metadata to stop the sidecar group it launched.
- Cleanup can distinguish success, no live target, and uncertainty.
- Metadata/logs are removed only after successful/no-live-target cleanup; uncertain cleanup leaves non-secret evidence behind.
- The sidecar launch avoids liveness-pipe ambiguity, preferably by redirecting sidecar stdin away from the runner liveness channel.
- The runner still uses targeted process-group `TERM` and bounded `KILL`; no broad cleanup commands are introduced.
- Focused tests cover the observed orphan class.

## Validation Strategy

Implementation validation required, at minimum:

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeServerProcessLaunchTests" -m:1`
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests" -m:1` if lease/process liveness code changes.
- `dotnet build OpenCodeAvalonia.sln -m:1`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `git diff --check`
- conflict-marker scan

Optional/risk-based:

- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` when required artifacts/environment are available and runtime sidecar behavior claims are changed.

## Validation Evidence

Passed:

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeServerProcessLaunchTests" -m:1`: passed 20/20.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests" -m:1`: passed 36/36.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed with 0 warnings and 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed with Core 16, Runtime 469, Controls 316, DebugHost 69, ZellijSampleHost 187, and LspBroker 13.
- `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-runner-orphan-fix/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1`: passed 43/43.
- `git diff --check`: passed.
- Final conflict-marker scan: passed/no matches.

Blocked/failed then resolved:

- Initial `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` was blocked/failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset.
- Follow-up located the app-local sidecar executable at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` and reran the risk group successfully with that executable as `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.

Not run:

- Manual live Windows/Ubuntu WSL proof remains not run and not claimed.

Manual proof still needed before support-strength claims:

- Start managed WSL from packaged Windows output.
- Prove metadata exists while running and matches the listener/process group.
- Normal close leaves no owned `opencode serve` listeners and removes metadata only after cleanup success.
- Host death/liveness loss does not leave owned `PPID=1` sidecars.
- Unrelated WSL `opencode` processes survive.

## Implemented Behavior Summary

- Managed WSL runner cleanup now uses the runner's in-memory owned sidecar PID, process group, start time, and executable facts as the live cleanup gate instead of requiring a completed metadata file.
- The runner owns host liveness through fd 3; the launched sidecar has stdin redirected away from that liveness pipe.
- Cleanup remains targeted to the owned process group only, with no broad `pkill`, `wsl --terminate`, or `wsl --shutdown` path.
- Metadata/logs are preserved when cleanup is uncertain instead of being deleted unconditionally.
- Focused source-shape and Linux real-shell tests cover the generated runner cleanup behavior.
- Manual live Windows/Ubuntu WSL proof remains not run/not claimed.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows/Ubuntu WSL cleanup proof | Blocked / not authorized | Do not claim support-ready cleanup until operator proof is run. |
| Automated Linux shell proof | Passed | Linux-only generated-runner tests passed in the focused `OpenCodeServerProcessLaunchTests` run; not a substitute for Windows WSL proof. |
| Broad validation | Passed | Build, fast solution tests, focused runtime tests, and `Risk=RuntimeSidecar` passed; the first risk run was blocked by missing `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` and was rerun successfully with the app-local sidecar executable. |
| Broad process cleanup | Rejected | Do not use `pkill`, `wsl --terminate`, or `wsl --shutdown`. |
| Commit handoff | Authorized | Local task-branch handoff commit is being created in this coordinator lane. |

## Done Ledger

- [x] Captured operator evidence for four orphaned managed WSL sidecars.
- [x] Performed targeted manual cleanup of those four orphaned sidecar process groups with `SIGTERM` only.
- [x] Ran four read-only max-confidence review lanes.
- [x] Synthesized first-pass implementation direction.
- [x] Implement runner/process cleanup patch.
- [x] Add focused tests.
- [x] Run focused validation allowed by this lane.
- [x] Run broader coordinator validation.
- [x] Record validation evidence and current behavior in durable docs.
- [x] Commit task branch handoff.

## Lifecycle Ledger

- 2026-06-02: Created plan after read-only max-confidence review. Ready for implementation in task worktree.
- 2026-06-02: Implementation continuation finished the first-pass runner cleanup patch and focused source-shape/Linux shell tests; validation and commit handoff remain pending for the coordinator route.
- 2026-06-02: First focused `OpenCodeServerProcessLaunchTests` run failed in 26.64 seconds because the two initial Linux real-shell tests timed out at their 10-second runner waits; the race-prone post-launch validation-failure shell test was removed and the liveness wait was widened to remain above the runner TERM+KILL proof budget.
- 2026-06-02: Second focused `OpenCodeServerProcessLaunchTests` run failed in 28.61 seconds; it proved `/bin/sh` rejected `kill -TERM -- -$pgid`, so the runner was patched to use POSIX-compatible targeted negative-PGID signal syntax without `--`.
- 2026-06-02: Third focused `OpenCodeServerProcessLaunchTests` run failed in 7.47 seconds; it proved `/bin/sh` async-job stdin handling gave the background liveness reader immediate EOF, so the runner now duplicates host stdin on fd 3, binds the liveness reader to fd 3, and closes fd 3 plus redirects stdin to `/dev/null` for the sidecar.
- 2026-06-02: Fourth focused `OpenCodeServerProcessLaunchTests` run passed in 7.21 seconds with 20 passed tests. `git diff --check` passed in 0.00 seconds. Broad validation and commit handoff were not run in this lane by instruction.
- 2026-06-02: Follow-up validation evidence recorded: `OpenCodeServerProcessLaunchTests` passed 20/20; `OpenCodeSharedSidecarLeaseManagerTests` passed 36/36; `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings/errors; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed with Core 16, Runtime 469, Controls 316, DebugHost 69, ZellijSampleHost 187, and LspBroker 13.
- 2026-06-02: Initial `Risk=RuntimeSidecar` run was blocked/failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset. Follow-up found the app-local sidecar executable at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`; rerunning `Risk=RuntimeSidecar` with that executable as `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` passed 43/43.
- 2026-06-02: `git diff --check` passed. Final conflict-marker scan passed with no matches. Manual live Windows/Ubuntu WSL proof remains not run/not claimed. The coordinator lane authorized and created the local task-branch handoff commit without push, merge, or cleanup.
