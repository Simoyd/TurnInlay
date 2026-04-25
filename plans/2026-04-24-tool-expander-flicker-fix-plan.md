# 2026-04-24 Tool Expander Flicker Fix Plan

## Status
Completed

## Problem
Clicking transcript tool/task detail expanders can flicker open and immediately closed. The visible behavior looks like the transcript scrolls away, virtualization unloads the row, and the expander returns collapsed when the row is realized again.

## Investigation Findings
- Transcript tool details currently render inside a virtualized `ListBox` item template.
- Tool detail expanders bind `IsExpanded` one-way to `IsExpandedByDefault`.
- `IsExpandedByDefault` is derived only from tool status, not from operator interaction.
- When layout changes while transcript bottom-lock is active, the control may auto-follow to the bottom.
- If that scroll causes virtualization to recycle the clicked row, the newly realized expander reuses the default-only binding and loses the operator's expanded state.

## Assumptions And Unknowns
Assumptions:
- The user's "tool calls and tasks" dropdowns are the transcript tool detail expanders and similar transcript detail affordances, not the provider/model combo boxes.
- Preserving operator expansion state is product behavior, not sample-host behavior.
- A user click on a transcript detail expander means the operator is inspecting transcript content and should pause bottom-follow until they return to the bottom through normal scroll input.

Unknowns:
- Whether Avalonia emits identical pointer/key event sequences for every platform-specific expander header template.
- Whether a future custom transcript template will replace the built-in expander with another detail control.

## Implementation Plan
- Replace default-only tool expansion binding with a mutable expansion state on each tool detail view item.
- Preserve expansion state across transcript refreshes by matching stable tool identity within a reused message view item.
- Mark pointer or keyboard interaction on transcript detail expanders as user inspection and pause bottom-follow before layout correction can scroll the item away.
- Add focused headless control coverage proving user-expanded tool details remain expanded after a transcript refresh.
- Update durable docs to record the refined transcript rendering behavior.

## Acceptance Criteria
- Completed/error tool details still start collapsed when first rendered.
- Pending/running tool details still start expanded when first rendered.
- If the operator manually expands a tool detail, that state survives visual recycle and transcript refreshes for the same message/tool identity.
- Expander interaction does not immediately trigger bottom-follow that scrolls the clicked details away.
- `dotnet build OpenCodeAvalonia.sln` passes.
- `dotnet test OpenCodeAvalonia.sln` passes.

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: locate expander/default-state failure mode | verification: code inspection | blocker: none | done-when: cause is documented in this plan
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: persistent tool detail expansion state plus detail-interaction follow pause | verification: controls tests | blocker: none | done-when: expansion no longer resets on refresh/recycle
- [x] status: done | owner: root implementation agent | file scope: `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: regression coverage for expansion state persistence | verification: targeted test and full test run | blocker: none | done-when: test fails on old behavior and passes with fix
- [x] status: done | owner: root implementation agent | file scope: docs/current plan | deliverable: durable repo truth update | verification: doc review | blocker: none | done-when: current state/control contract/repo map mention the fix

## Implementation Notes
- Tool detail expanders now bind two-way to mutable `IsExpanded` state on `OpenCodeToolDetailViewItem` instead of one-way to the default expansion value.
- Reused message view items preserve expansion state across refreshed render state by matching stable tool identity, preferring tool call id and falling back to tool/title/input identity.
- Pointer and keyboard interaction with a transcript tool detail expander pauses bottom-follow so layout growth does not immediately scroll the clicked detail out of view.
- Completed/error tool details still initially render collapsed, while pending/running tool details still initially render expanded.

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter ToolDetailExpansionSurvivesTranscriptRefresh` passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "ToolDetailExpansionSurvivesTranscriptRefresh|ToolOnlyAssistantMessageUsesToolTranscriptPresentation|MixedTranscriptRenderingSupportsTextReasoningToolsFilesMarkdownAndDiagnostics"` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
- `dotnet build OpenCodeAvalonia.sln` passed after a sequential rerun with `0` warnings and `0` errors.
- Earlier parallel build/test attempts are not the authority for this pass: one emitted a transient SkiaSharp PDB copy warning from output-file contention, and one hit an unrelated Avalonia headless dispose NRE in `AssigningSessionWhileOwnedBlackBoxSessionIsActiveFailsUntilResetAsyncCalled`; subsequent sequential `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` both passed.

## Residual Risk
- Headless tests prove state persistence and the code path that pauses follow on detail interaction, but the exact fast visual flicker depends on platform layout timing and should still receive a manual sample-host smoke after the fix lands.
