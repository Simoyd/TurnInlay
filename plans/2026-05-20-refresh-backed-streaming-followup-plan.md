# Refresh-Backed Streaming Follow-Up Plan

Date: 2026-05-20

Branch: `ai/refresh-stream-followup-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-refresh-stream-followup-plan`

Status: planned from live retained-window evidence; docs-only validation passed; local handoff is the task-branch commit containing this plan.

## Goal

Turn the retained-window evidence into a viable next implementation plan for making visible assistant output feel responsive when the sidecar/runtime path provides coarse transcript refreshes instead of usable `message.part.delta` events.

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
- The bottleneck is before the control/UI presentation path for this capture: either sidecar/provider did not emit usable delta events, or the runtime relied on refresh polling because no deltas arrived.
- Provider generation timing is still not distinguishable from sidecar buffering without sidecar-side metadata.

## Interpretation

The next work should not chase Avalonia render/layout first. The retained window shows regular runtime refresh/notification cadence and no streaming deltas. The useful path is:

1. Add enough route-level refresh timing to prove which route(s), lock wait, merge work, or polling cadence produce the `~1.4s` to `~1.7s` update rhythm.
2. If the sidecar still does not provide deltas, add a controlled presentation smoother for coarse assistant text growth, while preserving final transcript truth from runtime messages.

## Proposed Next Implementation Slice

### 1. Route-Level Refresh Timing

Extend runtime retained trace windows with refresh internals that answer where each refresh spends time:

- refresh source: submit, poll tick, SSE event, state transition, manual refresh, or reconciliation;
- refresh queue time and coalescing count;
- refresh lock wait duration;
- per-route request metadata for route name, start/end/duration/status, response item counts, and sanitized payload-size/count metadata;
- merge/apply duration after route responses;
- notification emit timing after merge;
- whether the refresh produced assistant text growth, only as lengths/counts and message/part identifiers, not text.

Keep the data capture-safe:

- no raw route URLs with query/path secrets;
- no headers, auth values, request bodies, raw payloads, paths, file names, prompt/model output text, provider/model/agent identifiers, or sidecar internals;
- bounded per-window route events and aggregate overflow counters.

### 2. Refresh-Poll Cadence Diagnosis

Make the retained window classify refresh-backed output without overclaiming:

- `delta-streaming`: one or more applied `message.part.delta` events;
- `refresh-backed-streaming`: no deltas, but repeated refreshes increase assistant message/part lengths or work-boundary facts while status remains running;
- `refresh-poll-limited`: route durations are short but refresh start gaps match poll cadence;
- `route-limited`: one or more route durations dominate refresh duration;
- `merge/notify-limited`: route durations are short but merge/notification timing dominates;
- `insufficient`: no text-growth metadata or incomplete retained evidence.

This classification should use only metadata and should say `sidecar/client receive cadence`, not provider generation cadence.

### 3. Optional Presentation Smoother For Coarse Refresh Chunks

If route-level timing confirms no usable deltas and assistant text arrives only in coarse refresh chunks, implement a local presentation smoother in the control layer as a separate follow-up slice.

Design constraints:

- The runtime session remains source of truth.
- The smoother only affects display of monotonic assistant text growth for the active running message/part.
- It must never invent final transcript content, reorder messages, alter persisted snapshots, or affect host-facing `IOpenCodeSession.Messages`.
- It must stop/flush immediately on final message state, cancellation, fault, session switch, non-monotonic text change, tool boundary change, compaction/archive boundary, or any mismatch.
- It must be opt-in or internally scoped to control presentation behavior, not a public compatibility promise unless explicitly promoted.
- Diagnostics should record smoothing active/inactive, queued character count, reveal rate, flush reason, and source refresh sequence, without text.

Suggested initial smoothing behavior:

- Reveal newly arrived assistant text from a coarse refresh over a short bounded window, for example `150ms` to `400ms`, capped by chunk size and next authoritative refresh.
- For small chunks, reveal immediately.
- For large chunks, reveal at a bounded character rate and flush on next authoritative update.
- Disable smoothing when the runtime provides real delta events.

## Validation Plan

Route-level timing validation:

- Runtime fake-server test where refresh route is delayed: retained window classifies `route-limited` and records route duration without raw payload.
- Runtime fake-server test where route is fast but polling gap dominates: retained window classifies `refresh-poll-limited`.
- Runtime fake-server test with no deltas and monotonic assistant length growth through refresh: retained window classifies `refresh-backed-streaming`.
- Runtime fake-server test with applied `message.part.delta`: retained window classifies `delta-streaming` and does not suggest smoothing.
- Redaction canary test covering route names/status/counts without raw URL, headers, request body, payload, prompt/model text, paths, or provider identifiers.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after implementation.

Smoother validation, if promoted after route timing:

- Control test for monotonic assistant text growth displayed progressively while final `Messages` truth remains unchanged.
- Control test that smoothing flushes on final ready state, cancellation, fault, session switch, non-monotonic text, tool boundary, and real delta availability.
- Accessibility/UX smoke should verify the smoother does not trap focus, hide status, or block copy/final transcript behavior.
- Live DebugHost retained-window proof after implementation should show whether perceived cadence improves and whether route-level diagnosis matches the observed behavior.

## Out Of Scope For This Plan

- No provider-generation timing claim without sidecar/provider metadata.
- No sidecar protocol changes in the default next slice.
- No raw prompt/model output logging.
- No typewriter behavior that fabricates or persists transcript content.
- No public telemetry API or host contract widening by default.
- No Zellij SampleHost diagnostics endpoint by default.
- No control render/layout instrumentation unless route-level evidence later points at the UI path.

## Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`.
- [x] Recorded live retained-window evidence from the user-run DebugHost scenario.
- [x] Planned route-level refresh timing and optional presentation smoothing follow-up.
- [x] Run docs-only validation.
- [x] Prepare local task-branch handoff commit.

## Validation Ledger

- passed: `git diff --check`.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- not applicable: product build/tests for this docs-only planning task.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Provider-vs-sidecar split | Determining whether provider generation or sidecar buffering causes coarse chunks | Sidecar/provider metadata or explicit acceptance of sidecar/client receive cadence as the proof boundary | Runtime retained windows only observe this process receiving sidecar events | Default next slice measures runtime refresh route/poll/merge timing and avoids provider-generation claims | Not requested | Deferred | Implement route-level refresh timing first |
| Presentation smoothing acceptance | Deciding whether local smoothing is acceptable UX when no true deltas exist | User/product decision after route timing proves refresh-backed output | Smoothing changes presentation feel even if transcript truth is preserved | Plan smoother as a separate optional follow-up after route-level proof | Not yet requested | Open follow-up | Ask or implement only after route-level timing evidence supports it |
| Live post-fix proof | Verifying next implementation improves the actual scenario | User runs DebugHost scenario and exports retained window after changes | Requires Windows/provider/operator scenario | Use fake-server tests for mechanics, then run live DebugHost proof | User can run scenarios | Deferred | Re-run retained-window capture after route timing or smoother implementation |
