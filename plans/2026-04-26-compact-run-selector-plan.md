# Compact Run Selector Plan

## Goal
- Replace the composer's separate provider, model, and variant controls with one compact run-target trigger that opens a small picker upward into the control area.
- Make the primary-agent selector visually match the same low-chrome text-trigger treatment.
- Preserve existing normalized runtime delegation through `SetAgentAsync`, `SetModelAsync`, and `SetVariantAsync`.

## Investigation Intake
- Selector best-practice review recommends composer-adjacent compact triggers, upward popups near the input, grouped searchable/palette-like pickers for larger sets, keyboard-safe selection, and transactional selection failures that leave previous state visible.
- ADE comparison review found Cursor, Copilot-style chat, Windsurf/Cascade, Cline/Roo, Aider, Claude Code, Gemini-style terminal agents, and OpenCode lean toward compact composer state plus richer command-palette or slash-command paths rather than four persistent dropdowns.
- Upstream OpenCode source review found provider/model identity flows through stable `providerID/modelID`, model display labels and provider labels come from provider/model APIs, primary agents are upstream agent options, and variants are raw model-variant keys with defaulting resolved by runtime/app context. OpenCodeAvalonia should not copy upstream Solid/Kobalte dialog code or TUI command routes.

## Parity Intake
- Upstream route/event/source of truth: provider/model/agent data from upstream provider and app agent APIs, with prompt messages preserving `agent` and `model: { providerID, modelID, variant }` facts.
- Normalized OpenCodeAvalonia contract: `OpenCodeSessionCapabilities.AvailableModels`, `CurrentModel`, `AvailableVariants`, `CurrentVariant`, `AvailableAgents`, `CurrentAgent`, and the existing `SetModelAsync`, `SetVariantAsync`, `SetAgentAsync` methods.
- Capability/toggle gate: keep `ShowModelPicker`, `ShowVariantPicker`, and `ShowAgentPicker` behavior, now projected through compact triggers.
- App/TUI code not copied: upstream model/agent/variant dialogs, browser-local selection persistence, provider tooltip heuristics, and TUI command names remain references only.
- Tests: update control proof tests to assert one visible run-target trigger, retained hidden picker controls in the flyout, matching low-chrome agent control, provider filtering, and layout containment.

## Assumptions
- This slice should stay UI-only and not change public host-facing contracts.
- A full fuzzy-search model palette is future polish; the smallest correct implementation is one compact trigger with the existing provider/model/variant controls grouped inside an upward flyout.
- Provider/model/variant selection must remain capability-gated and feature-toggle-gated.

## Implementation Checklist
- Status: implemented
- Owner: current thread in `ai/compact-selector`
- File scope: `OpenCodeControl.axaml`, `OpenCodeControl.axaml.cs`, `OpenCodeControlViewModel.cs`, control tests, current-state/control-contract docs if behavior wording changes
- Deliverable: compact `OpenAI/GPT.../variant` run-target trigger plus matching compact agent trigger
- Verification: `dotnet build OpenCodeAvalonia.sln`; targeted selector/control tests for rich surfaces, layout, composer ordering, agent placement, and provider filtering; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Blocker: none
- Done-when: implementation, docs, validation, and local task-branch commit are complete
