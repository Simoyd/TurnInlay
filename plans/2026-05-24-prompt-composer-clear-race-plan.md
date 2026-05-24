# Prompt Composer Clear Race Plan

Date: 2026-05-24

## Scope

Fix the prompt composer race where pressing Enter submits the intended prompt, but a fast first keystroke for the next prompt lands before the async submit path clears the editor and is then deleted by the late clear.

## Investigation Evidence

- User requested an xhigh investigation before implementation.
- Read-only investigate lane: `session-id-0801`.
- Lane scope: prompt editor input handling, submission/clearing flow, bindings, view models, and tests.
- Synthesis: `OnComposerKeyDown` dispatches `SubmitComposerDraftAsync` asynchronously. The normal prompt path snapshots `_composerTextBox.Text`, awaits runtime submission, then clears the editor. Keystrokes typed after Enter but before the await continuation complete are in the same `TextBox` and are deleted by the late clear. Slash command paths already partially avoid this by clearing before dispatch.

## Plan

1. Inspect the composer submission implementation and existing controls tests in the task worktree.
2. Change successful composer-consuming submission to clear the captured draft synchronously before awaiting runtime dispatch.
3. Guard failure restoration so a failed submit restores the submitted draft only when the user has not started a new draft since the clear.
4. Add a focused delayed-submit regression test proving the first keystroke for the next prompt survives after the submitted prompt completes.
5. Add focused failure tests if the existing fake session supports delayed/failing submit without broad test scaffolding.
6. Run focused controls validation, then the repo fast suite.
7. Commit the task branch after diff and status review.

## Flat Done Ledger

- [x] Loaded repo workflow guidance and Avalonia guidance.
- [x] Read `AGENTS.md` before substantive work.
- [x] Ran read-only xhigh investigation lane and recorded synthesis.
- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-composer-clear-race` on branch `ai/fix-composer-clear-race` from `origin/dev`.
- [x] Inspected task-worktree code and test shape.
- [x] Implemented guarded immediate-clear behavior.
- [x] Added regression coverage.
- [x] Ran focused validation and broader validation attempts.
- [x] Reviewed diff/status and staged local task files for commit.

## Validation Ledger

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerEnterKeepsNextDraftTypedBeforeSubmitCompletes|FullyQualifiedName~ComposerSubmitFailureRestoresDraftOnlyWhenUneditedSinceClear|FullyQualifiedName~ComposerTransactionsPreserveDraftAndAttachmentsOnFailureAndClearOnSuccess|FullyQualifiedName~ComposerEnterSubmitsAndModifiedEnterInsertsNewLine"`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~RawExternalOpenClassificationOnlyTreatsHttpAndHttpsAsUrls|FullyQualifiedName~QuestionRequestedEventAndHostBridgeAreEdgeTriggeredForStablePendingQuestion"` after the first fast-suite attempt reported `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` null-reference failures for those tests.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmitPromptAsyncWithAttachmentsUsesStructuredSubmissionSession|FullyQualifiedName~CompactionSummaryDoesNotRequestRecallWhenRouteSupportIsUnknown"` after the second fast-suite attempt reported the same headless disposal failure shape for those tests.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~PendingQuestionReplacesComposerInputAndKeepsStopAvailable"` after the serialized fast-suite attempt reported the same headless disposal failure shape for that test.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderMenuButtonStaysAdjacentToTitleAndToolbarContentRightAligned"` after the isolated Controls fast-suite attempt reported the same headless disposal failure shape for that test.
- Passed: `git diff --check`.
- Passed: conflict-marker scan for `<<<<<<<`, `=======`, and `>>>>>>>` in source/doc project files.
- Failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` twice; each failure was limited to varying Controls tests failing from `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` null-reference exceptions, and exact reruns passed.
- Failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; the failure was again a varying Controls test failing from `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` and the exact rerun passed.
- Failed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` once after a prior isolated Controls fast-suite pass; the failure was again a varying Controls test failing from `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` and the exact rerun passed.

## Push Closeout Ledger

- Merged fetched `origin/dev` commit `f991d27` into task branch before pushing; merge commit `b93b451` brought the existing zero-control-edge-gaps changes into the task branch.
- Passed after merge: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerEnterKeepsNextDraftTypedBeforeSubmitCompletes|FullyQualifiedName~ComposerSubmitFailureRestoresDraftOnlyWhenUneditedSinceClear|FullyQualifiedName~ComposerTransactionsPreserveDraftAndAttachmentsOnFailureAndClearOnSuccess|FullyQualifiedName~ComposerEnterSubmitsAndModifiedEnterInsertsNewLine"`.
- Passed after merge: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"`.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not planned; automated headless/control tests are the validation path for this input race. No interactive app/UI launch is authorized.
- Runtime sidecar/live artifact proof: not applicable; this is control-level composer state handling and does not add or change runtime routes or sidecar behavior.
- Bypasses/fallbacks: broad fast-suite failures were not bypassed silently; each varying headless-dispose failure was rerun by exact test name and passed, while focused composer coverage passed.
- External mutations/credentials: none required.
