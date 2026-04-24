# 2026-04-23 Compact Active Tool Chips Plan

## Status
Completed

## Goal
Restore top-bar tool activity as small active-only chips, cap chip text to a few words, hide chips once tools are complete, and update role label colors so user is blue and assistant is green.

## Scope
- Keep `ToolActivityItems` in the control toolbar but render only active tool states (`Pending`, `Running`).
- Render active chips on their own wrapping toolbar line so provider/model controls cannot clip them out of view.
- Do not render tool summaries or paths in the toolbar.
- Preserve full tool detail in transcript/run detail surfaces.
- Change role label colors only, not message ownership semantics.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `OpenCodeControlViewModel` | deliverable: compact active tool chip projection | verification: control tests | blocker: none | done-when: completed/error tool activity disappears from toolbar projection
- [x] status: done | owner: root implementation agent | file scope: `OpenCodeControl.axaml` | deliverable: compact chip template | verification: visual/build tests | blocker: none | done-when: chips contain only short tool/status text
- [x] status: done | owner: root implementation agent | file scope: `OpenCodeControl.axaml.cs` | deliverable: user blue and assistant green role labels | verification: build/tests | blocker: none | done-when: converter returns requested palette
- [x] status: done | owner: root implementation agent | file scope: docs/tests | deliverable: docs and regression coverage | verification: `dotnet build` and `dotnet test` | blocker: none | done-when: behavior is durable

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- Targeted tool chip tests passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Follow-Up Diagnosis
- A follow-up visual diagnosis found that the active-chip data path worked, but the initial toolbar layout placed chips inside a horizontal `StackPanel` beside the status pill. With model controls visible on the right, the chip area could be clipped or pushed out of view.
- The fix keeps the same active-only chip projection, but moves chips to a dedicated wrapping toolbar row and adds regression coverage for constrained toolbar width plus runtime `message.part.updated` tool refreshes.
