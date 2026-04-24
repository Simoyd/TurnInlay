# 2026-04-23 Composer Controls And Context Size Plan

## Status
Completed

## Goal
Move the provider, model, variant, send, and stop controls into the bottom composer so the main operation controls live with the prompt input, then replace the old footer button area with compact context-size text.

## Assumptions And Unknowns
Assumptions:
- This is a reusable `OpenCodeControl` presentation change, not a sample-host or product-boundary change.
- Provider/model/variant selectors remain the same capability-gated built-ins; only their placement changes.
- Send and stop keep the existing submit/cancel handlers and automation names.
- Context size can initially use the latest normalized message diagnostic with key `tokens.total` because the current runtime already maps upstream token diagnostics into normalized messages.
- The percentage is shown only when a selected model exposes a known context window; otherwise the text stays as a compact absolute token count.

Unknowns:
- The exact upstream provider model field for context window may vary by provider, so parsing should accept common shapes without making the UI depend on any one raw upstream name.
- A future richer session-level context metric may replace the diagnostic-derived value.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: composer-contained selectors/actions and context-size text | verification: controls tests plus build/test | blocker: none | done-when: selectors/actions render in composer and context text updates from session data
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime` | deliverable: optional context-window metadata for percentage display | verification: runtime/control tests | blocker: none | done-when: percentage appears when a model has parseable context-window metadata
- [x] status: done | owner: root implementation agent | file scope: docs and tests | deliverable: current-state/control-contract notes and focused tests | verification: `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: docs and tests match implemented behavior

## Acceptance Criteria
- Provider, model, and variant dropdowns are inside the input/composer box, aligned bottom-left below the text field.
- Send and stop buttons are inside the input/composer box, aligned bottom-right.
- The prior bottom-right button area becomes a context-size text surface such as `4.1K (1%)` when percentage data is available.
- If the percentage denominator is unknown, the control still shows the absolute context size text without misleading placeholder percentages.
- Existing submit, cancel, provider/model selection, and variant selection behavior remains intact.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Implementation Notes
- Moved provider, model, and variant selectors out of the top status toolbar and into the rounded composer input surface.
- Moved stop and send actions into the composer input surface aligned to the right.
- Kept the attachment affordance in the composer control row after the three selectors.
- Added `OpenCodeModelOption.ContextWindowTokens` as optional metadata and parse common upstream/provider shapes such as `context`, `contextWindow`, `contextWindowTokens`, `context_length`, and nested `limit.context`/`limits.context`/`tokens.context`.
- Added composer context-size text based on the latest message diagnostic key `tokens.total`, formatted compactly as `K`/`M` and shown with a percentage only when the selected model has context-window metadata.
- Updated docs to reflect the new composer layout and optional context-window contract metadata.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
