# Startup Loading Flicker Fix Plan

Date: 2026-04-26

## Problem
- The startup overlay can flash back to the reset/off power presentation right before it disappears after successful built-in startup.
- The flicker is visually small but undermines the intended smooth spinner-to-control handoff.

## Findings
- `StartAsync()` currently sets `IsStarting` to `false` before binding and syncing the newly created session.
- While the previous view-model state is still `Uninitialized`, clearing `IsStarting` makes `ShowStartupPowerIcon` and the `OpenCode is off` title true again.
- The overlay remains visible during its fade/hide timer, so that transient off presentation can render as a final power-off flash.

## Scope
- Keep the startup spinner presentation active until the successful session bind has synced the non-uninitialized session state.
- Preserve the off overlay for true unstarted/reset/startup-failure states.
- Add focused control test coverage that the successful startup handoff does not reveal the power icon while the overlay is fading out.
- Update durable docs only for the live implementation truth touched by this bug fix.

## Validation
- Run the focused startup overlay control tests.
- Run the fast non-slow solution test suite if time permits after the focused tests.

## Work Items
- [x] Inspect startup overlay state flow.
- [x] Identify the success-path ordering bug.
- [x] Patch the success handoff order.
- [x] Add regression coverage.
- [x] Run validation.
- [x] Commit the completed task branch.

## Implementation Notes
- `StartAsync()` now binds and syncs the created session before clearing the startup-in-progress flag, then reapplies the overlay state so the fade begins from the bound state rather than from the old uninitialized state.
- The startup overlay presentation now reserves the off/power glyph only for the true uninitialized state; successful bound states keep the startup spinner/title for the fade-out handoff.
- `StartAsyncShowsStartupOverlayUntilBuiltInSessionBinds` now asserts that the success handoff does not expose the power icon and keeps the startup title while the overlay is disappearing.

## Validation Results
- Passed: `dotnet test "tests\\OpenCodeAvalonia.Controls.Tests\\OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~StartAsyncShowsStartupOverlayUntilBuiltInSessionBinds"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`
- During merge-to-`origin/dev` closeout, latest `origin/dev` integration exposed a deterministic fixed-delay assumption in `DecisionReviewRecordsQuestionSubmitAndDismissWithoutHostBridgePolicyChanges`; the test now waits for the expected async decision-review row and the exact rerun passes.
