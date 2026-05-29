# Parallel Catalog And Pane Startup Plan

Date: 2026-05-29

## Scope

Plan a Zellij SampleHost startup refinement so the shell-owned model catalog bootstrap does not make panes sit in the off state before their normal `OpenCodeControl.StartAsync(...)` path begins. The goal is to preserve the product contract that built-in sidecar startup coordination stays hidden in the runtime/shared lease manager while the host continues to call normal pane/control startup APIs.

This is a planning record only. Do not implement from this file until the work is explicitly promoted into an implementation task.

## Current Behavior

- `MainWindow.OnOpened(...)` currently awaits `EnsureStartupModelCatalogAsync(...)` before calling `StartSeededPanesAsync(...)`.
- `EnsureStartupModelCatalogAsync(...)` loads the SampleHost-owned provider/model catalog through a temporary no-active-session built-in runtime session.
- That temporary runtime session can acquire/start the built-in sidecar before any visible pane calls `OpenCodeControl.StartAsync(...)`.
- The controls therefore remain in their unstarted/off overlay while the shell-level catalog bootstrap runs, then switch to the starting spinner only after `StartPaneAsync(...)` reaches each control's normal `StartAsync(...)` call.
- Runtime sidecar coalescing and fail-stop behavior are already runtime-owned; the SampleHost catalog bootstrap is not a separate sidecar coordinator, but it can visually look like one because it runs before pane startup.

## Desired Shape

- Start shell catalog loading and pane startup concurrently where possible.
- Keep the host model simple: the SampleHost calls normal pane/control start paths; hidden sidecar/process synchronization stays in `OpenCodeSharedSidecarLeaseManager`.
- Preserve SampleHost's ownership of catalog/default-model policy without adding sample-local sidecar lifecycle logic.
- Preserve fail-stop semantics: a real built-in sidecar startup failure latches once in runtime; later callers fail fast until app restart or explicit host-level reset.
- Do not add SampleHost UI for `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()`.

## Proposed Startup Flow

1. On window open, start the catalog load task without awaiting it immediately.
2. Classify seeded panes into:
   - already startable: restored panes, panes with persisted/preferred model, or panes whose workspace already has a default model;
   - blocked on catalog/default: fresh unconfigured panes needing catalog-derived defaults;
   - skipped: removed, pending workspace removal, already started, or already in progress.
3. Start already-startable panes immediately through the existing `StartPaneAsync(...)` / `OpenCodeControl.StartAsync(...)` path.
4. Let the runtime shared sidecar manager coalesce the catalog bootstrap and pane startups behind the scenes.
5. When the catalog task completes, repair workspace/pane defaults as today.
6. Start panes that were blocked only because catalog/defaults were unresolved, again through the normal `StartPaneAsync(...)` path.
7. Aggregate/report startup outcomes only after both the initial pane-start wave and any post-catalog unblocked pane-start wave have completed or failed.

## Important Distinctions

- A catalog/default-model block is a SampleHost configuration state, not a sidecar runtime failure.
- A runtime startup failure remains fail-stop and must not be retried by pane-level affordances.
- New panes/workspaces added after a runtime fail-stop latch may still call normal startup, but runtime should fail fast without launching another sidecar process.
- Advanced `ServerEndpoint` mode remains host-owned and outside built-in sidecar fail-stop/coalescing.

## Implementation Notes For Future Work

- Prefer one narrow SampleHost orchestration change over new product APIs.
- Avoid a SampleHost-side sidecar coordinator, sidecar singleton, PID/endpoint tracking, or reset button.
- Consider representing startup results with small sample-local data records so the two waves can be aggregated without conflating configuration-blocked panes with runtime-failed panes.
- Keep `OpenCodeControl.StartAsync(...)` spinner semantics unchanged unless separate UI evidence shows the control itself needs a render-yield improvement.
- If catalog loading fails due a runtime fail-stop exception, consider surfacing that as a runtime startup failure rather than provider/model configuration guidance.

## Validation Plan For Future Implementation

- Unit/headless tests proving catalog loading and startable seeded pane startup begin concurrently.
- Tests proving fresh unconfigured panes remain configuration-blocked until catalog/default repair completes.
- Tests proving post-catalog unblocked panes start through normal `StartPaneAsync(...)`.
- Tests proving one catalog bootstrap plus multiple pane starts still produce one built-in sidecar startup attempt under the shared runtime manager.
- Tests proving runtime fail-stop still blocks pane-level retry/workspace-switch paths.
- Fast suite: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"`.
- Manual Windows SampleHost observation remains separate: panes should show startup progress earlier for startable panes, while blocked fresh panes should have clear catalog/default status.

## Non-Goals

- Do not move provider/account/auth ownership into SampleHost.
- Do not add a public sidecar manager, endpoint, PID, or process handle.
- Do not add a SampleHost reset/retry control for built-in sidecar failure.
- Do not relax custom-sidecar-only or current-RID first-RC sidecar policy.
- Do not implement arbitrary dynamic sidecar negotiation.

## Done Ledger

- Recorded current startup behavior and the observed UX concern.
- Recorded the recommended parallel catalog/pane startup shape.
- Recorded implementation constraints that keep sidecar coordination runtime-owned and SampleHost policy sample-local.
- Recorded future validation expectations.

## Manual Blocker And Bypass Ledger

- Implementation: not performed; this is an explicit planning-only handoff.
- Manual Windows UI smoke: not run; future implementation should request/operator-run it if visual startup timing is part of acceptance.
- Real sidecar serve smoke: not run; future implementation should decide whether `Risk=RuntimeSidecar` or manual current-RID proof is required for stronger sidecar-coalescing claims.
