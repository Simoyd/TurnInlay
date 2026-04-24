# Reasoning Trace Order And Thinking Indicator Plan

Date: 2026-04-24

## Goal
Make the transcript read in event order by showing assistant reasoning before assistant output, and make in-progress work visible at the bottom of the chat directly above the composer.

## Scope
- Product control only: `src/OpenCodeAvalonia.Controls`.
- Durable docs for current state and control transcript behavior.
- Focused control tests for ordering and busy indicator visibility.

## Assumptions
- Reasoning remains a normalized message part rendered only when the existing reasoning feature toggle and capability allow it.
- The bottom indicator is presentation state derived from session state and status text; it does not create a new public control API.
- Busy states are `Initializing`, `Running`, `WaitingForTool`, `WaitingForApproval`, and `Cancelling`; `Ready`, `Faulted`, `Disposed`, and `Uninitialized` do not show the thinking strip.

## Work Items

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `OpenCodeControl.axaml` | Move reasoning expander before output text in each message bubble | Control test inspects visual order | None | Reasoning appears above assistant text |
| completed | OpenCode | `OpenCodeControlViewModel.cs`, `OpenCodeControl.axaml` | Add bottom thinking/activity strip above composer, with lightweight animated ellipsis text driven by busy state | Control test checks visibility/text for running vs ready states | None | Running sessions show bottom strip above input |
| completed | OpenCode | `tests/OpenCodeAvalonia.Controls.Tests` | Add focused regression coverage | `dotnet test OpenCodeAvalonia.sln` | None | Tests fail before/after meaningful behavior if regressed |
| completed | OpenCode | `docs/architecture/current-state.md`, `docs/reference/control-contract.md` | Record live control behavior | Doc review | None | Docs describe new transcript ordering and indicator behavior |

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Result
Completed. The control now renders reasoning before assistant output and shows a bottom thinking/activity strip above the composer while the assistant is actively starting, running, using tools, or cancelling. Validation passed with `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`.
