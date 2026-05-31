# Async UI Reactivity And Pane Hydration Plan

## Status

- Phase: ready-for-implementation
- Last updated: 2026-05-31
- Current confidence: high for the first two implementation slices; medium for runtime refresh reshaping; low until manual/operator UI smoke proves perceived smoothness.
- Next action: implement the sample-local render scheduler slice first, then evaluate whether the product control sync pump is still needed in the same task or a follow-up.

## Goal

Improve tab switching and multi-pane loading responsiveness without starting from timing instrumentation. The target behavior is that runtime/catalog/session work can continue in parallel, while unavoidable Avalonia UI-thread work is broken into small, latest-generation, cancellable chunks so window dragging, tab switching, and basic input remain reactive.

## Scope

- Zellij SampleHost render/hydration scheduling under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Reusable `OpenCodeControl` UI sync scheduling under `src/OpenCodeAvalonia.Controls` when a sample-local scheduler still leaves large single-control UI chunks.
- Runtime startup refresh shaping under `src/OpenCodeAvalonia.Runtime` only if product-level first-bind sync remains a confirmed structural bottleneck during implementation.
- Matching automated tests under `tests/` for latest-generation behavior, stale hydration cancellation, eventual state, focus preservation, and session-sync coalescing.

## Out Of Scope

- Diagnostics-first timing instrumentation as a prerequisite.
- Manual UI/app launch by agents.
- Public API expansion unless implementation exposes a real reusable control/runtime gap.
- Background-thread Avalonia control mutation.
- A broad transcript virtualization rewrite in the first slice.
- Lazy runner-owned hidden pane conversion as the first fix.
- Sidecar policy changes, official/ambient sidecars, fake runtime behavior, or exposed sidecar internals.

## Authority Inputs

- `AGENTS.md` product boundary and workflow rules.
- `docs/architecture/current-state.md` for current SampleHost/runtime/control posture.
- `docs/reference/control-contract.md` for control lifecycle and transcript stability expectations.
- `plans/README.md` routing and plan conventions.
- Existing code evidence in:
  - `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.StartupOverlay.cs`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`

## XHIGH Review Lanes

The user requested another deep dive with multiple XHIGH agents. Five read-only `investigate` lanes reviewed the plan from the current task worktree and did not mutate files.

| Lane | Task id | Scope |
| --- | --- | --- |
| Sample hydration scheduler | `session-id-0636` | Zellij SampleHost render coalescing, placeholder commit, pane hydration ordering, sample/product boundary. |
| Control UI scheduling | `session-id-0635` | `OpenCodeControl` sync queueing, transcript apply chunking, startup overlay, layout/scroll callbacks. |
| Runtime startup concurrency | `session-id-0634` | Parallel runtime I/O, first startup refresh, UI binding flood control, active/visible priority ownership. |
| Avalonia layout strategy | `session-id-0633` | Avalonia visual-tree mutation boundaries, layout/render priority, retained hosts, virtualization risk. |
| Validation and scope | `session-id-0632` | Implementation sequencing, automated tests, acceptance criteria, no-diagnostics-first guardrails. |

## Defaults And Decisions Made

- Keep parallelism for runtime/catalog/session I/O and pure data preparation, not for Avalonia visual-tree mutation.
- Keep all control creation, layout, binding, collection mutation, and visual-tree attachment on the Avalonia UI thread.
- Use latest-generation coalescing and cancellable small UI chunks rather than long sequential UI passes.
- Start sample-local because tab, layout, header, pane priority, and visible-pane hydration are host-owned SampleHost concerns.
- Move reusable improvements into `src/OpenCodeAvalonia.Controls` only for real control-owned costs: session sync, transcript apply, scroll/layout reconciliation, and startup overlay snapshot work.
- Preserve `OpenCodeControl.StartAsync` conservative semantics: do not make it return before the initial session is bound and initial sync is eventually applied unless a later explicit product decision accepts that contract change.
- Preserve scroll stability over a quick virtualization rewrite. Current contract/history favors non-virtualized stable transcript behavior because prior virtualization caused disruptive extent jumps.
- Delay/degrade startup backdrop bitmap fidelity during heavy hydration as a safe default; keep the overlay/scrim visible immediately.
- Defer lazy-control/runner-owned hidden session conversion. It affects session identity, drafts, persistence, active events, and many tests.

## Synthesized Review Findings

- `RequestRender` cancels previous hydration but still commits placeholders synchronously for every render request. The first fix should coalesce render requests so only the latest pending render performs broad placeholder/chrome work.
- `CommitRenderPlaceholders` currently performs multiple UI-thread jobs as one chunk: workspace header rebuild, layout selector refresh, arrangement, stack pruning, pane-grid updates, focus restore, and hydration item creation.
- `HydrateRenderAsync` yields between panes, but each pane hydration still attaches/configures a full `OpenCodeControl` in one UI chunk.
- `OpenCodeControl.QueueSyncFromSession` flushes immediately when already on the UI thread. Multiple pane starts can therefore complete in parallel off-thread, then run heavy UI syncs back-to-back.
- Transcript projection/apply still performs all-row walks and item-by-item `ObservableCollection` mutations on the UI thread. A single visible control can still be a frame killer even if pane hydration is staged.
- Startup overlay `RenderTargetBitmap` capture runs at render priority and can compete with the exact frame responsiveness the user is trying to improve.
- Runtime startup currently preserves useful parallel I/O, but first session refresh and UI bind completion can flood the control layer with expensive syncs. The first runtime-level change should be targeted first refresh plus deferred slow reconcile, not a broad startup semaphore.

## Current Plan

### Phase 1: SampleHost latest-wins render scheduler

Implement this first.

- Keep `RequestRender` as the public/internal entry point, but turn it into a coalescing scheduler:
  - record the latest reason/focus target;
  - cancel stale hydration;
  - ensure at most one placeholder commit/hydration pipeline is active;
  - if another render arrives during placeholder commit or hydration, run only the latest generation after the current safe point.
- Split placeholder work into small UI-thread chunks:
  - cheap active tab/state capture;
  - workspace header update;
  - layout selector update;
  - pane-grid placeholder/slot update;
  - focus restore;
  - hydration queue creation.
- Retain/reuse workspace header controls keyed by tab id where practical instead of clearing/rebuilding every header on every render.
- Cache layout selector options by pane-count/layout availability and update selection separately from item regeneration.
- Preserve immediate placeholders/chrome as the first visible response.

### Phase 2: SampleHost pane hydration chunking and priority

Implement after or with Phase 1 if local code shape makes it natural.

- Hydrate latest-generation panes by priority:
  1. focused or source pane when known;
  2. selected stacked pane;
  3. panes with approval/question/error/activity badges;
  4. remaining visible panes in visual order.
- Split one pane hydration into smaller UI chunks:
  - resolve pane and skip stale generation;
  - configure header/placeholder/runtime state only when changed;
  - yield;
  - create/update toolbar button/detail only when changed;
  - yield;
  - attach `OpenCodeControl` to the host;
  - yield;
  - restore focus if still latest.
- Keep stale generation checks before every visible mutation.
- Do not prehydrate hidden tabs by default.

### Phase 3: Control-level session sync pump

Implement if one visible `OpenCodeControl` still performs large UI work during attach/start.

- Change `QueueSyncFromSession` so heavy sync does not flush inline merely because it is called on the UI thread.
- Coalesce pending sync scopes per control and process them through a posted dispatcher pump.
- Start conservatively with one heavy control sync per dispatcher turn across visible controls.
- Preserve immediate reset/shutdown clearing and startup-overlay state updates; defer only transcript/render-heavy work.
- Split state/chrome sync from transcript sync where possible.
- Add chunked transcript apply for larger projections/rebuilds:
  - use a conservative threshold around large row counts, not for tiny transcripts;
  - process bounded row batches per UI slice;
  - maintain final ordering and existing item identity when possible.
- Add same-order dirty-tail/suffix fast path so streaming updates do not walk/fingerprint every row when only the tail changed.

### Phase 4: Render/layout pressure reductions

Implement as low-risk adjuncts to Phase 3.

- Defer startup backdrop bitmap capture from render priority to a lower-priority/throttled pass during startup/hydration.
- Keep the overlay/scrim/spinner visible immediately even when the blurred snapshot arrives later or is skipped.
- Coalesce transcript `LayoutUpdated`/`SizeChanged` follow/anchor work into generation-guarded reconciliation instead of direct repeated scroll correction from every layout event.
- Avoid adding heavy work at `DispatcherPriority.Render`.

### Phase 5: Runtime first-refresh shaping

Implement only after Phase 1-4 if startup completion still causes UI sync bursts.

- Preserve parallel runtime I/O; do not add a broad pane-start semaphore.
- Make active/visible priority sample-level, because tab/pane visibility is SampleHost-owned.
- Product-level runtime can use a targeted first active-session refresh: messages, status, approval, and question first.
- Defer session info, todo, children, and work-boundary/turn reconcile to a background slow reconcile.
- Keep fast transcript/status/operator routes outside the slow lane.
- Avoid changing `StartAsync` completion semantics in this slice.

### Deferred high-risk work

- True transcript virtualization or measured realization windowing.
- Off-thread transcript projection and markdown/syntax render-state planning.
- Lazy `OpenCodeControl` construction.
- Runtime-session-runner-backed hidden pane ownership.
- Broad template rewrite or compiled-binding conversion of the transcript mega-template.

## Human Decisions

None currently required. The conservative defaults are to prioritize UI responsiveness while preserving behavior, scroll stability, public contracts, and product/sample boundaries.

## Gaps, Concerns, And Blockers

- No true implementation blocker identified by read-only review.
- Manual/operator UI smoke is required before claiming perceived smoothness is fixed.
- Exact batch sizes are implementation defaults, not product decisions. Start conservative and tune only if tests/manual smoke show issues.
- Do not interpret “parallel paints” as permission to mutate Avalonia controls off-thread.
- Deferring work-boundary reconcile may briefly show less-rich restored transcript projection; treat as a later Phase 5 risk and preserve fail-closed projection behavior.

## Acceptance Criteria

- Rapid tab/layout/stack changes produce one latest final state; stale placeholder or hydration work cannot win.
- Placeholder/chrome state becomes visible before expensive control hydration.
- Pane hydration can be cancelled safely between chunks.
- Focus/active-pane restoration remains stable after async hydration.
- Started sessions, drafts, transcript scroll anchors, activity badges, approval/question indicators, and shell-state persistence keep current behavior.
- `OpenCodeControl` public events and host-facing APIs remain contract-compatible.
- No public API expansion is introduced unless a reusable gap is proven during implementation.
- Automated tests pass for affected SampleHost/control/runtime areas.
- Manual/operator UI smoke is honestly reported as not run unless explicitly delegated.

## Validation Strategy

- SampleHost tests:
  - rapid render requests collapse to latest generation;
  - stale hydration gates cannot attach old pane controls;
  - placeholder state is visible before hydration completes;
  - focus survives deferred hydration;
  - removed/closed panes cannot be hydrated by old renders;
  - workspace headers/layout selector preserve correct state after coalesced updates.
- Control tests if Phase 3 lands:
  - `QueueSyncFromSession` coalesces scopes and eventually applies final state;
  - large transcript apply preserves ordering and item identity where expected;
  - state-only changes do not force full transcript rebuild;
  - startup overlay remains usable when snapshot capture is delayed/skipped.
- Runtime tests if Phase 5 lands:
  - first refresh uses targeted routes;
  - deferred slow reconcile eventually fills ancillary state;
  - fast routes remain outside slow-lane blocking.
- Repo validation for implementation work:
  - targeted tests for changed test classes first;
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for normal code writes;
  - matching `Risk=<area>` tests when touched areas have risk groups.
- Manual UI validation:
  - not agent-run by default;
  - recommended operator smoke: switch tabs repeatedly while dragging the title/header area during multi-pane startup and streaming.

## Implementation Handoff

Suggested first task branch should implement only Phases 1-2 unless code shape clearly requires a narrow control-layer change. Keep the diff small enough to validate behavior without relying on timing diagnostics. If Phase 1-2 do not visibly improve smoothness, proceed to Phase 3 rather than adding diagnostics as a gate.

## Lifecycle Ledger

- 2026-05-31: Created plan after five read-only XHIGH investigate lanes. User explicitly requested no diagnostics-first approach and a plan artifact. Chosen route: sample-local coalescing/chunked hydration first, product control sync pump second, runtime refresh shaping third, virtualization/lazy hidden ownership deferred.

## Manual Blocker And Bypass Ledger

- Manual UI smoke: not run; blocked by repo rule unless explicitly delegated for a specific launch. Bypass: use automated behavioral tests for generation/cancellation/final-state correctness, and report manual UI smoothness as not run until operator validates.
- Timing/profiling diagnostics: intentionally not required for first implementation by user request. Bypass: apply conservative structural fixes based on source evidence, then use manual smoke or targeted diagnostics only if behavior remains poor.
- Provider/custom sidecar live proof: not required for sample/control scheduling slices unless runtime Phase 5 changes are implemented. Bypass: keep runtime behavior unchanged in Phases 1-4.
