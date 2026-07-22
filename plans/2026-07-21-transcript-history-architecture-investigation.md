# Clean Candidate B Transcript History Implementation Plan

Date: 2026-07-21

Status: initial selected-direction plan, intentionally written before the requested later max-confidence investigation. Candidate B is selected as the current direction. This file authorizes planning only: do not implement, stage, or commit product/test changes until a later explicit implementation request follows the max-confidence review.

## Resume Here

- Worktree: `/home/operator/source/repos/worktrees/event-runtime-convergence-plan`
- Parent branch: `ai/event-runtime-convergence-plan`
- Upstream branch retained for any later authorized source work: `avalonia/event-runtime-convergence-plan`
- Read this file first, then read `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md` for incident proof.
- Treat `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md` as a rejected-for-current-scope alternative, not implementation authority or a runtime fallback.
- The existing uncommitted Runtime/test idle-barrier candidate is evidence only. A later implementation must replace/delete it rather than stage or extend it.
- The next authorized activity is a later explicit max-confidence investigation of this plan. Do not start that investigation or implementation from this update alone.

## Goal

Replace the custom repeatedly refreshed transcript-window replica with the clean Candidate B model:

1. upstream persisted messages and ordinary cursor pagination remain the only archive-body authority;
2. the event stream remains the authority for the mutable live tail;
3. the sidecar persists one small metadata-only index row per completed compacted region;
4. the sidecar catalog API generates an end-exclusive ordinary-message cursor and returns the exact region message count;
5. Runtime uses the ordinary message API to page directly into a selected region and owns deterministic page/event convergence and residency;
6. Controls project and virtualize compacted rows without owning sidecar transport or process-global archive coordination; and
7. all superseded transcript-window, range-recall, retry, stale-window, settlement, fixed-limit, and fallback machinery is deleted rather than retained beside the new path.

The final implementation must preserve current required archive behavior and prove every supported normal-operation HTTP/event overlap deterministically. It must not use timing, idle state, retry counts, fallback snapshots, polling, truncation, or arbitrary product limits as synchronization or correctness mechanisms.

## Plain-English Problem Statement

There are two independent input channels:

- SSE events say what is changing live; and
- HTTP reads return a snapshot or page of persisted state.

The current OpenCodeAvalonia compaction path repeatedly downloads a special authoritative transcript window while live events continue arriving. The two channels do not currently expose a common cut. An older or differently timed window can therefore overwrite state established by newer events.

The previous replan assumed the special window must remain and selected source revision numbers as the correct synchronization mechanism. Later discussion identified a more fundamental question: **could the special replace-the-current-window model be removed instead?** If normal persisted message pagination plus a compact-region index satisfies the product, most of the cross-channel replacement problem disappears.

## Corrected Shared Understanding

### Upstream already persists and reopens conversations

OpenCode TUI and Desktop are not ephemeral clients. They save and reopen sessions and messages through ordinary session/message APIs. OpenCodeAvalonia did not add basic conversation persistence or restart recovery.

The custom behavior added for OpenCodeAvalonia is richer:

- a bounded `transcript_window` aggregate;
- body-free archive descriptors;
- explicit compacted-range recall;
- current-tail turn facts;
- exact predecessor-summary continuity; and
- repeated authoritative window replacement after structural events.

The architecture question is about that richer archive/window model, not whether conversations survive restart.

### OpenCode compaction and UI collapse are different concerns

OpenCode compaction changes model context by producing a summary and moving forward from older conversational material. That is durable semantic behavior, not merely a visual fold.

The UI does not necessarily need the sidecar to materialize and repeatedly replace a complete display window. A sidecar can remain authoritative for persisted messages, compaction boundaries, summary identity, and compact-region metadata while Runtime/Controls own:

- which pages are resident;
- collapsed versus expanded presentation;
- virtualization;
- row-local loading; and
- release of materialized archive bodies.

### The persisted catalog is the compact-region index

Without metadata, a client would need to page through all history to rediscover compacted regions. Candidate B therefore persists a small metadata-only index. “Catalog” means the API representation of that same index; it is not a second body store or another transcript replica.

Normal compaction appends only the newest completed region row. It reads the latest cumulative predecessor summary and the new uncompacted region; it does not reread or resummarize every older compacted region. Normal restart reads the persisted index and does not rebuild it from message history.

The index returns stable boundary identities, the exact region message count, and a server-generated ordinary-message cursor for the end-exclusive marker. Runtime can then use upstream pagination directly. The cursor is a stateless bookmark, not a live database resource, and remains valid across later appends. Structural mutation events invalidate affected cached descriptors.

### Why not force everything through one channel?

An event-only client still needs a baseline for startup, restart, reconnect after a gap, and history loaded before the client existed. Making events the only channel would require a durable replay protocol and cursor lifecycle that current scope does not need.

A snapshot-only client would lose low-latency streaming or reintroduce polling.

The simpler objective is not literally one transport. It is to keep the mutable live tail event-driven, keep historical pages/catalog facts bounded and mostly immutable, and define one deterministic cut only where a live HTTP hydration can overlap events.

### Event Edge was directionally correct

Both upstream TUI and Desktop are event-driven after hydration. The Event Edge refactor was therefore not unnecessary. It removed broad refresh dependence and moved direct facts onto their natural event path. The defect is that OpenCodeAvalonia retained a second mutable authoritative transcript-window replacement without a reliable event/snapshot cut.

## Confirmed Incident Mechanism

The exact incident remains authoritative and is not reopened by this architecture question:

1. the sidecar completed compaction and returned one current message plus one complete archive descriptor;
2. synchronized message/part events were already queued but not yet applied by C# Runtime;
3. Runtime concurrently fetched and merged the HTTP transcript window;
4. its local revision did not reflect those queued events;
5. the merge removed or archived a message still needed by a queued part event;
6. the queued part event then found no owning message and faulted the Runtime subscriber; and
7. Controls received a stale descriptor window and correctly rendered no `Compacted` row.

This proves that the current heuristic replacement merge is unsafe. It does **not** by itself prove that revision-fenced replacement is the only acceptable architecture.

Sanitized evidence, failed candidate history, exact component ownership, and validation history remain in `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`.

## Medium Upstream Client Investigation

This investigation was intentionally bounded. It traced the state acquisition and live-update paths used by TUI and Desktop; it did not attempt a whole-upstream audit.

### TUI: normal message hydration plus explicit in-flight event protection

Relevant code:

- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sdk.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/event.ts`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync-v2.tsx`
- `upstream/opencode/packages/opencode/test/cli/cmd/tui/sync-live-hydration.test.tsx`
- `upstream/opencode/packages/opencode/test/cli/tui/sync-v2.test.tsx`

Observed shape:

1. TUI listens to global events and ignores the companion `sync` envelope.
2. The established message model hydrates at most 100 recent messages through `session.messages(...)`.
3. During that HTTP hydration, it tracks message and part identities touched by live events.
4. When the response arrives, touched live values/removals win over stale response values; event-only rows are retained inside the bounded 100-message window.
5. Tests specifically prove that stale hydration cannot erase streamed text, resurrect a removed message and its parts, or discard a live row added while hydration is in flight.
6. The newer `SyncV2` path uses a clearer protocol: begin buffering session events, capture the pre-hydration state, load the snapshot, install it, then replay buffered events. Event ids are deduplicated.
7. After hydration, the TUI primarily follows events rather than repeatedly replacing the transcript with an archive/window aggregate.

Conclusion: TUI synchronization is not merely a timing guess. It establishes a deterministic local cut around one bounded hydration request. It does not use source revision numbers, but its scope is simpler than OpenCodeAvalonia's current repeated transcript-window replacement.

Revision numbers could strengthen TUI reconnect and repeated-snapshot proof, but they are not automatically better for its current narrow hydration lifecycle. Exposing them is more than copying one field: normal route schemas/SDKs must carry the value, reset/generation behavior must be defined, and each client must decide when a snapshot covers or supersedes an event. TUI's existing tested buffer/touch model avoids that complexity for the race it currently owns.

### Desktop: shared web app, paged messages, direct event reduction

Relevant code:

- `upstream/opencode/packages/desktop/src/renderer/index.tsx`
- `upstream/opencode/packages/app/src/context/server-sdk.tsx`
- `upstream/opencode/packages/app/src/context/server-sync.tsx`
- `upstream/opencode/packages/app/src/context/directory-sync.ts`
- `upstream/opencode/packages/app/src/context/global-sync/event-reducer.ts`
- `upstream/opencode/packages/app/src/pages/session.tsx`

Observed shape:

1. Desktop embeds the shared `@opencode-ai/app`; the Electron renderer does not own separate transcript convergence.
2. The shared app fetches ordinary paginated `session.messages(...)` data, initially 80 messages and then older pages in batches of 200 using a cursor.
3. It applies message/part update, delta, and removal events directly into its local store.
4. It merges locally optimistic submitted messages into fetched pages until the server confirms them.
5. It batches/coalesces selected events for rendering efficiency, reconnects the event stream, refreshes broad state on connection events, and refreshes stale cached first pages by age.
6. It ignores the companion `sync` envelope and does not use transcript event sequence as a message-page fence.
7. No TUI or Desktop consumer of OpenCodeAvalonia's custom `transcript_window`/archive-recall contract was found.

Conclusion: Desktop can reopen and page backward through persisted history, but it does not implement the same sidecar-authoritative archive-window replacement model. Its normal page/event model has partial protections and may still permit a transient stale-page race, but it does not have the exact OpenCodeAvalonia compaction failure surface because it does not replace its live transcript with the custom compacted window.

## Separate The Concerns

The next investigation must not treat these as one mechanism:

| Concern | Required owner/fact |
| --- | --- |
| Durable sessions/messages across restart | Already upstream-owned persistence |
| Model-context compaction and summary | Upstream/sidecar semantic authority |
| Efficient discovery of compacted regions | Sidecar-owned persisted metadata index; catalog is its API representation |
| Which history pages are resident | Runtime ownership |
| Collapse/expand and virtualization | Controls/Runtime presentation ownership |
| Live current-tail updates | Event-driven Runtime replica |
| Historical body loading | Ordinary upstream message pages from a generated end-exclusive cursor |
| HTTP/event cut during a mutable read | Listener-first identity/tombstone preservation or buffer/install/replay |
| Runtime-owned optimistic/terminal rows | Runtime-local overlay, never sidecar history authority |

## Candidate A: Revision-Fenced Authoritative Window

Detailed design: `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md`.

Shape:

- keep `transcript_window` as the authoritative bounded base;
- expose synchronized EventV2 `seq` on normal event deliveries;
- relate event `seq` to `(sourceGeneration, windowRevision)`;
- retain durable-event, ephemeral-delta, optimistic, and Runtime-owned overlays;
- install/retire state by source revision; and
- make reconciliation results revision-identifying and success/failure total.

Benefits:

- mathematically identifies which synchronized events a window contains;
- handles repeated mutable window replacement, reconnect, and queued events;
- preserves current sidecar-authoritative archive model.

Costs:

- changes upstream event envelopes and SDK/runtime parsing;
- requires generation/reset semantics and strict revision comparison;
- requires a layered Runtime replica and typed reducer dispositions;
- retains repeated whole-window materialization and its state machine; and
- may solve complexity created by an architecture the product does not need.

Candidate A is not the selected implementation and must not survive as a runtime fallback or parallel code path. If a later max-confidence review proves a binding requirement that Candidate B cannot satisfy, implementation stops and this plan is rewritten; it does not silently combine both architectures.

## Candidate B: Paged Persisted Log Plus Compact-Region Index

Candidate B is selected with the following exact shape.

### Canonical data rule

- Upstream `MessageTable`/`PartTable` rows and ordinary message APIs are the only persisted transcript-body authority.
- The compact-region index stores metadata only. It never copies historical message or part bodies.
- The event-driven live Runtime replica remains authoritative for current mutable presentation state after hydration.
- No complete or partial `transcript_window` replica remains.

### Sidecar customization

Persist one row for each **completed** compacted region. The semantic row contains:

- session/source identity;
- stable region identity, using the compaction marker identity unless later source proof rejects it;
- start message identity, inclusive;
- compaction marker identity, end-exclusive;
- marker ordering facts needed to generate the normal opaque `before` cursor;
- exact message count for `[start, end)`;
- completed summary message identity and summary preview;
- predecessor-summary identity for region N>0; and
- no copied transcript bodies, mutable ordinal that forces suffix renumbering, whole-window revision, or persisted opaque cursor.

The public catalog response is a projection of those rows. It generates the opaque cursor from the current end marker when read. The cursor is not persisted and is not a lease or server-side resource.

Normal index maintenance is transactional and incremental:

1. upstream compaction persists its normal marker/summary/continuation facts;
2. durable compaction completion appends exactly one newest catalog row in the same authoritative completion path;
3. the new row is derived from the latest prior catalog row/summary and only the newly completed region;
4. normal compaction never scans, reloads, or resummarizes every previous compacted region;
5. message/part updates that affect indexed summary metadata update the affected row;
6. revert or deletion removes or reshapes only affected rows and predecessor links in the same durable mutation path; and
7. a crash cannot commit the completion fact without its catalog mutation or vice versa.

The normal path has no background index builder, staging manifest, maintenance lease, polling refresh, rebuild status machine, startup scan, or automatic repair fallback. A prerelease clean schema replacement is the default; no dual-read/write or legacy compatibility path is planned. If later authority requires preserving databases created before this index, that requirement must be promoted explicitly and planned separately rather than hidden in normal startup.

### Catalog and ordinary-page contract

The sidecar exposes one compact-region catalog API. For each region it returns the persisted descriptor plus a generated cursor positioned at the end-exclusive marker.

Runtime loads a region using the ordinary upstream message API:

1. begin at the region's generated end cursor;
2. page backward through ordinary messages;
3. continue until the catalog's exact message count has been obtained;
4. require the first returned identity to equal the catalog start identity;
5. require exactly the declared count with no duplicates or boundary crossing; and
6. obtain predecessor-summary continuity through an ordinary message identity/page route proven by the later review.

A transport page batch is not a product acceptance limit. If a region spans more than one normal page, Runtime continues through ordinary cursors until the descriptor count is satisfied. No truncation, maximum region count, fixed byte ceiling, or degraded partial region is introduced.

No dedicated `compacted_range` body endpoint is selected. If the later max-confidence review proves that ordinary APIs cannot retrieve exact predecessor continuity or cannot provide a coherent supported read, that is a plan blocker requiring an explicit design update—not permission to retain the old endpoint as a fallback.

### Runtime ownership

Runtime owns one centralized transcript hydration/reduction mechanism:

- subscribe before every initial mutable hydration;
- fetch the recent ordinary message page and compact-region catalog without allowing either response to replace event-established state blindly;
- preserve identities and tombstones touched by events while a read is in flight, or equivalently buffer/install/replay through one shared coordinator;
- reduce later message, part, delta, removal, compaction, and revert events directly in delivery order;
- serialize catalog reads on the same per-session event/application lane so later events queue behind the catalog-triggering event;
- cache catalog descriptors and generated cursors for the active session;
- treat cursors as stateless bookmarks that remain valid across later appends;
- invalidate only affected descriptors and in-flight historical loads after structural mutation events;
- load ordinary historical pages only for expanded/visible demand;
- retain loaded pages only while their owning UI state requires them, then release them on collapse, session change, reset, or disposal; and
- cancel retired reads by session/attachment generation so no late response can install into a new owner.

There is no process-global archive reservation, fixed archive byte budget, fixed retry count, busy/idle gate, delay, polling loop, stale-window projection, pending-identity disappearance test, or alternate snapshot path. A protocol mismatch fails the affected operation explicitly; it never silently installs partial or guessed state.

### Controls ownership

- Project one collapsed summary row per completed region in chronological position before the live tail; these are not arbitrary lines pinned to the top.
- Bind rows to Runtime catalog descriptors, not a global transcript-window revision.
- Expand a row by requesting its page-backed history from Runtime.
- Virtualize normal and expanded history so region size affects only demanded body work.
- Preserve exact summary preview, predecessor continuity, normal message rendering, and copy-only/no-active-action behavior for historical content.
- Keep transport, cursor, catalog mutation, process-static ownership, and stale-response logic out of Controls.
- Drain page/render ownership deterministically on collapse, detach, reset, session switch, and disposal.

### Deterministic synchronization cuts

| Operation | Selected cut |
| --- | --- |
| Initial recent-page and catalog hydration | Listener active first; identity/tombstone preservation or buffer/install/replay; no event-established fact may be overwritten |
| Normal live message/part/delta/removal | Direct ordered event reduction; no transcript HTTP refresh |
| Compaction completion | Catalog row is durable before event delivery; event-lane catalog read sees at least that completion while later events remain queued |
| Older ordinary-page load | Event-touched current values/removals win; event-only rows remain; boundary/count checks must hold after merge |
| Expanded region load | Descriptor-scoped generation plus the same touched/removal rules; structural mutation invalidates the load instead of retrying or degrading |
| Revert/delete | Direct removal plus affected descriptor/page invalidation; no whole-window replacement |
| Session switch/reset/disposal | Generation cancellation and awaited ownership drain; retired responses cannot publish |

The plan intentionally does not adopt source-sequence revision fencing. If the later review proves any remaining mutable read cannot satisfy its selected deterministic cut, that path blocks implementation and forces a plan correction; Candidate A does not run beside Candidate B.

### Cost model

- Cursor generation from one descriptor: O(1).
- Cached descriptor lookup in Runtime: O(1).
- Database seek to an end cursor: indexed lookup, approximately O(log N) in session messages.
- Loading one region: O(R) in the messages/parts actually requested for that region.
- Normal compaction catalog work: O(new region), not O(total transcript) or O(previous regions).
- Catalog read: O(C) in completed compacted regions, not O(total messages); the expected current shape is dozens rather than transcript-sized bodies.

Age does not make a historical region slower to find. The meaningful work is loading and rendering the selected region body, not generating or caching its cursor.

## Selected Direction

Implement only clean Candidate B after the later review gate. The six-lane product-source investigation that preceded this draft found that ordinary pages retain compaction history, TUI/Desktop use page-plus-event models, and the custom whole-window replacement is the divergent failure surface. The selected route preserves Event Edge and removes the second transcript authority.

Candidate A is neither a fallback nor retained insurance. The implementation must be one coherent page/event/index model.

The selected custom source currently reports OpenCode `1.16.2`; the investigation verified upstream release `v1.18.4` and newer `dev` source as of 2026-07-21. Current upstream Desktop has moved toward a centralized identity/tombstone-aware page/event reducer and still has no official transcript-window or compact-region catalog. That drift strengthens Candidate B while leaving the small region index as an intentionally narrow OpenCodeAvalonia sidecar extension.

## Next Gate: Full Max-Confidence Review

This initial plan intentionally stops before max-confidence review. A later explicit request must challenge and remediate this exact plan before implementation. That review must close these code-backed questions without expanding into speculative compatibility or unsupported operating modes:

1. prove the end-exclusive cursor can be generated from the marker and used by the ordinary page route without constructing opaque cursors in Runtime;
2. prove descriptor count/start validation is sufficient across every supported message/part mutation, or name the exact missing contract;
3. prove compaction completion and index-row append can share one durable authoritative completion path;
4. map revert, message deletion, part deletion, summary update, import, and other current structural writers to precise incremental index changes;
5. prove predecessor-summary continuity and bounded turn/working projection can be obtained through ordinary message/page facts without retaining archive-body or whole-tail endpoints;
6. prove one Runtime hydration coordinator can serve initial pages, older pages, catalog reads, region expansion, snapshot import, and both supported event topologies;
7. verify every current whole-window/range/index lease/limit/fallback caller can be deleted, not merely bypassed;
8. verify latest authoritative upstream source has not changed cursor, compaction, message persistence, or event ordering semantics; and
9. return one remediated implementation plan, not implementation.

## Later Implementation Phases

### Phase 0 — Review barrier

- Run the explicitly requested max-confidence investigation in plan-only mode.
- Incorporate accepted findings by semantic mechanism.
- Stop if a required ordinary-page or transactional-index invariant cannot be proven; do not activate Candidate A or invent a fallback.

### Phase 1 — Sidecar index and API

- Replace current transcript-window/index schema with the minimal persisted region index.
- Add transactional incremental maintenance at compaction completion and current structural mutation paths.
- Add the catalog response with generated end cursors and exact counts.
- Use upstream ordinary message persistence/pagination unchanged for bodies.
- Delete the special range-body and whole-window APIs in the same phase so no dual authority remains.
- Locally commit upstream changes on the retained `avalonia/...` branch and record the exact gitlink in the parent candidate, following repository upstream policy.

### Phase 2 — Core contracts and Runtime

- Replace window/archive DTOs with region descriptor and page-backed history contracts.
- Implement one session-owned listener-first hydration coordinator.
- Move all recent-page, older-page, catalog, expansion, optimistic-row, and event reduction ownership through that coordinator.
- Cache active-session descriptors/cursors and page bodies required by currently expanded/visible UI state.
- Implement exact boundary/count validation and generation cancellation.
- Remove every old transcript materialization trigger and merge path before calling the phase complete.

### Phase 3 — Controls

- Project stable compacted rows from catalog descriptors independently of live-tail updates.
- Replace range-recall materialization with page-backed expansion.
- Preserve exact predecessor continuity and copy-only historical behavior.
- Virtualize normal and expanded history.
- Move transport, process-static archive ownership, reservation, and stale-response logic out of Controls.
- Prove collapse/detach/reset/session-switch/disposal drains all page and render ownership.

### Phase 4 — Delete superseded machinery

Deletion is required scope, not optional cleanup. Remove implementations, contracts, events, schemas, tests, configuration, docs, and comments whose only purpose was the old model or a failed repair. Do not retain compatibility aliases, feature flags, dead adapters, dual routes, dormant fallback branches, or “temporary” retry paths.

### Phase 5 — Deterministic synchronization proof

- Add the complete normal-operation interleaving matrix below.
- Run focused product tests, then the fast suite and every matching slow sidecar risk group through repository-authorized routes.
- Build/provision the exact current-RID selected custom sidecar and prove the real routes/events, because fake HTTP/SSE tests are supplemental.
- Preserve real-provider Live Smoke budget until deterministic and exact-sidecar proof is green; provider output is not used as a synchronization oracle.
- Windows-native validation remains operator-owned and separate.

### Phase 6 — Documentation and handoff

- Update current architecture truth, control/runtime contracts, sidecar provenance, and deletion records to describe only Candidate B.
- Create clean upstream and parent local handoff commits after final validation.
- Do not publish or integrate until separately authorized.

## Required Deletion Inventory

The later implementation must sibling-search and delete at least these semantic groups.

### Sidecar

- `transcript_window` endpoint, schemas, current-tail payload, whole-window counts, and loaders.
- Dedicated `compacted_range` body endpoint and archive-body response contract.
- Whole-window revision/source-frontier semantics used only for replacement.
- Full-history transcript scan/rebuild state machine used by the current manifest design.
- Staging tables/rows, index owners, maintenance leases/admissions, write-blocking lease triggers, indexing statuses, batch cursor persistence, and interrupted-index recovery machinery.
- Persisted continuity/replay body lists that ordinary pages and predecessor identity make unnecessary.
- Current full-tail refresh/projection after message and part events.
- Obsolete payload count/byte ceilings and “too large” states belonging only to whole-window/range materialization.

### Core and Runtime

- `OpenCodeTranscriptWindow` and whole-window/archive recall DTOs, status variants, and parsing.
- `OpenCodeRuntimeSession.Windowing` whole-window loader and its local-revision retry loop.
- `_liveTranscriptRevision` uses whose only purpose is HTTP-window freshness.
- every `QueueTranscriptWindowMaterialization` trigger and repeated transcript refresh edge.
- `MergeRefreshedSnapshotWithLiveState` and all pending-settlement, descriptor-presence, busy/idle, content-shape, and local-overlap heuristics.
- the current uncommitted idle-barrier candidate and tests that encode it.
- stale-window publication/projection and archive invalidation tied to a global window revision.
- compacted-range transport/parsing and descriptor equality checks made obsolete by page boundary/count validation.
- snapshot import's preliminary whole-window install and any duplicate transcript hydration.
- child/session repair paths that hydrate or replace transcript state outside the one coordinator.
- fixed retry counts, delays, truncation, archive byte/message/part caps, and fallback result modes introduced for the old mechanism.

### Controls

- stale-window suppression of otherwise stable compact-region rows.
- archive validity coupled to global `WindowRevision`.
- Controls-owned sidecar request admission and compacted-range transport coordination.
- process-static archive ownership/reservation and the fixed 384 MiB transition reservation.
- one-off stale/retry/error presentation that exists only because old range/window retrieval was replaceable.
- nonvirtualized archive-body structures where they prevent page-backed expansion.
- duplicate predecessor-summary handling; predecessor continuity must render exactly once.

### Tests and docs

- Tests that assert obsolete window retries, busy/idle settlement, stale windows, fixed whole-window limits, dedicated range responses, or fallback behavior.
- Historical current-state wording that presents `transcript_window`, window revision, compacted-range recall, static archive reservation, or Candidate A as live architecture.
- Keep incident and failed-strategy plans as historical evidence; do not rewrite them as current truth.

## Comprehensive Normal-Operation Synchronization Test Plan

The user requires comprehensive proof against desynchronization during correctly functioning runtime operations. This suite is deterministic application testing. It does not use an LLM to judge behavior and does not treat sleeps, eventual retries, or provider responses as proof.

Disconnects, process crashes, hostile corruption, and unsupported out-of-order transport are not the target of this matrix. Existing unrelated lifecycle tests remain, but they do not substitute for the normal-operation overlap proof below.

### Test harness requirements

The harness must independently gate:

1. event commit;
2. event acceptance into the Runtime subscriber queue;
3. event reducer application;
4. HTTP query start;
5. HTTP database snapshot/read completion;
6. HTTP response delivery;
7. candidate snapshot/page installation; and
8. Controls projection notification.

Tests must not infer these boundaries from delay or idle status. Each gate is explicit and deterministic.

### Read surfaces to cover

- initial recent-message hydration;
- initial compact-region catalog hydration;
- older ordinary-page hydration;
- compacted-region expansion across one page and across multiple ordinary pages;
- catalog read caused by compaction completion;
- descriptor invalidation caused by revert/delete;
- body-free snapshot import/reprojection if retained; and
- session switch/reset/disposal while any of the above is in flight.

### Event classes to cover

- message create/update/remove;
- part create/full update/delta/remove;
- complete update settling an earlier delta;
- optimistic local message followed by server confirmation;
- manual compaction completion;
- automatic compaction completion and continuation;
- repeated second and third compactions;
- immediate new prompt activity after compaction;
- summary/marker metadata update;
- revert cleanup and explicit historical deletion; and
- catalog row create/update/remove effects.

### Relative positions to cover

For every semantically valid read/event pairing, cover the event:

1. committed and applied before the read starts;
2. committed before the read but queued and unapplied when the HTTP response is produced;
3. committed during the HTTP read and included in its database result;
4. committed during the HTTP read but excluded from its database result;
5. committed after the database read but before Runtime installs the response; and
6. committed and applied after installation.

Where multiple event types form one valid sequence—such as part creation, deltas, and final full update—place the HTTP read at every boundary in that sequence. Cover both a row already represented in the response and an event-only row omitted from it.

### Required outcome assertions

Every scenario must prove all applicable invariants:

- no accepted message, part, delta, removal, or catalog mutation is lost;
- stale HTTP data never overwrites a newer event value;
- removed identities are never resurrected;
- event-only identities remain when they belong in resident state;
- a part event with a valid nonresident owner does not fault Runtime;
- deltas are neither duplicated nor dropped when the final full part overlaps hydration;
- optimistic rows settle exactly once;
- page ordering is deterministic with no duplicate or skipped identities;
- catalog start identity, end-exclusive cursor, and message count select exactly one region;
- unrelated live-tail events do not invalidate a stable historical expansion;
- affected revert/delete events invalidate only affected descriptors/pages;
- second and third compacted regions expand successfully with predecessor summary exactly once;
- current live-tail messages remain visible through manual/automatic/repeated compaction;
- no whole-window HTTP request, fallback refresh, polling call, retry loop, idle gate, delay, or stale projection occurs;
- session switch/reset/disposal prevents every retired response from publishing;
- Runtime never enters `Faulted` for a valid supported interleaving; and
- Controls converge to the exact Runtime state without hiding a valid compacted row.

### Coverage synthesis

Use table-driven/model-based generation to cover the complete finite set of supported read boundary × event class × relative position combinations. The model oracle is the canonical ordered event reduction plus ordinary persisted-page facts. Tests must report uncovered combinations explicitly; aggregate line coverage or a few named regressions is not acceptance.

Add focused regressions for both known failed strategies:

- the committed zero-pending settlement that still allowed a queued late part update to fault; and
- the uncommitted upstream-idle barrier that still lacked a common HTTP/event cut.

Both regressions must pass because the replacement mechanism removes whole-window replacement, not because another condition suppresses the race.

### Exact-sidecar proof

After deterministic tests pass, run the same representative overlap classes against the repo-selected exact current-RID sidecar artifact:

- event committed but queued before page installation;
- compaction completion followed immediately by new prompt activity;
- repeated compaction and expansion of regions 1, 2, and 3;
- historical update/removal during a page-backed expansion; and
- session switch/reset during in-flight page retrieval.

Exact-sidecar proof must assert route/event payloads and final Runtime/Controls state. Source-only and fake-server evidence remain supplemental.

## Closed Acceptance Set

Implementation can be called complete only when:

1. max-confidence review has challenged and remediated this plan;
2. ordinary message pages are the only historical body source;
3. the persisted compact-region index is transactionally correct for all current structural writers;
4. normal startup reads the index without scanning historical messages;
5. normal compaction appends only the newest region and never revisits every prior region;
6. generated end cursors and exact counts retrieve every region through normal pagination;
7. all normal-operation synchronization matrix combinations pass deterministically;
8. exact-sidecar representative overlaps pass;
9. every superseded mechanism in the deletion inventory is removed with no dual path;
10. no new mechanism-specific numeric acceptance limit, retry, polling loop, timing gate, degraded fallback, or silent truncation exists;
11. current required UI behavior, lifecycle drains, snapshots, and docs are coherent with the new model; and
12. upstream and parent task commits provide a clean local handoff under repository policy.

## Preserved Failed-Strategy And Validation State

- Committed parent repair `87a45b81` fixed the settled zero-pending case but is incomplete.
- Documentation commit `ce1102e0` preserved the earlier compaction-region root cause.
- The uncommitted Runtime/test candidate adds an upstream-idle barrier and deterministic regression. It is evidence only, unvalidated after the source edit, and rejected as a final design.
- Prior proof for `87a45b81` remains scoped to that candidate: focused Runtime 3/3, focused Controls 1/1, solution build with no warnings/errors, fast suite 2,400 passed with 12 expected skips, and `Risk=RuntimeSidecar` 64/64.
- The deterministic latest-incident regression failed against `87a45b81` as intended by observing Runtime `Faulted` after the late part update.
- No product test/build/sidecar/Live Smoke/Windows proof applies to clean Candidate B yet.
- Live Smoke remains 6/50 authorized prompt submissions consumed; do not spend more before deterministic and exact-sidecar proof of a selected candidate.

## Decisions For Review

- **Adopted:** the current heuristic transcript-window merge is unsafe and must not receive another incremental condition.
- **Adopted:** clean Candidate B is the selected direction: ordinary persisted pages, event-driven live tail, persisted metadata-only region index, and Runtime/Controls-owned residency/presentation.
- **Adopted:** preserve event-driven live updates; Event Edge was the correct direction, and repeated whole-window replacement is the mechanism to remove.
- **Adopted:** upstream already persists/reopens conversations; persistence alone does not justify the custom archive-window model.
- **Adopted:** the persisted catalog is the index; it contains boundaries/counts/summary facts but no copied message bodies.
- **Adopted:** generate an end-exclusive ordinary-message cursor from the compaction marker and retrieve bodies through normal pagination.
- **Adopted:** normal compaction appends only the newest region row and uses only the latest cumulative predecessor summary plus the new region.
- **Adopted:** no dedicated compacted-range body endpoint, whole-window revision, catalog revision, background rebuild, index lease, automatic repair, or startup history scan is part of the selected model.
- **Adopted:** Runtime caches active-session descriptors/cursors; cursors are stateless and append-safe, while structural events invalidate affected entries.
- **Adopted:** every valid normal-operation page/event interleaving receives deterministic test coverage; disconnect/crash scenarios are not substitutes for that proof.
- **Adopted:** delete superseded code and failed attempts rather than retaining compatibility or fallback paths.
- **Rejected:** Candidate A as a runtime fallback, parallel implementation, or dormant insurance path.
- **Rejected:** treating TUI hydration protection as hand-wavy; it has explicit buffering/touch tracking and focused race tests.
- **Rejected:** claiming Desktop/TUI cannot reopen sessions or load history.
- **Rejected:** implementing before a later explicit max-confidence review remediates this initial plan.

## Limits, Alternate Paths, And Safe Defaults

- No new product numeric limit is adopted. Existing TUI/Desktop page sizes are evidence, not OpenCodeAvalonia decisions.
- Ordinary transport pagination may batch work, but batch size cannot truncate, reject, or degrade a valid region; Runtime continues until the catalog count is satisfied.
- Old mechanism-specific message/part/byte/archive/retry limits are deletion candidates, not inherited defaults. The later review must distinguish unrelated external transport safety from obsolete product acceptance limits.
- Listener-first identity/tombstone preservation or buffer/install/replay is the one primary hydration protocol, not a fallback.
- No periodic polling, refresh-on-idle, retry loop, delay, stale snapshot, partial archive, alternate body endpoint, or revision-fenced replica is authorized.
- Narrow operating assumption remains one repo-selected custom sidecar, one Runtime subscriber per active session, and current-RID first-RC scope.
- Preview schema/API compatibility is not locked. Replace the old shape directly and update all controlled callers; do not add migration adapters or dual contracts.
- Official/ambient sidecars, multi-writer Runtime state, compatibility adapters, durable event replay services, and broad per-event refresh remain excluded.

## Done Ledger

- [x] Preserve both complete incident chains and failed repair history.
- [x] Trace the existing EventV2 sequence to transcript `windowRevision` and prove normal event envelopes omit it.
- [x] Inspect TUI normal sync and SyncV2 hydration/event race handling.
- [x] Inspect the focused TUI tests proving live updates/removals survive stale hydration.
- [x] Inspect Desktop's shared-app message pagination, event reduction, optimistic merge, reconnect, and stale-page refresh shape.
- [x] Confirm TUI/Desktop persist and reopen ordinary sessions rather than using the custom transcript-window contract.
- [x] Separate durable compaction facts, archive discovery, page residency, UI virtualization, live-tail convergence, and historical recall.
- [x] Reopen architecture selection and preserve Candidate A long enough to compare it before rejecting it for current scope.
- [x] Complete the six-lane product-source investigation across persistence, sidecar index, Runtime, Controls, TUI, Desktop, and current upstream drift.
- [x] Prove normal persisted message pages retain compaction bodies and stable cursor ordering, with destructive revert/delete as explicit mutations.
- [x] Inventory current archive behavior and identify whole-window implementation details that can be removed.
- [x] Select clean Candidate B and reject Candidate A/idle-barrier parallel paths.
- [x] Bottom out the simplified sidecar model: persisted metadata index, generated end cursor/count, ordinary body pages, incremental append/update/delete.
- [x] Write this initial implementation/deletion/synchronization-proof plan.
- [ ] Run the later explicitly requested max-confidence plan investigation.
- [ ] Prove exact ordinary-route predecessor-summary and bounded turn/working facts.
- [ ] Prove the exact transactional compaction-completion/index-write seam and every structural mutation writer.
- [ ] Remediate and freeze the reviewed implementation plan.
- [ ] Implement; not authorized by this handoff.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Max-confidence review | not run by explicit user instruction in this turn | blocks implementation authorization and final contract freeze | none; run only after a later explicit request |
| Ordinary-route predecessor/turn proof | initial plan assumption, not yet max-confidence-verified | dedicated range endpoint cannot be deleted until exact ordinary-route proof closes | no fallback; block and revise plan if unavailable |
| Transactional index maintenance reach | initial plan shape, not yet max-confidence-verified | sidecar implementation cannot begin until every completion/mutation writer is mapped | no background rebuild or repair bypass |
| Uncommitted Runtime/test candidate | preserved, unstaged, unvalidated, rejected as final | useful deterministic evidence but unsafe to commit as product repair | do not stage; later implementation deletes/replaces it |
| Exact selected-sidecar proof | not run for Candidate B | no runtime/artifact acceptance claim exists | required after an exact upstream/parent candidate exists |
| Real-provider repeated-compaction smoke | deferred at 6/50 prompts consumed | no provider evidence may substitute for deterministic synchronization proof | deterministic and exact-sidecar proof first |
| Windows SampleHost proof | operator-owned and not run for a future candidate | final original-host scenario remains unverified | WSL proof cannot replace it |
| Persistent false-busy/close-blocked symptom | separate incident class | excluded unless new evidence joins it to this mechanism | none |

## Next Action For A New Conversation

When the user explicitly requests it, invoke max-confidence against this plan in plan-only mode. Challenge the selected clean Candidate B end to end, update only this plan artifact, and stop without implementation. Until then, preserve the assigned worktree and its existing evidence state.

## Relevant Files

### Current OpenCodeAvalonia mechanism

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `docs/reference/transcript-projection.md`
- `docs/reference/control-contract.md`

### Sidecar transcript/archive mechanism

- `upstream/opencode/packages/core/src/event.ts`
- `upstream/opencode/packages/core/src/session/sql.ts`
- `upstream/opencode/packages/core/src/session/projector.ts`
- `upstream/opencode/packages/core/src/session/transcript-window.ts`
- `upstream/opencode/packages/opencode/src/session/message-v2.ts`
- `upstream/opencode/packages/opencode/src/session/compaction.ts`
- `upstream/opencode/packages/opencode/src/session/revert.ts`
- `upstream/opencode/packages/opencode/src/session/transcript-window.ts`
- `upstream/opencode/packages/opencode/src/session/transcript-index.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/session.ts`
- `upstream/opencode/packages/opencode/src/event-v2-bridge.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/event.ts`

### Upstream client comparison

- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sdk.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/event.ts`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync-v2.tsx`
- `upstream/opencode/packages/opencode/test/cli/cmd/tui/sync-live-hydration.test.tsx`
- `upstream/opencode/packages/opencode/test/cli/tui/sync-v2.test.tsx`
- `upstream/opencode/packages/desktop/src/renderer/index.tsx`
- `upstream/opencode/packages/app/src/context/server-sdk.tsx`
- `upstream/opencode/packages/app/src/context/server-sync.tsx`
- `upstream/opencode/packages/app/src/context/directory-sync.ts`
- `upstream/opencode/packages/app/src/context/global-sync/event-reducer.ts`
- `upstream/opencode/packages/app/src/pages/session.tsx`

### Evidence and candidate designs

- `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`
- `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md`
- `plans/2026-07-21-compaction-incident-trace-implementation.md`
