# Transcript Scroll Top Inset Plan

## Scope

- Add a small top inset before the first top-level transcript message.
- Keep the inset inside `TranscriptScrollViewer` content so it scrolls away when the operator scrolls down.
- Preserve the zero outer chrome/composer gaps from the prior fix.
- Preserve public control contracts, runtime behavior, and sample-host ownership boundaries.

## Investigation

- `OpenCodeControl.axaml` now uses `ChromeRoot` rows `Auto,*,Auto` with `OpenCodeControlChromeRowSpacing` at `0`, which correctly removes the non-scrolling outer gap.
- The top-level transcript content is the named `ItemsRepeater` `TranscriptItems` directly inside `TranscriptScrollViewer`; nested transcript detail regions use their own `ItemsControl`/template paths.
- The correct fix is a scroll-content padding host around only the top-level `TranscriptItems`, not margin on `TranscriptScrollViewer`, `ChromeRoot`, or the composer row.
- The existing transcript anchor/follow code locates message groups through `_transcriptItems.GetVisualDescendants()`, so wrapping the repeater does not change the anchor target set.

## Planned Fix

1. Add a resource-backed top-only transcript start padding value.
2. Wrap the top-level `TranscriptItems` in a named padding host inside `TranscriptScrollViewer`.
3. Add/update headless layout assertions that prove the first message starts after the scroll-viewer top while the scroll-viewer still touches the toolbar row with zero chrome spacing.
4. Run focused layout validation, fast tests, and relevant control risk validation.

## Done Ledger

- [x] Loaded repo workflow, Avalonia guidance, and Avalonia expert rules.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-top-inset` on `ai/transcript-top-inset` from `origin/dev`.
- [x] Investigated transcript/chrome layout and scroll anchoring impact.
- [x] Implemented layout/resource/test updates.
- [x] Ran focused and required validation.
- [x] Commit the local task-branch handoff.

## Validation

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.TranscriptStartPaddingLivesInsideScrollContentOnly|FullyQualifiedName~OpenCodeControlTests.HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows|FullyQualifiedName~OpenCodeControlTests.HeaderContentDisplaysAboveToolbarWithoutOuterTranscriptGaps"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`.
- passed: `git diff --check && git diff --name-only --diff-filter=U`.

## Manual Blocker And Bypass Ledger

- Manual screenshot/UI smoke validation is not available in this WSL agent session and is not claimed. Automated headless layout tests will be used for this scoped fix.
