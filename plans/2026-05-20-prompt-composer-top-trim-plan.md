# Prompt Composer Top Trim Plan

## Scope

- Remove 1px of visual headroom at the top of the reusable `OpenCodeControl` prompt composer editor.
- Preserve the previously added 2px bottom inset for descenders and avoid changing public contracts or runtime behavior.

## Investigation

- The composer editor padding is now `3,0,3,2`, so `Padding.Top` is already zero.
- The remaining top pixel comes from the inner `TextPresenter`/placeholder arrangement, not from the outer `TextBox` padding.
- The fix should be local to `TextBox#ComposerTextBox` template children so other text boxes keep their normal metrics.

## Planned Fix

1. Add a composer-only `TranslateTransform` top trim of `-1` to the prompt text presenter and placeholder so layout margins remain non-negative.
2. Update the composer layout test to assert the 1px top trim and retained 2px bottom padding.
3. Run focused composer validation and the fast solution suite, then commit the local task branch for handoff.

## Done Ledger

- [x] Read repo instructions and verified protected root state.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-top-trim` on `ai/prompt-top-trim` from `origin/dev`.
- [x] Identified the top spacing source as inner presenter leading rather than `TextBox` top padding.
- [x] Implemented the top trim/test update.
- [x] Ran validation.
- [x] Committed the local task-branch handoff.

## Validation

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerOneLinePromptDoesNotConsumeTwoRows"`
- failed then passed after replacing negative margin with render transform: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst"`
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- passed: `git diff --check`

## Manual Blocker And Bypass Ledger

- None currently. Manual pixel screenshot validation is not available in this WSL agent session; automated headless layout validation will be used for the scoped layout proof.
