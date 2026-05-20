# Post-Hoc Stream Instrumentation Plan

Date: 2026-05-20

Branch: `ai/posthoc-stream-instrumentation-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-posthoc-stream-instrumentation-plan`

Status: latest diagnostics refinement is implemented and committed in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan` on `ai/stream-root-diagnostics-plan`; upstream aggregate diagnostics are committed and pushed to `origin/avalonia/stream-root-diagnostics` at `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`; live DebugHost rerun/proof remains explicitly out of scope for this lane.

## Goal

Design metadata-only diagnostics that automatically capture the short send/stream/settle window so a human can inspect evidence after streaming completes. The design must not depend on attaching during a 3-5 second response and must distinguish, as far as the available process boundaries allow, between sidecar/client receive cadence, runtime receive/apply/refresh delays, and Avalonia control presentation delays. Provider generation timing is not claimed unless a later sidecar/provider metadata seam is explicitly implemented and proven.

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
| Max-confidence product/scope | `session-id-0960` | User outcome and scope boundary | Keep post-hoc windows as the user-facing answer, narrow claims to sidecar/client receive cadence, avoid public telemetry, and split the first implementation slice from rich follow-ups. |
| Max-confidence architecture/API | `session-id-0959` | Runtime/control/DebugHost integration and API boundaries | Keep DTOs internal or DebugHost-owned, preserve GET-only loopback diagnostics, avoid public session-event contract changes, and ensure retained window reads do not capture fresh live snapshots. |
| Max-confidence feasibility | `session-id-0958` | Sequencing and hidden coupling | Treat full Runtime+DebugHost+Controls+derived analysis as too broad for one safe slice; implement runtime trace windows plus DebugHost retained export first. |
| Max-confidence privacy | `session-id-0957` | Redaction, retention, export safety | Apply redaction at capture time, avoid retaining raw snapshot/log payloads, disable stable text hashes by default, cap bytes/checkpoints, and add canary leak tests. |
| Max-confidence validation | `session-id-0956` | Acceptance criteria and proof quality | Require after-completion evidence from `/debug/diagnostic-windows/latest`, add a bottleneck acceptance matrix, and keep live sidecar proof separate from fake-server classifier tests. |

## Max-Confidence Synthesis

The review found no human-needed decision for a conservative implementation. The safe default is to implement a first slice that proves post-hoc capture for OpenCodeAvalonia's local pipeline without claiming provider-generation timing.

Default decisions after review:

- First implementation slice: runtime trace windows plus DebugHost retained-window export, capture-time redaction, overflow counters, and post-completion retrieval tests.
- Follow-up slice: control presentation/render/layout timing only if the first slice cannot classify the bottleneck or points at UI latency.
- Deferred unless explicitly promoted: sidecar/provider timestamp metadata for hard provider-vs-sidecar separation.
- DebugHost diagnostics remain GET-only/read-only over HTTP. Marker support is UI-local only or deferred; no mutating marker endpoint is part of the default plan.
- Retained-window endpoints return stored windows. They must not call the live snapshot capture path before selecting `/latest`, `/current`, or by-ID results.
- Retained windows store sanitized DTOs, not raw `OpenCodeControlDiagnosticSnapshot` or runtime raw-payload ring objects.
- Default retained exports omit raw text, tool inputs, paths, file names, run-target/provider/model/agent identifiers, raw payloads, stable content hashes, DebugHost prompt-log text, sidecar endpoint/port/PID/path/lease/env details, headers, auth values, and request bodies.

Residual human decisions only become necessary if the requested proof level changes to require provider-generation timing separate from sidecar buffering, or if HTTP-based marker mutation is explicitly desired.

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

Retained windows must be stored as dedicated sanitized DTOs. Do not retain existing live snapshot objects wholesale, because current live/debug shapes can include fields that are not safe for post-hoc retention by default, such as stable text hashes, file names, current run-target metadata, raw payload rings, or DebugHost log text.

Suggested endpoints:

- `GET /debug/diagnostic-windows` returns retained window metadata;
- `GET /debug/diagnostic-windows/latest` returns the last completed window;
- `GET /debug/diagnostic-windows/current` returns the in-progress window or `404`;
- `GET /debug/diagnostic-windows/{windowId}` returns a retained window by ID.

These retained-window endpoints should return already stored windows and must not capture a fresh live snapshot as a side effect of the read. They should keep the existing DebugHost diagnostics posture: loopback-only, bearer-token-gated, `GET`-only, and `Cache-Control: no-store`.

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
5. If the issue is noticed after completion, use a local DebugHost UI-only predefined marker if implemented. Do not add HTTP marker mutation unless a later task explicitly changes the current read-only diagnostics posture.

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

- Sidecar/client receive cadence likely: sidecar/SSE events arrive at coarse intervals with large delta lengths or message updates. Provider generation timing remains unknown without sidecar/provider metadata.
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
- `includeStableTextHashes=false` unless explicitly enabled before capture;
- never export bearer tokens, generated sidecar credentials, raw prompt text, raw model output, raw `message.part.delta` payloads, HTTP header values, auth values, request bodies, sidecar endpoint/port/PID/path/lease/env details, or DebugHost submitted-prompt log text.

If text previews are ever needed for a diagnostic run, the operator should opt in before capture. Post-hoc exports should not reveal text that was not retained.

## Implementation Sequence

1. First slice: add runtime trace-window data model, bounded recorder, operation IDs, export shape, capture-time-safe sanitized DTOs, overflow/byte/checkpoint caps, and post-completion close/timeout behavior behind existing internal diagnostics.
2. First slice: instrument submit, POST timing, SSE/global event receipt metadata, delta apply/reject, notify, refresh queue/dequeue/route/merge, close/timeout, and overflow counters. Store normalized route/method/status/duration/request IDs, not header values, endpoint URIs, auth, request bodies, or sidecar internals.
3. First slice: add DebugHost retained-window recorder and GET-only endpoints, preserving existing live snapshot endpoints and ensuring retained-window reads do not trigger fresh live capture.
4. First slice: add safe capture-time redaction defaults, retained-window metadata list/latest/current/by-id, leak canary tests, and post-completion export workflow.
5. Follow-up slice if needed: add control `PresentationEvents`, sync operation IDs, dispatcher timing, projection/render/cache counters, layout/scroll-follow timing, and internal runtime notification correlation without widening public contracts.
6. Follow-up slice if useful: add derived analysis summaries to retained windows after raw evidence capture is reliable.
7. Update docs/playbooks for the new post-hoc DebugHost diagnostic workflow after implementation.

## Validation Plan

- Runtime tests proving trace windows open on submit, record POST/SSE/delta/refresh milestones, close after settle, retain bounded history, and never contain raw prompt/model text.
- Runtime fake-server tests proving fast SSE arrival with delayed refresh is distinguishable from delayed SSE arrival.
- Shared-sidecar/global-event tests proving heartbeat, envelope sequence, directory/session filtering, dispatch, reconnect/fallback, and raw payload omission are recorded.
- DebugHost tests for auth/method rejection on new endpoints, latest/current/by-id/list behavior, retention eviction, default redaction, marker behavior, and post-completion retrieval.
- Control tests for off-thread `Changed` dispatch latency, coalesced cause tracking, projection/render/cache counters, layout timing, and bounded `PresentationEvents` retention.
- Integration-style fake-server test proving a completed fast stream can be exported after completion with enough metadata to classify the bottleneck.
- Live current-RID custom-sidecar proof remains a separate validation step for real provider/sidecar cadence claims.

Acceptance matrix for future implementation:

| Scenario | Required after-completion evidence |
| --- | --- |
| Coarse sidecar/client receive cadence | `/debug/diagnostic-windows/latest` shows coarse SSE/event receipt intervals with large delta/message-update lengths and no later local bottleneck. |
| Fast SSE with delayed runtime apply/notify | Stored window shows fast receipt intervals but delayed apply/notify milestones. |
| Fast runtime notify with delayed control presentation | Stored window shows fast runtime notify milestones and delayed control dispatcher/projection/render/layout events. |
| Refresh-only coarse updates | Stored window shows no usable deltas, but refresh route/merge updates message metadata at coarse intervals. |
| Overflow/high-frequency stream | Stored window keeps aggregate counters and explicit overflow/drop records instead of silently losing the window. |
| Cancel/fault/timeout | Stored window closes with terminal status and enough milestones to explain partial evidence. |
| Cross-session ignored events | Stored window records ignored/mismatched event counts without content and without contaminating the active session window. |

## Out Of Scope For This Implementation Slice

- Sidecar/provider timestamp metadata, public telemetry APIs, HTTP marker mutation, typewriter smoothing, Zellij diagnostics, dynamic sidecar negotiation, official sidecar support, and ambient sidecar acceptance remain out of scope. Control render-apply and tail-layout metadata is now included only as bounded diagnostics; UI rendering behavior, cadence, and throttles are unchanged.
- No raw prompt/model-output logging by default.
- No event replay protocol, persisted SSE cursor, `Last-Event-ID`, or durable stream log.
- No public telemetry/observability API commitment for host apps.

## Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`.
- [x] Dispatched three read-only xhigh investigate lanes for runtime, DebugHost, and control/presentation planning.
- [x] Synthesized agent findings into this dated plan.
- [x] Run docs-only validation.
- [x] Prepare local task-branch handoff commit.
- [x] Loaded `max-confidence` skill after user request.
- [x] Dispatched five additional read-only xhigh investigate lanes for product scope, architecture/API fit, feasibility/sequencing, privacy/redaction, and validation/proof quality.
- [x] Synthesized max-confidence defaults and sharpened implementation slicing, redaction, endpoint, and acceptance guidance.
- [x] Rerun docs-only validation after max-confidence update.
- [x] Prepare local task-branch handoff commit for max-confidence update.
- [x] Implement runtime metadata-only trace windows for submit, prompt POST timing, SSE/event receipt, stream deltas, notifications, refreshes, and settle/completion retention.
- [x] Implement DebugHost retained-window GET endpoints for list, export, latest, current, and by-id reads without invoking live snapshot capture.
- [x] Apply capture-time sanitized retained-window DTOs that omit prompt/model text, tool inputs, paths/file names, raw payloads, run target/provider/model/agent identifiers, stable text hashes, auth/header/request bodies, and sidecar internals.
- [x] Add focused runtime tests for post-completion retrieval, retention eviction, redaction canaries, and a fake fast stream/refresh trace.
- [x] Add focused DebugHost tests for retained-window endpoint auth/read-only behavior, no-live-capture reads, list/latest/current/by-id/export behavior, retention metadata, and redaction canaries.
- [x] Update DebugHost diagnostics playbook for post-hoc retained-window workflow and endpoints.
- [x] Fix post-review runtime settle behavior so terminal refresh completion leaves the window open through the final `NotifyChanged`, then retains it after a quiet settle interval or hard settle timeout.
- [x] Add hard-timeout proof for noisy completed windows and final-notification proof inside retained completed windows.
- [x] Normalize and cap retained runtime diagnostic string metadata from sidecar/SSE events and refresh errors.
- [x] Strengthen runtime retained-window canaries to cover prompt and delta text, tool-input/request-body/path/file-name/auth/header-like values, sidecar internals, agent/run-target identifiers, provider/model identifiers, and stable text hashes as applicable to stored retained windows.
- [x] Strengthen DebugHost retained-window endpoint canaries by seeding the fixture with sensitive text-like metadata and sanitizing default endpoint/export responses before serialization.
- [x] Fix remaining review failure so a new submit first settles/retains an already terminal current trace window instead of overwriting its `completed`, `failed`, or `cancelled` status with `superseded`.
- [x] Triaged transient full-suite autosave timeout and found no reproducible evidence that current diagnostics changes affected autosave/snapshot timing or test isolation.
- [x] Added upstream retention-proof aggregate `stageSummaries` with bounded stage/action/event/shape/route/correlation keys, timing/count/length ranges, and explicit summary-overflow counters.
- [x] Committed and pushed upstream branch `origin/avalonia/stream-root-diagnostics` at `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`.
- [x] Updated the parent submodule gitlink and resolver expected fork commit to `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`.
- [x] Updated parent runtime consumption so upstream stage summaries and SSE receive summaries/classifications use aggregate counters instead of retained raw events.
- [x] Added control render-apply/fingerprint/tail-bounds diagnostics through existing presentation events.
- [x] Updated DebugHost diagnostics playbook and current-state docs for aggregate/render diagnostics and the remaining live-rerun requirement.

## Validation Ledger

- passed: `git diff --check`.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- passed: max-confidence update rerun `git diff --check`.
- passed: max-confidence update rerun conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- passed: focused runtime trace-window tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceWindows"`.
- passed: focused DebugHost retained-window endpoint test via `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`.
- passed: implementation `git diff --check`.
- passed: exact rerun of transient Avalonia headless failure via `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SessionMenuConstrainsToolbarDetailContentToFlyoutWidth"`.
- passed: fast suite via `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: post-review focused runtime trace-window tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceWindows"`.
- passed: post-review focused runtime diagnostics tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Diagnostics"`.
- passed: post-review focused DebugHost retained-window endpoint test via `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`.
- passed: post-review `git diff --check`.
- passed: post-review conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in code/docs/project/json files found no matches.
- passed: post-review fast suite via `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: final lifecycle tweak rerun focused runtime trace-window tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceWindows"`.
- passed: final lifecycle tweak rerun `git diff --check`.
- passed: final lifecycle tweak rerun fast suite via `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: strengthened DebugHost canary rerun focused retained-window endpoint test via `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`.
- passed: strengthened DebugHost canary rerun `git diff --check`.
- passed: strengthened DebugHost canary rerun fast suite via `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: remaining review-failure focused runtime trace-window tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceWindows"`.
- passed: remaining review-failure focused DebugHost retained-window endpoint test via `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`.
- passed: remaining review-failure `git diff --check`.
- passed: autosave timeout triage exact rerun via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.LatestAutosaveRestoresIntoFreshSessionFromStorageRoot" --logger "console;verbosity=minimal"` with 1/1 passed.
- passed: autosave timeout triage neighboring autosave tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.AutosaveDisabledMeansNoAutomaticWrites|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.AutosaveEnabledWritesAtRecoverableBoundariesOnly|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.LatestAutosaveRestoresIntoFreshSessionFromStorageRoot|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.StartupCanSkipLatestAutosaveRestoreWhileKeepingPersistenceEnabled|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.CorruptedLatestAutosaveFallsBackToOlderValidSnapshot|FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.AutosaveRetentionAppliesAcrossSessionDirectories" --logger "console;verbosity=minimal"` with 6/6 passed.
- passed: autosave timeout triage focused diagnostics validation via `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~Diagnostics" --logger "console;verbosity=minimal"` with matching Runtime, Controls, and DebugHost diagnostics tests passed.
- passed: autosave timeout triage stress rerun exact failing test 10 consecutive times with `--no-build`; all 10/10 runs passed.
- passed: autosave timeout triage runtime fast tests via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow" --logger "console;verbosity=minimal"` with 250/250 passed.
- passed: autosave timeout triage `git diff --check`.
- passed: autosave timeout triage full fast-suite rerun via `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" --logger "console;verbosity=minimal"` with Core 15/15, Runtime 250/250, Controls 197/197, DebugHost 21/21, and ZellijSampleHost 60/60 passed.
- passed: autosave timeout triage post-ledger `git diff --check`.
- blocked: initial upstream focused test from submodule root via `bun test packages/opencode/test/diagnostic/stream.test.ts` refused to run from the repository root because upstream config points root test scans at `do-not-run-tests-from-root`; reran from `packages/opencode`.
- passed: upstream focused diagnostic tests via `bun test test/diagnostic/stream.test.ts` from `upstream/opencode/packages/opencode` with 8/8 passed.
- passed: upstream pre-push hook `bun turbo typecheck` during `git push origin avalonia/stream-root-diagnostics`; 13/13 typecheck tasks succeeded. Warning only: Bun `1.3.14` differs from expected `1.3.13`.
- passed: focused runtime aggregate diagnostics via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceDeltaReceiveStateUsesAggregatesWhenRawEventsDrop|FullyQualifiedName~DiagnosticEventLossTreeUsesUpstreamAggregateSummariesWhenRawEventsOverflow"`; 2/2 passed.
- passed: focused control render diagnostics via `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~DiagnosticsCapturePresentationAndTranscriptScrollCheckpoints"`; 1/1 passed.
- passed after parent commit `440fc4b`: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; Core 15/15, Runtime 289/289, Controls 213/213, DebugHost 22/22, ZellijSampleHost 60/60 passed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Post-hoc live proof | Proving real provider/sidecar/runtime/control cadence after implementation | Run DebugHost with retained-window instrumentation and export the last completed window after a real response | Live Windows/provider proof requires an operator/provider run outside this implementation slice | Implemented retained windows with fake-server and endpoint proof; do not claim real provider cadence until live capture happens | User requested first implementation slice only | Deferred, not a blocker for this slice | Run DebugHost and inspect `/debug/diagnostic-windows/latest` after a real response |
| Latest diagnostics live rerun | Proving the new upstream aggregate summaries and control render diagnostics in a real DebugHost/provider run | Run DebugHost with diagnostics enabled against the selected current-RID custom sidecar and export `/debug/diagnostic-windows/latest` after a real streamed response | User explicitly scoped live DebugHost rerun/proof out of this implementation lane | Implement source/tests/docs now; report live proof as the exact next action | User marked live rerun out of scope | Deferred, not a blocker for this lane | Run `debug-windows.cmd`, send a streaming prompt, then fetch/copy `/debug/diagnostic-windows/latest` |
| Provider-vs-sidecar split | Separating provider generation cadence from sidecar buffering | Sidecar-emitted metadata timestamps/counters or accepted narrower claim | Runtime can only observe when events reach this process | Treat runtime receive cadence as sidecar/client cadence unless sidecar metadata is added | Not yet decided | Open design constraint | During implementation planning, decide whether sidecar metadata is needed for the desired proof level |
| HTTP marker mutation | Attaching markers after completion without weakening the current read-only diagnostics posture | Explicit decision to add mutating diagnostic endpoints if UI-local markers are insufficient | Current DebugHost diagnostics are GET-only/read-only and tests cover non-GET rejection | Default to UI-local predefined markers or defer marker support | Not requested | Deferred, not a blocker for post-hoc capture | Do not add marker POST/PUT endpoints in the first implementation slice |
