# 2026-04-22 Black-Box Control Modes, Runtime Packaging, And Stable Resume

## Status
Accepted

## Supersession Note
This record remains the original black-box control/runtime packaging and stable-resume decision. Current sidecar policy is narrower: built-in runtime resolution is custom-sidecar-only, official OpenCode sidecars are rejected, first RC support is current-RID only, and upstream runtime seams require supported sidecar proof or fail-closed capability gating. See `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`, `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`, and `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`.

## Context
The adapter-strategy deep dive moved the repo beyond a generic "session adapter" idea into concrete product-boundary choices.

The repo now needs durable policy for:

- how the primary embedding path should work
- where runtime startup and transport code should live
- how restore should behave
- how much lower-level escape hatch should remain available
- how self-contained packaging should be reconciled with a future upstream dependency story

## Decision
1. The primary supported embedding path is one black-box `OpenCodeControl` with built-in runtime startup.
2. A retained advanced escape hatch may exist for host-provided runtime or session integration, but it must remain mutually exclusive with the black-box startup path in one active control instance.
3. `OpenCodeAvalonia.Runtime` is a first-wave supported product assembly and owns runtime startup, transport, snapshot mechanics, and any interim runtime packaging concerns.
4. `OpenCodeAvalonia.Controls` stays free of bundled runtime assets even if the downstream UX is self-contained.
5. Snapshot semantics belong to the runtime or session seam. The control may expose convenience snapshot methods, but it is not the semantic owner of the snapshot format.
6. The persistence boundary is shared: the host owns enablement, storage root, autosave timing, and retention policy; product code owns snapshot or cache format and restore mechanics inside the host-approved root.
7. Restore guarantees a stable resume point, not exact continuation of arbitrary in-flight runtime internals.
8. The supported control experience is phased: baseline transcript, composer, approval, and tool surfaces first, then thin rich surfaces, then markdown and performance polish.
9. Existing upstream server plus SSE surfaces are the first transport path. Early upstream hooks are allowed only for evidenced gaps, and must stay generic and UI-platform-neutral.

## Consequences
- The implementation order becomes `Runtime -> Core -> Control -> Restore -> Packaging -> Sample`, not `Core -> Control -> Packaging`.
- The public control contract can stay black-box friendly without blocking future power-user integration.
- Runtime packaging can later pivot from repo-owned bundled assets to an upstream dependency path without forcing a control-contract rewrite.
- Restore scope stays ambitious on recoverable state while remaining honest about what cannot be resumed exactly.
- The fork remains merge-conscious because early seam work is now explicitly gated by concrete product gaps rather than speculative cleanup.
