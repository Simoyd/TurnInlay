# Diagnostics Flyout Flicker Fix

Date: 2026-04-26

## Scope
- Fix hover flicker on the compact transcript diagnostics `Debug <count>` indicator.
- Keep diagnostics as secondary debug disclosure owned by `OpenCodeControl`.
- Do not change product boundaries, host contracts, transcript collapse semantics, or sample-host behavior.

## Investigation
- The diagnostics indicator opens an attached `Flyout` from `PointerEntered` and hides it on `PointerExited`.
- The flyout currently uses Avalonia's default `Standard` show mode, which takes focus when opened. That matches the user's suspicion that focus might be involved and is unnecessary for hover disclosure.
- The same button also declares a separate `ToolTip.Tip`, so hovering the tiny `Debug <count>` target can involve two popup surfaces: the diagnostics flyout and the normal tooltip text.
- The attached flyout had no explicit beside-control placement, leaving Avalonia's default placement to decide where to show a relatively large popup from a small footer target. If that popup overlaps the target or cursor, hit testing can immediately produce `PointerExited`, hide the flyout, then allow `PointerEntered` to fire again, causing visible flicker.

## Fix Plan
- Pin the diagnostics flyout beside the indicator with an explicit right-edge placement and small offset.
- Use transient flyout show mode so hover disclosure does not take focus from the button/control.
- Remove the redundant normal tooltip from the diagnostics button; the diagnostics flyout is the hover disclosure.
- Keep the existing rule that leaving the `Debug <count>` indicator closes the flyout, including moving onto the flyout itself.
- Make the open handler idempotent so repeated hover/focus/click events do not re-show an already-open popup.

## Validation
- Strengthen controls tests to assert explicit flyout placement, transient show mode, offset, absence of the redundant tooltip, hover/focus/click open behavior, and pointer-exit close behavior.
- Run the focused diagnostics controls tests.
- Run the fast suite if the focused pass succeeds within normal timing expectations.

## Result
- `DiagnosticsFooterButton` now uses one attached diagnostics flyout as the hover disclosure. The redundant normal `ToolTip.Tip` was removed.
- The diagnostics flyout is explicitly placed beside the indicator with `RightEdgeAlignedTop` plus a small horizontal offset, reducing the chance that the popup overlaps the tiny hover target and immediately triggers pointer exit.
- The diagnostics flyout uses `Transient` show mode so hover/focus/click disclosure does not steal focus from the control.
- Repeated open requests are idempotent when the flyout is already open; pointer exit still closes the flyout, including when the pointer moves from the indicator onto the flyout surface.

## Validation Record
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptDiagnosticsUseFooterFlyoutIndicator|TranscriptDiagnosticsFlyoutOpensFromHoverFocusAndClickPaths"`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: first run exposed an intermittent existing controls dispatcher access failure in `ComposerBuildsStructuredPromptPartsForAgentAndFileMentions`.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.ComposerBuildsStructuredPromptPartsForAgentAndFileMentions"`: passed on exact rerun.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed on rerun.
