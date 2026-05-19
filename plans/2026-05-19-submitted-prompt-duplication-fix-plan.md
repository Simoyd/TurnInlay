# Submitted Prompt Duplication Fix Plan

Date: 2026-05-19

## Status

- Phase: plan-only handoff; no implementation in this task by user request.
- Last updated: 2026-05-19.
- Current confidence: Medium-high that the flicker is a runtime optimistic-submit/reconciliation issue, based on current `OpenCodeRuntimeSession.SubmitAsync` and live refresh merge code. Final confidence requires a focused reproducer that captures the duplicate message IDs during the brief `Submitting prompt...` / working transition.
- Next action: after explicit implementation approval, add the focused runtime regression first, then fix reconciliation so a submitted user prompt has one transcript representation from submit through sidecar acknowledgement and refresh catch-up.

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

The implementation pass should confirm this with diagnostics before changing behavior. If both visible rows share the same message ID, the bug is likely in control projection/rendering. If the IDs differ, the fix belongs in runtime reconciliation.

## Desired Behavior

- Immediately after submit, one user-authored prompt row appears in the transcript.
- While the request is posting and status text is `Submitting prompt...` or equivalent, the transcript still contains one visible row for that prompt.
- When sidecar SSE events and refresh snapshots catch up, the same row may receive authoritative metadata, parts, or ordering, but it must not appear as a second prompt row.
- If submission fails before the sidecar accepts it, the optimistic row still rolls back as it does today.
- If the user submits the same text twice as two separate turns, both turns remain visible; deduplication must be scoped to the active pending submission identity/window, not broad text matching across history.

## Implementation Approach For A Follow-Up Task

1. Add a failing runtime regression that recreates the transient duplicate window.
   - Use `FakeOpenCodeServer`, `DelayNextPromptAsyncRequest`, and `session.SubmitAsync("...")` to hold the prompt request after optimistic insertion.
   - While the submit request is in flight, introduce the sidecar/refreshed representation that currently creates a duplicate. Prefer the smallest realistic sequence: a `message.updated` / `message.part.updated` event or a delayed refresh snapshot containing the same user prompt.
   - Assert that `session.Messages` never contains more than one user message with the submitted prompt text during the in-flight window.
   - Capture whether the duplicate rows have the same or different IDs to choose the runtime-vs-control fix path.
2. Fix runtime reconciliation if the duplicate has different IDs.
   - Keep the optimistic message keyed by the submitted `messageID` as the authoritative local identity while the request is pending.
   - When a refreshed/live user message appears to represent the same pending submitted prompt, merge/replace instead of preserving both rows.
   - Limit matching to pending submitted prompts only, using role, prompt parts, recent submit identity/window, and ordering around `_latestSubmittedPromptMessageId`; do not globally deduplicate same text.
   - Clear `_optimisticRollbackMessageIds` only when the sidecar has accepted the prompt identity or the equivalent authoritative row has been merged safely, preserving failure rollback behavior.
3. Fix control/projection only if runtime messages are already unique.
   - Inspect `OpenCodeControlViewModel.SyncMessages` and work-boundary projection for duplicate view items from one user message.
   - Add a controls test that binds a runtime/control model with one user message through the `Submitting prompt...` state and asserts one visible prompt bubble.
4. Preserve status behavior.
   - This task is about duplicate prompt rows, not renaming `Submitting prompt...`, `Starting response`, or `Working` status text.
   - Only adjust status if a test proves status transitions are the direct cause of a second visible prompt item.

## Regression Tests

- Add to `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`:
  - `SubmittedPromptDoesNotDuplicateWhilePromptAsyncRequestIsPending`: optimistic prompt appears immediately; sidecar/refreshed same prompt arrives while request is held; assert exactly one matching user prompt remains visible until the gate releases.
  - `SubmittedPromptRollbackStillRemovesUnacceptedOptimisticPrompt`: keep or extend existing failure coverage so the no-duplicate fix does not leave failed optimistic prompts behind.
  - `RepeatedSameTextSubmissionsRemainSeparateTurns`: submit the same prompt text twice after the first turn is no longer pending; assert two distinct user turns remain visible.
  - If the reproducer uses authoritative sidecar IDs, add an assertion that the final stable transcript preserves the accepted/authoritative ID policy chosen by implementation.
- Add controls tests only if runtime uniqueness is proven and UI still duplicates:
  - one message in `session.Messages` during busy/submitting state renders one original prompt bubble in `OpenCodeControl`.

## Validation Plan For Implementation Pass

- Focused first: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"`
- Broader runtime: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj`
- Normal code validation: `dotnet build OpenCodeAvalonia.sln`
- Normal fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Risk-targeted validation if touched paths affect transcript/control rendering: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Optional/manual: run DebugHost or Zellij SampleHost, submit a prompt, and visually confirm the prompt never appears twice during the sending-to-working transition.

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
| Implement runtime/control fix | Not started | Explicitly out of scope for this plan-only task. |
| Add regression tests | Not started | Planned for follow-up implementation task. |
| Run implementation validation | Not started | Planned validation commands are listed above; product validation is not applicable to this plan-only task. |
| Commit plan handoff | Pending | Repo workflow requires a local task-branch commit for this plan-only write. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual behavior change | User approval or follow-up request to implement | Current request explicitly says do not implement | Plan only; implement later only after explicit request | User requested plan-only on 2026-05-19 | Blocking implementation, not blocking plan | Stop after committing this plan. |
| Exact observed status wording | Matching the user's local text during flicker | User screenshot/log or implementation-time diagnostic capture | User did not remember exact words | Use runtime status values seen in code and capture actual status in regression/manual smoke later | Not provided | Non-blocking for plan | Confirm during implementation if wording matters. |
| Manual visual proof | Human-visible no-flicker confirmation in the local app | Operator-run DebugHost/Zellij smoke | Automated tests can prove message count, not local visual perception | Make manual smoke optional unless automated evidence is insufficient | Not requested | Non-blocking for plan | Run only if requested or if implementation evidence remains ambiguous. |
