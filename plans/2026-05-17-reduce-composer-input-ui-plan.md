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

## Validation Stability Closeout

- Investigation lane 1 summary: rotating `Speed!=Slow` failures appeared only under full solution execution while exact focused reruns passed, indicating shared process/global test state rather than one deterministic product failure.
- Investigation lane 2 summary: Avalonia headless failures clustered around `Avalonia.Headless.HeadlessUnitTestSession.Dispose()`, `Dispatcher.PushFrame`, and cross-thread ownership exceptions, which are consistent with parallel headless dispatcher/session use.
- Investigation lane 3 summary: runtime shared-sidecar/autosave failures also rotated under full suite execution and passed in exact reruns, pointing at shared runtime/global session state under assembly-level parallelism.
- Structured planning lane summary: implement assembly-level xUnit serialization first for Runtime, Controls, DebugHost, and ZellijSampleHost tests; only pursue runtime lifetime or headless close helper hardening if serialization leaves deterministic matching failures.
- Implemented slice: Slice 1 added `[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]` to the four affected test assemblies.
- Deferred slice: Slice 2 runtime refresh lifetime hardening remains unimplemented unless serialized validation shows deterministic runtime refresh/lifetime failures.
- Deferred slice: Slice 3 Avalonia headless close helper hardening remains unimplemented unless serialized validation shows deterministic headless close/dispose failures.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 216, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 172, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 20, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 34, Failed: 0`.
- failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.DecisionReviewRecordsAlwaysAllowRejectAndHostBridgeApprovalOutcomes` failed with `NullReferenceException` in `Avalonia.Headless.HeadlessUnitTestSession.Dispose()`, and `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly` failed with expected `msg-compact-1`, `msg-compact-2` but actual `msg-compact-1`.
- passed on exact rerun: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly"`; final result `Passed: 1, Failed: 0`.
- passed on exact rerun: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.DecisionReviewRecordsAlwaysAllowRejectAndHostBridgeApprovalOutcomes"`; final result `Passed: 1, Failed: 0`.
- Blocker: Slice 1 serialized tests inside each affected assembly, but `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` still executes test assemblies concurrently enough to expose rotating cross-assembly shared-state failures; exact reruns passed, so Slice 2 runtime lifetime hardening and Slice 3 headless close-helper changes were not justified by deterministic evidence.
- Closeout state: push, protected-root sync, and cleanup remain blocked until required full-solution fast validation is green.
- Integrated latest `origin/dev` at `df79d0c3ee7b2f591082f3535a7a4db5f1fe086c` into the task branch before the cross-assembly lock continuation.
- Implemented cross-assembly lock: added a linked `tests/OpenCodeAvalonia.Testing/GlobalTestHostLock.cs` module initializer that holds a named cross-process mutex for the testhost lifetime, and linked it into Runtime.Tests, Controls.Tests, DebugHost.Tests, and ZellijSampleHost.Tests.
- Kept Slice 1 assembly-level xUnit serialization in place because the cross-process lock coordinates testhost processes, while xUnit serialization still prevents in-assembly parallel test execution.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments"`; exact pre-lock recurring runtime failure rerun passed before full-suite validation continuation.
- failed then passed: first post-lock `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"` hit `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly` with expected `msg-compact-1`, `msg-compact-2` but actual `msg-compact-1`; exact rerun passed, and the full Runtime fast suite passed on one rerun with `Passed: 216, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 172, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 20, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 34, Failed: 0`.
- passed: first post-lock full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; final result `Passed: 15` Core, `216` Runtime, `172` Controls, `20` DebugHost, `34` ZellijSampleHost, all `Failed: 0`.
- failed: required repeat post-lock full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` hit `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments` timeout in `WaitUntilAsync`; exact rerun passed with `Passed: 1, Failed: 0`.
- Blocker: cross-assembly testhost locking removed the Avalonia/testhost concurrency failures and produced one clean full fast-suite pass, but a rotating Runtime test-order/timing failure still appears under full solution execution and passes when rerun exactly. No deterministic runtime product failure was established, so product/runtime changes were not made.
- Closeout state: push, protected-root sync, cleanup, and `Risk=ControlRichSurface` validation remain blocked until the required repeated full-solution fast validation is green or a narrower runtime test-order fix is authorized and validated.
- Runtime race fix: added pending live-SSE message/part tracking in `OpenCodeRuntimeSession` for `message.updated`, `message.part.updated`, and `message.part.delta`; refresh merge now preserves only pending live messages/parts when a stale snapshot is absent or has shorter text, and clears markers when snapshots catch up or removal events arrive.
- Test strengthening: `MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments` now forces a stale empty refresh after live SSE text reaches `Hello streaming now`, then verifies the fragment-shaped `message.part.updated` payload containing only `" now"` still does not replace the accumulated text.
- passed: exact target test `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments"` run 1; final result `Passed: 1, Failed: 0`.
- passed: exact target test `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments"` run 2; final result `Passed: 1, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 216, Failed: 0`.
- passed: first post-runtime-fix full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; final result `Passed: 15` Core, `216` Runtime, `172` Controls, `20` DebugHost, `34` ZellijSampleHost, all `Failed: 0`.
- failed: required repeat post-runtime-fix full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` hit `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly` with expected `msg-compact-1`, `msg-compact-2` but actual `msg-compact-1`; exact rerun passed with `Passed: 1, Failed: 0`.
- Blocker: the targeted live-SSE stale-refresh race is fixed and validated, but required repeated full-solution fast validation remains blocked by a separate rotating Runtime compaction test-order/timing failure that passes exact rerun.
- Closeout state: push, protected-root sync, cleanup, and `Risk=ControlRichSurface` validation remain blocked until the separate compaction-order flake is fixed or the required repeated full-solution fast validation passes.
- Runtime compaction boundary fix: `RefreshAllAsync` now builds imported/authoritative boundaries, live summary overlays, and provisional streaming compaction boundaries into a local value before assigning `WorkBoundaries`, so public state no longer exposes a stale authoritative-only boundary list before provisional merge completes.
- Test strengthening: `RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly` now triggers a stale `/turns` refresh after observing both boundaries and verifies the merged boundary list remains `[msg-compact-1, msg-compact-2]`.
- passed: exact compaction test run 1, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly"`; final result `Passed: 1, Failed: 0`.
- passed: exact compaction test run 2, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly"`; final result `Passed: 1, Failed: 0`.
- passed: related compaction tests, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Compaction"`; final result `Passed: 16, Failed: 0`.
- failed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"` hit `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble` with expected state `Running` but actual `Ready`; exact rerun passed with `Passed: 1, Failed: 0`, and a runtime fast-suite rerun failed the same suite-order case again.
- Blocker: the compaction boundary atomic-assignment fix is implemented and targeted tests pass, but required validation remains blocked by a separate Runtime work-boundary/state order flake that passes exact rerun and is outside this targeted compaction publication fix.
- Closeout state: push, protected-root sync, cleanup, full-solution fast validation, and `Risk=ControlRichSurface` validation remain blocked until the separate Runtime work-boundary/state order flake is fixed or required validation passes.
- Test synchronization fix: `RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble` now waits for both the duplicate message and `OpenCodeSessionState.Running`, matching the post-refresh condition asserted by the test without weakening assertions.
- passed: exact synchronization test run 1, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble"`; final result `Passed: 1, Failed: 0`.
- passed: exact synchronization test run 2, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble"`; final result `Passed: 1, Failed: 0`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"`; final result `Passed: 216, Failed: 0`.
- passed: first post-sync-fix full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; final result `Passed: 15` Core, `216` Runtime, `172` Controls, `20` DebugHost, `34` ZellijSampleHost, all `Failed: 0`.
- passed: second post-sync-fix full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; final result `Passed: 15` Core, `216` Runtime, `172` Controls, `20` DebugHost, `34` ZellijSampleHost, all `Failed: 0`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`; final result `Passed: 7, Failed: 0` in `OpenCodeAvalonia.Controls.Tests`.
- Blocker: none after the synchronization fix; push closeout is pending final commit, fetch/integration check, and post-integration validation if `origin/dev` advanced.
- Closeout state: validation green before final local commit and push closeout.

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
- Done: Merge/push closeout integrated current `origin/dev` into the task branch at `f7cf695a01f143afb7168623c16faf3670c570cc`, but push was blocked by rotating post-integration `Speed!=Slow` validation failures.
- Done: Validation-stability continuation implemented Slice 1 assembly-level xUnit serialization for Runtime, Controls, DebugHost, and ZellijSampleHost test assemblies.
- Done: Validation-stability continuation reran the four project-level fast suites successfully, reran exact failures successfully, and left push blocked by the required full-solution fast suite failure.
- Done: Cross-assembly continuation merged current `origin/dev`, added a named mutex testhost lock shared by the four unstable test assemblies, and validated one clean full-solution fast run before the required repeat run exposed a remaining runtime rotating failure.
- Done: Runtime race continuation preserved pending live SSE message/part state across stale refresh snapshots and strengthened the streaming fragment regression test with a deterministic stale-refresh interleaving.
- Done: Runtime compaction continuation made refreshed work-boundary assembly atomic from the public `WorkBoundaries` property perspective and strengthened the second-live-compaction regression.
- Done: Runtime synchronization continuation aligned the duplicate-preamble work-boundary test wait condition with its final state assertion and completed required fast/risk validation.

## Manual Blocker And Bypass Ledger

- Blocker: post-integration full-solution `Speed!=Slow` validation remains unstable after the cross-assembly testhost lock due to a Runtime test-order/timing failure that passes exact rerun; push remains blocked until the required repeated full-solution fast suite passes or a targeted runtime test-order fix is authorized and validated.
- Blocker: post-runtime-fix full-solution `Speed!=Slow` validation remains blocked by `RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly`, which fails only under full-suite/order load and passes exact rerun.
- Blocker: none after final synchronization fix validation.
- Bypass: none.
- Manual validation: not run; screenshot/user visual review remains useful but was not a required completion gate for this implementation task.
- Original implementation out of scope: Zellij sample polish, runtime/session/provider behavior changes, composer text-box height changes, inner input padding changes, and fake shims/placeholders/temporary APIs; push/protected-root sync/cleanup remain blocked by validation.

## Completion/Handoff State

- Implementation and validation evidence were committed locally on `ai/reduce-input-ui-impl` in commit `04a9cfa1e9e7d49c96f9c7484e90292674a03992`.
- This plan-only follow-up records the reviewed handoff correction; after this follow-up commit, the branch tip is the durable local handoff for coordinator review.
- Validation-stability Slice 1 was committed locally as `557d047e1ffcc47575bc9e61f8570a65d6444c60`; the cross-assembly lock continuation is recorded on this task branch for handoff, but push remains blocked by failing required validation.
- The runtime live-SSE stale-refresh fix is recorded on this task branch for handoff, but push remains blocked by failing required repeated full-solution fast validation.
- The runtime compaction atomic-boundary fix is recorded on this task branch for handoff, but push remains blocked by failing required runtime fast validation.
- The runtime synchronization fix is pending local commit and push closeout after final safety checks.
