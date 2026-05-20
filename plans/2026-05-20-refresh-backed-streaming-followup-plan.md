# Refresh-Backed Streaming Follow-Up Plan

Date: 2026-05-20

Branch: `ai/refresh-stream-followup-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-refresh-stream-followup-plan`

Status: reviewed by three read-only investigate/xhigh lanes; revised plan is ready for the next implementation prompt after integrating current `origin/dev` as needed.

## Goal

Use the retained-window evidence to choose the next safe implementation slice for making assistant output feel responsive without overclaiming provider timing, leaking sensitive text, or masking runtime-side bottlenecks.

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

- SSE events received: `1`, only `server.connected`.
- Streaming deltas: `0`.
- Refresh starts/completes: `18` / `18`.
- Runtime notifications: `19`.
- State changes: `19`.
- Refresh duration median: about `1.38s`; range about `1.31s` to `1.94s`.
- Refresh completion gap median: about `1.63s`; range about `1.37s` to `1.68s`.
- Runtime notification gap median: about `1.63s`; range about `1.37s` to `1.94s`.

Evidence conclusion:

- The observed user-visible cadence was not true SSE delta streaming.
- The UI was updated from repeated transcript refreshes about every `1.4s` to `1.7s`.
- The bottleneck is before the control/UI presentation path for this capture: either the selected sidecar did not expose usable delta events, or the runtime relied on refresh polling because no deltas arrived.
- Provider generation timing is still not distinguishable from sidecar buffering without sidecar-side metadata.

## Xhigh Review Round

Requested review lanes: three read-only investigate/xhigh agents.

Lanes:

- Product/user outcome and UX scope: task `session-id-0948`.
- Runtime architecture, sidecar/SSE/refresh flow, concurrency, and feasibility: task `session-id-0947`.
- Validation, diagnostics proof quality, security/privacy/redaction, and handoff durability: task `session-id-0946`.

Synthesis:

- Direction is correct: diagnose runtime/sidecar receive and refresh critical path before Avalonia render/layout work or presentation smoothing.
- The plan must not conflate how output arrived with what limited its cadence. Use separate classification fields for output source and limiter.
- Route-level timing alone is not enough unless it captures the whole refresh critical path: queueing, debounce/poll source, lock waits, route fan-out, merge/apply, synchronous notification, and text-growth facts.
- Add UX-facing metadata: time to first assistant text growth, max no-growth interval while running, and refresh chunk-size distribution. These connect the engineering timing to perceived responsiveness without logging text.
- Per-route details should be bounded within each refresh summary or compact aggregate, not emitted as unbounded start/end events that can evict the evidence window.
- Live DebugHost retained-window proof is required before claiming the actual scenario root cause or improvement. Fake-server tests prove mechanics only.
- Smoothing stays deferred. It is only a possible UX compromise after route timing proves authoritative assistant text arrives in coarse refresh chunks, no usable deltas exist, and runtime-side improvements are unavailable or insufficient.

Human-needed decisions from review:

- None for the next route-level diagnostics slice.
- Later smoothing acceptance remains a human/product decision because it intentionally changes perceived transcript presentation even when final transcript truth is preserved.

## Revised Direction

The next implementation should build refresh critical-path diagnostics, not smoothing.

The useful question is no longer simply “which route is slow?” It is:

> For each authoritative assistant text-growth update, did the cadence come from missing deltas, refresh queue/poll/debounce, refresh lock, route response wait, state merge, notification dispatch, or something still unknown inside sidecar/provider behavior?

Do not chase control render/layout until this evidence points there. Do not claim provider generation cadence from runtime-only evidence.

## Next Implementation Slice: Refresh Critical-Path Diagnostics

Extend runtime retained trace windows with compact per-refresh summaries that answer where each refresh spends time and whether it produced user-visible assistant growth.

### Per-Refresh Correlation

Add a refresh correlation id/sequence so these facts belong to one refresh attempt:

- queued-at time, started-at time, completed-at time, and wall duration;
- refresh source: submit, poll tick, queued refresh, SSE event, state transition, manual refresh, or reconciliation;
- direct poll versus queued refresh;
- coalesced refresh count and debounce wait;
- previous refresh completion gap;
- trace overflow/drop counters that remain interpretable when retained windows are full.

### Lock, Route, Merge, And Notification Timing

Capture the refresh critical path using fixed labels and durations only:

- `_refreshLock` wait duration;
- initial `_stateLock` preflight wait/duration;
- route fan-out duration and max route duration;
- per-route summaries with canonical route labels only, for example `session.info`, `session.messages`, `session.status`, `permission`, `question`, `todo`, `children`, and `work-boundary`;
- route outcome/status, item counts, and safe response metadata such as existing `Content-Length` when available;
- no raw URLs, path/query values, headers, request bodies, response bodies, payloads, prompt/model text, provider/model/agent identifiers, file names, or filesystem paths;
- merge/apply `_stateLock` wait/duration;
- synchronous `NotifyChanged` duration and notification count;
- global event-hub dispatch duration or a minimal event-dispatch timing seam if receive-path evidence is needed.

Avoid recording route start/end as separate high-volume trace events by default. Store bounded per-refresh route summaries and aggregate overflow counts so one retained window can still explain a short scenario.

### Text-Growth And User-Perceived Metrics

Record only metadata needed to connect refreshes to perceived output cadence:

- whether assistant text length increased during the refresh;
- text-growth length delta and total length after merge, without content;
- first assistant text-growth time after submit;
- max no-growth interval while the session is running;
- chunk-size distribution for authoritative assistant text growth;
- source refresh sequence for each growth fact;
- whether a real applied `message.part.delta` occurred before, during, or after refresh-backed growth.

Treat work-boundary-only or activity-only changes separately. Do not call them text streaming.

### Delta Apply Timing

Keep delta handling distinct from refresh fallback:

- count only applied `message.part.delta` events as delta streaming;
- rejected, ignored, session-mismatched, dropped, or raw-payload-suppressed deltas must not qualify;
- if touching diagnostics in this area, capture minimal `_stateLock` wait/apply duration for `TryApplyPartDeltaAsync` so future “deltas exist but feel slow” cases do not get misattributed to UI rendering.

## Classification Model

Use two separate classification fields.

### Output Source

- `delta-streaming`: one or more applied `message.part.delta` events produced authoritative visible assistant text growth.
- `refresh-backed-text-growth`: no applied deltas for the growth window, but repeated refreshes produced monotonic assistant text length growth while the session was running.
- `activity-only`: refreshes changed state, work-boundary, approvals, questions, todos, or other activity metadata without assistant text growth.
- `insufficient`: retained evidence is incomplete or lacks enough metadata to classify.

### Limiter

- `route-response-limited`: refresh wall time is dominated by one or more route response durations.
- `poll/idle-limited`: route and merge work are short, and start/completion gaps match configured poll/debounce/idle cadence.
- `refresh-lock-limited`: `_refreshLock` wait dominates.
- `state-lock-limited`: initial or merge `_stateLock` wait dominates.
- `merge/notify-limited`: route durations are short, but merge/apply or synchronous notification dominates.
- `sse-dispatch-limited`: SSE event receive or global event-hub dispatch dominates for delta-capable paths.
- `unknown`: no single limiter can be selected safely.

Implementation should define explicit thresholds and precedence before writing assertions. The retained `~1.6s` completion gap cannot be assumed to be poll cadence because the current poll loop performs `RefreshAllAsync` and then waits `PollDelay`; route duration plus poll delay can produce regular completion gaps.

## Deferred Slice: Optional Presentation Smoother

Do not implement smoothing in the route-level diagnostics slice.

Only consider it after a live retained-window proof shows:

1. no usable applied deltas;
2. authoritative assistant text arrives only through monotonic coarse refresh chunks;
3. runtime-side cadence issues such as optional slow routes, lock contention, merge work, and notification dispatch are not the primary fix;
4. the user/product owner accepts a local presentation compromise.

If later promoted, the smoother must remain control-local and reversible by default:

- Runtime session and `IOpenCodeSession.Messages` remain source of truth.
- Smoothing affects only display of monotonic assistant text growth for the active running message/part.
- It never invents final transcript content, reorders messages, alters persisted snapshots, widens host contracts, or creates a public compatibility promise by default.
- It flushes immediately on final message state, cancellation, fault, session switch, non-monotonic text change, tool boundary change, compaction/archive boundary, copy/export actions that require authoritative text, real delta availability, or any mismatch.
- Diagnostics record only smoothing active/inactive, queued character count, reveal rate, flush reason, and source refresh sequence.

## Validation Plan For Next Implementation

Route/critical-path mechanics:

- Fake-server test where one refresh route is delayed: retained summary classifies `route-response-limited` and records fixed route label/duration without raw URL or payload.
- Fake-server test where routes are fast and poll/debounce dominates: retained summary classifies `poll/idle-limited`.
- Fake-server test where refreshes produce monotonic assistant length growth without applied deltas: output source is `refresh-backed-text-growth`.
- Fake-server test where only work-boundary/activity metadata changes: output source is `activity-only`, not refresh-backed text growth.
- Fake-server test with applied `message.part.delta`: output source is `delta-streaming`; rejected/ignored/mismatched deltas do not qualify.
- Trace cap/overflow test proving route summaries do not evict the retained-window evidence needed to classify a short scenario.
- Lock/merge/notify classification tests where feasible without adding artificial product seams.

Redaction and safety:

- Runtime trace JSON canary test for canonical route labels, status/outcome, durations, counts, and safe content-length metadata only.
- DebugHost retained-window endpoint JSON canary test covering the same fields.
- Explicit negative assertions for raw route paths such as `/session/{id}`, query strings, headers, bearer tokens, request/response bodies, raw payloads, prompt/model text, provider/model/agent identifiers, file names, and filesystem paths.
- Confirm `message.part.delta` raw payload suppression remains intact.

Regression validation:

- Focused runtime diagnostics tests for new summaries and classifications.
- Focused DebugHost retained-window tests if exported JSON shape changes.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after implementation.
- If the implementation changes polling/refresh loop behavior instead of passive DTO emission, also run the relevant risk-targeted group such as `Risk=RuntimePolling` when available.

Live proof boundary:

- Run a live DebugHost retained-window scenario before claiming the actual scenario root cause, provider/sidecar behavior, or perceived responsiveness improvement.
- If live proof is not run, final wording must say mechanics were validated but actual-scenario proof is not run.

Smoother validation, if later promoted:

- Control tests for monotonic assistant text growth displayed progressively while final `Messages` truth remains unchanged.
- Control tests that smoothing flushes on final ready state, cancellation, fault, session switch, non-monotonic text, tool boundary, copy/export authoritative actions, and real delta availability.
- Accessibility/UX smoke to verify the smoother does not trap focus, hide status, or block final transcript/copy behavior.
- Live DebugHost retained-window proof after implementation should show whether perceived cadence improves and whether route-level diagnosis matches the observed behavior.

## Out Of Scope For The Next Implementation Slice

- No provider-generation timing claim without sidecar/provider metadata.
- No sidecar protocol changes by default.
- No raw prompt/model output logging.
- No typewriter/smoother behavior in the diagnostics slice.
- No public telemetry API, host contract widening, or feature-toggle promise by default.
- No Zellij SampleHost diagnostics endpoint by default.
- No control render/layout instrumentation unless critical-path evidence points at the UI path.
- No smoothing implementation until after route-level live evidence and explicit acceptance.

## Implementation Handoff Notes

- Start implementation by integrating current `origin/dev` into the task worktree or creating a fresh task worktree from current `origin/dev`, according to repo workflow. This planning branch may not be current with the latest local `origin/dev` tracking state.
- Keep new diagnostics internal to runtime retained windows and DebugHost proof endpoints unless explicitly promoted.
- Prefer compact DTOs and narrow helper methods near the existing runtime diagnostics code; do not add generic telemetry infrastructure.
- Record thresholds and classification precedence in code/tests before relying on classification labels in final claims.

## Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Loaded `max-confidence` for the requested high-reasoning review round.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`.
- [x] Recorded live retained-window evidence from the user-run DebugHost scenario.
- [x] Planned route-level refresh timing and optional presentation smoothing follow-up.
- [x] Ran three read-only investigate/xhigh review lanes.
- [x] Synthesized review findings into this revised plan.
- [x] Run docs-only validation.
- [x] Prepare local task-branch handoff commit.

## Validation Ledger

- passed: `git diff --check` before the first local handoff commit.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files before the first local handoff commit.
- passed: `git diff --check` after this review update.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files after this review update found no matches.
- not applicable: product build/tests for this docs-only planning task.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Provider-vs-sidecar split | Determining whether provider generation or sidecar buffering causes coarse chunks | Sidecar/provider metadata or explicit acceptance of sidecar/client receive cadence as the proof boundary | Runtime retained windows only observe this process receiving sidecar events | Default next slice measures runtime refresh critical path and avoids provider-generation claims | Not requested | Deferred | Implement refresh critical-path timing first |
| Presentation smoothing acceptance | Deciding whether local smoothing is acceptable UX when no true deltas exist | User/product decision after route timing and live retained-window evidence prove refresh-backed text growth and no better runtime-side fix | Smoothing changes presentation feel even if transcript truth is preserved | Keep smoothing out of the next diagnostics slice | Not yet requested | Open follow-up | Ask only after route-level live evidence supports it |
| Live post-fix proof | Verifying next implementation improves the actual scenario | User runs DebugHost scenario and exports retained window after changes | Requires Windows/provider/operator scenario | Use fake-server tests for mechanics, then run live DebugHost proof before actual-scenario claims | User can run scenarios | Deferred | Re-run retained-window capture after critical-path diagnostics implementation |
| Branch freshness | Implementing from current integration truth | Integrate current `origin/dev` or start a fresh task worktree before implementation | The plan branch was created earlier and may not include later `origin/dev` commits | Record handoff note; implementation agent reconciles before coding | Not needed for docs-only review | Deferred to implementation | Verify/fetch/integrate in write mode before code changes |
