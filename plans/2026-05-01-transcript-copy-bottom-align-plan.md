# Transcript Copy Bottom Align Plan

## Scope
- Implement only the requested transcript message-level copy side action alignment correction.
- Preserve side placement, one copy cluster per message, inline open buttons, copy behavior, and the intentional absence of transcript retry and footer-level open message actions.

## Assumptions And Unknowns
- The existing `MessageSideActionPanel` remains the correct layout seam because it already owns side placement for both user and assistant message blocks.
- No public API changes are needed.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Align message copy side cluster to the bottom edge of its hosted content block | Implemented | `MessageSideActionPanel.ArrangeOverride` positions visible actions at `contentHeight - actionHeight` instead of `0`. |
| Preserve existing side placement and one-copy-cluster-per-message behavior | Implemented | Horizontal placement logic and view-model host selection are unchanged. |
| Cover assistant/user and existing side-action cases | Implemented | Existing focused side-action tests now assert bottom alignment while keeping copy-only and no retry/open footer assertions. |
| Update durable docs if wording needed correction | Implemented | `docs/reference/control-contract.md` now says message-level copy is side and bottom-aligned. |
| Validate focused controls tests | Passed | Focused side-action layout tests passed: 5/5 initially, then affected rerun passed 7/7 after updating two stale top-alignment assertions. |
| Validate fast non-slow solution tests if feasible | Passed | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed on rerun: Core 10/10, Runtime 99/99, SampleHost 15/15, Controls 154/154. |
| Commit local task branch without pushing | Closed by task-branch handoff | The commit containing this plan is the durable local handoff; no task branch push is part of this scope. |
| Integrate latest `origin/dev` for clean handoff | Passed | Fetched `origin`, merged `origin/dev` into `ai/transcript-copy-bottom-align`, verified `origin/dev` is an ancestor of `HEAD`, and confirmed `git diff --stat origin/dev..HEAD` is limited to the intended bottom-alignment files. |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Record
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction|FullyQualifiedName~TranscriptMessageActionsRenderCopyOnlyBesideMessages|FullyQualifiedName~ShortAssistantResponseShowsCopyActionBottomAlignedToBubble|FullyQualifiedName~AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent|FullyQualifiedName~MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock"` passed: 5 passed, 0 failed.
- First `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` found two stale top-alignment expectations in controls tests and one unrelated Avalonia headless dispatcher ownership failure in `VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces` after the alignment assertions were fixed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~UserPromptSideActionsStayBesideContentEdge|FullyQualifiedName~TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst|FullyQualifiedName~ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction|FullyQualifiedName~TranscriptMessageActionsRenderCopyOnlyBesideMessages|FullyQualifiedName~ShortAssistantResponseShowsCopyActionBottomAlignedToBubble|FullyQualifiedName~AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent|FullyQualifiedName~MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock"` passed: 7 passed, 0 failed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces"` passed: 1 passed, 0 failed.
- Final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 10 passed, Runtime 99 passed, SampleHost 15 passed, Controls 154 passed.
- Post-integration `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~UserPromptSideActionsStayBesideContentEdge|FullyQualifiedName~TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst|FullyQualifiedName~ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction|FullyQualifiedName~TranscriptMessageActionsRenderCopyOnlyBesideMessages|FullyQualifiedName~ShortAssistantResponseShowsCopyActionBottomAlignedToBubble|FullyQualifiedName~AssistantCopyActionStaysBesideBubbleWhenDiagnosticsArePresent|FullyQualifiedName~MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock"` passed: 7 passed, 0 failed.
- Post-integration `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` first failed only in unrelated `LatestAutosaveRestoresIntoFreshSessionFromStorageRoot`; exact rerun passed: 1 passed, 0 failed.
- Post-integration second `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed Core 10/10, Runtime 99/99, Controls 154/154, and failed only in unrelated Avalonia headless disposal for `MainWindowCloseRunsDeterministicControlShutdown`; exact rerun passed: 1 passed, 0 failed.

## Integration Record
- Fetched `origin` in task worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-transcript-copy-bottom-align`.
- Merged latest `origin/dev` into `ai/transcript-copy-bottom-align` with `git merge --no-edit origin/dev`.
- Merge was clean and preserved current `origin/dev` docs/workflow state while keeping the bottom-alignment implementation.
- Ancestry check passed with `git merge-base --is-ancestor origin/dev HEAD`.
- Diff against `origin/dev` is limited to `docs/reference/control-contract.md`, `plans/2026-05-01-transcript-copy-bottom-align-plan.md`, `plans/README.md`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`, and `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`.
