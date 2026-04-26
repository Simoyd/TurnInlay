# Startup Overlay UI Plan

## Context
- The current control has a real off state (`Uninitialized` / `Not started`) and an async `StartAsync()` gap before a built-in session is bound.
- Today that gap leaves the normal controls visible even though the operator cannot use them yet.
- The requested behavior fits the reusable control boundary as control-owned presentation state, not a host shell feature.

## Agent Findings
- Existing lifecycle state is sufficient, but `StartAsync()` needs an explicit pre-bind startup flag because no session exists while the runtime is being created.
- Avalonia supports the required pieces with a layered `Grid`, `BlurEffect`, a `Path` power glyph, an indeterminate `ProgressBar`, and `Opacity` transitions.
- Tests should assert named visual state and lifecycle behavior, not pixels or animation frames.

## Implementation Plan
- Add control view-model startup overlay properties for off/startup visibility, title, detail text, power glyph visibility, and progress visibility.
- Set startup-in-progress immediately after `StartAsync()` validates configuration and before awaiting runtime startup.
- Clear startup-in-progress after success or failure while allowing the off overlay to return if startup fails or the control is reset.
- Add a topmost overlay layer over the existing control chrome, blur the underlying chrome while the overlay is active, and fade the overlay out quickly once a ready session is bound.
- Add focused headless tests for off state, in-flight startup, fade completion, and reset returning to the off overlay.
- Update durable control contract and current-state docs.

## Validation
- Focused controls tests for startup overlay lifecycle.
- Fast suite with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` using the repo test-timeout guidance.

## Result
- Implemented. The control now projects a full-surface startup/off overlay over the existing chrome, disables the underlying chrome while the overlay is visible, uses an Avalonia `ExperimentalAcrylicBorder` material as the full-control blur layer, shows a large power glyph before startup, switches to an indeterminate progress indicator while `StartAsync()` is awaiting the built-in runtime session, and fades the overlay out quickly once a session is bound.
- Focused headless tests cover the off overlay, in-flight startup overlay, fade/enable restoration, and reset returning to the off overlay.
