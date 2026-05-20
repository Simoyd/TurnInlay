# Streaming Cadence Research Brief

Date: 2026-05-20

Branch: `ai/stream-root-diagnostics-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan`

Status: handoff brief before OpenCode Desktop/current-path comparison research.

## Why This Exists

The user reproduced a remaining visual streaming issue after several diagnostics passes. The app no longer consistently fails to receive streaming events, but the visual experience can still look like a few coarse roughly one-second updates instead of continuous token streaming.

This file preserves the current state before further subagent research, so a compact/resume does not lose the timing evidence and current theory.

## Relevant Local Commits And Artifacts

- Parent branch latest known diagnostics refinement: `66560261573c8af870bf84fd139832e5c95a8206`.
- Windows/WSL sidecar ensure fix: `d0f5c6c7b1078aacd3efe8f13d55431dd5ae76db`.
- Upstream sidecar branch: `origin/avalonia/stream-root-diagnostics`.
- Latest upstream diagnostic commit used by parent resolver/gitlink: `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`.
- Instrumented sidecar provenance in live repro was correct: dev artifact, `win-x64`, expected upstream commit matched, executable hash matched, diagnostics enabled, source launch disabled.

## Diagnostic Evolution So Far

1. Initial latency/streaming work added optimistic user rows, refresh/live SSE lock splitting, stale-refresh protections, and snapshot synchronization.
2. Streaming diagnostics showed the first live repro was not truly streaming: managed `/global/event` saw only `server.connected` plus heartbeats, while refresh recovered final text.
3. Follow-up diagnostics added refresh critical-path summaries, answer-growth metadata, SSE receive counters, retained windows, DebugHost endpoints, and redaction canaries.
4. Max-confidence planning expanded the approach to one phase that instruments both OpenCodeAvalonia and upstream/custom sidecar code.
5. Upstream diagnostics now instrument provider stream, processor deltas, `Session.updatePartDelta`, `Bus.publish`, `GlobalBus.emit`, `/event`, and `/global/event` with metadata-only markers.
6. Parent diagnostics now correlate sidecar provenance, upstream stages, protocol routes, runtime receive/apply/notify, refresh summaries, and control projection.
7. Windows launcher/sidecar ensure fixes made WSL UNC launches use authoritative WSL Git checks and proved the Windows build can reach DebugHost launch.
8. Latest refinement added retention-proof aggregate summaries and control render/layout/presentation diagnostics so successful streams do not become inconclusive from raw event overflow.

## Latest Repro Evidence Before This Research

The user ran DebugHost and reported the visual issue reproduced: no noticeable continuous streaming, just a few roughly one-second updates.

Three xhigh live-diagnostics lanes found:

- Latest retained window: `rtw-1`, completed, about `18.18s` duration.
- Proven sidecar artifact: `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`, `win-x64`, diagnostics enabled.
- Runtime received and applied streaming deltas:
  - `streamingDeltasApplied=151`.
  - `streamingDeltasRejected=0`.
  - receive-to-apply average about `0.028ms`, max about `1.72ms`.
  - apply-to-notify average about `0.0068ms`.
- Notification coalescing is visible:
  - `151` deltas applied.
  - `51` live-delta notifications emitted in one analysis / `77` transcript notifications overall in another summary.
  - `100` live notifications suppressed in the runtime-delta aggregate.
- Protocol delivery was bursty before Avalonia render:
  - `/global/event`, filtered `/event`, and unfiltered `/event` all saw deltas.
  - `messagePartDeltaCount=151` per protocol route.
  - `burstCount=7`.
  - largest burst about `52` useful events.
  - `usefulGapOver1000MsCount=6`.
  - max useful inter-event gap about `5293ms`.
- Refresh work overlapped all deltas:
  - `activeRefreshOverlapCount=151`.
  - refresh route fanout average about `1754ms`.
  - `work-boundary` average about `1753ms`, range about `1672ms` to `2050ms`.
  - `session.messages` was much smaller, roughly `418ms` to `827ms`, average about `498ms`.
  - refresh completion gaps averaged about `1789ms`.
- Text growth looked coarse:
  - first assistant answer growth after submit about `9720ms`.
  - max no-growth interval while running about `1693ms`.
  - retained chunk sizes included large refresh-visible jumps like `233` and `197` chars.
- Control/render/layout was not the obvious bottleneck:
  - runtime notify to control sync apply average about `5.4ms`, max about `19ms`.
  - render apply max about `22ms`.
  - tail row was realized and visible.
  - scroll stayed at bottom; no evidence of viewport hiding updates.

## Current Working Theory

The app is not failing to render frequent runtime notifications once they reach the control. The remaining visual lag appears to come from a combination of:

- upstream/protocol delivery already arriving in bursts;
- runtime live-delta notification coalescing suppressing many small deltas;
- expensive refresh fanout running during streaming, especially `work-boundary`, creating a roughly `1.7s` cadence that visually dominates or masks live growth;
- a refresh/reconciliation model that may still behave more like a polling/snapshot client than a direct streaming client during active assistant generation.

This is not yet a final root-cause claim. The next research must compare OpenCode Desktop/OpenCode client behavior and determine whether OpenCodeAvalonia is doing unnecessary refresh/fanout work while streaming.

## Open Questions For Subagents

1. How does OpenCode Desktop or equivalent first-party UI consume streaming events while an assistant turn is generating?
2. Does Desktop avoid polling broad workspace/session routes during active generation?
3. What routes are actually required for transcript streaming, status, tool/state updates, and post-run reconciliation?
4. What is `work-boundary` doing, why can it take around `1.7s`, and should it ever be in the live streaming critical path?
5. Is our refresh fanout doing too much on every streaming refresh, especially if many sessions/agents run in parallel?
6. What is the safe design for OpenCodeAvalonia: live transcript fast path plus deferred background reconciliation, or something else?
7. What exact next implementation should make streaming smooth without dropping required state or hiding errors?

## XHigh Research Findings

Four read-only xhigh lanes reviewed OpenCode Desktop/first-party UI behavior, OpenCodeAvalonia refresh/fanout, upstream route cost, and solution design.

### OpenCode Desktop / First-Party UI Comparison

Findings:

- First-party Desktop/Tauri and Desktop/Electron render the shared Solid app from `packages/app`, not a separate transcript stack.
- The shared app consumes SDK `global.event()` over `/global/event` for live updates.
- The app reduces live bus events into local stores directly, especially `message.updated`, `message.part.updated`, and `message.part.delta`.
- Transcript UI reads those local stores directly.
- First-party UI batches event application around frame-sized intervals and coalesces some full-update/status/LSP noise, but it does not use broad polling snapshots as the live transcript path.
- Broad bootstrap/sync happens on lifecycle/recovery events like server connection/disposal or initial session load, not per streaming delta.
- Active session initial load uses a one-time `session.sync()`/message sync and delayed stale-cache repair; older history is user/scroll driven.
- Desktop/source research found no evidence that first-party UI repeatedly calls `/session/{id}/turns` / work-boundary while tokens stream.

Comparison:

- OpenCodeAvalonia already has the right event transport direction via shared `/global/event` and direct delta apply.
- The major mismatch is that OpenCodeAvalonia still runs broad refresh work while active/generating, including a 250ms running poll and route fanout that includes slow ancillary data.

Architecture lesson:

- Treat live SSE event reduction as the transcript fast path.
- Use broad refresh/reconciliation as startup, recovery, reconnect, failure, terminal, or user-demand work—not as continuous active-stream work.

### OpenCodeAvalonia Current Fanout

Findings:

- `RefreshAllAsync` fans out and awaits all of these routes: `session.info`, `session.messages`, `session.status`, `permission`, `question`, `todo`, `children`, and `work-boundary`.
- `work-boundary` maps to `GET /session/{id}/turns` and feeds authoritative `OpenCodeTranscriptWorkBoundary` facts used by projection/collapse logic.
- Live deltas do not need `/turns`; `message.part.delta` appends text directly to live state and notifies transcript using coalescing thresholds.
- Refreshes are serialized by `_refreshLock`; the HTTP fanout is outside `_stateLock`, so SSE can apply while refresh is in flight, but the refresh lane stays occupied.
- Queued event refreshes coalesce, but the running poll calls `RefreshAllAsync(Transcript)` every 250ms while running/cancelling/waiting.
- Successful delta/message event application generally does not queue refresh; the overlap comes from long serialized refreshes plus active polling and status/session refreshes.

Required versus deferrable while streaming:

| Data/route | Active streaming classification | Reason |
| --- | --- | --- |
| `message.part.delta` and successful message/part live events | Required fast path | Direct transcript text path. |
| `session.messages` | Reconciliation/fallback, not per tick | Needed for missed events/final convergence. |
| `session.status` | Throttled/terminal-sensitive | SSE status can update local state; route may repair missed terminal state. |
| `permission` / `question` | Event-triggered targeted fetch | Needed for operator prompts, not ordinary text deltas. |
| `todo` | Deferrable during text streaming | Task progress UI, not transcript text correctness. |
| `children` | Deferrable during text streaming | Navigation/catalog state. |
| `session.info` | Mostly deferrable | Title/share/revert metadata, not token rendering. |
| `work-boundary` / `/turns` | Deferrable during active nonterminal streaming | Authoritative projection/collapse facts; can reconcile after idle. |

### Upstream Route Cost / `work-boundary`

Findings:

- Upstream `/session/{id}/turns` validates the session, loads all persisted messages, and computes turn/compaction-boundary facts.
- It uses a full transcript read path (`Session.messages`, `MessageV2.stream(...).reverse()` without a limit), paging DB rows and hydrating parts.
- It then performs synchronous in-process scanning, slicing, text trimming/joining, and compaction detection.
- It does not scan the workspace or run git; the cost is transcript DB read/hydration plus CPU/JSON work.
- OpenCodeAvalonia currently calls both `session.messages` and `work-boundary` in the same refresh, so one refresh can do two full transcript-style reads/hydrations.
- Event routes (`/event`, `/global/event`) are meant as live streaming paths and are excluded from compression.
- Provider streaming is consumed sequentially by the processor; route work and DB/JSON work can still compete on the same sidecar process/event loop.

Route cost hypothesis:

- High confidence: `work-boundary` is expensive because it recomputes authoritative turn/compaction facts from persisted transcript state every call.
- Medium-high confidence: the observed ~1.7s is route/event-loop/DB/JSON cost, not a deliberate provider/session lock.
- Medium confidence: repeated `work-boundary` plus `session.messages` during generation can contribute to bursty delivery because sidecar route work competes with provider stream processing and SSE writes.

### Solution Direction

Recommended design:

1. Make live transcript streaming self-contained.
   - `message.part.delta` should update transcript immediately.
   - First visible live update should flush immediately.
   - Pending real characters should have a real max flush interval so small tails do not wait for refresh.
2. Split refresh routing behind route plans.
   - Transcript repair should fetch only what transcript repair needs.
   - State/approval/question/todo/children/work-boundary should be targeted lanes, not part of every transcript refresh.
3. Remove broad fanout from active streaming paths.
   - Successful live event application should not coexist with continuous full fanout polling.
   - Failed live apply, reconnect, terminal state, compaction, or explicit errors should trigger repair/reconcile.
4. Defer slow ancillary reconciliation.
   - `/turns`, children/catalog, title/share metadata, and full recoverable snapshots should run after idle/terminal/reconnect/user demand, not during token streaming.
5. Replace 250ms running poll with an event-loss watchdog.
   - While SSE is healthy and useful events are flowing, do not poll.
   - If useful events go silent while running, issue one fast transcript repair and back off.
6. Bound multi-session slow work.
   - Coalesce duplicate slow work per session.
   - Limit concurrent slow ancillary calls across a sidecar.
   - Add jitter/backoff.
   - Avoid `N active sessions x full fanout every 250ms`.

What not to do:

- Do not add fake typewriter smoothing as the primary fix.
- Do not simply lower notification thresholds while leaving broad fanout intact.
- Do not keep `work-boundary` in the live transcript critical path.
- Do not drop final reconciliation, event-loss repair, approval/question correctness, or stale-refresh protections.

## Proposed Next Implementation Plan

1. Introduce route-plan aware refresh lanes.
   - `LiveTranscriptFastPath`: no route fanout; applies events and notifies.
   - `FastTranscriptRepair`: `session.messages` only, used on live apply failure/reconnect/watchdog/terminal repair.
   - `TargetedState`: status/permission/question/todo only when triggered by corresponding events or waiting states.
   - `SlowReconcile`: `session.info`, children, and `work-boundary`, scheduled after idle/terminal/user demand.
2. Disable or sharply reduce the 250ms broad running poll when SSE is healthy.
   - Replace with watchdog timers based on last useful SSE/status event.
3. Defer `work-boundary` during active streaming.
   - Preserve prior authoritative boundaries and local provisional projection while streaming.
   - Run `/turns` after idle or compaction-sensitive events.
4. Add one live-delta flush guarantee.
   - Immediate first live assistant text notification.
   - Max notification delay while streaming, bounded by UI budget.
   - Flush immediately on final/full update/idle.
5. Add concurrency limits for slow ancillary refreshes.
   - Per-session coalescing and sidecar-level max concurrency for slow routes.
6. Preserve correctness gates.
   - Failed delta apply still schedules repair.
   - Reconnect/unknown gaps schedule repair.
   - Terminal/idle schedules final reconcile.
   - Stale-refresh generation/revision checks remain intact.

## Acceptance Criteria For The Next Fix

- During active healthy streaming, live diagnostics show no repeated `work-boundary` route in running refresh summaries.
- `StreamingDeltaActiveRefreshOverlapCount` drops substantially, ideally near zero except explicit repair/reconcile windows.
- Live notify gap stays within the chosen max flush budget unless upstream/protocol gap is truly larger.
- Transcript text still converges after terminal idle via final reconciliation.
- Approval/question/todo events still appear promptly when their corresponding events or waiting states occur.
- Multi-session tests show request counts do not scale as `N x full fanout x polling interval` while multiple sessions stream.
- Existing stale-refresh/tombstone/live revision tests still pass.

## Constraints For Next Work

- Research only until findings are synthesized.
- Do not add smoothing/typewriter behavior as a workaround.
- Preserve metadata-only diagnostics and privacy guardrails.
- Keep live transcript streaming as the fast path if evidence supports it.
- Avoid repeated expensive sidecar/API calls during active streaming, especially calls unrelated to rendering assistant text.
- Any behavior change must preserve correctness under multiple concurrent sessions/agents.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it in this slice | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Desktop behavior proof | Choosing correct streaming architecture | Source/doc investigation of OpenCode Desktop/current UI behavior | Research is source-only and did not run Desktop | Dispatch read-only xhigh agents | User requested subagent research | Cleared for planning | Use Desktop-style live event reduction as reference, with repo-specific correctness gates |
| Smooth streaming fix | Implementing behavior changes | Synthesis of Desktop comparison and current timings | Current prompt asks research first | Preserve diagnostics-only state until plan is clear | Not yet decided | Planned | Implement route-plan refresh split and event-loss watchdog in a later task |
| Parallel agent scalability | Avoiding CPU/API blowup with many sessions | Route cost model and fanout strategy | Research is source-only and needs implementation validation | Identify required versus deferrable routes | User explicitly raised concern | Planned | Add slow-lane coalescing/concurrency limits and multi-session tests |
