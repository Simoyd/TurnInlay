# Submitted Prompt Duplication Fix Plan

Date: 2026-05-19

## Status

- Phase: final validation evidence recorded for local task-branch handoff; manual visual smoke remains blocked/not run.
- Last updated: 2026-05-19.
- Current confidence: High for automated runtime reconciliation coverage. Focused regressions and broader automated validation prove duplicate prevention across refresh and SSE ingress while preserving rollback, same-text turn separation, adjacent stale SSE history protection, structured text/file matching, and post-abort cancellation-marker cleanup under caller cancellation.
- Next action: coordinator may perform merge/push closeout if approved; live/manual app smoke is still required before claiming human-observed no-flicker proof.

## User Request

The user reports that after sending a prompt, the prompt appears instantly, then briefly appears twice while the UI reports that the request is being sent, then the UI changes to working and the duplicate disappears. The requested outcome is that the prompt is displayed exactly once for the entire submit lifecycle. The user explicitly asked for a Markdown plan only and no implementation.

## Scope

- Plan a fix for duplicated submitted user prompts during the transient optimistic-submit / sidecar-acknowledgement / refresh window.
- Primary suspected area: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` live transcript reconciliation.
- Secondary verification area: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs` / projection only if the runtime proves to emit a single message while the control duplicates it.
- Add or update tests in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`; add control tests only if evidence shows the duplicate is control/projection-owned.

## Non-Goals

- No implementation in this plan-only task.
- No sample-host-only workaround.
- No suppression of optimistic prompt display; the prompt should still appear immediately after submit.
- No public API, sidecar protocol, provider/account, sample shell, or visual redesign changes.
- No hiding all recent user messages while busy; only the duplicate representation of the same submitted prompt should be prevented.

## Current Evidence

- `OpenCodeRuntimeSession.SubmitAsync(OpenCodePromptSubmission, ...)` creates a client-side `promptMessageId`, applies an optimistic user message, sets state to `Running` with `"Submitting prompt..."`, and notifies transcript/state before posting `/session/{SessionId}/prompt_async`.
- `ApplyOptimisticSubmittedMessageAsync` inserts the optimistic user message into `_liveMessages`, marks it pending with `MarkPendingLiveMessage`, and records it in `_optimisticRollbackMessageIds`.
- The UI renders transcript items from `session.Messages`; `OpenCodeControlViewModel.SyncMessages` is called for transcript/state changes and the original prompt bubble is bound through `OpenCodeControl.axaml` once per message view item.
- Live `message.updated` events upsert by exact message ID only. Refresh reconciliation also preserves pending live messages by exact ID if the refreshed snapshot does not yet contain them.
- Existing tests prove the optimistic message appears before `SubmitAsync` returns and rolls back on failure, but they do not cover a stale/partial refresh or sidecar event that temporarily presents the same submitted user prompt separately from the optimistic message.

## Working Hypothesis

The brief duplicate likely happens when the runtime has both:

1. the optimistic submitted user message, keyed by the client-created `messageID`; and
2. a refreshed or live sidecar representation of the same user prompt before pending optimistic state is cleared or reconciled.

Because pending/live reconciliation is keyed primarily by exact message ID, a sidecar-visible prompt with matching role/text/parts but a mismatched or not-yet-associated ID can be kept beside the optimistic message. A later refresh/status transition catches up and removes or merges the optimistic state, making the duplicate disappear.

The implementation pass should confirm this with diagnostics before changing behavior. Decide runtime-vs-control ownership by the first boundary where duplication appears: if `session.Messages` contains two rows, fix runtime even if the IDs are unexpectedly the same; only fix control/projection if `session.Messages` is unique but the view model or visual tree renders two prompt bubbles.

## Max-Confidence Review Findings

- Review lanes used: 4 read-only `investigate` lanes:
  - runtime optimistic-submit/reconciliation (`session-id-0979`)
  - control projection/rendering (`session-id-0978`)
  - regression-test/proof quality (`session-id-0977`)
  - product scope/edge-case risk (`session-id-0976`)
- Human-needed decisions: none.
- True blockers: none for planning.
- Dangerous ambiguity: diagnostic only. The observed duplicate may originate from different-ID runtime reconciliation, stale refresh content, live SSE ordering, or control projection. The implementation must record where duplication first appears before choosing the fix path.
- Decided defaults:
  - Keep runtime-first. Touch control/projection only if runtime messages are unique and the UI still duplicates.
  - Treat this as pending-submit coalescing, not generic transcript deduplication.
  - Cover both refresh-snapshot and live-SSE ingress paths if the fix changes runtime reconciliation.
  - Match only the active pending submitted prompt; never collapse older completed same-text turns or later same-text turns.
  - Compare normalized prompt structure, including text and file/attachment parts, not just joined text.
  - Prefer the sidecar/authoritative message ID after acceptance if the sidecar uses a different ID, while keeping exactly one visible row during the pending window.
  - Preserve rollback semantics, including the case where an authoritative equivalent arrives and then the POST fails.
  - Use event-recording tests that track the maximum duplicate count during the held request, not only final stable state.
  - Treat fake-server tests as proof of reconciliation mechanics; require live/manual smoke or an explicitly recorded bypass before claiming the user-visible app flicker is fixed against the current sidecar path.

## Desired Behavior

- Immediately after submit, one user-authored prompt row appears in the transcript.
- While the request is posting and status text is `Submitting prompt...` or equivalent, the transcript still contains one visible row for that prompt.
- When sidecar SSE events and refresh snapshots catch up, the same row may receive authoritative metadata, parts, or ordering, but it must not appear as a second prompt row.
- If submission fails before the sidecar accepts it, the optimistic row still rolls back as it does today.
- If the user submits the same text twice as two separate turns, both turns remain visible; deduplication must be scoped to the active pending submission identity/window, not broad text matching across history.

## Implementation Approach For A Follow-Up Task

1. Add a failing runtime regression that recreates the transient duplicate window.
   - Use `FakeOpenCodeServer`, `DelayNextPromptAsyncRequest`, and `session.SubmitAsync("...")` to hold the prompt request after optimistic insertion.
   - Subscribe to `Changed` and record the maximum count of user messages matching the submitted prompt while the `/prompt_async` request is held.
   - Capture `LastPromptBodyJson` so the test knows the optimistic `messageID` generated for the POST.
   - Prefer a refresh-snapshot reproducer first: set the fake server snapshot to include an equivalent sidecar-visible prompt with a different ID, then trigger a refresh while the submit request is held.
   - Add an SSE-path reproducer too if the implementation changes `TryApplyMessageUpdatedAsync` or `TryApplyPartUpdatedAsync`, using a different-ID `message.updated` plus `message.part.updated` sequence.
   - Assert that `session.Messages` never contains more than one active user message for the submitted prompt during the in-flight window.
   - Capture whether duplication first appears in `session.Messages`, `OpenCodeControlViewModel.Messages`, or only the visual tree to choose the runtime-vs-control fix path.
2. Fix runtime reconciliation if the duplicate has different IDs.
   - Keep the optimistic message keyed by the submitted `messageID` as the authoritative local identity while the request is pending.
   - When a refreshed/live user message appears to represent the same pending submitted prompt, merge/replace instead of preserving both rows.
   - Limit matching to pending submitted prompts only, using role, normalized prompt parts, recent submit identity/window, and ordering around `_latestSubmittedPromptMessageId`; do not globally deduplicate same text.
   - Prefer the sidecar/authoritative ID after acceptance if the sidecar uses a different ID, because later sidecar-referenced parent/turn/work-boundary facts may point at that ID.
   - Clear `_optimisticRollbackMessageIds` only when the sidecar has accepted the prompt identity or the equivalent authoritative row has been merged safely, preserving failure rollback behavior.
3. Fix control/projection only if runtime messages are already unique.
   - Inspect `OpenCodeControlViewModel.SyncMessages` and work-boundary projection for duplicate view items from one user message.
   - Add a controls test that binds a runtime/control model with one user message through the `Submitting prompt...` state and asserts one visible prompt bubble.
4. Preserve status behavior.
   - This task is about duplicate prompt rows, not renaming `Submitting prompt...`, `Starting response`, or `Working` status text.
   - Only adjust status if a test proves status transitions are the direct cause of a second visible prompt item.

## Regression Tests

- Add to `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`:
  - `SubmittedPromptDoesNotDuplicateWhenRefreshContainsEquivalentPromptWhileRequestIsPending`: optimistic prompt appears immediately; a refresh snapshot contains an equivalent different-ID sidecar prompt while the request is held; assert the recorded maximum matching active prompt count stays at one until the gate releases.
  - `SubmittedPromptDoesNotDuplicateWhenSseContainsEquivalentPromptWhileRequestIsPending`: add if the fix touches live SSE paths; optimistic prompt appears immediately; equivalent different-ID `message.updated` / `message.part.updated` events arrive while the request is held; assert one active prompt row.
  - `SubmittedPromptRollbackStillRemovesUnacceptedOptimisticPrompt`: keep or extend existing failure coverage so the no-duplicate fix does not leave failed optimistic prompts behind.
  - `SubmittedPromptAcceptedWithDifferentIdSurvivesFailedPromptPost`: if the sidecar equivalent is treated as accepted before POST completion, fail the held POST and assert the accepted authoritative row remains while the unaccepted optimistic representation does not reappear.
  - `SubmittedPromptSameTextHistoryDoesNotCoalesceWithPendingSubmit`: seed an older completed prompt with the same text, submit the same text again, then introduce the equivalent pending representation and assert history plus the pending turn remain distinct.
  - `SubmittedPromptRepeatedSameTextSubmissionsRemainSeparateTurns`: submit the same prompt text twice after the first turn is no longer pending; assert two distinct user turns remain visible.
  - If the reproducer uses authoritative sidecar IDs, add an assertion that the final stable transcript preserves the accepted/authoritative ID policy chosen by implementation.
- Add controls tests only if runtime uniqueness is proven and UI still duplicates:
  - one message in `session.Messages` during busy/submitting state renders one original prompt bubble in `OpenCodeControl`.

## Validation Plan For Implementation Pass

- Focused first: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` after naming all new focused tests with a `SubmittedPrompt` prefix; otherwise use an explicit OR filter covering every new test.
- Broader runtime: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj`
- Normal code validation: `dotnet build OpenCodeAvalonia.sln`
- Normal fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Risk-targeted validation if touched paths affect transcript/control rendering: prefer exact affected controls/transcript tests first, then the matching documented risk group if present; use `Risk=ControlRichSurface` only when the touched control surface overlaps that group.
- Manual/live proof before claiming the end-user flicker fixed: run DebugHost or Zellij SampleHost against the repo-selected current sidecar path, submit a prompt, and visually confirm the prompt never appears twice during the sending-to-working transition. If manual/live proof is unavailable, record it as an explicit validation bypass rather than claiming visual proof.

## Final Validation Evidence

- Final approved review: passed with no must-fix findings.
- `git status --short` before validation: passed clean.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"`: passed, 11/11.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName!~OpenCodeRuntimeSmokeTests"`: passed, 233/233.
- `dotnet build OpenCodeAvalonia.sln`: first failed due transient/environmental PDB lock and concurrent sample sidecar ensure/submodule init race; exact rerun passed with 0 warnings and 0 errors.
- `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-duplication-plan/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj`: passed, 250/250.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed; Core 15/15, Runtime 237/237, Controls 190/190, DebugHost 20/20, ZellijSampleHost 57/57.
- `git diff --check`: passed.
- Conflict-marker scan on edited files: passed, no matches; `rg` was unavailable, so the validation lane used a `grep` fallback.
- `git status --short` after validation: passed clean.
- Live/manual visual smoke: not run/blocked because the WSL validation lane had no manual Windows GUI observation step/operator. Do not claim visual flicker proof from this lane.

## Acceptance Criteria

- A submitted prompt appears exactly once immediately after submit, while sending, while working, and after refresh catch-up.
- The prompt still appears optimistically before the network request completes.
- Failed prompt submission rollback still removes an unaccepted optimistic prompt.
- Separate turns with identical text are not collapsed into one.
- The fix is in the reusable runtime/control layer, not a sample-only workaround.
- Focused regression tests fail before the fix and pass after the fix.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create plan-only handoff | Complete | This file records the requested behavior, evidence, suspected cause, implementation route, tests, validation, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes submitted prompt duplication work to this plan. |
| Run max-confidence review | Complete | Four read-only investigate lanes reviewed runtime reconciliation, control projection, validation proof, and product/scope risk. |
| Synthesize max-confidence findings | Complete | Plan records runtime-first ownership, pending-submit-only coalescing, refresh/SSE coverage, normalized prompt matching, authoritative-ID default, rollback guards, focused test naming, and live/manual proof expectations. |
| Implement runtime/control fix | Complete | Runtime pending-submit coalescing is implemented in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` for refresh snapshots and live SSE message/part updates. |
| Add regression tests | Complete | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` adds refresh, SSE, different-ID failed-POST rollback, same-text history, stale refresh/SSE same-text history, and structured text/file matching regressions. |
| Address needs-fix review findings | Complete | SSE coalescing now uses the active pending-submit order window, different-ID adoption transitions latest submitted prompt tracking, and focused regressions cover stale SSE history plus structured text/file matching. |
| Address second needs-fix review findings | Complete | SSE coalescing now rejects message IDs that existed before the active optimistic submit, cancellation ID adoption is serialized under the state lock, and `SubmittedPromptCancelledAdjacentSameTextSseReplayDoesNotCoalescePendingResubmit` covers the cancelled/resubmitted adjacent stale SSE replay. |
| Address final needs-fix review finding | Complete | `CancelAsync` now marks the latest submitted prompt cancelled with a non-caller-cancelable cleanup token after `/abort` succeeds, and `SubmittedPromptCancelMarksPromptCancelledWhenCallerTokenCancelsAfterAbortSucceeds` proves caller-token cancellation while waiting for `_stateLock` does not lose readiness/resubmit behavior. |
| Run automated implementation validation | Complete | Final validation lane passed focused `SubmittedPrompt` runtime tests 11/11, runtime excluding smoke 233/233, exact build rerun 0 warnings/0 errors after a transient PDB lock/sample sidecar race, full runtime with sidecar env 250/250, fast solution suite, `git diff --check`, edited-file conflict scan, and clean status before/after validation. |
| Commit plan handoff | Complete | Repo workflow requires a local task-branch commit; final response records the commit hash for this max-confidence update. |
| Commit implementation handoff | Complete | Implementation commit `02458c3` records the runtime fix and regressions. |
| Record final handoff validation evidence | Complete | This plan records the final approved review, automated validation evidence, clean status evidence, and remaining manual visual smoke blocker for handoff. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual behavior change | User approval or follow-up request to implement | Initial request explicitly said do not implement | Follow-up implementation request accepted | User requested implementation on 2026-05-19 | Cleared | Implementation completed in this task branch. |
| Exact observed status wording | Matching the user's local text during flicker | User screenshot/log or implementation-time diagnostic capture | User did not remember exact words | Use runtime status values seen in code and capture actual status in regression/manual smoke later | Not provided | Non-blocking for plan | Confirm during implementation if wording matters. |
| Manual visual proof | Human-visible no-flicker confirmation in the local app | Operator-run DebugHost/Zellij smoke against the current sidecar path | Automated tests can prove message count, not local visual perception against the sidecar artifact | Runtime fake-server and sidecar-backed automated proof only in this implementation lane | Not provided for this implementation lane | Blocking user-visible visual flicker proof, not blocking runtime implementation handoff | Coordinator/operator should run live GUI smoke or record an accepted bypass before claiming manual visual proof. |
| Current-RID sidecar artifact | Runtime smoke tests requiring real custom sidecar artifact | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the current native sidecar directory or executable | The final validation lane supplied the current native sidecar artifact path and disabled dev-source launch/sidecar ensure for deterministic runtime testing | Reran full runtime tests with the supplied sidecar env | Validation lane provided on 2026-05-19 | Cleared for automated runtime proof | No further automated sidecar action needed for this handoff; manual GUI observation remains separate. |
