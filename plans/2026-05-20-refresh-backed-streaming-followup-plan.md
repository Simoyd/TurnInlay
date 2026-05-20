# Refresh-Backed Streaming Follow-Up Plan

Date: 2026-05-20

Branch: `ai/refresh-stream-followup-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-refresh-stream-followup-plan`

Status: max-confidence reviewed for diagnostics-only steps 1-3; smoothing/typewriter/presentation workarounds are explicitly rejected.

## Goal

Identify the real OpenCodeAvalonia streaming/parity gap versus the OpenCode CLI by adding metadata-only diagnostics for the runtime/SSE/refresh path. The goal is root-cause evidence, not a presentation workaround.

## Live Evidence Captured

Source: DebugHost retained diagnostic window fetched after the user completed a real scenario through `/debug/diagnostic-windows/latest`.

Redaction state: metadata-only; no raw prompt text, model output text, tool inputs, paths, file names, raw payloads, provider/model/agent identifiers, auth/header/request-body values, or sidecar internals were requested or used.

Window summary:

- Window id: `rtw-1`.
- Status: `completed`.
- Duration: about `29.0s`.
- Retained events: `102`.
- Dropped retained events: `0`.
- Completed retained windows: `1`.

Cadence summary:

- SSE events received by the session diagnostics: `1`, only `server.connected`.
- Streaming deltas applied: `0`.
- Refresh starts/completes: `18` / `18`.
- Runtime notifications: `19`.
- State changes: `19`.
- Refresh duration median: about `1.38s`; range about `1.31s` to `1.94s`.
- Refresh completion gap median: about `1.63s`; range about `1.37s` to `1.68s`.
- Runtime notification gap median: about `1.63s`; range about `1.37s` to `1.94s`.

Evidence conclusion:

- The observed user-visible cadence was not true applied-delta streaming.
- The UI was updated from repeated transcript refreshes about every `1.4s` to `1.7s`.
- The retained window does not prove the sidecar emitted only one raw event. It proves only that one event reached the current session diagnostics.
- Provider generation timing is still not distinguishable from sidecar buffering without sidecar-side metadata.

## User Decision

Hard no on smoothing/typewriter/presentation workaround. OpenCode CLI streams correctly, so the product direction is to find and fix the real OpenCodeAvalonia runtime/sidecar/SSE gap. Do not ask about smoothing again unless the user explicitly reopens it.

## Max-Confidence Review Round For Steps 1-3

Requested review lanes: four read-only investigate/xhigh agents under `max-confidence`.

Lanes:

- Runtime architecture and implementation seams: task `session-id-0945`.
- SSE/OpenCode CLI parity and event receive path: task `session-id-0944`.
- Validation, proof quality, and redaction: task `session-id-0943`.
- Product scope and sequencing after hard-no smoothing: task `session-id-0942`.

Synthesis:

- Steps 1-3 are the right next slice before choosing the real streaming fix.
- The slice must be diagnostics-only: internal runtime retained-window DTOs plus DebugHost proof JSON, no public telemetry/host contract widening, no sidecar protocol change, and no behavior workaround.
- SSE receive-path diagnostics are mandatory, not optional. Without global-hub/pre-filter diagnostics, `server.connected` as the only session-level event cannot distinguish “sidecar emitted no deltas” from “OpenCodeAvalonia filtered/dropped them before the session handler.”
- The plan needs three independent labels: output source, cadence limiter, and delta receive state.
- Per-refresh diagnostics should be compact summaries with overflow counters, not high-volume route start/end events that can evict the retained evidence.
- Text-growth metadata must distinguish assistant answer text from reasoning/activity/tool/work-boundary changes.
- Live DebugHost retained-window proof is required before claiming the actual scenario root cause or CLI parity status. Fake-server tests prove mechanics only.

Human-needed decisions from review:

- None for the diagnostics implementation slice.

## Revised Direction

The next implementation should answer:

> Did OpenCodeAvalonia fail to receive/apply streaming events, or did it receive only refresh-backed authoritative text growth; and if refresh-backed, where did the cadence go: queue/debounce/poll, locks, route response, merge/apply, notification dispatch, or unknown sidecar/provider behavior?

Do not chase control render/layout until this evidence points there. Do not claim provider generation cadence from runtime-only evidence.

## Scope: Steps 1-3 Only

### Step 1: Per-Refresh Correlation And Critical-Path Timing

Add compact per-refresh summaries to runtime retained trace windows. Each refresh attempt needs a correlation id/sequence and enough timing to reconstruct the critical path:

- queued-at time, started-at time, completed-at time, failed/cancelled state, and wall duration;
- refresh source: submit, poll tick, queued refresh, SSE event, state transition, manual refresh, reconciliation, or unknown;
- direct poll versus queued refresh;
- coalesced refresh count and debounce wait;
- previous refresh completion gap;
- `_refreshLock` wait duration;
- initial `_stateLock` preflight wait/duration;
- route fan-out duration and max route duration;
- per-route summaries with canonical route labels only, for example `session.info`, `session.messages`, `session.status`, `permission`, `question`, `todo`, `children`, and `work-boundary`;
- route outcome/status, item counts, and safe bounded numeric response metadata such as existing `Content-Length` when available;
- loaded-snapshot text-growth facts before merge and post-merge text-growth facts after merge;
- merge/apply `_stateLock` wait/duration;
- recoverable snapshot/autosave duration if it sits on the refresh critical path;
- synchronous `NotifyChanged` duration and notification count;
- post-notify catalog subscription duration if it sits on the observed completion path;
- trace overflow/drop counters that remain interpretable when retained windows are full.

Avoid recording route start/end as separate high-volume trace events by default. Store bounded per-refresh route summaries and aggregate overflow counts so one retained window can still explain a short scenario.

Route diagnostics must use fixed labels and metadata only. Do not record raw URLs, path/query values, headers, auth values, request bodies, response bodies, raw payloads, prompt/model output text, provider/model/agent identifiers, file names, filesystem paths, or sidecar internals.

### Step 2: Text-Growth And User-Perceived Metadata

Record only metadata needed to connect refreshes/events to perceived output cadence:

- whether assistant answer text length increased during a refresh;
- assistant answer text length delta and total length after merge, without content;
- reasoning text growth separately from assistant answer text;
- first assistant answer text-growth time after submit;
- max no-growth interval while the session is running;
- authoritative assistant answer chunk-size distribution;
- source refresh or SSE sequence for each growth fact;
- whether a real applied `message.part.delta`, `message.updated`, or `message.part.updated` contributed to visible text growth;
- whether growth came from the loaded route snapshot, survived merge, or was already present from SSE live state.

Treat work-boundary-only, approval/question/todo-only, user/tool-only, reasoning-only, shrink/rewrite, and activity-only changes separately. Do not call them answer text streaming.

### Step 3: Classification Model

Use three independent classification fields so the same window can say “refresh-backed text growth” and “route-response-limited” without conflating source and limiter.

#### Output Source

- `delta-streaming`: one or more applied `message.part.delta` events produced authoritative visible assistant answer text growth.
- `sse-snapshot-text-growth`: direct non-delta SSE such as `message.updated` or `message.part.updated` produced authoritative assistant answer text growth.
- `refresh-backed-text-growth`: no applied SSE text-growth event for the growth window, but repeated refreshes produced monotonic assistant answer text growth while the session was running.
- `activity-only`: refreshes/events changed state, reasoning-only data, work-boundary, approvals, questions, todos, tools, or other activity metadata without assistant answer text growth.
- `insufficient`: retained evidence is incomplete or lacks enough metadata to classify.

#### Delta Receive State

- `connected-only`: only connection/heartbeat-style events reached the relevant diagnostics.
- `raw-events-no-delta`: raw events were observed but no delta-capable event types/actions were observed.
- `hub-filtered`: events were read by the global hub but filtered before session delivery.
- `session-mismatch`: event session id metadata did not match the active runtime session.
- `apply-rejected`: a delta or text-growth event reached the session handler but was rejected.
- `applied-no-visible-growth`: a delta or text-growth event applied but did not increase assistant answer text.
- `applied-visible-growth`: a delta or text-growth event applied and increased assistant answer text.
- `no-subscription`: the expected event subscription was not active.
- `unknown`: insufficient receive-path evidence.

#### Limiter

- `route-response-limited`: refresh wall time is dominated by one or more route response durations.
- `poll/idle-limited`: route and merge work are short, and start/completion gaps match configured poll/debounce/idle cadence.
- `refresh-lock-limited`: `_refreshLock` wait dominates.
- `state-lock-limited`: initial or merge `_stateLock` wait dominates.
- `merge/notify-limited`: route durations are short, but merge/apply or synchronous notification dominates.
- `sse-dispatch-limited`: SSE event receive or global event-hub dispatch dominates for delta-capable paths.
- `unknown`: no single limiter can be selected safely.

Implementation should define explicit thresholds and precedence before writing assertions. Prefer `unknown` over false certainty. Incomplete/overflow evidence takes precedence over confident labels. The retained `~1.6s` completion gap cannot be assumed to be poll cadence because the current poll loop performs `RefreshAllAsync` and then waits `PollDelay`; route duration plus poll delay can produce regular completion gaps.

## Required SSE Receive-Path Diagnostics

Add enough metadata to distinguish “sidecar emitted no useful event” from “OpenCodeAvalonia filtered/dropped/rejected it.”

Capture safe labels/counters only:

- event route mode: `managed-global-event`, `session-event-filtered`, `session-event-unfiltered`, or `unknown`;
- connect status, first-event time, reconnect/fail-closed state, and event source active/inactive state;
- whether the request directory header was present/matched, without logging header value or directory path;
- global event hub raw events read, parsed, delivered, ignored heartbeat, ignored missing directory, ignored missing session id, ignored unsupported event type/action, directory mismatch, no subscriber, parse/envelope error, diagnostic-only sync, dispatch duration, and subscriber count;
- session id extraction metadata: which safe field supplied the session id, whether `properties.sessionID` was present, whether `properties.sessionId` was present, whether it matched the active session, and whether the active subscription session id matched the runtime session id at delivery time;
- bounded event type/action summaries without payloads;
- prompt request-shape metadata for parity diagnosis: route label `session.prompt_async`, prompt message id correlation, part count, attachment count, presence-only `model`/`variant`/`agent`, response status, and duration;
- received `message.part.delta` count, rejected reason, `_stateLock` wait/apply duration, and whether rejection queued refresh.

Do not record raw sidecar payloads or raw CLI traces. If raw payloads, raw CLI logs, provider/model/agent values, or sidecar source changes become necessary, that is a separate explicitly authorized task.

## Acceptance Criteria For Choosing The Next Fix

After implementation, the next fix can be chosen only when a retained DebugHost window for the real scenario reports:

- output source is not `insufficient`;
- delta receive state is not `unknown`;
- limiter is not `unknown`, or the retained evidence clearly explains why it must remain unknown;
- first assistant answer text-growth time, max no-growth interval, chunk-size distribution, per-refresh summaries, and SSE receive-path counters survived retained-window bounds;
- redaction canaries passed.

Expected interpretation examples:

- If `hub-filtered` or `session-mismatch`, fix global hub/session id extraction/filtering.
- If `apply-rejected`, fix delta/text-growth application logic.
- If `connected-only` with no raw useful events, investigate sidecar route/subscription/protocol parity next.
- If `refresh-backed-text-growth` and `route-response-limited`, fix refresh route critical path before other work.
- If `poll/idle-limited`, adjust refresh scheduling only if no better SSE path is available.
- If `unknown` or only provider/sidecar ambiguity remains, move to sidecar/protocol parity investigation, not UI work.

## Validation Plan For Next Implementation

Refresh and classification mechanics:

- Fake-server test for unique refresh sequence, source, direct-vs-queued, coalesced count, debounce wait, previous completion gap, and paired start/complete/fail/cancel summaries.
- Fake-server test where one refresh route is delayed: retained summary classifies `route-response-limited` and records fixed route label/duration without raw URL or payload.
- Fake-server test where routes are fast and poll/debounce dominates: retained summary classifies `poll/idle-limited`.
- Fake-server test where refreshes produce monotonic assistant answer length growth without applied SSE text-growth events: output source is `refresh-backed-text-growth`.
- Fake-server test where only reasoning/work-boundary/activity metadata changes: output source is `activity-only`, not answer text growth.
- Fake-server test with applied `message.part.delta`: output source is `delta-streaming`; rejected/ignored/mismatched deltas do not qualify.
- Fake-server test with direct `message.updated` or `message.part.updated` text growth: output source is `sse-snapshot-text-growth`.
- Tests for non-assistant/user/tool growth and non-monotonic rewrite/shrink cases.
- Classifier tests for source/limiter/delta-receive-state independence, threshold precedence, tie-to-`unknown`, and missing/dropped evidence-to-`insufficient`.
- Deterministic tests for each emitted limiter label. If a limiter cannot be induced safely, emit timings but classify `unknown`.
- Trace cap/overflow test proving summaries survive high refresh volume or classification becomes `insufficient` with drop counters instead of overclaiming.

SSE receive-path mechanics:

- Fake-server/global-hub tests for events dropped before session delivery: missing `properties.sessionID`, `sessionId` casing variant, wrong directory, no subscriber, unknown message event type/action, and parse/envelope error.
- Tests for `session-mismatch`, `apply-rejected`, `applied-no-visible-growth`, `applied-visible-growth`, and `no-subscription` states.
- Test that rejected delta diagnostics include reason and refresh-queued state without raw payload.
- Test prompt request-shape metadata records counts/presence/status/duration only.

Redaction and safety:

- Runtime trace JSON canary test serializing the full retained window.
- DebugHost retained-window `latest` and `export` JSON canary tests for the same fields.
- Explicit negative assertions for raw route paths such as `/session/{id}`, query strings, session ids in path/query, headers, bearer/basic tokens, request bodies, response bodies, raw payloads, prompt/model output, provider/model/agent identifiers, tool inputs, file names, filesystem paths, hashes, and URI-escaped variants.
- Confirm `message.part.delta` raw payload suppression remains intact.
- Treat `Content-Length` only as bounded numeric metadata; do not infer token counts, provider generation, or model behavior from it.

Regression validation:

- Focused runtime diagnostics tests for new summaries and classifications.
- Focused DebugHost retained-window tests if exported JSON shape changes.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after implementation.
- If the implementation changes polling/refresh loop behavior instead of passive DTO emission, also run the relevant risk-targeted group such as `Risk=RuntimePolling` when available.

Live proof boundary:

- Run a live DebugHost retained-window scenario before claiming the actual scenario root cause, provider/sidecar behavior, or CLI parity status.
- If live proof is not run, final wording must say mechanics were validated but actual-scenario proof is not run.
- Acceptable live-proof wording shape: “In this retained DebugHost window, OpenCodeAvalonia received `[N]` applied deltas; authoritative assistant answer text growth came from `[source]`; delta receive state was `[state]`; the limiter classified as `[limiter]` because `[timing facts]`. This identifies the next OpenCodeAvalonia-side bottleneck, not provider generation timing or provider-vs-sidecar buffering.”

## Out Of Scope

- No smoothing, typewriter, or presentation workaround.
- No provider-generation timing claim without sidecar/provider metadata.
- No sidecar protocol changes by default.
- No raw prompt/model output logging.
- No raw sidecar payload logging or raw CLI trace capture by default.
- No public telemetry API, host contract widening, or feature-toggle promise.
- No Zellij SampleHost diagnostics endpoint by default.
- No control render/layout instrumentation unless critical-path evidence later points at the UI path.

## Implementation Handoff Notes

- Start implementation by integrating current `origin/dev` into the task worktree or creating a fresh task worktree from current `origin/dev`, according to repo workflow. This planning branch may not be current with the latest local `origin/dev` tracking state.
- Keep new diagnostics internal to runtime retained windows and DebugHost proof endpoints unless explicitly promoted.
- Prefer compact DTOs and narrow helper methods near the existing runtime diagnostics code; do not add generic telemetry infrastructure.
- Record thresholds and classification precedence in code/tests before relying on classification labels in final claims.
- If the live diagnostics still cannot distinguish provider/sidecar buffering after OpenCodeAvalonia receive/filter/apply paths are explained, make sidecar/protocol parity investigation the next work item.

## Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Loaded `max-confidence` for the requested high-reasoning review round.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`.
- [x] Recorded live retained-window evidence from the user-run DebugHost scenario.
- [x] Ran initial three read-only investigate/xhigh review lanes.
- [x] Synthesized initial review findings into the prior revised plan.
- [x] Recorded user hard-no decision on smoothing.
- [x] Ran four read-only investigate/xhigh max-confidence review lanes for steps 1-3 only.
- [x] Synthesized max-confidence findings into this no-smoothing diagnostics plan.
- [x] Run docs-only validation after this update.
- [x] Prepare local task-branch handoff commit after this update.
- [x] Fixed review blockers for retained DebugHost window shape, receive-state aggregation, connected-only classification, bounded chunk lists, local-id sanitization, and metadata-only canaries.
- [x] Added focused runtime and DebugHost tests for retained-window fields, global-hub receive metadata, lower-case `sessionId`, session/directory mismatch, missing-directory, no-subscriber drops, unsupported-event, parse-error, connected-only classification with prompt metadata, and chunk-list overflow.
- [x] Updated DebugHost live diagnostics docs for actual retained-window output shape and proof boundary.
- [x] Fixed second-pass diagnostics blockers for cross-session global-hub trace contamination, separated receive counters, unsupported handler counts, refresh cancellation summaries, actual global directory-header presence, fixed-allowlist DebugHost labels/triggers, retained-window overflow surfacing, and expanded canaries.
- [x] Fixed final targeted review blockers by keeping lower-case `properties.sessionId` diagnostic-only for routing/apply paths and making dropped retained events force conservative delta receive classification.

## Validation Ledger

- passed: `git diff --check` before the first local handoff commit.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files before the first local handoff commit.
- passed: `git diff --check` after the initial three-lane review update.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files after the initial three-lane review update found no matches.
- passed: `git diff --check` after this max-confidence/no-smoothing update.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files after this max-confidence/no-smoothing update found no matches.
- not applicable: product build/tests for this docs-only planning task.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceWindows"` after review-blocker fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalHubDiagnostics|FullyQualifiedName~DiagnosticTraceClassifiesConnectedOnly|FullyQualifiedName~DiagnosticTraceWindowsBoundAssistantAnswerChunkSizes"` after review-blocker fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"` after retained-window DebugHost fixes.
- failed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Global"` because existing smoke test `SelectedBuiltInSidecarRequiresGeneratedBasicAuthForHttpAndGlobalEventRoutes` requires `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; this was an environment/artifact blocker, not a diagnostics assertion failure.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after review-blocker fixes.
- passed: `git diff --check` after review-blocker fixes.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` after review-blocker fixes found no matches.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalHubDiagnostics|FullyQualifiedName~DiagnosticTraceClassifiesConnectedOnly|FullyQualifiedName~DiagnosticTraceWindowsBoundAssistantAnswerChunkSizes|FullyQualifiedName~DiagnosticRefreshSummaryRecordsCancellationWhileWaitingForRefreshLock"` after second-pass diagnostics fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"` after second-pass sanitization fixes.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after second-pass diagnostics fixes.
- passed: `git diff --check` after second-pass diagnostics fixes.
- passed: conflict-marker scan via `rg -n "^(<<<<<<<|=======|>>>>>>>)" .` after second-pass diagnostics fixes found no matches.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalHubDiagnostics|FullyQualifiedName~DiagnosticTraceDeltaReceiveStateIsInsufficientWhenRetainedEventsDrop"` after final targeted review blocker fixes.
- failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after the first lower-case diagnostic-only adjustment because `GlobalHubDiagnosticsKeepReceiveMetadataWithoutCrossSessionAttribution` still asserted transcript text absence after the fake server message store had been changed; the assertion was narrowed to no session delivery/application diagnostic evidence.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalHubDiagnostics|FullyQualifiedName~DiagnosticTraceDeltaReceiveStateIsInsufficientWhenRetainedEventsDrop"` after narrowing the lower-case test to diagnostic delivery evidence.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after final targeted review blocker fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceWindows|FullyQualifiedName~GlobalHubDiagnostics|FullyQualifiedName~DiagnosticTraceClassifiesConnectedOnly|FullyQualifiedName~DiagnosticTraceWindowsBoundAssistantAnswerChunkSizes|FullyQualifiedName~DiagnosticRefreshSummaryRecordsCancellationWhileWaitingForRefreshLock|FullyQualifiedName~DiagnosticTraceDeltaReceiveStateIsInsufficientWhenRetainedEventsDrop"` in the dedicated validation lane, 13 passed and 0 failed.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"` in the dedicated validation lane, 1 passed and 0 failed.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` in the dedicated validation lane: Core 15, Runtime 271, Controls 203, DebugHost 21, and ZellijSampleHost 60 passed.
- passed: `git diff --check` in the dedicated validation lane.
- passed: conflict-marker scan via `git grep -nE '^(<<<<<<<|=======|>>>>>>>)' || test "$?" -eq 1` in the dedicated validation lane found no matches.
- blocked: artifact-gated broad global smoke was not run because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is unset.
- not run: live DebugHost/provider scenario proof was not run; this implementation does not claim actual scenario root cause or CLI parity fixed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Provider-vs-sidecar split | Determining whether provider generation or sidecar buffering causes missing/coarse chunks | Sidecar/provider metadata or sidecar/protocol parity investigation after OpenCodeAvalonia receive/filter/apply paths are explained | Runtime retained windows only observe this process receiving/applying sidecar events | Default next slice measures OpenCodeAvalonia receive/filter/apply/refresh critical path and avoids provider-generation claims | Not requested | Deferred | Implement diagnostics steps 1-3 first |
| Live post-fix proof | Verifying the actual DebugHost scenario and CLI-parity hypothesis | User runs DebugHost scenario and exports retained window after changes | Requires Windows/provider/operator scenario | Use fake-server tests for mechanics, then run live DebugHost proof before actual-scenario claims | User can run scenarios | Deferred | Re-run retained-window capture after diagnostics implementation |
| Branch freshness | Implementing from current integration truth | Integrate current `origin/dev` or start a fresh task worktree before implementation | The plan branch was created earlier and may not include later `origin/dev` commits | Record handoff note; implementation agent reconciles before coding | Not needed for docs-only review | Deferred to implementation | Verify/fetch/integrate in write mode before code changes |
| Current-RID sidecar artifact | Running broad filters that include selected built-in sidecar smoke tests | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the current-RID app-local sidecar artifact | The requested implementation scope did not authorize Windows DebugHost launch/sidecar artifact setup | Ran focused fake-server/runtime diagnostics tests and reported the artifact-gated smoke failure honestly | Not requested | Blocked for artifact-gated smoke only | Provide artifact root or run DebugHost sidecar setup before selected-sidecar smoke validation |
