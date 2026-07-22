# Clean Candidate B Transcript History Plan — V10

Date: 2026-07-21; root-cause V10 review barrier frozen 2026-07-22

Phase: **Frozen Plan V10 — comprehensive review barrier**

Confidence: discovery-complete after formal root-cause re-planning; twenty-four admitted planning findings are consolidated; V10 materially changes provenance, import, custom typed reads, authority identity, and event-manifest cardinality, so prior comprehensive coverage is not carried across those mechanisms; not yet independently verified, not planning-saturated, not implementation-authorized, and not executably validated.

## Decisions for Review

- Ordinary V1 messages/parts remain the sole body authority. Candidate B adds source-owned birth/revision provenance only; provenance is never a second body store.
- Session, message, part, TaskOrigin, and child-turn authority rows persist EventV2-derived birth/revision stamps. Import uses the same persisted internal-event/projector path instead of inventing or bypassing provenance.
- Internal full `.2`, official V1/`.1`, and fixed OpenCodeAvalonia compact/typed contracts remain separate. Official external shapes remain unchanged; built-in Runtime never falls back from the fixed custom route to official/body-bearing events.
- Managed-child identity is source-incarnation-based: structural lookup `S`, exact parent candidate `C`, child-origin claim `O`, exact turn `T`, and Fresh-only lifecycle lineage `L`. Runtime generation is only a stale-work fence, never identity.
- `ParentAttachmentEpoch`, `ChildBindingGeneration`, and `EventConnectionEpoch` have separate owners and triggers. Failed reads/reconnects create unresolved gaps, not source retirement; successful tombstones or authoritative absence retire an incarnation.
- Execution mode derives only from canonical Task input, Task result metadata, and TaskOrigin fields. V9’s undefined “current activity mode” is deleted. Foreground→background promotion retains `L` but withdraws current foreground publication; reverse promotion is invalid.
- Fresh and Supplied receipts are keyed by exact `T`; only a Fresh receipt may carry matching `L` to finish an already-started lifecycle. Receipt-only presentation exposes no child reference.
- Runtime is the sole authority oracle. Core/Controls/Zellij receive opaque binding/turn/lifecycle tokens and never reconstruct authority from structural keys or presentation facts.
- The generated identity manifest is keyed by `(exact contract/event variant, field role)`, not semantic family. Every boundary cell has one literal path or reasoned `N/A`; no cell contains an `id|requestID` union.
- Permission asked/replied and question asked/replied/rejected are five independent variants. Permission official `tool.messageID` remains `Schema.String`; a stricter MessageID check is an independent parent-routing qualifier only.
- Global route qualifiers use a clean source contract: explicit EventV2 location owns directory/workspace as a pair; an aligned instance context may provide project; mixed-source location envelopes and same-session directory-mismatch bypasses are rejected for the selected compact path.
- One transactional compact-region index, one universal Runtime coordinator, one flat virtualized Controls timeline, exact L1–L5 limits, and complete old-path deletion remain Candidate B fundamentals.

## Blockers

- **None for comprehensive V10 plan review.**
- Implementation remains suspended until V10 receives a clean applicable review and the user later gives an explicit implementation prompt.
- Generated, executable, selected-sidecar, rendered Avalonia, and Windows-native proof remains implementation-phase work and cannot establish planning confidence now.

Human decisions: none.

## Finding Lineage and Formal Root-Cause Reset

V0 initial; V1 `P1-CB-01`–`07`; V2 `P1-CB-08`–`10`; V3 `P1-V3-01/02`; V4 `P1-V4-01/02`; V5 `P1-V5-01/02`; V6 `P1-V6-01/02`; V7 `P1-V7-01/02`; V8 `P1-V8-01/02`; V9 `P1-V9-01/02`; V10 this root-cause candidate. Every earlier plan file remains immutable.

Review/discovery sessions:

- V8 child oracle: `session-id-0090`;
- V8 identity oracle: `session-id-0089`;
- V9 targeted review: `session-id-0088`;
- authority root cause: `session-id-0087`;
- manifest root cause: `session-id-0086`.

### Failed-strategy history

| Mechanism | Reviewed attempts | Material failure |
| --- | --- | --- |
| managed-child authority | V7 tuple/fingerprint; V8 total evidence states; V9 separate planes/multiplicities/generation plus abstract lineage | value snapshots and abstract “candidate incarnation” cannot distinguish transient restoration from delete/recreate with identical values; Fresh-only `L` cannot key Supplied receipts; generation/parent/connection ownership remained conflated |
| identity manifest | V7 conceptual categories; V8 boundary columns; V9 literal templates | the primary key remained semantic-family-first, so asked `id` and terminal `requestID`, variant-specific tool fields, Permission/Question schema differences, and route-context provenance still collided |

These are two material failures against each root mechanism. Incremental field additions stop here.

### Root cause and materially different strategy

1. **Authority:** snapshots contain values but not source history. A successful deletion and recreation can reuse the same row ID/value, so no larger value hash can prove incarnation. V10 admits the minimum new state required by the current lifecycle contract: actual persisted EventV2 birth/revision provenance, consumed end-to-end. More snapshot fields, reconnect-as-replacement, or deletion of lifecycle/receipt behavior are inadequate.
2. **Manifest:** columns cannot make a row unambiguous when its key spans multiple event variants. V10 changes the key to exact variant+field and moves directory/project/workspace into an independently typed routing-qualifier grammar. No compatibility path is added.

### Finding dispositions

| Finding | Disposition | V10 mechanism-level repair |
| --- | --- | --- |
| `P1-V9-01` invocation/mode/receipt generations underdefined | accepted; `current-proof-gap`; formal root cause; minimum complexity | persisted source stamps; exact `C/O/T/L`; three owned epochs; real three-source mode oracle; T-keyed receipts; opaque Runtime tokens |
| `P1-V9-02` variant/location/schema manifest conflation | accepted; `current-proof-gap`; formal root cause; minimum complexity | variant-field grammar; 34 exact interaction rows; separately typed location qualifiers; official Permission schema preservation; strict C# variant decoders |

### Material-complexity admission

| Required element | Current authority/failure | Why simpler is inadequate | Ownership/state/lifetime/failure | Focused proof |
| --- | --- | --- | --- | --- |
| persisted row provenance | current exact lifecycle/receipt/stale-work behavior cannot distinguish recreate from restore | values, hashes, ID-only keys, and connection epochs cannot reconstruct deletion history | EventV2/projector owns birth/revision; stored with rows; replay/import transactional; absence/read failures explicit | insert/update/replay/remove/recreate/import/restart matrices |
| opaque authority identities/epochs | current Core/Controls/Zellij derive from coarse structural key | another public tuple duplicates oracle logic and still risks drift | Runtime owns C/O/T/L and epochs; consumers receive opaque tokens; reset/drain explicit | exact lifecycle/receipt/reconnect/teardown tests |
| variant-field manifest | current five variants have incompatible fields and schemas | more columns/templates preserve the wrong row key | generated contract inventory owns exact cells; N/A explicit; strict decode | exact cardinality, source/OpenAPI/C# agreement, five-variant sidecar proof |
| clean route qualifier contract | current bridge can mix event location with conflicting ambient project/workspace | preserving mixed precedence cannot prove isolation | bridge selects location pair, aligned project, then Runtime exact route | mismatch matrix and cross-directory selected-sidecar proof |

No optional architecture is retained merely because a finding occurred.

## Goal, Scope, Assumptions, and Acceptance

After a later explicit implementation request, implement clean Candidate B: ordinary V1 body authority; transactional provenance-aware metadata index and projectors; exact replay/continuation classifier; bounded catalog targeting; fixed compact notifications plus authoritative provenance-bearing typed reads; complete active/managed-child/revert/demand/snapshot convergence; one virtualized Controls timeline; complete superseded-code deletion; deterministic and live selected-sidecar proof.

Included: selected current-RID custom sidecar and upstream EventV2/projector/import work; internal `.2`, official V1/`.1`, custom compact/typed adapters; history/replay/warp; active/managed-child/interaction routes; catalog/neighborhood/page/get/import; Core/Runtime/Controls and controlled sample callers; generated SDK/OpenAPI/manifests; docs/tests/local handoff.

Excluded: implementation during max-confidence; migration of legacy persisted rows; durable exactly-once UI lifecycle across process replacement; durable disconnect event replay; V2 bodies; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; background managed-child publication; compatibility aliases; new UI chrome/icons; LLM-judged tests.

Supported/provisional envelope: preview clean break; one EventV2/import writer; one Runtime owner per session; one in-memory Controls delivery owner; one compact topology; selected version-locked custom sidecar; official contracts preserved; logical/part revert, noReply, child reuse/routing, fork/import/delete/update/snapshot supported; exact source facts trusted only after schema/provenance validation.

Acceptance:

1. ordinary V1 body storage is sole body authority; provenance is metadata only;
2. synchronized production, EventTable, projector, body/index/provenance persistence, replay, and import commit atomically;
3. restart/reconnect/exact replay preserve incarnation; successful removal/recreation produces a new incarnation;
4. gapless compact-region classifier/index/catalog semantics remain exact and local;
5. internal `.2`, official V1/`.1`, custom compact events, and custom provenance-bearing reads are mechanically separate;
6. one coordinator converges active/nonresident/revert/demand/snapshot/managed-child/interaction/lifecycle state without polling/retry/fallback;
7. managed-child structural, activity, Fresh lifecycle, operator, and receipt authority follows exact C/O/T/L, epochs, multiplicities, mode, and stale-work rules;
8. every event/contract variant field and route qualifier has one exact boundary row or N/A, generated agreement, and transactional rejection;
9. Controls remains flat/virtualized and receives opaque authority tokens; all superseded window/range/retry/alias/incident paths are deleted;
10. exact limits, deterministic proof, current selected-sidecar proof, docs, and local upstream+parent handoff are complete in the later write phase.

No executable proof exists.

## Candidate B End-to-End Architecture

### Body, provenance, EventV2, projector, replay, and import

Ordinary `SessionV1.Info`, messages, and parts remain body models. Authority-bearing rows add metadata-only source stamps:

```text
RowStamp = (
  birthEventID,             // EventV2 ID that first created this incarnation
  revisionEventID,          // latest distinct EventV2 ID applied to this incarnation
  revisionAggregateSeq      // latest synchronized aggregate sequence
)
```

Exact storage columns:

```text
SessionTable:
  birth_event_id, revision_event_id, revision_aggregate_seq,
  task_origin_birth_event_id?, task_origin_revision_event_id?,
  task_origin_revision_aggregate_seq?

MessageTable:
  birth_event_id, revision_event_id, revision_aggregate_seq

PartTable:
  birth_event_id, revision_event_id, revision_aggregate_seq
```

Child-turn user messages use `MessageTable` provenance. TaskOrigin stamps are independently nullable because TaskOrigin can appear, change, disappear, and reappear within a session incarnation.

Rules:

1. a first synchronized insertion stores the actual current EventV2 `event.id` as birth and `(event.id,aggregate seq)` as revision;
2. a distinct later update preserves birth and advances revision even when all body values are equal;
3. exact replay of the same event ID/type/data/sequence is a no-op;
4. a successful removal carries the removed preimage stamp in internal `.2` and compact tombstone data, then deletes the row;
5. recreating the same row ID receives a new actual birth EventV2 ID;
6. TaskOrigin absent→present or changed authority-bearing origin creates a new TaskOrigin birth; same origin in a distinct session update preserves birth and advances revision; removal then restoration creates a new birth;
7. persistence rejects missing/malformed event ID, nonmonotonic aggregate sequence, owner mismatch, or conflicting birth/revision atomically;
8. official V1 and synchronized `.1` remain unchanged; provenance exists only in internal `.2`, row storage, and fixed custom contracts.

Import no longer writes authority rows directly. In one transaction it validates imported V1 bodies, allocates and persists actual internal `.2` events and aggregate sequences for each new row, and runs the same provenance-aware projectors. An exact already-present row is a validated no-op; a conflicting row rejects the import. Generated event IDs are recorded in EventTable and row stamps—they are not synthetic unrecorded provenance. Rollback leaves no partial Session/Message/Part/Event/sequence/region state.

### Fixed custom provenance-bearing typed reads

Official read routes stay unchanged for external consumers. Built-in Runtime uses these fixed custom routes; they are primary protocol companions to compact notifications, not fallbacks:

```text
GET /session/{sessionID}/opencode-avalonia
GET /session/{sessionID}/children/opencode-avalonia
GET /session/{sessionID}/message/opencode-avalonia?cursor=...
GET /session/{sessionID}/message/{messageID}/opencode-avalonia
```

Exact response forms:

```text
SessionAuthorityRead = {
  session: SessionV1.Info,
  provenance: {
    session: RowStamp,
    taskOrigin: RowStamp | null
  }
}

ChildrenAuthorityRead = {
  children: SessionAuthorityRead[]
}

MessageAuthorityRead = {
  message: SessionV1.WithParts,
  provenance: {
    message: RowStamp,
    parts: { partID: PartID, stamp: RowStamp }[]
  }
}

MessageAuthorityPage = {
  messages: MessageAuthorityRead[],
  cursor: opaque cursor | null
}
```

One SQLite read transaction produces each response cut. Every body identity must agree with its provenance owner. Part stamps are unique by `partID`; missing/duplicate/extra stamps reject the whole response. A successful not-found response is authoritative absence; transport failure, cancellation, timeout, disconnect, or malformed response is unresolved and never proof of deletion.

### Compact event provenance

Every custom event envelope `id` is the EventV2 revision event ID. Synchronized update properties include the changed row’s exact `rowStamp`; removal properties include `removedStamp`; `rowStamp.revisionEventID` or `removedStamp.revisionEventID` equals envelope `id`. Part events also carry owner message `catalogTarget`; session events carry session and optional TaskOrigin stamps. A read response may match the ticket revision or contain a later revision of the same birth; the coordinator journals the later operation. A different birth is replacement and retires the old incarnation first. A stale/lower sequence or owner mismatch rejects the response.

### Region index, classifier, and catalog

`compaction_region` remains a metadata-only row keyed session+marker with marker/start ordered keys, physical/semantic counts, summary ID, and 512-unit preview under primary, marker-order, and start-order indexes. The provenance-aware synchronized projector updates body, row stamps, region index, and internal `.2` event in one transaction. Replay uses the same projector; no startup scan/rebuild, lease, body, ordinal, cursor, or revision replica exists in the index.

Gapless marker partitions and first ignored replay/continuation owner/source envelope feed one TS/C# classifier. Preserve ordinary/canonical replay/assistants/Working/final/zero-part rows; suppress raw protocol and duplicate replay; alias replay children; reject contradiction; validate physical/semantic counts and predecessor once. Invalidation transfers the earliest start to a successor or current tail.

Message/part internal `.2` mutations carry exact owner-message `catalogTarget(messageID,timeCreated)`, captured from preimage for removals. Catalog pages contain 100 descriptors and no total cap. Descriptor and zero-to-three-item neighborhood return exact IDs/times/counts/summary/preview and opaque cursor. Runtime tickets and replaces only the authoritative span; no repage, repair, retry, or cursor decode.

### Contract projection and universal coordinator

- Internal EventV2/EventTable `.2`: full facts, target/preimage, and provenance transaction context.
- Official default event/global: exact current V1 full shape.
- Official synchronized egress: exact current `.1`; outer and nested sync event IDs both exist and equal EventV2 ID.
- Official `.1` live/history/replay/warp ingress: family-specific transactional enrichment to `.2`; missing preimage/target/provenance rejects.
- Fixed `/global/event/opencode-avalonia` and `/event/opencode-avalonia?sessionID=...`: compact only; no sync, negotiation, polling, fallback, or bodies.

One Runtime coordinator owns event/read tickets, journal, tombstones, completions, source stamps, aliases, catalog, normal/region demand, cutoff/revert, managed children, interactions, receipts, snapshots, lifecycle, and drain. Baseline subscribes first, then hydrates custom session/children/message/catalog reads. Every completion validates ticket, owner, stamp, epoch, visibility, and operation ordering before atomic publication.

### Turns, Controls, and snapshot

Runtime derives Working/final from semantic rows. Controls uses one stable-key virtualizing `ItemsRepeater`/`StackLayout` timeline and preserves current compact/replay/Working/final/predecessor/copy-only/focus/anchor/one-open behavior. Authority and lifecycle arrive as opaque Runtime facts; presentation normalization is one-way. Body-free snapshot stores no body/cursor/demand/revision/provenance replica, validates attachment identity, subscribes first, and rehydrates one baseline. Snapshot attachment advances `ParentAttachmentEpoch`.

## Source-Incarnation Managed-Child Authority

### Canonical producer grammar

| Fact | Exact path/type |
| --- | --- |
| parent Task candidate | `message.info.id`, message stamp; `part.id`, part stamp; `part.callID`; strict `state.status` = `pending|running|completed|error` |
| parent input | `part.state.input.subagent_type`; optional `task_id`; optional boolean `background` |
| parent metadata | `part.state.metadata.parentSessionId`, `.sessionId`, `.childTurnMessageId`, optional boolean `.background` |
| child session/origin | `session.id`, session stamp, `session.parentID`; `session.metadata.taskOrigin` and independent stamp |
| TaskOrigin fields | `.parentSessionId`, `.sourceMessageId`, `.toolCallId`, `.childSessionId`, `.childTurnMessageId`, `.agent`, optional boolean `.background` |
| exact child turn | child user `message.info.id` plus message stamp; assistants owned only when `message.info.parentID` equals that turn ID |

Canonical Task/TaskOrigin fields compare ordinally and use exact case. Fresh is canonical `task_id` absent or exact `""`; whitespace-only/non-session nonempty/wrong type/over-bound is malformed. Unsupported top-level inputs/metadata, casing variants, `subagentType`, parent input `agent`, metadata `childSessionId`, TaskOrigin `subagentType`, session aliases, status aliases/defaults, and synthesized `general` never create authority.

### Exact identities

```text
S = (
  parentSessionID,
  sourceMessageID,
  callID
)                                      // structural/display lookup only

C = (
  parentSessionBirthEventID,
  parentSessionID,
  parentMessageBirthEventID,
  sourceMessageID,
  parentPartBirthEventID,
  partID,
  callID
)                                      // exact parent Task candidate

O = (
  childSessionBirthEventID,
  childSessionID,
  taskOriginBirthEventID
)                                      // exact child-origin claim

T = (
  C,
  O,
  effectiveMode,
  childTurnMessageID,
  childUserMessageBirthEventID
)                                      // exact-turn activity and every receipt

L = (
  C,
  O,
  Fresh,
  childTurnMessageID
)                                      // Fresh TaskStarted/TaskFinished only
```

`S` never owns authority or delivery uniqueness. `C` changes when parent session/message/part birth changes, including same ID/value recreation. `O` changes when child session or TaskOrigin birth changes. A new child-user birth changes `T` and invalidates exact-turn activity/receipt but does not alone duplicate an already-started Fresh `L`. Runtime serializes C/O/T/L into opaque nonforgeable repo-owned tokens for controlled consumers; consumers compare tokens only.

### Evidence, provenance, multiplicities, and publication planes

Every canonical source is `Unknown|Absent|Valid(exact value+stamp)|Malformed|Ambiguous|UnsupportedAlias`. Unknown means required read unresolved; loaded absence is distinct. Duplicate canonical properties/case variants or competing sources are ambiguous even when values match.

Four independent multiplicities store outcome, count, and stamped candidate tokens:

1. parent Task parts per `S` (`C` candidates);
2. child rows per child SessionID (session births);
3. TaskOrigin claims per `S` (`O` candidates);
4. active reverse claims per child SessionID (`C/O` candidates).

Every relevant plane requires exactly one candidate; equivalent duplicates remain ambiguous. Planes remain separate:

```text
StructuralAuthority = Pending | Current | Unavailable
NavigationAuthority = Allowed | Denied
InvocationAuthority = Pending | Authorized | Unauthorized
TaskEventAuthority   = FreshAuthorized | None
OperatorAuthority    = FreshActiveUnique | None
ReceiptAuthority     = None | Acquiring | VerifiedReceiptOnly | Invalidated
```

Agent provenance accepts exact Parent+Origin match or one exact source when the other canonical source is loaded and absent; both absent, mismatch, malformed, ambiguous, or alias-only rejects. Supplied structural authority requires exact supplied child equality. Supplied activity/receipt additionally requires exact metadata/origin turn equality, one child user message with that ID/birth, and assistant parentID ownership.

### Effective mode oracle

Only three real producer fields participate:

```text
R = state.input.background
O = taskOrigin.background
M = state.metadata.background
```

Loaded absence is false. No “current activity mode” source exists.

| R | O | M | Effective result |
| --- | --- | --- | --- |
| unresolved | any | any | Pending |
| malformed/ambiguous | any | any | Invalid |
| R differs from O | any | any | Invalid |
| false | false | absent/false | Foreground |
| false | false | true | BackgroundPromotion |
| true | true | any valid value | Background |

Promotion retains C/O/L, changes T/effective authority, immediately withdraws navigation, activity, receipt acquisition, and operator ownership, and advances binding generation. If exact `L` already started, only that lineage’s later strict Completed/Error may finish. Same-incarnation background→foreground reversal is invalid and never republishes foreground authority.

### Epoch ownership

| Epoch | Owner | Advances on | Does not advance on | Effect |
| --- | --- | --- | --- | --- |
| `ParentAttachmentEpoch` | Runtime session attachment | reset/new conversation, explicit session switch/attach, snapshot/import attachment, parent-session birth replacement | stream reconnect, ordinary source revision | retires all old authority/receipts and opens new Controls delivery scope |
| `ChildBindingGeneration` | universal coordinator | total authority fingerprint/revision change, attachment epoch, connection fence, publication-plane transition | exact replay/no-op | cancels/tombstones stale Runtime work only; never identity |
| `EventConnectionEpoch` | event subscription | stream reconnect/replacement | body/provenance revision | fences callbacks/subscriptions; does not invalidate C/O/T/L or verified receipts |

V9’s undefined `ParentGeneration` is deleted. Receipt attachment validity uses `ParentAttachmentEpoch`; source validity uses C/O/T and exact revision fingerprints.

### Restoration, retirement, replacement, and gaps

| Observation | Classification and effect |
| --- | --- |
| exact replay same event/seq | no-op; same stamp, identity, generation, lifecycle |
| same row birth, distinct revision, same values | same incarnation; advance revision/fingerprint/generation; preserve L; reacquire/revalidate any affected receipt |
| transport/read failure, cancellation, timeout, disconnect | unresolved gap; withdraw live publication; keep immutable receipt and lifecycle ledger; no source retirement |
| reconnect baseline returns identical births | restoration of same C/O/T/L; no duplicate start |
| successful compact tombstone or successful authoritative absence | exact incarnation retired before any replacement publication |
| same ID/value recreated with new birth | replacement; new C/O/T and Fresh L as applicable |
| different `part.id` under same S while old current/unresolved | ambiguous; publish neither candidate |
| different `part.id` after exact old retirement | replacement candidate |
| child session or TaskOrigin new birth with same values | new O; retire old activity/operator/receipt before hydration |
| child user new birth under same C/O/turn ID | new T; retire activity/receipt; existing Fresh L ledger is not restarted |
| parent attachment/reset/switch/import/snapshot | new attachment epoch; clear old authority, receipts, and Controls delivery scope |

### Total fingerprint and ordered transition

`ChildAuthorityFingerprint` is a length-prefixed exact encoding of C/O/T/L availability; all canonical evidence states/values/stamps/revisions; strict status; input class/supplied relation; agent/mode/metadata/origin relations; all four stamped candidate sets; all six publication planes; receipt state/revision; and three epochs. Display-normalized strings never enter it.

Under the coordinator lane:

1. merge event/read into stamped source candidates without publishing;
2. derive exact C/O/T/L, relations, multiplicities, mode, and planes;
3. compare fingerprint and epochs; advance binding generation when required;
4. withdraw old live publication and retire/tombstone old tickets, page/session/aggregate reads, subscriptions, operator routes, interaction ownership, and acquisitions;
5. retain only still-valid immutable receipts and lifecycle ledger entries under the same attachment/T/L;
6. hydrate unresolved prerequisites for the new generation;
7. publish each plane only when its complete exact prerequisites resolve;
8. reject every completion whose generation, connection, attachment, owner, stamp, candidate token, or request generation is stale.

Reparent applies this transition once to the former parent and once to the current parent using one selected subscriber set. Same-parent authority replacement still retires before hydration.

### Publication, lifecycle, and receipt outcomes

| Exact state | Navigation/activity | Lifecycle | Operator | Receipt |
| --- | --- | --- | --- | --- |
| Fresh Foreground Running exact C/O | navigable, live activity | `TaskStarted(L)` once per attachment/L | only exact active reverse-unique Fresh | none |
| Fresh Foreground Completed | navigable while source current | `TaskFinished(L)` only if same ledger delivered start | none | verified `T`, optionally carries matching L |
| Fresh Foreground Error | navigable while source current | finish only matching started L | none | no successful aggregate receipt |
| Supplied Foreground exact T | navigable and turn-filtered activity | no Fresh events | none | verified T, never carries L |
| Background/Promotion | no current managed-child publication | no start; already-started Fresh L may later finish at strict terminal source | none | no new acquisition |
| Unknown/transient gap | no live publication | ledger retained, no new event | none | valid immutable receipt retained |
| tombstone/replacement | old lineage retired, late work rejected | new exact Fresh L may start only after replacement authority | none until new authority | old T receipt invalidated |
| VerifiedReceiptOnly | immutable summary, no child reference/navigation/subscription | may finish only matching prior Fresh L; never start | none | retained until attachment/source/T invalidation |

All receipts are keyed by `(ParentAttachmentEpoch,T)`. They retain frozen presentation, final summary, source/revision fingerprints, exact provenance, and private optional Fresh L; expose empty child session ID; own no live route/subscription/operator state. A new authority-bearing revision temporarily invalidates publication and requires exact reacquisition; a successful same-incarnation revalidation may publish a replacement receipt. Reconnect alone does not invalidate it.

### Runtime/Core/Controls/Zellij ownership

Runtime emits opaque `BindingToken`, `TurnToken`, `LifecycleToken`, `ParentAttachmentToken`, and explicit lifecycle phase. Core contracts expose these values without exposing sidecar endpoint/process internals. Controls delivery ledger keys `(ParentAttachmentToken,LifecycleToken)`; start is delivered once, finish only after that same ledger delivered start; reconnect does not clear it; reset/reattach does. Receipt projection keys `(ParentAttachmentToken,TurnToken)` and can carry lifecycle token only for Fresh finish. Zellij activation/session chips use opaque binding tokens, never `TaskKey.StableId`. Structural `S` remains display lookup only.

## Variant-Field Identity and Routing Manifest

### Universal lexical contract

Structural identities are exact JSON strings of 1–4,096 decoded UTF-16 code units, ordinally compared after owning-schema validation. No trim, case fold, normalization, control stripping, presentation truncation, or alias matching. Empty/all-whitespace required values, wrong type, null, malformed prefix, over-bound, duplicate canonical/case variant, or canonical+alias reject the affected controlled operation transactionally. Prefixes: Event `evt_`, Session `ses`, Message `msg`, Part `prt`, Permission `per`, Question `que`, Workspace `wrk`; project/call/agent/directory use owning schemas. `task_id` alone permits absent/exact empty as Fresh. Cursor remains opaque base64url `{id,time}`, at most 32,792 ASCII bytes/units.

Row stamps use EventID for birth/revision and a safe nonnegative aggregate sequence; `revisionEventID` equals the event that assigned `revisionAggregateSeq`. These provenance IDs receive their own manifest rows at internal `.2`, persistence, custom events/reads, and C#; official V1/.1 cells are `N/A — intentionally internal`.

### Manifest key and boundary cells

```text
(exactContractOrEventVariant,
 fieldRole,
 producerPath,
 internalEventV2Path,
 officialPath,
 globalPath,
 syncPath,
 eventTablePath,
 aggregateOrOperationPath,
 persistencePath,
 compactOrCustomReadPath,
 csharpPath,
 schemaAtEachBoundary,
 transform,
 equality,
 preservation,
 routingRole,
 unsupportedAliases)
```

Every path cell contains one literal path or one reasoned `N/A`. Semantic-family inheritance and union paths are prohibited. A separate keyed routing-qualifier table owns directory/project/workspace.

### Core synchronized path grammar

For synchronized session/message/part variant `v` and nested field `x`:

```text
P event.id + producer x
I EventV2.Payload.id + data.x
O id + properties.x
G payload.id + payload.properties.x
S payload.id + payload.syncEvent.id + payload.syncEvent.data.x
E EventTable.id + EventTable.data.x + EventTable.aggregate_id
A history/replay exact x and aggregate ID; exact official read body x;
  custom authority read body x plus provenance row
D owner body column/data plus RowStamp columns
K compact id + exact identity/rowStamp, then custom authority read
.NET exact typed event/read/provenance fact
```

Outer/nested sync IDs and EventTable ID equal EventV2 ID. Nested/outer session ownership and aggregate ID agree. Variant rows explicitly cover session ID/parent/previous-parent, message updated/removed ID/session/assistant parent, part updated/removed ID/session/message/call, catalog target, protocol owner/replay source, and source stamps. `part.id→partID` is a boundary name transform only and never substitutes for `callID`.

Canonical Task suffix rows remain exact: `state.input.task_id`, `state.input.subagent_type`, `state.input.background`, `state.metadata.parentSessionId`, `.sessionId`, `.childTurnMessageId`, `.background`, plus `part.id`/`callID` and row stamps. Canonical TaskOrigin suffix rows remain `.parentSessionId`, `.sourceMessageId`, `.toolCallId`, `.childSessionId`, `.childTurnMessageId`, `.agent`, `.background`, plus TaskOrigin stamp. Official/internal synchronized part/session paths expand literally; custom authority reads use `message.parts[]`/`session.metadata.taskOrigin` plus sibling `provenance` stamps.

Direct reached repairs remain required: manual Task plugin before/after hooks pass `part.callID`, not `part.id`; valid TaskOrigin `background:true` decodes as background; C# authority uses exact typed facts rather than `OpenCodeToolPresentationFacts`; `compaction_replay_source_message_id` never falls back to distinct `source_message_id`.

### Five exact interaction variants

Notation: event ID `e`, request ID `r`, session ID `s`, tool message `m`, tool call `c`. Permission/question have `S=E=persistence/import/replay=N/A — non-synchronized transient interaction`.

| Exact variant | P | I | O | G | A | K | .NET |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `permission.asked` | `event.id`; `info.id`; `info.sessionID`; `info.tool?.messageID`; `.callID` | `Payload.id`; `data.id`; `.sessionID`; `.tool?.messageID`; `.callID` | `id`; `properties.id`; `.sessionID`; `.tool?.messageID`; `.callID` | `payload.id`; `payload.properties.id`; `.sessionID`; `.tool?.messageID`; `.callID` | `GET /permission response[].id/sessionID/tool?.messageID/tool?.callID` | envelope `id`; compact `properties.id/sessionID/tool?`; one aggregate GET | `OpenCodePermissionAskedEventFacts` plus `OpenCodeApprovalRequest` |
| `permission.replied` | `event.id`; published `.sessionID`; `.requestID=existing.info.id` | `Payload.id`; `data.sessionID`; `.requestID` | `id`; `properties.sessionID`; `.requestID` | `payload.id`; `payload.properties.sessionID`; `.requestID` | `POST /permission/:requestID/reply`; subsequent GET lacks retired generation | envelope `id`; `properties.sessionID/requestID`; one GET | `OpenCodePermissionRepliedEventFacts`; decision `.RequestId` |
| `question.asked` | `event.id`; `info.id`; `info.sessionID`; `info.tool?.messageID`; `.callID` | `Payload.id`; `data.id`; `.sessionID`; `.tool?.messageID`; `.callID` | `id`; `properties.id`; `.sessionID`; `.tool?.messageID`; `.callID` | `payload.id`; `payload.properties.id`; `.sessionID`; `.tool?.messageID`; `.callID` | `GET /question response[].id/sessionID/tool?.messageID/tool?.callID` | envelope `id`; `properties.id/sessionID/tool?`; one GET | `OpenCodeQuestionAskedEventFacts` plus `OpenCodeQuestionRequest` |
| `question.replied` | `event.id`; published `.sessionID`; `.requestID=existing.info.id` | `Payload.id`; `data.sessionID`; `.requestID` | `id`; `properties.sessionID`; `.requestID` | `payload.id`; `payload.properties.sessionID`; `.requestID` | `POST /question/:requestID/reply`; subsequent GET absence | envelope `id`; `properties.sessionID/requestID`; one GET | `OpenCodeQuestionRepliedEventFacts`; response `.RequestId` |
| `question.rejected` | `event.id`; published `.sessionID`; `.requestID=existing.info.id` | `Payload.id`; `data.sessionID`; `.requestID` | `id`; `properties.sessionID`; `.requestID` | `payload.id`; `payload.properties.sessionID`; `.requestID` | `POST /question/:requestID/reject`; subsequent GET absence | envelope `id`; `properties.sessionID/requestID`; one GET | `OpenCodeQuestionRejectedEventFacts`; reject command ID |

Each semicolon-separated field is a separate `(variant,fieldRole)` row. Terminal variants have no tool field. Asked `id→C# RequestId` and retained asked `id→terminal requestID` are explicit transforms, not aliases.

Exact schemas:

| Variant | Schemas and preservation |
| --- | --- |
| permission asked | `e EventID`, `r PermissionID`, `s SessionID`, `m Schema.String`, `c Schema.String`; official/full global/aggregate preserve permission, patterns, metadata, always, optional tool; compact carries only edge identities/tool and GET owns body |
| permission replied | `e EventID`, `s SessionID`, `r PermissionID`, reply `once|always|reject`; terminal generation must match retained request; no tool |
| question asked | `e EventID`, `r QuestionID`, `s SessionID`, `m MessageID`, `c Schema.String`; official/full global/aggregate preserve questions/tool; compact identity edge plus GET |
| question replied | `e EventID`, `s SessionID`, `r QuestionID`, typed answers; no tool in terminal edge |
| question rejected | `e EventID`, `s SessionID`, `r QuestionID`; no tool/answers |

Permission official `tool.messageID` is preserved as exact `Schema.String`. The independent child-routing qualifier is `Absent|Valid(MessageID)|Invalid`; Invalid denies only parent-routed operator publication, never rewrites/drops the official event or direct child request. Question already validates MessageID. Child-local tool message/call IDs do not need to equal the parent Task source/call; they qualify the interaction inside an already exact child route.

Controlled aliases rejected by exact variant: asked `requestID`, terminal `id`, generic `requestID??id`, `requestId`, `permissionID`/`questionID`, `sessionId`, tool `messageId`/`callId`/`toolCallId`/`partID`, terminal tool fields, `permission.updated`, `question.dismissed`, nested `properties.request`, case variants, duplicates, and canonical+alias.

### Interaction manifest cardinality

| Variant | event/data rows | route qualifier rows | total |
| --- | ---: | ---: | ---: |
| permission asked (`e/r/s/m/c`) | 5 | 3 | 8 |
| permission replied (`e/s/r`) | 3 | 3 | 6 |
| question asked (`e/r/s/m/c`) | 5 | 3 | 8 |
| question replied (`e/s/r`) | 3 | 3 | 6 |
| question rejected (`e/s/r`) | 3 | 3 | 6 |
| **total** | **19** | **15** | **34 rows** |

Nine required boundary cells `P/I/O/G/S/E/A/K/.NET` materialize 306 explicit cells, including N/A. This is exact current contract enumeration, not a configurable cap. A separate five-row non-identity table classifies permission body fields/reply and question questions/answers.

### Global location and route qualifier grammar

Observed source types:

```text
L = EventV2.Payload.location : Location.Ref(directory, workspaceID?)
C = InstanceRef             : canonical directory + project.id
W = WorkspaceRef ?? WorkspaceContext.workspaceID
```

`Location.Ref` has no project. Current mixed precedence is rejected for Candidate B.

| Qualifier | Exact V10 producer | Absence/mismatch behavior | Custom/.NET path |
| --- | --- | --- | --- |
| directory | `L.directory` when L exists; else `C.directory` | required for global/custom projection; missing blocks only that projection; no malformed envelope | root `directory`; `OpenCodeGlobalEventDelivery.Directory` |
| workspace | when L exists, use `L.workspaceID`, including deliberate absence; otherwise W | L wins disagreement; never ambient-fill explicit L absence | root optional `workspace`; `.WorkspaceId` |
| project | `C.project.id` only when C exists and canonical `C.directory` equals selected directory | mismatch/absent C omits optional project; never pair unrelated context | root optional `project`; `.ProjectId` |

The external global shape remains required directory plus optional project/workspace. Directory is canonicalized once at producer boundary and captured; subscriber comparison is ordinal against its canonical directory. A directory mismatch drops the selected compact event for that subscriber. Session ID, including uppercase variants, never bypasses directory isolation. Official/global full event data remains unchanged apart from the direct sync outer-ID repair for synchronized siblings.

### Catalog, protocol, compact, and provenance rows

Exact Candidate B fields remain:

- internal `.2`/K `catalogTarget.messageID` and nonnegative integer `timeCreated`; official omitted; part targets owner message;
- descriptors `markerID`, `startMessageID`, `summaryMessageID`; neighborhood query `anchor_message_id`, response `anchor.messageID`, `pivot.markerID`, `invalidationMarkerIDs[]`;
- `part.metadata.compaction_owner_message_id` and distinct `compaction_replay_source_message_id` through synchronized body/read paths;
- custom `session.child.transition` with `childSessionID`, optional `previousParentSessionID`, optional `parentSessionID`;
- compact update/removal IDs plus rowStamp/removedStamp and catalog target; no Task/session/message/part bodies;
- custom authority-read `provenance.session`, `.taskOrigin`, `.message`, and `.parts[].partID/stamp` rows.

All proposed fields have exact casing. Camel-`Id`/snake/case aliases, marker aliases, part/call substitution, or replay-source fallback reject.

### Preserve/transform/omit/reject

| Transition | Rule |
| --- | --- |
| producer→internal `.2` | preserve exact values; allocate/validate source stamps; add only internal target/preimage/provenance |
| internal `.2`→official V1/.1 | preserve exact official fields/version; omit all internal additions/stamps |
| official `.1` ingress→internal `.2` | validate and transactionally derive target/preimage/stamps using actual persisted event context |
| internal `.2`→EventTable | synchronized variants only; persist exact event/data/aggregate/seq |
| EventTable→replay/projector | exact ID/type/data/seq; no-op exact replay; reject divergence |
| internal `.2`→custom compact | declared name transforms and stamps only; omit bodies |
| compact→Runtime | strict variant/route/stamp, ticket, then one custom authoritative read or tombstone reconciliation |
| aggregate/import→state | parse into temporary exact typed state; validate all rows; atomically apply or reject whole result/transaction |
| JSON→C# | case-sensitive variant-specific DTO; malformed-present never absent; no alias fallback |
| authority→presentation | one-way resolved copy; presentation never returns to identity/authority |

## Interaction Convergence and Fail-Closed Rules

1. Asked event edge registers one generation-scoped aggregate ticket; complete aggregate read is authoritative pending state.
2. Terminal variant validates exact `(sessionID,requestID,retained request generation)` before tombstoning; later aggregate absence confirms convergence.
3. Runtime parses an aggregate completely into temporary typed rows; one malformed/duplicate/alias row rejects the affected aggregate application with no partial request publication.
4. Parent-routed publication requires exact current managed-child operator authority plus independently valid interaction qualifier; qualifier failure affects only parent route, not direct child pending state.
5. Terminal events use retained asked-generation identity, never invented tool fields.
6. Network delivery is nondurable; the next successful subscribe-first authoritative aggregate baseline is designed recovery. Failed reads create unresolved state; there is no retry/poll/sync/EventTable repair/fallback.
7. Late old-generation edges, reads, replies, and UI actions are ignored.
8. Approval-history persistence consumes a verified decision only; it never becomes request/event authority. Questions remain transient.

## Adopted Decisions, Limits, and Alternate Paths

| ID | State | Choice | Ownership/contract | Breach/lifetime/reversibility/proof |
| --- | --- | --- | --- | --- |
| `D-V10-01` | planned | actual EventV2 birth/revision stamps on authority rows | upstream EventV2/projector/import; official shapes unchanged | malformed/conflicting provenance rolls back; survives restart/replay; preview clean-break; EC-70–72 |
| `D-V10-02` | planned | C/O/T/L source-incarnation oracle and opaque consumer tokens | Runtime sole oracle; current managed-child behavior | replacement retires before publication; no consumer re-derivation; EC-72/74/75 |
| `D-V10-03` | planned | separate attachment/binding/connection epochs; failed read is unresolved gap | Runtime/transport | no retirement on transport failure; next successful baseline is primary recovery; no retry path; EC-73 |
| `D-V10-04` | planned | three-source mode oracle and one-way background promotion | selected producer/current foreground-only product | promotion withdraws surfaces; reverse invalid; L retained; EC-73/74 |
| `D-V10-05` | planned | receipts key exact T; optional L only for Fresh finish | Runtime/Controls current supplied+Fresh behavior | no child ref/live route; source/attachment replacement invalidates; EC-74 |
| `D-V10-06` | planned | `(exact variant,field role)` manifest and exact 34/306 interaction inventory | generated contract policy | unclassified/stale/union/N/A error fails deterministic generation; EC-76 |
| `D-V10-07` | planned | preserve Permission message string; MessageID only routing qualifier | official Permission contract independently locked | invalid qualifier denies parent route only; direct/official state preserved; EC-78 |
| `D-V10-08` | planned | explicit location pair wins; aligned context supplies project; no directory bypass | bridge/custom route; external root shape preserved | missing directory omits projection; mismatch omits project/drops subscriber delivery; EC-77 |
| `D-V10-09` | planned | fixed custom authority-read wrappers return V1 body plus source stamps in one cut | controlled selected-sidecar protocol | complete response or reject; official routes never fallback; EC-70/79 |
| `D-V10-10` | planned | structural identities 1–4,096 UTF-16 units, exact ordinal | controlled ingress; owning external schemas preserved | 1/4,096 accept, 4,097 reject, no truncation/partial commit; EC-62/76 |
| `L1` | planned | catalog page 100, no total cap | sidecar/Runtime | page boundary only; demand continues to cursor end; no truncation |
| `L2` | planned | 83,886,080 bytes; 80,000,000 units; combined 201,326,592; depth64; 4m tokens; 1.5m nodes; exclusive30s | typed custom reads | conjunctive; whole response rejected once; no partial/retry/failover |
| `L3` | planned | preview 512 UTF-16 units | index/UI preview only | deterministic preview truncation; never identity/body authority |
| `L4` | planned | one expanded descriptor/control | Controls | new expansion replaces prior; no second scalable surface |
| `L5` | planned | compact event uses L2 profile plus line83,890,176, identity4,096, exclusive30s | custom stream | complete event before deadline or reject once; no partial/retry/failover |

Designed routes, not defect fallbacks:

- compact edge + fixed custom authority read is the primary built-in protocol;
- subscribe-first next successful baseline is recovery from nondurable disconnect; no automatic retry/poll path is introduced;
- official V1/.1 is a preserved external/coequal contract, never built-in fallback;
- receipt-only is immutable completion presentation, not route recovery;
- failed reads retain uncertainty rather than selecting stale data or treating failure as deletion.

V9 decisions on canonical Task/Origin fields, separate publication planes/multiplicities, background nonpublication, contract projection, child transition, and exact limits are retained and subsumed above. V9 abstract incarnation/generation and Fresh-only receipt key are rejected-and-remediated by D-V10-01–05. No reviewer candidate remains blocked.

## Deterministic and End-to-End Proof Matrix

Retain and update EC-01–EC-69 where compatible. Any old test encoding aliases, value-only incarnation, direct import writes, mixed location precedence, directory bypass, or generic interaction IDs is replaced rather than preserved.

| ID | Proof obligation |
| --- | --- |
| `EC-70` | session/message/part/TaskOrigin stamps at insert, same-value update, exact replay, removal, recreation, restart, custom read, compact tombstone, and malformed/nonmonotonic rollback |
| `EC-71` | import creates actual persisted internal events/stamps through projectors; exact existing no-op; conflicts and any nested failure roll back all body/Event/sequence/region/provenance state |
| `EC-72` | same S with restored identical births, same-birth revision, same-ID new birth, different part before/after retirement, child session/origin replacement, and candidate multiplicity transitions |
| `EC-73` | connection versus attachment epochs; failed read gap versus authoritative absence; reconnect restoration; reset/switch/snapshot/import; three-source mode table and invalid reverse promotion |
| `EC-74` | Fresh/Supplied T receipts; Fresh-only L start/finish; same-S replacement cannot finish old L; new child-turn birth retires T not prior L ledger; promotion and receipt revalidation |
| `EC-75` | Runtime opaque tokens consumed by Core/Controls/Zellij; reconnect keeps delivery ledger; reset clears; no StableId/presentation authority derivation |
| `EC-76` | generated exact variant-field manifest, all 34 interaction rows/306 cells once, N/A enforcement, no union path, no permission/question sync/EventTable/import/persistence row |
| `EC-77` | explicit/ambient location matrices, workspace deliberate absence, aligned/mismatched project, missing directory, cross-directory drop, no session-ID bypass, global wire shape unchanged |
| `EC-78` | five interaction variants, exact asked/terminal ID spellings, Permission non-msg preservation plus route denial, Question MessageID rejection, terminal no-tool, aggregate convergence, strict C# decoders |
| `EC-79` | compact IDs/stamps/body omission; one ticket+one custom read; same/newer revision merge; different birth replacement; stale/lower/mismatched response rejection; no official fallback/retry |
| `EC-80` | complete deletion and generated/source policy: plugin callID, sync outer ID, background decode, replay-source separation, alias/default removal, docs/callers no stale contract |

Broader proof remains mandatory: region/index restart/locality/query plan; classifier/replay/Working/final/zero-part; catalog/cursor/neighborhood/demand; revert/noReply/snapshot; permission/question direct and parent-routed UI; lifecycle/drain; flat virtualization/focus/anchor; every limit below/at/above/deadline; selected-current-RID live custom-sidecar Fresh/Supplied/background/reconnect/import/replay/interactions/location; generated OpenAPI/SDK; build/fast/slow risk suites; rendered Avalonia; operator-owned Windows-native proof. Source/fake-server tests are supplemental. No sleeps, timing guesses, retries, LLM judging, or WSL-to-Windows interop.

## Deletion, Preservation, Docs, and Implementation Handoff

Delete all old transcript window/index/lease/range/turn/retry/stale/static-owner/archive APIs/source/tests/generated/docs and dedicated compaction-incident diagnostics. Delete controlled permissive Task/TaskOrigin/session aliases, case-insensitive/trimmed authority, unknown-status defaults, background-true malformed handling, generic interaction `requestID??id`, plugin `part.id` call substitution, sync outer-ID omission, replay-source fallback, value-only child incarnation, Controls/Zellij structural-key lifecycle derivation, direct import provenance bypass, mixed route-context precedence, and same-session directory bypass for the selected compact path.

Preserve ordinary V1 bodies and exact official V1/.1 through adapters; full official Permission/Question schemas; generic unrelated diagnostics/safety/actions; current dense Button/`+`/`-` pointer/keyboard/automation/focus/anchor/one-open affordances; historical plans. No new visible chrome/icons or compatibility migration.

Update together: SQL/projector/import/EventV2 bridge and generated SDK/OpenAPI; Runtime/Core/Controls and DebugHost/Zellij controlled callers; authority/interaction manifests; architecture current state, task-activity, control/transcript/desktop-parity, sidecar compatibility/provenance/smoke/test-selection docs; exact selected upstream gitlink and artifact provenance. Legacy persisted DBs are discarded under preview clean-break posture rather than migrated.

Implementation sequence after later authorization:

1. add failing provenance, variant-manifest, C/O/T/L, epoch, route, and EC gates;
2. implement SQL provenance, EventV2 transaction context, projectors, replay, tombstones, and provenance-aware import;
3. implement region/index/classifier/catalog target/APIs against the provenance transaction;
4. implement internal `.2`, official adapters/sync ID repair, fixed compact streams, custom authority reads, and clean route qualifiers;
5. replace Core wire/authority contracts with strict typed variant facts and opaque tokens; update all controlled callers;
6. implement universal coordinator source reducer, C/O/T/L oracle, epochs, receipts, interactions, demand/revert/snapshot/drain;
7. retain flat virtualized Controls behavior and token-ledger lifecycle; update Zellij token use;
8. delete every superseded route/parser/alias/window/incident path;
9. regenerate and run focused/upstream/build/fast/slow/current-sidecar/docs/Avalonia/Windows proof as applicable;
10. create clean local upstream and parent handoff commits without publication unless later authorized.

Validation status: **not run — max-confidence planning only**.

## Coverage and Saturation Register

| Obligation | V9 state | V10 root-cause closure | Review state |
| --- | --- | --- | --- |
| source incarnation/restoration/replacement | `P1-V9-01` open | actual persisted row stamps and exact rules | comprehensive pending |
| C/O/T/L and receipt identity | `P1-V9-01` open | source-backed identities; T receipts; Fresh-only L | comprehensive pending |
| generation/mode/ParentGeneration | `P1-V9-01` open | three epochs; real mode oracle; ParentGeneration deleted | comprehensive pending |
| event variant manifest | `P1-V9-02` open | exact variant+field key and cardinality | comprehensive pending |
| Permission/Question schema/routing | `P1-V9-02` open | official schema preserved; qualifier separated | comprehensive pending |
| global location provenance/isolation | `P1-V9-02` open | explicit location pair/aligned project/no bypass | comprehensive pending |
| event/persistence/import/custom contracts | materially changed by provenance | complete producer→storage→read→Runtime map | comprehensive pending |
| region/classifier/catalog/coordinator/Controls/limits/deletion | prior baseline, adjacent to changed transaction/lifecycle | restated and proof routes updated | comprehensive pending because provenance invalidates carry-forward |
| executable/generated/live/manual evidence | not run | exact later routes EC-70–80 plus retained matrix | not applicable to planning review |

No planning-critical source evidence is blocked. Planning saturation requires one clean comprehensive review of this exact V10; targeted carry-forward is insufficient because source provenance, import, custom read contracts, ownership, and lifecycle identity changed materially.

## Expansion Options

- **Durable exactly-once lifecycle across Runtime/process replacement:** excluded under one in-memory owner. Promote only with an explicit persisted delivery contract.
- **Legacy provenance/data migration:** excluded under preview clean-break posture. Promote only with a locked persisted-data compatibility requirement.
- **Background managed-child publication:** excluded. Promote only with explicit navigation/activity/receipt/lifecycle/operator semantics.
- **Legacy alias compatibility:** excluded. Promote only for a named locked producer boundary.
- Multi-writer/owner, multi-RID, official/ambient sidecars, V2 bodies, durable disconnect replay, polling/retries, progressive regions, simultaneous expansion, empty successful summaries, and alternate child-route indexes remain excluded absent current authority. None blocks Candidate B.

## Done and Manual Blocker And Bypass Ledger

- [x] Preserve V0–V9 as immutable barriers.
- [x] Complete V9 targeted review and admit `P1-V9-01/02`.
- [x] Recognize second material failures and stop incremental repairs.
- [x] Complete two-lane formal root-cause discovery.
- [x] Refresh authority and manifest producer-to-consumer maps and sibling reach.
- [x] Consolidate one materially different root-cause candidate.
- [x] Freeze V10 for one comprehensive review barrier.
- [ ] Run comprehensive V10 review.
- [ ] If clean, declare planning saturation; if not, obey failed-strategy rules before any new barrier.
- [ ] Implement only after a later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V10 comprehensive review | pending | blocks planning saturation | none |
| generated/executable/current-sidecar proof | not run | no implementation/runtime claim | later write-capable validation |
| rendered Avalonia proof | not run | visible behavior unconfirmed | later implementation validation |
| Windows-native proof | operator-owned/not run | Windows claim unproved | no WSL substitute |
| pre-existing Runtime/test edits | deliberately untouched | not attributable to or stageable with this plan | preserve for owner |
| legacy persisted data | clean-break discard planned | no migration proof/obligation | migration only upon explicit promotion |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / COMPREHENSIVE` against this complete frozen V10. Cover the entire closed acceptance set, with particular scrutiny of provenance complexity admission, EventV2/projector/import/replay transactionality, fixed custom typed reads, C/O/T/L and epoch lifecycle, variant-field manifest cardinality, Permission/Question and route qualifiers, all current consumers, limits/alternate paths, deletion, and proof/handoff completeness. If the first applicable result is clean, reconcile every finding/decision and declare **planning-saturated**. Do not implement.
