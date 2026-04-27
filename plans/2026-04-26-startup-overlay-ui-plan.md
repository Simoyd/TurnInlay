# Startup Overlay UI Plan

## Context
- The current control has a real off state (`Uninitialized` / `Not started`) and an async `StartAsync()` gap before a built-in session is bound.
- Today that gap leaves the normal controls visible even though the operator cannot use them yet.
- The requested behavior fits the reusable control boundary as control-owned presentation state, not a host shell feature.

## Agent Findings
- Existing lifecycle state is sufficient, but `StartAsync()` needs an explicit pre-bind startup flag because no session exists while the runtime is being created.
- The first acrylic/progress-bar implementation was visually wrong: the acrylic layer could degrade into a flat gray wash and the themed indeterminate `ProgressBar` looked like a rectangular bar inside the circular icon slot.
- Avalonia 12 in this repo does not expose a concrete `BlurEffect`; the reliable whole-control defocus path is a control-local `RenderTargetBitmap` snapshot of `ChromeRoot`, downscaled and stretched back under the overlay.
- The startup indicator should be a custom fixed-size circular ring spinner built from `Ellipse`/`Path` with a `RotateTransform` animation, not an Avalonia `ProgressBar`.
- Tests should assert named visual structure and lifecycle behavior, not screenshots or pixel comparisons.

## Implementation Plan
- Add control view-model startup overlay properties for off/startup visibility, title, detail text, power glyph visibility, and progress visibility.
- Set startup-in-progress immediately after `StartAsync()` validates configuration and before awaiting runtime startup.
- Clear startup-in-progress after success or failure while allowing the off overlay to return if startup fails or the control is reset.
- Add a topmost overlay layer over the existing control chrome, block input without disabling visual styling, project a blurred/defocused chrome snapshot while the overlay is active, and fade the overlay out quickly once a ready session is bound.
- Add focused headless tests for off state, in-flight startup, custom spinner structure, snapshot-defocus structure, fade completion, and reset returning to the off overlay.
- Update durable control contract and current-state docs.

## Validation
- Focused controls tests for startup overlay lifecycle.
- Fast suite with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` using the repo test-timeout guidance.

## Result
- Implemented and corrected. The control now projects a full-surface startup/off overlay over the existing chrome, blocks underlying input without graying enabled controls, uses a downscaled `RenderTargetBitmap` snapshot as the full-control defocus layer, shows a large power glyph before startup, switches to a custom circular ring spinner while `StartAsync()` is awaiting the built-in runtime session, and fades the overlay out quickly once a session is bound.
- Focused headless tests cover the off overlay, in-flight startup overlay, custom non-`ProgressBar` spinner structure, snapshot-defocus structure, fade/input restoration, and reset returning to the off overlay.
