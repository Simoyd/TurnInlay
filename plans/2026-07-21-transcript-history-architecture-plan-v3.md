# Clean Candidate B Transcript History Plan — V3

Date: 2026-07-21

Phase: **Frozen Plan V3 — comprehensive verification barrier**

Confidence: discovery-complete; V1 and V2 received comprehensive challenge; all ten admitted planning findings are consolidated; not yet independently verified, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- **D1 — one body authority:** upstream ordinary V1 message/part storage and transactional page/get responses are the sole transcript-body authority.
- **D2 — one compact metadata index:** sidecar persists region boundaries, physical/semantic counts, summaries, and ordered keys only; no archive body, window replica, revision, rebuild service, or startup scan.
- **D3 — one Runtime convergence owner:** every compact notification, delta, removal, catalog result, ordinary body result, visible-context response, snapshot baseline, and demand result enters one ticket/journal/tombstone/completion coordinator.
- **D4 — bounded mutation targeting:** synchronized full mutation events carry an immutable catalog target; Runtime performs one indexed authoritative predecessor/pivot/successor neighborhood query rather than repaging the catalog.
- **D5 — compact Runtime event wire:** OpenCodeAvalonia-specific event projections carry identities/catalog targets, not whole bodies; full internal/official upstream event facts remain available to EventV2/projectors and official default event consumers. Runtime obtains authoritative whole values through transactional exact GET.
- **D6 — exact semantic partitions:** completed regions are gapless physical partitions between markers; one typed protocol classifier suppresses raw compaction envelopes while preserving canonical replay, post-compaction `Working`, terminal output, and predecessor continuity exactly once.
- **D7 — complete demand and visibility:** Runtime owns coequal normal-history and descriptor demands, active message/part revert cutoff, exhaustion, cancellation, caching, and generalized presentation drain.
- **D8 — one flat virtualized UI:** Controls preserve the current visible disclosure but flatten every scalable row into one virtualizing timeline with semantic copy-only history actions.
- **D9 — complete deletion:** delete all old transcript-window/range/turn/index-lease/retry/stale/static-owner machinery and dedicated compaction-incident diagnostics; retain independently justified generic diagnostics and official upstream default event contracts.

## Blockers

- **None for Plan V3 review.**
- Implementation remains blocked until the comprehensive V3 verification is clean or later-version remediation is independently verified.
- Runtime, exact-sidecar, generated-output, Avalonia realization, performance, and Windows visual evidence remain later proof obligations.

Human decisions: none.

## Version and Review Lineage

| Version | File | Result |
| --- | --- | --- |
| V0 | `plans/2026-07-21-transcript-history-architecture-investigation.md` | initial selected direction |
| V1 | `plans/2026-07-21-transcript-history-architecture-plan-v1.md` | comprehensive review admitted `P1-CB-01`–`P1-CB-07` |
| V2 | `plans/2026-07-21-transcript-history-architecture-plan-v2.md` | comprehensive review admitted `P1-CB-08`–`P1-CB-10` |
| V3 | this file | consolidated current candidate |

V0–V3 are immutable review history. The completed V2 review is task `session-id-0099`; targeted evidence closure tasks are `session-id-0098`, `session-id-0097`, and `session-id-0096`.

## Finding Dispositions

| Finding | Disposition | V3 repair |
| --- | --- | --- |
| `P1-CB-01` structural repartition/protocol rows | accepted, direct repair | gapless partitions, physical/semantic counts, exact classifier |
| `P1-CB-02` missing normal older-history demand | accepted, direct repair | coequal Runtime normal demand/exhaustion/lifecycle |
| `P1-CB-03` revert membership | accepted, direct repair | coordinator-owned message/part cutoff |
| `P1-CB-04` omitted response ordering | accepted, direct repair | all response installs journaled; reverse-ticket tests |
| `P1-CB-05` incident diagnostics deletion | accepted, delete | explicit full tracer removal |
| `P1-CB-06` catalog query locality | accepted, direct repair | ordered indexes/query-plan proof |
| `P1-CB-07` exact large-body limits | accepted, direct repair | complete operation profile |
| `P1-CB-08` bounded descriptor targeting | accepted, minimum complexity | event catalog target plus fixed neighborhood query |
| `P1-CB-09` event-envelope equivalence | accepted, direct repair | compact Runtime wire notifications plus authoritative exact GET/delta framing |
| `P1-CB-10` continuation/final-output classification | accepted, direct repair | gapless marker partitions, protocol envelope, stable semantic identities |

No finding authorizes Candidate A, polling, replay service, topology failover, old endpoint retention, migration, or another body store.

## Goal and Closed Scope

Implement clean Candidate B after a later explicit implementation request:

1. ordinary persisted messages remain the only body source;
2. metadata-only regions are transactionally maintained and directly targetable;
3. compact notifications and authoritative GET/page responses converge exactly once;
4. normal, compacted, replayed, continuation, reverted, and snapshot-restored history remain exact and demand-loadable;
5. Controls expose the current dense disclosure experience through one virtualized timeline; and
6. every old failed mechanism is removed and every supported normal-operation interleaving is deterministically proved.

Included: custom sidecar schema/projectors/import/catalog/neighborhood/compact event projection/read transactions; Core/Runtime/Controls contracts; both mutually exclusive Runtime topologies; noReply; fork/import/revert/delete/update; snapshots; generated/sample/tool/docs; comprehensive tests and handoff.

Excluded: implementation in this planning run; durable disconnect replay; V2 message architecture; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; legacy migration; new chrome/icons; LLM-judged tests.

## Authority, Evidence, and Operating Assumptions

- User authority: simplified Candidate B, exhaustive normal-operation desynchronization proof, no needless caps/fallbacks, full failed-code deletion, planning only.
- Repo authority: one version-locked selected custom current-RID sidecar; preview clean-break APIs; exact-sidecar proof; upstream-plus-parent handoff; Windows-native visual route is operator-owned.
- External contract: official default OpenCode event routes/schemas remain upstream-compatible; OpenCodeAvalonia uses an explicit custom compact projection and never negotiates/falls back.
- One EventV2/import SQLite writer and one Runtime state owner per session.
- Exactly one Runtime event topology is active for a session: compact Global Hub projection or compact advanced per-session projection.
- V1 message cursor remains strict `(time_created,id)`, stateless, server-generated, and opaque to Runtime.
- Logical and part-level revert are supported.
- One expanded descriptor per control remains current behavior; Runtime has no process/global count cap.
- Generic transport/SSE/JSON safety remains independent and explicitly recorded below.

No build/test/runtime/manual evidence exists for Candidate B yet.

## Closed Acceptance IDs

| ID | Requirement |
| --- | --- |
| `CB-ARCH-01` | ordinary messages/parts are the sole body store; no second transcript authority |
| `CB-IDX-01` | persisted metadata gives scan-free normal restart discovery |
| `CB-IDX-02` | append/mutation/catalog targeting remains affected-neighborhood proportional |
| `CB-IDX-03` | every supported writer transactionally preserves index truth |
| `CB-CLASS-01` | gapless physical partitions and one classifier preserve exact semantic rows/counts |
| `CB-PAGE-01` | generated cursor/start/physical/semantic facts retrieve precisely one region |
| `CB-PAGE-02` | page/get message-plus-parts represent one database read cut |
| `CB-CAT-01` | every mutation boundedly identifies and replaces the authoritative descriptor neighborhood |
| `CB-EVT-01` | both Runtime topologies deliver equivalent compact operations within one reviewed event profile |
| `CB-HIST-01` | normal/current-tail history remains demand-loadable to exhaustion with no total cap |
| `CB-SYNC-01` | every event/notification/response converges without loss, duplication, resurrection, or stale overwrite |
| `CB-SYNC-02` | valid nonresident operations never fault Runtime or invent bodies |
| `CB-REV-01` | revert/unrevert/cleanup membership is exact everywhere |
| `CB-CMP-01` | manual/automatic/replay/continuation/repeated compaction preserves all visible semantics and live tail |
| `CB-UI-01` | one chronological compacted row; canonical replay/final/Working; predecessor once; copy-only history |
| `CB-UI-02` | all scalable normal/expanded/Working rows share one virtualizing timeline |
| `CB-LIFE-01` | all demands/read/render owners drain and retired results cannot publish |
| `CB-SNAP-01` | body-free snapshot restore uses one coordinator baseline |
| `CB-DIAG-01` | dedicated compaction incident tracer is gone; generic diagnostics remain |
| `CB-NEG-01` | no old route/revision/retry/idle/polling/stale/static-owner/compatibility path remains |
| `CB-LIMIT-01` | every retained limit/deadline has exact units, owner, breach semantics, and proof |
| `CB-PROOF-01` | complete semantic matrix and exact selected-sidecar representative cases pass |

## Mechanism 1 — Compact-Region Schema, Projection, and Locality

### Persisted row

One `compaction_region` row keyed by `(session_id, marker_id)` stores:

- marker ID and immutable creation time;
- start ID and immutable creation time;
- exact physical row count in `[start,marker)`;
- exact semantic body-row count after classifier suppression/aliasing;
- summary message ID;
- normalized 512-unit summary preview.

Indexes:

1. primary `(session_id, marker_id)`;
2. `(session_id, marker_time_created, marker_id)`;
3. `(session_id, start_time_created, start_message_id)`.

Do not persist body/parts, ordinals, predecessor link, cursor bytes, source/window/archive revision, tail-start, replay lists, byte/part totals, status, staging, leases, rebuild cursors, or repair state.

Every planned query names its matching index. Deterministic query-plan tests reject table scans, global temporary sorts, or normal append/mutation work proportional to previous descriptor count.

### Completion and writers

A descriptor exists when marker plus one non-error terminal `summary=true` assistant child with nonempty persisted summary text coexist. One idempotent reconciler runs after both synchronized message and part projector writes; removals preserve needed preimages. EventV2 replay runs the same projectors. `session.compacted` is notification only.

CLI import inserts body rows and derives the complete imported-session catalog in one immediate transaction. Import scanning is explicit import work, not startup repair.

Logical revert does not mutate canonical rows; physical cleanup events do. Session deletion cascades.

## Mechanism 2 — Gapless Physical Partitions and Semantic Classifier

### Partition boundaries

For currently valid descriptors in marker chronology:

- descriptor 1 starts at the session’s first physical message row;
- descriptor N>1 starts at the immediate physical successor of marker N−1;
- every descriptor ends at its own marker, exclusive;
- no physical message other than marker rows is left between partitions;
- marker identity remains the descriptor/provisional stable key.

Completing descriptor N+1 transfers already-classified rows after marker N from current-tail membership into N+1 without changing semantic keys.

### Exact protocol envelope

The selected sidecar compaction producer writes one first ignored synthetic text-part envelope on each replay/continuation user row:

- exactly one of `compaction_replay=true` or `compaction_continue=true`;
- `compaction_owner_message_id=<markerID>`;
- replay additionally carries `compaction_replay_source_message_id=<ordinarySourceUserID>`.

The envelope is persisted in ordinary parts, excluded from provider input, semantic rows, rendering, and counts. Conflicting flags, missing owner/source, wrong order, non-first/multiple envelopes, or contradictory ownership fails the affected partition with no partial publication.

### Canonical row classes

| Physical fact | Semantic result | Count |
| --- | --- | ---: |
| ordinary user, including equal text | preserve physical identity; never text-dedupe | 1 |
| compaction marker | descriptor/provisional only | 0 |
| valid completed/streaming/failed summary owned by marker | suppress body; retain completion/continuity fact as applicable | 0 |
| replay, source outside partition | emit one canonical replay user using replay physical ID after stripping protocol metadata | 1 |
| replay, source already emitted in partition | suppress duplicate replay; alias replay-owned assistants to source physical ID | 0 |
| replay source proven deleted | suppress replay to prevent resurrection; preserve unrelated assistants | 0 |
| synthetic continuation user | suppress entire user envelope; marker is hidden semantic turn owner | 0 |
| non-summary assistant under ordinary/emitted replay | preserve physical ID and semantic parent | 1 |
| assistant under suppressed replay duplicate | preserve ID; semantic parent aliases source | 1 |
| assistant under continuation | preserve ID; hidden owner marker; classify as Working/final | 1 |
| intermediate tool/unknown assistant | preserve as Working child | 1 |
| terminal/error/non-tool-finish assistant | preserve exactly once outside Working as final | 1 |
| zero-part ordinary row | preserve | 1 |
| contradictory reserved summary/protocol relation | fail affected partition | — |

Terminal classification: error is terminal; tool-calls/tool_calls/unknown finish is intermediate; other nonempty finish is terminal; absent finish plus completed text/reasoning and no tool is implicit terminal; multiple terminal assistants for one supported owner is contradictory.

Controls never inspect raw protocol metadata or compare text. Runtime publishes semantic origin, semantic parent/turn owner, stable key, historical action policy, and Working/final classification.

### Counts and continuity

- `physicalRowCount` counts every persisted row in `[start,marker)`.
- `semanticMessageCount` counts classifier-emitted body rows.
- predecessor summary contributes to neither count.
- for descriptor N>1, previous visible descriptor summary is physically inside N’s interval; validate it against catalog order and materialize it once before N’s semantic body.
- no dedicated predecessor GET is required for a valid loaded interval; exact GET remains available for nonresident dependencies/cutoff resolution.

### Structural mutation

- Body edits alter counts only if classification changes.
- Start removal advances to the next physical row and reclassifies.
- Marker/summary invalidation deletes that descriptor; nearest valid successor inherits the earliest removed start and reclassifies the complete physical interval.
- Multiple adjacent invalidations propagate earliest start.
- No successor converts surviving rows to normal current-tail history.
- Replay-envelope/source/parent/finish/error changes reclassify the affected neighborhood.
- Restoration recreates the descriptor normally.
- Revert visibility applies before semantic publication; cleanup tombstones prevent replay-source resurrection.

Normal append is O(new physical region); repair stays within containing/adjacent neighborhoods.

## Mechanism 3 — Catalog APIs and Bounded Mutation Targeting

### Main catalog

Cursor-page catalog by marker order, newest query/chronological response, L1 page size, no total cap. Descriptor returns:

- marker ID/time;
- start ID/time;
- server-generated opaque ordinary `endBeforeCursor`;
- physical and semantic counts;
- summary ID;
- summary creation time in API projection;
- summary preview.

Summary time is joined during one catalog read transaction; it need not be persisted. Runtime may compare returned ordered keys but never constructs/decodes/persists cursor bytes.

### Required compact mutation target

Internal synchronized `.2` full mutation events carry required:

```text
catalogTarget = (messageID, timeCreated)
```

for message update/removal and part update/removal; part target is owning message. Producers capture pre-delete keys, projectors validate against the preimage, body/index/event commit together, and only then event projections publish. Missing preimage does not emit an untargetable event. Old `.1` replay compatibility is not retained in the clean Candidate B database.

Official default upstream wire projections may omit this custom field to preserve their external contract. The fixed OpenCodeAvalonia compact projection includes it.

### Neighborhood endpoint

```text
GET /session/{sessionID}/compaction_catalog/neighborhood
    ?anchor_message_id=...&anchor_time_created=...
```

Return canonical post-commit metadata:

- echoed anchor;
- optional pivot marker;
- beginning/end boundary flags;
- marker IDs requiring cache/dependency invalidation;
- chronological contiguous predecessor/pivot/successor descriptors (structurally 0–3, not a configurable batch cap).

Pivot is greatest start key `<= anchor`, or earliest start when none. Response is canonical and not revert-filtered.

Runtime installs it through a ticket:

1. invalidate currently known affected neighborhood/cache on notification acceptance;
2. issue one neighborhood query outside application lane;
3. reject an older result when a newer target already owns that span;
4. remove canonical descriptors absent from the authoritative returned span;
5. upsert returned descriptors and invalidate named dependencies;
6. apply current visibility cutoff only after canonical install;
7. append install to journal for older tickets.

Query failure leaves the affected neighborhood explicitly unavailable; unrelated descriptors remain. No full catalog repage, automatic retry, background repair, or cursor decoding.

Required indexed seeks: direct marker PK, catalog marker order, start-key pivot, marker predecessor/successor, summary/message PK. Every pair comparison uses time plus ID.

## Mechanism 4 — Ordinary Bodies and Compact Runtime Event Wire

### Transactional body reads

- V1 ordinary page/get remains the only whole-body read.
- Wrap message and parts in one SQLite read transaction.
- Bind query-bearing page, exact GET, and noReply whole-body results by operation type to L2, not path-string heuristic.
- Region acquisition fetches one physical row at a time from generated end cursor until physical count/start validate, then classifier semantic count validates atomically.
- Delete `/transcript_window`, `/compacted_range`, and `/turns`.

### Internal versus Runtime-facing events

- Internal EventV2/projector events retain full message/part facts needed for transactional projection/replay.
- Preserve official default upstream event projections for non-OpenCodeAvalonia consumers.
- Add one fixed version-locked OpenCodeAvalonia compact projection to both managed Global Hub and advanced per-session routes; no negotiation, legacy reader, fallback, or topology switch.
- Server filters `type:"sync"` before serializing the managed compact subscription; Runtime never pays for/ignores a duplicate whole-body sync envelope.

Compact Runtime operations:

```text
message.updated      -> sessionID, messageID, catalogTarget
message.part.updated -> sessionID, messageID, partID, catalogTarget
message.removed      -> sessionID, messageID, catalogTarget
message.part.removed -> sessionID, messageID, partID, catalogTarget
session.updated      -> sessionID when transcript visibility may change
session.compacted    -> sessionID notification only
message.part.delta   -> ordered bounded delta fragment
```

Each update notification immediately registers a universal ticket and performs one transactional exact message GET. This GET is the primary event protocol, not polling, repair, retry, or fallback. Removal is a tombstone operation and may make an older GET resolve as removed.

Delta values are fragmented **before publication** into ordered exact-concatenation events when a single projected compact event would exceed L5. Fragmentation is primary framing; every emitted event independently passes the profile.

A pre-commit projection guard proves both compact topology projections are serializable. Irreducible compact-notification overflow rejects before durable mutation/publication.

## Mechanism 5 — Universal Runtime Coordinator

### Owned state

- session/attachment/visibility generation and application ordinal;
- canonical ordered physical/semantic resident state;
- tombstones, completed parts, orphan operations, semantic aliases/turn owners;
- optimistic/terminal overlays;
- catalog descriptors/generations/neighborhood failures;
- normal-history cursor/exhaustion/demand;
- region demand/cache/lease;
- active message/part revert cutoff;
- every event/notification/response ticket and journal entries to oldest ticket.

Exactly one compact topology is active per session. Both normalize to identical coordinator operations.

### Universal ticket protocol

Every compact update notification, whole-body response (including noReply), catalog/neighborhood result, page/get, snapshot baseline, and demand result:

1. captures relevant generations/ordinal under application lane;
2. performs I/O outside the lane while operations continue journaling;
3. rejects retired/stale ownership on re-entry;
4. merges against newer tombstones, whole values, response installs, event-only identities, orphans, aliases, completions, and deltas;
5. validates operation-specific body/catalog/visibility invariants;
6. installs as a new application-ordinal journal operation visible to older tickets;
7. prunes only when no active ticket needs an entry;
8. publishes after authoritative install.

Final whole parts replace accumulated text; completed parts never reopen; deltas for completed identities do not duplicate; optimistic aliases settle once; valid nonresident operations never fault solely for nonresidency.

### Normal history and region demand

- Baseline subscribes first, loads catalog and newest complete current turn/latest marker seam, and never installs a window.
- Controls requests normal older history when oldest installed chronological row reaches the upper realized boundary; Controls never holds cursor.
- Demand identity includes session/visibility generation and oldest key; duplicates coalesce; Runtime loads through preceding opening prompt or exhaustion, atomically prepends, exposes HasMore, preserves anchor, and latches failed identity against automatic repetition.
- A later distinct operator edge action is a new request, not automatic retry.
- Descriptor demand owns complete physical interval/classification/continuity and publishes only validated semantic rows.
- Current one-open descriptor is Controls-owned; Runtime can share same-region body by lease/refcount.

### Revert membership

Cutoff is message ID, optional part ID, and resolved ordered key. Message revert excludes target and later messages. Part revert keeps parts before selected part and excludes selected/following parts plus later messages. Apply before publication to catalog, pages, neighborhoods, physical/semantic rows, aliases, predecessor, turns, actions, snapshots, optimistic/terminal overlays, and Controls.

Hidden canonical facts still converge. Visibility generation invalidates crossing state. Unrevert re-exposes persisted facts. Cleanup tombstones precede cutoff clearing.

### Lifecycle and drain

Hide/detach/reset/switch/import/shutdown/disposal advance generations, cancel demands/tickets, await Runtime release and render retirement, and reject every retired install/notification. Retain generalized `DrainTranscriptPresentationAsync` for the controlled Zellij detach/reparent caller; no archive-named alias.

## Mechanism 6 — Turn Projection, Controls, and Snapshots

### Turns

Runtime preserves raw role/parent/finish/error/summary/protocol/completion facts until classification. It derives Working/final boundaries over complete semantic segments. Leading mid-turn rows remain ordinary until normal demand reaches opening prompt. `/turns` is deleted.

### Flat UI

One stable-key top-level virtualized sequence contains normal messages, marker-key provisional/completed rows, predecessor continuity rows, semantic replay/continuation assistants, expanded history, and scalable Working children. Use one ItemsRepeater with virtualizing StackLayout; remove nested scalable ItemsControls. Create render state on realization and retire on clearing.

Preserve `Compacted - <preview>`, `+`/`-`, pointer/Enter/Space, focus/anchor, one-open behavior, canonical replay user, Working and final output, predecessor once, and semantic copy-only historical actions. No new icon/chrome/list/scroller.

### Body-free snapshots

Clean preview schema stores no body/cursor/demand/revision/expansion. Bind identity to session ID/workspace/creation time. Import validates identity, advances generation, installs cutoff, subscribes first, runs one universal baseline, and publishes after convergence. No old reader/migration.

## Limits and Deadlines

### L1 — Catalog page

100 descriptors/response; 101+ cursor continuation; no total cap/truncation/rejection. Neighborhood structural cardinality is 0–3 and is not a tunable batch limit.

### L2 — Whole-body HTTP operation

One message per page/get/noReply operation, explicitly bound to:

- 83,886,080 UTF-8 wire bytes;
- 80,000,000 decoded UTF-16 code units;
- `wireBytes + 2 × codeUnits <= 201,326,592` normalized bytes;
- JSON depth 64;
- 4,000,000 JSON tokens;
- 1,500,000 property/object/array structural count;
- exclusive 30-second total operation deadline.

Any breach fails once, publishes no partial body, and causes no retry/fallback. Region aggregate has no count/byte cap.

### L3 — Summary preview

512 normalized UTF-16 units; above stores 509 plus `...`; exact body unaffected.

### L4 — Expanded descriptor interaction

One per control; expanding B releases A before B publishes; no Runtime/global cap.

### L5 — Compact event profile

Apply to final topology-specific JSON data: inner compact event for per-session, complete outer compact envelope for managed Global Hub.

- each identity: 1–4,096 decoded UTF-16 units;
- event data: 83,886,080 UTF-8 bytes;
- decoded event JSON: 80,000,000 UTF-16 units;
- normalized memory: `wireBytes + 2 × codeUnits <= 201,326,592`;
- physical SSE line: 83,890,176 UTF-8 bytes excluding LF and including CR when present;
- JSON depth 64;
- 4,000,000 tokens;
- 1,500,000 property/object/array structural count;
- first `server.connected`: exclusive 30 seconds from request start through blank-line completion;
- each later complete event: exclusive 30 seconds from prior accepted dispatch through terminating blank line.

All conditions are conjunctive and measured after JSON serialization. Breach terminally fails the affected attachment with no partial publication, retry, failover, or topology switch. Delta inputs are framed before publication into compliant fragments. Compact notifications normally remain identity-small; whole values travel only under L2.

### Coequal paths/defaults

- Managed compact Global Hub and compact advanced per-session SSE are mutually exclusive coequal transports.
- Normal-history and descriptor demand are coequal visible paths under one Runtime owner.
- Explicit later edge action/collapse-reexpand is a new user action, not background retry.
- No revision, full-body event, range endpoint, polling, repair, stale, partial, migration, or compatibility alternate path.

## UI Affordance Precedent Brief

- Preserve current dense Button disclosure, text, `+`/`-`, margins/resources, pointer and Enter/Space, automation, focus, one-open behavior, and scroll anchor.
- OpenCode Desktop flat keyed timeline and Avalonia virtualizing ItemsRepeater/StackLayout are the selected precedents.
- Runtime owns transport/residency; Controls owns visible demand and rows; host shell stays host-owned.
- Reject new chevrons/icons/emoji/toolbar/cards/second scroller/separate list/progressive partial body.
- Later validation: themes, hover/focus/disabled/loading, narrow width/trim, keyboard/automation, bounded realization/clearing, anchor/focus, drain, manual Windows visual. Status: not run.

## Comprehensive Deterministic Proof

### Oracle and gates

Oracle includes physical rows, classifier/semantic identities/aliases, descriptors/neighborhoods, cutoff, compact notifications/deltas, whole-body responses, Runtime journal/tombstones/completions/demands, and Controls rows.

Gate commit, notification projection, subscriber acceptance, reducer, query start, message read, part read, response, journal install, Controls projection. Use no sleeps, idle checks, polling, retry, provider prose, or eventual timing proof.

### Coverage classes

Retain V2 EC-01–EC-26 and add:

| ID | Class |
| --- | --- |
| `EC-27` | enriched mutation target and neighborhood result before/inside/after later targets; reverse completion and bounded replacement |
| `EC-28` | compact notification → exact GET versus update/removal/delta/noReply, both topologies, lifecycle retirement |
| `EC-29` | delta framing below/at/above L5 with exact concatenation and no whole-body compact event |
| `EC-30` | gapless manual/continuation/replay partitions across current-tail→descriptor transition with stable semantic IDs |
| `EC-31` | replay source outside/inside/deleted/reverted, parent aliases, intermediate/final classification |
| `EC-32` | marker/summary/adjacent invalidation, physical/semantic count parity, no-successor tail recovery |
| `EC-33` | L2/L5 below/at/above bytes/units/memory/depth/tokens/complexity/deadlines and query/projection selection |
| `EC-34` | official default event contract unaffected; compact projection fixed and no negotiation/fallback |

Coverage-manifest tests reject every unclassified supported tuple. Shared sanitized TypeScript/C# classifier fixtures require identical disposition/key/parent/turn/count outputs.

### Sidecar tests

- projector/import rollback, completion orders, replay, fork, revert/cleanup, structural mutation, restart no scan;
- protocol envelope producer and malformed forms;
- gapless partitions/manual/auto/replay/continuation/repeated compaction;
- catalog page/neighborhood/equal-time/index query plans and >100 old mutations;
- page/get read transaction;
- compact projection, target fields, sync filtering, delta framing, official default projection preservation;
- old schemas/routes/diagnostics absent.

### Runtime/Controls tests

- all EC classes under each compact topology;
- exact GET notification ordering, noReply, two/three tickets, nonresident owners, tombstones/completions;
- normal history, region demand, cutoff, snapshots, lifecycle/drain;
- classifier parity, Working/final/replay/predecessor once;
- virtualized realization/clearing, action policy, anchor/focus/accessibility.

### Exact selected-sidecar gates

One-shot explicit-test-mode gates: before commit; after commit/before compact publication; after message/part/catalog/neighborhood queries; before response; Runtime notification acceptance, GET/journal install, and Controls projection. No production capability or timeout/retry behavior.

Representative cases: queued notification/page install; compaction/immediate prompt; regions 1–3; neighborhood structural mutation; revert during acquisition; compact notification/GET/remove overlap; reverse tickets; normal history exhaustion; reset/switch retirement; L2/L5 large body/delta; classifier replay/continuation continuity.

## Complete Deletion and Update Inventory

### Delete old transcript machinery

- old window/manifest/staging/maintenance/admission/status/cursor/trigger/limit schema;
- transcript-window/index services, full-tail projection, prompt reconciliation event, DB command/import state;
- `/transcript_window`, `/compacted_range`, `/turns`, generated types;
- Core window/range/status/revision interfaces/DTOs;
- Runtime windowing, materialization triggers, replacement merge, pending/idle/busy/stale/retry/range/turn/source-generation/double snapshot install;
- Controls static archive owners/semaphores/reservations/range/revision/retry/budgets, duplicate identity paths, top-pinning, nested lists, ancestry-only policy;
- archive-named drain and controlled caller, replaced directly.

### Delete dedicated compaction incident diagnostics

- sidecar compaction diagnostic recorder/files/routes/hooks/headers;
- Core diagnostics-root configuration used only by it;
- Runtime incident recorder/partial/event/transport hooks;
- Controls incident sync/projection;
- Zellij configuration, LiveSmoke polling, tests, current docs/generated route.

Retain independent generic stream/transport diagnostics and historical plans.

### Update compact projection surfaces

- internal synchronized event codecs/producers/projectors/replay for catalog target;
- custom compact route schemas/handlers/filters and Runtime parsers;
- official default projection agreement tests;
- generated custom API surfaces, fakes, docs, topology contracts;
- compaction producer protocol envelope and classifier docs.

## Dependency-Safe Implementation Sequence

1. Add failing deterministic gates, classifier fixtures, catalog target/neighborhood, compact projection, and limit tests.
2. Replace sidecar schema/indexes; implement classifier/reconciler/import/read transactions/catalog/neighborhood.
3. Add protocol envelope producer and compact projections/filtering/delta framing while preserving official defaults.
4. Introduce clean Core descriptors/demands/semantic rows/drain/snapshot contracts; update controlled fakes/callers directly.
5. Implement universal Runtime coordinator, compact notification GET path, neighborhood tickets, normal/region demand, cutoff, classifier/turns, snapshots, both compact topologies.
6. Implement flat virtualized Controls timeline, semantic actions, focus/anchor, generalized drain; update Zellij caller.
7. Delete every listed old and dedicated diagnostic surface in one coherent pass.
8. Run focused upstream/.NET tests, solution build, fast suite, all matching slow sidecar/rendering/scroll risks, exact current-RID proof, generated/stale/docs checks, operator-owned Windows visual/lifecycle proof.
9. Create clean upstream and parent local handoff commits; no publication/integration without authorization.

Validation status: **not run — planning only**.

## Coverage Register

| Obligation | Prior state | V3 state | Review state |
| --- | --- | --- | --- |
| body authority/index/writers | V2 covered | unchanged plus target fields | pending V3 verification |
| catalog locality | `P1-CB-08` | target + neighborhood + indexes | pending |
| event equivalence/limits | `P1-CB-09` | compact notification/GET, L5, framing/filtering | pending |
| continuation/final semantics | `P1-CB-10` | gapless partition/envelope/classifier/aliases | pending |
| normal history/revert/response ordering | V2 repaired | integrated with compact GET/neighborhood/classifier | pending adjacency |
| UI virtualization/lifecycle/snapshot | V2 covered | semantic row identity and drain retained | pending adjacency |
| deletion/diagnostics | V2 covered | unchanged | pending no-finding confirmation |
| proof/limits | V2 covered with findings | EC-27–34 and exact L2/L5 semantics | pending |
| implementation/runtime/manual | later only | explicit routes | not applicable to planning review |

## Expansion Options

- progressive partial region display;
- faster body batching/streaming instead of L2 one-message GET;
- simultaneous expanded regions;
- legacy migration;
- V2 message architecture;
- durable disconnect replay;
- empty successful terminal summary.

Each remains excluded absent explicit current authority or measured promotion evidence. None blocks Candidate B.

## Done and Manual Ledger

- [x] Preserve V0–V2.
- [x] Complete V2 comprehensive review.
- [x] Close discovery for `P1-CB-08`–`P1-CB-10`.
- [x] Consolidate all ten findings into V3.
- [x] Freeze V3 in a new file.
- [ ] Run comprehensive V3 verification because compact event format and partition contract materially changed.
- [ ] Remediate any finding in a new version and perform required independent verification.
- [ ] Reach planning saturation.
- [ ] Implement only after later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V3 verification | pending | blocks saturation/implementation | none |
| build/runtime/exact-sidecar proof | not run | no correctness claim | later implementation only |
| Avalonia/Windows proof | not run/operator-owned | visible acceptance unproved | no WSL substitute |
| existing idle candidate | preserved rejected evidence | must not be staged/extended | later delete/replace |

## Next Action

Run one read-only XHigh comprehensive review against this exact V3 file. The named material invalidation is the custom compact event format/GET primary protocol and gapless partition/classifier contract. Do not modify V0–V3 and do not implement.
