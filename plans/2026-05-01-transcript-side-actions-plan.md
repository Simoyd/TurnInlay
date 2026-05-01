# Transcript Side Actions Plan

## Scope

Move message-level transcript copy actions out of the footer and into one side cluster beside the owning message content. Remove footer-level message `Open` and the follow-up transcript message-level retry affordance while preserving inline link, file, child-session, tool-detail open affordances, and non-transcript retry paths.

## Assumptions And Unknowns

- `ShowMessageActions` remains the feature toggle for message-level copy visibility.
- Existing copy handlers and `MessageInvoked` copy/open behavior remain valid and should not change.
- Programmatic/session retry plus command palette and error-card retry paths remain supported; only the transcript message-level retry affordance is removed.
- This is a private control layout change, not a public host contract change.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree from `origin/dev` | Done | `scripts/agent-start-task-worktree.ps1 -TaskSlug transcript-side-actions`; branch `ai/transcript-side-actions`; clean status verified. |
| Remove footer-level message `Open` action | Done | Removed `MessageFooterRow`; focused test asserts no visible `Open message target`. |
| Place copy in one side cluster beside message content | Done | `MessageSideActionPanel` hosts the selected block content plus adjacent copy cluster. |
| Remove transcript message-level retry | Done | Follow-up removed the `Retry message` side-cluster button; focused tests assert retry-capable user rows show copy but no visible transcript retry button. |
| Avoid duplicate copy clusters for multi-text assistant messages | Done | Host selection marks one prioritized block per message; focused multi-text assistant test asserts one copy cluster on the last text block. |
| Preserve inline open buttons | Done | Markdown link, file, child-session, and tool-detail open controls remain inline; focused test covers markdown link and file open. |
| Preserve `ShowMessageActions` toggle | Done | Side host is selected only after actions are filtered through existing render options; no new toggle or public API added. |
| Add/update focused control tests | Done | Updated side-placement tests and added footer-open removal, multi-text assistant, and original-prompt placement coverage. |
| Run targeted controls tests | Done | Focused `dotnet test` filter passed after one host-priority fix. |
| Run fast suite or record limitation | Done | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed. |
| Commit locally on task branch | Done | Implementation was committed locally at `eb004469f8a9` using `scripts/agent-commit-task.ps1 -All`; later plan/status commits may advance the task branch HEAD. |

## Implementation Notes

- Prefer a single private block-level host marker on the rendered transcript block selected to carry message actions.
- The side cluster should reuse existing `OnCopyMessageClick`; transcript retry is intentionally not rendered.
- Inline `OnOpenExternalClick` buttons for markdown links, file parts, and tool detail targets must remain intact.
- Implemented with one private `MessageSideActionPanel`, one `HostsMessageActionCluster` block marker, and prioritized host selection that prefers text/original-prompt bubbles before non-bubble fallbacks.
- Follow-up host selection now requires copy availability so retry-only messages do not create an empty side action host.
- Removed footer-level message action markup and the obsolete footer alignment helper.
- Updated `docs/reference/control-contract.md` because its current transcript rendering rules described footer-owned message actions.

## Validation Evidence

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~UserPromptSideActionsStayBesideContentEdge|FullyQualifiedName~TranscriptMessageActionsRenderCopyFirstRetrySecondBesideMessages|FullyQualifiedName~ShortAssistantResponseShowsCopyActionAlignedToBubble|FullyQualifiedName~AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent|FullyQualifiedName~MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock|FullyQualifiedName~ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction|FullyQualifiedName~FooterOpenMessageTargetIsRemovedButInlineLinkAndFileOpenRemain|FullyQualifiedName~TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst"` initially failed 2 tests because compaction markers were selected as the action host after assistant text.
- Same focused command passed after changing host priority to prefer text/original-prompt blocks first: 8 passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 10, Runtime 95, SampleHost 15, Controls 153. Nuance: restore emitted existing `NU1900` vulnerability-data warnings for `https://www.myget.org/F/discord-net/api/v3/index.json`, but tests completed successfully.
- Follow-up retry-removal focused command passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptRetryMessageButtonIsNotRenderedWhenRetryIsAvailable|FullyQualifiedName~TranscriptMessageActionsRenderCopyOnlyBesideMessages|FullyQualifiedName~UserPromptSideActionsStayBesideContentEdge|FullyQualifiedName~ShortAssistantResponseShowsCopyActionAlignedToBubble|FullyQualifiedName~AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent|FullyQualifiedName~MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock|FullyQualifiedName~ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction|FullyQualifiedName~FooterOpenMessageTargetIsRemovedButInlineLinkAndFileOpenRemain|FullyQualifiedName~CommandPaletteRetryRowIsDisabledWithoutRetryableTurn"`, 9 passed, 0 failed.
- Follow-up retry-removal fast suite passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, Core 10, Runtime 95, SampleHost 15, Controls 153. Nuance: restore emitted existing `NU1900` vulnerability-data warnings for `https://www.myget.org/F/discord-net/api/v3/index.json`, but tests completed successfully.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
