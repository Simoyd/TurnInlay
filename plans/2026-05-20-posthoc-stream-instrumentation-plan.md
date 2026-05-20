# Post-Hoc Stream Instrumentation Plan

Date: 2026-05-20

Branch: `ai/posthoc-stream-instrumentation-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-posthoc-stream-instrumentation-plan`

Status: planned; docs-only validation passed; local handoff is the task-branch commit containing this plan. No product implementation is included in this task.

## Goal

Design metadata-only diagnostics that automatically capture the short send/stream/settle window so a human can inspect evidence after streaming completes. The design must not depend on attaching during a 3-5 second response and must distinguish, as far as the available process boundaries allow, between provider/sidecar cadence, runtime receive/apply/refresh delays, and Avalonia control presentation delays.

## Problem Statement

The current live diagnostic flow requires fetching a snapshot while a stream is active. That is not viable when the visible operation completes in a few seconds. The latest live attempt proved DebugHost diagnostics are reachable after `debug-windows.cmd`, but the captured snapshot contained `0` `message.part.delta` and `0` `stream-delta` records, so it could not answer whether chunking came from the sidecar/provider, runtime, refresh reconciliation, or UI presentation.

## Planning Evidence

- Prior implementation landed minimal streaming diagnostics and DebugHost snapshot export, but those diagnostics are bounded live rings and not retained as completed operation windows.
- Runtime diagnostics currently capture selected runtime events and refreshes, but lack submit/run operation IDs, transport attempt timing, POST route timing, refresh lock/wait timing, and durable post-completion windows.
- DebugHost diagnostics currently capture only the state at request time; they do not retain the last completed send/response window or expose a window list/latest-window endpoint.
- Control diagnostics currently capture coarse session sync events, but not dispatcher queue latency, projection/render costs, markdown/cache counters, layout timing, or correlation from runtime notification to control render operation.
- Runtime-only timing cannot prove provider generation time separately from sidecar buffering. Provider-vs-sidecar separation needs sidecar-emitted metadata timestamps/counters; absent that, runtime can only prove when this process received sidecar events.

## Xhigh Review Lanes

| Lane | Agent session | Scope | Synthesis |
| --- | --- | --- | --- |
| Runtime capture | `session-id-0967` | Runtime, sidecar/SSE, submit, refresh, correlation IDs | Add bounded metadata-only latency trace windows opened automatically around submit/stream and closed after idle/settle; include transport, POST, SSE, delta, notify, and refresh milestones. |
| DebugHost retention/export | `session-id-0966` | DebugHost endpoint, retained windows, operator workflow, redaction | Add DebugHost in-memory completed-window retention and endpoints such as latest/current/by-id; capture checkpoints during the run so export after completion is sufficient. |
| Control correlation | `session-id-0965` | Avalonia control sync, rendering, dispatcher, layout, runtime-to-control correlation | Add metadata-only presentation events with sync operation IDs, dispatcher latency, projection/render/cache counters, and layout timing correlated to runtime notification causes. |

## Design Principles

- Capture automatically during the operation; export after completion.
- Store metadata by default, not prompt text, model output text, tool inputs, raw SSE payloads, bearer tokens, sidecar credentials, workspace paths, or sensitive run targets.
- Use `DateTimeOffset.UtcNow` for human-readable ordering and monotonic ticks for duration math inside the process.
- Correlate events with local diagnostic IDs rather than raw content.
- Keep the DebugHost UX diagnostic-only. Do not make DebugHost a canonical product shell or expose managed sidecar endpoint/auth/process internals as public product API.
- Preserve transcript truth. Diagnostics can explain cadence but must not fabricate streaming semantics.
- Keep all rings bounded and include overflow/drop counters so high-frequency streams cannot silently erase evidence.

## Proposed Architecture

### 1. Runtime Latency Trace Windows

Add an internal metadata-only runtime trace recorder, enabled through existing diagnostics, that retains a small rolling prelude and the last completed operation windows.

Open a trace window automatically when any of these occur:

- `SubmitAsync` accepts a prompt.
- A runtime command starts a send-like operation.
- A busy/streaming/session event arrives without an active submit window.

Close the window after terminal idle/fault/cancel plus a short quiet period with no queued refresh, or after a hard timeout. Retain the current window plus the last N completed windows, with FIFO eviction and explicit overflow counters.

Record these milestone families:

- submit accepted, optimistic message applied, `prompt_async` POST start/end/error/status/duration, refresh queued from submit, polling started;
- SSE/global transport connect, headers, frame receipt, parsed event receipt, heartbeat, disconnect, reconnect/fallback, subscriber dispatch start/end;
- runtime match/filter decisions, live apply start/end, stream delta applied/rejected, delta length, pending character counts, transcript notify emitted/suppressed;
- refresh queue/coalesce/dequeue, lock wait, route start/end/status/counts, merge start/end, stale refresh discard, message/work-boundary counts before/after.

Required correlation fields:

- `operationId`, `runtimeInstanceId`, `sessionId`, `promptMessageId`, `messageId`, `partId`;
- `eventStreamGeneration`, `streamAttemptId`, `globalHubSequence`, `sseEventSequence`;
- `refreshGeneration`, `refreshId`, `httpRequestId`, runtime diagnostic sequence;
- counters for received frames, parsed events, ignored events, matched events, applied/rejected deltas, emitted notifications, queued/coalesced/completed/failed refreshes, and dropped trace records.

### 2. DebugHost Retained Diagnostic Windows

Keep existing live snapshot endpoints unchanged. Add a DebugHost-only retained-window layer that captures snapshots/checkpoints automatically while diagnostics are enabled.

Default retention:

- current in-progress window;
- last `5` completed windows;
- memory-only, process-local, cleared on process exit;
- default redaction applied at capture time, not only export time.

Suggested endpoints:

- `GET /debug/diagnostic-windows` returns retained window metadata;
- `GET /debug/diagnostic-windows/latest` returns the last completed window;
- `GET /debug/diagnostic-windows/current` returns the in-progress window or `404`;
- `GET /debug/diagnostic-windows/{windowId}` returns a retained window by ID.

Suggested payload fields:

- `schemaVersion`, `windowId`, `sequence`, `status`, `trigger`;
- `startedAtUtc`, `completedAtUtc`, `settledAtUtc`, `durationMs`;
- `sessionId`, redaction metadata, retention/overflow metadata;
- operator markers, checkpoints, merged runtime/control timeline, derived metrics, notices.

Suggested checkpoints:

- `post-submit`;
- `busy-start`;
- periodic `stream-sample` every roughly `250-500ms` while busy;
- `completion-immediate`;
- `completion-settled` after roughly `750ms`.

Operator workflow:

1. Launch DebugHost with diagnostics enabled.
2. Optionally mark the next send before a suspicious prompt.
3. Send normally; no action is needed during streaming.
4. After completion, copy the last response window or fetch `/debug/diagnostic-windows/latest`.
5. If the issue is noticed after completion, attach a predefined marker to the latest retained window before export.

### 3. Control Presentation Timeline

Add a metadata-only `PresentationEvents` ring to `OpenCodeControlDiagnosticSnapshot`, alongside existing `SyncEvents`.

Record a `controlSyncOperationId` when a sync is first queued and attach coalesced causes through dispatcher, projection, render application, collection mutation, layout, and scroll-follow phases.

Record phase events such as:

- `session-changed`, `sync-queued`, `dispatcher-posted`, `dispatcher-flush-start`;
- `sync-start`, `projection-start`, `projection-complete`;
- `render-apply-start`, `render-apply-complete`, `sync-complete`;
- `collection-changed`, `layout-updated`, `auto-follow-posted`, `auto-follow-complete`.

Capture only metadata:

- session id, change kind, sync scope, runtime notification sequence/cause sequences;
- message count, view row count, work-boundary count, tail message id, part id where known;
- text lengths/hashes only when allowed, part counts, markdown/code/cache counters;
- dispatcher latency, sync duration, projection duration, render apply duration, layout latency, thread id, UI-thread flag.

Derived analysis should compute:

- runtime delta receive to runtime apply;
- runtime apply to runtime notify;
- runtime notify to control handler;
- control handler to dispatcher flush;
- dispatcher flush to sync complete;
- sync complete to collection/layout;
- layout to auto-follow completion.

### 4. Post-Hoc Analysis Output

Each retained window should include derived, content-safe conclusions where possible:

- Sidecar/provider cadence likely: sidecar/SSE events arrive at coarse intervals with large delta lengths or message updates.
- Runtime issue likely: sidecar/SSE events arrive quickly but runtime apply/notify or refresh merge is sparse or blocked.
- Refresh issue likely: deltas absent or incomplete while refresh routes update messages at coarse intervals, with route/lock/coalescing timings showing the gap.
- Control issue likely: runtime notifications are quick but dispatcher/projection/render/layout events lag or coalesce excessively.
- Insufficient sidecar/provider proof: runtime has only receive timestamps; provider generation time remains unknown unless sidecar supplies metadata timestamps.

## Redaction Policy

Default retained exports must use safe redaction:

- `includeText=false`;
- `includeToolInputs=false`;
- `includePaths=false`;
- `includeFileNames=false` for retained exports unless explicitly enabled;
- `includeRawPayload=false`;
- `includeRunTarget=false` for provider/model/agent identifiers unless explicitly enabled;
- never export bearer tokens, generated sidecar credentials, raw prompt text, raw model output, or raw `message.part.delta` payloads.

If text previews are ever needed for a diagnostic run, the operator should opt in before capture. Post-hoc exports should not reveal text that was not retained.

## Implementation Sequence

1. Add runtime trace-window data model, bounded recorder, operation IDs, and export shape behind existing internal diagnostics.
2. Instrument submit, POST, SSE/global event handling, delta apply/reject, notify, refresh queue/dequeue/route/merge, close/timeout, and overflow counters.
3. Add DebugHost retained-window recorder and endpoints, preserving existing live snapshot endpoints.
4. Add safe capture-time redaction defaults, retained-window metadata list/latest/current/by-id, and operator marker support.
5. Add control `PresentationEvents`, sync operation IDs, dispatcher timing, projection/render/cache counters, and layout/scroll-follow timing.
6. Add derived analysis summaries to retained windows.
7. Update docs/playbooks for the new post-hoc DebugHost diagnostic workflow after implementation.

## Validation Plan

- Runtime tests proving trace windows open on submit, record POST/SSE/delta/refresh milestones, close after settle, retain bounded history, and never contain raw prompt/model text.
- Runtime fake-server tests proving fast SSE arrival with delayed refresh is distinguishable from delayed SSE arrival.
- Shared-sidecar/global-event tests proving heartbeat, envelope sequence, directory/session filtering, dispatch, reconnect/fallback, and raw payload omission are recorded.
- DebugHost tests for auth/method rejection on new endpoints, latest/current/by-id/list behavior, retention eviction, default redaction, marker behavior, and post-completion retrieval.
- Control tests for off-thread `Changed` dispatch latency, coalesced cause tracking, projection/render/cache counters, layout timing, and bounded `PresentationEvents` retention.
- Integration-style fake-server test proving a completed fast stream can be exported after completion with enough metadata to classify the bottleneck.
- Live current-RID custom-sidecar proof remains a separate validation step for real provider/sidecar cadence claims.

## Out Of Scope For This Plan

- No product code implementation in this docs-only task.
- No raw prompt/model-output logging by default.
- No typewriter smoothing or synthetic streaming behavior.
- No event replay protocol, persisted SSE cursor, `Last-Event-ID`, or durable stream log.
- No dynamic sidecar negotiation, official sidecar support, or ambient sidecar acceptance.
- No Zellij SampleHost diagnostics endpoint unless a separate task promotes that need.
- No public telemetry/observability API commitment for host apps.

## Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`.
- [x] Dispatched three read-only xhigh investigate lanes for runtime, DebugHost, and control/presentation planning.
- [x] Synthesized agent findings into this dated plan.
- [x] Run docs-only validation.
- [x] Prepare local task-branch handoff commit.

## Validation Ledger

- passed: `git diff --check`.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- not applicable: product build/tests for this task unless the plan/index docs edit changes product code, runtime behavior, build files, or public contracts.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Post-hoc live proof | Proving real provider/sidecar/runtime/control cadence after implementation | Run DebugHost with the future retained-window instrumentation and export the last completed window after a real response | The instrumentation is only planned in this task and live Windows/provider proof requires a future run | Plan for after-the-fact retained windows now; do not claim live proof until implementation and capture happen | User explicitly requested planning first | Deferred, not a blocker for this plan | Implement instrumentation in a later task, then run DebugHost and inspect `/debug/diagnostic-windows/latest` |
| Provider-vs-sidecar split | Separating provider generation cadence from sidecar buffering | Sidecar-emitted metadata timestamps/counters or accepted narrower claim | Runtime can only observe when events reach this process | Treat runtime receive cadence as sidecar/client cadence unless sidecar metadata is added | Not yet decided | Open design constraint | During implementation planning, decide whether sidecar metadata is needed for the desired proof level |
