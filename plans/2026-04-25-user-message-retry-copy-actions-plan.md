# User Message Retry And Copy Actions Plan

## Goal
- Remove the misleading `Retry` action from assistant messages.
- Put the retry affordance on user messages, matching the runtime behavior that resubmits the previous user turn.
- Replace the top-of-text-card `Copy text` control with the existing message-level `Copy` action in the bottom message-action row.
- Render user-message `Retry` and message-level `Copy` as bottom message actions when message actions are enabled.

## Current Findings
- `OpenCodeRuntimeSession.RetryLastTurnAsync()` retries by resubmitting the latest user text, not by retrying an assistant response from that assistant message.
- Runtime message action availability currently adds `Retry` to assistant messages.
- `OpenCodeControl` already has a message-level `Copy` handler, but the transcript message-action row does not render a `Copy` button.
- Text-block copy is currently rendered before the text content inside each text card, while the message-level copy handler already exists but has no visible button.

## Implementation Checklist
- [x] Change runtime-derived retry availability from assistant messages to user messages.
- [x] Render message-level `Copy` in the bottom message action row.
- [x] Keep `Retry` in the same bottom message action row, now visible only for the retryable user message.
- [x] Keep `Open` in the bottom message action row for messages with external targets.
- [x] Remove the top-of-text-card `Copy text` button so copy no longer appears above text content.
- [x] Update tests that asserted assistant-message retry availability or button placement.
- [x] Update reference docs so `RetryLastTurnAsync()` and built-in message actions are not ambiguous.

## Assumptions
- The requested retry action remains the existing `RetryLastTurnAsync()` behavior; this plan does not add a new message-id-specific retry API.
- Message-level `Copy` should copy the whole message plaintext through the existing handler.
- The text-block-specific `copy-text` action is no longer exposed by the default template after this cleanup.

## Validation
- Run targeted control/runtime tests that cover message actions and retry routing.
- Run the repository fast suite with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` if targeted tests pass.
- Commit the completed task branch locally without pushing.
