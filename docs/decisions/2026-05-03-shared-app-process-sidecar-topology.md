# Shared App Process Sidecar Topology

Date: 2026-05-03

## Status

Accepted.

## Context

OpenCode Desktop runs one app-level OpenCode server/sidecar and hosts many sessions inside that server. The desktop shell owns app navigation and session selection, while session data flows through server routes and event streams.

OpenCodeAvalonia's current built-in path is narrower: each `OpenCodeControl` creates an `OpenCodeRuntimeSession`, and that session starts its own `OpenCodeServerProcess` unless an advanced `ServerEndpoint` is supplied. That is safe for a one-control debug/proof path, but it is the wrong default topology for a host with multiple tabs or panes because it can start one sidecar process per control.

## Decision

OpenCodeAvalonia should target an automatic app/process-level shared custom sidecar topology for the built-in runtime path.

Multiple compatible `OpenCodeControl` instances in the same host process should acquire leases from an internal runtime-owned sidecar manager and create or attach separate upstream sessions on the same validated custom sidecar/server instance. Hosts should not have to create a singleton runtime manager, pass endpoints between controls, or understand sidecar lifecycle details for the normal black-box path.

Each `OpenCodeControl` remains one active session surface. This decision does not turn the control into a tab manager, session router, desktop shell, editor, browser, file viewer, or sample orchestration layer.

## Required Shape

- The shared manager belongs under `src/OpenCodeAvalonia.Runtime`, not under `samples/`.
- Built-in startup must continue to require a validated custom `1.14.24-avalonia.*` sidecar; official sidecars, old official caches, ambient `PATH`, and arbitrary external endpoints remain unsupported fallbacks.
- `ServerEndpoint` remains an advanced external-server escape hatch, not the normal shared-sidecar mechanism and not a bypass around custom sidecar validation.
- Sidecar startup should be coalesced so concurrent controls wait on the same compatible launch instead of racing multiple processes.
- Runtime sessions should hold reference-counted leases; `ResetAsync()` or `ShutdownAsync()` releases the control's lease and must not terminate a shared server while another compatible control still uses it.
- Session state, approvals, questions, cancellation, capabilities, polling, diagnostics, and errors must remain session-scoped even when the process is shared.
- Duplicate controls attached to the same upstream session must have an explicit policy before being advertised as supported, either blocked as conflicting writable sessions or serialized as a deliberate mirrored-session mode.
- Same-workspace sharing is the safer first implementation slice. Cross-workspace sharing requires proof that request-scoped directory routing fully isolates state despite a shared process and working-directory launch context.
- Shared topology is orthogonal to first-RC current-RID scope: it does not authorize multi-RID sidecar publication, package-managed sidecar acquisition, or release-grade sidecar distribution claims.

## Validation Before Claiming Implemented

Before docs or release notes claim shared-sidecar support as implemented, validation must prove at least:

- two controls starting concurrently coalesce to one sidecar process;
- two controls can operate two different upstream sessions on that one process without transcript, status, approval, question, cancellation, or capability leakage;
- resetting or shutting down one control does not terminate the process or break the other control;
- fixed-port and random-port behavior does not race into duplicate processes;
- event delivery remains correct when using filtered instance SSE, unfiltered fallback, or any future shared event fanout;
- local current-RID live custom-sidecar proof covers the multi-session behavior.

## Consequences

Current implementation remains incomplete until a runtime-owned shared sidecar manager, tests, docs, and live custom-sidecar proof land. The one-control debug/proof host may continue to work with one control, but future multi-tab or multi-pane host behavior should not normalize per-control sidecar processes.

This decision promotes shared sidecar topology as current architecture direction while preserving the control-first product boundary and host-owned shell composition.
