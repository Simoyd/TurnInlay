# Clean Candidate B Transcript History Plan — V9

Date: 2026-07-21; V9 review barrier frozen 2026-07-22

Phase: **Frozen Plan V9 — targeted verification barrier**

Confidence: discovery-complete; comprehensive V1–V3 and targeted V4–V8 reviews completed; all twenty-two admitted planning findings are consolidated; not yet independently verified, not planning-saturated, not implementation-authorized, and not executably validated.

## Decisions for Review

- Ordinary V1 messages/parts remain the sole body authority; one transactional metadata index owns gapless compact-region discovery.
- Internal full `.2`, official V1/`.1`, and fixed compact OpenCodeAvalonia contracts remain separate. Internal-only fields never leak into official contracts, and official contracts are never used as a fallback for the compact route.
- One universal Runtime coordinator owns all events, reads, catalogs, demands, revert, snapshots, managed-child authority, generations, receipts, and drains.
- Managed-child authority uses exact producer evidence, five separate publication planes, four independent multiplicities, a total binding fingerprint, and a stable invocation-event lineage distinct from binding generation.
- Canonical Task authority uses `state.input.task_id`, `state.input.subagent_type`, `state.metadata.parentSessionId`, `state.metadata.sessionId`, and `state.metadata.childTurnMessageId`; canonical TaskOrigin authority uses `.parentSessionId`, `.sourceMessageId`, `.toolCallId`, `.childSessionId`, `.childTurnMessageId`, `.agent`, and boolean `.background`.
- Fresh means missing canonical `task_id` or exact `""`; whitespace-only and non-session nonempty values are malformed. Authority identity is exact and ordinal; presentation normalization never feeds authority.
- A valid foreground exact binding may use one exact parent-agent or one exact origin-agent source when the other canonical source is loaded and absent; both absent, mismatch, malformed, ambiguous, or alias-only evidence fail closed. Valid background evidence is retained but publishes no current managed-child product surface.
- Every structural identity has a literal producer/internal/official/global/sync/EventTable/read/import/persistence/custom/C# manifest row or an explicit `not-applicable` cell. Permission/question are non-synchronized and have no sync/EventTable path.
- Controls retain one flat virtualized timeline and current visible behavior; exact L1–L5 limits remain; all old transcript/incident machinery is deleted.

## Blockers

- **None for targeted V9 verification.**
- Implementation remains suspended until V9 receives a clean targeted result and the user later gives an explicit implementation prompt.
- Executable, generated-output, selected-sidecar, rendered Avalonia, and Windows-native evidence remains implementation-phase proof, not planning evidence.

Human decisions: none.

## Lineage and Finding Dispositions

V0 initial; V1 `P1-CB-01`–`07`; V2 `P1-CB-08`–`10`; V3 `P1-V3-01/02`; V4 `P1-V4-01/02`; V5 `P1-V5-01/02`; V6 `P1-V6-01/02`; V7 `P1-V7-01/02`; V8 `P1-V8-01/02`; V9 this candidate. Every earlier plan file is immutable.

V8 remediation evidence sessions:

- child-authority oracle: `session-id-0090`;
- identity-manifest oracle: `session-id-0089`.

| Finding | Disposition | V9 direct repair |
| --- | --- | --- |
| `P1-V8-01` incomplete child authority fingerprint | accepted; `current-proof-gap`; direct repair | exact producer grammar; distinct structural/navigation, invocation, event, operator, and receipt planes; four multiplicities; candidate/lifecycle epochs; stable invocation lineage |
| `P1-V8-02` inaccurate/non-literal identity manifest | accepted; `current-proof-gap`; direct repair | literal boundary templates and rows; canonical Task/TaskOrigin spellings; non-sync permission/question; `partID`/`callID` separation; exact adapter, persistence, compact, and C# semantics |

No new architecture is admitted. V9 completes the producer-to-consumer model already required by Candidate B. Simpler no-change/delete routes cannot satisfy current managed-child behavior or the manifest acceptance rule; an affected-path blocker is unnecessary because source evidence establishes the direct repair.

## Goal, Scope, Assumptions, and Acceptance

After a later explicit implementation request, implement clean Candidate B: ordinary bodies only; transactional metadata index; exact replay/continuation classifier; bounded catalog targeting; compact notifications plus authoritative typed reads; complete active/managed-child/revert/demand/snapshot convergence; one virtualized Controls timeline; complete failed-code deletion; exhaustive deterministic and current-sidecar proof.

Included: selected current-RID custom sidecar; EventV2/internal/official/custom adapters; history/replay/warp; active and managed-child routes; catalog/neighborhood/page/get/import; Core/Runtime/Controls; generated SDK/OpenAPI agreement; sample/tool/docs/tests/local handoff.

Excluded: implementation during max-confidence; durable disconnect replay; V2 body architecture; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; legacy compatibility/migration; background managed-child publication; new UI chrome/icons; LLM-judged tests.

Supported/provisional envelope: one EventV2/import writer; one Runtime owner per session; one compact topology; selected version-locked custom sidecar; V1 cursor opaque; official contracts preserved; logical/part revert, noReply, child reuse/routing, fork/import/delete/update/snapshot supported; repo-owned preview contracts may be cleanly replaced; exact source identity is trusted only after schema validation.

Acceptance remains the complete V8 set and now explicitly includes:

1. sole ordinary-body authority and restart-safe transactional compact-region index;
2. gapless physical partition plus exact replay/continuation/Working/final classifier;
3. exact one-cut page/get, catalog target, bounded neighborhood, and uncapped total demand;
4. separate internal `.2`, official V1/`.1`, and fixed compact event contracts;
5. total active/nonresident/revert/managed-child/compaction/snapshot/lifecycle convergence;
6. exact producer-backed managed-child authority, generation, stale-work rejection, event lineage, and receipt semantics;
7. literal identity manifest with generated agreement and transactional rejection;
8. flat virtualized Controls behavior, total old-path deletion, exact limits, and full proof routes.

No executable proof exists.

## Stable Candidate B Architecture

### Region, index, and classifier

`compaction_region` stores marker/start ordered keys, physical/semantic counts, summary ID, and preview under primary, marker-order, and start-order indexes. The same idempotent projector runs transactionally after synchronized message/part writes/removals and during replay; import validates, inserts, and derives atomically. There is no startup scan/rebuild, lease, body, ordinal, predecessor, cursor, or revision state.

Gapless marker partitions plus the first ignored replay/continuation owner/source envelope feed one shared classifier. Preserve ordinary messages, canonical replay, assistants, Working/final, and zero-part rows; suppress raw protocol and duplicate replay rows; alias replay children; reject contradiction; validate counts and predecessor once. Structural invalidation passes the earliest start to the successor or makes it the current tail.

### Catalog target and APIs

Internal `.2` full message/part mutations carry a validated owner-message `(messageID,timeCreated)` `catalogTarget`, captured from the preimage for removals. Body, index, and event commit together. Main catalog pages contain 100 descriptors with no total cap. A descriptor returns exact ordered keys, opaque end cursor, counts, summary ID/time, and preview. Neighborhood by explicit anchor returns the authoritative zero-to-three predecessor/pivot/successor span. Runtime tickets, invalidates, and replaces only that span; there is no repage, retry, repair, or cursor decode.

### Event projection

- Internal EventV2/EventTable `.2`: full facts plus internal target/preimage additions.
- Official default event/global: exact current V1 full shape.
- Official synchronized egress: exact current `.1` shape and version.
- Workspace live/history/replay/warp `.1→.2`: family-specific transactional enrichment; missing target/preimage rejects the transaction.
- Fixed `/global/event/opencode-avalonia` and `/event/opencode-avalonia?sessionID=...`: compact only; no sync envelope, capability negotiation, polling, retry, fallback, or body-bearing alternate route.

Compact manifest: message/part update emits identities plus target then one exact GET; removal emits tombstone plus targeted neighborhood reconciliation; delta is bounded/preframed; session mutation emits transition identities plus exact session GET; compacted emits catalog signal; status/idle/error/control use fixed compact shapes; diff uses typed GET; todo is bounded L5; permission/question use edge plus authoritative aggregate; managed children use the authority contract below. Old reconciled/incident families are deleted.

### Typed reads, coordinator, Controls, and snapshot

Typed L2 reads cover message page/get/noReply, catalog, neighborhood, active/child session/message/page, `/children`, diff, and permission/question aggregates. Every compact operation/read/response is ticketed and journaled by one coordinator with tombstones, completions, aliases, catalog, normal/region demand, revert, child authority, snapshots, lifecycle, and drain. Baseline subscribes first, then hydrates the active session, children, catalog, and current seam. Controls use one stable-key virtualizing `ItemsRepeater`/`StackLayout` timeline and preserve compact/replay/Working/final/predecessor/copy-only/focus/anchor/one-open behavior. Snapshot contains no body, cursor, demand, or revision payload and hydrates one coordinator baseline.

## Total Managed-Child Authority Contract

### Exact producer grammar

| Fact | Canonical producer path | Exact source behavior |
| --- | --- | --- |
| Task call | `message.parts[].callID` | distinct from `part.id`; string call identity |
| Task status | `message.parts[].state.status` | only `pending`, `running`, `completed`, `error` |
| parent agent | `message.parts[].state.input.subagent_type` | required Task parameter; exact agent lookup |
| supplied child | `message.parts[].state.input.task_id` | optional string; absent/exact empty is Fresh; nonempty reaches SessionID validation |
| requested mode | `message.parts[].state.input.background` | optional boolean; `true` requests background |
| metadata parent | `message.parts[].state.metadata.parentSessionId` | SessionID |
| metadata child | `message.parts[].state.metadata.sessionId` | SessionID; no selected-producer `childSessionId` alias |
| metadata turn | `message.parts[].state.metadata.childTurnMessageId` | MessageID |
| metadata mode | `message.parts[].state.metadata.background` | present `true` only for background output |
| child ID/parent | `session.id`, `session.parentID` | exact selected session schema |
| origin | `session.metadata.taskOrigin` | exact metadata container |
| origin fields | `.parentSessionId`, `.sourceMessageId`, `.toolCallId`, `.childSessionId`, `.childTurnMessageId`, `.agent`, `.background` | source-proven spellings; background is optional boolean |
| child turn | child user `message.info.id`; assistant `message.info.parentID` | MessageID boundary; assistant belongs to the exact child turn only when parentID matches |

Source anchors: `upstream/opencode/packages/opencode/src/tool/task.ts:43-61,80-105,123-159,185-227,278-355`; `upstream/opencode/packages/core/src/v1/session.ts:250-315`; `upstream/opencode/packages/opencode/src/session/session.ts:215-232`; `upstream/opencode/packages/core/src/session/schema.ts:10-23`.

Unsupported producer aliases never create authority: top-level `part.input`/`part.metadata`; `taskId`/`taskID`; `subagentType`; parent input `agent`; metadata `sessionID`, `childSessionId`, `childSessionID`, `parentSessionID`, `parentID`, `parentId`, `childTurnMessageID`, or `foreground`; session object `sessionID`/`sessionId` or parent aliases; `task_origin`; TaskOrigin `subagentType`/`subagent_type`; source/call/child/turn `...ID` variants; synthesized `general`; status `cancelled`/`canceled`; unknown status→Pending; and any case-insensitive property match. An explicit official adapter mapping is a separate manifest transform, never a loose producer alias.

### Structural key, binding, invocation, and event lineage

```text
S = (parentSessionId, sourceMessageId, toolCallId)
B = (S, childSessionId, executionMode)
T = (B, childTurnMessageId)                 // only when exact turn evidence exists
L = (parent Task candidate incarnation,
     S, Fresh, childSessionId,
     childTurnMessageId when available)     // stable invocation-event lineage
```

`S` is the stable parent Task-call key. `B` is a resolved structural binding. `T` is an exact invocation boundary, not assumed merely because `B` exists. `L` is stable across transient authority disappearance/restoration for the same producer invocation and is never replaced by `ChildBindingGeneration`.

### Total evidence states and task-input classification

Every canonical field is held as:

```text
Evidence<T> = Unknown | Absent | Valid(T) | Malformed | Ambiguous | UnsupportedAlias
```

- `Unknown`: canonical container/read has not completed; publish nothing.
- `Absent`: canonical container is loaded and the optional canonical field is absent.
- `Valid`: preserve exact code units and provenance.
- `Malformed`: wrong type, invalid prefix/schema, empty required identity, all-whitespace required identity, or bound breach.
- `Ambiguous`: duplicate canonical properties, duplicate case variants, competing containers, or competing candidates, even if decoded values are equal.
- `UnsupportedAlias`: retain only as rejection evidence; never promote it to canonical authority.

```text
TaskInputClass = Unknown | Fresh | Supplied | Malformed | Ambiguous
```

Derivation is total:

1. canonical `state.input` unresolved → `Unknown`;
2. loaded non-object/missing required ToolState input → `Malformed`;
3. canonical `task_id` absent or exact `""` → `Fresh`;
4. nonempty canonical SessionID within the identity bound → `Supplied`;
5. whitespace-only, invalid-prefix, wrong-type, or over-bound → `Malformed`;
6. duplicate canonical or competing canonical source → `Ambiguous`;
7. alias-only evidence is malformed for authority.

Never trim, case-fold, normalize, or presentation-sanitize `task_id`. A valid supplied ID that does not exist remains Supplied; if the producer creates a different child, its relation is `DifferentChild`.

### Relations and provenance

```text
SuppliedIdRelation = Unknown | NotApplicable | EqualChild | DifferentChild |
                     ChildMissing | Invalid | Ambiguous
AgentOutcome        = Pending | ExactMatch | ParentOnly | OriginOnly |
                     BothAbsent | Mismatch | Invalid | Ambiguous
ModeOutcome         = Pending | ForegroundMatch | BackgroundMatch |
                     Mismatch | Invalid | Ambiguous
FieldRelation       = Unknown | Absent | Exact | Mismatch | Invalid | Ambiguous
```

- Fresh → `NotApplicable`.
- Supplied authorizes a structural binding only with ordinal `EqualChild`.
- Parent and origin agent values compare ordinally after independent schema validation. Exact one-sided provenance (`ParentOnly` or `OriginOnly`) is acceptable only after the other canonical source is loaded and absent. `BothAbsent` never synthesizes an agent.
- Track parent input mode, parent metadata mode, TaskOrigin mode, and current activity mode separately. Input absent/false and metadata/origin absent mean foreground; boolean true means background. Valid foreground→background promotion is a reachable fingerprint transition, not malformed data.
- TaskOrigin parent/source/call/child must agree with the current parent Task and enclosing child session. Present parent metadata must agree. Fresh may recover structural authority from exactly one origin when parent child/turn metadata is absent and noncontradictory.
- Supplied activity or receipt additionally requires nonempty exact metadata and origin turn IDs, equality between them, exactly one child user message with that ID, and assistant ownership through exact `parentID`.

### Four independent multiplicities

```text
Multiplicity = None | ExactlyOne | MultipleEquivalent | MultipleConflicting
```

The fingerprint stores each outcome, count, and stable candidate identities independently:

1. `ParentTaskPartMultiplicity` for Task parts per `S`;
2. `ChildRowMultiplicity` for `/children` rows per child SessionID;
3. `OriginClaimMultiplicity` for TaskOrigin claims per `S`;
4. `ActiveReverseChildMultiplicity` for active Task reverse claims per child SessionID.

Each relevant authority plane requires `ExactlyOne`. `MultipleEquivalent` remains ambiguous; ordering never selects a winner. Parent-routed operator authority additionally requires exact reverse-child uniqueness.

### Separate publication planes

```text
StructuralAuthority = Pending | Current | Unavailable
NavigationAuthority = Allowed | Denied
InvocationAuthority = Pending | Authorized | Unauthorized
TaskEventAuthority   = FreshAuthorized | None
OperatorAuthority    = FreshActiveUnique | None
ReceiptAuthority     = None | Acquiring | VerifiedReceiptOnly | Invalidated
```

These planes are derived separately and are all included in the fingerprint. Navigation does not imply invocation activity; invocation activity does not imply Fresh lifecycle events; receipt presentation does not imply a live route; operator ownership is stricter than Supplied invocation authority.

### Total authority fingerprint and generations

`ChildAuthorityFingerprint` is an unambiguous length-prefixed encoding of:

- `S`, structural Task candidate identity/incarnation, child-row identity/incarnation, and TaskOrigin identity/incarnation;
- strict Task status and parent source-revision fingerprint;
- input-container provenance, `TaskInputClass`, raw canonical `task_id`, and supplied relation;
- parent/origin agent evidence and outcome;
- all four mode evidence values and outcome;
- every parent metadata and TaskOrigin evidence value/relation;
- all four multiplicities, counts, and stable candidate sets;
- all six publication-plane outcomes;
- receipt authority, private receipt lineage, parent generation, receipt revision/source-revision fingerprints, classification, and invocation authorization;
- parent message/part, children snapshot, child session/origin, child turn, authority lifecycle, and event-connection epochs.

`ChildBindingGeneration` advances on any fingerprint or authority-relevant epoch change: Unknown/resolved transitions; Fresh/Supplied/malformed/ambiguous changes; raw value, relation, provenance, mode, metadata, origin, multiplicity, candidate identity, status, authority-plane, receipt, revision, or source change; same-value candidate replacement; tombstone; reconnect; reparent; delete; reset/new conversation; active-session switch; attach/detach replacement; snapshot restore; shutdown; disposal. An identical replay with identical candidate identities, values, outcomes, and epochs is a no-op.

Generation retirement under the coordinator application lane is ordered:

1. derive the complete candidate fingerprint;
2. compare fingerprint and lifecycle epochs;
3. advance generation when changed;
4. retire old session/message/page/aggregate/permission/question tickets, activity subscriptions, observations, navigation, operator routes, and acquisition work;
5. tombstone old-generation completions;
6. retain only a still-valid immutable receipt and stable invocation-event ledger;
7. hydrate the new generation;
8. publish only after that plane’s complete prerequisites resolve;
9. ignore every late old-generation event, read, initialization, acquisition, or completion.

Reparent advances/retires the previous parent exactly once and advances/hydrates the current parent exactly once, preserving the global hub’s one selected current/former subscriber fan-out. Same-parent authority replacement still performs full retirement.

### Publication outcome matrix

| Total state | Structural/navigation | Activity/receipt | Task events | Parent-routed operator |
| --- | --- | --- | --- | --- |
| unknown canonical evidence | no publication; bounded pending evidence only | none | none | none |
| Fresh exact foreground origin, acceptable agent provenance, exact required multiplicities, metadata absent or exact | current and navigable | running activity; completed receipt acquisition | start once at Running; finish once at Completed/Error for exact `L` | only while Fresh active and reverse-child multiplicity is exactly one |
| Fresh with contradictory/malformed present metadata | unavailable | none | none | none |
| Supplied + EqualChild + exact foreground structural origin | current and navigable | none until exact turn authority | none | none |
| Supplied plus exact metadata/origin/user-turn boundary | current and navigable | turn-filtered activity and completed receipt | none | none |
| Supplied DifferentChild/ChildMissing/Invalid/Ambiguous | unavailable | none | none | none |
| valid BackgroundMatch | no current managed-child product publication | none | none | none |
| mode mismatch/invalid/ambiguous | unavailable | none | none | none |
| ParentOnly or OriginOnly exact agent | proceed only as other gates allow, retaining provenance | as otherwise permitted | as otherwise permitted | as otherwise permitted |
| agents both absent/mismatch/malformed/ambiguous/alias-only | unavailable | none | none | none |
| any required multiplicity not ExactlyOne | affected plane unavailable | none | none | none |
| strict Pending | structural row may exist; no activity initialization | none | none | only if the explicit Fresh-active operator gate is satisfied |
| strict Running Fresh | navigable | live activity | start exact `L` once | Fresh active unique only |
| strict Running Supplied | navigable | exact-turn activity | none | none |
| strict Completed Fresh | navigable while current; acquire receipt | verified final summary | finish exact started `L` once | none |
| strict Error Fresh | navigable while current | no successful aggregate receipt | finish exact started `L` once | none |
| strict Completed Supplied | navigable while current | exact-turn verified receipt | none | none |
| VerifiedReceiptOnly | completed immutable presentation; empty child reference; nonnavigable | frozen final summary only | may finish only its matching prior Fresh `L`; never start | none |
| receipt invalidated | remove receipt/summary | none | none | none |
| late old generation | ignore/tombstone | none | none | none |

### Stable invocation-event lineage and receipt

- `TaskStarted` records `L` once when an exact Fresh foreground invocation first reaches Running.
- Transient disappearance/restoration or a new binding generation for the same `L` never emits another start.
- `TaskFinished` requires the exact previously started `L`; a replacement lineage sharing `S` cannot finish it.
- Supplied and background invocations never create Fresh lifecycle lineage.
- A verified receipt is completed and immutable; retains Task key, frozen presentation, final summary, exact provenance, source/revision fingerprints, parent generation, and private `L`; exposes no child session/origin/navigation reference; owns no live subscription or operator route; never starts an event; and may finish only matching `L`.
- Parent Task removal/replacement, source/revision mismatch, parent-generation change, or contradictory new exact authority invalidates the receipt. Current exact authority supersedes receipt-only presentation.
- Empty successful child summaries remain excluded absent explicit promotion.

## Boundary-Indexed Literal Identity Manifest

### Universal identity contract

Unless a row says otherwise, a structural identity is a JSON string of 1–4,096 decoded UTF-16 code units, preserves exact code units, and compares ordinally. Do not trim, case-fold, Unicode-normalize, whitespace-fold, strip controls, truncate, or reuse presentation normalization. Empty/all-whitespace required identities, wrong types, null, malformed prefixes, over-bound values, duplicate canonical properties, duplicate case variants, and canonical-plus-alias ambiguity reject the whole affected operation. Prefixes/schemas: Event `evt_`; Session `ses`; Message `msg`; Part `prt`; Permission `per`; Question `que`; Workspace `wrk`; project uses `Project.ID`; call/agent/directory use their owning schema. Candidate B validates at production, ingress, import, replay, persistence, custom projection, and C# decode and rolls back the transaction with no partial body/index/event state.

`task_id` is the sole exception to the nonempty rule: absent or exact empty means Fresh; nonempty must be a valid bounded SessionID. Cursor remains a separate opaque contract: canonical base64url `{id,time}`, at most 32,792 ASCII bytes/units, bounded ID, safe nonnegative milliseconds; Runtime never decodes it.

### Boundary notation and templates

| Code | Literal boundary |
| --- | --- |
| `P` | producer object/property |
| `I` | internal EventV2 `.2` `data` path |
| `O` | official `/event` `properties` path |
| `G` | global `payload.properties` path |
| `S` | global synchronized `payload.syncEvent.data` path |
| `E` | `EventTable` row/data path |
| `A` | authoritative aggregate/exact read/import/replay path |
| `D` | body/session/event persistence path |
| `K` | fixed OpenCodeAvalonia compact path |
| `.NET` | exact C# DTO/consumer property |

For synchronized Task-part row suffix `x`, the exact expansion is:

```text
P part.x
I data.part.x
O properties.part.x
G payload.properties.part.x
S payload.syncEvent.data.part.x
E EventTable.data.part.x
A page response[].parts[].x | exact GET response.parts[].x |
  import exportData.messages[].parts[].x
D PartTable.data.x unless separately columnized
K body field omitted from compact notification; exact GET restores response.parts[].x
```

For synchronized TaskOrigin suffix `x`, the exact expansion is:

```text
P childSession.metadata.taskOrigin.x
I data.info.metadata.taskOrigin.x
O properties.info.metadata.taskOrigin.x
G payload.properties.info.metadata.taskOrigin.x
S payload.syncEvent.data.info.metadata.taskOrigin.x
E EventTable.data.info.metadata.taskOrigin.x
A session GET response.metadata.taskOrigin.x | children response[].metadata.taskOrigin.x |
  import exportData.info.metadata.taskOrigin.x
D SessionTable.metadata.taskOrigin.x
K body field omitted from compact notification; exact session GET restores it
```

Templates are literal path expansion rules, not conceptual categories. Generated checks materialize and compare every expanded row.

### Core event/session/message/part rows

| Semantic row | Literal boundary paths and required behavior |
| --- | --- |
| event ID | P/I `event.id`/`EventV2.Payload.id`; O `id`; G `payload.id`; S outer `payload.id` and nested `payload.syncEvent.id`; E `EventTable.id`; A `/sync/history[].id`, `/sync/replay.events[].id`; D event primary key; K per-session `id`, global `payload.id`; .NET `OpenCodeGlobalEventDelivery.EventId`. Repair current producer omission and require outer/nested sync IDs ordinally equal. |
| synchronized session aggregate | P event `sessionID`; I `data.sessionID`; O `properties.sessionID`; G `payload.properties.sessionID`; S `.data.sessionID` and `payload.syncEvent.aggregateID`; E `EventTable.data.sessionID` and `EventTable.aggregate_id`; A history/replay data+aggregate; D `SessionTable.id`; K `properties.sessionID`; .NET compact `SessionId`. All equal. |
| session record ID | P `Session.Info.id`; I `data.info.id`; O `properties.info.id`; G `payload.properties.info.id`; S/E corresponding `.info.id`; A session GET `response.id`, children `response[].id`, import `exportData.info.id`; D `SessionTable.id`; K `properties.sessionID` or child transition `childSessionID`; .NET `OpenCodeSessionReference.SessionId`. |
| current session parent | P `Session.Info.parentID`; I `data.info.parentID`; O `properties.info.parentID`; G/S/E corresponding `.info.parentID`; A GET `response.parentID`, children `response[].parentID`, import `exportData.info.parentID`; D `SessionTable.parent_id`; K `properties.parentSessionID`; .NET `OpenCodeSessionReference.ParentSessionId`. `parentID→parentSessionID` is a declared name transform only. |
| previous session parent | P preimage `priorSession.parentID`; I/E internal `.2` `data.previousParentSessionID`; O/G/S omitted; A internal `.2` replay or transactional preimage derivation; D event history only; K `properties.previousParentSessionID`; .NET `OpenCodeSessionParentTransition.PreviousParentSessionId`. Reject camel-`Id`/old-parent aliases. |
| message ID | updated P/I/O/G/S/E `info.id` under each message-update container; removed P `messageID`, then `data.messageID`/`properties.messageID`/global/sync/EventTable equivalents; A page `response[].info.id`, exact GET `response.info.id`, import `exportData.messages[].info.id`; D `MessageTable.id`; K `properties.messageID`; .NET `OpenCodeMessage.Id`. |
| message owner session | P nested `info.sessionID` plus outer event `sessionID`; I/O/G/S/E nested and outer exact copies; A page/GET/import `info.sessionID`; D `MessageTable.session_id`; K `properties.sessionID`; .NET exact wire `SessionId`. Nested and outer values must agree. |
| assistant parent message | P `info.parentID`; I/O/G/S/E corresponding nested path; A page/GET/import `info.parentID`; D `MessageTable.data.parentID`; K omitted then exact GET; .NET `OpenCodeMessageMetadata.ParentMessageId`. |
| part ID | updated P `part.id`, I `data.part.id`, O `properties.part.id`, G/S/E corresponding; removed P `partID`, then `data.partID`/official/global/sync/EventTable equivalents; A page `response[].parts[].id`, GET `response.parts[].id`, import parts `[].id`; D `PartTable.id`; K `properties.partID`; .NET exact wire `PartId`. |
| part owner session | P `part.sessionID`; I/O/G/S/E nested plus outer `sessionID`; A page/GET/import `parts[].sessionID`; D `PartTable.session_id`; K `properties.sessionID`; .NET exact wire `SessionId`. All copies equal. |
| part owner message | P `part.messageID`; I/O/G/S/E corresponding nested path; A page/GET/import `parts[].messageID`; D `PartTable.message_id`; K `properties.messageID`; .NET exact wire `MessageId`. |

`part.id→partID` is an explicit boundary-name transform; it never authorizes a tool call. The manual Task plugin before/after hooks currently pass `part.id` as `callID`; implementation must directly repair both to pass `part.callID`, matching the plugin contract and normal execution path.

### Canonical Task rows

All rows use the exact Task-part expansion above.

| Semantic row | Exact suffix | Schema/equality/.NET | Rejected authority spellings |
| --- | --- | --- | --- |
| Task tool call | `callID` | bounded nonblank call identity; .NET `OpenCodeTaskInputFacts`/wire `CallId`/`OpenCodeSessionBoundTaskKey.ToolCallId`; equals origin `toolCallId` | `callId`, `toolCallId`, `toolCallID`, `partID`, `part.id` |
| supplied child | `state.input.task_id` | absent/exact empty Fresh, else SessionID; .NET exact `OpenCodeTaskInputFacts.TaskId`; equals origin child and metadata `sessionId` for Supplied | `taskId`, `taskID`, case variants, top-level `part.input`, metadata `task_id` |
| parent agent | `state.input.subagent_type` | exact registered agent; .NET `OpenCodeTaskInputFacts.SubagentType`; ordinal against origin `.agent` | `subagentType`, `agent`, case variants |
| metadata parent | `state.metadata.parentSessionId` | SessionID; .NET `OpenCodeTaskMetadataFacts.ParentSessionId`; equals active parent/origin | `parentSessionID`, `parentID`, `parentId` |
| metadata child | `state.metadata.sessionId` | SessionID; .NET `OpenCodeTaskMetadataFacts.ChildSessionId`; equals child/origin | `sessionID`, `childSessionId`, `childSessionID`, `jobId` |
| metadata turn | `state.metadata.childTurnMessageId` | MessageID; .NET `OpenCodeTaskMetadataFacts.ChildTurnMessageId`; equals origin turn | `childTurnMessageID`, `turnMessageId`, `messageID` |
| requested/result mode | `state.input.background`, `state.metadata.background` | boolean, explicitly non-identity; absent/false foreground, true background; .NET exact boolean facts | null/string/number, `foreground`, conflicting duplicate |

Task details in generated SDK remain generic records, so generated branded-schema walking is supplemental; the manifest rows and exact typed C# facts are mandatory. `OpenCodeToolPresentationFacts` may display a resolved value but cannot store or compare authority.

### TaskOrigin rows

All identity rows use the exact TaskOrigin expansion above.

| Semantic row | Exact suffix | Schema/equality/.NET | Rejected authority spellings |
| --- | --- | --- | --- |
| origin parent | `parentSessionId` | SessionID; .NET `OpenCodeTaskOrigin.ParentSessionId`; equals current parent/session parent/metadata parent | `parentSessionID`, `parentID`, `parentId` |
| origin source | `sourceMessageId` | MessageID; .NET `.SourceMessageId`; equals exact parent Task message | `sourceMessageID`, `messageID`, top-level child source fields |
| origin call | `toolCallId` | call identity; .NET `.ToolCallId`; equals `part.callID` | `toolCallID`, `callID`, `partID`, `part.id` |
| origin child | `childSessionId` | SessionID; .NET `.ChildSessionId`; equals enclosing child, metadata `sessionId`, supplied ID when supplied | `childSessionID`, `sessionId`, `sessionID`, `jobId` |
| origin turn | `childTurnMessageId` | MessageID; .NET `.ChildTurnMessageId`; equals metadata turn and child user boundary | `childTurnMessageID`, `messageID` |
| origin agent | `agent` | exact registered agent; .NET `.Agent`; ordinal against input `subagent_type` | `subagentType`, `subagent_type`, case-normalized substitutes |
| origin mode | `background` | boolean non-identity; absent false, true valid background; .NET `.Background` | nonboolean or duplicate/conflicting value |

`taskOrigin.model`, titles, descriptions, output, and Task `jobId` are explicit non-authority fields. Valid `background:true` must decode as valid background evidence even though current publication remains denied.

### Permission rows — sync/EventTable/import/replay are `not-applicable`

| Semantic row | P/I/O/G | Aggregate/operation | K/.NET | Transform/rejection |
| --- | --- | --- | --- | --- |
| request | P `permission.id`; I `data.id`; O `properties.id`; G `payload.properties.id` | `/permission[].id`; reply route `:requestID` | asked `properties.id`; replied `properties.requestID`; .NET request/decision `RequestId` | asked `id→requestID` only at reply; reject `requestId`, `permissionID`, wrong event-family spelling |
| session | P `permission.sessionID`; I/O/G corresponding `sessionID` | `/permission[].sessionID` | K `properties.sessionID`; .NET `SessionId` | reject `sessionId` |
| tool message | P `permission.tool.messageID`; I/O/G corresponding `tool.messageID` | `/permission[].tool.messageID` | K `properties.tool.messageID`; .NET `MessageId` | MessageID; reject `messageId` |
| tool call | P `permission.tool.callID`; I/O/G corresponding `tool.callID` | `/permission[].tool.callID` | K `properties.tool.callID`; .NET `ToolCallId` | call identity; reject `callId`, `toolCallId`, `partID` |

### Question rows — sync/EventTable/import/replay are `not-applicable`

| Semantic row | P/I/O/G | Aggregate/operation | K/.NET | Transform/rejection |
| --- | --- | --- | --- | --- |
| request | P `question.id`; I `data.id`; O `properties.id`; G `payload.properties.id` | `/question[].id`; reply/reject route `:requestID` | asked `properties.id`; replied/rejected `properties.requestID`; .NET request/response `RequestId` | asked `id→requestID` only at terminal operation; reject wrong spelling |
| session | P `question.sessionID`; I/O/G corresponding `sessionID` | `/question[].sessionID` | K `properties.sessionID`; .NET `SessionId` | reject `sessionId` |
| tool message | P `question.tool.messageID`; I/O/G corresponding `tool.messageID` | `/question[].tool.messageID` | K `properties.tool.messageID`; .NET `MessageId` | MessageID; reject `messageId` |
| tool call | P `question.tool.callID`; I/O/G corresponding `tool.callID` | `/question[].tool.callID` | K `properties.tool.callID`; .NET `ToolCallId` | call identity; reject `callId`, `toolCallId`, `partID` |

Current generic C# `requestID ?? id` parsing must become event-family-specific. Permission/question terminal edges reconcile with authoritative aggregates but never create sync/EventTable expectations.

### Catalog target, descriptor, neighborhood, and protocol rows

| Semantic row | Literal paths | Contract |
| --- | --- | --- |
| mutation catalog owner | P captured `catalogTarget.messageID`; I/E internal `.2` `data.catalogTarget.messageID`; O/G/S omitted; A internal history/replay or transactionally derived official `.1` preimage; D validate against `MessageTable.id`+time; K `properties.catalogTarget.messageID`; .NET `OpenCodeCatalogTarget.MessageId` | MessageID; part events target owning message; reject snake/case aliases, part/call substitution |
| catalog target time | `catalogTarget.timeCreated` at P/I/E/K/.NET | safe nonnegative integer milliseconds; non-identity; reject strings, negative/fractional, `time`, `created`, `time_created` |
| descriptor marker | response `items[].markerID`; D `compaction_region.marker_id`; .NET `OpenCodeCompactionDescriptor.MarkerId` | MessageID; reject `markerId` wire alias |
| descriptor start | `items[].startMessageID`; D `start_message_id`; .NET `.StartMessageId` | MessageID; reject `startMessageId`, old tail aliases |
| descriptor summary | `items[].summaryMessageID`; D `summary_message_id`; .NET `.SummaryMessageId` | MessageID; reject `summaryMessageId` |
| neighborhood anchor | request query `anchor_message_id`; response `anchor.messageID`; .NET request/response `.AnchorMessageId` | MessageID; reject camel query and response aliases |
| neighborhood pivot | response `pivot.markerID`; .NET `.PivotMarkerId` | MessageID; reject `pivotMarkerID`, `markerId` |
| invalidations | response `invalidationMarkerIDs[]`; .NET `.InvalidationMarkerIds[]` | unique MessageIDs; reject lowercase-`Ids`, blanks, duplicates, part IDs |
| compaction owner | `part.metadata.compaction_owner_message_id` through Task-part boundaries; D `PartTable.data.metadata...`; K omitted+GET; .NET `OpenCodeTextMessagePart.CompactionOwnerMessageId` | MessageID; required new source field |
| replay source | `part.metadata.compaction_replay_source_message_id` through Task-part boundaries; same D/K; .NET `.CompactionReplaySourceMessageId` | MessageID; never fall back to distinct `source_message_id` |

`catalogTarget` and `previousParentSessionID` are exact proposed Candidate B fields; no current source implementation is claimed. Their literal paths are fixed here before implementation.

### Custom route and child-transition rows

| Semantic row | Exact path | Contract |
| --- | --- | --- |
| directory | P `event.location.directory`; K global envelope `directory`; per-session route/header owns it; .NET `OpenCodeGlobalEventDelivery.Directory` | validate/canonicalize once under `AbsolutePath`, then preserve/compare captured value ordinally |
| project | P `event.location.project.id`; K global envelope `project`; .NET custom project identity | `Project.ID`; reject `projectID`/`projectId` |
| workspace | P `event.location.workspaceID`; K global envelope `workspace`; .NET custom workspace identity | WorkspaceID; optional only without workspace; reject envelope aliases |
| child transition | custom type `session.child.transition`; K `properties.childSessionID`, optional `.previousParentSessionID`, optional `.parentSessionID`; global under `payload.properties`; .NET `OpenCodeSessionChildTransition` | SessionIDs; reparent has distinct previous/current; detach/delete may omit current; same-parent authority replacement may carry equal parent values while separate generation advances |

### Exact compact mutation properties

```text
message.updated / message.removed:
  sessionID, messageID, catalogTarget.messageID, catalogTarget.timeCreated

message.part.updated / message.part.removed:
  sessionID, messageID, partID,
  catalogTarget.messageID, catalogTarget.timeCreated

session.created / session.updated / session.deleted:
  sessionID, previousParentSessionID?, parentSessionID?
```

Compact updates contain no Task/session/message/part body and register exactly one authoritative GET. Removals install tombstones before targeted reconciliation. No full repage, polling, retry, fallback, or body-bearing alternate event path exists.

### Explicit non-identities and boundary behavior

Non-identities recorded in the generated manifest: three `background` booleans; `catalogTarget.timeCreated`; EventV2 `type`, `seq`, `version`; Task/TaskOrigin model; Task `jobId`; titles/descriptions/output; opaque cursor.

| Transition | Preserve/transform/omit/reject rule |
| --- | --- |
| producer→internal `.2` | preserve exact values; add only validated internal facts |
| internal `.2`→official full V1 | preserve official fields; omit target/previous-parent additions |
| internal `.2`→official sync `.1` | preserve exact current `.1`; omit internal-only fields |
| official `.1` ingress→internal `.2` | validate official fields and transactionally derive target/preimage |
| internal `.2`→EventTable | persist complete `.2` only for synchronized families |
| EventTable→replay/projector | exact decode; reject ID/type/data divergence |
| internal `.2`→custom compact | only declared field-name transforms; bodies omitted |
| compact→Runtime | strict identities, ticket, then exact GET or tombstone reconciliation |
| aggregate/import→persistence | validate every nested identity before commit; rollback all on breach |
| JSON→C# | exact case-sensitive typed facts; no aliases except declared boundary transforms |
| identity→presentation | one-way copy after authority resolution; no normalized value returns to authority |

Generated manifest tuple:

```text
(semanticName, producerPath, internalEventV2DataPath,
 officialPropertiesPath, globalPayloadPropertiesPath,
 syncEventDataPath, eventTableDataPath, aggregateOrImportPath,
 persistencePath, customCompactPath, csharpDtoPath,
 owningSchema, aliases, requiredBound, equality, behavior)
```

Mechanical checks enumerate TS producers/schemas, EventV2 registry and sync keys, official/custom OpenAPI and generated SDK, EventTable/body mappings, import/replay, and C# DTO/literal JSON references. Any unclassified live path, stale manifest row, unsupported alias, or sync/EventTable claim for a non-synchronized family fails deterministic source-policy validation.

## Adopted Decisions and Limits

| ID | State | Kind and choice | Ownership/contract | Boundary/breach, reversibility, and proof |
| --- | --- | --- | --- | --- |
| `D-V9-01` | planned | identity limit/equality: 1–4,096 decoded UTF-16 units, exact preservation, ordinal equality, owning schema | controlled TS/C# ingress; V7 reviewed Candidate B contract | 1/4,096 accepted, 4,097 rejected; no truncation/partial commit; preview-stage reversible; EC-54/61/62 |
| `D-V9-02` | planned | canonical Task/TaskOrigin spellings in the manifest | selected producer and official boundary independently classified | unsupported spellings reject authority; direct controlled breaking cleanup; EC-60/63 |
| `D-V9-03` | planned | five publication planes plus four multiplicities | universal coordinator; current child behavior | any unresolved/duplicate relevant evidence fails only affected authority plane; EC-55/56 |
| `D-V9-04` | planned | generation uses total fingerprint/lifecycle epochs; stable `L` owns once-only events | coordinator and Controls lifecycle | changed evidence retires before hydration; identical replay no-op; late work ignored; EC-57/58 |
| `D-V9-05` | planned | valid background evidence, no current managed-child publication | upstream supports mode; current OCA product excludes it | visible result is no navigation/activity/receipt/event/operator ownership; reversible only by explicit product promotion; EC-55/57 |
| `D-V9-06` | planned | internal `.2`/official V1+`.1`/custom compact projection split | external official contract preserved; internal/custom controlled | missing preimage rejects transaction; no fallback; EC-64/65/66 |
| `D-V9-07` | planned | `session.child.transition` exact compact operation | controlled custom route; official session events remain separately preserved | exact transition/fan-out semantics; cold baseline is `/children`+session/message typed reads; EC-57/66 |
| `D-V9-08` | planned | receipt carries private `L` and no child reference | Runtime/Controls current completion behavior | immutable/nonlive; invalidated on exact authority/source mismatch; EC-58/59 |
| `L1` | planned | catalog page: 100 descriptors, no total cap | controlled sidecar/Runtime; retained reviewed limit | page boundary only; demand continues until cursor end; breach uses protocol rejection |
| `L2` | planned | body/metadata profile: 83,886,080 bytes; 80,000,000 units; combined 201,326,592; depth 64; 4m tokens; 1.5m nodes; exclusive 30s | typed reads; retained reviewed limit | conjunctive; whole response rejected once, no partial/retry/failover |
| `L3` | planned | summary preview 512 UTF-16 units | metadata index/UI preview | accept through 512; deterministic truncate only this explicitly lossy preview, never identity/body authority |
| `L4` | planned | one expanded descriptor/control | Controls | second expansion closes/replaces first; no extra list/card/scroller |
| `L5` | planned | compact event uses L2 data profile plus line 83,890,176, identity 4,096, exclusive 30s | custom event route | complete event required before deadline; reject once; no partial/retry/failover |

Designed protocol/recovery routes, not defect fallbacks:

- compact notification plus exact typed GET is the primary compact protocol;
- cold baseline subscribes first then uses catalog, `/children`, session, and exact message reads;
- official V1/`.1` remains a preserved external/coequal contract, never a compact-route fallback;
- receipt-only is an immutable completion presentation, not live-route recovery;
- no alternate retry, polling, stale cache, static archive, or body-event path is adopted.

Reviewer decision candidates from both V8 receipts are adopted as `D-V9-01`–`08`; none is blocked or silently retained. Legacy alias compatibility and background publication are rejected as current obligations and recorded only under Expansion Options.

## Deterministic Proof Matrix

Retain EC-01–EC-53 from the reviewed baseline and replace/extend V8’s incomplete rows with:

| ID | Required deterministic proof |
| --- | --- |
| `EC-54` | exact Task input/status evidence states: unresolved, missing, exact empty, whitespace, invalid/valid/nonexistent supplied IDs, wrong type, 4,096/4,097, duplicates, alias-only/canonical+alias, no trim/case-fold, only four statuses |
| `EC-55` | parent/origin agent provenance, foreground/background/mismatch, metadata absence/exact/contradiction, supplied child/turn relations, and separate navigation/activity/event/operator/receipt outcomes |
| `EC-56` | all four multiplicities at none/one/equivalent/conflicting, order reversal, `1→2→1`, stable candidate sets, and stale retired completion |
| `EC-57` | every fingerprint/epoch transition, same-value candidate replacement, no-op replay, valid→invalid→valid, foreground→background, Fresh→Supplied pending activity, receipt transitions, reconnect, exact-once reparent, teardown, and all late reads/events/acquisitions |
| `EC-58` | invocation lineage: Fresh Pending no start; Running one start; transient loss/restoration no duplicate; exact finish once; replacement lineage cannot close old start; receipt cannot start; Supplied/background no lifecycle events |
| `EC-59` | Supplied exact-turn user boundary and assistant ownership; old-turn exclusion; conflict retirement; pre/post origin and parent/source recheck; receipt no child reference; receipt replacement/eviction |
| `EC-60` | canonical Task/TaskOrigin paths, strict unsupported-alias inventory, presentation/authority split, background true valid decode, strict C# typed facts |
| `EC-61` | generated tuple agreement across TS producers/schemas, EventV2 registry, official/custom OpenAPI/SDK, EventTable/body mappings, import/replay, and C# DTO/property references; fail unclassified/stale rows |
| `EC-62` | every structural schema at 1/4,096/4,097 UTF-16 units, surrogate crossing, empty/whitespace/null/wrong type/prefix, duplicates/case variants, canonical+alias, Unicode lookalikes, preserved leading/trailing code units |
| `EC-63` | producer writes only canonical Task/Origin spellings; IDs agree across parent/origin/child/turn; plugin hooks receive `part.callID`; fixtures with `part.id != part.callID` cannot cross-authorize |
| `EC-64` | internal `.2`, official event/global V1, official sync `.1`, transactional `.1→.2`, exact outer/nested sync event ID equality, compact-only custom, and no permission/question sync/EventTable rows |
| `EC-65` | persistence/import/replay rejects nested type/prefix/bound/owner/alias/target/aggregate/divergence errors with no partial Session/Message/Part/Event/sequence/region/projector/published effects |
| `EC-66` | compact IDs+target and body omission; exactly one GET ticket; exact response identity; stale completion rejection; tombstone before removal reconciliation; exact session transition fan-out; no repage/retry/fallback |
| `EC-67` | permission/question asked/replied/rejected exact `id↔requestID`, session/message/call identities, alias/duplicate rejection, exact child ownership, aggregate reconciliation, and no sync/EventTable expectation |
| `EC-68` | C# exact case-sensitive DTOs, no normalization/trimming/truncation, malformed-present not absent, generation retirement before replacement, receipt-only cannot regain navigation/routing |
| `EC-69` | regenerated schemas plus selected-current-RID sidecar Fresh/Supplied/background, compact-event, import/replay, reconnect, receipt, and permission/question routing proof |

Later write-capable validation must run focused deterministic tests, generated/OpenAPI checks, parent build, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`, every matching slow risk group through `bash scripts/run-slow-tests-with-sidecar.sh`, current-RID exact-sidecar proof, rendered Avalonia proof, and operator-owned Windows-native proof where required. Source/fake-server proof is supplemental only. No timing guesses, retries, LLM judgment, or WSL-to-Windows interop.

## Deletion, Preservation, UI, and Implementation Handoff

Delete every old transcript window/index/lease/range/turn/retry/stale/static-owner/archive API, source, test, generated surface, and dedicated compaction-incident diagnostic. Also remove controlled permissive Task/TaskOrigin/session aliases, normalized authority comparisons, unknown-status defaults, background-true parse rejection, generic permission/question ID fallback, plugin `part.id` call substitution, sync outer-ID omission, and replay-source fallback.

Preserve official V1/.1 through explicit adapters; generic diagnostics/safety and unrelated child-task limits/actions; current dense Button/`+`/`-` pointer/keyboard/automation/focus/anchor/one-open affordances; historical plans. No new visible chrome or iconography is planned.

Update generated schemas/manifests, task-activity and control contracts, architecture current state, transcript/sidecar/test/provenance docs, DebugHost and Zellij host controlled callers, and generalized drain references in the same implementation unit. No compatibility shim or migration is planned for repo-owned preview APIs.

Dependency-safe implementation sequence:

1. add failing generated manifest, authority, EC, and selected-sidecar gates;
2. implement strict identity/Task/TaskOrigin schemas and direct adjacent producer repairs;
3. implement index/classifier/catalog APIs and transactional `.1→.2` enrichment;
4. implement official adapters, EventTable replay, custom compact streams, and exact parent fan-out;
5. replace Core wire/authority contracts and all controlled callers with exact typed facts;
6. implement universal coordinator, total child authority, stable event lineage, receipts, demand, revert, snapshot, and drain;
7. retain one flat virtualized Controls timeline and existing affordances;
8. delete all superseded paths and aliases;
9. regenerate and run focused/build/fast/slow/current-sidecar/docs/Avalonia/Windows proof as applicable;
10. create clean local upstream and parent handoff commits without publication unless later authorized.

Validation status: **not run — max-confidence planning only**.

## Coverage and Saturation Register

| Obligation | V8 result | V9 remediation | Verification state |
| --- | --- | --- | --- |
| exact child producer grammar | `P1-V8-01` | canonical lexical/provenance/status/mode/turn rules | targeted pending |
| total authority planes and multiplicities | `P1-V8-01` | five planes, four independent counts/candidates, total outcomes | targeted pending |
| generation, stale work, event lineage, receipt | `P1-V8-01` | total fingerprint+epochs, ordered retirement, stable `L` | targeted pending |
| literal boundary manifest | `P1-V8-02` | exact templates and core/Task/Origin/operator/catalog/protocol/custom rows | targeted pending |
| adapters/persistence/non-sync families | `P1-V8-02` | preserve/omit/derive matrix; permission/question N/A sync/EventTable | targeted pending |
| adjacent source defects in reached mechanism | `P1-V8-02` | plugin callID, sync outer ID, background decode, exact C#, replay-source split | targeted pending |
| comprehensive V3 and unchanged V4–V8 baseline | applicable after root-mechanism delta check | architecture/scope/limits/UI otherwise unchanged | carry forward if targeted reviewer confirms adjacency |
| implementation/runtime/manual evidence | later proof | EC-54–69 and exact routes specified | not applicable to planning verification |

All current planning rows are covered subject to one fresh targeted review of the changed child-authority and identity-manifest mechanisms plus material adjacency. No planning-critical evidence is blocked.

## Expansion Options

- **Background managed-child publication:** excluded under the current foreground-only product contract. Promote only with an explicit product contract for visibility, ownership, terminal receipts/events, and permission/question routing.
- **Legacy producer-alias compatibility:** excluded under preview clean-break posture. Promote only when a locked external contract identifies a currently supported producer and exact alias boundary.
- Progressive regions, faster batching/streaming, simultaneous expansion, V2 bodies, durable disconnect replay, multi-writer/owner, multi-RID, official/ambient sidecars, empty successful summaries, alternate child-route indexes, and migrations remain excluded absent current authority. None blocks Candidate B.

## Done and Manual Blocker And Bypass Ledger

- [x] Preserve V0–V8 as immutable review barriers.
- [x] Complete V8 targeted review and admit `P1-V8-01/02`.
- [x] Complete exact child-authority and identity-manifest discovery.
- [x] Consolidate both root mechanisms and material adjacency into V9.
- [x] Freeze V9 for a real targeted barrier.
- [ ] Run one V9 targeted verification.
- [ ] Declare planning saturation if clean; otherwise reopen one unversioned working revision and freeze only the next real review barrier.
- [ ] Implement only after a later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V9 targeted review | pending | blocks planning saturation | none |
| executable/generated/current-sidecar proof | not run | no implementation/runtime correctness claim | later write-capable validation only |
| rendered Avalonia proof | not run | visible behavior not executably confirmed | later implementation validation |
| Windows-native proof | operator-owned/not run | supported Windows claims remain unproved | no WSL substitute |
| pre-existing Runtime/test edits | deliberately untouched | cannot be attributed to or staged with this plan | preserve for their owner |
| candidate Git-object identity | unavailable to read-only discovery receipts | limits receipt snapshot identity, not cited source facts | task-worktree path plus frozen V9 is the review source |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / TARGETED(P1-V8-01, P1-V8-02 plus material adjacency)` against this complete frozen V9. Verify canonical producer grammar, authority planes, multiplicities, generation/event lineage/receipt semantics, every literal boundary class, reached adjacent direct repairs, decision records, and proof completeness. If clean, reconcile unchanged comprehensive baseline applicability and declare **planning-saturated**. Do not implement.
