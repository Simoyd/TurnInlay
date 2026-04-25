# Composer Suggestions Above Input Plan

## Goal
Move the composer suggestion surface for `/`, `@`, and `!` affordances above the draft text box while keeping it inside the darker composer input area.

## Scope
- Adjust only the reusable control's composer layout.
- Keep the existing suggestion styling, selection behavior, keyboard behavior, and runtime command/mention seams unchanged.
- Add a headless layout regression check for suggestion placement.

## Assumptions And Unknowns
- The screenshot request refers to the existing `ComposerSuggestionCard` inside `OpenCodeControl`.
- The desired darker area is the existing inner composer input surface, not the outer footer/help-text area.

## Checklist
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` | deliverable: suggestion card renders above the text box inside the inner composer surface | verification: controls test | blocker: none | done-when: suggestions appear above the draft input instead of below it
- [x] status: done | owner: implementation agent | file scope: `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: layout assertion covering suggestion card position relative to composer text box | verification: targeted test/full test | blocker: none | done-when: regression fails if suggestions move below the text box again
- [x] status: done | owner: implementation agent | file scope: docs/plans | deliverable: current UI truth recorded | verification: doc review | blocker: none | done-when: docs mention the above-input composer suggestion placement
- [x] status: done | owner: implementation agent | file scope: solution | deliverable: validation and local commit | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: task branch contains a local commit

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Validation
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `6`, Runtime `37`, Controls `78`, SampleHost `6`.
