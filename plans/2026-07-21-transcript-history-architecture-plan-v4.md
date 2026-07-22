# Clean Candidate B Transcript History Plan — V4

Date: 2026-07-21

Phase: **Frozen Plan V4 — targeted verification barrier**

Confidence: discovery-complete; V1–V3 comprehensively reviewed; all twelve admitted planning findings are consolidated; not yet independently verified, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- **D1 — body/index model:** ordinary V1 messages/parts remain the sole body authority; one transactional metadata-only region index owns boundaries and summary discovery.
- **D2 — partition model:** descriptors are gapless marker-to-marker physical partitions with physical/semantic counts and one exact classifier preserving replay, continuation assistants, `Working`, final output, and predecessor continuity.
- **D3 — event model:** internal EventV2 storage/projectors use full `.2` mutation facts with `catalogTarget`; official default full/V1 and synchronized `.1` contracts remain unchanged through explicit adapters; fixed OpenCodeAvalonia compact streams are separate endpoints.
- **D4 — hydration model:** every compact update/session/child notification registers an authoritative typed GET ticket; every transcript/session result and event enters one Runtime journal/tombstone/completion coordinator.
- **D5 — demand/visibility model:** Runtime owns normal and descriptor demand, catalog neighborhoods, revert cutoff, child routing/hydration, snapshots, cancellation, caching, and drain; Controls own visible demand and one flat virtualized timeline.
- **D6 — limit model:** all Candidate B structural IDs are 1–4,096 UTF-16 units; canonical cursor maximum is 32,792 ASCII bytes/units; all authoritative body/metadata/session JSON operations use L2; compact streams use L5; every deadline/breach is explicit.
- **D7 — deletion model:** remove old transcript/window/range/turn/retry/stale/static-owner machinery and dedicated compaction-incident diagnostics; preserve independent generic diagnostics and official event/sync behavior.

## Blockers

- **None for targeted V4 verification.**
- Implementation remains blocked until `P1-V3-01` and `P1-V3-02` plus material adjacency receive independent targeted verification.
- Executable, exact-sidecar, generated-output, Avalonia, and Windows evidence remain later implementation proof.

Human decisions: none.

## Version and Review Lineage

| Version | File | Review result |
| --- | --- | --- |
| V0 | `plans/2026-07-21-transcript-history-architecture-investigation.md` | initial selected direction |
| V1 | `plans/2026-07-21-transcript-history-architecture-plan-v1.md` | `P1-CB-01`–`P1-CB-07` |
| V2 | `plans/2026-07-21-transcript-history-architecture-plan-v2.md` | `P1-CB-08`–`P1-CB-10` |
| V3 | `plans/2026-07-21-transcript-history-architecture-plan-v3.md` | `P1-V3-01`, `P1-V3-02` |
| V4 | this file | consolidated current candidate |

V0–V4 are immutable review history. Comprehensive V3 review task: `session-id-0095`.

## Finding Dispositions

All prior findings remain accepted and use their earlier V3 repairs. V4 adds:

| Finding | Disposition | V4 repair |
| --- | --- | --- |
| `P1-V3-01` compact projection/session/child hydration | accepted; `direct-repair` | explicit internal `.2`/official V1+`.1` projection adapters, fixed custom endpoints, complete event-family table, exact session/child GET tickets and retirement |
| `P1-V3-02` metadata/identity/cursor/profile gaps | accepted; `direct-repair` | structural identity validation, canonical cursor bound, typed L2 assignments for every authoritative JSON operation, transactional import rollback and proof |

No finding authorizes Candidate A, whole-body compact events, polling, repair loops, failover, migration, another body store, or new UI chrome.

## Goal and Scope

Implement, only after a later prompt, clean Candidate B:

1. normal upstream messages are the only bodies;
2. compacted regions are incrementally indexed and boundedly targetable;
3. OpenCodeAvalonia consumes compact identity operations and authoritative GET/page results without changing official OpenCode event contracts;
4. one coordinator converges active and managed-child session facts, transcript state, revert, demands, and snapshots;
5. one virtualized Controls timeline preserves current compact/replay/Working/final/copy-only behavior; and
6. all failed machinery is deleted and all normal-operation interleavings are deterministically proved.

Included: selected custom current-RID sidecar, internal/sync/custom event projections, workspace history/replay/warp adapters, schema/projectors/import, catalog/neighborhood, page/get, active and child hydration, Runtime/Controls/snapshots, generated/sample/tool/docs/tests/handoff.

Excluded: implementation now; durable disconnect replay; V2 body architecture; official/ambient sidecars; multi-RID first-RC; multi-writer/Runtime-owner; legacy migration; new icons/chrome; LLM-judged tests.

## Operating Assumptions and Contracts

- One EventV2/import SQLite writer and one Runtime owner per session.
- One fixed OpenCodeAvalonia event topology active per session: managed compact Global Hub or compact advanced per-session SSE.
- Internal databases/events are clean `.2`; no old internal codec/database replay compatibility.
- Official default event/sync consumers remain V1/full and synchronized `.1` compatible through current-protocol adapters. This is preservation of a current external contract, not legacy Candidate B compatibility.
- V1 `(time_created,id)` cursor remains stateless and opaque to Runtime.
- Logical and part-level revert, visible-context noReply, managed child routing/activity, snapshots, fork/import/delete/update are supported.
- Preview repo-owned APIs/snapshots/catalog/custom endpoints can break cleanly.
- One expanded descriptor per control remains current behavior; Runtime has no global cap.

No executable proof exists yet.

## Closed Acceptance IDs

| ID | Requirement |
| --- | --- |
| `CB-ARCH-01` | ordinary messages/parts are the only body store |
| `CB-IDX-01/02/03` | scan-free restart, affected-neighborhood locality, all-writer transactionality |
| `CB-CLASS-01` | gapless physical partitions and exact semantic classifier |
| `CB-PAGE-01/02` | exact generated-cursor region and one-cut message-plus-parts response |
| `CB-CAT-01` | every mutation boundedly replaces authoritative descriptor neighborhood |
| `CB-EVT-01` | official event/sync compatibility and equivalent compact Runtime operations |
| `CB-HIST-01` | normal/current-tail history demand through exhaustion, no total cap |
| `CB-SYNC-01/02` | exact event/response convergence; valid nonresident operations never fault/invent bodies |
| `CB-REV-01` | exact revert/unrevert/cleanup membership |
| `CB-CHILD-01` | managed child lifecycle/routing/activity hydrate and retire through the same coordinator |
| `CB-CMP-01` | manual/automatic/replay/continuation/repeated compaction and live tail preserved |
| `CB-UI-01/02` | exact compact/replay/Working/final/predecessor/copy-only behavior on one virtualized timeline |
| `CB-LIFE-01` | all active/child demand/read/render owners drain; retired results cannot publish |
| `CB-SNAP-01` | body-free snapshot restore uses one baseline |
| `CB-DIAG-01/NEG-01` | dedicated incident and all old transcript mechanisms removed; generic/current contracts retained |
| `CB-LIMIT-01` | every ID/cursor/operation/event/deadline limit is exact and proved |
| `CB-PROOF-01` | full semantic matrix and exact selected-sidecar cases pass |

## Mechanism 1 — Persisted Region Projection

### Row and indexes

`compaction_region` keyed by `(session_id, marker_id)` stores marker ID/time, start ID/time, physical row count, semantic body count, summary ID, and 512-unit preview.

Indexes:

- primary `(session_id, marker_id)`;
- `(session_id, marker_time_created, marker_id)`;
- `(session_id, start_time_created, start_message_id)`.

No bodies, parts, ordinal, predecessor, cursor bytes, revisions, tail-start, replay list, aggregate byte/part totals, staging/status/lease/rebuild/repair state.

Query-plan tests map direct marker, catalog page, start-key pivot, marker predecessor/successor, session cascade, and summary/message PK queries to indexes and reject catalog scans/global temporary sorts.

### Completion/writers

Descriptor completion requires marker plus one non-error terminal `summary=true` assistant child with nonempty persisted summary text. One idempotent affected-neighborhood reconciler runs after both synchronized message/part writes and removals with preimages. Replay uses same projectors. CLI import validates and inserts all rows/references, derives catalog, and commits atomically. Session deletion cascades. Logical revert only changes visibility; cleanup events mutate rows.

## Mechanism 2 — Gapless Partitions and Classifier

- Descriptor 1 starts at first physical session message; N>1 starts immediately after previous currently valid marker; end is own marker exclusive.
- Protocol producer writes one first ignored synthetic text-part envelope on replay/continuation users containing owner marker and replay source when applicable.
- Classifier preserves ordinary users, canonical replay once, non-summary assistants, post-continuation Working/final, and zero-part ordinary rows.
- It suppresses marker, summary body, continuation user, duplicate replay, and malformed/failed stranded protocol rows as specified; contradictory relationships fail affected partition.
- Replay source inside partition aliases replay-owned assistants to source; outside partition emits canonical replay ID; deleted source never resurrects.
- Physical count includes every persisted row; semantic count includes emitted body rows; predecessor summary is validated/materialized once outside counts.
- Marker/summary invalidation propagates earliest removed start to nearest valid successor and fully reclassifies; no successor becomes normal current tail.
- Runtime/sidecar share sanitized classifier fixtures; Controls receive semantic keys/origins/parents/turn owners only.

## Mechanism 3 — Catalog Target and Neighborhood

### Internal required target

Internal synchronized `.2` message/part update/removal data includes required:

```text
catalogTarget = { messageID, timeCreated }
```

Part target is owning message. Producers capture pre-delete time, projectors validate target/preimage, body/catalog/event commit atomically, and only then projections publish. Missing/mismatched preimage fails transaction; `.1` internal replay is not retained.

### Descriptor/API

Catalog descriptor returns marker ID/time, start ID/time, opaque generated V1 end cursor, physical/semantic counts, summary ID/time, and preview. Main catalog is newest-query/chronological-page with 100 descriptors/page and no total cap.

Neighborhood endpoint accepts explicit anchor ID/time and returns echoed anchor, optional pivot, beginning/end flags, invalidation marker IDs, and chronological predecessor/pivot/successor descriptors (0–3 structural rows).

Runtime invalidates known affected span on notification, issues one indexed query, rejects older overlap, authoritatively replaces returned span, applies visibility afterward, and journals install. Query failure makes only affected span unavailable; no full repage/retry/repair/cursor decode.

All ordered comparisons use time plus ID.

## Mechanism 4 — Event Projection Boundaries

### Internal, official, and custom contracts

1. **Internal EventV2/EventTable `.2`:** full current facts plus required `catalogTarget`; projectors/replay/database use this only.
2. **Official default full V1 projection:** exact current official event property shapes, no custom target fields.
3. **Official synchronized `.1` projection:** exact current `.1` synchronized data/version.
4. **Official `.1` ingress adapter:** live workspace sync, history sync, and replay enrich `.1` to internal `.2` transactionally; update data supplies target and removals derive target from pre-delete DB state. Missing preimage rejects ingestion.
5. **OpenCodeAvalonia compact projection:** fixed custom identity operations derived directly from internal `.2` before official down-projection.

Apply official `.2→V1/.1` egress consistently to default `/event`, default `/global/event`, `/sync/history`, and session-warp batches. Apply `.1→.2` ingress consistently to workspace live/history and `/sync/replay`. Internal database/history remains `.2` only.

### Fixed custom endpoints

- `GET /global/event/opencode-avalonia`
- `GET /event/opencode-avalonia?sessionID=...`

Both are streaming/no-compression routes with explicit schemas. No query negotiation, fallback, duplicate topology, or custom `sync` envelope. Existing official endpoints remain unchanged.

### Exhaustive custom projection table

| Internal family | Compact operation and authoritative fact |
| --- | --- |
| message/part updated | IDs + catalogTarget; universal-ticket exact message GET |
| message/part removed | IDs + catalogTarget; coordinator tombstone/neighborhood query |
| part delta | ordered L5-compliant fragments |
| session created/updated | sessionID + optional parentSessionID; exact session GET ticket |
| session deleted | sessionID + optional parentSessionID; lifecycle tombstone/route retirement |
| session compacted | sessionID; catalog notification only |
| session status | preserve current normalized bounded status metadata |
| permission/question | preserve the current event edge and current authoritative aggregate-read behavior; route through existing serialized operator under coordinator generation |
| todo updated | preserve current bounded todo payload if current reducer owns it; otherwise use its current authoritative GET—implementation inventory must classify exactly one |
| session error | preserve current bounded normalized error metadata under L5/generic redaction |
| server connected/disposed and required control events | preserve current lifecycle metadata |
| managed child message/part events | same compact IDs/GET contract scoped to child and routed by parent identity |
| `sync` | never serialized on custom streams |
| transcript reconciled/incident-only events | deleted |

A source-policy test enumerates every currently selected Runtime event family and requires one classification: compact+GET, compact tombstone, preserved bounded metadata, current authoritative aggregate read, lifecycle control, or deleted. Silent omission fails.

### Session and child hydration

- Active `session.updated/created` registers exact session GET through universal ticket and installs title/share/revert/parent/current session facts.
- Compact lifecycle payload carries optional parent identity for immediate managed-child route establishment/retraction.
- Managed child updates register child-scoped session/message GET tickets before parent task/activity publication.
- Child tickets retire on reparent, route retraction, child deletion, parent reset/switch, attachment loss, and disposal.
- Newer removal/tombstone or retired generation wins over stale GET.

## Mechanism 5 — Ordinary Bodies and Limits

### Structural identity invariant

Candidate B session/message/part/marker/summary/start/parent/owner/source identities are 1–4,096 decoded UTF-16 units and retain required prefix/schema rules.

Enforce at HTTP decode, EventV2 internal/custom projection, official ingress adapter, import decode, protocol-envelope validation, and before persistence. Import validates every identity/reference inside its immediate transaction; any breach rolls back all body/catalog/event effects. No new total import-size cap is introduced.

### Canonical cursor

- canonical base64url UTF-8 JSON `{id,time}`;
- ID satisfies bounded MessageID;
- time is nonnegative safe-integer milliseconds;
- maximum canonical cursor is 32,792 ASCII bytes/code units;
- reject oversized, malformed, duplicate-field, noncanonical, or invalid-ID cursors before DB query;
- Runtime remains opaque: no construct/decode/persist.

### Transactional reads and typed operation profile

Message page and exact message GET read message+parts in one SQLite transaction.

Bind by typed operation—not URL heuristics—to L2:

- message page;
- exact message GET;
- noReply whole-message response;
- catalog page;
- catalog neighborhood;
- active-session metadata GET;
- managed-child session/message GET.

Request identity/cursor breach rejects before DB. Response breach fails once with no partial install/retry/fallback/substitute cursor. Neighborhood failure affects only its span. Session hydration failure publishes no stale session/child facts.

## Mechanism 6 — Compact Runtime Wire and Universal Coordinator

### Compact notification wire

OpenCodeAvalonia update notifications carry identities/target only; whole values travel under typed L2 GET. Removals are tombstones. Session notifications hydrate exact session. Delta is fragmented before publication into exact-concatenation L5-compliant events. Precommit guard proves both custom projections serializable. Irreducible compact-notification overflow rejects before durable mutation.

Managed custom route filters `sync` before serialization. Official control-plane/default sync behavior remains on official endpoints.

### Coordinator state

Session/attachment/visibility generation; application ordinal; physical/semantic resident state; tombstones; completed parts; orphans; aliases/turn owners; optimistic/terminal overlays; catalog/neighborhood state; normal/region demands; child routes/tickets; revert cutoff; snapshots; every active ticket and journal to oldest ticket.

### Universal ticket protocol

Every compact notification, exact GET/session GET, page, catalog/neighborhood, noReply response, demand, snapshot baseline, and selected aggregate read captures generations/ordinal, performs I/O outside application lane, merges against newer journal operations, validates ownership/body/catalog/visibility, installs as a new journal operation visible to older tickets, prunes safely, then publishes.

Tombstones/new whole values win; completed parts never reopen; deltas do not duplicate; optimistic aliases settle once; valid nonresident operations never fault solely for nonresidency. Exactly one custom topology feeds the same reducer.

### Demand/revert/lifecycle

- Baseline subscribes first, loads catalog/session/current turn/latest marker seam, no window.
- Normal history top-edge demand coalesces by session/visibility/oldest key, loads through opening prompt/exhaustion, preserves anchor, exposes HasMore, and has no automatic retry.
- Descriptor demand validates complete partition/classifier/continuity and publishes atomically.
- Revert cutoff message/optional-part applies before every catalog/body/event/response/action/snapshot/Controls publication; unrevert re-exposes persisted facts; cleanup tombstones precede clear.
- Hide/detach/reset/reparent/switch/import/shutdown/disposal retire all active/child tickets/demands and await generalized `DrainTranscriptPresentationAsync` plus render retirement.

## Mechanism 7 — Turns, Controls, and Snapshots

Runtime retains raw finish/error/summary/protocol/completion until classifier and derives Working/final over complete semantic segments. Leading mid-turn rows wait for older demand. `/turns` is deleted.

Controls use one stable-key top-level ItemsRepeater with virtualizing StackLayout for normal, provisional/completed compact, replay, predecessor, expanded, and Working rows. Preserve current `Compacted - <preview>`, `+`/`-`, pointer/Enter/Space, focus/anchor, one-open, canonical replay, Working/final, predecessor once, and semantic whole-message-copy-only history. No new chrome/icons/list/scroller.

Body-free snapshot stores no cursor/body/demand/revision/expansion, binds session/workspace/creation identity, installs cutoff, subscribes first, runs one coordinator baseline, and rejects old schema with no migration.

## Exact Limits and Deadlines

### L1 catalog page

100 descriptors; 101+ continuation; no total cap. Neighborhood 0–3 is structural, not tunable.

### L2 authoritative JSON operation

- 83,886,080 UTF-8 wire bytes;
- 80,000,000 UTF-16 code units;
- `wireBytes + 2 × codeUnits <= 201,326,592`;
- depth 64;
- 4,000,000 tokens;
- 1,500,000 property/object/array nodes;
- exclusive 30-second total operation deadline.

All conditions conjunctive. Breach fails once/no partial/retry/fallback. Region aggregate has no cap because body reads one message at a time. Deterministically prove a 100-descriptor worst-case response, including maximum canonical cursors, fits L2; otherwise reopen L1/L2 rather than inventing a profile.

### L3 summary preview

512 normalized UTF-16 units; above stores 509 plus `...`; body unaffected.

### L4 visible expansion

One descriptor per control; no Runtime/global cap.

### L5 compact event profile

Final topology-specific JSON data:

- every identity 1–4,096 UTF-16 units;
- 83,886,080 UTF-8 event-data bytes;
- 80,000,000 decoded UTF-16 units;
- `wireBytes + 2 × codeUnits <= 201,326,592`;
- physical SSE line 83,890,176 UTF-8 bytes excluding LF;
- depth 64;
- 4,000,000 tokens;
- 1,500,000 structural nodes;
- first server-connected complete event: exclusive 30 seconds from request start;
- each later complete event: exclusive 30 seconds from prior accepted dispatch.

Breach terminally fails affected attachment; no partial/retry/failover/topology switch. Delta is framed before publication.

## UI Affordance Precedent Brief

Preserve existing dense Button disclosure, text, `+`/`-`, margins/resources, pointer/keyboard, automation, focus/anchor, one-open behavior. Use OpenCode Desktop flat keyed timeline and Avalonia virtualizing ItemsRepeater/StackLayout precedent. Runtime owns I/O/residency; Controls own visible demand/rows; host shell remains host-owned. Reject new glyphs/icons/toolbars/cards/scrollers/lists/partial-region UI.

Later visual status: themes, focus/hover/disabled/loading, narrow width, keyboard/automation, realization/clearing, anchor/drain, Windows manual review **not run**.

## Deterministic Proof Model

Retain V3 EC-01–EC-34 and add:

| ID | Class |
| --- | --- |
| `EC-35` | internal `.2` ↔ official V1/`.1` projection across default event, history, replay, warp, workspace live sync |
| `EC-36` | active session exact GET versus update/delete/revert/unrevert and retired generation |
| `EC-37` | managed child create/update/reparent/delete/message/part exact GET and parent route retirement |
| `EC-38` | exhaustive selected-event classification; no omitted/duplicate sync/full body on custom stream |
| `EC-39` | identity 1/4,096/4,097 across HTTP/EventV2/import/protocol/persistence and transactional rollback |
| `EC-40` | canonical cursor max 32,792, malformed/noncanonical/duplicate/unsafe-time rejection before DB |
| `EC-41` | typed L2 selection and every below/at/above/deadline boundary for catalog/neighborhood/session/child GET |
| `EC-42` | 100 maximum-identity/cursor descriptor serialization fits L2 or reopens reviewed limit decision |

Coverage-manifest test rejects unclassified supported tuples/event families. Gate commit/projection/acceptance/reducer/query/message/part/response/install/Controls. Shared TypeScript/C# classifier fixtures require identical outputs. No sleep/idle/polling/retry/provider prose as order proof.

Exact selected-sidecar test mode supplies acknowledged one-shot gates around commit, custom/official projection, event acceptance, message/part/catalog/neighborhood/session reads, journal install, child routing, and Controls projection. It is absent outside test mode and has no timeout/retry product semantics.

## Complete Deletion and Preservation Inventory

Delete all old transcript window/manifest/staging/maintenance/admission/status/limit schema/services/routes/generated APIs; whole-tail projection/reconciliation; Core window/range/revision DTOs; Runtime windowing/merge/materialization/pending/idle/stale/range/turn/source-generation/double-install paths; Controls static archive ownership/reservations/range/retry/budgets/nested lists/top-pinning/ancestry-only actions; archive-named drain alias; current rejected idle candidate.

Delete dedicated compaction incident sidecar recorder/files/routes/hooks/header, Core config, Runtime recorder/hooks/profile, Controls records, Zellij config, LiveSmoke polling, tests/current docs/generated route. Preserve generic diagnostics and historical plans.

Preserve official default full/V1 and synchronized `.1` contracts via explicit adapters; preserve current generic transport/SSE safety, child-task limits, observer coalescing, action routes, and generic diagnostics.

Update custom endpoint schemas/generated API, event adapter tests, active/child contracts/fakes, classifier protocol docs, current-state/control/transcript/test/smoke/provenance docs, Zellij generalized drain caller.

## Dependency-Safe Implementation Sequence

1. Add failing gates, classifier fixtures, event adapter/agreement, identity/cursor/profile, active/child hydration, and EC matrix tests.
2. Replace sidecar schema/indexes; implement reconciler/import/classifier/read transactions/catalog/neighborhood.
3. Implement protocol envelope and internal `.2` plus official egress/ingress adapters across event/history/replay/warp/workspace sync.
4. Add fixed custom endpoints, exhaustive event projection, compact limits/filtering/delta framing.
5. Introduce clean Core descriptors/demands/semantic session-child operations/drain/snapshot contracts; update controlled callers directly.
6. Implement universal Runtime coordinator, exact GETs, active/child routing, neighborhoods, demands, cutoff, turns, snapshots, both custom topologies.
7. Implement flat virtualized Controls timeline, semantic actions/focus/anchor/drain; update Zellij.
8. Delete every listed old/incident surface in one coherent pass.
9. Run focused upstream/.NET, build, fast suite, all matching slow sidecar/render/scroll risks, exact current-RID cases, generated/stale/docs checks, operator Windows visual/lifecycle proof.
10. Create clean upstream and parent local handoff commits; do not publish/integrate without authorization.

Validation status: **not run — planning only**.

## Coverage Register

| Obligation | V3 result | V4 repair | Verification state |
| --- | --- | --- | --- |
| prior index/classifier/catalog/convergence/UI/deletion repairs | comprehensively covered | retained | carry forward after applicability check |
| official/internal event mapping | `P1-V3-01` | complete projection/adapter/custom endpoint contract | targeted pending |
| active session/revert hydration | `P1-V3-01` | exact session GET universal ticket | targeted pending |
| managed child routing/activity | `P1-V3-01` | parent identity + child exact GET/lifecycle | targeted pending |
| identity/cursor bounds/import | `P1-V3-02` | structural invariant/canonical cursor/rollback | targeted pending |
| metadata/session operation profiles | `P1-V3-02` | typed L2 assignment/breach proof | targeted pending |
| proof matrix | findings required additions | EC-35–EC-42 | targeted pending |
| runtime/manual evidence | later only | routes explicit | not applicable to planning verification |

## Expansion Options

Progressive region display, faster body batching/streaming, simultaneous expanded descriptors, legacy migration, V2 body architecture, durable disconnect replay, and empty successful summaries remain excluded absent explicit promotion evidence. None blocks Candidate B.

## Done and Manual Ledger

- [x] Preserve V0–V3.
- [x] Complete comprehensive V3 review.
- [x] Consolidate `P1-V3-01` and `P1-V3-02` into V4.
- [x] Freeze V4 in a new file.
- [ ] Run targeted verification of both repaired roots and material adjacency.
- [ ] Reach planning saturation if clean; otherwise remediate in a new version.
- [ ] Implement only after a later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V4 targeted verification | pending | blocks saturation/implementation | none |
| build/runtime/exact-sidecar proof | not run | no correctness claim | later implementation |
| Avalonia/Windows proof | not run/operator-owned | visible acceptance unproved | no WSL substitute |
| existing idle candidate | rejected evidence | must not be staged/extended | later delete/replace |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / TARGETED(P1-V3-01, P1-V3-02 plus material adjacency)` against this exact V4 file. Carry the unchanged comprehensive V3 baseline only after checking applicability. If clean, declare planning-saturated; if a changed mechanism remains incomplete, write a new immutable version and verify it. Do not implement.
