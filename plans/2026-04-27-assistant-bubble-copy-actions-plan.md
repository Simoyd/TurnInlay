# Assistant Bubble Copy Actions Plan

Date: 2026-04-27

## Scope
- Attach assistant message copy affordances directly below each assistant text bubble.
- Keep diagnostics in the compact message footer because they are secondary metadata.
- Preserve existing message copy behavior and automation names; this is a layout/anchoring correction, not a new copy contract.

## Current Finding
- `OpenCodeControl.axaml` still renders `Copy message` inside `MessageFooterRow`, after all message blocks and diagnostics.
- The previous `MessageFooterAlignmentGrid` correction aligned footer width to content but did not change vertical ownership.
- Short assistant replies can therefore appear to have no nearby copy affordance, and rich assistant replies put copy closer to diagnostics/footer than to the response bubble.

## Implementation Checklist
- Add a transcript block flag for assistant text blocks that should host inline copy.
- Mark every assistant text block as an inline copy host when message actions expose copy and message actions are enabled.
- Render an inline icon-only `Copy message` action directly below the `TranscriptTextBlock` bubble, right-aligned within that bubble host.
- Remove assistant text-message copy from the bottom footer by making footer copy available only when no inline assistant copy host exists.
- Leave retry, open, diagnostics, code-block copy, and tool-field copy behavior unchanged.
- Update tests to assert vertical proximity under short and rich assistant bubbles.

## Validation Target
- Targeted controls tests for message actions and diagnostics layout.
- Fast suite through `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.

## Implementation Record
- Added assistant-copy host metadata to transcript text blocks.
- Marked every assistant text block as an inline copy host when message copy actions are enabled.
- Rendered `Copy message` directly below each assistant text bubble and right-aligned to that bubble host.
- Suppressed footer copy for assistant messages that have inline bubble copy; diagnostics and fallback/non-assistant actions remain footer-owned.
- Updated layout tests to use effective visibility when searching whole-window visual descendants so inactive hidden template children are not counted as visible actions.
- Updated the busy thinking indicator expectation: bubble-attached copy stays directly below the assistant bubble, and the activity indicator follows the rendered blocks/copy row.

## Validation Result
- `dotnet test OpenCodeAvalonia.sln --filter "ShortAssistantResponseShowsCopyActionAlignedToBubble|AssistantCopyActionStaysBelowBubbleWhenDiagnosticsArePresent|TranscriptMessageActionsPutRetryOnUserMessageAndCopyAtBottom|OpenCodeControlPowerSurfacesStayInsideControlBounds"` passed after the visual-tree selector correction.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "ThinkingIndicatorShowsInsideActiveAssistantMessageBelowBubbleCopyAction|ShortAssistantResponseShowsCopyActionAlignedToBubble|AssistantCopyActionStaysBelowBubbleWhenDiagnosticsArePresent"` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed after updating the thinking indicator ordering test.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed.
