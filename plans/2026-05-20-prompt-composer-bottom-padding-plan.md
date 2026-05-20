# Prompt Composer Bottom Padding Plan

## Scope

- Add 2px of bottom inset to the reusable `OpenCodeControl` prompt composer editor so descenders sit above the bottom border.
- Keep the composer compact and avoid changing public control contracts, runtime behavior, or sample-host policy.

## Investigation

- The prompt editor is `TextBox#ComposerTextBox` in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- Its compact editor inset is controlled by `OpenCodeControlComposerTextBoxPadding` in `OpenCodeControl.Resources.axaml`, currently `3,0`.
- `OpenCodeControlTests.Composer.ComposerOneLinePromptDoesNotConsumeTwoRows` locks the zero-vertical-padding behavior and must be updated to cover the intended bottom inset without relaxing compact layout proof.

## Planned Fix

1. Change `OpenCodeControlComposerTextBoxPadding` from symmetric two-value `3,0` to explicit `3,0,3,2`.
2. Update the composer layout test to expect no top padding and a 2px bottom inset while keeping one-line bounds inside the compact target.
3. Run focused control tests for the composer behavior, then inspect the diff and commit the task branch.

## Done Ledger

- [x] Loaded repo workflow and Avalonia guidance.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-padding` on `ai/prompt-padding` from `origin/dev`.
- [x] Identified the composer padding resource and affected compact-layout test.
- [x] Implemented the padding/test update.
- [x] Ran focused validation.
- [x] Committed the local task-branch handoff.

## Validation

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerOneLinePromptDoesNotConsumeTwoRows"`
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- passed: `git diff --check`

## Manual Blocker And Bypass Ledger

- None currently. Manual pixel screenshot validation is not available in this WSL agent session; automated headless layout validation will be used for this scoped fix.
