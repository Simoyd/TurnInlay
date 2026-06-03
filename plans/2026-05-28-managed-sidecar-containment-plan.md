# Managed Sidecar Process Containment Plan

Date: 2026-05-28

Status: Windows implementation slice implemented on `ai/sidecar-containment-plan`; Linux/macOS supervisor work remains unimplemented and out of scope.

## Goal

Prevent runtime-owned built-in OpenCode sidecars from surviving host-process death. The reported failure mode is: terminate the Zellij SampleHost process, restart it, and observe that the previous managed OpenCode sidecar remains alive while a new sidecar starts.

The intended product rule is fail-closed:

- built-in managed sidecar startup must succeed only after the platform containment mechanism is established;
- if containment setup fails after any process is started, immediately terminate the partial process and fail startup;
- do not continue with an unmanaged built-in sidecar;
- do not reattach to old sidecars;
- do not add startup PID scanning or stale-process cleanup as the first-line mechanism;
- advanced `ServerEndpoint` mode remains host-owned and exempt.

## Cross-Platform Containment Doctrine

The managed sidecar lifecycle rule is platform-neutral:

1. If the OS provides a reliable containment primitive for host-owned child processes, establish it before the sidecar is allowed to run and fail closed if setup fails.
2. If the OS does not automatically terminate child process trees on host death, use a tiny repo-owned supervisor/runner as infrastructure, not feature code.
3. The supervisor/runner owns lifecycle only: start one sidecar containment unit, watch host liveness, and terminate only that owned containment unit on liveness loss.
4. Policy stays in the .NET runtime parent: sidecar identity, distro/platform selection, auth, ports, leases, health, workspaces, UI, build/staging, and cache/retention decisions.
5. Broad cleanup remains rejected. Do not make `pkill`, process-name cleanup, `wsl --terminate`, `wsl --shutdown`, service/scheduler sweeping, or startup stale-process scavenging the primary containment mechanism.

Current platform interpretation:

- Windows native sidecars use Job Object containment because the OS can kill the contained Windows process tree on host death.
- Managed WSL sidecars need the WSL-side runner because Windows Job Objects contain `wsl.exe`, not Linux PIDs inside WSL; the WSL runner is the Linux process-group lifecycle authority for that path.
- Linux/macOS native-host sidecars remain future supervisor/trampoline work; they should follow the same thin-runner doctrine when implemented, but no Linux/macOS implementation is active in the current WSL stabilization slice.

## Current Behavior Summary

- `OpenCodeRuntimeSession` acquires a managed sidecar lease when `OpenCodeRuntimeConfiguration.ServerEndpoint` is `null` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`).
- `OpenCodeSharedSidecarLeaseManager` tracks compatible sidecars in a static process-local dictionary and releases the process on the last lease (`src/OpenCodeAvalonia.Runtime/OpenCodeSharedSidecarLeaseManager.cs`).
- `OpenCodeServerProcess` now launches through an internal managed sidecar process handle (`src/OpenCodeAvalonia.Runtime/OpenCodeManagedSidecarProcessLauncher.cs`). On Windows, the built-in managed sidecar path uses a private kill-on-close Job Object, a `STARTUPINFOEX` inherited-handle allow-list for only stdin/stdout/stderr child handles, and starts the process suspended until assignment succeeds. On Linux/macOS, the first slice intentionally keeps the existing `System.Diagnostics.Process` behavior and does not claim parent-death hard containment.
- Non-Windows cleanup still runs only if managed host code executes. A hard-killed/crashed non-Windows host can leave the sidecar alive until the later supervisor slice lands.
- Zellij SampleHost graceful close saves shell state and shuts down started panes, but external process termination bypasses that path (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`).
- Public contracts intentionally do not expose managed sidecar PID, endpoint lease, generated credentials, or a public sidecar manager (`docs/reference/control-contract.md`).

## Research Lanes

Earlier OS/process behavior lanes:

| Lane | Session | Scope | Summary |
| --- | --- | --- | --- |
| Runtime sidecar lifecycle | `session-id-0723` | Current start/lease/dispose flow and orphan cause | Orphans happen because lease state is in-memory and disposal is skipped on hard host death. Reattach would require persisting endpoint/auth/process internals and is not recommended. |
| SampleHost recovery | `session-id-0722` | Zellij recovery and product boundary | SampleHost restores pane/session binding, not sidecar ownership. Sidecar policy belongs in runtime, not sample-local PID/port scanning. |
| Process cleanup options | `session-id-0721` | OS-level process lifecycle mechanisms | Windows Job Objects are the strong Windows primitive. Unix-like systems need process groups plus parent-death supervision. |
| Windows containment feasibility | `session-id-0720` | Job Object reliability and failure cases | Job Objects with kill-on-close are standard and appropriate. Strong implementation should assign before child execution or fail closed. |
| Linux/macOS containment feasibility | `session-id-0719` | Unix parent-death options | A small supervisor/wrapper with watchdog pipe plus process group/session is the practical reliable shape. |
| OpenCode process behavior | `session-id-0718` | Whether OpenCode defeats containment | `opencode serve` does not appear to daemonize, but tools can spawn shell/MCP/LSP/PTY children. Normal trees can be contained; intentionally escaped daemon/broker/elevated processes cannot be fully guaranteed by ordinary app lifecycle containment. |

Component/library research lanes:

| Lane | Session | Scope | Summary |
| --- | --- | --- | --- |
| Windows components | `session-id-0717` | NuGet/API helpers for Job Objects and child launch | Prefer direct interop, with `Microsoft.Windows.CsWin32` as the best optional source-generation helper if adding a build-time dependency is accepted. High-level process wrappers do not expose the needed launch seam. |
| Unix components | `session-id-0716` | Linux/macOS packages/helpers | No package fits cleanly. Use a repo-owned helper/supervisor; existing wrappers abstract `Process` too high up or require host-app integration. |
| Cross-platform lifecycle libraries | `session-id-0715` | End-to-end .NET lifecycle/supervision libraries | No dependency solves child-dies-with-parent across Windows/Linux/macOS while preserving this runtime's launch/readiness/redaction flow. Use repo-owned containment. |

## Platform Plan

### Windows

Use a Windows Job Object for runtime-owned built-in sidecars.

Required policy:

- create an unnamed, non-inheritable Job Object;
- set `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` before the child is allowed to run;
- assign the exact sidecar process launched by OpenCodeAvalonia;
- do not set breakaway flags;
- keep the job handle private and tied to the host process lifetime;
- if job creation/configuration/assignment fails, terminate the partial process and fail startup.

Implementation shape:

1. Added `OpenCodeManagedSidecarProcessLauncher` under `src/OpenCodeAvalonia.Runtime`.
2. First Windows slice uses a deliberately reviewed `CREATE_SUSPENDED` + unnamed non-inheritable Job Object + `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` + `AssignProcessToJobObject` + `ResumeThread` path so the process cannot run before containment is established.
3. Windows child handle inheritance uses `STARTUPINFOEX` + `PROC_THREAD_ATTRIBUTE_HANDLE_LIST` so broad `inheritHandles=true` does not leak arbitrary host inheritable handles.
4. Windows contained startup requires a fully qualified executable path; the built-in product path does not silently resolve ambient `PATH` sidecar names.
5. On containment setup failure after process creation, the partial process/job is terminated and startup fails; there is no unmanaged Windows fallback.
6. On final lease disposal, `OpenCodeServerProcess.DisposeAsync` terminates the process handle/job and waits up to a bounded timeout before closing handles.
7. Existing stdout/stderr readiness marker parsing, credential redaction, endpoint validation, and shared lease semantics are preserved above the launcher abstraction. Stdin is intentionally closed for the built-in contained path because no runtime contract writes to child stdin.
8. Creation-time assignment through `STARTUPINFOEX` and `PROC_THREAD_ATTRIBUTE_JOB_LIST` remains a possible later hardening, not part of this slice.

Known limits:

- Job Objects contain normal children/grandchildren created through ordinary process creation.
- They are not a security sandbox. Processes intentionally launched through external brokers such as WMI, services, scheduled tasks, Explorer, or elevated helpers can escape.
- Assignment can fail if the host is already in an incompatible/restrictive job or the OS/job hierarchy rejects nesting. That is a startup failure, not a fallback trigger.

### Linux

Use a repo-owned supervisor/trampoline for runtime-owned built-in sidecars.

Required policy:

- host starts a tiny supervisor process, not `opencode` directly;
- host keeps a watchdog pipe write end open;
- supervisor starts `opencode` in a new process group/session;
- supervisor forwards stdout/stderr so the existing readiness marker parsing can remain runtime-owned;
- when the host exits or is killed, the pipe reaches EOF;
- supervisor sends `SIGTERM` to the sidecar process group, waits briefly, then sends `SIGKILL`;
- if supervisor setup fails, terminate any partial child and fail startup.

Recommended Linux hardening:

- set `PR_SET_PDEATHSIG` for the supervisor as belt-and-suspenders where available;
- consider `PR_SET_CHILD_SUBREAPER` later only if live tests prove value for double-forked descendants;
- do not use cgroup v2 in the first pass because permissions, systemd delegation, and host variability make it unsuitable for an embeddable runtime default.

Known limits:

- Normal sidecar children in the process group can be terminated.
- User/tool commands can intentionally escape with `setsid`, `nohup`, `systemd-run --user`, daemons, schedulers, privilege elevation, or equivalent mechanisms.
- Escaped/elevated descendants are outside the managed sidecar containment guarantee.

### macOS

Use the same repo-owned supervisor/trampoline shape as Linux, minus Linux-only `prctl` behavior.

Required policy:

- watchdog pipe is the primary parent-death signal;
- sidecar runs under a dedicated process group/session;
- supervisor kills the sidecar process group on parent death or normal final lease cleanup;
- if setup fails, terminate any partial child and fail startup.

Possible secondary mechanisms:

- `kqueue` `EVFILT_PROC`/`NOTE_EXIT` can monitor a parent PID, but the watchdog pipe remains preferable because it avoids PID reuse concerns and works for normal exit, crash, and hard kill.

Known limits:

- macOS has no direct equivalent to Linux `PR_SET_PDEATHSIG`.
- Intentionally daemonized or `launchd`-managed descendants can escape ordinary process-group cleanup.

## Dependency And Component Decision

No researched component is a perfect fit for the full problem.

### Candidate Assessment

| Candidate | Decision | Rationale |
| --- | --- | --- |
| `Microsoft.Windows.CsWin32` | Possible for Windows interop only | Best optional helper if adding a build-time/source-generation package is acceptable. It avoids fragile handwritten Windows signatures and generates only requested APIs, but it does not design containment for us. |
| Handwritten Windows P/Invoke | Acceptable | Lowest dependency surface. Risk is signature/struct/packing correctness, especially around `STARTUPINFOEX` and process attribute lists. |
| `Meziantou.Framework.Win32.Jobs` | Do not use as primary | Good Job Object wrapper, but it does not expose robust pre-run child creation/assignment. Using it after `Process.Start` leaves the race this plan is trying to avoid. |
| `Vanara.PInvoke.Kernel32` | Do not use by default | Mature and broad, but too much runtime/package surface for a narrow internal feature. |
| `TerraFX.Interop.Windows` | Do not use | Complete but broad/unsafe-style and overkill. |
| `CliWrap`, `MedallionShell`, `SimpleExec`, similar process wrappers | Reject | They help with command execution/async IO/cancellation while the parent is alive, but do not provide parent-death containment or the needed launch-time job/process-group seams. |
| `Mono.Posix` / `Mono.Unix` | Reject | Provides some POSIX calls but not the child setup boundary or supervisor behavior; direct tiny interop/helper code is clearer. |
| `Tmds.ExecFunction` | Reject | Requires host `Main`/published-app integration and does not fit a reusable runtime library sidecar launcher. |
| `tini`, `dumb-init`, external supervisors | Reject for product dependency | Useful design references, but external binary supply-chain/platform constraints do not fit the current custom-sidecar runtime boundary. |
| cgroup/systemd/launchd/SCM wrappers | Reject for default | Too host/deployment-specific for an embeddable control/runtime foundation. |

### Resulting Direction

- Prefer repo-owned containment code.
- For Windows, either use direct P/Invoke or add `Microsoft.Windows.CsWin32` as a narrow source-generated interop helper after dependency review.
- For Linux/macOS, build a small repo-owned supervisor/trampoline rather than introducing a general process wrapper.
- Keep all containment APIs internal to `OpenCodeAvalonia.Runtime`.

## OpenCode Behavior Findings

Current source evidence does not show `opencode serve` daemonizing itself or needing to survive host death. The managed built-in sidecar should be treated as host-process-owned and disposable.

OpenCode can legitimately spawn subprocesses for shell tools, MCP servers, LSP servers, PTY sessions, provider/tool helpers, and arbitrary user commands. The containment guarantee should be scoped accordingly:

- guaranteed target: the OCA-launched sidecar root and normal descendants that remain inside the OS containment unit;
- not guaranteed: processes intentionally escaped through OS brokers, daemonization, new sessions outside the controlled group, schedulers/services/launch agents, or privilege elevation.

This is acceptable if documented as process lifecycle containment rather than a security sandbox.

## Implementation Sequence

1. Introduced an internal process-handle launcher behind `OpenCodeServerProcess` without changing public contracts.
2. Preserved existing `ProcessStartInfo` construction, environment hardening, stdout/stderr redaction, listening-marker parsing, endpoint validation, and lease manager semantics.
3. Implemented Windows containment first for the observed SampleHost/Windows issue.
4. Added deterministic bounded termination/wait on normal final lease disposal.
5. Add Linux/macOS supervisor only when ready to validate those platforms; do not claim Unix hard-kill cleanup before helper proof exists.
6. Keep `ServerEndpoint` and injected/direct test clients exempt.
7. Do not add stale startup PID cleanup unless later live evidence shows containment cannot cover a real supported case.

## Validation Plan

Docs-only validation for this planning branch:

- `git diff --check`;
- conflict-marker scan for Markdown;
- targeted sidecar wording scan if relevant;
- product tests not applicable because this branch does not change product code.

Implementation validation for this Windows slice:

- targeted fake-process startup tests that exercise readiness parsing, endpoint validation cleanup, and final disposal without real sidecar launch;
- fake process tests for shared lease refcount behavior unchanged;
- Windows helper-process integration test: launch contained fake sidecar and child/grandchild, kill parent host, assert all contained processes exit;
- Windows current-RID sidecar live proof for DebugHost/Zellij path when authorized;
- Linux helper-process integration test for parent `SIGTERM` and `SIGKILL`, normal child/grandchild cleanup, and documented intentional escape behavior;
- macOS helper-process integration test for watchdog-pipe EOF and process-group cleanup;
- `Risk=RuntimeSidecar` live proof against the repo-selected custom sidecar for any runtime behavior claim.

## Validation Run

| Command | Result | Notes |
| --- | --- | --- |
| Static review lane `session-id-0714` | Passed | Accepted static review for the Windows managed sidecar containment implementation. |
| `dotnet build OpenCodeAvalonia.sln -m:1` | Passed | 0 warnings, 0 errors; lane `session-id-0713`. |
| `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeServerProcessLaunchTests|FullyQualifiedName~OpenCodeSidecarConnectionSecurityTests.StartupFailureRedactsCredentialsFromChildOutput|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` | Passed | 28 tests; targeted launcher/readiness/redaction/shared-lease coverage. |
| `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` | Failed, then exact rerun passed | First solution fast-suite run failed once in a Controls Avalonia headless thread ownership test; the exact failing test rerun passed. |
| `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` | Passed | Rerun solution fast suite passed 820 tests; lane `session-id-0712`. |
| `git diff --check` | Passed | No whitespace errors. |
| conflict-marker scan for changed `*.cs`, `*.md`, `*.csproj` | Passed | No conflict markers found. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live sidecar launch proof | Blocked/not run | Out of scope for this implementation lane; no real sidecar launch or GUI/app launch was authorized or run. |
| Windows Job Object live proof | Blocked/not run | Windows implementation exists, but WSL/Linux validation cannot prove hard-kill parent-death behavior. Requires Windows helper-process integration proof. |
| Linux/macOS supervisor live proof | Blocked/not run | Requires implementation and platform execution. |
| Dependency/package adoption | Resolved for Windows slice | Direct Windows interop was used; no package was added. `Microsoft.Windows.CsWin32` remains only a future option if later hardening accepts a dependency. |
| Fallback/stale cleanup | Explicitly rejected for first implementation | No startup PID scanning, old-sidecar reattach, or unmanaged continuation should be added unless later user promotion changes scope. |

## Flat Done Ledger

- 2026-05-28: Investigated current runtime/SampleHost sidecar lifecycle and orphan cause.
- 2026-05-28: Investigated Windows Job Object feasibility and failure modes.
- 2026-05-28: Investigated Linux/macOS parent-death containment shapes.
- 2026-05-28: Investigated OpenCode sidecar process behavior and subprocess escape risks.
- 2026-05-28: Investigated existing .NET/NuGet/external components for Windows, Unix, and cross-platform containment.
- 2026-05-28: Recorded fail-closed containment policy and no-primary-fallback direction.
- 2026-05-28: Implemented internal process-handle launcher abstraction with Windows `CREATE_SUSPENDED` Job Object containment and non-Windows existing `Process` behavior retained.
- 2026-05-28: Added fake-process runtime tests for readiness/disposal and endpoint-validation cleanup without launching a real sidecar.
- 2026-05-28: Addressed accepted static review lane `session-id-0714` by adding Windows `STARTUPINFOEX` inherited-handle allow-listing, fully qualified executable path enforcement, deterministic allocation cleanup, and intentional closed stdin behavior.
