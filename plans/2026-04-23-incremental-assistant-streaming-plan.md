# 2026-04-23 Incremental Assistant Streaming Plan

## Status
Completed

## Goal
Make assistant transcript bubbles visibly populate while OpenCode is generating text, instead of waiting for the next complete message refresh or final assembled message.

## Investigation Summary
- Current runtime behavior treats `message.part.delta` the same as a normal transcript invalidation and schedules a full `/session/{id}/message` refresh behind a 75 ms refresh debounce.
- The control view model already reuses message view items by stable message id, so the UI can update one active tail bubble without rebuilding the whole transcript.
- Upstream OpenCode's generated SDK and app reducer show that `message.part.delta` carries `sessionID`, `messageID`, `partID`, `field`, and `delta`, and the upstream app appends `delta` to the matching part locally.
- Therefore the best fix is not faster full polling. The best fix is a runtime-side live transcript cache that applies upstream message, part, and delta events directly, while retaining full refresh as fallback when events arrive out of order or lack enough data.

## Assumptions And Unknowns
Assumptions:
- Upstream sends `message.updated` before or near `message.part.updated`, and sends `message.part.updated` before `message.part.delta` for normal text/reasoning streaming.
- A local delta cache is safe because full refresh remains the source-of-truth fallback and reconciliation path.
- The control should not expose a new host-facing streaming throttle knob for this slice; the default should feel real-time without expanding public API.

Unknowns:
- Some providers may send very small or very large token chunks, so notification batching may need tuning after manual smoke.
- Non-text part delta fields may appear later; unsupported delta shapes should fall back to full refresh instead of being silently normalized incorrectly.

## Implementation Plan
- Track upstream part ids internally in `OpenCodeRuntimeSession` alongside normalized `OpenCodeMessagePart` values.
- Parse and apply `message.updated` events locally to create or update normalized message shells.
- Parse and apply `message.part.updated` and `message.part.removed` events locally when the target message is known.
- Apply `message.part.delta` locally for text and reasoning `text` fields, with lightweight notification batching around 12 characters or 50 ms so the active bubble visibly grows without forcing a full HTTP refresh for every chunk.
- Keep full refresh for session lifecycle, approvals/questions, unsupported part shapes, out-of-order events, reconnects, and any local-apply miss.
- Avoid autosaving on every streaming delta; recoverable-boundary capture should remain tied to full refresh/stable states.

## Acceptance Criteria
- A streamed assistant text part becomes visible from SSE deltas even when the fake `/session/{id}/message` endpoint does not yet contain the final text.
- Existing full-refresh behavior still handles cross-session filtering, tool activity, approvals, questions, and final reconciliation.
- Public control contracts remain unchanged.
- Docs reflect that repeated streaming updates are now applied from SSE deltas rather than relying only on full transcript refresh.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Runtime` | deliverable: local live transcript delta application | verification: runtime focused tests plus solution test | blocker: none | done-when: fake SSE deltas populate assistant text before endpoint finalization
- [x] status: done | owner: root implementation agent | file scope: `tests/OpenCodeAvalonia.Runtime.Tests` | deliverable: regression coverage for visible delta streaming | verification: `dotnet test` | blocker: none | done-when: test proves no full message endpoint update is needed for delta text visibility
- [x] status: done | owner: root implementation agent | file scope: `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, this plan | deliverable: durable docs aligned with behavior | verification: docs reviewed against code | blocker: none | done-when: streaming rules explain direct SSE delta application

## Implementation Notes
- `OpenCodeRuntimeSession` now tracks upstream part ids internally alongside normalized live messages.
- The runtime applies `message.updated`, `message.part.updated`, `message.part.removed`, and supported text/reasoning `message.part.delta` events directly to the live transcript cache.
- Delta notifications are lightly batched around 12 characters or 50 ms, which keeps the active assistant bubble visibly growing without forcing an HTTP message refresh for every token chunk.
- Full refresh remains the fallback for reconnects, session lifecycle events, unsupported part shapes, out-of-order event misses, and stable reconciliation.
- Recoverable autosave capture remains on full refresh/stable-boundary paths rather than every streamed delta.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter MessagePartDeltasPopulateAssistantTextBeforeFullMessageRefresh` passed.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `5`, Runtime `26`, Controls `50`, SampleHost `5`.

## Residual Risks / Follow-ups
- Manual GUI smoke against a real provider should still tune perceived batching if a provider emits unusually tiny or unusually large deltas.
- Unsupported non-text delta fields still fall back to full refresh by design; add local handling only when a concrete upstream shape needs it.
