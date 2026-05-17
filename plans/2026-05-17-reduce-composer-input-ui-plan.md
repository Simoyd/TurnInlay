# Reduce Composer Input UI Plan

Date: 2026-05-17

## Scope

- Implement the first-pass `OpenCodeControl` composer UI reduction under `src/OpenCodeAvalonia.Controls`.
- Remove the outer composer bubble/double-margin wrapper while preserving the inner rounded input surface as the single composer bubble.
- Move/keep the helper/context row outside the inner input surface below the action row, aligned to the input/action-row width.
- Remove the unused host footer slot by deleting `FooterContent` and `FooterPresenter` from product API, XAML, docs, and tests.
- Do not change runtime/session/provider behavior, Zellij sample polish, prompt submission behavior, attachments, command palette behavior, approval/question/share/decision cards, suggestions, model/run selectors, context-size binding, composer text-box height, or inner input padding.

## Source Plan Input

- Read-only coordinator plan source: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-reduce-input-ui/plans/2026-05-17-reduce-composer-input-ui-plan.md`.
- Coordinator plan recorded one xhigh read-only layout review and two xhigh read-only footer-slot investigations.
- Coordinator synthesis: remove only the outer composer bubble, preserve the inner rounded input surface, keep optional cards/attachment chips, align the helper/context row below the action row, and remove rather than relocate the unused footer host slot.

## Implementation Summary

- Replaced the outer composer `Border` with `ComposerRoot`, a non-bubble `StackPanel` in `OpenCodeControl.axaml`.
- Kept the existing inner rounded `ComposerInputSurface` with the existing `OpenCodeControlComposerInnerPadding`, text-box `MinHeight`, `MaxHeight`, and `OpenCodeControlComposerTextBoxPadding` unchanged.
- Added internal names `ComposerRoot`, `ComposerInputSurface`, `ComposerActionRow`, and `ComposerHelperRow` for headless layout proof without adding public API.
- Kept `ContextSizeTextBlock` name and binding intact in `ComposerHelperRow`, below the input surface/action row and outside the input surface.
- Removed `FooterContentProperty`, `FooterContent`, `_footerContent`, `_footerPresenter`, `FooterPresenter` XAML, and footer reapplication logic.
- Remaining `OpenCodeControlMessageFooterContentLaneMargin` resource wording is transcript/message footer terminology and is unrelated to the removed host `FooterContent` composer slot.
- Updated `docs/reference/control-contract.md` and `docs/architecture/current-state.md` for the public API/input and current composer truth changes.
- Added layout/API tests proving the single input surface, helper-row placement/alignment, preserved context text, and removed footer slot.

## Validation Evidence

- passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ComposerUsesSingleInputSurfaceWithHelperBelowActionRow|FullyQualifiedName~FooterContentSlotIsNotPublicControlApi|FullyQualifiedName~ContextFooterIncludesPendingStagedContextEstimate|FullyQualifiedName~ComposerToolbarPlacesAttachLeftAndRunTargetBeforeStop|FullyQualifiedName~ComposerShowsAgentSelectorBeforeRunTargetSelector"` after a test compile fix; final result `Passed: 5, Failed: 0` in `OpenCodeAvalonia.Controls.Tests`.
- failed then passed on exact rerun: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` hit `StaleApprovalCompletionAfterResetRebindDoesNotTargetNewSession` with `NullReferenceException` in `Avalonia.Headless.HeadlessUnitTestSession.Dispose()`; exact rerun `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~StaleApprovalCompletionAfterResetRebindDoesNotTargetNewSession"` passed `Passed: 1, Failed: 0`.
- passed: rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; final result `Passed: 15` Core, `216` Runtime, `172` Controls, `20` DebugHost, `27` ZellijSampleHost, all `Failed: 0`.
- failed then passed on exact rerun: first `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` hit `MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock` with `NullReferenceException` in `Avalonia.Headless.HeadlessUnitTestSession.Dispose()`; exact rerun `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~MultiTextAssistantMessageUsesOneSideCopyClusterOnLastTextBlock"` passed `Passed: 1, Failed: 0`.
- passed: rerun `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`; final result `Passed: 7, Failed: 0` in `OpenCodeAvalonia.Controls.Tests`.

## Flat Done Ledger

- Done: Read `AGENTS.md` in full and loaded `worktree-flow` and `avalonia` before substantive work.
- Done: Created exclusive implementation worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-reduce-input-ui-impl` on branch `ai/reduce-input-ui-impl` from fetched `origin/dev`.
- Done: Read the coordinator planning-only worktree plan as input without editing that worktree.
- Done: Inspected the requested control XAML, code-behind, resources/styles, docs, and tests in the implementation worktree before editing.
- Done: Removed the outer composer bubble/double-margin wrapper while preserving the inner input surface sizing/padding.
- Done: Kept the helper/context row below the action row, outside the input surface, aligned with the input/action width, and preserved `ContextSizeTextBlock`.
- Done: Removed the unused public footer slot and named presenter from product code, XAML, docs, and API tests.
- Done: Added headless layout/API proof for the single composer surface and footer-slot removal.
- Done: Updated current contract/current-state docs for the public API/input and composer surface changes.
- Done: Ran focused, fast, and risk-targeted validation with exact failed-test reruns for transient headless disposal failures.
- Done: Created local implementation handoff commit `04a9cfa1e9e7d49c96f9c7484e90292674a03992` on branch `ai/reduce-input-ui-impl`.
- Done: Follow-up plan-only review fix removed stale pre-commit handoff wording and recorded that remaining message-footer resource wording is unrelated to the removed host footer slot.

## Manual Blocker And Bypass Ledger

- Blocker: none.
- Bypass: none.
- Manual validation: not run; screenshot/user visual review remains useful but was not a required completion gate for this implementation task.
- Out of scope: Zellij sample polish, runtime/session/provider behavior changes, composer text-box height changes, inner input padding changes, fake shims/placeholders/temporary APIs, push/merge/rebase/reset/cleanup.

## Completion/Handoff State

- Implementation and validation evidence were committed locally on `ai/reduce-input-ui-impl` in commit `04a9cfa1e9e7d49c96f9c7484e90292674a03992`.
- This plan-only follow-up records the reviewed handoff correction; after this follow-up commit, the branch tip is the durable local handoff for coordinator review.
