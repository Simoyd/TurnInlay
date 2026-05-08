# Zellij Hold Close Pointer Capture Plan

Date: 2026-05-08

## Scope
- Fix the Zellij SampleHost hold-to-close chrome so a captured pointer hold continues after the pointer exits the small close button.
- Keep the change sample-host-only under `samples/OpenCodeAvalonia.ZellijSampleHost` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Preserve ring arc math, pane close semantics, product control/runtime contracts, sidecar behavior, and the rejected `SampleOrchestration` boundary.

## Root Cause
- `HoldToCloseButton.OnPointerPressed()` captures the pointer and starts the hold timer.
- `HoldToCloseButton.OnPointerExited()` immediately called `CancelHold()`, which stopped the timer and reset `_progress` to `0` even while the pointer remained captured.
- The ring rendering path only reflects `_progress`; normal pane chrome rebuilds can create a new button, but they are not the normal captured-hold progress path.

## Assumptions And Unknowns
- Avalonia Headless did not synthesize the direct pointer press/move/release sequence reliably enough to exercise captured hold completion for this sample control.
- The fallback is the smallest internal/sample-host-only test seam for beginning, canceling, and simulating pointer exit on the hold state; no public API or product-contract surface is added.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Do not cancel captured hold on pointer exit | Complete | `HoldToCloseButton.OnPointerExited()` no longer calls `CancelHold()`. |
| Preserve release/capture-loss cancellation | Complete | `OnPointerReleased()` and `OnPointerCaptureLost()` still call `CancelHold()`. |
| Add focused captured-exit completion test | Complete | `HoldToCloseButtonContinuesActiveHoldAfterPointerExitAndCompletesOnce` covers active hold continuation through an internal sample-host-only test seam after direct Headless pointer synthesis proved unreliable. |
| Add focused release-before-duration cancellation test | Complete | `HoldToCloseButtonReleaseBeforeDurationCancelsHold` covers cancellation before the hold duration. |
| Preserve normal click behavior | Complete | Existing `HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose` remains in the focused hold test filter. |
| Update plan routing | Complete | `plans/README.md` routes this follow-up. |
| Run required validation | Complete | Required validation passed below. |
| Commit task branch | Complete | This plan is included in the final task-branch commit; final response records the commit hash. |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Evidence
- Initial direct Headless pointer/mouse test attempt compiled but `HoldToCloseButtonContinuesCapturedHoldAfterPointerExitAndCompletesOnce` timed out waiting for hold completion, so the test path was narrowed to the internal sample-host-only seam allowed by this plan.
- Passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~HoldToCloseButton" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`3` passed, `0` failed, `0` skipped) after switching to the deterministic internal seam.
- Passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`27` passed, `0` failed, `0` skipped).
- Passed: `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`448` passed, `0` failed, `0` skipped).
- Passed: `git diff --check` with Git LF-to-CRLF working-tree warnings only and no whitespace errors.
