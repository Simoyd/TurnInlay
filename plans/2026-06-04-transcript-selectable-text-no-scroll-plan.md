# Transcript Selectable Text No-Scroll Plan

## Scope

Fix transcript selectable-text click/selection focus so it does not scroll the transcript while the operator is reading off-bottom. Preserve existing bottom-follow behavior for new output when pinned at the bottom. Do not change public host contracts, broad auto-scroll behavior, or sample-only code.

## Investigation Findings

- `TranscriptScrollViewer` is focusable and keeps Avalonia's default focus bring-into-view behavior.
- Transcript message content is rendered with `SelectableTextBlock` subclasses and native selectable text controls.
- Existing scroll code distinguishes bottom-follow, operator scroll input, and detail expansion anchoring, but it did not intercept pointer-selection focus `RequestBringIntoView` events.

## Intended Fix

- Detect pointer presses originating from transcript `SelectableTextBlock` or subclasses in the existing transcript pointer tunnel handler.
- Store a short-lived pending selectable-text target and the current transcript offset.
- Handle matching `Control.RequestBringIntoViewEvent` on the transcript item subtree before the outer scroll presenter changes offset.
- Clear the pending target on pointer release, transcript reset, and dispatcher-posted cleanup.

## Done Ledger

- [x] Created exclusive WSL task worktree from fetched `origin/dev` on `ai/no-selection-scroll`.
- [x] Added targeted selectable-text bring-into-view suppression under `src/OpenCodeAvalonia.Controls`.
- [x] Added a focused headless regression under `tests/OpenCodeAvalonia.Controls.Tests`.
- [x] Run focused regression validation.
- [x] Run required fast suite validation.
- [x] Run matching transcript scroll risk validation.
- [x] Commit local task branch handoff.

## Validation Ledger

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptSelectableTextPointerFocusDoesNotChangeOffBottomOffset"`: passed, 1 test passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, all matched fast tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed, 16 matched controls tests passed, non-matching projects reported no tests for the filter.

## Manual Blocker And Bypass Ledger

- Manual interactive GUI/app UI validation: not run, out of scope without explicit launch authorization.
- Public host contract changes: none planned.
- Bypasses/fallbacks: none planned.
