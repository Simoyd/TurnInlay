# Streaming Dispatcher Fairness Max-Confidence Plan

## Status

- Phase: implemented-local-validation-passed
- Last updated: 2026-06-15
- Current confidence: high for the narrow dispatcher fairness slice; residual risk remains for single-batch layout cost on huge transcripts.
- Next action: review the local task-branch commit and run/manual-smoke the original Windows streaming responsiveness scenario if desired.

## Goal

Restore input responsiveness during active assistant streaming while preserving visible transcript streaming. The user reports that output continues drawing/scrolling but pointer/keyboard input is starved badly enough that Windows reports the app as not responding.

## Scope

- Add a dispatcher yield/repost boundary so one UI-thread transcript sync cannot immediately drain an unbounded chain of additional queued syncs.
- Lower priority for transcript-only streaming/prettiness sync so input and urgent interaction work can run ahead of streaming transcript updates.
- Preserve existing UI-thread ownership for bound view-model changes, `ObservableCollection` changes, Avalonia controls, layout, inlines, and property notifications.
- Add focused tests around scheduling/fairness behavior, then run matching transcript/rendering/scroll validation.

## Out Of Scope

- No transcript virtualization/windowing.
- No markdown template redesign.
- No dirty-tail or row-level chunked apply optimization.
- No runtime sidecar protocol or streaming event changes.
- No public host-facing API changes unless a local internal test seam is unavoidable.
- No agent-run GUI launch; manual Windows UI smoke remains operator-owned unless explicitly delegated.

## Authority Inputs

- `AGENTS.md` workflow, validation, product-boundary, and manual GUI-launch rules.
- Existing streaming Markdown implementation record: `plans/2026-06-15-streaming-markdown-singleflight-plan.md`.
- Source evidence from:
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Rendering.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeStreamingMarkdownRenderCoordinator.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- Four read-only investigate/xhigh review lanes on 2026-06-15: dispatcher scheduling, behavior safety, validation strategy, and scope alternatives.

## Current Plan

1. Change the control session-sync pump to process one coalesced sync scope per dispatcher callback.
2. If more work arrives while that batch is running, repost the pump instead of continuing in the current callback's unbounded loop.
3. Do not inline-flush transcript-only streaming work merely because `Dispatcher.UIThread.CheckAccess()` is true.
4. Use `DispatcherPriority.Background` for transcript-only streaming/prettiness work.
5. Keep scopes containing `State`, `Error`, `Approval`, `Question`, `Capabilities`, `ToolActivity`, `TaskProgress`, `Title`, or `All` at the current foreground/default behavior.
6. Add priority escalation: if a background transcript pump is already queued and urgent/mixed scope arrives, post or otherwise activate a foreground/default-priority pump so urgent operator state is not trapped behind background streaming work.
7. Treat `OpenCodeControlViewModel.Rendering.OnStreamingMarkdownRenderAvailable` as streaming/prettiness work; its UI post should not reintroduce default-priority starvation.
8. Preserve streaming Markdown continuation ordering: a completed intermediate render should get one display opportunity before `continueRendering()` starts the next background render, unless the message/session is gone.
9. Keep auto-follow side effects after the consumed sync batch so bottom-follow still settles; do not broaden into scroll algorithm redesign.
10. Avoid broad diagnostic changes in this slice, but ensure render-priority diagnostics do not recreate an above-input loop for transcript-only streaming. Default implementation route: coalesce/throttle or schedule streaming-triggered diagnostics no higher than the streaming lane.

## Defaults And Decisions Made

- Human decisions: none.
- Transcript-only streaming updates are the only low-priority lane.
- Urgent or mixed scopes remain foreground/default priority.
- The implementation should include priority escalation because the current single `_syncQueued` shape can otherwise trap urgent work behind a low-priority post.
- The implementation should preserve intermediate Markdown visibility by keeping `continueRendering()` behind the first queued/apply opportunity.
- `DispatcherPriority.Background` is the preferred low-priority default; avoid `ContextIdle`/`ApplicationIdle` because they risk starving visible streaming and are harder to prove in existing headless tests.
- Stay narrow. If this does not fix perceived input starvation, the next promoted plan should be dirty-tail/chunked apply or layout/template cost reduction, not further dispatcher-only tweaking.

## Synthesized Review Findings

- Current likely starvation path: `QueueSyncFromSession` flushes synchronously on the UI thread, and `FlushQueuedSyncFromSession` drains queued scopes in an unbounded `while (true)` loop.
- Runtime streaming is already throttled by character/time thresholds; the problem is likely how the control consumes and applies those updates on the UI dispatcher.
- Lowering all sync work would be unsafe because approval/question/state/error changes must remain responsive and correct.
- Existing tests often bind a session and immediately inspect projected state, so implementation must either preserve immediate behavior for non-streaming/urgent paths or update tests only where the changed scheduling is intentional.
- A single sync batch can still be expensive for huge transcripts. This plan improves fairness between batches but does not solve all layout/render costs inside a batch.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- No blockers.
- Residual concern: one transcript apply/layout batch can still exceed a comfortable input latency budget on huge transcripts. If input still starves after this slice, promote dirty-tail/chunked apply or virtualization/template work separately.
- Manual perceived-smoothness proof remains unclaimed until the operator reruns the Windows UI scenario.

## Acceptance Criteria

- Sustained transcript streaming cannot keep the UI dispatcher inside one unbounded sync-drain callback.
- Transcript-only streaming work yields to input-priority work.
- State/approval/question/error/mixed scopes are not delayed behind background transcript streaming.
- Streaming Markdown still visibly advances in chunks; completed intermediate renders are not skipped solely because the sync apply was reposted.
- Existing state, approval/question, transcript projection, transcript scroll, and streaming Markdown tests remain valid or are intentionally updated with focused coverage for the new scheduling contract.

## Validation Strategy

- Focused new Controls tests:
  - UI-thread transcript-only update queues/reposts instead of inline-draining indefinitely.
  - Input-priority sentinel can run before background transcript-only sync.
  - Urgent state/approval/question scope escalates when a background transcript pump is pending.
  - Reentrant session change during one sync batch is applied after a repost/yield boundary.
  - Streaming Markdown completion preserves one display opportunity before starting the next pending render.
- Existing focused validation:
  - `OpenCodeStreamingMarkdownRenderCoordinatorTests`
  - relevant lifecycle approval/state tests.
- Risk validation after implementation:
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -m:1` or exact scroll-risk tests if no risk group exists.
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
  - `git diff --check`

## Implementation And Validation Notes

- Implemented foreground/default and background transcript-only sync pump state separately so urgent scopes can escalate while transcript-only streaming remains on `DispatcherPriority.Background`.
- Foreground/default scopes still flush immediately when already on the UI thread and no sync batch is active, preserving existing current-scope caller/test behavior; reentrant work raised during a batch is reposted instead of loop-drained.
- Streaming Markdown render availability now posts on the background lane and schedules the continuation after the queued transcript display opportunity when the message is still present.
- Transcript-only render-priority diagnostics now post at background priority so diagnostics do not recreate an above-input streaming loop.
- Validation run on 2026-06-15:
  - passed: focused dispatcher fairness tests: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptOnlySessionChangeFromUiThreadYieldsToInputPriorityBeforeApplying|FullyQualifiedName~UrgentScopeEscalatesAheadOfInputWhenBackgroundTranscriptPumpIsPending|FullyQualifiedName~ReentrantTranscriptChangeDuringStateSyncAppliesAfterYieldBoundary|FullyQualifiedName~NotificationContinuationCanBeDelayedUntilIntermediateRenderIsObserved" -m:1`
  - passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1`
  - passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -m:1`
  - passed after rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; earlier run failed one runtime diagnostic fanout test and one transcript rendering timing assertion, both passed after exact rerun/fix and the final full rerun passed.

## Implementation Handoff

Implement in the existing task worktree unless a fresh branch is explicitly requested:

- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-streaming-md-singleflight`
- Branch: `ai/streaming-md-singleflight`
- Primary files likely touched:
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Rendering.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
  - focused Controls tests under `tests/OpenCodeAvalonia.Controls.Tests/`
- Keep product/source changes limited to dispatcher scheduling/fairness unless implementation proves a tiny adjacent internal seam is needed for tests.

## Lifecycle Ledger

- [x] User requested max-confidence planning for dispatcher yield/repost and lower-priority streaming transcript sync only.
- [x] Loaded max-confidence planning skill and kept subagents read-only.
- [x] Ran four read-only investigate/xhigh review lanes: dispatcher scheduling, behavior safety, validation strategy, and scope alternatives.
- [x] Synthesized defaults: transcript-only low-priority lane, urgent-scope foreground/default lane, priority escalation, and preserved Markdown continuation ordering.
- [x] Created this plan artifact.
- [x] Implemented dispatcher fairness slice in `OpenCodeControl.SessionLifecycle.cs`, `OpenCodeControlViewModel.Rendering.cs`, and diagnostics scheduling.
- [x] Added focused controls/coordinator coverage for transcript-only background scheduling, urgent escalation, reentrant yield, and delayed streaming Markdown continuation.
- [x] Ran focused, risk, and fast-suite validation; final reruns passed.

## Manual Blocker And Bypass Ledger

- Manual Windows perceived-responsiveness smoke for the reported streaming scenario was not run by agent policy; no bypass claimed.
