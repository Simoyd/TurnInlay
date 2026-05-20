# Submitting Status Continuity Plan

Date: 2026-05-20

Status: Second must-fix review follow-up implemented; focused validation passed; changes left unstaged per user instruction.

## User-Visible Goal

After the submitted prompt appears, the inline activity card must not disappear during the submit-to-assistant handoff. `Submitting prompt...` may later transition to phase-safe wording such as `Starting response` or `Working`, but there should not be a blank interval before activity resumes.

## Scope

- Product runtime/control implementation has been applied in this task worktree; remaining plan cleanup is limited to status, scope, ledger, and manual-proof accuracy.
- Preserve the landed submitted-prompt de-duplication and ordering fixes.
- Preserve rollback, cancellation, prompt failure, synthetic/generated context exclusions, compaction/working projection behavior, and public contracts.
- Do not add a sample-host-only workaround.
- Do not claim live no-frame visual proof from source/headless tests alone.

## Prior Investigation Summary

The first read-only root-cause pass used three xhigh-intent lanes:

| Lane | Task/session id | Scope | Key finding |
| --- | --- | --- | --- |
| Runtime status timeline | `session-id-0916` | Submit, SSE, refresh, status derivation | Runtime can produce transcript-only assistant-tail updates while the control still has stale `Submitting prompt...`; refresh later derives `Working`. |
| Control indicator lifecycle | `session-id-0915` | View-model sync and host resolver | `ResolveInlineThinkingIndicatorHost` returns `null` for exact `Submitting prompt...` when the latest row is not a prompt host, clearing the card after transcript-only assistant tails. |
| End-to-end race review | `session-id-0914` | Event sequencing and tests | Primary race is submit notification -> transcript-only assistant tail -> delayed state refresh; runtime can also demote submitting during refresh before visible assistant activity. |

## Max-Confidence Review Lanes

The follow-up max-confidence pass ran five additional read-only `investigate` lanes.

| Lane | Task/session id | Scope | Material refinement |
| --- | --- | --- | --- |
| Runtime continuity | `session-id-0913` | Runtime status and refresh recomputation | Add narrow runtime continuity fixes: do not demote pending submit to `Ready`; recompute/publish state when assistant transcript activity arrives; include file-only prompts. |
| Control host lifecycle | `session-id-0912` | Inline host pinning and state-first regressions | Pin by message id, not object reference; revalidate on each sync; do not scan backward to old prompts; clear pin on stop/removal/ineligibility/takeover. |
| UX/product semantics | `session-id-0911` | User wording and acceptance | The product goal is continuous nonblank activity, not necessarily exact sticky `Submitting prompt...` after submit handoff; `Starting response` and `Working` remain valid phase-safe transitions. |
| Race sequencing | `session-id-0910` | Submit/SSE/status/poll ordering | Fix runtime first for stale state on transcript SSE, then add a control fail-safe so stale `Submitting prompt...` cannot blank if transcript arrives before state. |
| Validation strategy | `session-id-0909` | Automated/manual proof | Add deterministic runtime queued-refresh/pending-submit regression; retain existing `Starting response` behavior after prompt acceptance; run focused controls and runtime neighbors plus fast suite. |

Synthesis: no human-needed decision or true blocker remains. The safe implementation is a narrow two-layer continuity fix: runtime should preserve/advance running status during pending submit instead of briefly losing activity state, and the control should keep the last valid submitted-prompt host visible when a transcript-only tail arrives before state catches up.

## Current Evidence

- Runtime optimistic submit sets `Running / "Submitting prompt..."`, appends the optimistic prompt, then notifies `Transcript | State | Capabilities`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:506-530`, `:898-934`.
- Successful `message.updated` / `message.part.updated` paths mutate transcript and notify `Transcript | ToolActivity | Capabilities`, but not `State`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2421-2448`, `:2676-2704`, `:2751-2849`.
- Prompt POST completion queues a refresh only after `/prompt_async` returns: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:558-575`.
- Refresh recomputes status in `ApplyStatus(...)`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:4691-4737`.
- Pre-assistant user-only refresh currently derives `Starting response`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:4891-4918`, with existing coverage in `RuntimeShowsStartingResponseBeforeAssistantActivity`.
- File-only prompts are currently not reply-expected in runtime because `IsAssistantReplyExpectedUserMessage(...)` requires non-empty text parts: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:5040-5056`.
- Control recomputes `ThinkingIndicatorText` only on state sync, but re-runs inline host selection on transcript sync: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:457-464`, `:495-524`.
- Current host resolver returns `null` for exact `Submitting prompt...` when the latest rendered row is not a pending-prompt host: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:832-854`.
- The inline card is bound to `ShowInlineThinkingIndicator`; clearing the active host hides it immediately: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:557-563`.

## Root-Cause Synthesis

The disappearing activity card is a race between transcript continuity and state/status continuity.

Likely visible timeline:

1. Submit starts; runtime publishes optimistic prompt plus `Submitting prompt...`.
2. Control hosts `Submitting prompt...` under the submitted prompt.
3. A transcript-only assistant tail arrives before state/status catches up.
4. The control still has `ThinkingIndicatorText == "Submitting prompt..."`, but the latest message is now assistant, not a pending-prompt host.
5. The resolver returns `null` to avoid the previous bug of attaching `Submitting prompt...` to the wrong row.
6. The card disappears.
7. Later refresh/status derives `Working`; the card reappears on the assistant tail.

The previous fix was correct for ordering, but too stateless for continuity. A runtime-only fix may still leave a transient UI gap when transcript is delivered before state; a control-only pin may hide a legitimate status derivation issue and does not fix file-only prompt `Ready` demotion. The max-confidence default is to address both narrowly.

## Decided Semantics

- `Submitting prompt...` means the prompt has been accepted into the local transcript and the submit handoff is still pending/early.
- The card must remain visible while the current turn is active.
- Exact `Submitting prompt...` should not be sticky across real assistant/tool/reasoning activity if a more accurate phase-safe status is available.
- `Starting response` remains valid for a submitted prompt after the submit handoff when no assistant activity exists yet.
- `Working`, `Responding`, `Thinking`, or `Using tools` remain valid once assistant/tool/reasoning evidence exists.
- No state-first event may attach `Submitting prompt...` to an old prompt or old assistant.

## Implementation Plan

1. Add runtime pending-submit continuity guards.
   - While a submitted prompt is still active and `/prompt_async` is pending or refresh occurs before assistant activity, keep the runtime in `Running / "Submitting prompt..."` instead of demoting to `Ready`.
   - Keep `RuntimeShowsStartingResponseBeforeAssistantActivity` semantics after the submit handoff is no longer pending, unless implementation evidence proves the test is stale for the user goal.
   - Align runtime reply-expected prompt detection with control prompt-host eligibility by including file-only prompts and excluding synthetic/generated/compaction rows.
   - Ensure rollback, failed POST, caller cancellation, and cancelled prompt ids clear the pending-submit continuity state.

2. Recompute or publish state when transcript-only assistant activity advances the turn.
   - When `message.updated` / `message.part.updated` successfully applies assistant/tool/reasoning activity after the submitted prompt, include a state update or locally recompute status so the control does not wait for refresh to transition to `Working`/`Responding`/`Thinking`/`Using tools`.
   - Avoid broad state notifications for unrelated transcript changes; keep this tied to active-turn activity after the latest submitted prompt.

3. Add a control fail-safe for stale `Submitting prompt...`.
   - Track the submitted-prompt inline host by message id, not object reference.
   - Capture/update the pin only after a transcript-bearing sync has a real eligible tail prompt while thinking/submitting, or during initial bind when the current session already has exact `Submitting prompt...` and the latest eligible prompt is part of the active tail.
   - For exact `Submitting prompt...`, use the pinned prompt host if it still exists and remains `CanHostPendingPromptActivityIndicator`, even if a later empty assistant tail arrived by transcript-only sync.
   - If no valid pin exists, keep returning `null` for exact `Submitting prompt...` to preserve the state-first no-old-row behavior.
   - For non-exact pre-assistant statuses, keep the prompt host until a later assistant/activity row is eligible to host; then allow takeover.
   - Clear the pin when thinking stops, messages are empty, the pinned message is removed/ineligible, submit is cancelled/rolled back, or assistant/activity takeover is complete.

4. Do not move XAML or add a sample workaround.
   - The existing card placement inside the selected row is correct; selecting the right row is the fix.
   - Avoid host-shell/sample changes.

## Must-Have Tests

| Test | Project/file | Purpose |
| --- | --- | --- |
| `SubmittedPromptSubmittingStatusSurvivesQueuedRefreshWhilePromptPostIsPending` | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` | Hold `/prompt_async`, trigger queued refresh/status while upstream status remains idle, and assert runtime stays `Running / "Submitting prompt..."` with prompt visible until POST is released. |
| Assistant-tail state continuity runtime test | Runtime tests | Push assistant `message.updated` / part update after submit before refresh; assert state/status advances to nonblank activity (`Working` or more specific) without waiting for refresh and never demotes to `Ready`. |
| File-only prompt pending status test | Runtime tests | Submit a file-only prompt and assert refresh/status treats it as reply-expected and keeps running activity, not `Ready`, while pending. |
| Existing `RuntimeShowsStartingResponseBeforeAssistantActivity` neighbor | Runtime tests | Prove the fix does not keep exact `Submitting prompt...` stuck after submit handoff when `Starting response` is the intended phase. |
| `SubmittingPromptStatusSurvivesTranscriptOnlyAssistantTail` | Controls transcript rendering tests | Start with prompt-hosted `Submitting prompt...`, append an empty assistant with `Transcript` only, and assert the card remains visible under the submitted prompt until state changes. |
| State-first old prompt regression | Controls transcript rendering tests | If state says `Submitting prompt...` before a new prompt row exists and the latest existing row is an old prompt, assert no card appears under the old prompt. |
| Prompt removal/ineligibility regression | Controls transcript rendering tests | After pinning, remove/replace the submitted prompt with an ineligible generated/synthetic row and assert the card clears instead of moving to older content. |

## Optional Tests If Cheap

- Parameterize runtime refresh source across `server.connected`, `message.updated`, and `session.idle`.
- Add a generated/synthetic tail-after-prompt control test proving ineligible tails do not steal the pin.
- Add a diagnostic assertion only if implementation updates diagnostics; do not add diagnostics solely for this fix.

## Validation Plan For Implementation

Original planned validation route; executed validation results are recorded in the Flat Done Ledger:

1. Focused new runtime regression:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.SubmittedPromptSubmittingStatusSurvivesQueuedRefreshWhilePromptPostIsPending"
   ```
2. Runtime submitted-prompt and starting-response neighbors:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt|FullyQualifiedName~RuntimeShowsStartingResponseBeforeAssistantActivity"
   ```
3. Focused controls placement/continuity tests:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"
   ```
4. Build:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln -m:1
   ```
5. Standard fast suite:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"
   ```
6. If runtime refresh/polling behavior changes materially, run the matching risk group if present:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"
   ```
7. Manual visual smoke after implementation:
   - DebugHost or Zellij SampleHost live submit.
   - Acceptance: after the prompt appears, the inline activity card does not visibly disappear before `Working`/assistant activity appears.

## Risks And Guardrails

- Do not solve by reattaching `Submitting prompt...` to the latest assistant row; that reintroduces confusing semantics.
- Do not scan backward to any user prompt without a submit-boundary/pin; that can attach to old prompts.
- Do not keep exact `Submitting prompt...` indefinitely after real assistant/tool activity begins.
- Do not weaken rollback/cancellation tests; stale submitting state must clear when the prompt is not accepted.
- Headless tests can prove controlled states, but manual smoke remains needed before claiming live no-disappearance/no-frame behavior.

## Human-Needed Decisions

None. Conservative default: implement continuous inline activity with phase-safe wording, preserving exact `Submitting prompt...` during the submit handoff but allowing transition to `Starting response`/`Working` when those phases are real.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live visual no-disappearance proof | Proving no user-visible card disappearance in the real app/provider timing | Manual DebugHost/Zellij smoke after implementation | Source/headless tests cannot prove every compositor frame or provider/sidecar timing | Use deterministic runtime/control tests first; do not claim live visual proof until manual smoke is run | Not yet requested after implementation | Open after implementation | Run or request manual smoke before claiming live no-frame proof |

## Flat Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Created protected-root task worktree and branch for this work unit | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-submitting-status-continuity-plan` on branch `ai/submitting-status-continuity-plan` |
| Ran prior three xhigh root-cause lanes | Done | `session-id-0916`, `session-id-0915`, `session-id-0914` |
| Ran max-confidence review lanes | Done | `session-id-0913`, `session-id-0912`, `session-id-0911`, `session-id-0910`, `session-id-0909` |
| Created implementation plan without changing product code | Done | This file |
| Implemented runtime pending-submit continuity | Done | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`: prompt POST handoff completion at line 572; pending-submit handoff guard at lines 4800 and 4982; assistant transcript activity state publication at lines 2698, 2851, 3013, and 3677; file-only/real prompt detection at line 5146. |
| Implemented control submitted-prompt host pinning | Done | `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`: id pin field at line 72; transcript-aware host resolution at line 822; pinned host validation/takeover at lines 833 and 895. |
| Added runtime continuity regression tests | Done | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`: `SubmittedPromptSubmittingStatusSurvivesQueuedRefreshWhilePromptPostIsPending` at line 1078; `SubmittedPromptAssistantTailPublishesWorkingStateBeforeRefresh` at line 1111; `SubmittedPromptFileOnlyPromptStaysSubmittingWhilePromptPostIsPending` at line 1158; existing `RuntimeShowsStartingResponseBeforeAssistantActivity` retained. |
| Added control continuity regression tests | Done | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`: `SubmittingPromptStatusSurvivesTranscriptOnlyAssistantTail` at line 267; `SubmittingPromptStatusDoesNotAttachToOldPromptWhenStateArrivesFirst` at line 303; `SubmittingPromptStatusClearsWhenPinnedPromptIsRemovedOrIneligible` at line 332. |
| Ran focused runtime validation | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt|FullyQualifiedName~RuntimeShowsStartingResponseBeforeAssistantActivity"` passed: 35 passed, 0 failed. |
| Ran focused control validation | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"` passed: 9 passed, 0 failed. |
| Ran diff whitespace validation | Done | `git diff --check` passed. |
| Left manual visual no-disappearance proof open | Done | Manual smoke remains open in the Manual Blocker And Bypass Ledger; this lane does not claim GUI/no-frame proof. |
| Reviewed must-fix finding 1 | Done | Same-ID accepted prompt plus POST failure/caller cancellation could leave `SubmitPending` true because rollback returned after authoritative adoption removed the rollback id. |
| Fixed must-fix finding 1 | Done | Rollback now clears the active submitted-prompt submit handoff even without rollback removal, recomputes `Submitting prompt...` state, preserves accepted same-ID prompts, and covers caller cancellation. |
| Reviewed must-fix finding 2 | Done | Assistant activity state publication could overwrite higher-priority states such as approval/tool/cancelling/faulted. |
| Fixed must-fix finding 2 | Done | Assistant activity state publication is limited to `Running` submit/early-assistant statuses and no longer demotes `WaitingForApproval` or peer higher-priority states. |
| Reviewed must-fix finding 3 | Done | Control pinning captured idle transcript prompts and exact `Submitting prompt...` could reuse an old/latest prompt without a valid submit pin. |
| Fixed must-fix finding 3 | Done | Control pinning now only captures during thinking plus exact submitting transcript sync, and exact `Submitting prompt...` requires the validated pin. |
| Strengthened queued-refresh tests | Done | Pending-submit queued-refresh tests now wait for a completed refresh summary after pushed `session.idle`, not only the SSE diagnostic event. |
| Added must-fix runtime regressions | Done | Added same-ID failure/cancellation submit-handoff clearing coverage and approval-state non-demotion coverage in `OpenCodeRuntimeSessionTests.cs`. |
| Updated must-fix control regressions | Done | Updated transcript-first and old-latest prompt control tests to require a submit-time transcript pin before exact `Submitting prompt...` attaches. |
| Reran must-fix focused runtime validation | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt|FullyQualifiedName~RuntimeShowsStartingResponseBeforeAssistantActivity"` passed: 35 passed, 0 failed. |
| Reran must-fix focused control validation | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"` passed: 9 passed, 0 failed. |
| Reran must-fix diff whitespace validation | Done | `git diff --check` passed. |
| Reviewed second-review must-fix 1 | Done | Different-ID accepted prompt coalescence clears the active turn before caller cancellation rollback, so rollback missed submit-handoff state recovery while preserving the authoritative prompt. |
| Fixed second-review must-fix 1 | Done | Rollback now recomputes the stale `Submitting prompt...` handoff state even when the optimistic rollback id has already been consumed by accepted different-ID coalescence. |
| Reviewed second-review must-fix 2 | Done | Non-thinking syncs that also carried transcript did not clear `_submittedPromptInlineHostMessageId`, so later state-only exact `Submitting prompt...` could reuse a prior-turn pin. |
| Fixed second-review must-fix 2 | Done | Control host resolution now clears the submitted-prompt inline pin on every non-thinking state, including state+transcript syncs. |
| Added second-review focused regressions | Done | Added `SubmittedPromptDifferentIdAcceptedCallerCancellationClearsSubmittingHandoff` and `SubmittingPromptStatusClearsPriorPinAfterReadyTranscriptSync`. |
| Ran new focused runtime regression | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.SubmittedPromptDifferentIdAcceptedCallerCancellationClearsSubmittingHandoff"` passed: 1 passed, 0 failed. |
| Ran new focused control regression | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.SubmittingPromptStatusClearsPriorPinAfterReadyTranscriptSync"` passed: 1 passed, 0 failed. |
| Reran second-review runtime submitted-prompt validation | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt|FullyQualifiedName~RuntimeShowsStartingResponseBeforeAssistantActivity"` passed: 36 passed, 0 failed. |
| Reran second-review control submitting-status validation | Done | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"` passed: 10 passed, 0 failed. |
| Reran second-review diff whitespace validation | Done | `git diff --check` passed. |
