# Diagnostics Hover Dismiss Plan

Date: 2026-04-26

## Scope
- Fix the transcript diagnostics footer flyout so hover-opened `Debug N` details do not stay open after the pointer leaves the diagnostics indicator.
- Preserve the existing compact footer-left diagnostics affordance and the shared hover, focus, and click open path.
- Keep the change inside the reusable control; no runtime, sample-host, or public contract expansion is needed.

## Assumptions And Unknowns
- Assumption: the intended hover behavior is anchored to the `Debug N` indicator, not the popup contents, so moving from the indicator into the flyout should still close it.
- Assumption: focus and click can continue to open the same flyout; pointer exit should close any currently attached diagnostics flyout for that indicator.
- Unknown: exact platform pointer timing may vary, so the proof should target the control event contract rather than pixel-level movement.

## Checklist
- status: completed
- owner: current agent thread
- file scope: `OpenCodeControl.axaml`, `OpenCodeControl.axaml.cs`, controls tests, current-state/control-contract docs
- deliverable: diagnostics flyout hides on `PointerExited` from the diagnostics footer button
- verification: focused diagnostics flyout test, `Risk=ControlRichSurface`, and fast suite passed
- blocker: none known
- done-when: behavior is implemented, docs are updated, validation is recorded, and the task branch is locally committed

## Implementation Notes
- Add `PointerExited` handling to `DiagnosticsFooterButton`.
- Hide the button's attached flyout directly from the close handler so entering the flyout content does not keep it alive.
- Extend diagnostics flyout tests to cover hover-open then pointer-exit dismissal.

## Validation
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptDiagnosticsFlyoutOpensFromHoverFocusAndClickPaths"` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
