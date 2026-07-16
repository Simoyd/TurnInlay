# Managed Sidecar Process Containment

Date: 2026-05-28

## Decision

Runtime-owned built-in sidecar startup must fail closed when process containment cannot be established for a platform slice that claims containment.

For the Windows slice, `OpenCodeAvalonia.Runtime` uses direct internal Windows interop with an unnamed private Job Object configured with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`. The sidecar process is launched only from a fully qualified executable path, created suspended through `STARTUPINFOEX` with an inherited-handle allow-list limited to stdin/stdout/stderr child handles, assigned to the Job Object, then resumed. If Job Object creation, handle-list setup, configuration, assignment, or resume fails after any process starts, the partial process/job is terminated and startup fails. There is no unmanaged Windows fallback.

Advanced host-supplied `ServerEndpoint` remains host-owned and exempt because it bypasses `OpenCodeServerProcess` and the runtime-owned process lease manager.

Linux current-RID launch now binds executable identity by copying verified bytes into a sealed executable `memfd` and executing its inherited descriptor, while retaining managed `Process` lifetime/dispose behavior. This is immutable execution identity, not parent-death containment. macOS built-in launch remains unsupported by the exact-ticket policy until an equivalent immutable primitive is implemented and validated.

## Consequences

- No public sidecar endpoint, PID, process handle, auth, Job Object handle, or sidecar manager API is exposed.
- Existing readiness marker parsing, credential redaction, loopback endpoint validation, shared lease refcounting, and final lease disposal semantics remain runtime-owned.
- The built-in Windows path does not support redirected stdin; the child receives an intentionally closed stdin while stdout/stderr remain redirected for startup parsing and redaction.
- Windows live parent-death proof still requires a Windows helper-process integration test and/or authorized Windows current-RID sidecar proof; WSL/Linux tests cannot prove the Windows Job Object behavior.
- The containment is process lifecycle containment, not a security sandbox. Descendants that intentionally escape through external OS brokers, elevation, schedulers, services, or equivalent mechanisms are outside the guarantee.
