# Managed WSL Runner Stability And Containment Plan

## Status

- Phase: implementation lane in progress / review-gap fixes applied pending broader validation and handoff
- Last updated: 2026-06-03
- Current confidence: high for source-level runner contract hardening; live Windows/Ubuntu WSL crash behavior remains unproven until the opt-in lifecycle test or manual proof is run
- Next action: coordinator should run broader validation/handoff review; do not treat this plan as merged/coordinator-complete until a separate handoff lane commits/validates it
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-runner-stability`
- Branch: `ai/wsl-runner-stability`

## Goal

Lock the Managed WSL runner into a small, stable, line-reviewable runtime foundation component whose purpose is lifecycle containment for one runtime-owned Linux sidecar process group. The runner must not become a feature bucket as Managed WSL support grows.

The desired philosophy is:

> The WSL runner is the WSL-side lifecycle authority. It should be boring, minimal, auditable, and stable. It starts exactly one parent-selected sidecar in an owned Linux process group, watches host liveness, and cleans only that owned group. Everything else stays in the .NET runtime parent.

## Scope

- Document runner philosophy, ownership boundaries, invariants, anti-goals, proof gates, and future implementation handoff.
- Treat the current generated shell runner as an internal adapter that should be frozen to correctness/safety changes only.
- Plan future simplification/hardening without changing code in this slice.
- Capture read-only xhigh review synthesis and remaining proof gaps.
- Record the cross-platform containment doctrine only as background: when the OS cannot directly guarantee sidecar termination on host death, use a tiny repo-owned supervisor/runner; do not implement Linux/macOS work in this WSL slice.

## Out Of Scope

- No implementation in this planning slice.
- No code minimization, shell rewrite, native helper, tests, builds, process cleanup, or live WSL validation in this slice.
- No GUI launcher proof.
- No broad WSL cleanup strategy such as `pkill`, `wsl --terminate`, or `wsl --shutdown`.
- No claim of hard Windows Job Object parity for Linux WSL PIDs.

## Authority Inputs

- `AGENTS.md`: product boundary, worktree flow, manual GUI boundary, no broad WSL cleanup.
- `docs/architecture/current-state.md`: current Managed WSL runner truth and unclaimed live proof.
- `docs/decisions/2026-05-28-managed-sidecar-process-containment.md`: Windows Job Object containment limits and proof needs.
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslRunnerSupervisor.cs`: current generated runner.
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedSidecarProcessLauncher.cs`: Windows process/job/dispose behavior.
- `src/OpenCodeAvalonia.Runtime/OpenCodeServerProcess.cs`: startup, readiness, and post-readiness exit behavior.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeServerProcessLaunchTests.cs`: source and shell-level runner tests.

## Review Lanes

Read-only xhigh review lanes used on 2026-06-03:

| Lens | Task/session | Main outcome |
| --- | --- | --- |
| Runner minimality and auditability | `session-id-0493` | Runner should own only lifecycle primitives; parent should own policy; raw readiness fallback and FIFO/tail complexity are auditability risks. |
| Lifecycle/containment correctness | `session-id-0492` | Windows Job Object is not Linux containment; host-crash cleanup remains unclaimed until live proof; post-readiness runner exit must become a fail-closed concern. |
| Validation/proof quality | `session-id-0491` | Use proof tiers: source, shell, opt-in live WSL non-GUI, manual GUI/operator; strong claims blocked on live Windows/Ubuntu WSL proof. |
| Architecture/product boundary | `session-id-0490` | Freeze generated shell as narrow internal adapter; plan native helper later behind same protocol; do not add feature policy to runner. |

Additional max-confidence read-only lanes used on 2026-06-03:

| Lens | Task/session | Main outcome |
| --- | --- | --- |
| Runner contract minimality/auditability | `session-id-0489` | Add shell dependency and reentrancy/idempotency review points; enforce concrete port at runner boundary, not only parent path. |
| Lifecycle/containment failures | `session-id-0488` | Treat raw marker spoofing, active-lease runner loss, cleanup idempotency, and live WSL fd/Job ordering as material risks. |
| Readiness/auth/port/lease gates | `session-id-0487` | Make marker readiness parent-authoritative, fail closed on post-readiness runner exit, and treat raw runner logs as sensitive diagnostics. |
| Validation/proof strategy | `session-id-0486` | Split fake-sidecar lifecycle proof from repo-selected custom-sidecar product proof; add negative readiness and ownership tests. |
| Security/privacy/destructive cleanup | `session-id-0485` | Preserve same-user desktop threat model; do not call preserved stdout/stderr non-secret unless redacted before persistence. |
| Product boundary/handoff | `session-id-0484` | Keep implementation under runtime/tests/internal docs; live WSL tests must be opt-in and not default fast-path or GUI routes. |

## Runner-Owned Responsibilities

The runner may own only these responsibilities:

1. Accept the parent-selected executable path, loopback host, concrete port, pure/diagnostics flags, and launch id.
2. Keep a host-owned liveness fd open and watch it continuously.
3. Launch exactly one sidecar with `setsid` so the sidecar PID is the owned Linux process group id.
4. Record in-memory PID/PGID/start/executable facts for the launched sidecar.
5. Emit a machine-readable readiness marker for a validated loopback endpoint.
6. Forward stdout/stderr enough for parent startup diagnostics.
7. On liveness loss, signal, or runner exit, terminate only the owned Linux process group with TERM, bounded wait, then KILL.
8. Stop runner-owned log readers/watchers.
9. Preserve private diagnostics/metadata/logs when cleanup is uncertain; delete them only when cleanup is proven clean or no live target remains and do not describe preserved raw logs as non-secret unless future code proves redaction.

## Cross-Platform Doctrine Background

This WSL plan follows the same managed-sidecar containment doctrine recorded in `plans/2026-05-28-managed-sidecar-containment-plan.md`:

- If the platform has a reliable OS containment primitive for host-owned child processes, establish it before the sidecar is allowed to run and fail closed if setup fails.
- If the platform does not provide direct parent-death child containment, the runtime needs a tiny repo-owned supervisor/runner that can be reviewed as infrastructure rather than feature code.
- That supervisor/runner must be boring and lifecycle-only: start one sidecar containment unit, watch host liveness, and terminate only that containment unit when liveness is lost.
- Linux/macOS native-host supervisor work remains separate future scope. This plan uses the doctrine only to justify the WSL runner and to prevent runner feature creep.

For WSL specifically, Windows Job Objects contain `wsl.exe`, not WSL Linux PIDs. Therefore the WSL-side runner is the containment authority for the Linux sidecar process group. The current WSL work should not drift into broader Linux/macOS implementation.

## Parent-Owned Responsibilities

These must stay outside the runner:

- Distro selection and validation.
- WSL executable resolution.
- Package/provenance validation and sidecar identity.
- Build/staging/toolchain behavior.
- Auth credential generation and redaction policy.
- HTTP health probing and route/session behavior.
- Port selection and stale endpoint avoidance.
- Lease identity, refcounts, startup latches, and fail-stop policy.
- Workspace policy and request scoping.
- UI/sample behavior and operator workflow.
- Broad stale-process scans or recovery policy.
- Cache pruning, retention, or destructive cleanup decisions.

## Hard Invariants

- The runner is an internal runtime primitive, not a public API or host customization point.
- The runner never performs broad process cleanup.
- The runner never calls `pkill`, `killall`, `wsl --terminate`, or `wsl --shutdown`.
- The runner never kills by name, port, workspace path, or stale metadata alone.
- The runner cleanup authority is live ownership proof: in-memory PID, PGID, start time, executable or command-shape evidence.
- Metadata is evidence, not live cleanup authority.
- Credentials must not appear in command-line arguments or runner script text.
- The parent must pass a concrete port for managed WSL; upstream default `4096` must not be part of the runner contract.
- The runner boundary must reject `port 0`; parent path resolution is required but not sufficient as a contract guard.
- Runner readiness should be machine-readable and authoritative for managed WSL launches; raw upstream log lines should not be accepted as successful managed-runner readiness.
- Raw child output must not be able to spoof or rescue an invalid/missing runner readiness marker.
- Post-readiness runner exit should be treated by the parent as containment/liveness failure, not ignored while sessions continue using an unsupervised endpoint.
- Preserved runner stdout/stderr/metadata are private diagnostics and may contain credentials or workspace-private output unless future code proves redaction before persistence.

## Anti-Goals

- Do not add distro discovery to the runner.
- Do not add package install/build logic to the runner.
- Do not add restart/reattach/session policy to the runner.
- Do not add stale sidecar scavenging as a runner feature.
- Do not add UI/sample-host concepts to the runner.
- Do not require systemd or cgroups for the first-release default.
- Do not claim Windows Job Object parity for WSL Linux PIDs.

## Current Design Assessment

The current runner already has the correct core shape: WSL-side process-group ownership, fd liveness, targeted TERM/KILL cleanup, readiness emission, and private diagnostics. Recent fixes improved authenticated startup, concrete managed WSL port selection, and runner log-reader cleanup.

The biggest design risks are:

- generated shell complexity is harder to audit than a small native helper;
- log forwarding via FIFOs/`tail -f` adds moving parts;
- source/shell tests do not prove Windows host crash semantics;
- parent-side raw readiness fallback can weaken runner readiness authority;
- post-readiness runner exit is not yet surfaced as a containment failure to active sessions.
- raw child output forwarded through the runner can spoof marker-shaped text unless the protocol separates runner-owned control output from child output;
- runner-boundary validation still needs a hard `port 0` rejection even though the normal parent path now resolves a concrete port;
- preserved raw runner diagnostics should be treated as sensitive, not as non-secret logs;
- shell dependencies and cleanup reentrancy/idempotency need explicit review because the generated runner depends on common POSIX tools and can enter cleanup from traps and the liveness watcher.

## Recommended Future Implementation Sequence

### Phase 1: Freeze The Runner Contract

- Document the parent-runner protocol: argv contract, fd-3 liveness, readiness marker, stdout/stderr forwarding, metadata shape, exit behavior, and cleanup budget.
- Add source assertions that managed WSL launches accept only runner readiness, not raw upstream readiness lines.
- Ensure child stdout/stderr cannot spoof the runner-owned readiness marker, either by separating control output from child output or by otherwise making marker origin unambiguous.
- Treat `port 0` at runner boundary as invalid or unreachable; parent must resolve concrete port first and the runner must still fail closed if `0` reaches it.
- Add line-review checklist for the generated shell, including dependency surface (`/bin/sh`, `setsid`, `mkfifo`, `tail`, `awk`, `grep`, `tr`, `readlink`, `/proc`), cleanup idempotency, trap/liveness-reader reentrancy, raw-log sensitivity, and failure behavior when dependencies are absent.

### Phase 2: Prove Lifecycle Behavior Without GUI

- Add opt-in live WSL non-GUI tests with unique launch ids and strict ownership scans.
- Prove normal dispose, host liveness loss, helper-process crash, startup auth failure, endpoint validation failure, TERM-resistant sidecar cleanup, and unrelated-process preservation.
- Split proof categories: fake launch-scoped sidecars may prove lifecycle mechanics, but repo-selected packaged/dev custom sidecar proof is required before making product runtime support claims.
- Include negative readiness proof: raw-only upstream readiness does not complete managed-runner startup, invalid/missing runner markers fail closed and dispose, wrong-port/non-loopback markers fail closed, and raw forwarded output cannot rescue an invalid marker.
- Include uncertainty proof: metadata/start/executable mismatches preserve private diagnostics and do not delete evidence or kill broadly.
- Include an intentional escaped descendant as an explicitly out-of-guarantee case rather than a failure of ordinary lifecycle containment.
- Keep GUI DebugHost/Zellij proof manual/operator-owned.

### Phase 3: Fail Closed On Runner Loss

- Parent observes post-readiness runner exit.
- Active/future leases fail closed rather than talking to an unsupervised endpoint; endpoint reuse/reattach to the still-running sidecar remains rejected.
- Preserve diagnostics and avoid broad cleanup when ownership is uncertain.

### Phase 4: Consider A Native Linux Supervisor

- Replace generated shell only after the protocol and proof gates are locked.
- Native helper remains internal, package-owned, protocol-compatible, and not a public sidecar manager.
- Native helper can use stronger Linux primitives such as `prctl(PR_SET_PDEATHSIG)` where useful, but fd-liveness and owned PGID cleanup remain the core model.

## Current WSL Remainder Summary

The remaining WSL-sidecar work discussed in this planning pass is:

1. Freeze and document the parent-runner protocol so the generated runner can be audited line by line.
2. Make managed WSL readiness marker-authoritative; raw upstream log lines should not independently satisfy managed-runner startup.
3. Prevent raw child output from spoofing the runner-owned readiness marker.
4. Keep parent-selected concrete port behavior locked in; `port 0` should not reach the runner contract and must be rejected if it does.
5. Treat post-readiness runner exit as a fail-closed containment/liveness failure in the parent.
6. Add opt-in non-GUI live Windows/Ubuntu WSL proof for host liveness loss/crash cleanup before making strong cleanup claims.
7. Keep the runner minimal and lifecycle-only; do not add distro/build/cache/session/UI policy to it.

Nothing in this summary requests Linux/macOS native-host implementation. Those platforms follow the same doctrine in the broader containment plan but are out of current WSL scope.

## Human Decisions

None for the conservative plan shape.

If the product requirement changes from non-hostile same-user desktop behavior to protection from hostile same-user WSL inspection, a new human decision is required because current WSL env/`WSLENV` credential handoff is not designed for that stronger threat model.

If the expected crash guarantee includes Windows reboot, shutdown, BSOD, power loss, distro termination, or WSL VM shutdown semantics, that must be separately scoped; this plan only targets host process termination/crash while Windows and WSL remain available for observation.

## Gaps, Concerns, And Blockers

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows/Ubuntu WSL host-crash proof | Blocked / not run | Required before strong managed WSL crash-cleanup support claims; an opt-in non-GUI lifecycle test route now exists but has not been run in this lane. |
| Windows Job Object parity for Linux PIDs | Rejected as claim | Job controls `wsl.exe`, not WSL Linux descendants. |
| Generated shell auditability | Material concern | Freeze scope now; consider native helper later behind same protocol. |
| Post-readiness runner exit handling | Source implemented / focused validation passed | Managed WSL active/future lease paths and manager-owned global event streams fail closed instead of relaunching, reconnecting, or reusing an unsupervised endpoint; future acquire detects dead entries before side-effecting launch resolution. |
| Raw readiness fallback for managed runner launches | Source implemented / pending validation | Managed runner startup accepts only runner-owned markers; forwarded child output is prefixed so raw marker-shaped child output cannot rescue startup. |
| Runner-boundary `port 0` handling | Source implemented / pending validation | Direct runner launch and generated shell reject `0`; normal parent path still resolves concrete non-default ports before launch. |
| Raw runner diagnostics sensitivity | Gap | Treat preserved stdout/stderr/metadata as private diagnostics unless implementation redacts before persistence. |
| Fake-sidecar vs product proof | Gap | Fake sidecars can prove lifecycle mechanics only; repo-selected custom sidecar proof is required for product support claims. |
| Broad stale cleanup | Rejected | Use exact live ownership proof or fail closed. |

## Acceptance Criteria For Future Implementation

- Runner contract is documented and line-reviewable.
- Runner source/script remains small enough for complete manual review.
- Runner tests assert no broad cleanup commands are present.
- Managed WSL launch uses a concrete non-default port chosen by the parent.
- Managed WSL readiness is marker-authoritative.
- Raw child output cannot spoof or replace runner-owned readiness.
- Runner boundary rejects `port 0`.
- Host liveness loss cleans the owned sidecar group and preserves unrelated WSL processes.
- Post-readiness runner exit is surfaced as liveness/containment failure.
- Fake-sidecar lifecycle proof and repo-selected custom-sidecar product proof are clearly separated.
- Live opt-in Windows/Ubuntu WSL non-GUI tests pass against the required proof target before support wording claims crash cleanup.

## Validation Strategy

Validation tiers:

1. **Source tests**: launch shape, no command-line secrets, LF shell, argument positions, no broad cleanup, concrete port, marker readiness, parent fail-closed behavior.
2. **Shell tests**: fake sidecar normal close, runner TERM/HUP, TERM-resistant sidecar requiring KILL, log-reader cleanup, metadata preservation on uncertainty, unrelated PGID survival.
3. **Live WSL non-GUI opt-in lifecycle tests**: real `wsl.exe`, real Ubuntu WSL 2, fake launch-scoped sidecar where useful for TERM/KILL/liveness/unrelated-process preservation, helper-process crash, process scans by launch id/runtime root/PID start/PGID.
4. **Live WSL non-GUI opt-in product tests**: real `wsl.exe`, real Ubuntu WSL 2, repo-selected packaged/dev custom sidecar path, authenticated health, startup, route/event smoke, and cleanup proof before product support claims.
5. **Manual/operator proof**: DebugHost/Zellij GUI launchers, Task Manager GUI host kill, desktop smoke. Provider/account flows are separate sample/host UX proof unless a runner-specific claim explicitly depends on them.

Cleanup safety policy for tests:

- Every live test uses a unique launch id and runtime root.
- Tests may kill only exact owned PIDs/PGIDs verified by launch id, runtime root, PID start time, and command line/path.
- If ownership is uncertain, fail and preserve diagnostics; do not broad-kill.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows/Ubuntu WSL crash proof | Manual / not run | Required before claiming host-crash cleanup beyond source/shell confidence. |
| GUI smoke proof | Manual / not run | Agents must not launch GUI sample hosts without explicit authorization. |
| Live WSL fake-sidecar lifecycle proof | Opt-in / not run | Route added behind `OPENCODE_AVALONIA_ENABLE_LIVE_WSL_RUNNER_TESTS=1` and `OPENCODE_AVALONIA_LIVE_WSL_DISTRO=<Ubuntu distro>`; must run from a Windows host process, starts through the production managed launcher, triggers fd-3 liveness loss through handle disposal rather than redirected stdin, and is not product sidecar proof. |
| Live WSL product sidecar proof | Manual / not run | Required before treating fake-sidecar lifecycle proof as product runtime support proof. |
| Native Linux supervisor decision | Deferred | Future slice after shell runner protocol is frozen and proof gates are clearer. |
| Strong hostile same-user secrecy model | Out of current scope | Would require different credential transport assumptions. |

## Implementation Handoff

Do not start implementation from this plan without a separate user prompt. A future implementation should begin with Phase 1 contract freezing and source-level tests, not with a broad rewrite. Keep changes local to runtime/tests/docs, and preserve the existing managed WSL product boundary.

## Lifecycle Ledger

- 2026-06-03: Created from user request to lock runner philosophy and research into a plan without implementation.
- 2026-06-03: Incorporated four read-only xhigh review lanes covering minimality, lifecycle, validation, and architecture/product boundary.
- 2026-06-03: Added cross-platform containment doctrine as background and narrowed the current remainder summary to WSL-only runner stabilization work.
- 2026-06-03: Incorporated six additional max-confidence read-only lanes; no human decisions were needed for conservative WSL-only planning, but marker spoofing/fallback, runner-boundary `port 0`, active-lease runner loss, raw-log sensitivity, proof-target split, shell dependency, and cleanup idempotency/reentrancy risks were promoted into the handoff.
- 2026-06-03: Implementation lane `ai/wsl-runner-stability` applied source changes for concrete runner port enforcement, marker-authoritative managed WSL readiness, child-output prefixing, post-readiness managed WSL fail-closed lease/session behavior, and an opt-in non-GUI live WSL fake-sidecar lifecycle test route; validation and final handoff commit remain separate.
- 2026-06-03: Validation in implementation lane passed focused runtime launch/lease tests, passed the gated `Risk=RuntimeWslLifecycle` filter with opt-in environment disabled, passed `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and passed `git diff --check`; strict live product `Risk=RuntimeSidecar` proof is blocked because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is not configured in this lane.
- 2026-06-03: Review-gap fix lane added managed WSL liveness guarding for manager-owned `/global/event` streams and moved dead managed WSL lease-entry detection ahead of launch resolution; focused validation passed `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ManagedWslPostReadinessRunnerExitLatchesFailClosedInsteadOfRelaunching|FullyQualifiedName~ManagedWslGlobalEventRunnerLossFailsClosedWithoutReconnectOrPerSessionFallback|FullyQualifiedName~GlobalReconnectUsesReconciliationWithoutReplayHeaders"` with 3/3 tests passing. Broader validation and final task commit remain coordinator-owned.
- 2026-06-03: Review-gap fix lane corrected the opt-in live WSL lifecycle test route to use `OpenCodeManagedSidecarProcessLauncher.Start(...)` and dispose the production process handle to close the internal fd-3 liveness pipe. This avoids unsupported `RedirectStandardInput`/`Process.StandardInput` behavior while still proving launch-scoped fake-sidecar cleanup when the Windows/Ubuntu WSL opt-in environment is configured. Live opt-in proof was not run in this lane.
- 2026-06-03: Focused validation after the live-route correction passed `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeServerProcessLaunchTests"` with 26/26 tests passing, passed `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeWslLifecycle"` with the opt-in environment disabled and 1/1 matching test passing as a gated no-live run, and passed `git diff --check`. Live Windows/Ubuntu WSL proof remains not run/blocked by missing opt-in Windows host process configuration in this WSL lane.
