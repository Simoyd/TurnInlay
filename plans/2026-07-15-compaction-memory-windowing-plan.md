# Compaction Memory Windowing Plan

Date: 2026-07-15

## Status

- Frozen plan: **Plan v5**, terminal targeted remediation verified; promoted source-dev legacy-fit remediation is complete.
- Planning state: **planning-saturated**; targeted reviewer `session-id-0247` found no material findings under PV4-01 through PV4-15 coverage.
- Implementation state: Phases 1-5 and the promoted legacy-fit remediation are implemented. Published selected upstream commit `c86798d049182404ac3308e7a2719a80ca67b329` retains the message/part/descriptor caps, raises measured text/body fit to 80 million code units and 80 MiB, applies chronological imported-ID ownership, and recomputes multi-marker legacy range counts through the bounded pager. The exact selected artifact migrated and route-verified all **939/939** copied source-dev windows and all **87/87** published archives with zero maintenance, admission, or staging residue.
- Confidence: high for automated Linux/current-RID and copied source-dev behavior. Managed/native attribution, Windows responsiveness, and operator visual acceptance remain explicitly unclaimed manual evidence.
- Next action: optional operator-owned Windows/profile/visual validation if the final 20 GiB responsiveness claim is required; parent branch publication remains unrequested.
- Manual blocker/bypass ledger: **1 open conditional manual resource; no bypass accepted**.

## Current Implementation Evidence

- Exact artifact validation proved that `3b475cb33cd8c9de28f066ad6cffa24e0bfa727b` declared tail counts before `SessionV1.WithParts` HTTP schema encoding; legacy user `mode` fields accounted for the first difference. Published follow-up `e5f6677bb5d7e9a8a2d77ce3bbd8a11a12f1c53c` normalized bounded tail/archive arrays and improved the exact suite to **43 passed and 11 failed**. Published follow-up `bfaa0e0aa94b8e016b6817eeb39465d8ba0f660d` fixed optional-turn encoding and improved the exact suite to **48 passed and 6 failed**. Root-cause review `session-id-0242` identified that five startup failures declared zero units/bytes for emitted `[]`, while one test observed a valid incomplete boundary before immediately requiring completion. Published follow-up `9d8ba362e41d5c6a331e73e12b525281d71c2f0f` declares exact empty-array sizes; later published legacy-fit, chronological-order, and multi-marker fixes culminate in selected commit `c86798d049182404ac3308e7a2719a80ca67b329`. Focused source proof passes **11/11 with 120 assertions**, and the static selected-route boundary test passes **1/1**.
- Upstream `packages/opencode` and `packages/core` typechecks remain blocked only by the documented unrelated baseline errors in `src/mcp/index.ts`, `src/tool/task.ts`, `test/session/compaction.test.ts`, and `test/environment.test.ts`.
- Runtime primary session coverage passes **377/377**; final Runtime fast passes **1,269**, with **4 Windows-only skips** and **0 failures**.
- Focused descriptor-template, body materialization/drain, source reservation release, and serial A→B transport coverage passes. Controls fast passes **544/544** with **0 skips** after deleting the ten superseded body-bearing methods.
- Final solution rebuild passes with **0 warnings and 0 errors**. The repeated canonical non-slow solution run passes Core **36**, Runtime **1,269** with four Windows-only skips, Controls **544**, DebugHost **86**, Zellij SampleHost **326**, LSP Broker **13**, and Live Smoke **6**. One preceding run exposed an unrelated queued-timer test race; its exact rerun and the full repeated canonical run passed.
- SidecarEnsure focused validation and forced exact-source builds pass for each parent-recorded published candidate. Exact `Risk=RuntimeSidecar` progression was **19/33**, **43/11**, and **48/6** while the three wire-count mechanisms were isolated; the final selected `c86798d049182404ac3308e7a2719a80ca67b329` artifact passes **54/54** with no source-only or local-only-gitlink bypass. Its app-local Linux executable reports `1.16.2-avalonia.dev`, is stamped to the selected gitlink/source commit, and has SHA-256 `3db1039b1924bb354bb4e8ba8094669a80abe9df38a5266104e0dbc38dd30542`.
- Final slow-risk validation passes: TranscriptRendering **104/104**, TranscriptScroll **18/18**, ControlRichSurface **38/38**, and RuntimeSidecar **54/54**. The complete all-slow run passes Runtime **16/16** and Controls **19/19**. An earlier all-slow run exposed a smoke observer that inspected only the active diagnostic window after submit evidence rotated to retained history; the prompt-bound observer was corrected, its focused scenarios passed, and both RuntimeSidecar and all-slow were rerun successfully.
- The operator explicitly authorized mutation of the copied `source-dev` profile while excluding `v0.1`. Final exact-artifact migration reports **939/939** transcript-window states `complete`, **939/939** live current-window routes `complete`, and **87/87** live compacted-range routes `complete`; maintenance leases, admitted operations, and staged archives are all zero. Route verification processed private bodies only in memory and emitted counts/statuses rather than transcript content; `v0.1` was not touched.

## Goal

Fix the user-reported roughly 20 GiB SampleHost footprint and workspace-switch slowdown by limiting each OpenCodeAvalonia-owned source conversation in the host to:

1. a bounded body-free archive descriptor index;
2. one bounded current transcript tail since the latest complete recallable compaction cutover; and
3. zero or one explicitly loaded compacted archive.

After the defined drain, a collapsed, replaced, hidden, detached, reset, or disposed archive—and a former current tail retired by live cutover—has no OpenCodeAvalonia-owned raw-message, projection, view-model, visual, binding, render, Markdown, tool, diagnostic, callback, snapshot, parser, transport, or cache owner.

## Current Scope

- Selected custom-sidecar storage projection and the two routes required by host windowing: transcript window and row-local compacted recall.
- Core window, descriptor, recall, and body-free snapshot contracts.
- Built-in Runtime bootstrap, refresh, event-gap handling, current-tail state, recall validation, and snapshot/autosave ownership.
- Controls descriptor projection, one archive materialization scope, async action ownership, serial transition/drain, cache retirement, visibility lifecycle, and per-source archive exclusivity.
- Zellij SampleHost's actual visual-detach/hydration handshake.
- Focused source, deterministic, exact-artifact, ownership, profiling, and manual Windows proof.
- Current docs, decisions, pins/gitlink, blocker ledger, and local task-branch handoff directly changed by this behavior.

## Explicitly Out Of Scope

- Product implementation during this max-confidence task.
- Viewport-based top-level transcript virtualization.
- Visible redesign, new chrome, iconography, rows, control slots, or disclosure grammar.
- Official/ambient sidecars, arbitrary negotiation, multi-RID first-RC claims, provider/account UI, or release publication/readiness.
- Rewriting unrelated selected-sidecar fork/share/revert-cleanup/CLI/ACP/provider-loop consumers, global EventV2/PubSub queues, or every upstream exhaustive-history caller. The two selected routes themselves must be bounded; adjacent sidecar behavior is promoted only if profiling or exact-workflow evidence makes it causal.
- Store-wide rollback ancestry graphs, event replay, cross-Runtime publication brokers, Runtime-to-UI acknowledgement contracts, process-wide Runtime ingress arbitration, and global archive LRU/count policy.
- Transcript-portable or multi-source snapshots. The built-in windowed snapshot is body-free presentation/reference state only.
- Comprehensive object-graph hardening of arbitrary custom session adapters unrelated to archived transcript ownership. Controls-mediated archive content remains in scope; host-direct advanced API copies remain caller-owned.
- Claiming the reported 20 GiB is entirely managed archive memory before profiling.

Use the Future Consideration Promotion Gate before turning any excluded adjacent mechanism into a current obligation.

## UI Affordance Precedent Brief

Read-only specialist `session-id-0250` completed the parity brief. W3C WAI-ARIA Disclosure is the external precedent; local current UI is controlling.

- Preserve one row with the current `CompactionSummaryToggleButton`, automation name `Compaction summary details`, ASCII `+`/`-`, italic ellipsized `Compacted - <summary>` grammar, rails, resources, hover/focus/disabled behavior, keyboard/pointer path, and one-open-at-a-time semantics.
- Preserve current loading, notice, empty, error, retry, detail-region automation names, margins, padding, seven-column geometry, spacing, 24-DIP minimum toggle height, font size 12, and narrow-width ellipsis.
- Use a dedicated visually isomorphic lightweight descriptor template. Do not instantiate generic message context menus, diagnostics, side actions, tool branches, or hidden detail trees.
- Keep detail content `null` while unloaded. Only the active archive owns a detail presenter child.
- Reject `Expander`/`TreeView`, cards/chips/badges, extra rows/toolbars/status slots, new focus targets, new icons/glyphs/emoji, always-present hidden details, and SampleHost-owned template behavior.
- Later proof covers light/dark host resources; hover/focus/disabled/expanded states; Enter/Space/pointer; exact automation names; loading/error/empty/retry; 360/420/900-DIP widths; 1/3/512 rows; headless owner checks; scroll anchoring; and operator visual review. Current validation status: **not run**.

Human decision: none.

## Locked Requirements And Acceptance IDs

| ID | Requirement |
| --- | --- |
| R1 | Per source conversation, the built-in/window-aware host path owns descriptors plus one current tail plus zero/one in-flight-or-loaded archive; descriptors/tail facts contain no archive body. |
| R2 | Collapse, A→B, hide, detach, reset, session replacement, disposal, local eligibility loss, event-gap invalidation, and live tail cutover remove every affected Controls-owned body/derived owner after that control's drain. |
| R3 | Archive B transport/materialization cannot start until archive A is canceled, visually detached, drained, purged, and its per-source lease is released. |
| R4 | Workspace/pane hide evicts the archive while preserving session, descriptors, current tail, bounded pending/task/unread state; return never auto-recalls. |
| R5 | Host startup, reconnect, refresh, resize, attach, and workspace switch request and parse only the bounded window route; the selected window/recall routes never construct one full-history array. |
| R6 | Admitted current-tail scrolling, anchoring, selection/copy, active output, compaction summaries, continuity, current Task/Todo, run target, and operator interactions remain correct. |
| R7 | Archive materialization is explicit and region-level. The nonvirtualized top-level layout may remain because descriptor rows are bounded/lightweight and own no hidden archive body. |
| R8 | Missing, stale, mismatched, malformed, partial, oversized, canceled, cancellation-insensitive, or unavailable recall fails closed with no partial body and never restores A. |
| R9 | Descriptor data/visuals, tail data/visuals, archive body/rendering, selected-route parser buffers, caches, snapshots, async archive operations, and per-source lease reservation have independent hard limits. |
| R10 | Live compaction, event-during-fetch, stream gaps, removals, reconnect, local feature changes, cancellation, snapshots, multiple controls, SampleHost generations, and disposal obey one serial per-control transition lifecycle plus exact source/archive fences. |
| R11 | New route behavior is proven in source and against the exact selected current-RID custom sidecar artifact; source/fake proof is supplemental. |
| R12 | APIs/callers/docs/decisions/tests/pins/gitlink, validation evidence, blocker ledger, upstream reachability, and local task-branch handoff are reconciled before implementation closeout. |

## Pre-Implementation Authority And Evidence Inventory

This inventory and the owner graph below preserve the verified baseline used to design Plan v5; they are historical execution evidence, not current product truth. Current behavior lives in `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `docs/reference/transcript-projection.md`.

| Source | Quality | Planning conclusion |
| --- | --- | --- |
| User requirements captured in Plan v1 and conversation handoff | Locked outcome | Full host data/UI eviction, current tail plus at most one archive, no viewport-virtualization substitute. |
| `AGENTS.md` | Repo authority | Selected custom-sidecar-only path, reusable product under `src/`, host-owned shell, preview APIs not shape-locked. |
| `docs/architecture/current-state.md` | Current truth | Selected multi-marker legacy-index gitlink is `c86798d049182404ac3308e7a2719a80ca67b329`; exact artifact and copied-session validation are complete. |
| `docs/reference/control-contract.md` | Pre-implementation contract baseline | `Messages`, direct recall, and snapshot v1 exposed/retained full bodies and required migration. |
| `docs/reference/transcript-projection.md` | Pre-implementation projection baseline | Runtime kept full live history and Controls embedded local archive details. |
| Current Core/Runtime/Controls/SampleHost source | Direct static evidence | Owner graph below is present. |
| Selected upstream source at `/home/operator/source/repos/OpenCodeAvalonia/upstream/opencode` | Direct static evidence aligned to gitlink | Current `/turns` and `/compacted_range` hydrate `session.messages`; V1 part metadata/body share JSON; synchronized event projectors and bounded paging provide implementation seams. |
| Git history `7211d21`, `5d42127` | Historical evidence | Lazy archive behavior existed; later correctness work restored recursive archive fingerprinting. |
| Reviews listed below | Independent static evidence | Plan v4 over-expanded into adjacent global mechanisms; root-cause review produced this reduced candidate. |
| User-reported roughly 20 GiB/workspace slowdown | Unattributed symptom | Managed, native Avalonia/Skia, host private bytes, and sidecar must be measured separately. |

During planning, implemented routes, the exact candidate artifact, heap/root dumps, native traces, the private legacy database, and an authorized Windows GUI run were unavailable. Implementation and exact-artifact evidence are now recorded above; heap/native/private-database/Windows GUI evidence remains manual and unclaimed.

## Verified Pre-Implementation Owner Graph

| Layer | Current owner/path | Required replacement |
| --- | --- | --- |
| Selected routes | `/turns` and `/compacted_range` call exhaustive `session.messages(...)`. | Body-free window projection plus bounded tail/range queries; route construction is capped before full hydration. |
| Runtime transport/model | Full `/message` response, `_liveMessages`, public `Messages`, `_restoredMessagePrefix`, `_lastRecoverableSnapshot`. | One immutable bounded window; no recalled archive or body snapshot. |
| Runtime consumers | Actions, boundaries, Task/Todo, diagnostics, snapshots, refresh scan full lists. | Current tail, minimal window facts, current ancillary routes, or explicit fail-closed behavior. |
| Controls projection | `OpenCodeCompactionSummaryMessagePart.Messages`, `LocalMessages`, recursive fingerprints/Task traversal. | Preview descriptor and one active materialization scope. |
| Controls rendering/caches | Generic hidden detail tree, count-only caches, untracked streaming/copy/open work. | Lightweight descriptor template; scope-owned archive visuals/caches/actions; ID-scoped tail retirement. |
| Control lifecycle | Recall uses `CancellationToken.None`; detach does not evict. | One serial transition queue, per-source lease, linked task ownership, visibility/detach safety. |
| SampleHost | Pane models retain controls; several placeholder/grid paths detach or replace visual children. | Determine actual `willDetach` controls, start eviction first, await drains, then hydrate. |
| Snapshots | Schema 1 copies all messages and restored prefix. | Body-free schema 2 reference/presentation state; reattach current source through bounded route. |

## Decided Minimal Architecture

### 1. Selected-Sidecar Window Projection

Add two selected-fork projections through the existing synchronized database/event transaction:

- one `transcript_window_state` row per session with an immutable opaque `sourceGeneration`, exact `windowRevision`, cutover identities, index status, bounded operational facts, and revert state; and
- ordered `compaction_archive_manifest` rows with immutable `archiveID`, exact `archiveRevision`, range/recall identities, preview, counts/estimates, and no body arrays/full summary.

Session deletion/recreation receives a new source generation. Every authoritative `MessageUpdated`, `MessageRemoved`, `PartUpdated`, and `PartRemoved` affecting an archived range advances every affected archive revision even when preview, byte count, or range identity is unchanged. Continuity content shared by adjacent archive descriptors advances each affected row. Every relevant transcript mutation advances the window revision.

Projection update and authoritative mutation must commit atomically. If the selected event/projector transaction cannot maintain those fences, implementation stops and re-plans. No process descriptor cache is added.

New sessions are maintained incrementally. Existing sessions begin `index_required`. One explicit selected-fork maintenance command, never called by Runtime/startup, may index one session only when:

1. the session is not running/busy;
2. a durable exclusive maintenance lease rejects prompts, actions, message/part mutations, move, cleanup, and delete for that session;
3. indexing is bounded/resumable and never constructs a full array;
4. interruption leaves only staging/cursor state; and
5. one final transaction verifies the source fence, publishes all manifest rows/window state, and releases the lease.

If exclusivity, resume safety, or atomic final publication cannot be proven, the session stays `index_required`/failed. There is no startup scan or silent history loss.

### 2. Two Bounded Additive Routes

Add typed `GET /session/{sessionID}/transcript_window` returning one coherent bounded envelope:

- status `complete`, `index_required`, `indexing`, `index_failed`, `stale`, `revert_unrepresentable`, or `too_large`;
- source session/workspace identity, opaque source generation, and exact window revision;
- ordered preview-only archive descriptors with exact archive revisions;
- bounded current tail beginning at the latest complete indexed recallable cutover, inclusive;
- tail-local boundaries and minimal current facts needed after older bodies are absent; and
- declared body/message/part/text/descriptor counts.

Incomplete/unindexed/unrecallable compaction does not advance cutover. Its messages stay in the bounded tail or the route fails at the tail cap.

Keep `GET /session/{sourceSessionID}/compacted_range`, but replace exhaustive internals with manifest validation plus a bounded ordered row-range query. The built-in request supplies source generation, archive ID/revision, marker/tail/source identities, and all existing weak query fields.

Wire evolution is additive:

- preserve existing `reference`, `messages`, `complete`, and `notice` fields and existing query names;
- add strong source/archive fields and status;
- `complete=true` means one fully validated body;
- every stale/unavailable/malformed/partial/oversized response has `complete=false` and `messages=[]`; and
- preserve safe old-client decoding, not the current unsafe best-available partial-body behavior.

Both handlers enforce output limits while querying/building. They never call exhaustive `session.messages(...)` or `MessageV2.stream`, never construct a full-history JavaScript array, and never trust declared counts as client proof. If additive response shape proves impossible, stop for the external-contract decision.

### 3. Core And Runtime

Add immutable Core records for source/window/archive fences, preview descriptors, window status/facts, range status, and bounded diagnostics. Add `IOpenCodeTranscriptWindowSession` with one atomic `TranscriptWindow` and bounded recall. Built-in `IOpenCodeSession.Messages` becomes current-tail-only. Remove `IOpenCodeCompactionRecallSession`, the public control direct-recall convenience method, and body-bearing compaction-collapse/work-boundary shapes from repo callers.

Runtime owns exactly one immutable window and never stores a loaded archive. Recall results flow directly to the requesting control scope and never enter Runtime messages, snapshots, diagnostics, action facts, or caches.

Window refresh is conservative and serial:

1. capture session lifecycle generation, local relevant-event generation, tombstones, and operator revision;
2. fetch one bounded candidate outside `_stateLock` under one per-session window operation;
3. under `_stateLock`, discard the candidate if session/operator state changed or any relevant event occurred after capture—do not merge bodies by ID;
4. refetch at most three immediate attempts, then keep the last good bounded window, mark it stale/archive-ineligible, and schedule one debounced bounded retry; and
5. otherwise atomically publish the candidate and one coherent change event.

An ordinary stream EOF/network/parser/queue gap marks archive eligibility unknown and raises a foreground transcript change. No archive may be newly admitted until a complete fresh window arrives. Runtime does not block on UI/control lifetime and does not add replay or a cross-Runtime broker.

Each control serializes its own response to Runtime changes before applying replacement visual state. Exact source/archive fences are revalidated after recall I/O. A stale completion publishes no body.

Per-session window cancellation owns and drains its transport/parser task. Caller wait cancellation never authorizes a replacement request to overlap a cancellation-insensitive predecessor; the session remains stale/faulted until it drains. This rule is narrow to selected window/recall work, not a process-wide all-ingress coordinator.

### 4. Body-Free Snapshot Policy

Raise snapshot schema to 2 for the built-in windowed path. Store only source session/workspace identity, immutable source generation, preferences, title, checkpoints, notices, and bounded non-actionable presentation state. Store no messages, descriptors, tail copy, archive body, capabilities copy, pending actionable interaction, or render state.

Import reattaches the existing source identity, validates source generation to reject deletion/recreation, fetches the current bounded window and current actionable interactions, and only then mutates Runtime state. It does not restore a prefix, continue from embedded transcript data, or promise rollback ancestry/portable history. Schema 1 is rejected before Runtime mutation. `_lastRecoverableSnapshot` and `_restoredMessagePrefix` no longer retain bodies on the windowed path.

### 5. Controls Serial Transition And Materialization

Descriptor rows own preview/identity/count facts only and use the frozen lightweight template. A control has one serial transcript transition queue. For each latest candidate window or archive-ineligibility change it:

1. computes removed current-tail IDs and whether the active archive fence/eligibility changed;
2. synchronously removes affected focus/selection/anchors/menus and nulls affected visual content on the UI thread;
3. cancels archive and retired-message render/Markdown/tool/action work;
4. awaits owned tasks/continuations, purges caches/subscriptions/diagnostics, and clears raw/nested view state;
5. rechecks control/session/window generation and coalesces to the newest pending candidate; and
6. only then applies replacement descriptor/tail visual state or admits a new archive.

Failure after one-way retirement never reconstructs the old derived body state; the control shows bounded stale/error state and can rebuild only from the current bounded Runtime window.

One `ArchiveMaterializationScope` contains source/archive fence, per-source lease, linked CTS, request/parser/projection/render tasks, raw recalled messages, nested views, one loaded root, scope-local caches, focus/selection/anchor/bindings/subscriptions, and every archive-originated async action. Clipboard, copy, open/default-host bridge, `MessageInvoked`, deferred menu, and dispatcher continuations started from an archive view register with the scope before work starts.

Eviction is cancel → visual detach → drain/quarantine → purge → clear → lease release. Caller cancellation cancels only its wait. Cancellation-insensitive work keeps the source lease charged and blocks B until termination; logical control/session shutdown cannot release it early.

A small Controls-internal coordinator keyed by opaque source generation permits zero/one loading-or-loaded archive across controls for that source. It has no Runtime publication role and no global LRU/count policy. Same-source B asks the prior scope to evict/drain, awaits release, then revalidates its ticket before transport.

`ShowCompactionMarkers=false`, recall disable/capability loss, descriptor removal, collapse, source/window replacement, stream archive-ineligibility, reset, and disposal all enter the same transition. While loaded, a disposable ancestor `IsVisibleProperty`/visual-parent watcher checks `IsEffectivelyVisible`; hide starts eviction. `OnDetachedFromVisualTree` is the safety net. `EvictCompactedTranscriptAsync` starts visual release synchronously on UI and returns the drain wait.

Built-in/window-aware sessions receive the hard guarantee. A legacy non-window session may render only a candidate current tail after transcript-specific limits and rejects top-level body-bearing compaction data without traversing nested bodies; archive recall is disabled. Unrelated optional custom adapter surfaces retain current behavior and are not completion evidence for this built-in memory fix.

### 6. Zellij SampleHost Transition

For each render generation:

1. determine the actual `willDetach` set from current visual parents/slot children and the chosen stable-refresh/rebuild/stacked/placeholder path, not only `_mountedPaneControls` or next-visible IDs;
2. start `EvictCompactedTranscriptAsync` for every control whose visual parent/slot child will change, including logically still-visible controls that will be replaced/reparented;
3. retain the returned tasks across canceled/superseded generations;
4. commit existing placeholders/detach;
5. await all inherited/current drains and revalidate generation; and
6. only then hydrate/attach incoming controls.

Controls proven to remain attached are not needlessly evicted. Hidden pane session/pending/task/unread state remains bounded and active. Return starts with descriptors/current tail and no archive.

## Frozen Initial Component Limits

These are private implementation constants. Phase-specific evidence may tighten them. Raising one requires a recorded plan/human decision.

| Surface | Limit | Failure |
| --- | --- | --- |
| Archive descriptors | 512 rows, 2 MiB normalized | Reject window; no full fallback. |
| Descriptor visuals | 32 MiB estimate, 8,192 view/control/binding/automation nodes | Reject before collection swap. |
| Identity/reference | 4,096 UTF-16 units | Reject envelope/range. |
| Summary preview | 512 UTF-16 units | Explicit display truncation; no full summary in descriptor. |
| Legacy index | 256 identities/8 MiB metadata per batch; one 32 MiB body row; 64 MiB transient | Fail/resume staging; no partial publication. |
| Window or archive decoded body | 32 MiB, identity encoding | Reject before DOM/publication. |
| Window/archive messages and parts | 4,096 / 32,768 | Reject entire window/range. |
| Window/archive retained text | 8,000,000 UTF-16 units | Reject entire window/range. |
| Normalized tail/archive estimate | 64 MiB each | Reject before publication. |
| Tail derived presentation | 96 MiB, 32,768 view items, 16,384 Markdown blocks, 65,536 inline nodes | Use complete selectable plain-text fallback; fault if still over. |
| Archive derived presentation | 64 MiB | Reject/evict before visual publication. |
| Selected-route JSON complexity | depth 64; 1,000,000 tokens; 250,000 properties/elements | Streaming preflight rejects before DOM. |
| Tail message/Markdown caches | 256 entries/32 MiB; 128 entries/16 MiB | Byte-aware LRU. |
| Composer history | 50 entries/512,000 UTF-16 units; sent entries source-ID-scoped | Drop oldest; retire sent entries with tail IDs. |
| Snapshot/autosave file/object | 8 MiB plus same depth/text/count limits | Reject before transform/state mutation/write. |
| Selected-route error body | 64 KiB | Fixed generic error; do not retain oversized raw text. |
| Window/archive request | 30 seconds; one operation per session/source slot | Cancel/drain; quarantine and block overlap if insensitive. |
| Per-source archive reservation | Conservative transport + parser + normalized + derived peak, capped at 192 MiB | Reject before I/O/allocation if reservation cannot be proven. |

Sidecar output construction, Runtime counting/preflight, normalized models, Controls estimators/caches, and persistence enforce their own limits. A sidecar declaration never bypasses client validation.

Current-tail normalized overflow faults rather than truncates. Rich complexity may fall back to complete selectable plain text; if that still exceeds limits, no partial visual transcript is attached. Archive oversize leaves the row collapsed with a fixed safe-limit error.

## Failure And Concurrency Matrix

| Scenario | Required outcome |
| --- | --- |
| Indexed startup/reconnect | One bounded window request; no `/message`, `/turns`, or full fallback. |
| Unindexed legacy session | `index_required`; Runtime never scans. |
| Legacy index concurrent mutation | Maintenance lease rejects mutation/action; stale lease/checkpoint fails with no publication. |
| Event during window fetch | Discard candidate and bounded-refetch; never body/revision merge by ID. |
| Repeated event churn | After three retries retain last good bounded state, disable archive admission, debounce one retry. |
| Stream gap/fault | Mark archive ineligible; control transition evicts loaded archive; fresh complete window required. |
| Live compaction | Control drains former-tail visuals/tasks/caches before applying candidate tail. |
| Collapse in flight | Null visual, cancel/drain, no body applies. |
| A→B across two controls | Per-source A reaches drained lease release before B transport count becomes one. |
| B fails | Zero loaded archives; A is not restored. |
| Archive body mutation/removal | Affected archive revision changes; stale loaded/recall result is evicted/rejected. |
| Clipboard/open callback hangs | Scope remains charged/quarantined; B cannot start. |
| Direct/ancestor hide/detach | Visibility watcher or detach safety starts eviction; return does not recall. |
| Marker/recall capability becomes ineligible | Evict before local row hide/removal. |
| SampleHost same-visible rebuild/reparent | Actual `willDetach` control drains before incoming hydration. |
| Superseded SampleHost generation | Drain task is inherited, not abandoned. |
| Snapshot source recreated/missing | Reject before mutation; no embedded transcript fallback. |
| Old/new range client | Old fields decode; new strong fields validate; non-complete body is empty. |
| Cancellation-insensitive window/recall/action | Operation/source slot stays blocked until task termination. |

## Implementation Sequence

### Phase 0 — Feasibility, Inventory, And Instrumentation

- Confirm the synchronized projector can atomically maintain source/window/archive fences for all four message/part mutation classes.
- Freeze the exact symbol-level selected-route call boundary: new window handler, existing compacted-range handler, their storage helpers, and Runtime callers. Add a static banned-call check proving those handlers/helpers cannot call exhaustive `session.messages`/`MessageV2.stream`.
- Inspect normal prompt/compaction paths used by the measured workflow and add sidecar high-water diagnostics. Do not rewrite adjacent actions unless profiling proves them causal.
- Add deterministic estimator arithmetic, owner-ledger design, request/body/message/part visit counters, and sanitized stage diagnostics.
- Define focused fixtures and phase-specific proof commands. Do not claim proof for components not yet implemented.
- Stop before Phase 1 if atomic projection is infeasible.

### Phase 1 — Selected Sidecar Projection And Routes

- Add window/archive projection storage and exact source/archive revisions.
- Add exclusive resumable legacy indexing and all mutation/invalidation handling.
- Add typed `transcript_window`; replace compacted-range internals while preserving additive shape.
- Enforce sidecar output/count limits before materialization.
- Test no/one/multiple/incomplete/malformed compactions, all four body mutation classes, continuity rows, stale fences, exclusive index, interruption/resume, exact/one-over limits, and old/new response decoding.
- Regenerate SDK only if the typed API requires it.
- Produce an upstream source commit on an approved branch/ref; do not update parent gitlink to a local-only commit.

### Phase 2 — Core, Runtime, And Body-Free Snapshots

- Add window/descriptor/fence/status contracts; remove body-bearing recall/collapse surfaces and update repo callers.
- Replace full message bootstrap/refresh with one bounded window.
- Implement event-generation discard/refetch, stream archive-ineligibility, exact recall validation, and per-session operation drain.
- Migrate current consumers to tail/window facts/current routes or explicit fail-closed behavior.
- Remove full-history diagnostics, recoverable snapshots, restored prefixes, and temporary owners.
- Implement schema-2 body-free reference/presentation import/export and reject schema 1.

### Phase 3 — Controls Residency And Hard Eviction

- Add lightweight descriptor rows/template and null loaded-content presenter.
- Add the serial transition queue, retired-tail task/cache purge, and one materialization scope.
- Track archive-originated clipboard/copy/open/event/menu/dispatcher work in the scope.
- Add per-source zero/one coordinator, cancellation/quarantine, local eligibility, effective visibility, lifecycle method, and detach safety.
- Add exact-limit, owner-ledger, weak-root, A→B, event-gap, live-cutover, feature-toggle, blocked-action, and visual parity tests.

### Phase 4 — SampleHost Actual-Detach Integration

- Compute `willDetach` from actual visual/slot commit operations.
- Start/retain drains across all stable/rebuild/stacked/placeholder/generation paths.
- Await before hydration and preserve hidden lightweight state.
- Test map drift, stable refresh, same-visible rebuild, stacked reparent, workspace switch, superseded generation, focus restoration, and return without archive.

### Phase 5 — Provenance, Docs, And Final Proof

- Publish/prove upstream commit reachability, then update parent gitlink, expected source commit, SidecarEnsure pin, dev stamp, tests, and current truth together.
- Reject the stale release binary; validate only the exact current-RID `1.16.2-avalonia.dev` artifact stamped to the new source commit. New release publication is separate.
- Update `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, `docs/reference/compatibility-versioning.md`, affected test-selection guidance, and one durable decision. Update repo-map only if paths change.
- Run targeted current-doc scans for old full-message bootstrap, body snapshot, recall API, and selected release claims. Historical plans remain historical.
- Reconcile this plan's proof receipts, manual ledger/checkpoint, artifact identity, and task commit.

Likely changed surfaces:

- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`;
- Runtime session, protocol/transport, snapshots, diagnostics, and one narrow window partial;
- Controls transcript/view-item/render/cache/lifecycle/XAML files plus narrow transition/scope/coordinator files;
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`;
- matching Core/Runtime/Controls/API/DebugHost/SampleHost tests;
- selected upstream session storage projection/migration, HTTP API group/handler, bounded query/index source, tests, and generated SDK only when required;
- directly affected reference/decision/current-state/test-selection docs.

## Requirement-To-Proof Matrix

Legend: **S** source review, **D** deterministic executable, **A** exact artifact, **M** manual/profile.

| Requirement | Proof |
| --- | --- |
| R1 | **S/D:** descriptors + one Runtime tail + 0/1 per-source archive; no body snapshot/descriptor. **A:** bounded bootstrap/recall. |
| R2 | **D:** owner ledger/weak roots for payload, full summary, prompt copy, view, render, Markdown, visual, binding, cache, callback, parser. **M:** heap roots absent. |
| R3 | **D:** gated two-control A→B; B request stays zero until A scope/action drain and lease release. |
| R4 | **D:** direct/ancestor hide and SampleHost switch/return preserve lightweight state, no archive reload. **M:** repeated workspace switching. |
| R5 | **S/D:** selected handlers/helpers banned from exhaustive calls; startup/reconnect/resize/attach/switch request log and archived-body visits stay zero. **A:** exact route counters. |
| R6 | **D:** rich/plain tail scrolling, copy/selection, Task/Todo, continuity, active output, pending state, anchors. **M:** visual smoke. |
| R7 | **D:** lightweight descriptor node budget; only active row has non-null archive child. |
| R8 | **D:** stale/malformed/partial/oversize/cancel/quarantine failures publish no body and do not restore A. |
| R9 | **D:** exact/one-over selected route, descriptor, tail, archive, cache, snapshot, action, and reservation limits. |
| R10 | **D:** event-during-fetch, stream gap, body mutation, live cutover, local eligibility, multi-control, generation, reset/dispose/snapshot races. |
| R11 | **A:** exact stamped dev artifact with three uniquely identified compaction intervals, bounded window, third-row recall, mutation invalidation, reconnect, and no full fallback. |
| R12 | Exact source/gitlink/stamp reachability, docs/contracts/tests, validation/manual ledger, and local task commit. |

Weak-reference checks are secondary tripwires: create targets in non-inlined helpers, release locals/closures, drain operations/dispatcher, assert owner ledger zero, then one bounded full-GC/finalizer cycle. Never assert committed-page return as correctness.

## Final Validation Commands

Implementation added the exact focused tests and completed these final gates:

1. focused upstream package tests/typecheck/SDK generation from approved package directories;
2. focused Core/Runtime/Controls/SampleHost tests and appropriate solution build, timeout at least 600 seconds;
3. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`, timeout at least 600 seconds;
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`, timeout at least 1,800 seconds;
5. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"`, timeout at least 1,800 seconds;
6. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=ControlRichSurface"`, timeout at least 1,800 seconds;
7. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`, timeout at least 1,800 seconds;
8. final `bash scripts/run-slow-tests-with-sidecar.sh`, timeout at least 1,800 seconds or 3,600 seconds for cold provisioning;
9. docs checks, exact diff, outgoing history, upstream reachability, gitlink/pin/stamp review.

The exact-artifact scenario uses source-dev launch disabled, isolated state, deterministic provider/fixture, at least three compaction intervals, body mutation/revision rejection, older-row recall, immediate continuity, reconnect, no full-history bootstrap, and hard local eviction. It never asks an LLM to judge output.

## Manual Memory And Responsiveness Protocol

This is implementation-closeout evidence, not planning evidence:

1. Use one exact candidate build/artifact; record host and sidecar PIDs separately.
2. Warm JIT, fonts, Avalonia, and Skia before baseline.
3. Use sanitized large Markdown/tool data, at least three compactions, two SampleHost workspaces/panes, rich/plain tail paths, and repeated archive actions. If the final claim includes the original private conversation, use an operator-controlled sanitized copy or retain that limitation.
4. Capture collapsed baseline, A load/collapse, B load, ten A/B cycles, live cutover, direct/ancestor hide, workspace switch/return, detach/reattach, reconnect, resize, and blocked clipboard/open cancellation.
5. Record managed heap/allocation/Gen2/LOH and root evidence; host working/private bytes; native Avalonia/Skia attribution; sidecar working/private bytes; descriptor/tail/archive owner counts; and per-stage high-water counters.
6. Acceptance requires zero retired archive/former-tail managed roots, exactly 0/1 source archive, no archive-count-linear retained body growth after warmup, bounded component high-water counts, and no repeated workspace-switch degradation. Working set may plateau above baseline; exact return is not required.
7. Record the explicit manual QA checkpoint, covered workload, observed plateau/trend, untested platforms, attribution limits, and user acceptance/rejection.

Agents must not launch the GUI without explicit authorization for that exact validation.

## Max-Confidence Review Record And Findings

| Lane | Task/session | Verdict |
| --- | --- | --- |
| Plan v1 comprehensive | `session-id-0257` | comprehensive-complete |
| Runtime/sidecar specialist | `session-id-0256` | specialist-complete |
| Controls/Avalonia specialist | `session-id-0255` | specialist-complete after aligned retry |
| Lifecycle/persistence specialist | `session-id-0254` | specialist-complete |
| Validation/memory specialist | `session-id-0253` | specialist-complete |
| Plan v2 holistic challenge | `session-id-0252` | comprehensive-complete; PV2-01..12 |
| Plan v3 holistic challenge | `session-id-0251` | comprehensive-complete; PV3-01..14 |
| UI parity brief | `session-id-0250` | specialist-complete; no finding |
| Plan v4 holistic challenge | `session-id-0249` | comprehensive-complete; PV4-01..15 |
| Repeated-expansion root cause | `session-id-0248` | comprehensive-complete; reduced Plan v5 recommended |
| Plan v5 targeted remediation | `session-id-0247` | targeted-verified; no material finding |
| Phase 0 atomicity/index feasibility | `session-id-0246` | comprehensive-complete; conditional GO |
| Cumulative sidecar count root cause | `session-id-0242` | specialist-complete; empty-array count defect and boundary-test timing identified |

Earlier MC/PV2/PV3 findings remain preserved by mechanism: authoritative bounded route provenance, body-free descriptors, Runtime consumer migration, hard eviction/drain, revisioned stale recall, body-free persistence, explicit limits, per-source archive ownership, null-content visuals, exact-artifact/manual proof, and accurate per-control cache wording. Plan v5 supersedes their over-broad interim implementations.

Plan v4 findings are dispositioned against locked current scope:

| ID | Disposition | Plan v5 resolution |
| --- | --- | --- |
| PV4-01 Archive/source revision misses body-only mutation | Accepted | Every affected archive revision and window revision advances for all four body mutation/removal classes, including shared continuity. |
| PV4-02 Refresh can lose/mis-version post-barrier events | Accepted | No ID merge; any relevant event discards candidate and bounded-refetches before apply. |
| PV4-03 Independent Runtime cannot synchronously drain another Runtime's control | Rejected as current-scope overreach | Remove cross-Runtime publication guarantee/broker; each subscribed control serially evicts on its own source event/gap and exact recall fences stale results. |
| PV4-04 Participant barrier failure/registration/reentrancy | Accepted by simplification | Remove Runtime→UI participant barrier; per-control one-way transition queue owns drain without blocking Runtime. |
| PV4-05 Legacy index lacks mutation concurrency | Accepted | Durable exclusive not-busy maintenance lease and atomic final publication; otherwise remain unindexed. |
| PV4-06 Page-streamed mutating actions are not atomic | Rejected from this task | Remove fork/share/cleanup rewrite and global action claim; promote separately if profiling/current workflow requires it. |
| PV4-07 Exhaustive-history audit is deferred | Accepted in narrowed scope | Freeze symbol boundary/static ban for the two selected routes; profile normal prompt/compaction path without claiming all-sidecar migration. |
| PV4-08 Aggregate formula conflates source/control owners | Accepted | Remove theoretical 1,588-MiB formula; instrument/count every Runtime/control owner and validate measured no-linear-growth behavior. |
| PV4-09 Archive clipboard/open tasks are unowned | Accepted | Every archive-originated async action registers in the materialization scope and drains/quarantines before lease release. |
| PV4-10 SampleHost misses logically visible controls it detaches | Accepted | Derive actual `willDetach` from visual/slot commit operations, not only maps/visibility IDs. |
| PV4-11 Async custom-adapter results bypass aggregate gate | Deferred adjacent scope | Remove all-surface adapter hardening; built-in/archive-mediated owners remain bounded and host-direct advanced results are caller-owned. |
| PV4-12 Sidecar producer queues are unbounded | Accepted only for selected routes | Bound route construction/transport; global queues are deferred unless profiling makes them causal. |
| PV4-13 Range compatibility is conditional | Accepted | Freeze additive old fields/query names plus strong fields/status; unsafe partial-body behavior is not preserved. |
| PV4-14 Phase 0 asks proof from nonexistent components | Accepted | Phase 0 is feasibility/inventory/instrumentation; executable gates move to owning phases/final candidate. |
| PV4-15 Upstream publication is absent from ledger | Accepted | Add explicit approved-ref/authorization/credential/reachability ledger row and local-only gitlink prohibition. |

No raw reviewer transcript is stored here.

The terminal targeted review covered mutation revisions/event ordering; removal of global/lineage/action overreach; exclusive legacy indexing; archive async ownership/per-source A→B/actual visual detach; additive wire shape; phase sequencing; publication ledger; body-free snapshots; UI parity; and status/ledger agreement. It returned: `no material findings found under the stated coverage`.

## Parent Coverage Register

| Obligation | Authority | Owner/challenger | Evidence boundary | State after Plan v5 | Result/remaining proof |
| --- | --- | --- | --- | --- | --- |
| R1-R12 coherent traceability | User + max-confidence | First-wave comprehensive / root cause / targeted reviewer | Plan/current source/docs/tests | covered | All accepted mechanisms mapped; execution later. |
| Selected route projection/index/fences | Custom-sidecar policy | Runtime specialist / PV4+root cause / targeted reviewer | Selected schema/projector/handlers | covered | PV4-01/02/05/07/12/13 verified. |
| Runtime one-window/snapshot ownership | Host residency requirement | Lifecycle specialist / root cause / targeted reviewer | Runtime/Core/snapshots | covered | Participant/lineage/global ingress removed and adjacency verified. |
| Controls archive/tail/action drain | Full host eviction | Controls specialist / PV4+targeted reviewer | Controls/XAML/Avalonia APIs | covered | PV4-04/09 and prior owner mechanisms verified. |
| SampleHost actual visual transition | Host shell boundary | Lifecycle specialist / PV4+targeted reviewer | All detach/slot/grid paths | covered | PV4-10 verified. |
| Component limits/profiling proof | Memory outcome | Validation specialist / root cause / targeted reviewer | Selected route/host owner graph | covered | PV4-08/12/14 proof routes verified; execution later. |
| UI parity precedent | UI gate | `session-id-0250` | Current local UI + WAI-ARIA | covered | Visual/headless/manual proof later. |
| Artifact/publication/manual resources | Repo completion policy | Later implementation owner | Unavailable during planning | blocked as execution evidence, not planning | Ledger rows below. |

Plan v5 is a material simplification, not another additive architecture. Terminal targeted review `session-id-0247` verified PV4-01..15 and removed-mechanism adjacency with no material finding. No further planning review is required; implementation needs a later explicit prompt.

## Human Decisions

No current product/design decision is required.

Conservative defaults:

- preserve legacy sessions only through exclusive bounded indexing; otherwise fail `index_required`;
- keep range wire shape additive and remove unsafe partial-body application;
- use exact opaque source/archive equality fences, not rollback ancestry graphs;
- keep Runtime UI-independent and serialize eviction/application per control;
- enforce one archive per source across Controls, not speculative process-global LRU/dedup;
- store no transcript body in built-in snapshots;
- leave unrelated sidecar actions/global queues/custom adapters unchanged unless causal evidence promotes them;
- reject the stale release and validate an exact stamped dev artifact.

Conditional future decisions only: breaking range shape if additive evolution is impossible, abandoning legacy preservation if exclusive indexing is infeasible, raising a frozen limit, or broadening scope after profiling identifies an excluded subsystem.

## Blockers And Residual Risks

- No planning-critical blocker remains. The rows below are implementation/runtime/manual proof limits, not planning gaps.
- Atomic projection/revision publication and exclusive legacy indexing are source-planned. Failure invokes the mandatory stop conditions; no full fallback.
- Exact route/artifact behavior is implemented and passes the selected current-RID artifact suite **54/54**; Windows/manual performance attribution remains separate.
- The reported allocation split is unknown. Final causal/performance claims require separate managed/native/sidecar evidence.
- The original persisted conversation is private operator state; synthetic proof does not prove that exact database.
- Cancellation-insensitive archive actions can quarantine one source slot until termination.
- Excluded sidecar/global mechanisms remain future caveats, not current blockers. Promote only with evidence/user authority.

## Mandatory Implementation Stop Conditions

Stop and re-plan or ask the named conditional decision if:

1. authoritative mutation and projection/revision cannot share one transaction;
2. legacy indexing cannot obtain durable exclusivity/quiescence;
3. either selected route must hydrate full history before enforcing bounds;
4. event-during-fetch cannot safely discard/refetch within the bounded policy;
5. an archive-originated operation cannot be tracked through drain—keep the source quarantined and admit no B;
6. SampleHost cannot identify every actual detachment before incoming hydration;
7. additive compacted-range response compatibility is impossible;
8. the approved upstream commit cannot be published/reached or exact stamped artifact cannot run the route scenario; or
9. profiling attributes the reported growth primarily outside the scoped owner graph.

## Flat Done Ledger

- [x] Captured the host memory/workspace-switch outcome and locked descriptor+tail+0/1 archive model.
- [x] Re-read repo authority and verified the exclusive task worktree.
- [x] Audited current Core, Runtime, Controls, SampleHost, snapshots, caches, selected source, tests, and history.
- [x] Completed Plan v1 first-wave comprehensive/specialist coverage.
- [x] Completed and dispositioned Plan v2, v3, and v4 holistic challenges.
- [x] Completed the UI Affordance Precedent Brief.
- [x] Changed strategy after repeated plan-changing waves and completed root-cause replan `session-id-0248`.
- [x] Replaced over-expanded Plan v4 with reduced frozen Plan v5 and dispositioned PV4-01..15.
- [x] Completed targeted Plan v5 remediation review `session-id-0247`; no material finding required another edit/recheck.
- [x] Marked Plan v5 planning-saturated and reconciled status, coverage, findings, blockers, and ledgers.
- [x] Validated Markdown/diff integrity and prepared the repo-required local plan commit.
- [x] Froze implementation state as not started and received the later explicit implementation request.
- [x] Completed Phase 0 atomicity/exclusivity feasibility review `session-id-0246`: synchronized projection is transaction-atomic; durable indexing needs new admission/lease/direct-writer coverage and bounded part paging.
- [x] Implement Phase 1 selected-sidecar projection, indexing, bounded routes, focused proof, publication, and reachable gitlink selection.
- [x] Implement Phase 2 Core/Runtime bounded-window ownership and body-free snapshots; Runtime primary and fast coverage pass.
- [x] Complete Phase 3 closeout for Controls residency, hard eviction, action draining, per-source exclusivity, and parity UI; descriptor/materialization replacement coverage passes and the ten superseded legacy body-bearing test methods are deleted.
- [x] Implement Phase 4 SampleHost actual-detach draining; the SampleHost suite passes with exact pre-detach drain selection across stable, refresh, rebuild, hidden, placeholder, and reparent paths.
- [x] Complete Phase 5 provenance, docs, exact-artifact, automated validation, final direct review, and local task-branch handoff.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Upstream source publication | R11, R12 | Explicit authorization and credentials to publish remediation commit `3b475cb33cd8c9de28f066ad6cffa24e0bfa727b` to the approved upstream branch | External mutation required new authorization; prior authorization covered only `788875bf61cb0aa612f63a069d5eef4e747b099e` | None; no local-only parent gitlink commit | Authorized in current thread | Resolved | Published and verified exact equality at `origin/avalonia/compaction-memory-windowing`. |
| Wire-count follow-up publication | R11, R12 | Explicit authorization and credentials to publish exact local commit `e5f6677bb5d7e9a8a2d77ce3bbd8a11a12f1c53c` to `origin/avalonia/compaction-memory-windowing` | External mutation required a new exact-SHA authorization because the earlier authorization covered only `3b475cb33cd8c9de28f066ad6cffa24e0bfa727b` | None; no local-only parent gitlink commit | Authorized in current thread | Resolved | Published, verified at the approved remote branch, and selected by the candidate gitlink and pins. |
| Turn-count follow-up publication | R11, R12 | Explicit authorization and credentials to publish exact commit `bfaa0e0aa94b8e016b6817eeb39465d8ba0f660d` to `origin/avalonia/compaction-memory-windowing` | The exact `e5f6677bb5d7e9a8a2d77ce3bbd8a11a12f1c53c` artifact exposed a distinct optional-turn encoding mismatch and external mutation required another exact-SHA authorization | None; no local-only parent gitlink commit | Authorized in current thread | Resolved | Published, verified at the approved remote branch, and selected by the candidate gitlink and pins. |
| Empty-array follow-up publication | R11, R12 | Explicit authorization and credentials to publish exact commit `9d8ba362e41d5c6a331e73e12b525281d71c2f0f` to `origin/avalonia/compaction-memory-windowing` | Cumulative exact proof exposed invalid zero counts for emitted empty arrays and external mutation required another exact-SHA authorization | None; no local-only parent gitlink commit | Authorized in current thread | Resolved | Published, verified at the approved remote branch, and selected by the candidate gitlink and pins. |
| Legacy-fit limit follow-up publication | R6, R9, R11, R12 | Final measured-fit upstream commit `7771a9dfc66591c303c53e6915f3d6d33261642c` on `origin/avalonia/compaction-memory-windowing` | Seven copied source-dev sessions exceed the original frozen 8M-text/32-MiB-body fit; one 67.4-MB-at-rest session also exceeds the original decoded archive ceiling; parent selection cannot record a local-only gitlink | None; message/part/descriptor caps remain unchanged | Exact-SHA push authorized in current thread | Resolved | Published and verified at the approved remote branch; final text/body limits are 80M/80 MiB with proportionate 192-MiB Runtime normalized and 384-MiB Controls source reservations. |
| Chronological legacy-range follow-up publication | R5, R8, R10, R11, R12 | Exact upstream commit `0af0eb62d6292f617e20d3ec802b692c08b78a5b` on `origin/avalonia/compaction-memory-windowing` | Four descriptors in the formerly oversized copied session index successfully but recall stale because imported message IDs are not chronologically lexical; parent selection cannot record a local-only gitlink | None; range/tail queries and mutation ownership use the indexer's existing `(created time, ID)` order | Exact-SHA push authorized in current thread | Resolved | Published and verified at the approved remote branch; source regression passes **11/11 with 120 assertions**. |
| Multi-marker legacy-index follow-up publication | R5, R8, R9, R11, R12 | Exact upstream commit `c86798d049182404ac3308e7a2719a80ca67b329` on `origin/avalonia/compaction-memory-windowing` | One copied descriptor still recalled stale because a legacy prompt span contained two compaction markers and incremental counts stopped at the first marker while the second marker defined the published range | None; recompute exact counts through the existing bounded 256-message pager without constructing a full archive | Exact-SHA push authorized in current thread | Resolved | Published and verified at the approved remote branch; multi-marker chronological regression passes within the **11/11**, 120-assertion focused source suite. |
| Exact selected route artifact | R2, R5, R10, R11 | Current-RID `1.16.2-avalonia.dev` artifact stamped to published selected follow-up `c86798d049182404ac3308e7a2719a80ca67b329` | Requires forced exact-source build and live route validation after pin alignment | No bypass; source/fake-server proof remains supplemental | Not applicable | Resolved | Forced exact-source provisioning passes; executable SHA-256 is `3db1039b1924bb354bb4e8ba8094669a80abe9df38a5266104e0dbc38dd30542`; exact `Risk=RuntimeSidecar` passes **54/54** and complete all-slow passes Runtime **16/16**, Controls **19/19**. |
| Reported legacy conversation | Final claim for original data | Operator-controlled sanitized copy or explicit bounded-index/profile checkpoint | Real database required explicit authorization and transcript content must not be emitted | No synthetic bypass; exact selected artifact must exercise the copied database while reporting only bounded status/count evidence | Operator explicitly authorized mutation of `source-dev`, waived backup, and prohibited touching `v0.1` | Resolved | Exact selected artifact reindexed affected sessions; **939/939** windows and **87/87** archives route as `complete`, with zero maintenance/admission/staging residue and no transcript content emitted. |
| Windows managed/native/profile and visual proof | Final 20 GiB/responsiveness/UI claim | Explicit operator authorization and manual QA checkpoint | GUI launch is prohibited by default and requires the operator's Windows environment | Automated ownership proof cannot substitute | Not requested; no acceptance inferred | Open conditional manual claim | Request the exact run only when the operator wants the final performance/UI claim. |
| Representative component-limit fit | R6, R9 | Phase-specific deterministic fixtures and final profiling | Manual attribution still needs operator authorization; deterministic implementation proof is agent-runnable | None; limits may tighten, raising requires decision | Not needed for deterministic proof | Resolved for automated scope | Exact/one-over limits and ownership fixtures pass; manual managed/native plateau attribution remains tracked in the Windows row. |

No bypass is currently accepted.

## Implementation Handoff

Plan v5 is planning-saturated and automated implementation closeout is complete. The final task-branch commit preserves the atomic projection, exclusive index, selected-route bounds, per-control drain, exact-artifact, publication, copied source-dev migration, docs, validation, and manual-ledger evidence above; only manual Windows/profile/visual claims remain intentionally unaccepted.
