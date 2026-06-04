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
- Keep the pending target active through the selectable-text pointer gesture, then clear it on transcript reset or a dispatcher-posted cleanup after release.
- During that pending gesture window, suppress transcript selectable hit-area bring-into-view requests even when Avalonia headless/source routing reports a duplicated selectable owner instance.

## Done Ledger

- [x] Created exclusive WSL task worktree from fetched `origin/dev` on `ai/no-selection-scroll`.
- [x] Added targeted selectable-text bring-into-view suppression under `src/OpenCodeAvalonia.Controls`.
- [x] Added a focused headless regression under `tests/OpenCodeAvalonia.Controls.Tests`.
- [x] Recorded review finding that the first regression used private helper setup plus a synthetic `RequestBringIntoView` and did not prove the real pointer arming path.
- [x] Reworked the regression to use real headless `MouseDown`/drag/`MouseUp` against an actual visible transcript selectable text coordinate, with the post-press request proving `OnTranscriptPointerPressed` armed suppression.
- [x] Narrowly extended suppression lifetime through the selectable-text pointer gesture and dispatcher-posted post-release cleanup after the real drag exposed a release/final-selection scroll escape.
- [x] Run focused regression validation after follow-up.
- [x] Run matching transcript scroll risk validation after follow-up.
- [x] Broad `Speed!=Slow` validation not rerun in the follow-up lane per scoped review-fix instructions; prior lane status is recorded below.
- [x] Commit local task branch handoff.
- [x] Commit local follow-up task branch handoff.

## Validation Ledger

- Pre-review `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptSelectableTextPointerFocusDoesNotChangeOffBottomOffset"`: passed, 1 synthetic-helper test passed, 0 failed.
- Pre-review `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: failed on unrelated-looking runtime test `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionSharedSidecarTests.ManagedWslGlobalEventRunnerLossFailsClosedWithoutReconnectOrPerSessionFallback` message mismatch; not triaged in this scoped follow-up lane.
- Pre-review `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed, 16 matched controls tests passed, non-matching projects reported no tests for the filter.
- Follow-up `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptSelectableTextPointerFocusDoesNotChangeOffBottomOffset"`: passed, 1 real-pointer regression passed, 0 failed.
- Follow-up `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed, 16 matched controls tests passed, non-matching projects reported no tests for the filter.

## Manual Blocker And Bypass Ledger

- Manual interactive GUI/app UI validation: not run, out of scope without explicit launch authorization.
- Public host contract changes: none planned.
- Bypasses/fallbacks: none planned.
