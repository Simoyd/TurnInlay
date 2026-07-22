# Clean Candidate B Transcript History Plan — V12

Date: 2026-07-21; second root-cause V12 barrier frozen 2026-07-22

Phase: **Frozen Plan V12 — comprehensive verification barrier**

Confidence: discovery-complete after a second formal root-cause refresh of producer, replay, sequence, transport, lifecycle, and operation-source universes; every admitted V11 finding is consolidated; not yet independently verified, not planning-saturated, not implementation-authorized, and not executably validated.

## Decisions for Review

- Ordinary V1 session/message/part models remain the sole body authority; EventV2 birth/revision stamps remain metadata-only source provenance.
- A writer-first generated inventory seals every production SessionTable/MessageTable/PartTable write and reachable FK cascade behind one outermost `EventV2.MaterializeBatch`, including import, project rekey/adoption, Session project changes, workspace removal, and Session-create Project prerequisites.
- Materialization has non-interchangeable live/import canonical ingress, persisted-final `.2` replay, and official `.1` replay modes. Occupied replay compares exact persisted/down-projected data before current preimage access. Notification policy is required per caller.
- Every material synchronized commit advances one committed aggregate progression regardless of official observer policy. Every synchronized registry variant produces exactly one material custom operation or one `aggregate.head.advanced` compact edge.
- Tombstones retain the exact removed preimage and a separate removal operation EventID/sequence; project/session/message/part/TaskOrigin ownership closures remain explicit.
- One closed `POST /opencode-avalonia/authority-cut` selector protocol is the sole built-in authority-read route for Session, children, message, and message-page reads. All earlier custom authority GETs are deleted; official GETs remain external contracts, never fallback.
- Authority freshness travels as a complete L2 request-body cut. Page cursors contain row position only, using the lossless OCAM v1 binary codec. General cursor C1 remains 32,792 ASCII units; page cursor C2 is exactly 21,868.
- Message pages remain server-owned 50-row pages with no total cap, fixed ordering, fetch-51 continuation, pinned cuts, and no partial/L2-adaptive behavior.
- Managed-child source identity remains C/O/T/L. Runtime always carries matching L on an exact completed Fresh receipt based solely on source identity; Controls alone decides whether a matching start was actually delivered and therefore whether to emit finish.
- The stable reducer excludes generation/ticket/delivery state and increments exactly once per stable target change. Total mode, multiplicity, receipt, snapshot V3, and opaque token rules remain.
- Reconnect has separate exhaustive startup and post-start phase tables. Startup transient classes retry serially only within one absolute exclusive 30-second budget; clean EOF before first `server.connected` is terminal. Post-start transient classes use one-second serial resubscription and per-attempt 30-second deadlines without a count cap.
- The manifest independently inventories EventV2 variants and OpenCodeHttpApi operations, then requires a total bidirectional relation. Operation-only Permission reply `message` rows are explicit. The current interaction slice is 127 rows/1,270 ten-cell entries; universal counts remain source-generated.
- Custom instance/global envelopes, V1/V2 official schema preservation, route qualifier isolation, compact-region index/classifier/catalog, universal Runtime coordinator, flat virtualized Controls timeline, exact limits, and complete deletion remain Candidate B fundamentals.

## Blockers

- **None for comprehensive V12 verification.**
- Implementation remains suspended until V12 receives a clean applicable review and the user later gives an explicit implementation prompt.
- Generated, executable, selected-sidecar, rendered Avalonia, and Windows-native proof remains implementation-phase work and is not claimed.

Human decisions: none.

## Lineage, V11 Review, and Formal Root-Cause Refresh

V0 initial; V1 `P1-CB-01`–`07`; V2 `P1-CB-08`–`10`; V3 `P1-V3-01/02`; V4 `P1-V4-01/02`; V5 `P1-V5-01/02`; V6 `P1-V6-01/02`; V7 `P1-V7-01/02`; V8 `P1-V8-01/02`; V9 `P1-V9-01/02`; V10 first root-cause candidate; V11 consolidated candidate; V12 this second root-cause candidate. All prior files remain immutable.

V11 verification sessions:

- comprehensive lead: `session-id-0085`;
- provenance/lifecycle specialist: `session-id-0084`;
- contract specialist: `session-id-0083`.

Normalized V11 findings:

| Parent ID | Manifestations | Disposition and V12 mechanism repair |
| --- | --- | --- |
| `P1-V11-01` materialization/replay source closure | project rekey/adoption Session writes; persisted final `.2` unavailable to replay; notification callers differ | accepted; second root-cause direct repair; physical-writer inventory, typed Project/Workspace commands, three replay modes, required notification policy |
| `P1-V11-02` cut progression and wire coupling | expectedCut had no wire path; cut-bearing cursor exceeded C1; non-material synchronized heads lacked wake edge | accepted; direct repair; sole POST, OCAM cursor without cut, exactly-one material/head progression policy |
| `P1-V11-03` lifecycle ownership | Runtime receipt eligibility consulted Controls-delivered start | accepted; direct repair; Runtime carries source L, Controls gates delivery, no acknowledgement protocol |
| `P1-V11-04` reconnect phase contradiction | “recoverable only after prior success” conflicted with initial retry budget | accepted; direct repair; separate startup/post-start exhaustive tables |
| `P1-V11-05` operation inventory omission | V1/V2 Permission reply optional `message` absent from event-seeded rows/count | accepted; second root-cause direct repair; independent HTTP-operation universe, three operation-only rows, corrected counts |

The failed-strategy cause is now explicit:

1. event-first mutation discovery omitted physical direct writers and cascades;
2. canonical ingress and final persisted replay facts were conflated;
3. raw aggregate sequence and material compact-operation progression were treated as identical without total projection;
4. freshness and row position were coupled into one cursor;
5. source lineage and UI delivery ownership were coupled;
6. one reconnect taxonomy spanned incompatible phases;
7. importing the full API module graph did not independently enumerate HTTP operation fields.

V12 is materially different: it closes writers from the physical database graph, replay from persisted representation, sequence progression from the synchronized registry, freshness through one body protocol, pagination through an independent binary codec, lifecycle through one-way ownership, reconnect through phase tables, and contracts through independently exhaustive event and operation universes.

The persisted-provenance, one-sequence, AuthorityCut, C/O/T/L, variant-key, and same-route reconnect strategies remain least adequate. A second authority sequence, polling/read retries, outbox, Runtime↔Controls acknowledgement, compatibility path, or alternate topology remains unnecessary.

## Goal, Scope, Operating Envelope, and Acceptance

After a later explicit implementation request, implement clean Candidate B: ordinary V1 body authority; one writer-sealed transactional provenance/event/index path; exact replay/classifier/catalog semantics; compact progression plus one orderable authority-read protocol; complete active/managed-child/interaction/revert/demand/snapshot/reconnect convergence; one virtualized Controls timeline; complete superseded-path deletion; deterministic and live selected-sidecar proof.

Included: selected current-RID custom sidecar and upstream EventV2/database/project/workspace/import/replay/route/generator work; internal `.2`, official V1/`.1`, custom compact/read contracts; region index/classifier/catalog; Core/Runtime/Controls and controlled sample callers; SDK/OpenAPI/manifests; docs/tests/local handoff.

Excluded: implementation during max-confidence; legacy persisted-data/snapshot migration; durable exactly-once UI lifecycle across process replacement; durable disconnect event replay; V2 custom/.NET interaction support; V2 bodies; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; background managed-child publication; compatibility aliases/authority GETs; new UI chrome/icons; LLM-judged tests.

Supported/provisional envelope: preview clean break and fresh provenance schema; one SQLite/EventV2/import writer; one Runtime owner and in-memory Controls delivery owner; one selected version-locked custom sidecar/topology; official external contracts preserved; logical/part revert, noReply, child reuse/routing, fork/import/delete/update/snapshot/project discovery/workspace removal supported; exact source facts trusted only after schema/provenance/cut validation.

Acceptance:

1. V1 models are sole body storage and provenance is metadata only;
2. every production authority-table write/cascade is inventory-owned by one atomic MaterializeBatch command;
3. live/import/replay ID/sequence/preimage/final `.2`/projector/body/stamp/index/EventTable effects commit or roll back together, with no pre-commit notification;
4. replay exact/no-op/divergence, project rekey/adoption, workspace removal, removal/recreation, restart, and import remain deterministic;
5. every material aggregate sequence advance is observable through exactly one compact material/head progression edge;
6. internal `.2`, official V1/`.1`, scoped compact envelopes, and sole authority POST remain generated separate contracts;
7. every authority read/absence/page uses an orderable cut; transport failure is unresolved; cursor never carries freshness; no mixed-cut authority/receipt publishes;
8. one coordinator converges active/nonresident/revert/demand/snapshot/managed-child/interaction/reconnect/lifecycle state without polling/read retry/fallback;
9. C/O/T/L, modes, multiplicities, source-only receipt lineage, Controls delivery ledger, snapshot birth, epochs, and stale-work rules are total;
10. every live event field and HTTP operation field has one exact ten-cell row/transform/infrastructure disposition or reasoned N/A;
11. Controls remains flat/virtualized, consumes opaque tokens, and all superseded windows/ranges/retries/aliases/incident paths are deleted;
12. every limit/alternate path has exact boundary/lifecycle semantics and deterministic proof;
13. generated/focused/build/fast/risk-slow/live/Avalonia/docs/Windows-native handoff and local upstream+parent commits complete later implementation.

No executable proof exists.

## Writer-First Materialization Seal

### Source provenance

```text
RowStamp = (birthEventID, revisionEventID, revisionAggregateSeq)
```

SessionTable stores Session and independent nullable TaskOrigin birth/revision stamps; MessageTable and PartTable store their own stamps. Child-turn user identity uses Message RowStamp. EventTable/EventSequence history survives Session body deletion.

### Sole synchronized mutation primitive

No production writer may insert/update/delete/upsert or trigger a cascade affecting SessionTable, MessageTable, or PartTable outside `EventV2.MaterializeBatch`. Project discovery/rekey, global adoption, import, workspace removal, and Session-create project prerequisite use typed commands, never arbitrary nested transaction callbacks.

Project-only name/icon/commands/initialized/sandbox writes and Workspace-only create/discovery inserts may remain direct only while generated inventory proves no authority-table effect. A future side effect breaks generation.

Every projector uses the outer bound database handle. Savepoint release, nested `publish`, and independent import transaction cannot notify.

### Batch modes

Canonical live/import operation:

```text
{
  mode: live | import,
  canonicalDefinition,
  aggregateID,
  canonicalData,             // official/body facts only
  notificationPolicy         // live=postCommit, import=none
}
```

Persisted final replay:

```text
{
  mode: replayFinal,
  internalType, aggregateID, eventID, aggregateSeq,
  finalData,                 // complete canonical-encoded internal .2
  notificationPolicy: none | postCommit
}
```

Official replay:

```text
{
  mode: replayOfficial,
  officialType, aggregateID, eventID, aggregateSeq,
  officialData,              // strict .1
  notificationPolicy: none | postCommit
}
```

Notification policy is required with no default:

| Caller | Policy |
| --- | --- |
| live production | postCommit |
| CLI import | none |
| `/sync/replay` | none |
| workspace history replay | postCommit |
| live workspace sync replay | postCommit |
| internal final replay | explicit per caller |

Observer policy controls typed/all/listener/official GlobalBus publication. A separate committed aggregate progression occurs after every material synchronized commit under either policy and drives custom material/head projection. Exact no-op produces neither observer notification nor progression. Replay never re-enters live sync handlers.

### Transaction lifecycle

1. validate input, aliases, duplicate fields, and deterministic command order before mutation;
2. open one outermost SQLite `IMMEDIATE` transaction;
3. for replay, inspect occupied `(aggregateID,seq)` before reading current preimages;
4. read all touched sequence heads, physical row/cascade preimages, Project/Workspace adjacency, memberships, targets, and region state;
5. classify import exact no-ops/conflicts before allocating IDs;
6. allocate material live/import EventIDs and independently contiguous sequences; replay preserves supplied values;
7. derive final `.2` only for canonical live/import or exact-next official replay; validate supplied final `.2` otherwise;
8. validate owner/preimage/stamp/tombstone/target/membership/final schema;
9. run projectors/typed commands sequentially with immutable final facts;
10. write bodies, stamps, Project/Workspace adjacency, membership, EventTable/Sequence, region, target;
11. validate no dangling references and exact region/owner/sequence invariants;
12. commit outer transaction;
13. emit committed progression for every material synchronized event and observer notifications according to policy, both in batch order after commit.

Post-commit custom enqueue failure terminates/gaps the stream; it is never silently logged while the stream remains healthy.

### Occupied and exact-next replay

Before preimages/derivation, occupied position requires exact EventID. `replayFinal` strict-decodes/canonical-encodes and compares internal type+complete final `.2`. `replayOfficial` validates stored final `.2`, down-projects exact official `.1`, and compares official type/data. It also verifies EventID has no other position. Exact match is no-op; any difference rejects batch. JSON object order is not identity; strict-schema canonical encoding is.

For exact-next `replayFinal`, supplied final data is immutable; expected stamps/preimages/targets derive from current prefix only for complete equality validation, then supplied event projects unchanged. For exact-next `replayOfficial`, strict `.1` maps to canonical body facts, enriches once from current prefix+supplied ID/seq, validates `.2`, down-projects, and must equal supplied `.1`; EventTable stores final `.2` only.

Occupied final tombstone no-ops without current-row access. Exact-next final tombstone requires current preimage stamp and supplied removal operation equality. Exact-next official removal derives preimage/target/removal from prefix. Absent-row removal conflicts. Cascades use exact preimage closure and never invent descendant tombstones.

### Core mutation inventory

| Command/variant | Authority effect | Secondary/adjacent effect |
| --- | --- | --- |
| Session create/update/move/agent/model | insert/advance Session stamp | Workspace touch; TaskOrigin/membership transition as exact body changes |
| Session delete | Session tombstone; cascade body rows | former-parent membership remove; region delete; history retained |
| Message update/remove | Message birth/revision or tombstone | Part cascade/usage Session revision; region/target |
| Part update/remove | Part birth/revision or tombstone | exact usage Session revision; region/target |
| child membership | parent-owned add/remove sequence fact | former remove before current add |
| Project identity refresh/reassignment | one Session update per affected Session | Project/Directory/Workspace rekey in same transaction |
| Session-create ProjectEnsure | insert/validate Project prerequisite | Session create and Workspace touch same transaction |
| Workspace removal | child-before-parent Session tombstones | delete Workspace last; no invented Workspace event |
| import/replay | same physical command matrix | same provenance/index/notification policy |

TaskOrigin absent/invalid→valid creates birth; exact valid metadata replacement preserves birth/advances revision; valid→absent/malformed retires; A→different B retires A and creates B. Part usage/project-only changes do not alter TaskOrigin unless canonical metadata changes.

### Typed Project/Workspace commands

Project identity refresh/reassignment carries final Project row, optional previous non-global ID, canonical directory, ProjectDirectory classification, final official Project.Info, and observer policy. In one batch it reads affected Sessions (old ID plus exact-directory global adoption) and Workspaces, sorts IDs, upserts new Project/Directory, emits one canonical `session.updated.2` per affected Session changing only projectID while preserving current migration time behavior/TaskOrigin/membership, updates Workspace project IDs, proves no old refs, deletes old Project last, and writes each Session EventTable/sequence/stamp. After commit it emits existing-shape project.updated, then Session updates in ordinal ID order. Repo-cache `ProjectV2.commit` remains a non-authority filesystem side effect after DB commit under its current ignored-failure behavior.

Session creation `ProjectEnsure` inserts absent minimal Project or validates existing Project before Session in the same batch, with no project.updated notification. Workspace removal reads full Session closure, orders descendants before parents and ordinal siblings, materializes one Session tombstone each, retains history, deletes Workspace last, emits Session deletions in same order, and performs adapter stop externally after commit.

Legacy startup migrations that directly rewrite authority rows are removed/disabled under the clean schema. A legacy database without provenance is rejected for the built-in selected path; no fabricated provenance or migration is planned.

### Generated writer inventory

Generator traverses complete selected production TypeScript module graph and migration/FK schemas. It resolves direct/aliased/re-exported table imports; insert/update/delete/upsert/raw SQL; transaction aliases; projector registration; FK cascades; selected migrations. Tests/fixtures and unrelated console MySQL are separate.

Each writer row records source symbol/trigger, table/columns/row kind, write/cascade kind, preimage, typed command/event, aggregate owner+ID/seq source, body/stamp effect, Project/Workspace adjacency, transaction owner, observer/custom behavior, live/import/replay applicability, cascade, and proof ID/N/A.

Fail generation for any unowned authority write, Project/Workspace side effect without typed command, missing cascade/preimage/stamp/sequence/notification, stale row, unresolved dynamic/raw write, or selected clean-schema migration rewriting authority rows.

## Tombstone and Ownership Contract

```text
RemovalOperation = { removalEventID, removalAggregateSeq }
Tombstone = {
  ownerSessionID,
  rowKind: session|message|part|taskOrigin,
  exact row identity,
  removedRowStamp,
  removal: RemovalOperation
}
```

Compact envelope ID equals removal EventID, never preimage revision. Session tombstone includes optional old TaskOrigin stamp and retires its body-owned Message/Part closure; Message retires Parts; Part only itself; TaskOrigin removal only origin; child Sessions need their own tombstones. Runtime validates birth+removal before cascade; stale different-birth operation cannot retire replacement. Event history remains.

## Complete Aggregate Progression

Every synchronized registry variant is generated as exactly one:

1. material custom compact operation; or
2. `aggregate.head.advanced`.

Zero/double classification fails generation. The 24 current non-material synchronized source variants are:

```text
session.next.prompted
session.next.prompt.admitted
session.next.prompt.promoted
session.next.context.updated
session.next.synthetic
session.next.shell.started
session.next.shell.ended
session.next.step.started
session.next.step.ended
session.next.step.failed
session.next.text.started
session.next.text.ended
session.next.reasoning.started
session.next.reasoning.ended
session.next.tool.input.started
session.next.tool.input.ended
session.next.tool.called
session.next.tool.progress
session.next.tool.success
session.next.tool.failed
session.next.retried
session.next.compaction.started
session.next.compaction.delta
session.next.compaction.ended
```

Agent/model/moved have material Session operations. Unsynchronized deltas do not advance EventSequence.

Head edge uses normal scoped custom envelope, literal type `aggregate.head.advanced`, and closed properties `aggregateID`, `aggregateSeq`, `sourceType` constrained to generated exact source-type union. No body/sync/stamp/target/cursor.

Runtime journals `(seq,eventID,sourceType)` per aggregate. At/below validates/ignores; exact next advances represented head only; same seq different identity is terminal; gap withdraws publication for reconnect baseline. On CutChanged, Runtime records actual cut and discards acquisition. As queued material/head edges arrive contiguously, the final edge making all actual-cut owners represented schedules exactly one coalesced event-owned acquisition. It is not immediate read retry. Custom delivery failure gaps stream.

## Sole AuthorityCut POST

```text
POST /opencode-avalonia/authority-cut
Content-Type: application/json
```

Closed request:

```text
{
  expectedCut?: AuthorityCut,
  selectors: [
    {kind:"session",sessionID} |
    {kind:"children",parentSessionID} |
    {kind:"message",sessionID,messageID} |
    {kind:"messagePage",sessionID,cursor?}
  ]
}
```

Nonempty selectors; duplicate exact selectors, unknown/wrong-case fields, invalid identity/cursor reject before DB. Request/response are complete L2. Result order equals selector order. No path/SQL/limit/capability input.

Delete custom Session/children/message/page authority GETs. Official GETs and custom event-stream GETs remain unchanged, never fallback.

### Cut

```text
AuthorityHead = { aggregateID, headEventID|null, headAggregateSeq|null }
AuthorityCut = {
  token: base64url(canonical UTF-8 JSON owners),
  owners: AuthorityHead[] sorted ordinally
}
```

Both head fields null only for never-existing aggregate. Token is lossless, L2-bound, strict-decodes to supplied vector; Runtime treats opaque. Duplicate/extra/missing/token disagreement rejects.

Initial request omits expectedCut and derives complete owner closure in one transaction. Pinned request includes it. Guard-only owners are checked. Every selector owner must exist in guard. A children selector discovering an unguarded child returns CutChanged. Any owner-head difference returns CutChanged before body. No in-operation cut substitution or immediate retry.

Resolved response contains cut and ordered per-selector Present/Absent result. Empty existing membership/history is Present empty. Children order SessionID ordinal; parts PartID ordinal; page chronological. 409 CutChanged has no body results; 400 invalid/owner; 413 limit; 422 conflict. Transport/malformed response is unresolved gap.

Managed-child acquisition subscribes, discovery preflights parent/membership/messages/children/turns, expands selectors if new children learned without publishing discovery cut, pins pages to exact cut, and postflights identical expanded bundle. Only identical Present source stamps/C/O/T/L publish. CutChanged waits for event progression; deterministic Error fail-closes affected generation; transport is gap.

Children omission is membership-only; child deletion needs Absent Session or tombstone. Create orders child Session then parent add; reparent former remove→child update→current add; delete former remove→child tombstone.

Permission/question remain non-sync and use coordinator edge/ticket/tombstone ordering rather than AuthorityCut.

## OCAM v1 Page Cursor and Paging

Cursor carries no cut/EventID/sequence.

```text
bytes 0..3    ASCII "OCAM"
byte 4        version 0x01
bytes 5..12   time_created unsigned u64 big-endian
bytes 13..14  SessionID UTF-16 code-unit count u16 big-endian
bytes 15..16  MessageID UTF-16 code-unit count u16 big-endian
remaining     SessionID raw UTF-16BE, then MessageID raw UTF-16BE
```

Strict unpadded RFC4648 base64url; canonical re-encode equality; raw code units preserve controls/unpaired surrogates; no normalization. IDs independently pass I1 and selector SessionID equality; time ≤9,007,199,254,740,991; wrong magic/version/length/endian/trailing bytes rejects before DB.

At both IDs 4,096 units: binary 16,401 bytes, base64url 21,868. Page cursor C2=21,868 ASCII units; above rejects before decode; at accepts only canonical maximum structure. General C1 remains 32,792 for other cursors. Freshness is expectedCut in POST body under L2.

Message page fixed 50, fetch 51, no total cap. Select `time_created DESC,id DESC` strictly older than cursor; return selected first 50 as `time_created ASC,id ASC`; parts ID ascending. 0–49→all/null; exactly50→50/null; 51+→50/cursor. Mutation returns CutChanged before serialization. L2 breach returns no rows/cursor; no shrink/drop/truncate/retry.

## Source-Incarnation Authority, Lifecycle, Snapshot

```text
S=(parentSessionID,sourceMessageID,callID)
C=(parentSessionBirth,parentSessionID,parentMessageBirth,sourceMessageID,
   parentPartBirth,partID,callID)
O=(childSessionBirth,childSessionID,taskOriginBirth)
T=(C,O,effectiveMode,childTurnMessageID,childUserMessageBirth)
L=(C,O,Fresh,childTurnMessageID)
```

Canonical Task/TaskOrigin paths, exact case/ordinal identity, strict status, absent/exact-empty Fresh, evidence states, four stamped multiplicities, and separate publication planes remain V11. Total mode precedence: invalid evidence dominates unknown; unknown→Pending; absence false; R≠O invalid; false/false/false foreground; false/false/true promotion; true/true/* background. Reverse promotion invalid.

Stable target includes source facts/stamps/cuts/C/O/T/L/planes/pure receipt eligibility/accepted receipt, attachment+connection state; excludes generation, acquisition/tickets, Controls ledger, attempts/timestamps/presentation. Equal no-op; changed atomically increments once and schedules/cancels exactly once. Acquisition state never self-triggers.

Runtime always carries matching L on every exact completed Fresh receipt based on source identity, regardless of UI delivery. Supplied/background/nonexact receipts never carry L. Controls ledger `(AttachmentToken,LifecycleToken)` delivers start once and finish only if matching start exists; receipt with L but no start renders without finish. Reconnect retains; new attachment clears. No acknowledgement protocol.

Snapshot V3 stores exact `sessionBirthEventID` only as provenance guard plus host presentation identity/state; no body/revision/cut/cursor/demand/tokens/receipt. Provisional new attachment subscribes then POST-reads exact Session birth, rejects absence/different birth/error/gap before publication, hydrates full baseline, and never restores prior epoch after failed provisional attachment.

Runtime owns opaque Binding/Turn/Lifecycle/Attachment tokens. Zellij uses current ephemeral token in memory; persisted host pane/session bindings remain SessionID-based and rehydrate.

## Reconnect Phase Contracts

### Startup — before any valid `server.connected`

One absolute exclusive 30-second budget includes attempts and one-second delays; one active attempt; no reset.

| Failure | Startup result |
| --- | --- |
| statusless HTTP, 408/429/500–599, reset/transient IO while endpoint lives | recoverable while budget remains |
| lower-layer connect/first-event timeout before absolute deadline | recoverable if full 1s delay and another attempt can begin before deadline |
| absolute 30s deadline | terminal startup timeout |
| clean EOF before valid first event | terminal missing server.connected |
| wrong/malformed/missing connected envelope | terminal protocol |
| 401/403/other4xx, redirect/URI/content/UTF8/JSON/duplicate/schema/identity/directory/size | terminal |
| supervised endpoint/process exit | terminal |
| cancellation/disposal | neutral |

After recoverable failure wait exactly 1s; before no attempt, at start one only if deadline remains; if delay reaches/crosses deadline fail without attempt.

### Post-start — prior valid connection exists

Each replacement attempt has exclusive 30s connect/first-event deadline; established stream has exclusive 30s complete-event deadline; no attempt cap. Clean EOF, reset/transient IO, timeout, statusless HTTP, 408/429/500–599 while endpoint lives are recoverable. Auth/other4xx, wrong/missing/duplicate replacement connected, redirect/content/UTF8/JSON/schema/identity/directory/size, process exit, matching disposed terminal events are terminal. Cancellation/disposal neutral.

Recoverable gap withdraws writes/live state once, retains receipts/lifecycle/C/O/T/L/attachment, advances binding target once, waits 1s, starts one serial attempt. Failed attempts do not advance epochs/generation. First valid replacement connected advances EventConnectionEpoch once and schedules one subscribe-first baseline; writes remain closed through baseline+queued progression. Deterministic baseline Error faults affected Runtime only. Disposal cancels delay/attempt/baseline and drains.

Sanitized observability records state/reason/ordinal/delay/connection epochs/subscriber count only, never endpoint/credentials/payload/IDs.

## Compact Region, Event Projection, Coordinator, Controls

`compaction_region` remains metadata-only with marker/start ordering, physical/semantic counts, summary ID, 512-unit preview, exact indexes, and no startup rebuild/lease/body/ordinal/cursor/revision replica. MaterializeBatch atomically updates it. Gapless partitions and ignored owner/replay-source envelope feed one classifier preserving ordinary/canonical replay/assistants/Working/final/zero-part and rejecting/suppressing protocol contradiction/duplicates.

Message/part `.2` carries preimage-aware `catalogTarget(messageID,timeCreated)`. Catalog page remains 100/no total cap; neighborhood zero-to-three. Runtime replaces exact spans only.

Internal `.2` stores full final facts; official V1 full and `.1` sync down-project exact; both sync IDs equal EventID; custom instance/global streams are compact-only; sole authority POST returns V1 body+provenance+cut. One coordinator owns progression, cuts, tickets, journal, tombstones, completions, catalog/demand/revert/children/interactions/receipts/snapshot/reconnect/lifecycle/drain. Controls keeps one virtualizing ItemsRepeater/StackLayout and current disclosure/copy/focus/anchor/one-open behavior; no new chrome.

## Dual-Universe Contract Manifest

Every row key is `(contractScope, exact source/variant/operation, literal field role)` with exactly ten P/I/O/G/S/E/A/D/K/.NET cells, schema/optional/transform/equality/preservation/routing/alias metadata. One literal path or reasoned N/A per cell; no union/family inheritance.

### Independent inventories

Universe E inventories complete EventV2 registry type, data fields, declared nested routing decomposition, schemas/optional, sync, official/custom policy.

Universe H inventories every OpenCodeHttpApi operation: identifier, method/literal route, params/query/request payload, success/errors, top-level semantic fields, declared nested routing decomposition, and explicit structural/shared-infrastructure classification.

Every `(universe,exact source,literal path)` maps exactly once to: one row/cell; declared container transform to schema-bearing row; shared infrastructure policy; or unsupported/deleted reason. Fail on unclassified/stale/orphan/multiple incompatible mappings, schema/optional mismatch, undocumented flattening, absent ten-cell entry, union/family inheritance, or new source without policy. OpenAPI, SDK, manifests and counts use same frozen full module graph. Counts are outputs then current-pin assertions.

Writer inventory is separate but joined where HTTP/Event operations mutate authority rows.

### Scoped custom envelopes and route selection

Instance custom event: `{id,type,properties}` only; route qualifiers N/A. Global custom: root required canonical `directory`, optional project/workspace, `payload:{id,type,properties}`. Closed case-sensitive schemas; V2 interactions absent custom.

WorkspaceContext only fills absent captured WorkspaceRef. Bridge reads L=Location.Ref(directory,workspaceID?), C=InstanceRef(directory,project.id), W=WorkspaceRef. L owns directory/workspace including absence; else C directory/W workspace. Project only aligned C directory. Missing directory omits custom-global; mismatch drops subscriber; SessionID never bypasses. Canonical directory is lexical `FSUtil.resolve`, not trim/case/realpath guess.

### Interaction slice

All ten V1/V2 variants are non-sync, non-EventTable, non-event-persistent. Five V1 variants are supported on each custom scope; five V2 are official/global-only custom/.NET N/A. Official schema distinctions remain Permission V1 tool message String, Question V1 MessageID, Permission V2 source message String, Question V2 tool message String. V1 parent-routing qualifier is independent and may deny only parent route.

Operation-only Permission reply message rows:

| Scope | P | I/O/G | S/E/D | A | K | .NET |
| --- | --- | --- | --- | --- | --- | --- |
| V1 custom-instance `permission.replied/message` | `PermissionV1.ReplyInput.message` | N/A event omission | N/A transient/non-sync | POST `/permission/:requestID/reply` body `.message` | N/A compact omission | ApprovalDecision.Message/direct payload |
| V1 custom-global same role | same | same | same | same | N/A | direct+routed payload |
| V2 official `permission.v2.replied/message` | `PermissionV2.ReplyInput.message` | N/A event omission | N/A | POST `/api/session/:sessionID/permission/request/:requestID/reply` body `.message` | N/A V2 custom | N/A V2 .NET |

Absent or exact String accepted. Current C# nullable Message maps null to present empty string and preserves non-null; terminal events omit message.

Corrected current interaction assertion:

- V1 per custom scope: 42 rows; two scopes 84;
- V2 official: 43 rows;
- total 127 rows ×10 =1,270 cells;
- eight V1 body roles: permission, patterns, metadata, always, reply, message, questions, answers.

No other semantic interaction operation role is omitted under explicit decomposition: top-level fields rows; nested route identities expanded; structured bodies one schema-bearing role with digest agreement; wrappers/success/errors explicitly infrastructure-classified.

Complete synchronized policy emits material/head exactly once and official global outer+nested IDs equal EventID. C# strict scoped envelopes/DTOs delete generic requestID/id, aliases/case, terminal tool, V2 custom leakage, and directory bypass.

## Adopted Decisions, Limits, and Alternate Paths

| ID | State | Decision | Boundary and breach |
| --- | --- | --- | --- |
| D-V12-01 | planned | writer-first MaterializeBatch seal+typed Project/Workspace commands | unowned write fails generation; batch rollback/no notification |
| D-V12-02 | planned | canonical/live-import, replayFinal, replayOfficial modes+required notification | exact occupied comparison/no default; divergence rejects |
| D-V12-03 | planned | committed progression independent of observer policy | every material sync commit; enqueue failure gaps stream |
| D-V12-04 | planned | exactly-one material/head projection | zero/double variant policy fails generation |
| D-V12-05 | planned | sole AuthorityCut POST; delete custom authority GETs | typed cut/error or unresolved gap; official no fallback |
| D-V12-06 | planned | OCAM v1 cursor, cut in L2 body | C2 21,868; above reject predecode; no freshness in cursor |
| D-V12-07 | planned | Runtime carries Fresh L; Controls gates finish | receipt without start renders/no finish; no ack protocol |
| D-V12-08 | planned | split startup/post-start reconnect phases | exact 1s/30s boundaries; terminal classes never retry |
| D-V12-09 | planned | independent Event+HTTP inventories and total relation | current slice 127/1,270; new field breaks generation |
| D-V12-10 | planned | immutable snapshot Session birth; stable reducer/opaque tokens | mismatch/no cut fails before publish; one generation transition |
| L1 | planned | catalog page 100/no total cap | cursor traversal to end |
| L2 | planned | 83,886,080 bytes;80,000,000 units;combined201,326,592;depth64;4m tokens;1.5m nodes;exclusive30s | complete POST; whole rejection/no shrink/retry |
| L3 | planned | preview512 UTF-16 | preview-only truncation |
| L4 | planned | one expanded descriptor/control | replacement semantics |
| L5 | planned | compact L2 profile+line83,890,176+identity4096+exclusive30s | complete event or stream recovery/terminal taxonomy |
| L6 | planned | message page50/fetch51/no total cap | 0–49/null,50/null,51+/cursor |
| R1 | planned | reconnect delay1s, concurrency1, no post-start cap | startup bounded total; disposal cancels |
| R2 | planned | startup total and post-start attempt/event deadlines30s exclusive | exact phase breach behavior |
| I1 | planned | identities1–4096 UTF-16 exact ordinal | 4097 reject, no truncation |
| C1 | planned | general cursor max32792 ASCII | reject pre-DB |
| C2 | planned | OCAM page cursor max21868 ASCII | exact maximum only; above predecode reject |

Designed routes: custom progression+POST is primary built-in protocol; CutChanged next acquisition is event-owned, not read retry; same-route reconnect is stream resilience; official APIs are coequal external, never fallback; receipt-only is immutable presentation. No polling, per-read retry, alternate sequence/topology, official/ambient failover, outbox, compatibility, or migration.

## Deterministic and Live Proof

Retain compatible EC-01–96 and update:

| ID | Required proof |
| --- | --- |
| EC-97 | generated physical writer inventory, project rekey/global adoption/ProjectEnsure/workspace removal adjacency, no hidden cascades/direct authority writer |
| EC-98 | MaterializeBatch fault at every step, postcommit order, observer none/postCommit, progression always material-only |
| EC-99 | occupied/exact-next replayFinal/replayOfficial, down-projection, tombstones, later revisions/recreation, caller notification mapping, no replay loop |
| EC-100 | all 24 head-only variants and every future sync variant exactly-one projection; CutChanged event-owned coalesced acquisition |
| EC-101 | sole POST schema/selectors/guard owners/mixed results/statuses; deleted GET scans; no fallback |
| EC-102 | OCAM TS/.NET ASCII/control/BMP/surrogate/unpaired/max/wrong format/time/session; C1/C2 boundaries |
| EC-103 | page 0/49/50/51/100/101, equal times, cut mutation, no gaps/dupes, L2 breach |
| EC-104 | Runtime Fresh receipt always carries L; Controls start/finish/no-start/reconnect/reset/promotion; Supplied no L |
| EC-105 | startup/post-start every class, clean EOF distinction, before/at/after1s/30s, concurrency1, epochs/baseline/disposal via TimeProvider |
| EC-106 | dual Event/HTTP exhaustive inventories, operation-only message absent/empty/nonempty, exact127/1270, new event/operation field fails |
| EC-107 | retained C/O/T/L/mode/reducer/snapshot/tombstone/membership/interaction/location/region/catalog/Controls deletion matrix |

Later write-capable validation must run upstream writer/generator/OpenAPI/SDK/focused suites; parent build; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; all matching slow risks through sidecar script; exact committed selected-current-RID live project/replay/progression/cut/page/reconnect/Fresh/Supplied/background/interactions/location; rendered Avalonia; operator-owned Windows-native proof. Source/fake tests supplemental only; no sleeps, LLM judgment, or WSL interop.

## Deletion, Preservation, Docs, and Handoff

Delete all old transcript window/index/lease/range/turn/retry/stale/static archive and incident paths. Delete direct project/import/workspace authority writes, nested publish/savepoint notification, legacy authority migrations, ambiguous replay shape/default notification, destructive EventSequence removal, overloaded tombstone, unrepresented sequence advance, all four custom authority GETs, cut-bearing JSON cursor, Runtime dependency on Controls delivery, single reconnect taxonomy, event-only operation inventory, old124/1240 count, generic aliases/parser, mixed location/directory bypass, plugin part.id call, sync outer-ID synthesis, background malformed, replay-source fallback, presentation/structural authority, snapshot legacy/migration.

Preserve V1 bodies; exact official V1/.1 and all current V2 official interaction contracts; unrelated diagnostics/safety/actions; current dense disclosure/keyboard/focus/anchor behavior; historical plans. No visible chrome/icons.

Update upstream EventV2/database/project/workspace/import/replay/bridge/routes/generators/OpenAPI/SDK/pin; Core/Runtime/Controls contracts/coordinator/reconnect/snapshot/lifecycle; controlled DebugHost/Zellij callers/tests; writer/event/operation manifests; architecture current state/product boundary/provenance/task/transcript/control/desktop/compatibility/smoke/test docs. Zellij persists Session bindings only, not tokens.

Implementation sequence after later authorization:

1. failing writer/event/operation inventories and EC-97–107;
2. MaterializeBatch modes, SQL stamps, typed Project/Workspace commands, import/replay, progression;
3. tombstones, membership, region/classifier/catalog;
4. scoped compact envelopes, head edges, sole POST, OCAM, location/sync IDs;
5. strict Core/Runtime contracts, C/O/T/L/stable reducer/snapshot/interaction facts/opaque tokens;
6. coordinator cuts/progression/reconnect/demand/revert/receipts/drain;
7. flat Controls ledger and Zellij ephemeral token use;
8. total superseded-path deletion;
9. regenerate/run focused/build/fast/slow/live/docs/Avalonia/Windows proof;
10. clean local upstream and parent commits; no publication unless later authorized.

Validation status: **not run — max-confidence planning only**.

## Coverage and Saturation Register

| Obligation | V11 result | V12 closure | Verification |
| --- | --- | --- | --- |
| complete writers/project adjacency | `P1-V11-01` | physical inventory+typed commands | comprehensive pending |
| replay representation/notifications | `P1-V11-01` | three modes, occupied first, policy mapping | comprehensive pending |
| cut progression | `P1-V11-02` | exactly-one material/head edge | comprehensive pending |
| cut transport/cursor | `P1-V11-02` | sole POST, OCAM/C2, GET deletion | comprehensive pending |
| Fresh receipt ownership | `P1-V11-03` | Runtime carries L, Controls gates finish | comprehensive pending |
| reconnect phases | `P1-V11-04` | exhaustive startup/post-start tables | comprehensive pending |
| operation inventory/message | `P1-V11-05` | dual universes, three rows,127/1270 | comprehensive pending |
| tombstone/reducer/snapshot/manifest/location/region/Controls | prior verified or adjacent | retained and integrated | comprehensive pending |
| executable/generated/live/manual | deferred | EC-97–107+retained routes | not applicable to planning verification |

No planning-critical source evidence is blocked. V12 receives one fresh comprehensive verification because transaction ownership, replay, sequence projection, primary read transport, cursor limit, reconnect, and generated counts changed materially.

## Expansion Options

- Durable exactly-once lifecycle/outbox across process replacement remains excluded absent explicit persisted-delivery authority.
- Legacy provenance/snapshot/data migration remains excluded; old storage is rejected under preview clean break.
- V2 custom/.NET interactions remain excluded while official contracts are preserved.
- Background managed-child publication remains excluded without explicit product semantics.
- Multi-writer/owner, multi-RID, official/ambient sidecars, durable disconnect replay, polling/read retries, alternate sequence/topology, progressive regions, simultaneous expansion, empty summaries, alternate child indexes, aliases remain excluded. None blocks Candidate B.

## Done and Manual Blocker And Bypass Ledger

- [x] Preserve V0–V11 immutable.
- [x] Complete V11 comprehensive and specialist verification wave.
- [x] Recognize repeated incomplete source-universe failure and reopen formal root-cause discovery.
- [x] Refresh physical writer/project/workspace/replay/progression maps.
- [x] Refresh sole POST/cursor/operation inventory maps.
- [x] Consolidate V12 and disposition all decisions/limits/alternate paths.
- [x] Freeze V12 for comprehensive verification.
- [ ] Run V12 comprehensive verification wave.
- [ ] If clean, declare planning saturation; otherwise obey accumulated failed-strategy rules before another barrier.
- [ ] Implement only after later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V12 comprehensive verification | pending | blocks saturation | none |
| generated/executable/current-sidecar | not run | no implementation/runtime claim | later write validation |
| rendered Avalonia | not run | visible behavior unconfirmed | later validation |
| Windows-native | operator-owned/not run | Windows claim unproved | no WSL substitute |
| pre-existing Runtime/test edits | untouched | not attributable/stageable | preserve owner |
| legacy storage/snapshots | reject/discard clean break | no migration obligation | explicit promotion only |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / COMPREHENSIVE` wave against this exact frozen V12, with provenance/lifecycle and locked-contract specialists. Verify complete writer/replay/progression/transport/lifecycle/reconnect/dual-inventory closure plus all retained Candidate B acceptance, limits, deletion, proof, and handoff. The first applicable clean result is terminal: reconcile and declare **planning-saturated**, but do not implement without a later explicit prompt.
