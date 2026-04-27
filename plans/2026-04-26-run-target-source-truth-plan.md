# Run Target Source Truth Plan

Date: 2026-04-26

## Status
- Completed.

## Problem
- Startup correctly displays `openai/gpt-5.5/low`, but opening the compact run-target picker and clicking away can change the display to another model such as `openai/gpt-5-codex` with no variant.
- Prompt submission can then fail because incidental picker selection churn can clear the `low` variant or move runtime prompt state away from the displayed startup target.
- Reopening the picker and manually choosing provider, model, and variant can make prompts work while the summary still diverges, proving the display state and prompt state are not sharing one committed source of truth.

## Root Causes
- The compact picker had three committed-state authorities: session capabilities, view-model selected fields, and ComboBox `SelectedItem` assignments.
- Provider selection used `SelectModelProvider`, which mutated view-model selected provider/model state before the runtime accepted a new target.
- Selection handlers dispatched runtime changes for incidental ComboBox selection churn instead of only explicit non-null changes that differ from the committed session-derived state.
- Variant selection treated null selection churn as an explicit clear and called `SetVariantAsync(null)`.
- Runtime kept model and variant in separate private fields, allowing `CurrentModel`, `CurrentVariant`, and prompt payload variant to diverge.

## Plan
- Treat session capabilities as the committed source for control display; view-model selected provider/model/variant are projections of capabilities.
- Make picker `SelectedItem` values one-way bindings from the view-model projection.
- Remove speculative provider/model mutation from picker event handlers; provider changes compute a target model and let the session change event update display.
- Ignore null and no-op picker selection changes; reserve variant clearing for an explicit future UI action rather than incidental selection churn.
- Collapse runtime preferred run target to `OpenCodeModelSelection` as the single model+variant record used by capabilities, prompt submission, command dispatch, snapshots, and runtime actions.

## Acceptance Criteria
- Opening and closing the run-target flyout does not call `SetModelAsync` or `SetVariantAsync`.
- The run-target summary remains `OpenAI/GPT-5.5/low` after a no-op flyout open/close.
- Provider/model/variant pickers show the committed session target when opened.
- Selecting a compatible model preserves `low` until the session acknowledges the change.
- Runtime `SetVariantAsync("low")` aligns `Capabilities.CurrentModel.Variant`, `Capabilities.CurrentVariant`, and the prompt payload.
- If a configured preferred model is not available from OpenCode, runtime normalizes to the available default before display or prompt submission.

## Validation
- Passed targeted control tests for no-op flyout behavior and picker committed-state display.
- Passed targeted runtime tests for variant alignment and invalid preferred model fallback.
- Passed `dotnet build OpenCodeAvalonia.sln`.
- Passed `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
