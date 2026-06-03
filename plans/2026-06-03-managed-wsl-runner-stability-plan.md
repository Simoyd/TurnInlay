# Managed WSL Runner Stability And Containment Plan

## Status

- Phase: planning / ready for future implementation prompt
- Last updated: 2026-06-03
- Current confidence: high for philosophy and plan shape; live Windows/Ubuntu WSL crash behavior remains unproven
- Next action: separate implementation prompt only; do not implement from this planning record alone
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-bun-bootstrap`
- Branch: `ai/wsl-bun-bootstrap`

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
9. Preserve non-secret metadata/logs when cleanup is uncertain; delete them only when cleanup is proven clean or no live target remains.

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
- Runner readiness should be machine-readable and authoritative for managed WSL launches; raw upstream log lines should not be accepted as successful managed-runner readiness.
- Post-readiness runner exit should be treated by the parent as containment/liveness failure, not ignored while sessions continue using an unsupervised endpoint.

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

## Recommended Future Implementation Sequence

### Phase 1: Freeze The Runner Contract

- Document the parent-runner protocol: argv contract, fd-3 liveness, readiness marker, stdout/stderr forwarding, metadata shape, exit behavior, and cleanup budget.
- Add source assertions that managed WSL launches accept only runner readiness, not raw upstream readiness lines.
- Treat `port 0` at runner boundary as invalid or unreachable; parent must resolve concrete port first.
- Add line-review checklist for the generated shell.

### Phase 2: Prove Lifecycle Behavior Without GUI

- Add opt-in live WSL non-GUI tests with unique launch ids and strict ownership scans.
- Prove normal dispose, host liveness loss, helper-process crash, startup auth failure, endpoint validation failure, TERM-resistant sidecar cleanup, and unrelated-process preservation.
- Keep GUI DebugHost/Zellij proof manual/operator-owned.

### Phase 3: Fail Closed On Runner Loss

- Parent observes post-readiness runner exit.
- Active/future leases fail closed rather than talking to an unsupervised endpoint.
- Preserve diagnostics and avoid broad cleanup when ownership is uncertain.

### Phase 4: Consider A Native Linux Supervisor

- Replace generated shell only after the protocol and proof gates are locked.
- Native helper remains internal, package-owned, protocol-compatible, and not a public sidecar manager.
- Native helper can use stronger Linux primitives such as `prctl(PR_SET_PDEATHSIG)` where useful, but fd-liveness and owned PGID cleanup remain the core model.

## Current WSL Remainder Summary

The remaining WSL-sidecar work discussed in this planning pass is:

1. Freeze and document the parent-runner protocol so the generated runner can be audited line by line.
2. Make managed WSL readiness marker-authoritative; raw upstream log lines should not independently satisfy managed-runner startup.
3. Keep parent-selected concrete port behavior locked in; `port 0` should not reach the runner contract.
4. Treat post-readiness runner exit as a fail-closed containment/liveness failure in the parent.
5. Add opt-in non-GUI live Windows/Ubuntu WSL proof for host liveness loss/crash cleanup before making strong cleanup claims.
6. Keep the runner minimal and lifecycle-only; do not add distro/build/cache/session/UI policy to it.

Nothing in this summary requests Linux/macOS native-host implementation. Those platforms follow the same doctrine in the broader containment plan but are out of current WSL scope.

## Human Decisions

None for the conservative plan shape.

If the product requirement changes from non-hostile same-user desktop behavior to protection from hostile same-user WSL inspection, a new human decision is required because current WSL env/`WSLENV` credential handoff is not designed for that stronger threat model.

If the expected crash guarantee includes Windows reboot, shutdown, BSOD, power loss, distro termination, or WSL VM shutdown semantics, that must be separately scoped; this plan only targets host process termination/crash while Windows and WSL remain available for observation.

## Gaps, Concerns, And Blockers

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows/Ubuntu WSL host-crash proof | Blocked / not run | Required before strong managed WSL crash-cleanup support claims. |
| Windows Job Object parity for Linux PIDs | Rejected as claim | Job controls `wsl.exe`, not WSL Linux descendants. |
| Generated shell auditability | Material concern | Freeze scope now; consider native helper later behind same protocol. |
| Post-readiness runner exit handling | Gap | Parent should fail closed if runner dies after readiness. |
| Raw readiness fallback for managed runner launches | Gap | Managed runner readiness should be marker-authoritative. |
| Broad stale cleanup | Rejected | Use exact live ownership proof or fail closed. |

## Acceptance Criteria For Future Implementation

- Runner contract is documented and line-reviewable.
- Runner source/script remains small enough for complete manual review.
- Runner tests assert no broad cleanup commands are present.
- Managed WSL launch uses a concrete non-default port chosen by the parent.
- Managed WSL readiness is marker-authoritative.
- Host liveness loss cleans the owned sidecar group and preserves unrelated WSL processes.
- Post-readiness runner exit is surfaced as liveness/containment failure.
- Live opt-in Windows/Ubuntu WSL non-GUI tests pass before support wording claims crash cleanup.

## Validation Strategy

Validation tiers:

1. **Source tests**: launch shape, no command-line secrets, LF shell, argument positions, no broad cleanup, concrete port, marker readiness, parent fail-closed behavior.
2. **Shell tests**: fake sidecar normal close, runner TERM/HUP, TERM-resistant sidecar requiring KILL, log-reader cleanup, metadata preservation on uncertainty, unrelated PGID survival.
3. **Live WSL non-GUI opt-in tests**: real `wsl.exe`, real Ubuntu WSL 2, real packaged sidecar or fake launch-scoped sidecar, helper-process crash, process scans by launch id/runtime root/PID start/PGID.
4. **Manual/operator proof**: DebugHost/Zellij GUI launchers, Task Manager GUI host kill, desktop smoke, provider/account flows.

Cleanup safety policy for tests:

- Every live test uses a unique launch id and runtime root.
- Tests may kill only exact owned PIDs/PGIDs verified by launch id, runtime root, PID start time, and command line/path.
- If ownership is uncertain, fail and preserve diagnostics; do not broad-kill.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows/Ubuntu WSL crash proof | Manual / not run | Required before claiming host-crash cleanup beyond source/shell confidence. |
| GUI smoke proof | Manual / not run | Agents must not launch GUI sample hosts without explicit authorization. |
| Native Linux supervisor decision | Deferred | Future slice after shell runner protocol is frozen and proof gates are clearer. |
| Strong hostile same-user secrecy model | Out of current scope | Would require different credential transport assumptions. |

## Implementation Handoff

Do not start implementation from this plan without a separate user prompt. A future implementation should begin with Phase 1 contract freezing and source-level tests, not with a broad rewrite. Keep changes local to runtime/tests/docs, and preserve the existing managed WSL product boundary.

## Lifecycle Ledger

- 2026-06-03: Created from user request to lock runner philosophy and research into a plan without implementation.
- 2026-06-03: Incorporated four read-only xhigh review lanes covering minimality, lifecycle, validation, and architecture/product boundary.
- 2026-06-03: Added cross-platform containment doctrine as background and narrowed the current remainder summary to WSL-only runner stabilization work.
