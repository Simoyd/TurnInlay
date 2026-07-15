# Compaction Memory Windowing Plan

Date: 2026-07-15

Status: initial durable capture; implementation is not started and the detailed plan must be completed after context compaction.

## Goal

Eliminate the compaction-related workspace-switch performance regression and the user-reported roughly 20 GiB SampleHost memory footprint by ensuring a conversation retains at most:

1. the current transcript tail since the latest compaction; and
2. one explicitly loaded compacted region.

All other compacted history must exist in the host only as lightweight archive descriptors. Collapsed, replaced, or hidden archive bodies must have no remaining host-side message, projection, view-model, control, render, Markdown, diagnostic, or cache references.

## Locked User Requirements

- This is full data and UI eviction, not merely hiding controls.
- Never load every compacted region into the host process.
- Opening compacted region B evicts region A before B is materialized.
- Collapsing a compacted region forgets its body completely.
- Hiding or switching away from a workspace evicts any loaded archive body.
- Messages since the latest compaction remain resident and normally scrollable.
- Resize, layout, workspace switch, and ordinary visual attachment must not enumerate, hash, parse, measure, or render archived bodies.
- Do not use viewport-based top-level virtualization as a substitute for region ownership. The intended mechanism is manual region-level materialization and hard eviction.

## Current Diagnosis To Reconfirm

- Current compaction summaries embed archived `Messages`, so collapsed archives still retain complete normalized data.
- Current transcript synchronization recursively fingerprints and performs Task/Todo traversal over archived bodies.
- Current XAML creates hidden detail-container shells, and the top-level transcript uses `NonVirtualizingStackLayout`.
- The original one-open lazy compaction behavior survives only partially; later correctness and projection work reintroduced archived-body processing.
- Existing render-duration diagnostics do not cover every projection/context stage, so the full plan must measure ownership and stage latency before claiming the complete cause distribution.

## Target Resident Model

Each conversation owns only:

- `ArchiveIndex`: bounded lightweight descriptors containing stable identity, summary, range/recall reference, and minimal display metadata;
- `CurrentTail`: resident normalized messages since the latest compaction; and
- `LoadedArchive`: zero or one recalled/materialized archive body.

Archive descriptors must not contain message arrays or other transitive references to archived content. Region count must be supplemented by per-conversation and global byte/part limits so two pathological regions cannot remain unbounded.

## High-Level Work

1. **Measure ownership and peaks.** Attribute managed heap, large-object heap, Avalonia/Skia native memory, sidecar memory, raw messages, synthetic projections, rendered Markdown, controls, diagnostics, and temporary transport buffers.
2. **Window runtime/session data.** Bootstrap and reconnect from archive descriptors plus current tail only; do not fetch or deserialize the full transcript. Keep live SSE/reconciliation tail-scoped.
3. **Make recall authoritative for archive loading.** Load one row-local compacted range on demand and prove the selected custom sidecar/storage source can reproduce an evicted region before relying on eviction.
4. **Remove embedded archive bodies.** Replace `OpenCodeCompactionSummaryMessagePart.Messages`-style ownership with descriptor/range ownership and one active region slot.
5. **Hard-evict across every owner.** Clear session lists, synthetic projection messages, view models, visual content, bindings/subscriptions, render/Markdown/tool caches, diagnostics, snapshots, and temporary buffers for the evicted body.
6. **Create UI lazily.** Use region-specific templates/content created only for the loaded archive; collapse/switch/unmount sets content to `null` and disposes the prior region rather than relying on `IsVisible=false`.
7. **Bound host-wide retention.** Hidden conversations retain descriptors plus current tail only; apply a global loaded-archive and byte budget across panes/workspaces.
8. **Prove memory and responsiveness.** Add deterministic ownership/materialization tests, stage diagnostics, final heap/reference evidence, and manual Windows SampleHost workspace-switch proof.

## Acceptance Criteria

- A conversation never has more than `CurrentTail` plus one `LoadedArchive` body resident in the host.
- Initial load, reconnect, refresh, resize, and workspace switching never fetch or traverse complete archived history.
- Collapsing, replacing, or hiding an archive removes every strong host reference to its messages and derived state.
- Opening another archive cannot temporarily retain both archive bodies.
- Archived bodies do not participate in collapsed-row fingerprints, Task/Todo replacement scans, diagnostics traversal, layout, or visual-tree construction.
- Current-tail transcript behavior, compaction summaries, row-local continuity, recall identity checks, scroll anchoring, selection, and active output remain correct.
- Memory remains within explicit per-conversation and global budgets under repeated compaction and workspace switching.
- The measured compaction conversation no longer exhibits the reported workspace-switch regression; remaining native/runtime memory is separately attributed.

## Validation Direction

- Deterministic tests must count resident regions, strong owners, nested materialization, archived-message visits, recall calls, and eviction rather than rely only on wall-clock thresholds.
- Cover initial load, reconnect, live compaction, collapse, archive A to B switch, workspace hide/return, multiple conversations, failures, cancellation, and stale recall completion.
- Run focused Core/Runtime/Controls/SampleHost tests, the canonical fast suite, and matching `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Risk=ControlRichSurface`, and `Risk=RuntimeSidecar` slow groups through the repo-approved sidecar route when touched.
- A sidecar/runtime contract change requires selected-artifact proof; source and fake-server tests remain supplemental.
- Final visual responsiveness and process/heap behavior require operator-owned Windows SampleHost profiling/smoke evidence; agents must not launch the GUI without explicit authorization.

## Out Of Scope For This Initial Capture

- Product implementation.
- Choosing exact byte budgets, endpoint shapes, descriptor schema, cache APIs, or GC measurement tooling.
- Viewport-based transcript virtualization.
- Claiming that the reported 20 GiB is entirely managed archive memory before profiling.

## Decisions To Complete In The Full Plan

- Exact runtime/sidecar route for archive-index plus current-tail bootstrap and reconnect.
- Eviction behavior when durable row-local recall is unavailable or fails.
- Exact per-conversation/global byte, part, message, and loaded-archive budgets.
- Whether any loaded archive may survive temporary control detachment; the current conservative default is no.
- Managed/native memory proof method and accepted release threshold.

## Flat Done Ledger

- [x] Captured the user-reported memory and workspace-switch problem.
- [x] Captured the two-region maximum resident model.
- [x] Captured full raw-data, UI, projection, and cache eviction as required scope.
- [x] Captured manual region virtualization rather than viewport virtualization.
- [x] Recorded the initial source/history diagnosis and performance relationship.
- [x] Added this plan to `plans/README.md` routing.
- [ ] Re-read current source and complete the ownership/call-graph audit after context compaction.
- [ ] Produce the detailed implementation sequence and exact contract changes.
- [ ] Resolve all decisions and blockers below.
- [ ] Implement, validate, document, and commit the final product change in a later explicitly authorized task.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed decision/resource | Why it is not resolved now | Bypass/fallback | User confirmation state | Status | Next action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Durable recall failure policy | Full archive eviction without silent history loss | Decide fail-closed UX when an evicted region cannot be recalled | Requires detailed runtime/sidecar audit | None accepted; do not retain unbounded history silently | Pending detailed plan | Open | Resolve before implementation |
| Exact memory budget | Bounded memory across large regions and many conversations | Select byte/part/message and global limits from measurements | User supplied a 20 GiB symptom, not an allocation profile | Two-region count is direction, not a complete byte bound | Pending detailed plan | Open | Profile and propose thresholds |
| Windows memory/responsiveness proof | Final performance and working-set claim | Operator-authorized Windows SampleHost profiling/smoke | Agent GUI launch is not authorized for this capture | Automated ownership tests only; not final visual/memory acceptance | Not yet requested | Open | Request/run at final validation stage |

## Immediate Handoff

After conversation compaction, reopen this plan, re-read repository authority, audit the current runtime/control/sidecar ownership paths, and expand this capture into an implementation-ready plan before changing product code.
