# Shared App Process Sidecar Topology

Date: 2026-05-03

## Status
Accepted. Immutable shared startup requires exact stamped dev `2.2.5-avalonia.dev` at the source recorded in [current state](../architecture/current-state.md), with matching RID/name/hash identity. [Opt-in native API access](2026-11-02-opt-in-native-api-attachment.md) adds external borrowing without transferring the foreground owner's lifetime. Provider/account policy remains outside the control.

## Context

Native delivery follows [the clean-break decision](2026-11-01-native-v2-clean-break.md). Shared process/lease ownership, manager-owned fanout and isolation remain required.

OpenCode Desktop runs one app-level OpenCode server/sidecar and hosts many sessions inside that server. The desktop shell owns app navigation and session selection, while session data flows through server routes and event streams.

Before the 2026-05-03 shared-topology implementation, each built-in `OpenCodeControl`/`OpenCodeRuntimeSession` started its own `OpenCodeServerProcess` unless an advanced `ServerEndpoint` was supplied. That was safe for a one-control debug/proof path, but it was the wrong default topology for a host with multiple tabs or panes because it could start one sidecar process per control.

## Decision

OpenCodeAvalonia should target an automatic app/process-level shared custom sidecar topology for the built-in runtime path.

Multiple compatible `OpenCodeControl` instances in the same host process should acquire leases from an internal runtime-owned sidecar manager and create or attach separate upstream sessions on the same validated custom sidecar/server instance. Hosts should not have to create a singleton runtime manager, pass endpoints between controls, or understand sidecar lifecycle details for the normal black-box path.

Each `OpenCodeControl` remains one active session surface. This decision does not turn the control into a tab manager, session router, desktop shell, editor, browser, file viewer, or sample orchestration layer.

## Required Shape

- The shared manager belongs under `src/OpenCodeAvalonia.Runtime`, not under `samples/`.
- Built-in shared startup must use the sidecar startup and connection security posture in `docs/decisions/2026-05-04-sidecar-startup-connection-security.md`: loopback-only launch, generated internal Basic auth, endpoint validation, and no unauthenticated retry.
- Built-in startup consumes the selected identity through immutable one-shot launch authority; release-version-only artifacts, official sidecars, stale caches, ambient `PATH`, arbitrary suffixes, and arbitrary external endpoints remain unsupported fallbacks.
- `ServerEndpoint` remains an advanced external-server escape hatch, not the normal shared-sidecar mechanism and not a bypass around custom sidecar validation.
- Sidecar startup should be coalesced so concurrent controls wait on the same compatible launch instead of racing multiple processes.
- Runtime sessions should hold reference-counted leases; failed built-in startup after lease acquisition, `ResetAsync()`, or `ShutdownAsync()` releases the control's lease and must not terminate a shared server while another compatible control still uses it.
- Each shared lease entry owns a synchronized manager-created native `/api/event` hub so compatible acquires cannot race into duplicate stream owners for the same lease key/process.
- Session state, approvals, Forms, cancellation, capabilities, diagnostics and errors remain session-scoped. Managed sessions are event-driven without polling or terminal automatic reconnect; advanced external endpoints may recover classified transient loss on the same native route with a fresh authoritative baseline and writes closed until reconciled.
- Duplicate controls attached to the same upstream session must have an explicit policy before being advertised as supported, either blocked as conflicting writable sessions or serialized as a deliberate mirrored-session mode.
- Cross-workspace sharing excludes workspace from process lease identity while retaining request location scoping and workspace-filtered catalog/attach. Located native events require matching location and session; locationless process-native execution facts require an exact attached/related-child subscription, never a workspace wildcard. No mismatched-location session fallback remains.
- Shared topology is orthogonal to first-RC current-RID scope: it does not authorize multi-RID sidecar publication, package-managed sidecar acquisition, or release-grade sidecar distribution claims.

## Validation Before Claiming Implemented

Before docs or release notes claim shared-sidecar support as implemented, validation must prove at least:

- two controls starting concurrently coalesce to one sidecar process;
- two controls can operate two different upstream sessions on that one process without transcript, status, approval, question, cancellation, or capability leakage;
- resetting or shutting down one control does not terminate the process or break the other control;
- failed built-in startup after lease acquisition releases the partial session's lease and does not strand a shared sidecar reference;
- fixed-port and random-port behavior does not race into duplicate processes;
- event delivery remains correct through manager-owned `/api/event` for same-workspace and cross-workspace sessions;
- exact location/session routing and the narrow locationless execution case prevent event, approval, form, cancellation, catalog, child-session, shell or file-operation leakage between workspaces;
- local current-RID live custom-sidecar proof covers the multi-session behavior.

## Consequences

The native implementation retains shared leases, failed-startup cleanup, manager-owned fanout, isolated session/catalog/interaction state and metadata-only diagnostics. [Current state](../architecture/current-state.md) owns accepted Linux/current-RID proof and completed targeted independent review. Windows/managed-WSL native execution and broader safety remain unproved; provider/account/config scope remains provider/model facts only, not credentials, OAuth, config mutation or settings UI.

This decision promotes shared sidecar topology as current architecture direction while preserving the control-first product boundary and host-owned shell composition.
