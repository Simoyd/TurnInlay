# Shared App Process Sidecar Topology

Date: 2026-05-03

## Status

Accepted. Supersession note: `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md` narrows shared topology to exact stamped dev `1.18.13-avalonia.dev` and immutable one-shot execution. Current-status note: provider/account/config classification remains conservative; this decision does not add provider auth, account/OAuth behavior, config mutation, credential storage, or provider-settings support.

## Context

OpenCode Desktop runs one app-level OpenCode server/sidecar and hosts many sessions inside that server. The desktop shell owns app navigation and session selection, while session data flows through server routes and event streams.

Before the 2026-05-03 shared-topology implementation, each built-in `OpenCodeControl`/`OpenCodeRuntimeSession` started its own `OpenCodeServerProcess` unless an advanced `ServerEndpoint` was supplied. That was safe for a one-control debug/proof path, but it was the wrong default topology for a host with multiple tabs or panes because it could start one sidecar process per control.

## Decision

OpenCodeAvalonia should target an automatic app/process-level shared custom sidecar topology for the built-in runtime path.

Multiple compatible `OpenCodeControl` instances in the same host process should acquire leases from an internal runtime-owned sidecar manager and create or attach separate upstream sessions on the same validated custom sidecar/server instance. Hosts should not have to create a singleton runtime manager, pass endpoints between controls, or understand sidecar lifecycle details for the normal black-box path.

Each `OpenCodeControl` remains one active session surface. This decision does not turn the control into a tab manager, session router, desktop shell, editor, browser, file viewer, or sample orchestration layer.

## Required Shape

- The shared manager belongs under `src/OpenCodeAvalonia.Runtime`, not under `samples/`.
- Built-in startup must continue to require exact stamped dev `1.18.13-avalonia.dev` at the repo-pinned source commit/RID/name/hash and consume it through immutable one-shot launch authority; release-version-only artifacts, official sidecars, old official caches, ambient `PATH`, arbitrary custom suffixes, and arbitrary external endpoints remain unsupported fallbacks.
- Built-in shared startup must use the sidecar startup and connection security posture in `docs/decisions/2026-05-04-sidecar-startup-connection-security.md`: loopback-only launch, generated internal Basic auth, endpoint validation, and no unauthenticated retry.
- `ServerEndpoint` remains an advanced external-server escape hatch, not the normal shared-sidecar mechanism and not a bypass around custom sidecar validation.
- Sidecar startup should be coalesced so concurrent controls wait on the same compatible launch instead of racing multiple processes.
- Runtime sessions should hold reference-counted leases; failed built-in startup after lease acquisition, `ResetAsync()`, or `ShutdownAsync()` releases the control's lease and must not terminate a shared server while another compatible control still uses it.
- Each shared lease entry owns a synchronized manager-created global-event hub so concurrent compatible acquires cannot race into duplicate `/global/event` stream owners for the same lease key/process.
- Session state, approvals, questions, cancellation, capabilities, diagnostics, and errors must remain session-scoped even when the process is shared. Managed sessions are event-driven and do not own periodic polling; advanced external endpoints use their selected per-session SSE route with same-route reconnect and a fresh authoritative baseline instead of polling.
- Duplicate controls attached to the same upstream session must have an explicit policy before being advertised as supported, either blocked as conflicting writable sessions or serialized as a deliberate mirrored-session mode.
- Same-workspace sharing was the safer first implementation slice and is now landed. Cross-workspace one-process sharing is now implemented for the built-in runtime path by excluding workspace path from process lease identity while keeping normal request-scoped directory routing, per-workspace lease/bootstrap state, manager-owned global-event directory-first demux with same-session authoritative-session-id mismatch tolerance, explicit workspace filtering for route-backed catalog/get/children rows, and active-session request scoping for approvals/questions/cancellation.
- Shared topology is orthogonal to first-RC current-RID scope: it does not authorize multi-RID sidecar publication, package-managed sidecar acquisition, or release-grade sidecar distribution claims.

## Validation Before Claiming Implemented

Before docs or release notes claim shared-sidecar support as implemented, validation must prove at least:

- two controls starting concurrently coalesce to one sidecar process;
- two controls can operate two different upstream sessions on that one process without transcript, status, approval, question, cancellation, or capability leakage;
- resetting or shutting down one control does not terminate the process or break the other control;
- failed built-in startup after lease acquisition releases the partial session's lease and does not strand a shared sidecar reference;
- fixed-port and random-port behavior does not race into duplicate processes;
- event delivery remains correct through the manager-owned `/global/event` fanout for same-workspace and cross-workspace managed sessions;
- cross-workspace event delivery remains correct through manager-owned `/global/event` directory-first filtering plus same-session authoritative-session-id mismatch tolerance, with no event, approval, question, cancellation, catalog, child-session, shell, or file-operation leakage between different working directories;
- local current-RID live custom-sidecar proof covers the multi-session behavior.

## Consequences

The same-workspace and cross-workspace built-in implementation has landed with an internal runtime-owned shared sidecar lease manager, failed-startup lease cleanup, synchronized manager-owned `/global/event` fanout, per-workspace bootstrap facts, route-backed catalog/navigation facts, active pending-request scoping for approvals/questions/cancellation, shared-session fanout survival proof, unsafe diagnostic raw-payload omission for ignored/session-mismatched events, loopback-only/generated-auth startup security, tests, docs, and local current-RID custom-sidecar proof for the current managed sidecar risk group when validation records it in the active plan. Broader shared-topology safety claims still require later first-release parity work for broader snapshot truth and Windows/current-RID closeout; WU9 now classifies provider/account/config conservatively as provider/model facts only and does not claim provider auth, account/OAuth behavior, config mutation, credential storage, or provider-settings support.

This decision promotes shared sidecar topology as current architecture direction while preserving the control-first product boundary and host-owned shell composition.
