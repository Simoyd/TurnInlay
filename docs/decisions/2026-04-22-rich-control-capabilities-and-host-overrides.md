# 2026-04-22 Rich Control Capabilities And Host Overrides

## Status
Accepted

## Context
The control is the supported product boundary, so it must be powerful enough to satisfy real host apps without forcing them to build every secondary surface from scratch.

At the same time, those secondary surfaces cannot harden into mandatory shell doctrine because host ADEs remain subjective and business-specific.

## Decision
1. The control should support rich secondary capabilities when the session exposes them.
2. Those capabilities include, at minimum, model or variant selection, markdown rendering, thinking or reasoning display, compaction display, diagnostics, and standard message actions.
3. These built-ins must be optional and host-overridable.
4. Hosts must be able to disable a built-in surface and drive the same underlying capability through external UI using methods, callbacks, events, or equivalent hooks.
5. Transcript rendering must stay high performance through virtualization, bounded caches, streaming-aware rendering, and compaction-aware memory behavior.
6. All routine visual customization should be achievable through normal Avalonia styling and control-level options rather than template forks for every common change.

## Consequences
- The control contract must be capability-driven rather than assumption-driven.
- Feature toggles and host override seams are part of the public direction, not incidental implementation details.
- Rich transcript content is in scope, but embedded editors, browsers, and general viewers are still out of scope.
- Performance work is not polish-only; it is a product requirement for the control boundary.
