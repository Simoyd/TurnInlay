# Prompt Error And Transcript Lockup Investigation Plan

Date: 2026-05-25  
Status: implementation pass validated in the task worktree; runtime/control prompt-result terminal recovery is uncommitted per user instruction.
Task branch: `ai/prompt-error-lockup-investigation`  
Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-error-lockup-investigation`

## User Report And Scope

The user expects a submitted prompt followed by a visible prompt-result error row like:

```text
Bad Request: {"detail":"The 'gpt-5.5-pro' model is not supported when using Codex with a ChatGPT account."}
```

Instead, the Zellij SampleHost pane keeps showing a `Working ...` spinner indefinitely. After restarting the sample host, the restored pane/session remains effectively broken and the operator cannot use Stop to recover.

Scope is intentionally limited to prompt/composer and prompt-result stability: normal prompt submissions, structured prompt submissions, runtime slash commands, one-shot shell commands, runtime actions that behave like prompt/result work, transcript projection of result errors, cancellation/stop, and restart/reattach behavior. This plan does not audit every application error path.

## Executive Summary

The strongest current diagnosis is a runtime/control normalization gap for accepted prompt-result failures:

1. `session.error` is recognized as an SSE event but only queues a transcript/state refresh. It does not parse the error detail, set `LastError`, raise `OpenCodeSessionChangeKind.Error`, create a transcript-visible terminal error, clear the submitted-prompt handoff, or mark the latest turn as failed.
2. `HasUnfinishedLatestUserTurn()` treats the latest user prompt with no terminal assistant message as still running. After `session.error` plus idle/status refresh, this keeps `State=Running`, which keeps the inline `Working ...` indicator and disables Send.
3. Restart worsens the issue because Zellij shell-state recovery restores only `ExistingSessionId`; runtime-local fields such as `_latestSubmittedPromptMessageId` and `_cancelledPromptMessageId` are not recoverable. Stop/abort after reattach can succeed at the route level but cannot mark the stale latest user message as cancelled/interrupted, so the unfinished-turn heuristic re-locks the pane.
4. There is no dedicated transcript error block kind today. Immediate HTTP submit failures can set `LastError` and show the composer-area error card, but accepted result errors do not become transcript content. A host relying only on `ErrorRaised` also misses some UI feedback; Zellij SampleHost currently does not subscribe to `OpenCodeControl.ErrorRaised`.

Net: the user's symptom is plausible without a live repro because the code has a direct path where a provider/model failure after prompt acceptance produces no visible terminal error and leaves the latest user turn classified as active forever.

## Read-Only XHIGH Investigation Lanes

The task tool does not expose explicit model/reasoning selectors; per `docs/architecture/current-state.md`, each lane used a read-only `investigate` subagent prompt carrying the requested `gpt-5.5`/`xhigh` intent.

| Lane | Task/session id | Scope | Key findings |
| --- | --- | --- | --- |
| Runtime prompt/error flow | `session-id-0781` | Composer send through runtime submit, HTTP, SSE, cancellation, busy state | `session.error` is refresh-only; accepted prompt failures and ignored result errors can leave `HasUnfinishedLatestUserTurn()` true indefinitely; direct pre-accept POST failures set `LastError` but do not create transcript errors. |
| Transcript projection/rendering | `session-id-0780` | Transcript rows, projection, `LastError`, snapshots/autosaves | No transcript error block exists; `ErrorCard` is composer-area only; projection can hide intermediate messages in `Working` spans; restart cannot reconstruct transcript errors from `LastError` alone. |
| Zellij restart/recovery | `session-id-0779` | Shell-state `ExistingSessionId`, control startup, Stop/Send enablement | Reattach loses local submitted/cancelled prompt ids; a restored transcript ending in a user prompt with no terminal assistant can become permanently Running; Stop cannot clear it when `_latestSubmittedPromptMessageId` is null. |

## Max-Confidence Review Synthesis

Five additional read-only `investigate`/xhigh review lanes stress-tested this plan. The task tool does not expose explicit model/reasoning selectors; each prompt carried the requested xhigh intent and a hard read-only boundary.

| Lane | Task/session id | Lens | Material synthesis |
| --- | --- | --- | --- |
| Runtime state machine | `session-id-0778` | Runtime state, accepted errors, cancellation, reattach | No human-needed decision. Treat this as a runtime normalization bug first; add explicit failed/interrupted-turn classification, not just `_cancelledPromptMessageId`; keep Zellij thin. |
| Transcript UX/control contract | `session-id-0777` | Transcript rendering, density, accessibility, public surface | No human-needed decision. Default to an existing-contract synthetic error/interrupted row with internal rendering; terminal error rows must not be hidden in `Working`/compaction projection; docs should update when behavior changes. |
| Protocol/security | `session-id-0776` | Sidecar payloads, HTTP/SSE normalization, redaction | No implementation blocker. Use one safe redacted normalization path; sanitize runtime-owned error text before inserting transcript content because text-part content is not generally snapshot-sanitized. Exact sidecar payload shape remains unproven. |
| Zellij recovery/sample boundary | `session-id-0775` | SampleHost restart, pane binding, host/runtime split | No human-needed decision. Runtime/control owns recovery; Zellij may only add status/log visibility. Merely assigning `_statusText` is not operator-visible in current Zellij UI, so do not claim that as a full sample UX fix. |
| Validation/proof | `session-id-0774` | Tests, risk groups, fake-server vs live proof | Provider-specific proof remains blocked, but generic implementation can proceed with fake-server/source tests. Add negative stale-turn, redaction, queued-refresh survival, command/shell, and docs acceptance coverage. |

Human decisions: none before a normal implementation pass if the team accepts conservative defaults already recorded here. Provider/account live proof and exact sidecar payload canonicality remain blockers only for stronger provider-specific completion claims, not for implementing generic prompt-result error recovery.

### Defaults Decided By Max-Confidence Review

- Use reusable runtime/control behavior, not a Zellij-only workaround.
- Preserve accepted user prompts; append or project a terminal error/interrupted row rather than deleting accepted content.
- Avoid public API expansion by default. Prefer existing `OpenCodeTextMessagePart` plus safe internal metadata/rendering unless implementation proves a host-facing contract need.
- Accepted prompt-result errors should set `LastError` and raise `OpenCodeSessionChangeKind.Error` for host/event compatibility, while transcript rows carry the durable operator-visible result. Later implementation should avoid stale composer `ErrorCard` UX by clearing/deduplicating `LastError` deliberately.
- Use neutral interrupted wording for idle reattach without explicit error, such as `Previous run did not finish` or `Interrupted`; reserve red provider/model error styling for explicit error payloads.
- Treat terminal error/interrupted rows as final turn outputs that projection must not collapse into `Working` or compaction detail.
- Sanitize/redact runtime-owned error text before storing it in `LastError`, transcript messages, diagnostics, snapshots, or autosaves.
- Do not infer terminal failure from ordinary idle plus no assistant in same-process live submission; require explicit error, cancellation/abort result, or scoped reattach-stale classification.

## Source Evidence

### Prompt submission and immediate HTTP failures

- `OpenCodeRuntimeSession.SubmitAsync(...)` validates content, ensures a session, blocks when `IsPromptSubmissionBlocked()` is true, applies an optimistic user message, posts `/session/{SessionId}/prompt_async`, and on immediate non-cancel exception rolls back the optimistic message then calls `RecoverFromCommandFailureAsync(...)` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:534-673`).
- `ApplyOptimisticSubmittedMessageAsync(...)` records `_latestSubmittedPromptMessageId`, clears `_cancelledPromptMessageId`, sets `State=Running`, and appends the optimistic user message (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:956-1013`).
- `EnsureSuccessAsync(...)` throws `InvalidOperationException("OpenCode request failed with status ...")` and includes the response body (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs:250-273`). A `400` body like the user's `Bad Request` detail would be carried into the exception text for direct HTTP failure.
- `RecoverFromCommandFailureAsync(...)` sets `LastError`, raises `OpenCodeSessionChangeKind.Error`, and refreshes (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs:31-46`). This can drive `OpenCodeControlViewModel.ErrorText` and the composer-area `ErrorCard` (`src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:483-486`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:598-606`).
- Existing test coverage proves this direct pre-accept route only: `FailedSubmitSetsErrorAndRefreshesBackToServerState` asserts a failed prompt POST sets `LastError` and returns `Ready` (`tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs:8297-8318`). `FailedPromptAsyncRollsBackUnacceptedOptimisticPrompt` asserts the unaccepted optimistic prompt disappears (`tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs:1995-2015`).

### Accepted prompt/result failures

- `HandleServerSentEventAsync(...)` handles `session.error` only by queueing `Transcript | State` refresh with `CreateTranscriptBoundaryRepairPlan()` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2717-2720`). It does not parse `detail`, `error`, or `message` fields and does not raise `OpenCodeSessionChangeKind.Error`.
- `session.status` and `session.idle` can refresh state, but status parsing only extracts `type`, retry `attempt`, and `message`; non-`busy`/`retry` statuses are not converted into terminal prompt failures (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs:46-78`, `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2608-2627`, `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2856-2869`).
- `ApplyStatus(...)` uses `HasUnfinishedLatestUserTurn()` before normal idle readiness. If the latest prompt has no terminal assistant message, state stays `Running` with `Starting response` or `Working` even when upstream is not busy (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:5634-5685`).
- `IsPromptSubmissionBlocked()` also calls `HasUnfinishedLatestUserTurn()` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:5881-5886`). `HasUnfinishedLatestUserTurn()` returns true when the latest expected user prompt lacks a terminal assistant turn, except when it matches the in-memory `_cancelledPromptMessageId` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:5888-5907`).
- Current tests accidentally lock in part of the bad behavior: `AcceptedSameIdMessageSurvivesFailedPromptAsyncWithoutDuplicate` preserves an accepted user prompt after prompt POST failure and asserts `State=Running` / `StatusText=Starting response` after the failure (`tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs:2018-2083`). That test protects against losing accepted user content, but it does not require a terminal error or eventual unlock.

### Transcript rendering and missing error row

- Internal transcript block kinds are `Working`, `CompactionSummary`, `GeneratedContext`, `Text`, `Reasoning`, `OriginalPrompt`, `Tool`, `Compaction`, `ChildSession`, `File`, and `ProtocolNotice`; there is no `Error` block (`src/OpenCodeAvalonia.Controls/OpenCodeTranscriptBlockViewItems.cs:3-16`).
- Empty assistant messages can render as protocol notices, but live/running suppression can hide such notices while activity is ongoing (`src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs:347-350`; subagent also flagged `OpenCodeMessageRenderState.cs:347-350` and related live-tail suppression tests).
- Tool errors render inside tool detail rows via `OpenCodeToolMessagePart.ErrorText`, not as turn-level terminal prompt failures (`src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:668-681`, `src/OpenCodeAvalonia.Controls/OpenCodeTranscriptDetailViewItems.cs` around tool detail properties). If a provider/model error is represented as a tool-like intermediate event rather than a final assistant message, projection can leave the top-level transcript at `Working`.
- Work-boundary projection can insert synthetic `Working` rows and hide intermediate ids when authoritative boundary facts say so (`src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Projection.cs:90-141`). This is correct for completed work spans but risky for errors unless terminal error rows are explicitly excluded from hidden/intermediate collapse.

### Control and sample-host error visibility

- The control's submit path raises `PromptSubmitted` only after `activeSession.SubmitAsync(...)` returns (`src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:700-745`). For result errors that occur after prompt acceptance, this event can already have fired.
- `RunUiActionAsync(...)` catches exceptions and raises `ErrorRaised`, but `RaiseError(Exception)` only raises the event; it does not set `ErrorText` itself (`src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:539-542`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:627-642`).
- DebugHost subscribes to `ControlSurface.ErrorRaised` and writes status/debug log entries (`samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml.cs:474-492`). Zellij SampleHost has no matching `ErrorRaised` subscription, so control-action exceptions that never become `session.LastError` have no sample-owned status outlet.

### Restart and Stop failure

- Runtime attach starts from `OpenCodeRuntimeConfiguration.ExistingSessionId`, attaches the existing session, starts events, and refreshes transcript (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:378-384`).
- Zellij recovers pane bindings by setting `ZellijSamplePane.RestoredSessionId` from shell state and passing it into `OpenCodeRuntimeConfiguration.ExistingSessionId`; close/save persists `pane.Control.ActiveSessionId ?? pane.RestoredSessionId` (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1473-1479`, `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:2717-2723`, `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:2748-2766`). Shell state contains only the exact session id, not prompt-turn state (`samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState.cs:22-26`).
- `CancelAsync(...)` posts `/abort`, then `MarkLatestSubmittedPromptCancelledAsync(...)` marks `_cancelledPromptMessageId = _latestSubmittedPromptMessageId` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:1186-1198`, `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:4688-4697`). After restart `_latestSubmittedPromptMessageId` is null, so the stale latest user prompt is not marked non-blocking.
- `CanCancel` is true for Running/Waiting/Cancelling states, but that only makes Stop clickable; it does not guarantee Stop can clear a stale reattached prompt (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:266-269`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.StartupOverlay.cs:26-27`).
- Existing tests cover exact Zellij pane/session recovery but not a recovered session that is mid-error or ending in a stale user prompt (`tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:453-540`). Existing runtime cancellation tests cover same-process local cancellation markers, not reattach (`tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs:3700-3760`).

## Prompt/Result Blocking Inventory

| Case | Current behavior | Lockup risk | Notes |
| --- | --- | --- | --- |
| Local validation rejects empty prompt or disabled input | Throws before runtime work; `RunUiAction` raises `ErrorRaised` for UI actions | Low | Zellij does not display `ErrorRaised`, so UX can still be silent. |
| Immediate `/prompt_async` HTTP failure before upstream accepts prompt | Optimistic user message is rolled back; `LastError` is set; composer-area `ErrorCard` can show | Medium UX gap | No transcript error row; Zellij may miss event-only errors, but runtime `LastError` should bind if synced. |
| Prompt accepted, then POST fails or caller observes failure | Accepted user message is preserved; tests assert Running/Starting response | High | Preserves data but no terminal failure marker; Send remains blocked until terminal assistant appears. |
| Prompt accepted, POST succeeds, provider/model rejects result via `session.error` | `session.error` only queues refresh; no error state/message | Highest | Best match for user screenshot and `gpt-5.5-pro` account/model error. |
| `session.status` reports a non-busy error/failed status with message | Status message is parsed only for retry; unfinished-turn heuristic can dominate | High | Needs classification if sidecar uses status rather than `session.error`. |
| Tool result has `OpenCodeToolStatus.Error` | Tool row can show error when visible/expanded | Medium | Does not terminally fail a prompt by itself; projection can collapse details into `Working`. |
| Runtime slash command or shell command POST fails immediately | `RecoverFromCommandFailureAsync` sets `LastError` and refreshes | Medium | No transcript row; accepted command-result `session.error` likely hits the same gap. |
| Runtime action POST fails immediately | `RecoverFromCommandFailureAsync` sets `LastError` and refreshes | Low/medium | Actions can leave state/error weirdness if an accepted action later emits only `session.error`. |
| Abort/Stop fails | `RecoverFromCommandFailureAsync` sets `LastError`; state refresh may preserve unfinished prompt | High after restart | Stop needs a stale-turn recovery path when upstream is idle or when prompt id is unknown. |
| Restart/reattach after accepted prompt failure or cancellation | Restores transcript/session id, not local prompt markers | High | Latest user prompt without terminal assistant can block forever; Stop may be ineffective. |
| Snapshot/autosave import with `LastError` | `LastError` is assigned but notification omits `OpenCodeSessionChangeKind.Error` | Medium | More relevant to autosave/import UX than the exact Zellij shell-state path. |

## Recommended Fix Brainstorming Direction

No implementation is included in this plan. The likely repair should be runtime-level first, with control rendering and sample behavior following from normalized runtime facts.

### 1. Normalize terminal prompt-result errors

Add one internal runtime path for accepted prompt/result failures. It should handle at least `session.error` and any explicit non-busy status/error payload the sidecar emits. Desired effects:

- parse a safe, redacted user-visible error detail from common shapes such as `detail`, `error`, `message`, nested status message, or raw response body;
- set `LastError` and raise `OpenCodeSessionChangeKind.Error`;
- associate the failure with the active/latest submitted prompt when possible;
- mark that prompt as terminal failed/interrupted so `HasUnfinishedLatestUserTurn()` stops treating it as active;
- clear submitted-prompt handoff state;
- transition to a recoverable state, normally `Ready`, unless upstream still reports true busy/tool/approval state;
- capture a recoverable boundary/autosave after the failed turn is terminal;
- de-duplicate if upstream later supplies a real terminal assistant error message.
- avoid inventing a prompt failure when a `session.error` is session-matched but no active/latest unfinished prompt context exists; in that case prefer `LastError`/diagnostic visibility.

### 2. Make terminal errors transcript-visible

The user expects the error in the transcript, not only in the composer error card. Candidate designs to evaluate:

- internal synthetic assistant message with an `OpenCodeTextMessagePart` carrying safe metadata such as `source=runtime_prompt_error`, rendered by controls as an error/protocol block;
- a new internal transcript block kind generated from text-part metadata, without adding a new public message-part type;
- a public/core `OpenCodePromptErrorMessagePart` only if host-facing API value justifies public surface expansion.

Default bias: avoid public contract expansion unless necessary. A synthetic normalized message plus internal renderer styling may satisfy the UX while preserving existing host contracts.

Any runtime-owned error text inserted into transcript content must already be sanitized/redacted. Current snapshot sanitization covers `LastError` and text metadata, but normal user-visible text-part content is treated as workspace-private transcript content rather than OpenCodeAvalonia-owned safe status.

### 3. Add stale reattach/interrupted-turn recovery

On `ExistingSessionId` attach or any refresh where upstream status is idle and no process-local prompt handoff exists, classify a latest user prompt with no terminal assistant as stale/interrupted instead of live forever. Options:

- mark latest unfinished user turn as `interrupted`/`Previous run did not finish` and unlock Send;
- allow Stop to mark the latest unfinished user prompt cancelled/interrupted even when `_latestSubmittedPromptMessageId` is null and upstream is idle;
- expose Retry/New Conversation clearly while preserving transcript content;
- avoid a Zellij-only workaround because the issue belongs in runtime/control behavior.

Careful boundary: a newly submitted prompt can legitimately spend time in `Starting response`. Do not convert idle + no assistant into failure without an explicit `session.error`, restart/reattach stale classification, abort result, or a well-scoped timeout/watchdog decision.

### 4. Keep Zellij SampleHost sample-local behavior thin

Zellij should not invent runtime fallbacks. Reasonable sample-local improvements after runtime normalization:

- subscribe to `OpenCodeControl.ErrorRaised` only for sample-owned status/log visibility;
- keep exact session binding recovery but rely on runtime to classify stale prompt turns;
- add sample tests only around shell-state passing `ExistingSessionId` and not masking runtime failures.

Current Zellij `_statusText` is not enough by itself for operator-visible error feedback; any sample-local visibility pass must either route to an existing visible/log surface or avoid claiming a visible UX fix.

## Test Plan For Future Fix Work

Add tests before or with implementation. Suggested coverage:

1. Runtime fake-server test: accepted prompt followed by `session.error` containing the user's model/account `detail`; assert visible normalized error, `LastError`, `OpenCodeSessionChangeKind.Error`, `State=Ready`, Send unblocked, Stop not needed.
2. Runtime fake-server test: successful `/prompt_async` then `session.status`/idle with error-style payload and no assistant; assert same terminal failure behavior if sidecar supports that shape.
3. Runtime fake-server test: accepted same-id prompt plus failed POST should preserve the user prompt but no longer remain indefinitely `Running`; update the existing test that currently asserts `Running`/`Starting response`.
4. Runtime reattach test: `ExistingSessionId` refresh where transcript ends with user prompt, upstream status is idle, and no terminal assistant reply exists; assert the stale turn does not block new submissions forever.
5. Runtime cancel test: after reattach with unknown `_latestSubmittedPromptMessageId`, Stop/abort can mark the latest unfinished prompt interrupted or otherwise unlock the pane when upstream is idle.
6. Control rendering/headless test: prompt + terminal error renders an error row below the prompt and does not show only inline `Working ...`.
7. Projection test: terminal error rows are not hidden inside collapsed `Working` spans and are not suppressed as empty assistant protocol notices.
8. Composer tests: immediate submit failure still restores the draft; accepted terminal failure does not restore already-submitted text unexpectedly.
9. Command/shell tests: accepted `/command` or `!shell` result errors use the same terminal error normalization or otherwise return to Ready with visible feedback.
10. Snapshot/autosave/import test: terminal prompt error or stale interrupted-turn classification survives restart enough to avoid re-locking.
11. Queued refresh/reconciliation test: terminal error row and Ready/unblocked state survive the repair refresh that follows `session.error`.
12. Negative stale-turn test: a same-process newly submitted prompt with transient idle/no assistant remains in `Starting response` unless there is explicit terminal error, cancellation/abort result, or scoped reattach-stale classification.
13. Redaction/safety tests: `session.error` payloads with credential-adjacent strings are sanitized before `LastError`, transcript row, diagnostics, snapshot/autosave, or exported metadata.
14. Docs acceptance: update `docs/reference/transcript-projection.md` and `docs/reference/control-contract.md` when the terminal prompt-error rendering/lifecycle behavior changes.

Later implementation validation should include focused runtime/control tests first, then `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and matching slow risk groups. Likely risk groups to consider are `Risk=RuntimePolling` for SSE/status/idle changes, `Risk=TranscriptRendering` for transcript error rows, and `Risk=RuntimeSidecar` or explicit manual/live proof before claiming real sidecar/provider payload behavior.

## Acceptance Criteria For A Fix

- The user's unsupported-model/account failure displays a transcript-visible error after the submitted prompt.
- The pane does not remain in `Working ...` forever after a terminal prompt-result error.
- After restart/reattach, a failed or interrupted prior prompt does not permanently block Send, and Stop is either unnecessary or effective.
- Direct HTTP failures, accepted result failures, command/shell result failures, and projection/restart paths have tests.
- Runtime-owned error text is redacted/sanitized before it becomes `LastError`, transcript content, diagnostics, snapshot, or autosave data.
- A same-process transient idle/no-assistant window still preserves the intended `Starting response` behavior unless there is explicit terminal evidence or scoped reattach-stale recovery.
- Durable docs are updated for any changed transcript/control contract behavior.
- Product behavior remains fail-closed: no fake success message, no loss of accepted user prompt content, no dynamic sidecar/model compatibility promise.

## Open Questions And Current Defaults For Brainstorming

1. Should a terminal prompt-result error become a public normalized transcript message, or remain an internal synthetic presentation row? Current default: internal synthetic presentation/normalized row using existing contracts.
2. What exact visual treatment should match the expected pink/red error row without bloating transcript density? Current default: compact transcript error row using existing error resources, a short label, copyable safe text, and automation name.
3. For a reattached idle transcript ending in a user prompt with no terminal assistant and no explicit error, should the control show `Interrupted`, `Previous run did not finish`, or simply unlock with a retry affordance? Current default: neutral `Previous run did not finish`/interrupted row and unlock Send; avoid red provider-error styling without explicit error payload.
4. Should `Retry last turn` be available from recoverable prompt-result errors even when `State` is `Ready` and `LastError` is cleared by later refresh? Current default: do not add retry chrome to transcript rows; keep retry affordances in existing command/menu/composer surfaces unless implementation exposes a small existing-pattern control hook.
5. Which sidecar event payload shapes are canonical for provider/model failures: `session.error`, status `type=error`, assistant error message, or multiple variants? Current default: handle common safe shapes defensively; require live/current-sidecar proof before claiming exact provider payload support.

## Manual Blocker And Bypass Ledger

| Item | Status | Needed to close | Current handling |
| --- | --- | --- | --- |
| Live UI/app repro | Not run | Explicit authorization for Windows/Zellij UI launch and provider/model scenario | Investigation used user screenshots plus source/test evidence; no agent UI launch per repo policy. |
| Provider/account live proof | Not available in this task | Real provider account/model credentials and accepted manual QA checkpoint | Use fake-server/source tests for implementation; require manual/live proof only before claiming provider-specific runtime proof. |
| Sidecar payload canonicality | Open research input | Confirm actual upstream custom sidecar payload shape for this failure | Fix should handle common safe shapes and add diagnostics; avoid overfitting to one screenshot string. |
| Product UX decision | Resolved for this implementation | None for current scope | Conservative defaults were implemented as internal runtime-owned terminal transcript rows using existing contracts; later UX polish remains out of scope. |
| Implementation | Validated, uncommitted | User direction before commit/handoff | Runtime/control/docs changes are uncommitted in the task worktree per user instruction not to commit. |

After max-confidence review, no human-needed product decision blocks implementation if the conservative defaults above are accepted. The remaining blocker entries affect proof strength and later UX polish, not the ability to start a generic fix.

## Flat Done Ledger

- [x] status: done | owner: @build | scope: workflow | deliverable: task worktree created from `origin/dev` | verification: `git rev-parse --show-toplevel && git branch --show-current && git status --short` in the task worktree | blocker: none
- [x] status: done | owner: investigate lane 1 | scope: runtime prompt/error flow | deliverable: read-only report | verification: task/session `session-id-0781` | blocker: none
- [x] status: done | owner: investigate lane 2 | scope: transcript projection/rendering | deliverable: read-only report | verification: task/session `session-id-0780` | blocker: none
- [x] status: done | owner: investigate lane 3 | scope: Zellij restart/recovery | deliverable: read-only report | verification: task/session `session-id-0779` | blocker: none
- [x] status: done | owner: @build | scope: synthesis | deliverable: source/test evidence reviewed and consolidated | verification: this plan's Source Evidence and Blocking Inventory sections | blocker: none
- [x] status: done | owner: @build | scope: plan artifact | deliverable: Markdown investigation record with blocker ledger | verification: this file | blocker: none
- [x] status: done | owner: @build | scope: docs-only validation | deliverable: whitespace/conflict-marker checks | verification: `git diff --check`; `rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples -g "*.md"` | blocker: none
- [x] status: done | owner: max-confidence lane 1 | scope: runtime state machine | deliverable: read-only plan review | verification: task/session `session-id-0778` | blocker: none
- [x] status: done | owner: max-confidence lane 2 | scope: transcript UX/control contract | deliverable: read-only plan review | verification: task/session `session-id-0777` | blocker: none
- [x] status: done | owner: max-confidence lane 3 | scope: protocol/security | deliverable: read-only plan review | verification: task/session `session-id-0776` | blocker: none
- [x] status: done | owner: max-confidence lane 4 | scope: Zellij recovery/sample boundary | deliverable: read-only plan review | verification: task/session `session-id-0775` | blocker: none
- [x] status: done | owner: max-confidence lane 5 | scope: validation/proof | deliverable: read-only plan review | verification: task/session `session-id-0774` | blocker: none
- [x] status: done | owner: @build | scope: max-confidence synthesis | deliverable: defaults, no-human-decision status, validation refinements, and proof limitations incorporated | verification: this file | blocker: none
- [x] status: done | owner: @build | scope: runtime terminal error normalization | deliverable: explicit prompt-result error path sets sanitized `LastError`, raises `Error`, appends terminal transcript error row, clears prompt handoff, and unblocks state | verification: focused runtime tests added; validation log below | blocker: none
- [x] status: done | owner: @build | scope: stale reattach recovery | deliverable: existing-session idle unfinished latest user turn projects neutral interrupted row and unblocks submission without provider error | verification: focused runtime test added; validation log below | blocker: none
- [x] status: done | owner: @build | scope: control projection/rendering | deliverable: internal text-part metadata renders prompt error/interrupted rows and projection excludes terminal rows from `Working`/compaction hiding | verification: focused control projection test added; validation log below | blocker: none
- [x] status: done | owner: @build | scope: durable docs | deliverable: transcript projection, control contract, and current-state docs updated for terminal prompt-result behavior | verification: reviewed diff; validation log below | blocker: none
- [x] status: done | owner: @build | scope: focused validation | deliverable: runtime and control regression tests for terminal prompt-result recovery | verification: focused runtime/control test commands passed; validation log below | blocker: none
- [x] status: done | owner: @build | scope: solution validation | deliverable: build plus fast test suite | verification: `dotnet build OpenCodeAvalonia.sln` passed after clearing build-server PDB lock; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed | blocker: none
- [x] status: done | owner: @build | scope: risk validation | deliverable: touched slow risk groups executed | verification: `Risk=RuntimePolling` and `Risk=TranscriptRendering` passed | blocker: none
- [x] status: done | owner: @build | scope: blocking review fixes | deliverable: stale reattach classifier made one-shot, clean-reattach negative regression added, and stale product-decision ledger reconciled | verification: focused runtime tests passed; validation log below | blocker: none

## Validation Log

- passed: `git diff --check`.
- passed: `rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples -g "*.md"` returned no matches.
- not applicable: product build/tests, because this is an investigation-only documentation change and no product code, contracts, build/test files, runtime behavior, or sidecar expectations were changed.

- passed after max-confidence synthesis update: `git diff --check`.
- passed after max-confidence synthesis update: `rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples -g "*.md"` returned no matches.

- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~AcceptedPromptSessionErrorAddsSanitizedTerminalErrorAndUnblocksSubmission|FullyQualifiedName~ReattachedIdleUnfinishedLatestUserTurnAddsNeutralInterruptedRowAndUnblocksSubmission|FullyQualifiedName~AcceptedSameIdMessageSurvivesFailedPromptAsyncWithoutDuplicate"`.
- failed, then passed after `dotnet build-server shutdown`: `dotnet build OpenCodeAvalonia.sln`; initial failure was an Avalonia/generated PDB file lock in `OpenCodeAvalonia.ZellijSampleHost`, not a compile error.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectionKeepsRuntimeTerminalErrorRowsVisibleOutsideWorkingSpan"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed after final plan ledger update: `git diff --check`.
- passed after final plan ledger update: conflict-marker scan for Markdown files returned no matches.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- passed after blocking review fixes: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ReattachedIdleUnfinishedLatestUserTurnAddsNeutralInterruptedRowAndUnblocksSubmission|FullyQualifiedName~CleanReattachDoesNotClassifyLaterIdleUnfinishedTurnAsInterrupted"`.
- passed after blocking review fixes: `git diff --check`.
- passed after blocking review fixes: conflict-marker scan for `plans/*.md` returned no matches.
