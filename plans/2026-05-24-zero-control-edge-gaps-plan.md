# Zero Control Edge Gaps Plan

## Scope

- Remove the visible top and bottom gaps around `OpenCodeControl` chrome in the tight Zellij sample pane presentation.
- Collapse the empty pre-composer surface completely when no error, autocomplete suggestions, command hints, attachments, approvals, questions, or other composer cards are visible.
- Preserve public control contracts, runtime behavior, and host-owned sample shell boundaries.

## Investigation

- Read-only xhigh subagent `session-id-0802` identified `OpenCodeControl.axaml` chrome rows and the separate hidden `ErrorCard` row as likely gap sources.
- `ChromeRoot` used four rows with `RowSpacing` from `OpenCodeControlChromeRowSpacing`, so the hidden error row could still create a separator strip before the composer.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs` overrode `OpenCodeControlChromePadding` to `1`, leaving a deliberate but now unwanted edge inset in the dense pane view.

## Planned Fix

1. Reduce `ChromeRoot` to header, transcript, and composer rows with zero chrome row spacing.
2. Move `ErrorCard` inside `ComposerRoot` so it appears only when visible and cannot reserve a hidden row between transcript and composer.
3. Set the default chrome row spacing resource to zero and set the Zellij sample pane chrome padding override to exactly zero.
4. Update layout tests to lock the zero-gap structure and sample resource override.

## Done Ledger

- [x] Loaded repo workflow, Avalonia guidance, and Avalonia expert rules.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zero-composer-gaps` on `ai/zero-composer-gaps` from `origin/dev`.
- [x] Ran read-only xhigh subagent investigation and recorded the source rows/resources.
- [x] Implemented layout/resource/test updates.
- [x] Ran focused validation.
- [x] Committed the local task-branch handoff.

## Validation

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.ComposerCollapsesEmptyPrePromptSurfaceAbovePrompt|FullyQualifiedName~OpenCodeControlTests.ComposerVisibleSuggestionsOccupyPrePromptSpaceAbovePrompt|FullyQualifiedName~OpenCodeControlTests.ComposerUsesSingleInputSurfaceWithoutVisibleHelperText|FullyQualifiedName~OpenCodeControlTests.HeaderContentDisplaysAboveToolbarWithoutOuterTranscriptGaps|FullyQualifiedName~OpenCodeControlTests.HeaderCompactsDefaultRowsAndKeepsDetailInSessionMenu|FullyQualifiedName~OpenCodeControlTests.VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces"` (5 matching tests; the stale `HeaderCompactsDefaultRowsAndKeepsDetailInSessionMenu` filter term matched no test).
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows"`.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests.MainWindowComposesHostOwnedTabsAndStartsSeededPanesWithFakeLifecycle"`.
- failed then passed on rerun: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed two controls tests with `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` null-reference failures.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests.SubmittingPromptStatusDoesNotAttachToOldPromptWhenStateArrivesAfterIdleTranscript|FullyQualifiedName~OpenCodeControlTests.TranscriptMessageActionsRenderCopyOnlyBesideMessages"`.
- passed: second `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`.
- passed: `git diff --check && git diff --name-only --diff-filter=U`.

## Manual Blocker And Bypass Ledger

- Manual screenshot/UI smoke validation is not available in this WSL agent session and is not claimed. Automated headless layout tests will be used for this scoped fix.
