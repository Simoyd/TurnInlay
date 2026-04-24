# 2026-04-23 Control Release UI Refresh Plan

## Status
Completed

## Goal
Replace the prototype-looking `OpenCodeControl` UI with a professional, release-worthy dark-mode chat/control surface while keeping the reusable control as the product boundary and leaving the sample host untouched.

## Scope
- Redesign `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` around a dark, not-black, modern chat layout.
- Keep existing public properties, events, lifecycle rules, automation names, and named controls stable unless a code-backed reason requires a change.
- Preserve transcript virtualization and existing rich surfaces: markdown, code blocks, reasoning, compaction, diagnostics, file/open actions, approvals, questions, model/provider/variant selection, cancellation, and prompt attachments.
- Improve input completeness inside the control with an explicit attach-file action in addition to paste files/images.
- Update durable docs and tests for any behavior or contract additions.

## Non-Goals
- Do not redesign `samples/OpenCodeAvalonia.SampleHost` or make the host shell the visual authority.
- Do not add embedded editors, browsers, or file viewers.
- Do not introduce a host tool override/control seam.
- Do not replace the `UserControl` with a templated custom control in this pass.

## Design Direction
- Background: layered charcoal/slate surfaces instead of pure black.
- Transcript: chat-native message alignment, with user prompts as compact right-aligned bubbles and assistant output as readable left-aligned content cards.
- Status: compact toolbar with state chip, connected provider/model/variant selectors, and active tool chips.
- Composer: rounded command panel with multiline input, attachment chips, attach action, send/stop actions, and a clear Enter/newline hint.
- Interaction cards: approvals/questions/errors styled as professional inline callouts rather than large prototype blocks.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: control XAML/view-model/code-behind | deliverable: audit current names, bindings, and interaction hooks | verification: code inspection | blocker: none | done-when: redesign preserves required integration points
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` | deliverable: release-quality dark UI layout/resources/styles | verification: build and existing control tests | blocker: none | done-when: prototype full-width-card look is removed
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` | deliverable: attach-file command, drag/drop attachment support, and UI converters/helpers | verification: control tests/build | blocker: none | done-when: users can attach via button as well as paste
- [x] status: done | owner: root implementation agent | file scope: tests/docs | deliverable: coverage and durable docs for refreshed control and input behavior | verification: `dotnet build` and `dotnet test` | blocker: none | done-when: docs match live control behavior

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Residual Risks To Check
- Avalonia styling can vary by host theme; control-scoped resources and styles should minimize dependence on host-level Fluent defaults.
- Visual quality still needs a manual sample-host smoke pass because headless tests validate structure and behavior, not final aesthetics.
