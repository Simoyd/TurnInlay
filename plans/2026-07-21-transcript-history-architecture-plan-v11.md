# Clean Candidate B Transcript History Plan — V11

Date: 2026-07-21; consolidated V11 review barrier frozen 2026-07-22

Phase: **Frozen Plan V11 — comprehensive verification barrier**

Confidence: discovery-complete after formal root-cause re-planning and one comprehensive V10 challenge; all accepted V10 findings are consolidated by semantic mechanism; not yet independently verified, not planning-saturated, not implementation-authorized, and not executably validated.

## Decisions for Review

- Ordinary V1 session/message/part models remain the sole body authority. EventV2-derived birth/revision stamps are metadata-only source provenance.
- One outermost `EventV2.MaterializeBatch` primitive owns live, import, and replay mutation materialization, final internal `.2` facts, projectors, body/provenance/index/EventTable/sequence writes, and post-commit-only notifications.
- Tombstones carry the removed preimage stamp and a distinct removal operation EventID/aggregate sequence. Parent tombstones retire exact ownership closures; they never rewrite the preimage into a removal stamp.
- All authority-critical custom reads return typed `Present`, `Absent`, `CutChanged`, or deterministic `Error` with an orderable multi-owner `AuthorityCut`. Failed transport is an unresolved gap, not absence.
- Managed-child preflight/read/postflight uses pinned cuts without polling or immediate read retry. Parent-owned synchronized child-membership transitions make `/children` omission orderable without claiming child-session deletion.
- Custom message pages are server-owned 50-row pages, ordered by `(time_created,id)`, pinned to one aggregate cut, and cursor-traversed without a total cap. Fifty is selected from current internal-stream precedent; the unsupported 100-row proposal is rejected.
- Snapshots cleanly move to V3 and store exactly one immutable `sessionBirthEventID` attachment guard. They retain no body, mutable revision, cut, cursor, demand, authority token, or receipt.
- Same-route automatic resubscription is retained as designed nondurable protocol recovery: one serial attempt after a fixed one-second delay, exclusive 30-second startup/connect/event deadlines, no post-start attempt cap, no topology/read fallback, and terminal fail-closed classes.
- The stable authority target fingerprint excludes `ChildBindingGeneration`, acquisition/ticket state, and delivery state. One target change causes exactly one generation increment. Mode evaluation is total across all canonical evidence states.
- Managed-child source identity remains `C/O/T/L`; Runtime alone derives it and emits opaque binding/turn/lifecycle/attachment tokens. Fresh and Supplied receipts key exact `T`; only Fresh may carry matching `L`.
- The identity manifest key is `(contract scope, exact event/contract variant, literal field role)`. Every row has ten exact `P/I/O/G/S/E/A/D/K/.NET` cells or reasoned N/A.
- The current interaction slice has exactly 124 rows and 1,240 cells: both custom scopes for five V1 variants plus five official-only V2 variants. Universal registry cardinality is generated from the complete OpenCode HTTP API module graph, never hand-frozen.
- Custom instance and global event envelopes are separate closed contracts. `WorkspaceContext` is capture provenance into `WorkspaceRef`, not a bridge producer. Event location owns directory/workspace as a pair; only aligned instance context supplies project.
- Permission V1 and Question V2 tool message fields remain official `Schema.String`; Question V1 remains MessageID. A stricter V1 parent-routing qualifier is independent and never narrows official/direct state.
- One provenance-aware compact-region index, one Runtime coordinator, one flat virtualized Controls timeline, exact reviewed limits, and complete superseded-path deletion remain Candidate B fundamentals.

## Blockers

- **None for comprehensive V11 verification.**
- Implementation remains suspended until V11 receives a clean applicable review and the user later supplies an explicit implementation prompt.
- Generated, executable, selected-sidecar, rendered Avalonia, and Windows-native evidence remains implementation-phase proof and is not claimed.

Human decisions: none.

## Lineage, V10 Review Wave, and Finding Dispositions

V0 initial; V1 `P1-CB-01`–`07`; V2 `P1-CB-08`–`10`; V3 `P1-V3-01/02`; V4 `P1-V4-01/02`; V5 `P1-V5-01/02`; V6 `P1-V6-01/02`; V7 `P1-V7-01/02`; V8 `P1-V8-01/02`; V9 `P1-V9-01/02`; V10 root-cause candidate; V11 this consolidated verification candidate. All earlier files remain immutable.

V10 review sessions:

- comprehensive lead: `session-id-0085`;
- provenance/lifecycle specialist: `session-id-0084`;
- variant/contract specialist: `session-id-0083`.

Normalized V10 finding groups:

| Parent ID | Consolidated manifestations | Disposition and V11 repair |
| --- | --- | --- |
| `P1-V10-01` transactional provenance materialization | specialist `PROV-01`; current publish sequence assignment, nested-savepoint notification, direct import, secondary SessionTable writes | accepted; minimum complexity; one outermost batch primitive, generated mutation inventory, final `.2` after ID/seq, post-commit notification |
| `P1-V10-02` tombstone identity contradiction | lead `01`; specialist `PROV-02` | accepted; direct repair; `removedRowStamp` plus distinct removal EventID/seq and exact cascade rules |
| `P1-V10-03` unorderable reads/absence | specialist `CUT-01` | accepted; minimum complexity; typed AuthorityCut outcomes, pinned pages, parent/child stabilization, membership events |
| `P1-V10-04` cyclic reducer/incomplete mode | specialist `AUTH-01` | accepted; direct repair; stable target excludes generation/operational state; total precedence and exactly-one increment |
| `P1-V10-05` snapshot recreation identity | lead `02` | accepted; direct repair; immutable session birth token only |
| `P1-V10-06` message page contract | lead `03` | accepted; direct repair; fixed 50, exact ordering/cursor/cut and limits |
| `P1-V10-07` unreachable reconnect restoration | lead `04` | accepted; direct repair; classify current same-route loop as designed resilience with exact limit/failure semantics |
| `P1-V10-08` manifest closure | lead `05`; contract specialist `01` | accepted; direct repair; ten cells, scoped envelopes, V1 body roles, V2 official rows, source-derived universal inventory |

The root strategies remain re-admitted as least adequate: persisted source provenance is required to distinguish same-value recreation; exact variant-field keys are required to prevent variant/schema conflation. V11 completes their transaction, cut, lifecycle, and inventory contracts rather than returning to value hashes, structural IDs, semantic-family rows, aliases, or fallback paths.

Reviewer decision candidates are dispositioned as follows:

- adopted: materialization batch, split tombstone operation, AuthorityCut, snapshot birth token, same-route reconnect, stable reducer, source-generated manifest, scoped custom envelopes, workspace capture;
- adopted with owner-selected value: message page size **50**, based on current `MessageV2.stream` precedent;
- rejected-and-remediated: 100-message page proposal, because no current requirement justifies doubling the current producer precedent and pagination has no total cap;
- none converted to blockers.

## Goal, Scope, Operating Envelope, and Acceptance

After a later explicit implementation request, implement clean Candidate B: ordinary V1 body authority; one transactional provenance-aware EventV2/projector/index path; exact replay/continuation classifier; bounded catalog targeting; compact edges plus orderable provenance-bearing reads; complete active/managed-child/interaction/revert/demand/snapshot convergence; one virtualized Controls timeline; complete superseded-code deletion; deterministic and selected-sidecar proof.

Included: selected current-RID custom sidecar and upstream EventV2/projector/import/replay/route work; internal `.2`, official V1/`.1`, custom compact/read contracts; region index/classifier/catalog; active/child/interaction routes; Core/Runtime/Controls and controlled sample callers; generated registry/OpenAPI/SDK/manifests; docs/tests/local handoff.

Excluded: implementation during max-confidence; legacy persisted-data or snapshot migration; durable exactly-once UI lifecycle across process replacement; durable disconnect event replay; V2 custom/.NET interaction support; V2 bodies; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; background managed-child publication; compatibility aliases; new UI chrome/icons; LLM-judged tests.

Supported/provisional envelope: preview clean break; one EventV2/import writer; one Runtime owner and in-memory Controls delivery owner; one selected version-locked custom sidecar/topology; official external contracts preserved; current logical/part revert, noReply, child reuse/routing, fork/import/delete/update/snapshot supported; source identity trusted only after exact schema/provenance/cut validation.

Acceptance:

1. ordinary V1 models remain sole body storage; provenance never duplicates body content;
2. live/import/replay ID/sequence/preimage/final `.2`/projector/body/stamp/index/EventTable writes are one atomic materialization with no pre-commit notification;
3. exact replay/no-op, update, removal, same-ID recreation, restart, and import produce deterministic incarnation semantics;
4. gapless region classifier/index/catalog remains restart-safe, local, and transactionally adjacent;
5. internal `.2`, official V1/`.1`, custom compact envelopes, and custom authority reads are separate generated contracts;
6. every authority-critical read/absence/page is owner-cut ordered; failed transport remains unresolved; no mixed-cut C/O/T/L or receipt can publish;
7. one coordinator converges active/nonresident/revert/demand/snapshot/managed-child/interaction/lifecycle state with exact generations, reconnect, and drain;
8. C/O/T/L, multiplicities, modes, publication planes, lifecycle ledger, operator ownership, and receipts are source-backed and stale-safe;
9. every live event/contract field and routing qualifier has a source-generated ten-cell manifest row or reasoned N/A; official contracts remain exact;
10. Controls remains flat/virtualized and consumes opaque authority tokens; all old windows/ranges/retries/aliases/incident surfaces are deleted;
11. every technical limit/alternate path has below/at/above or lifecycle semantics and deterministic proof;
12. generated, focused, build, fast, risk-slow, selected-sidecar, rendered Avalonia, docs, Windows-native handoff, and local upstream+parent commits complete the later implementation unit.

No executable proof exists.

## EventV2 Materialization, Provenance, Replay, and Import

### Source stamp

```text
RowStamp = (
  birthEventID,
  revisionEventID,
  revisionAggregateSeq
)
```

Authority-bearing storage:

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

Birth is the actual EventV2 event that created the current row incarnation. Revision is the latest distinct material event applied to that incarnation. Child-turn user messages use MessageTable stamps. TaskOrigin has independent nullable provenance inside a Session incarnation.

### Sole mutation primitive

`EventV2.MaterializeBatch` is the only synchronized mutation entry. Live production, import, and replay never nest ordinary `publish` inside another transaction.

```text
MaterializeBatchInput = {
  mode: live | import | replay,
  expectedOwnerID?: AggregateID,
  operations: [{
    definition: exact internal synchronized .2 variant,
    aggregateID: AggregateID,
    canonicalData: validated facts without derived provenance,
    eventID?: EventID,          // replay only
    aggregateSeq?: integer      // replay only
  }]
}
```

Decode, duplicate/alias rejection, import body normalization, and deterministic operation ordering occur before the transaction and mutate nothing.

Materialization lifecycle:

1. open one outermost SQLite `IMMEDIATE` transaction for the entire batch;
2. read all touched EventSequence heads, owners, row/TaskOrigin preimages, parent memberships, catalog targets, and region adjacency;
3. classify import exact no-ops/conflicts before ID allocation;
4. allocate actual EventIDs for material live/import operations; replay preserves supplied IDs;
5. assign independently contiguous per-aggregate sequences; replay requires exact next sequence unless exact event already exists;
6. derive final internal `.2` data, RowStamps, tombstone operation facts, and membership facts from assigned IDs/sequences and preimages;
7. validate final `.2` schema, owner, preimage, sequence, provenance, and target invariants;
8. run projectors sequentially in batch order with immutable final `.2` facts;
9. write bodies, provenance, TaskOrigin transition, membership, EventTable, EventSequence, region, and target effects;
10. validate final owner/foreign-key/region-gap/adjacency invariants;
11. commit the outermost transaction;
12. only after successful outermost commit, deliver material events in batch order. Savepoint release never notifies.

Observer/SSE failure after commit cannot roll back durable state; it creates a transport gap recovered only by the same-route subscribe-first baseline. A zero-material-operation batch changes no sequence and emits nothing.

### Mutation inventory

| Internal variant | Primary authority effect | Secondary Session effect | TaskOrigin | Region/membership |
| --- | --- | --- | --- | --- |
| `session.created.2` | insert Session with current birth/revision | none | valid canonical origin gets same initial event stamp | empty region; parent membership add when parent exists |
| `session.updated.2` | preserve Session birth, advance revision | included | transition table below | parent membership transition when parent changes |
| Moved/AgentSwitched/ModelSwitched `.2` | preserve birth, advance Session revision | primary body fields | unchanged unless canonical metadata replaced | no body scan |
| `session.deleted.2` | capture Session preimage; delete body row | cascade message/part bodies | retire current origin | former-parent membership remove; delete region; retain EventTable/Sequence |
| `message.updated.2` | insert new birth or preserve birth+advance revision | none | unchanged | classifier/index/target update |
| `message.removed.2` | capture preimage; delete message | subtract cascaded part usage and advance Session revision only if persisted values change | unchanged | retire region membership from preimage target |
| `message.part.updated.2` | insert new birth or preserve birth+advance revision | exact usage delta; advance Session revision only on persisted value change | unchanged | adjacency/owner-message target update |
| `message.part.removed.2` | capture preimage; delete part | subtract usage; advance Session revision only on persisted value change | unchanged | preimage-target adjacency update |
| `session.child.membership.2` | parent-owned add/remove membership fact | none | child-owned origin unchanged | former remove precedes current add |
| import/replay | same matrix | same matrix | same matrix | same matrix |

A source-generated mutation inventory must classify every SessionTable, MessageTable, PartTable, TaskOrigin-stamp, parent-membership, region, EventTable, and sequence writer. An unclassified write fails generation.

TaskOrigin transitions:

| Preimage | New canonical origin | Result |
| --- | --- | --- |
| absent/invalid | absent/invalid | no stamp |
| absent/invalid | valid | new birth+revision from current Session event |
| valid A | exact same A in replaced metadata | preserve birth, advance revision |
| valid | absent/malformed/alias-only | retire old origin with current removal operation; final stamp null |
| valid A | different valid B | retire A and create B with current event; Session birth unchanged |

Part usage and agent/model/move events do not change TaskOrigin provenance unless they actually replace canonical origin metadata.

### Live/import/replay outcomes

- live equal-value update: material; preserve birth, advance revision;
- import exact existing row: validated no-op; no EventID/sequence/projector/index/notification;
- import conflicting body/owner/parent/provenance expectation: reject complete batch;
- replay exact `(aggregateID,seq,eventID,type,data)`: no-op and no notification;
- replay occupied divergence, sequence gap, or owner mismatch: reject complete batch;
- live removal of absent row: conflict, no tombstone;
- same row ID after authoritative deletion: insertion with new birth;
- any projector/index/EventTable/sequence/schema/final failure: rollback all state and notifications.

Import order for one Session is Session first, messages by `(time_created ASC,messageID ASC)`, each message before parts, parts by `partID ASC`, and parent-membership facts adjacent to the Session mutation that caused them. All rows validate before transaction. Final region-gap validation runs once before commit.

Session deletion retains EventTable/EventSequence history so exact absence and later same-ID recreation remain orderable.

## Tombstones and Ownership Cascades

```text
RemovalOperation = {
  removalEventID: EventID,
  removalAggregateSeq: safe nonnegative integer
}

Tombstone = {
  ownerSessionID,
  rowKind: session | message | part | taskOrigin,
  exact row identity,
  removedRowStamp: RowStamp,
  removal: RemovalOperation
}
```

The compact envelope ID equals `removalEventID`; it never equals the preimage revision unless removal happens to be the first impossible live revision. Update `rowStamp.revisionEventID/seq` still equals the update envelope operation.

Variant fields:

- Session: `sessionID`, Session preimage stamp, optional removed TaskOrigin stamp, removal operation;
- Message: `sessionID`, `messageID`, Message preimage stamp, exact preimage `catalogTarget`, removal operation;
- Part: `sessionID`, `messageID`, `partID`, Part preimage stamp, owner-message preimage target, removal operation;
- TaskOrigin transition inside Session update: `created|revised|removed|replaced`, with old/new stamps as applicable and current operation.

Cascade semantics:

- Session tombstone retires that Session birth and all Message/Part incarnations owned by its preimage; no synthetic compact tombstone per descendant;
- Message tombstone retires that Message birth and its Part incarnations;
- Part tombstone retires only that Part;
- TaskOrigin removal retires only origin birth, not Session birth;
- child Sessions are independent and require their own Session tombstone;
- Runtime validates parent birth+removal order before cascade; a different-birth tombstone is stale.

## Orderable Custom Authority Reads

### AuthorityCut

```text
AuthorityHead = {
  aggregateID,
  headEventID: EventID | null,
  headAggregateSeq: integer | null
}

AuthorityCut = {
  token: base64url(canonical UTF-8 JSON of owners),
  owners: AuthorityHead[] sorted ordinally by aggregateID
}
```

`headEventID` and sequence are both null only when an aggregate never existed. The token is lossless—not hashed—and is subject to L2; Runtime retains it as an opaque string and never decodes it. Server strict-decodes it and requires exact equality with the canonical owners array. Duplicate/extra/missing owners reject.

Four outcomes:

```text
Present    { outcome:"present", cut, value }
Absent     { outcome:"absent", cut,
             absence:{ scope:"row"|"membership", rowKind, ownerID, rowID } }
CutChanged { outcome:"cutChanged", expectedCut, actualCut }
Error      { outcome:"error", cut?,
             code:"invalidRequest"|"ownerMismatch"|
                  "conflictingState"|"limitExceeded" }
```

Present/Absent use HTTP 200; CutChanged 409; invalid 400; limit 413; persisted conflict 422. Transport failure, timeout, cancellation, disconnect, or malformed response has no typed outcome and remains unresolved.

Initial reads may omit `expectedCut`. Pinned reads provide the complete exact cut. In one SQLite transaction the server reads every owner head before bodies. Any lower/higher/different/missing/extra head returns CutChanged before body serialization. Runtime never substitutes a new cut into the same operation and never immediately retries.

### Fixed routes and body forms

```text
GET  /session/{sessionID}/opencode-avalonia
GET  /session/{sessionID}/children/opencode-avalonia
GET  /session/{sessionID}/message/opencode-avalonia?cursor=...
GET  /session/{sessionID}/message/{messageID}/opencode-avalonia
POST /opencode-avalonia/authority-cut
```

Session body is `{session:SessionV1.Info, provenance:{session:RowStamp,taskOrigin:RowStamp|null}}`. Children returns complete parent membership plus each child Session body/head. Message body is `{message:SessionV1.WithParts,provenance:{message:RowStamp,parts:[{partID,stamp}]}}`. Body and stamps are one SQLite cut; missing/duplicate/extra part stamps reject.

The authority-cut POST accepts fixed typed selectors only: optional expected cut, `sessionIDs[]`, `childrenOfSessionIDs[]`, and exact `messages[{sessionID,messageID}]`. It performs selected reads in one transaction and returns one cut vector. It never accepts paths/SQL, infers Task authority, or negotiates capability.

### Managed-child stabilization

1. subscribe before any read;
2. preflight bundle reads parent Session, complete parent membership, exact parent Task messages/parts, relevant child Sessions/TaskOrigins, and exact child-turn messages in one cut;
3. derive multiplicities and C/O/T/L from that cut;
4. pin any child message pages to their preflight owner head;
5. repeat the identical bundle with preflight expected cut;
6. publish only if postflight is Present and source stamps/C/O/T/L remain identical;
7. CutChanged discards acquisition and leaves plane unresolved; the queued compact event that advanced the cut owns any next read;
8. deterministic Error fail-closes the affected baseline/generation; transport failure remains a gap.

If relevant children are learned during the first bundle, Runtime performs a second expanded preflight bundle before body paging, then postflights that exact expanded selector set. No data from the discovery-only cut publishes.

### Parent-owned child membership

Child create/reparent/delete materializes parent-owned synchronized membership facts. Create inserts child Session then current-parent add. Reparent orders former-parent remove, child Session update, current-parent add in one outer batch. Delete orders former-parent remove before child tombstone. Same-parent update emits no membership fact.

Children omission proves only membership absence under the parent cut. Child deletion requires typed Absent Session read or exact child tombstone. Parent membership cut and each returned child aggregate head are included in ChildrenAuthorityRead.

### Event/read ordering

Every synchronized compact event carries aggregateID, eventID, and aggregateSeq. Runtime tracks highest represented head per aggregate. A Present/Absent cut represents events through that head; queued events at/below are represented; higher exact next event applies; same sequence with different ID/data is terminal divergence; gaps withdraw publication. Absent retires only declared row/membership scope. Different birth retires old incarnation before replacement.

Permission/question are non-synchronized and do not use AuthorityCut. Their strict edge events and aggregate reads use the coordinator ticket/journal/tombstone ordering; request IDs are source-unique, terminal edges tombstone before late aggregate completion, and reconnect baseline is authoritative current pending state.

## Fixed Message Authority Paging

Custom message pages have **server-owned cardinality 50**, selected from current `MessageV2.stream` precedent. Requests accept cursor and expected cut, never a limit. There is no total transcript/page cap. Server queries at most 51 rows.

Selection order is `time_created DESC, message.id DESC`. Cursor boundary is strictly older: lower time, or same time and lower ID. The first 50 are returned in chronological `time_created ASC, message.id ASC`; parts are `part.id ASC`; all bodies/stamps are one transaction.

| Remaining rows | Returned | Next cursor |
| ---: | ---: | --- |
| 0–49 | all | null |
| exactly 50 | 50 | null |
| 51+ | exactly 50 | opaque cursor from oldest returned row |

Cursor is canonical base64url and binds oldest messageID/time plus the exact single-owner AuthorityCut token. It remains under the reviewed 32,792 ASCII-unit cursor maximum. Runtime never decodes. Malformed/duplicate/noncanonical/stale-cut cursor rejects. Every later page must match embedded cut; mutation returns CutChanged before body serialization. L2 applies to complete page+parts+provenance. Breach returns `limitExceeded` with no rows/cursor; server never shrinks page, drops parts, truncates body, or retries smaller.

## Source-Incarnation Managed-Child Reducer

### Exact identities

```text
S = (parentSessionID, sourceMessageID, callID)            // display lookup only
C = (parentSessionBirthEventID,parentSessionID,
     parentMessageBirthEventID,sourceMessageID,
     parentPartBirthEventID,partID,callID)                // parent candidate
O = (childSessionBirthEventID,childSessionID,
     taskOriginBirthEventID)                              // origin claim
T = (C,O,effectiveMode,childTurnMessageID,
     childUserMessageBirthEventID)                        // activity/receipt
L = (C,O,Fresh,childTurnMessageID)                        // Fresh events only
```

Canonical Task fields remain `state.input.task_id`, `state.input.subagent_type`, `state.input.background`, `state.metadata.parentSessionId`, `.sessionId`, `.childTurnMessageId`, `.background`; TaskOrigin remains `.parentSessionId`, `.sourceMessageId`, `.toolCallId`, `.childSessionId`, `.childTurnMessageId`, `.agent`, `.background`. Fresh is absent/exact-empty `task_id`; whitespace/non-session nonempty is malformed. Strict status is pending/running/completed/error. Exact case/ordinal identity only; all controlled aliases/defaults/synthesis are deleted.

Evidence is `Unknown|Absent|Valid(exact value+stamp)|Malformed|Ambiguous|UnsupportedAlias`. Four independently stamped multiplicities remain parent Task candidate, child row, origin claim, and active reverse-child claim; every relevant plane requires exactly one.

### Total mode

For `R=input.background`, `O=TaskOrigin.background`, `M=state.metadata.background`:

1. any Malformed/Ambiguous/UnsupportedAlias → Invalid;
2. otherwise any Unknown → Pending;
3. loaded Absent → false;
4. `R != O` → Invalid;
5. false/false/false → Foreground;
6. false/false/true → BackgroundPromotion;
7. true/true/false-or-true → Background.

No other result exists. Under same C/O, foreground→promotion retains L, changes T, withdraws navigation/activity/acquisition/operator authority, and may later finish only an already-started Fresh L at strict terminal source. Background/promotion→foreground is invalid. New C/O is replacement, not reverse promotion.

### Epochs

| Epoch | Advances | Does not advance | Effect |
| --- | --- | --- | --- |
| ParentAttachmentEpoch | reset/new conversation, explicit switch/attach, snapshot/import attachment, parent Session birth replacement | reconnect/source revision | retires old authority/receipts and opens delivery scope |
| EventConnectionEpoch | first valid `server.connected` on successful replacement stream | failed attempts/source revisions | fences callbacks; does not identify source |
| ChildBindingGeneration | stable target fingerprint change, attachment/connection target change | exact replay, acquisition start/cancel | exactly one stale-work fence transition |

### Stable target fingerprint

Include attachment epoch; connection epoch+gap/current state; all canonical evidence states/values/stamps/owner heads; C/O/T/L availability/tokens; strict status/input/agent/mode/metadata/origin/turn relations; sorted multiplicity candidates; target Structural/Navigation/Invocation/TaskEvent/Operator planes; pure ReceiptEligibility; accepted verified receipt identity/source fingerprint; exact absence/tombstone state.

Exclude ChildBindingGeneration itself; published collections; Controls ledger; None/Acquiring ticket state; cancellation/task/callback/request IDs; attempt count/timestamps; connection ordinal; presentation values; queue depth/local ordinal.

Reducer rule:

1. derive immutable target and fingerprint;
2. equal fingerprint: no increment/cancel/withdraw/acquire;
3. changed fingerprint: atomically increment once, store target, cancel/tombstone prior work, withdraw obsolete publication, retain valid immutable receipt/lifecycle ledger, schedule prerequisites;
4. acquisition state never changes fingerprint;
5. same-value source revision changes once because stamp changed;
6. connection gap and successful connection epoch each change at most once;
7. callback changes generation only when it installs genuinely new accepted source/verified-receipt target.

### Receipts and publication

Pure eligibility: exact foreground T at Completed. Fresh may carry L only when same attachment/L ledger delivered start; Supplied never carries L. Running/Pending/Error/background/promotion/malformed/ambiguous/unresolved/nonexact T is ineligible.

Operational receipt state `None|Acquiring` keys `(ParentAttachmentToken,TurnToken,ChildBindingGeneration)` and is excluded from target. Accepted cut-stable acquisition installs immutable VerifiedReceipt source state, causing at most one later target transition. Source revision withdraws until revalidation; transport gap retains valid receipt; attachment/C/O/T replacement, typed absence, or tombstone invalidates. Receipt-only exposes no child reference/navigation/subscription/operator route.

Runtime emits opaque Binding/Turn/Lifecycle/Attachment tokens. Controls ledger keys attachment+lifecycle token; start once, finish only matching delivered start; reconnect retains, reset clears. Zellij uses ephemeral current binding tokens in memory; persisted pane/session bindings remain SessionID-based and rehydrate tokens rather than persisting them.

## Snapshot V3

Snapshot V3 requires wire `sessionBirthEventID` and C# `SessionBirthEventId`, exactly the current Session RowStamp birth. `SourceGeneration` and every V2 alias/migration are deleted.

Snapshot retains workspace/session identity and presentation state but no bodies, mutable revision, cut, row stamps beyond birth guard, cursor, demand, C/O/T/L token, receipt, or connection epoch.

Attachment:

1. validate V3/workspace/SessionID/EventID syntax before mutation;
2. advance ParentAttachmentEpoch once into provisional scope, fencing old callbacks;
3. subscribe exact route;
4. SessionAuthorityRead must be Present with exact SessionID and matching birth;
5. same birth/later revision restores; Absent/different birth/malformed/owner conflict/Error/gap publishes nothing;
6. hydrate and reconcile new AuthorityCut baseline;
7. publish only after complete baseline;
8. failed provisional attachment never restores prior epoch/scope;
9. success emits new attachment token and freshly derives all authority.

## Same-Route Reconnect — Designed Resilience

### Failure taxonomy

Recoverable only after prior valid `server.connected`: clean EOF; connection reset/transient IOException; connect/first-event/complete-event timeout; statusless HttpRequestException; HTTP 408/429/500–599 while supervised endpoint lives.

Terminal: 401/403; other 400–499; redirect/URI mismatch; wrong content type; invalid UTF-8/JSON/duplicate/envelope/identity/directory/schema/size; missing/wrong/duplicate `server.connected`; managed endpoint exit; workspace/global terminal disposal event; unknown unclassified exception. Cancellation/disposal is neutral termination.

### Route, delay, concurrency, deadlines

- exact same endpoint, credentials, directory, topology, and custom route;
- no global↔filtered switch, official/ambient sidecar, cursor replay, `Last-Event-ID`, polling, or per-session replacement stream;
- one active attempt per hub; serial only, no hedge;
- fixed inter-attempt delay **1 second**, no jitter/backoff/adaptation;
- before 1s no attempt; at 1s one attempt if still active; after 1s no second while active;
- initial recoverable attempts share one exclusive **30-second total startup deadline**;
- after first success, each reconnect has exclusive **30-second connect/first-event deadline** and no numeric attempt cap;
- L5 complete-event deadline remains exclusive **30 seconds**; completion before boundary accepted, at/after becomes recoverable gap;
- successful valid connection resets recoverable-attempt ordinal.

### Epoch/baseline behavior

Disconnect closes writes/withdraws live state, retains immutable receipts/lifecycle ledger, preserves C/O/T/L and attachment epoch, and advances binding generation once for connection-gap target. Failed attempts do not churn epochs/generation. First valid new `server.connected` advances EventConnectionEpoch once, which advances binding generation once, cancels stale work, and triggers one subscribe-first AuthorityCut baseline per attached Runtime. Writes/publication remain closed until baseline+queued-event reconciliation. Deterministic baseline Error faults only affected Runtime session; disposal cancels delay/attempt/baseline and drains without replacement.

Sanitized observability records state name, reason class, ordinal, one-second delay, old/new connection epoch, and affected subscriber count only—never endpoint, credentials, payload, query, headers, session IDs, or source values.

This is stream-level protocol recovery, not per-read retry or defect fallback.

## Region Index, Catalog, Event Projection, Controls

`compaction_region` remains metadata-only with marker/start ordered keys, physical/semantic counts, summary ID, 512-unit preview, primary/marker/start indexes, and no startup rebuild/lease/body/ordinal/cursor/revision replica. MaterializeBatch projectors update body/stamps/index/event atomically. Gapless partitions and first ignored owner/replay-source envelope feed one TS/C# classifier preserving ordinary/canonical replay/assistants/Working/final/zero-part and rejecting/suppressing exact protocol contradictions/duplicates.

Internal `.2` message/part mutations carry owner-message `catalogTarget(messageID,timeCreated)`. Catalog pages remain 100 descriptors/no total cap; neighborhood remains authoritative zero-to-three span. Runtime replaces only exact spans; no repage/repair/cursor decode.

Contract split:

- internal `.2`: full facts, target/preimage/provenance/materialization;
- official event/global V1: exact full current contract;
- official sync `.1`: exact shape/version, both outer/nested IDs equal EventV2 ID;
- official `.1→.2`: transactionally derived internal facts;
- fixed custom streams: compact only, no sync/body/negotiation/fallback;
- fixed custom reads: V1 body plus provenance/cut in one authoritative response.

One Runtime coordinator owns all tickets/journal/tombstones/cuts/completions/catalog/demands/revert/children/interactions/receipts/snapshot/lifecycle/drain. Controls keeps one stable-key virtualizing ItemsRepeater/StackLayout and current disclosure/copy/focus/anchor/one-open behavior; no new chrome.

## Source-Generated Variant/Identity Manifest

### Universal row grammar

```text
(contractScope,
 exactContractOrEventVariant,
 literalFieldRole,
 P, I, O, G, S, E, A, D, K, .NET,
 schemaAtEachBoundary,
 transform, equality, preservation,
 routingRole, unsupportedAliases)
```

Every row has exactly ten path cells `P/I/O/G/S/E/A/D/K/.NET`, each one literal path or reasoned N/A. Union paths and semantic-family inheritance are prohibited. Structural identities remain 1–4,096 decoded UTF-16 units, exact ordinal under owning schema; `task_id` exact-empty exception and reviewed cursor limit remain. Internal provenance fields use EventID/sequence and official cells N/A.

### Closed custom envelopes

Instance route only:

```text
GET /event/opencode-avalonia?sessionID=...
{ id: EventID, type: exact variant, properties: exact compact properties }
```

Instance paths: ID `id`, type `type`, data `properties.<field>`; directory/project/workspace N/A. No payload, route qualifier, body, sync, or unknown field.

Global route only:

```text
GET /global/event/opencode-avalonia
{
  directory: CanonicalDirectory,
  project?: ProjectID,
  workspace?: WorkspaceID,
  payload:{ id:EventID, type:exact variant, properties:exact compact properties }
}
```

Global paths: qualifiers root `directory/project/workspace`, ID `payload.id`, type `payload.type`, data `payload.properties.<field>`. Directory required; V2 interaction variants absent from both custom routes. Schemas are closed, case-sensitive, duplicate-free, unknown-field rejecting.

### Workspace capture and location selection

`WorkspaceContext` is capture provenance only:

```text
CapturedWorkspaceRef = existing Effect WorkspaceRef
                    ?? WorkspaceContext.workspaceID
                    ?? absent
```

Bridge reads only:

```text
L = EventV2.Payload.location : Location.Ref(directory,workspaceID?)
C = InstanceRef(directory,project.id)
W = WorkspaceRef
```

| Output | Selection | Mismatch/absence |
| --- | --- | --- |
| directory | canonical L.directory, else canonical C.directory | neither → omit custom-global projection |
| workspace | if L exists use L.workspaceID including absence; else W | L wins disagreement; never ambient-fill explicit absence |
| project | C.project.id only when canonical C.directory equals selected directory | absent/mismatch → omit project |

Canonical directory uses sidecar-platform lexical absolute `FSUtil.resolve`, not trim/case fold/realpath/symlink/host alias guesses. Subscriber compares ordinally; mismatch drops event; SessionID never bypasses. Malformed routing value omits/rejects only custom projection and never narrows official EventV2/global event.

Manifest producer paths are `GlobalRouteSelection.directory/project/workspace`; the selection table owns L/C/W transforms so no row contains a union.

### Current interaction inventory

All ten variants are non-synchronized: S/E/D and event import/replay/persistence are reasoned N/A.

V1 custom-supported variants:

| Variant | Event/data field roles | Route rows per custom scope | Rows per scope |
| --- | --- | ---: | ---: |
| `permission.asked` | eventID, id, sessionID, tool.messageID, tool.callID, permission, patterns, metadata, always | directory/project/workspace | 12 |
| `permission.replied` | eventID, sessionID, requestID, reply | three | 7 |
| `question.asked` | eventID, id, sessionID, tool.messageID, tool.callID, questions | three | 9 |
| `question.replied` | eventID, sessionID, requestID, answers | three | 7 |
| `question.rejected` | eventID, sessionID, requestID | three | 6 |

V1 total 41 rows per scope; generated once for custom-instance and once for custom-global = 82 rows.

V2 official/global-only variants:

| Variant | Event/data field roles | Route rows | Rows |
| --- | --- | ---: | ---: |
| `permission.v2.asked` | eventID, id, sessionID, source.messageID, source.callID, action, resources, save, metadata, source.type | directory/project/workspace | 13 |
| `permission.v2.replied` | eventID, sessionID, requestID, reply | three | 7 |
| `question.v2.asked` | eventID, id, sessionID, tool.messageID, tool.callID, questions | three | 9 |
| `question.v2.replied` | eventID, sessionID, requestID, answers | three | 7 |
| `question.v2.rejected` | eventID, sessionID, requestID | three | 6 |

V2 total 42 rows. Current interaction slice: `82+42=124` rows and `124×10=1,240` explicit cells. The seven V1 body roles are separate literal rows: permission, patterns, metadata, always, reply, questions, answers.

### Exact interaction path rules

For event ID: P exact publish result ID; I `EventV2.Payload.id`; O `id`; G `payload.id`; S/E/D N/A; A N/A; K instance `id` or global `payload.id` for supported V1, else N/A; .NET exact event fact or N/A.

For data role `x`: P exact publish `.data.x`; I `EventV2.Payload.data.x`; O `properties.x`; G `payload.properties.x`; S/E/D N/A; A exact aggregate/operation path; K instance `properties.x` or global `payload.properties.x` only when compact-supported, otherwise reasoned N/A; .NET exact typed fact/state or N/A.

V1 aggregate/operations:

- Permission asked: `GET /permission response[].x`; schemas ID PermissionV1, SessionID, optional tool message/call plain String; body fields preserved official/aggregate and omitted compact.
- Permission replied: `POST /permission/{requestID}/reply`; retained asked ID transforms to `requestID`; reply preserved official, omitted compact; terminal has no tool.
- Question asked: `GET /question response[].x`; QuestionV1 ID, SessionID, optional tool MessageID/call String; questions preserved and omitted compact.
- Question replied/rejected: exact request route; answers only replied official; terminal has no tool.

V2 aggregate/operations remain official/global only:

- Permission V2 asked: `GET /api/permission/request` plus coequal session list; source message/call String, action/resources/save/metadata/source.type preserved.
- Permission V2 replied: `/api/session/{sessionID}/permission/request/{requestID}/reply`.
- Question V2 asked: `GET /api/question/request`; tool message/call both String.
- Question V2 replied/rejected: exact `/api/session/{sessionID}/question/request/{requestID}/...` routes.

All V2 K/.NET cells are reasoned N/A for Candidate B. Their official O/G/OpenAPI/SDK shapes remain generated unchanged.

### Routing qualifier

For supported V1 asked variants:

```text
InteractionToolQualifier =
  Absent |
  Valid(messageID: MessageID, callID: bounded nonempty String) |
  Invalid
```

Permission V1 preserves raw official String even when qualifier Invalid; invalid denies only parent-routed publication, not official/direct pending request. Question V1 official MessageID can still have routing-invalid call. Partial tool object, wrong type, duplicate, or alias rejects affected aggregate application. V2 strings remain untouched and no custom qualifier is evaluated.

### Complete registry generation

1. materialize the same complete module graph as `OpenCodeHttpApi`;
2. freeze registry after all groups register definitions;
3. sort exact types ordinally;
4. flatten fields deterministically while preserving optionality/schema;
5. join exact type to explicit policy: synchronized, official-only, custom-instance, custom-global, unsupported/deleted;
6. generate official event/global schemas, OpenAPI, SDK, and manifest from the same snapshot;
7. derive sync only from `definition.sync`;
8. fail on missing/stale policy, unclassified field, union path, absent cell/N/A reason, schema disagreement, absent V2 variant, or custom allowlist beyond five V1 variants;
9. emit source-derived `registryVariantCount`, `manifestRowCount`, `boundaryCellCount=rows×10`, `syncVariantCount`, official/custom counts;
10. any new live variant breaks generation until classified.

Do not freeze a universal manual row count. The interaction-slice assertion remains exact 124/1,240 for selected source `1.16.2-avalonia.dev` at current pin; a pin change requires regenerated counts and review of deliberate contract deltas.

For every synchronized registry variant, official global bridge emits `payload.id` and `payload.syncEvent.id` both equal EventV2 ID; GlobalBus never synthesizes a different outer ID. Custom routes emit no sync.

C# uses strict scoped envelopes and five V1 typed facts/state DTOs; discriminator selects one exact DTO; duplicate/unknown/wrong-case/malformed-present rejects; terminal DTOs have no tool; V2 on custom route fails closed with no official fallback. Delete generic `requestID??id`, `permission.updated`, aliases, case-insensitive parsing, and directory bypass.

## Adopted Decisions, Limits, and Alternate Paths

| ID | State | Decision | Boundary/ownership | Breach/lifecycle/proof |
| --- | --- | --- | --- | --- |
| `D-V11-01` | planned | outermost MaterializeBatch and post-commit notification | EventV2/projector/import/replay internal; official unchanged | whole batch rollback/no notification; EC-81–83 |
| `D-V11-02` | planned | removed preimage stamp separated from removal operation | internal `.2`/compact/Runtime | malformed/mismatched tombstone rejects; EC-84 |
| `D-V11-03` | planned | typed AuthorityCut with lossless canonical token and fixed bundle | custom sidecar/Runtime | CutChanged/gap leaves unpublished; no retry; EC-85–87 |
| `D-V11-04` | planned | parent-owned synchronized child membership | internal/custom only | former remove before current add; omission is membership-only; EC-86 |
| `D-V11-05` | planned | Snapshot V3 `sessionBirthEventID` | repo-owned preview Core/Runtime | mismatch fails before publication; no migration; EC-88 |
| `D-V11-06` | planned | stable target fingerprint/exactly-one generation | Runtime | operational state cannot self-trigger; EC-89 |
| `D-V11-07` | planned | same-route automatic reconnect is designed resilience | Global hub/Runtime | exact taxonomy/deadlines; terminal fail closed; EC-90 |
| `D-V11-08` | planned | scoped variant-field manifest and generated universal inventory | upstream generator/C# | any missing/stale/union cell fails generation; EC-91–93 |
| `D-V11-09` | planned | explicit location pair/aligned project/no directory bypass | bridge/custom route | malformed omits custom only; mismatch drops subscriber; EC-94 |
| `D-V11-10` | planned | preserve official interaction schemas; route qualifier independent | official locked, custom controlled | qualifier invalid affects parent route only; EC-92/95 |
| `L1` | planned | catalog page 100, no total cap | sidecar/Runtime | continue until cursor end |
| `L2` | planned | 83,886,080 bytes; 80,000,000 units; combined 201,326,592; depth64; 4m tokens; 1.5m nodes; exclusive30s | complete custom reads | conjunctive whole-response rejection; no shrink/retry |
| `L3` | planned | preview 512 UTF-16 units | index/UI preview | only explicit lossy preview; never authority |
| `L4` | planned | one expanded descriptor/control | Controls | new expansion replaces prior |
| `L5` | planned | compact event L2 profile plus line83,890,176, identity4,096, exclusive30s | custom stream | complete event or reject/reconnect by taxonomy |
| `L6` | planned | message page 50, fetch 51, no total cap | custom page | 0–49/null, 50/null, 51+/cursor; whole L2 breach |
| `R1` | planned | reconnect delay 1s, concurrency1, no post-start count cap | same-route hub loop | before/at/after exact; disposal cancels |
| `R2` | planned | initial total startup and each post-start connect/first-event deadline 30s exclusive | hub | before accepted; at/after terminal or recoverable per lifecycle |
| `I1` | planned | structural identity 1–4,096 UTF-16 units exact ordinal | all controlled ingress under owning schema | 1/4096 accept, 4097 reject, no truncation |
| `C1` | planned | cursor maximum 32,792 ASCII bytes/units | page/catalog cursors | reject before DB; Runtime opaque |

Designed protocol/recovery routes:

- compact event + custom authority read is primary built-in protocol;
- CutChanged waits for the event-owned next operation, not read retry;
- same-route reconnect is explicit stream resilience, never topology/read fallback;
- official V1/.1 is coequal external contract, never built-in fallback;
- receipt-only is immutable presentation, not route recovery;
- transport failure preserves uncertainty, never stale/default/deletion.

No polling, per-read retry, official/ambient failover, dynamic negotiation, durable replay, compatibility alias, or migration is adopted.

## Deterministic and End-to-End Proof

Retain EC-01–EC-80 where compatible and add/replace:

| ID | Required proof |
| --- | --- |
| `EC-81` | EventID/sequence assigned before final `.2`; exact mutation inventory for every authority writer |
| `EC-82` | fault injection after every batch step: complete rollback and zero pre-commit delivery; post-commit order |
| `EC-83` | live equal update, import exact no-op/conflict, replay exact/divergent/gap, restart, sequence continuity, region adjacency |
| `EC-84` | Session/Message/Part/TaskOrigin preimage stamp versus removal operation, cascades, delayed tombstone, same-ID recreation |
| `EC-85` | AuthorityCut Present/Absent/CutChanged/Error, token/vector validation, owner mismatch, typed 404 replacement, event/read ordering |
| `EC-86` | child membership create/reparent/delete order, membership absence vs child deletion, mixed-owner stabilization |
| `EC-87` | message pages 0/49/50/51/100/101, equal timestamps, cursor boundary/order, pinned mutation, L2 breach, no gaps/dupes |
| `EC-88` | Snapshot V3 same birth/later revision restore, same SessionID/new birth reject, workspace mismatch, no mutable provenance/body |
| `EC-89` | exhaustive R/O/M states, reverse promotion, stable-fingerprint idempotence, one increment, acquisition noncycle, C/O/T/L receipts/events |
| `EC-90` | reconnect every failure class, before/at/after 1s/30s via TimeProvider, one attempt, epochs, baseline, terminal/disposal/drain |
| `EC-91` | exact 124 interaction rows/1,240 cells, both custom scopes, ten N/A cells, seven body roles, five V2 official variants |
| `EC-92` | all ten variants source/registry/OpenAPI/SDK agreement; V1/V2 schema differences; V2 custom N/A |
| `EC-93` | complete source-derived registry counts/policies; new/missing/stale/union variant fails; all synchronized outer/nested IDs equal |
| `EC-94` | WorkspaceRef capture, L/C/W selection, deliberate absence, aligned/mismatched project, missing directory, cross-directory drop/no bypass |
| `EC-95` | strict C# envelopes/DTOs, aliases/unknowns/terminal tool rejection, Permission raw string direct state plus invalid parent qualifier |
| `EC-96` | compact/read exact paths, stamps/cuts/body omission, stale completions, no fallback/retry, complete deletion/docs/caller agreement |

Later write-capable proof must run upstream focused tests/generator/OpenAPI/SDK; parent build; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; every matching slow risk group through `bash scripts/run-slow-tests-with-sidecar.sh`; exact committed selected-current-RID sidecar live provenance/import/replay/page/reconnect/Fresh/Supplied/background/interactions/location; rendered Avalonia proof; operator-owned Windows-native proof. Source/fake-server tests remain supplemental. No sleeps, LLM judgment, or WSL-to-Windows interop.

## Deletion, Preservation, Docs, and Handoff

Delete old transcript window/index/lease/range/turn/retry/stale/static-owner/archive APIs/source/tests/generated/docs and dedicated incident diagnostics. Delete nested publish/import provenance bypass, destructive EventSequence history removal, overloaded removedStamp, unqualified 404 authority, arbitrary page limit, snapshot SourceGeneration/V2 migration, “no reconnect” contradiction, cyclic fingerprint, incomplete mode table, semantic-family manifest, nine-cell count, mixed custom envelope, partial registry import, generic interaction parser/aliases, V2 custom leakage, WorkspaceContext direct producer, mixed location, directory bypass, plugin part.id call substitution, sync outer-ID synthesis/omission, background-true malformed handling, replay-source fallback, presentation/structural-key authority, and controlled compatibility aliases.

Preserve ordinary V1 bodies, exact official V1/.1 and all current official V2 interaction variants, unrelated generic diagnostics/safety/actions, current dense disclosure/`+`/`-` pointer/keyboard/automation/focus/anchor/one-open behavior, and historical plans. No new visible chrome/icons.

Update in one implementation unit: upstream EventV2/SQL/projector/import/replay/bridge/HTTP routes/generated SDK/OpenAPI and selected pin; Core/Runtime/Controls strict contracts/coordinator/snapshot/reconnect/lifecycle; DebugHost/Zellij controlled callers and tests; manifests/generators; architecture current state/product boundary/task activity/transcript/control/desktop parity/sidecar compatibility/provenance/smoke/test-selection docs. Zellij persists host-owned pane/session bindings only, not ephemeral tokens.

Implementation sequence after later authorization:

1. add failing mutation inventory, manifest, provenance/cut/reducer/reconnect/snapshot/page EC gates;
2. implement MaterializeBatch, SQL stamps, projectors, membership, replay/import, post-commit notification;
3. implement tombstones, region/index/classifier/catalog target/APIs;
4. implement official adapters/sync IDs, fixed compact envelopes, custom cuts/reads/pages, clean location selection;
5. replace Core/Runtime wire and authority contracts with strict facts/opaque tokens/Snapshot V3; update controlled callers;
6. implement coordinator reducer, C/O/T/L, memberships, interactions, receipts, reconnect, demand/revert/snapshot/drain;
7. retain flat Controls behavior and token-ledger lifecycle; update Zellij ephemeral activation;
8. delete all superseded paths/aliases/contracts;
9. regenerate and run focused/build/fast/slow/live/docs/Avalonia/Windows proof;
10. create clean local upstream and parent handoff commits without publication unless later authorized.

Validation status: **not run — max-confidence planning only**.

## Coverage and Saturation Register

| Obligation | V10 finding | V11 closure | Verification |
| --- | --- | --- | --- |
| transaction/final provenance/post-commit notification | `P1-V10-01` | MaterializeBatch lifecycle+mutation inventory | comprehensive pending |
| tombstone preimage/removal ordering | `P1-V10-02` | split fact and cascade rules | comprehensive pending |
| exact cuts/absence/multi-owner/page | `P1-V10-03/06` | AuthorityCut, bundle, 50-page contract | comprehensive pending |
| reducer/mode/generation | `P1-V10-04` | total precedence, stable target, one increment | comprehensive pending |
| snapshot incarnation | `P1-V10-05` | V3 immutable Session birth | comprehensive pending |
| same-route reconnect | `P1-V10-07` | exact resilience taxonomy/limits/epochs | comprehensive pending |
| interaction/universal manifest | `P1-V10-08` | scoped 124/1,240 plus source-derived universal registry | comprehensive pending |
| official/custom/location contracts | `P1-V10-08` | closed envelopes, V2 N/A, L/C/W selection | comprehensive pending |
| region/classifier/catalog/Controls/limits/deletion | adjacent to changed transaction/protocol | restated and proof-integrated | comprehensive pending |
| executable/generated/live/manual | deferred | EC-81–96 plus retained matrix | not applicable to planning verification |

No planning-critical source evidence is blocked. V11 requires one fresh comprehensive verification because transactionality, custom cut/page protocol, reconnect, snapshot, and generated contract inventory changed materially.

## Expansion Options

- Durable exactly-once lifecycle across Runtime/process replacement remains excluded; promote only with an explicit persisted delivery contract.
- Legacy provenance/snapshot/data migration remains excluded under preview clean break; promote only for a locked persisted-data contract.
- V2 custom/.NET interaction support remains excluded while official/global contracts are preserved; promote only through a current product requirement.
- Background managed-child publication remains excluded; promote only with explicit navigation/activity/receipt/lifecycle/operator semantics.
- Multi-writer/owner, multi-RID, official/ambient sidecars, V2 bodies, durable disconnect replay, polling/per-read retry/topology fallback, progressive regions, simultaneous expansion, empty successful summaries, alternate child-route indexes, and aliases remain excluded absent current authority. None blocks Candidate B.

## Done and Manual Blocker And Bypass Ledger

- [x] Preserve V0–V10 as immutable barriers.
- [x] Complete V10 comprehensive lead and both specialist lanes.
- [x] Consolidate duplicate findings into eight semantic mechanisms.
- [x] Complete exact transaction/cut/reducer/reconnect/page/snapshot remediation discovery.
- [x] Complete full V1+V2 scoped manifest inventory and envelope grammar.
- [x] Disposition all limits, alternate paths, and reviewer candidates.
- [x] Freeze V11 as one coherent verification candidate.
- [ ] Run one comprehensive V11 verification wave.
- [ ] If clean, declare planning saturation; otherwise obey accumulated failed-strategy rules before another barrier.
- [ ] Implement only after a later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V11 comprehensive verification | pending | blocks planning saturation | none |
| generated/executable/current-sidecar proof | not run | no implementation/runtime claim | later write-capable validation |
| rendered Avalonia proof | not run | visible behavior unconfirmed | later implementation validation |
| Windows-native proof | operator-owned/not run | Windows claim unproved | no WSL substitute |
| pre-existing Runtime/test edits | deliberately untouched | not attributable/stageable with plan | preserve for owner |
| legacy persisted data/snapshots | clean-break discard | no migration obligation | explicit future promotion only |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / COMPREHENSIVE` wave against this exact frozen V11, with independent provenance/lifecycle and locked-contract specialists. Verify every acceptance row, transaction/cut/lifecycle/manifest mechanism, limit/alternate-path decision, controlled caller/doc/deletion surface, and proof/handoff route. The first applicable clean result is terminal: reconcile findings and declare **planning-saturated**, but do not implement without a later explicit prompt.
