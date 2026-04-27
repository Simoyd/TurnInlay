# Diagnostics Hover Popup Stability Fix

Date: 2026-04-26

## Scope
- Fix the remaining flicker on the transcript diagnostics `Debug <count>` footer indicator.
- Keep the disclosure anchored beside the indicator and close it when the pointer leaves the indicator, including when the pointer moves onto the disclosure surface.
- Keep diagnostics secondary and out of normal transcript rows.
- Do not change host-facing contracts, runtime contracts, sample-host behavior, or transcript collapse semantics.

## Root Cause
- The prior fix still used Avalonia `Flyout` for hover disclosure.
- A `Flyout` is still a focus/popup primitive with overlay behavior even in transient mode.
- Opening that popup from `PointerEntered` can make the tiny `Debug <count>` button receive `PointerExited`; the close handler hides the flyout, the button can immediately receive `PointerEntered` again, and the cycle repeats as visible flicker.
- This matches the user report after the first fix: beside placement and transient mode reduced overlap risk but did not remove the popup primitive that was stealing hover state.

## Fix
- Replace the hover `Flyout` with a named `Popup` bound to per-message disclosure state.
- Configure the popup as non-interactive: `IsHitTestVisible=false`, `IsLightDismissEnabled=false`, `ShouldUseOverlayLayer=false`, and pass-through overlay settings back to the diagnostics button.
- Open/close by toggling `OpenCodeMessageViewItem.IsDiagnosticsDisclosureOpen` from the button's own hover, focus, click, pointer-exit, and focus-loss handlers.
- Remove the attached flyout path from diagnostics so there is no competing hover popup primitive on the indicator.

## Validation
- Update diagnostics tests to assert there is no attached flyout, the popup is beside the button, non-hit-testable, pass-through, and opens/closes from the expected handler paths.
- Run focused diagnostics tests.
- Run the fast suite after the focused pass.

## Result
- Diagnostics no longer use an attached `Flyout` for hover disclosure.
- `Debug <count>` now opens a per-message, non-hit-testable `Popup` placed beside the indicator.
- Pointer exit and focus loss close the disclosure by toggling message view state, so moving onto the popup does not keep it alive and the popup cannot steal hover from the indicator.

## Validation Record
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptDiagnosticsUseFooterFlyoutIndicator|TranscriptDiagnosticsDisclosureOpensFromHoverFocusAndClickPaths"`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: first run hit an unrelated runtime autosave timeout in `LatestAutosaveRestoresIntoFreshSessionFromStorageRoot`; all controls tests passed.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.LatestAutosaveRestoresIntoFreshSessionFromStorageRoot"`: passed on exact rerun.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface"`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed on rerun.
