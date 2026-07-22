# Clean Candidate B Transcript History Plan — V6

Date: 2026-07-21

Phase: **Frozen Plan V6 — targeted verification barrier**

Confidence: discovery-complete; V1–V3 comprehensively reviewed; V4–V5 targeted reviews completed; all sixteen admitted planning findings are consolidated; not yet independently verified, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- Ordinary V1 message/part storage and transactional page/get remain the sole transcript-body authority.
- One metadata-only gapless compact-region index owns boundaries/counts/summaries and supports bounded catalog-neighborhood replacement.
- Internal full `.2`, explicit official V1/`.1` adapters, and fixed compact OpenCodeAvalonia endpoints remain separate contracts.
- Every compact active/child operation and authoritative body/session/children/diff/aggregate result enters one Runtime ticket/journal/tombstone/completion coordinator.
- Managed-child authority is the complete current task-origin tuple plus a binding generation; any tuple change, including same-parent reuse, retires the old route/activity/interactions before new publication.
- Event-family and structural-identity manifests enumerate semantic field paths, including untyped metadata and plain-string operator-routing IDs; omission fails source-policy tests.
- Runtime owns normal/descriptor demand, catalog/revert/child/snapshot/lifecycle state; Controls own one flat virtualized presentation and generalized drain.
- Exact L1–L5 limits apply by typed operation; no retry/poll/fallback/whole-body event/compatibility path.
- Delete every old transcript and dedicated incident-diagnostic surface while preserving official event/sync and independent generic diagnostics.

## Blockers

- **None for targeted V6 verification.**
- Implementation remains blocked until `P1-V5-01` and `P1-V5-02` receive clean independent verification.
- Executable/generated/exact-sidecar/Avalonia/Windows evidence remains later proof.

Human decisions: none.

## Version and Finding Lineage

| Version | Findings admitted |
| --- | --- |
| V0 | initial direction |
| V1 | `P1-CB-01`–`P1-CB-07` |
| V2 | `P1-CB-08`–`P1-CB-10` |
| V3 | `P1-V3-01`, `P1-V3-02` |
| V4 | `P1-V4-01`, `P1-V4-02` |
| V5 | `P1-V5-01`, `P1-V5-02` |
| V6 | this consolidated candidate |

All previous version files remain immutable. V5 review task: `session-id-0093`.

## V5 Finding Dispositions

| Finding | Disposition | V6 repair |
| --- | --- | --- |
| `P1-V5-01` incomplete exact child binding/same-parent replacement | accepted; direct repair | complete authority tuple, current-mode/uniqueness rules, child binding generation, atomic retirement before replacement hydration/publication |
| `P1-V5-02` nested/untyped routing IDs omitted | accepted; direct repair | explicit semantic field-path manifest for taskOrigin, parent task metadata, permission/question tool routing, all-boundary enforcement |

All earlier findings retain their V5 repairs. No finding authorizes a new architecture.

## Goal, Scope, and Assumptions

After a later explicit implementation request, implement clean Candidate B: ordinary bodies only; transactional metadata index; exact classifier; bounded mutation targeting; compact operations plus authoritative typed reads; complete active/child/revert/demand/snapshot convergence; one virtualized UI; full failed-code deletion; exhaustive deterministic proof.

Included: selected custom current-RID sidecar, EventV2/internal/official/custom projection, workspace history/replay/warp, active/managed-child routes, catalog/neighborhood/page/get/import, Core/Runtime/Controls, generated/sample/tool/docs/tests/handoff.

Excluded: implementation now, durable disconnect replay, V2 body architecture, official/ambient sidecars, multi-RID first-RC, multi-writer/owner, legacy migration, new visible chrome/icons, LLM-judged tests.

Assumptions: one EventV2/import SQLite writer; one Runtime owner/session; one compact topology active; V1 cursor opaque; official current event/sync preserved; logical/part revert, noReply, managed child reuse/routing, fork/import/delete/update/snapshots supported; preview repo-owned APIs break cleanly.

No executable proof exists.

## Closed Acceptance IDs

- `CB-ARCH-01`: ordinary messages/parts are sole bodies.
- `CB-IDX-01/02/03`: scan-free restart, local mutation work, all-writer transactionality.
- `CB-CLASS-01`: gapless physical partitions and exact replay/continuation/Working/final classifier.
- `CB-PAGE-01/02`: exact generated-cursor region and one-cut body response.
- `CB-CAT-01`: bounded authoritative neighborhood per mutation.
- `CB-EVT-01`: official/internal/custom contract correctness and compact topology equivalence.
- `CB-HIST-01`: uncapped normal/current-tail demand through exhaustion.
- `CB-SYNC-01/02`: no lost/duplicate/resurrected/stale facts; valid nonresident ops never fault/invent bodies.
- `CB-REV-01`: exact revert/unrevert/cleanup.
- `CB-CHILD-01`: cold/live/reused/reparented child binding/activity/interaction authority and retirement.
- `CB-CMP-01`: manual/auto/replay/continuation/repeated compaction and live tail.
- `CB-UI-01/02`: exact semantic rows/actions on one virtualized timeline.
- `CB-LIFE-01`: every active/child/read/demand/render owner drains; retired results cannot publish.
- `CB-SNAP-01`: body-free one-baseline snapshots.
- `CB-DIAG-01/NEG-01`: dedicated incident and old transcript machinery removed; current/generic contracts retained.
- `CB-LIMIT-01`: exhaustive structural IDs/cursors/operations/events/deadlines have exact bounds.
- `CB-PROOF-01`: complete semantic matrix and exact selected-sidecar proof.

## Current Architecture Plan

### 1. Region storage and classifier

Persist one `compaction_region` row keyed `(session_id,marker_id)` with marker ID/time, start ID/time, physical row count, semantic body count, summary ID, and 512-unit preview. Index primary, marker order, and start order. Query-plan tests reject scans/global sorts.

Project transactionally after synchronized message/part writes/removals using preimages; replay uses same projectors; import validates/inserts/derives/commits atomically; logical revert filters only; cleanup mutates rows.

Partitions are first-row→marker1 and successor(previous valid marker)→next marker. Replay/continuation users carry first ignored envelope with owner marker and replay source. Shared classifier preserves ordinary/canonical replay/assistant/Working/final/zero-part rows; suppresses marker/summary/continuation/duplicate replay; aliases replay children; rejects contradictions. Physical/semantic counts and predecessor-once validate before atomic publication. Invalidation inherits earliest start to nearest successor; no successor becomes normal tail.

No body/part/ordinal/predecessor/cursor/revision/tail-start/replay-list/aggregate-size/staging/lease/rebuild state is persisted.

### 2. Catalog target and APIs

Internal `.2` message/part update/removal includes required `(messageID,timeCreated)` target. Producers capture pre-delete key; projector validates preimage; body/catalog/event commit together.

Main catalog pages 100 descriptors/no total cap. Descriptor returns marker/start IDs+times, opaque generated end cursor, physical/semantic counts, summary ID/time/preview.

Neighborhood accepts anchor ID/time and returns anchor, pivot, edge flags, invalidation IDs, chronological predecessor/pivot/successor (0–3). Runtime invalidates known span, tickets indexed query, rejects superseded result, replaces authoritative span, applies visibility, journals install. Failure affects only span; no repage/retry/repair/decode.

### 3. Event projection contracts

- Internal EventV2/EventTable `.2`: full facts + target.
- Official default `/event` and `/global/event`: exact current V1 full shapes.
- Official synchronized egress: exact current `.1`.
- Official workspace live/history/replay/warp ingress `.1→.2`: family-specific transactional enrichment; message update uses info time, part update looks up owner message, removals use preimage, missing/mismatch rejects.
- Fixed custom compact endpoints:
  - `/global/event/opencode-avalonia`
  - `/event/opencode-avalonia?sessionID=...`
- Custom streams never serialize sync or whole message/part bodies; no negotiation/fallback/topology switch.

Selected-event manifest is fixed:

| Family | Disposition |
| --- | --- |
| message/part updated | IDs+target; exact message GET |
| message/part removed | IDs+target; tombstone/neighborhood |
| part delta | ordered L5 fragments |
| session create/update | session + previous/current parent; exact session GET |
| session delete | transition IDs; route/lifecycle tombstone |
| compacted | catalog notification |
| status | bounded normalized payload |
| idle | identity; authoritative idle without transcript refresh |
| diff | identity; typed L2 diff GET |
| todo | current bounded payload under L5 |
| permission/question | current event edge + current typed L2 aggregate operator under generation |
| error | bounded normalized/redacted metadata |
| server/control | current lifecycle metadata |
| managed child transcript/lifecycle | child IDs+target/previous-current parent; exact child GET |
| sync | never custom-serialized |
| old reconciled/incident | deleted |

Source-policy test mechanically compares manifest with selected Runtime types.

### 4. Managed child binding authority

#### Complete task-origin tuple

The sole authoritative child binding key is:

```text
(
  parentSessionId,
  sourceMessageId,
  toolCallId,
  childSessionId,
  childTurnMessageId,
  executionMode
)
```

where executionMode preserves the current foreground/background authority fact. Required checks before parent activity or routed permission/question publication:

1. `taskOrigin.childSessionId` equals the enumerated/current child session ID;
2. parentSessionId equals the active parent route;
3. sourceMessageId identifies the current parent task message;
4. toolCallId identifies that message’s current Task tool call;
5. childTurnMessageId identifies the exact current child turn when required by the current contract;
6. executionMode/foreground state permits the current parent activity interaction;
7. exactly one current authoritative origin exists for the parent/source/tool/child-turn binding; conflicting/duplicate origins make only that child route unavailable.

#### Binding generation and replacement

Runtime assigns `ChildBindingGeneration` to the complete tuple. Any tuple-field change—including same parent and same child reused with new source message/tool call/child turn/mode—must, under the coordinator lane:

1. advance generation;
2. retire prior child session/message/page/aggregate tickets;
3. remove prior parent activity and routed permission/question ownership;
4. reject all late old-generation GET/events;
5. validate/hydrate the new child turn;
6. publish new activity only after complete authority validation.

Reparent transition carries previous/current parent and fans out exactly once to both affected custom parent routes. Per-session custom endpoint includes child events whose current or previous parent matches subscription. Global custom route uses same transition operation.

#### Cold attach/reconnect

Parent baseline uses typed-L2 `/session/{parent}/children`, exact child session GET, full tuple validation, and child-turn exact message/page GET before activity. Conflict/missing/duplicate/background-ineligible binding leaves only that child unavailable; never infer by title/order.

Retire on same-parent origin replacement, reparent, route retraction, child deletion, parent reset/switch, attachment loss, snapshot import, shutdown/disposal, or newer tombstone.

### 5. Exhaustive structural identity manifest

Every semantic field path below is 1–4,096 decoded UTF-16 units plus required prefix/schema:

- EventV2: `event.id`, aggregate/session ID;
- session/message/part IDs;
- catalog: marker, summary, start, anchor, pivot, invalidation IDs;
- session transition: `previousParentSessionId`, `parentSessionId`;
- protocol envelope: owner marker, replay source;
- `session.metadata.taskOrigin.parentSessionId`;
- `session.metadata.taskOrigin.sourceMessageId`;
- `session.metadata.taskOrigin.toolCallId`;
- `session.metadata.taskOrigin.childSessionId`;
- `session.metadata.taskOrigin.childTurnMessageId`;
- current parent Task metadata/body fields that retain childSessionId or childTurnMessageId;
- permission event `tool.messageID` and `tool.callID`;
- question event `tool.messageID` and `tool.callID`;
- permission/question request IDs;
- compact envelope directory/project/workspace routing identity where treated as identity.

These explicit paths cover arbitrary `metadata: Record<String,Any>` and plain-string routing fields; branded-schema walking alone is insufficient. Provider/model labels, visible text, file contents, and unrelated display fields are not structural IDs.

Enforce the generated semantic manifest at local production, HTTP decode, official ingress, EventV2 decode/projection, custom projection, protocol envelope, session/task metadata construction, permission/question creation, import, replay/history, C# L2/L5 decode, and before persistence. Import/replay validates every reference in transaction and rolls back all effects on breach. Cross-language source-policy test fails any unclassified nested routing identity.

Canonical cursor remains base64url UTF-8 `{id,time}`, max 32,792 ASCII bytes/units, bounded ID, nonnegative safe-integer ms; reject malformed/duplicate/noncanonical/oversize before DB; Runtime opaque.

### 6. Typed authoritative reads and coordinator

Message page/get uses one SQLite read transaction. Typed L2 operations: message page/get, noReply, catalog, neighborhood, active/child session/message/page, `/children`, diff, retained permission/question aggregate reads. No path heuristic. Breach fails once/no partial/retry/fallback.

Compact notification body values use exact GET; removals tombstone; delta pre-fragments; session updates exact GET. Coordinator owns generations/ordinal, physical/semantic state, tombstones/completions/orphans/aliases, overlays, catalog, normal/region demand, complete child routes/binding generations/tickets, revert cutoff, snapshots, journal.

Every event/response/read registers a ticket, I/O outside lane, merges newer operations, validates, journals install visible to older tickets, then publishes. One custom topology active.

Baseline subscribes first and hydrates active session, children, catalog, current turn/marker seam. Normal history demand loads through opening prompt/exhaustion; descriptor demand validates complete region; cutoff applies everywhere; lifecycle drains active/child/read/demand/render state through generalized `DrainTranscriptPresentationAsync`.

### 7. Turns, Controls, snapshots

Runtime derives Working/final from complete semantic rows; leading seam waits for older demand; `/turns` deleted. Controls use one stable-key virtualizing ItemsRepeater/StackLayout for all scalable rows, preserving current compact/replay/Working/final/predecessor/copy-only/disclosure/focus/anchor/one-open behavior with no new chrome.

Body-free snapshot stores no cursor/body/demand/revision/expansion, validates session/workspace/creation, subscribes first, hydrates active/children/catalog/current history through coordinator, no old reader/migration.

## Limits and Deadlines

- L1 catalog: 100/page, continuation, no total cap; neighborhood 0–3 structural.
- L2 typed JSON: 83,886,080 UTF-8 bytes; 80,000,000 UTF-16 units; `wire+2×units<=201,326,592`; depth 64; 4,000,000 tokens; 1,500,000 nodes; exclusive 30s total deadline.
- L3 preview: 512 normalized units, above 509+`...`.
- L4 one expanded descriptor/control, no Runtime/global cap.
- L5 compact event: each identity 1–4,096; same bytes/units/normalized/depth/token/node bounds; physical line 83,890,176 bytes; exclusive 30s first and later complete-event deadlines.

All conjunctive; breach once/no partial/retry/failover. Delta frames before publication. Prove max catalog fits L2 or reopen reviewed L1/L2. No aggregate region/history cap.

## UI Affordance Brief

Preserve current compact Button/`+`/`-`/density/pointer/keyboard/automation/focus/anchor/one-open. Use flat keyed OpenCode Desktop and virtualizing Avalonia repeater precedent. Reject new icons/toolbars/cards/scrollers/lists/partial UI. Later visual/Avalonia/Windows status: not run.

## Deterministic Proof Matrix

Retain EC-01–EC-48 and add:

| ID | Class |
| --- | --- |
| `EC-49` | complete child-origin tuple: mismatch/background/conflict/duplicate and same-parent A→B generation replacement with reverse GET completion |
| `EC-50` | every explicit nested task/parent/permission/question field path at 1/4,096/4,097 through production/HTTP/replay/import/persistence/C# decode and rollback |

Coverage manifests reject unclassified events/identities/operations. Gate commit/projection/acceptance/reducer/query/session/children/message/part/response/install/Controls. No sleeps/idle/poll/retry/prose proof.

Exact selected-sidecar gates cover origin replacement, old/new parent fanout, child discovery/task binding, nested identity breaches, catalog/body/coordinator/UI. Test mode only.

## Complete Deletion and Preservation

Delete all old transcript window/manifest/staging/maintenance/status/limit/services/routes/generated APIs, full-tail reconciliation, Core window/range/revision, Runtime windowing/merge/materialization/pending/idle/stale/range/turn/source-generation/double install, Controls static archive/range/retry/budgets/nested lists/top-pinning/ancestry action, archive-named drain alias, rejected idle candidate.

Delete dedicated compaction incident recorder/files/routes/hooks/config/Runtime+Controls records/Zellij config/LiveSmoke polling/tests/docs/generated route. Preserve independent generic diagnostics and historical plans.

Preserve official default V1/full and `.1` via adapters; generic transport/SSE safety, child-task limits, observer coalescing, action routes, generic diagnostics. Update custom schemas/adapters/manifests/task docs/current-state/control/transcript/smoke/test/provenance docs and Zellij drain caller.

## Implementation and Validation Sequence

1. Add failing event/identity/origin manifests, EC tests, gates, classifier fixtures.
2. Implement schema/indexes/reconciler/import/classifier/read transactions/catalog/neighborhood.
3. Implement protocol envelope, internal `.2`, official adapters/preimages.
4. Add custom endpoints, manifest, parent fanout, limits/filtering/delta framing.
5. Add clean Core contracts and update controlled callers.
6. Implement coordinator, active/child/task-origin generations, exact reads, demands/cutoff/turns/snapshots/topologies.
7. Implement flat virtualized Controls and generalized drain; update Zellij.
8. Delete every old/incident surface.
9. Run focused upstream/.NET, build, fast, matching slow sidecar/render/scroll, exact current-RID, generated/stale/docs, operator Windows proof.
10. Create clean upstream/parent local commits; no push/integration without authorization.

Validation status: **not run — planning only**.

## Coverage and Saturation Register

| Obligation | V5 result | V6 repair | Verification |
| --- | --- | --- | --- |
| child exact binding/reuse | `P1-V5-01` | full tuple + binding generation + same-parent retirement | targeted pending |
| nested/untyped routing identities | `P1-V5-02` | explicit semantic field paths + cross-language manifest | targeted pending |
| event adapters/manifests/profiles | V5 otherwise coherent | unchanged | carry forward after applicability check |
| prior index/classifier/catalog/coordinator/UI/deletion | comprehensive V3 baseline | unchanged | carry forward |
| implementation/runtime/manual | later proof | routes explicit | not applicable to planning verification |

## Expansion Options

Progressive regions, faster body batching, simultaneous expansion, legacy migration, V2 bodies, durable disconnect replay, empty successful summaries, alternate child-route index remain excluded absent promotion evidence. None blocks Candidate B.

## Done and Manual Ledger

- [x] Preserve V0–V5.
- [x] Complete V5 targeted review.
- [x] Consolidate `P1-V5-01`/`02` into V6.
- [x] Freeze V6.
- [ ] Run targeted verification.
- [ ] Declare planning saturation if clean; otherwise create/verify next version.
- [ ] Implement only after later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V6 verification | pending | blocks saturation | none |
| executable/exact-sidecar | not run | no correctness claim | later implementation |
| Avalonia/Windows | not run/operator-owned | visible acceptance unproved | no WSL substitute |
| existing idle candidate | rejected evidence | must not be staged/extended | later delete/replace |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / TARGETED(P1-V5-01, P1-V5-02 plus material adjacency)` against this exact V6. If clean, reconcile the unchanged comprehensive baseline and declare planning-saturated. Do not implement.
