# Clean Candidate B Transcript History Plan — V5

Date: 2026-07-21

Phase: **Frozen Plan V5 — targeted verification barrier**

Confidence: discovery-complete; V1–V3 comprehensively reviewed; V4 targeted review admitted two narrow findings; all fourteen findings are consolidated; not yet independently verified, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- **D1:** ordinary V1 messages/parts remain the only transcript bodies; metadata-only gapless compact-region rows provide scan-free discovery.
- **D2:** internal full `.2` EventV2 data owns projection/replay/catalog targets; explicit adapters preserve official V1/full and synchronized `.1`; fixed OpenCodeAvalonia endpoints emit compact operations only.
- **D3:** every compact operation, exact body/session/child/diff read, page/catalog/neighborhood result, noReply response, snapshot baseline, and demand result enters one universal Runtime coordinator.
- **D4:** managed child lifecycle is first-class: compact transitions carry previous/current parent, custom per-session routes fan out reparent transitions, baseline uses authoritative `/children`, and exact task-origin binding gates child activity.
- **D5:** one exhaustive event-family manifest and one exhaustive structural-identity manifest are source-policy contracts; omission is a test failure.
- **D6:** Runtime owns normal/descriptor demand, catalog neighborhoods, revert membership, child routes, snapshots, caching/cancellation/drain; Controls own one flat virtualized presentation.
- **D7:** exact L1–L5 profiles and deadlines govern every typed operation; no path-string selection, partial publication, retry, polling, failover, or compatibility path.
- **D8:** delete all old transcript and dedicated incident-diagnostic machinery while preserving official event/sync and independent generic diagnostics.

## Blockers

- **None for targeted V5 verification.**
- Implementation remains blocked until `P1-V4-01` and `P1-V4-02` plus adjacency are independently verified.
- Executable/generated/exact-sidecar/Avalonia/Windows evidence remains later implementation proof.

Human decisions: none.

## Version Lineage

| Version | Review result |
| --- | --- |
| V0 | initial selected direction |
| V1 | `P1-CB-01`–`P1-CB-07` |
| V2 | `P1-CB-08`–`P1-CB-10` |
| V3 | `P1-V3-01`, `P1-V3-02` |
| V4 | `P1-V4-01`, `P1-V4-02` |
| V5 | this consolidated candidate |

Files use the same dated prefix and `-vN.md`; V0–V5 remain immutable review history. V4 targeted review task: `session-id-0094`.

## V4 Finding Dispositions

| Finding | Disposition | V5 repair |
| --- | --- | --- |
| `P1-V4-01` official ingress/child routing/event-family gaps | accepted; direct repair | family-specific `.1→.2` enrichment, previous/current parent fanout, authoritative child baseline/taskOrigin, exact selected-event manifest |
| `P1-V4-02` incomplete structural identity manifest | accepted; direct repair | exhaustive named identity classes including EventV2/task-origin/child-turn/control IDs, all-boundary enforcement and rollback |

All earlier findings keep their V4 repair. No finding authorizes Candidate A or another body/recovery architecture.

## Goal, Scope, and Assumptions

After a later explicit implementation prompt, deliver clean Candidate B: transactional metadata index; compact Runtime operations plus authoritative typed reads; exact replay/continuation classifier; complete active/child convergence; normal/descriptor demand; revert; snapshots; one virtualized Controls timeline; complete deletion; exhaustive normal-operation proof.

Included: selected current-RID custom sidecar, EventV2/internal/official/custom adapters, workspace history/replay/warp, active/child session routes, catalog/neighborhood/page/get/import, Core/Runtime/Controls, generated/sample/tool/docs/tests/handoff.

Excluded: implementation now, durable disconnect replay, V2 body architecture, official/ambient sidecars, multi-RID first-RC, multi-writer/Runtime-owner, legacy migration, new visible chrome/icons, LLM-judged tests.

Assumptions: one EventV2/import SQLite writer; one Runtime owner/session; exactly one compact Runtime topology active; V1 cursor opaque/stateless; official current event/sync contracts preserved through adapters; logical/part revert, visible-context noReply, managed child routing/activity, fork/import/delete/update and snapshots are supported; preview repo-owned shapes break cleanly.

No implementation/runtime evidence exists.

## Closed Acceptance Set

- `CB-ARCH-01`: ordinary messages/parts are sole bodies.
- `CB-IDX-01/02/03`: scan-free restart, affected-neighborhood locality, all-writer transactionality.
- `CB-CLASS-01`: gapless physical partitions and exact semantic replay/continuation/Working/final classifier.
- `CB-PAGE-01/02`: exact generated-cursor region and one-cut message-plus-parts read.
- `CB-CAT-01`: bounded authoritative catalog neighborhood per mutation.
- `CB-EVT-01`: official/internal/custom event contracts and equivalent compact Runtime outcomes.
- `CB-HIST-01`: normal/current-tail demand through exhaustion, no total history cap.
- `CB-SYNC-01/02`: no event/response loss/duplication/resurrection/stale overwrite; nonresident operations never fault/invent bodies.
- `CB-REV-01`: exact revert/unrevert/cleanup membership.
- `CB-CHILD-01`: cold/live/reparented managed child routing, task binding, activity and retirement are authoritative.
- `CB-CMP-01`: manual/automatic/replay/continuation/repeated compaction and live tail exact.
- `CB-UI-01/02`: compact/replay/Working/final/predecessor/copy-only behavior on one virtualized timeline.
- `CB-LIFE-01`: all active/child/read/demand/render owners drain; retired results cannot publish.
- `CB-SNAP-01`: body-free one-baseline snapshots.
- `CB-DIAG-01/NEG-01`: dedicated incident and all old transcript mechanisms gone; generic/current contracts retained.
- `CB-LIMIT-01`: exhaustive IDs/cursors/operations/events/deadlines have exact bounds and proof.
- `CB-PROOF-01`: complete semantic matrix and exact selected-sidecar cases pass.

## Mechanism 1 — Region Projection and Classification

One `compaction_region` row keyed `(session_id,marker_id)` stores marker ID/time, start ID/time, physical row count, semantic body count, summary ID, and 512-unit preview. Indexes: primary, `(session_id,marker_time_created,marker_id)`, `(session_id,start_time_created,start_message_id)`. Query-plan tests reject scans/global sorts.

Completion requires marker plus one non-error terminal `summary=true` assistant with nonempty persisted summary text. One idempotent affected-neighborhood reconciler runs after both synchronized message/part writes/removals with preimages; replay uses same projectors; import validates/inserts/derives/commits atomically; logical revert only filters visibility; cleanup mutates rows.

Partitions are gapless: first session row→marker1; immediate successor markerN−1→markerN. Replay/continuation users carry first ignored protocol envelope with owner marker and replay source when applicable. One TypeScript/C# classifier preserves ordinary users, canonical replay once, non-summary assistants, post-continuation Working/final and zero-part rows; suppresses marker/summary/continuation/duplicate replay protocol; aliases replay children when source already present; rejects contradictory protocol.

Physical count includes all rows; semantic count includes emitted body rows; predecessor summary validates/materializes once outside counts. Invalidation propagates earliest removed start to nearest valid successor and fully reclassifies; no successor becomes current-tail history. Normal append/repair remains local.

No body/part/ordinal/predecessor/cursor/revision/tail-start/replay-list/aggregate-size/staging/lease/rebuild state is persisted.

## Mechanism 2 — Catalog Target and APIs

Internal `.2` full mutation facts contain required `catalogTarget=(messageID,timeCreated)` for message/part update/removal. Part target is owner message. Producers capture pre-delete key; projectors validate preimage; body/catalog/event commit together.

Main catalog cursor-pages 100 descriptors with no total cap. Descriptor returns marker/start IDs+times, opaque generated V1 end cursor, physical/semantic counts, summary ID/time/preview.

Neighborhood endpoint accepts anchor ID/time and returns echoed anchor, pivot, edge flags, invalidation IDs, and chronological predecessor/pivot/successor descriptors (0–3 structural rows). Runtime invalidates known span, issues one indexed ticket, rejects superseded result, authoritatively replaces span, applies revert visibility, journals install. Failure affects only span; no full repage/retry/repair/decode.

Every ordered comparison uses time+ID.

## Mechanism 3 — Internal/Official/Custom Event Contracts

### Projection boundaries

1. Internal EventV2/EventTable stores full `.2` facts with catalogTarget.
2. Official default `/event` and `/global/event` expose exact current V1 full shapes.
3. Official synchronized egress exposes exact current `<event>.1` shape.
4. Official `.1` ingress from workspace live/history, `/sync/replay`, and warp enriches transactionally to internal `.2`.
5. Fixed custom endpoints derive compact operations directly from internal `.2`:
   - `/global/event/opencode-avalonia`
   - `/event/opencode-avalonia?sessionID=...`
6. Custom streams never serialize `sync`; official routes retain it as currently required.

Apply one shared `.2→official V1/.1` adapter to default event/global/history/warp egress. Apply one family-specific `.1→.2` adapter to workspace live/history/replay ingress:

| Official `.1` family | `.2` target enrichment |
| --- | --- |
| message updated | use immutable message time in full info; validate against DB when present |
| message removed | load pre-delete/current target in destination transaction; missing required preimage rejects ingestion |
| part updated | lookup owning MessageTable row in destination transaction to obtain immutable time; validate owner/session |
| part removed | lookup owning message preimage; missing required preimage rejects ingestion |

Internal DB/history is `.2` only. Official `.1` is a current external-protocol adapter, not old Candidate B compatibility.

### Compact selected-event manifest

One source-policy manifest enumerates every Runtime-selected family; omission fails generation/tests.

| Family | Fixed custom disposition |
| --- | --- |
| message/part updated | IDs + catalogTarget; exact message GET ticket |
| message/part removed | IDs + catalogTarget; tombstone/neighborhood ticket |
| part delta | ordered L5-framed fragment |
| session created/updated | session ID, previous parent ID, current parent ID; exact session GET |
| session deleted | session ID, previous/current parent when known; lifecycle tombstone/route retirement |
| session compacted | session ID; catalog notification |
| session status | preserve current bounded normalized status payload |
| session idle | session ID; normalize authoritative idle status without transcript refresh |
| session diff | session ID; current authoritative diff GET under typed L2 |
| todo updated | preserve current bounded todo payload under L5; no conditional later choice |
| permission/question | preserve current event edge and current authoritative aggregate-read operator under coordinator generation |
| session error | current bounded normalized/redacted error metadata under L5 |
| server connected/disposed and selected control events | preserve current lifecycle metadata |
| managed child message/part/lifecycle | same compact IDs/GET rules plus previous/current parent route facts |
| sync | never custom-serialized |
| transcript reconciled/incident-only | deleted |

The implementation inventory must mechanically compare this manifest to the actual selected Runtime type set and fail on any added/unclassified family.

## Mechanism 4 — Managed Child Authority

### Parent transition and custom-stream fanout

Internal session created/updated/deleted `.2` transition records carry both previous and current parent IDs obtained from transaction pre/post state.

- Managed Global compact stream emits one transition operation with both.
- Parent-filtered custom per-session stream emits/fans out the transition to both previous and current parent subscriptions when they differ, allowing old-route retraction and new-route establishment.
- No parent receives duplicate transition for one event.
- Child message/part compact operations carry child ID and resolved current parent ID; if reparent ordering races, transition generation decides route and stale parent tickets retire.

### Cold attach/reconnect baseline

Use the existing authoritative `/session/{parent}/children` read, bound to L2, in the parent coordinator baseline and after attachment-generation reset. For every child:

1. exact session GET supplies current parent and taskOrigin;
2. validate taskOrigin exact structural binding:
   - `parentSessionId` equals active parent;
   - parent task message ID;
   - task `toolCallId`;
   - child-turn message ID when present/required;
3. route child only after binding validation;
4. hydrate the referenced/current child turn through child-scoped exact message/page GET tickets before parent activity publication;
5. conflict/missing binding makes only that child route unavailable; never guess by title/order.

### Live child activity and retirement

Child session/message/part notifications create child-scoped tickets and install through universal journal before parent task/activity projection. Retire on reparent, old-route transition, child deletion, parent reset/switch, attach loss, snapshot import, shutdown, disposal, or newer tombstone. Stale GET cannot resurrect route/activity.

## Mechanism 5 — Structural Identity and Cursor Contract

### Exhaustive identity manifest

Every listed structural identity is 1–4,096 decoded UTF-16 units plus its required prefix/schema:

- EventV2 event ID;
- EventV2 aggregate/session identity;
- session ID;
- message ID;
- part ID;
- marker, summary, and start message IDs;
- current and previous parent session IDs;
- protocol owner marker and replay source IDs;
- task-origin parent/message IDs;
- task `toolCallId`;
- child-turn message ID;
- permission and question IDs when carried by selected events;
- catalog anchor/pivot/invalidation IDs;
- compact envelope directory/project/workspace identity where represented as an identity, not arbitrary display text.

Provider/model labels, user-visible text, file contents, and unrelated display values are not structural IDs and retain their owning limits.

Enforce manifest at local production, HTTP decode, official ingress adapter, internal EventV2 decode/projection, compact projection, protocol envelope, import decode, replay/history, and before persistence. Import/replay validates all references inside its transaction; any breach rolls back all body/catalog/event effects.

One generated/source-policy identity manifest must match actual Candidate B schemas; omission fails tests.

### Cursor

Canonical base64url UTF-8 JSON `{id,time}`; bounded MessageID; nonnegative safe-integer millisecond time; max 32,792 ASCII bytes/units. Reject oversize/malformed/duplicate/noncanonical/invalid-ID before DB. Runtime never constructs/decodes/persists.

## Mechanism 6 — Typed Authoritative Reads and Limits

Message page/get hydrate message+parts in one SQLite read transaction.

Typed L2 operations:

- message page;
- exact message GET;
- noReply whole-message response;
- catalog page;
- catalog neighborhood;
- active session GET;
- managed child session/message/page GET;
- parent `/children` discovery;
- session diff GET;
- current permission/question aggregate reads retained by manifest.

No URL substring selection. Identity/cursor breach rejects before DB. Response breach fails once/no partial/retry/fallback/substitute cursor. Catalog/neighborhood/child failure affects only owning span/route; stale facts do not publish.

## Mechanism 7 — Compact Wire and Universal Coordinator

Compact update notifications carry IDs/target; exact GET is primary body protocol. Removal is tombstone. Session notification exact GET supplies title/share/revert/parent/taskOrigin. Delta fragments before publication into L5-compliant exact-concatenation events. Precommit guard proves both custom projections serializable; irreducible compact overflow rejects before commit.

Coordinator owns session/attachment/visibility/route generations, application ordinal, canonical physical/semantic state, tombstones, completions, orphans, aliases/turn owners, optimistic/terminal overlays, catalog/neighborhood, normal/region demand, child routes/tickets, revert cutoff, snapshots, and journal to oldest ticket.

Every event/compact notification/GET/page/catalog/neighborhood/noReply/diff/children/aggregate result registers one ticket, performs I/O outside lane, merges newer operations, validates ownership/visibility, installs as journal operation visible to older tickets, prunes safely, then publishes. Exactly one custom topology is active.

Baseline subscribes first and hydrates active session, children, catalog, current turn/latest marker seam. Normal history demand coalesces by oldest key through opening prompt/exhaustion; descriptor demand validates whole partition/classifier/continuity. Revert message/optional-part cutoff applies to every body/catalog/action/snapshot/Controls surface. Lifecycle advances generations, cancels/drains all active/child owners, and awaits generalized `DrainTranscriptPresentationAsync` plus render retirement.

## Mechanism 8 — Turns, Controls, Snapshots

Runtime preserves raw finish/error/summary/protocol/completion until classifier and derives Working/final over complete semantic segments; leading mid-turn waits for older demand; `/turns` deleted.

Controls use one stable-key top-level ItemsRepeater with virtualizing StackLayout for normal, compact, canonical replay, predecessor, expanded, and Working rows. Preserve current disclosure/`+`/`-`/pointer/Enter/Space/focus/anchor/one-open/copy-only behavior; no new chrome/icons/list/scroller.

Snapshot remains body/cursor/demand/revision-free, binds session/workspace/creation identity, subscribes first, hydrates active/children/catalog/current history through coordinator, and has no old reader/migration.

## Exact Limits and Deadlines

- **L1 catalog:** 100 descriptors/page; continuation above; no total cap. Neighborhood 0–3 structural rows.
- **L2 authoritative JSON:** 83,886,080 UTF-8 wire bytes; 80,000,000 UTF-16 units; `wire + 2×units <= 201,326,592`; depth 64; 4,000,000 tokens; 1,500,000 structural nodes; exclusive 30-second total operation deadline.
- **L3 preview:** 512 normalized UTF-16 units; above 509+`...`; exact body unaffected.
- **L4 expansion:** one descriptor/control; no Runtime/global cap.
- **L5 compact event:** each identity 1–4,096 units; 83,886,080 event-data bytes; 80,000,000 units; same normalized/depth/token/node limits; physical SSE line 83,890,176 bytes; exclusive 30-second first complete and each later complete-event deadlines.

All conditions conjunctive. Breach fails once/no partial/retry/failover/topology switch. Delta frames before publication. Prove worst-case 100 maximum-identity/cursor descriptors fits L2; contradiction reopens L1/L2 instead of inventing a profile. No aggregate region or history cap.

## UI Affordance Precedent Brief

Preserve current dense Button disclosure, text, `+`/`-`, margins/resources, pointer/keyboard, automation, focus/anchor and one-open behavior. Use OpenCode Desktop flat keyed timeline and Avalonia virtualizing ItemsRepeater/StackLayout precedent. Runtime owns I/O; Controls visible demand/rows; host shell stays host-owned. Reject new glyph/icon/toolbar/card/scroller/list/partial-region UI. Later theme/focus/narrow-width/automation/realization/drain/Windows visual proof: not run.

## Deterministic Proof Matrix

Retain EC-01–EC-42 and add:

| ID | Required class |
| --- | --- |
| `EC-43` | `.1` part update/removal enrichment via owning-message preimage, missing/mismatch rollback |
| `EC-44` | child old→new parent fanout under both custom topologies, exact one delivery/route retirement |
| `EC-45` | cold attach/reconnect `/children`, exact taskOrigin binding, child-turn hydration, conflict/missing route failure |
| `EC-46` | exhaustive Runtime-selected event manifest including idle/diff/todo and no omitted family |
| `EC-47` | every structural identity class at 1/4,096/4,097 through production/HTTP/ingress/replay/import/persistence with rollback |
| `EC-48` | typed L2 `/children`/diff/aggregate operations below/at/above/deadline and no path heuristic |

Coverage-manifest tests reject unclassified event/identity/operation tuples. Gate commit/projection/acceptance/reducer/query/message/part/session/children/response/install/Controls. No sleeps/idle/poll/retry/provider prose as ordering proof.

Exact selected-sidecar test mode gates internal/official/custom projection, preimage enrichment, parent fanout, child discovery/GET, catalog/body reads, Runtime journal, and Controls projection. Absent outside test mode.

## Complete Deletion and Preservation

Delete old transcript window/manifest/staging/maintenance/status/limits/services/routes/generated APIs; full-tail reconciliation; Core window/range/revision DTOs; Runtime windowing/merge/materialization/pending/idle/stale/range/turn/source-generation/double install; Controls static archive/range/retry/budgets/nested lists/top-pinning/ancestry policy; archive-named drain alias; rejected idle candidate.

Delete dedicated compaction incident recorder/files/routes/hooks/header/Core config/Runtime+Controls records/Zellij config/LiveSmoke polling/tests/current docs/generated route. Preserve independent generic diagnostics and historical plans.

Preserve official default full V1 and sync `.1` through adapters; generic transport/SSE safety, child-task limits, observer coalescing, action routes, generic diagnostics. Update custom endpoints/generated schemas, adapters, manifests, active/child contracts/fakes, classifier docs, current-state/control/transcript/smoke/test/provenance docs and Zellij generalized drain caller.

## Dependency-Safe Implementation Sequence

1. Add failing event/identity manifests, EC tests, projection/preimage/parent/child/profile gates and classifier fixtures.
2. Replace schema/indexes; implement reconciler/import/classifier/read transactions/catalog/neighborhood.
3. Implement protocol envelope, internal `.2`, official egress/ingress adapters including owning-message preimages.
4. Add fixed custom endpoints, exhaustive projection, parent fanout, limits/filtering/delta framing.
5. Introduce clean Core descriptor/demand/semantic/active-child/drain/snapshot contracts and update controlled callers.
6. Implement universal coordinator, active/child/session/message/diff/children/aggregate GETs, neighborhoods, demands, cutoff, turns, snapshots, both custom topologies.
7. Implement flat virtualized Controls and generalized drain; update Zellij.
8. Delete every old/incident surface.
9. Run focused upstream/.NET, build, fast suite, matching slow sidecar/render/scroll risks, exact current-RID cases, generated/stale/docs checks, operator Windows proof.
10. Create clean upstream and parent local commits; no publish/integrate without authorization.

Validation status: **not run — planning only**.

## Coverage and Saturation Register

| Obligation | V4 result | V5 repair | Verification |
| --- | --- | --- | --- |
| internal/official projections | `P1-V4-01` | family-specific adapters/preimages | targeted pending |
| selected event closure | `P1-V4-01` | fixed idle/diff/todo table + manifest | targeted pending |
| managed child routing | `P1-V4-01` | previous/current parent fanout, `/children`, taskOrigin | targeted pending |
| structural IDs | `P1-V4-02` | exhaustive event/task/child/control identity manifest | targeted pending |
| typed profiles | V4 mostly verified | `/children`/diff/aggregate L2 added | targeted adjacency |
| prior index/classifier/catalog/coordinator/UI/deletion | comprehensive V3 baseline | unchanged | carry forward after applicability check |
| implementation/runtime/manual | later proof | routes explicit | not applicable to planning verification |

## Expansion Options

Progressive partial regions, faster body batching/streaming, simultaneous expanded descriptors, legacy migration, V2 body architecture, durable disconnect replay, empty successful summaries, and alternate child-route persistence remain excluded absent explicit promotion evidence. None blocks Candidate B.

## Done and Manual Ledger

- [x] Preserve V0–V4.
- [x] Complete targeted V4 review.
- [x] Consolidate `P1-V4-01` and `P1-V4-02` into V5.
- [x] Freeze V5 in a new file.
- [ ] Run targeted verification of both roots and adjacency.
- [ ] Declare planning saturation if clean; otherwise create/verify a new version.
- [ ] Implement only after a later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V5 targeted verification | pending | blocks saturation | none |
| build/runtime/exact-sidecar | not run | no correctness claim | later implementation |
| Avalonia/Windows | not run/operator-owned | visible acceptance unproved | no WSL substitute |
| existing idle candidate | rejected evidence | must not be staged/extended | later delete/replace |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / TARGETED(P1-V4-01, P1-V4-02 plus material adjacency)` against this exact V5 file. If clean, reconcile the unchanged comprehensive V3 baseline and declare planning-saturated without another version. If a changed mechanism remains incomplete, create a new immutable version and verify it. Do not implement.
