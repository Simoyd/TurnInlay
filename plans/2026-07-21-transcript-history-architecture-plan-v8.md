# Clean Candidate B Transcript History Plan — V8

Date: 2026-07-21

Phase: **Frozen Plan V8 — targeted verification barrier**

Confidence: discovery-complete; comprehensive V1–V3 and targeted V4–V7 reviews completed; all twenty admitted planning findings are consolidated; not yet independently verified, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- Ordinary V1 messages/parts remain the sole body authority; one transactional metadata index owns gapless compact-region discovery.
- Internal full `.2`, official V1/`.1` adapters, and fixed compact OpenCodeAvalonia endpoints remain explicit separate contracts.
- One universal Runtime coordinator owns all active/child events, reads, catalogs, demands, revert, snapshots, generations, and drains.
- Child authority uses a total evidence-state fingerprint—not only a tuple—and generation changes on any evidence state/value/outcome change.
- Structural identities use a generated boundary-indexed manifest with exact producer/internal/official/global/sync/EventTable/aggregate/import/persistence/C# paths; conceptual labels and branded-schema inference are insufficient.
- Controls retain one flat virtualized timeline/current visible behavior; exact L1–L5 limits apply; all old transcript/incident machinery is deleted.

## Blockers

- **None for targeted V8 verification.**
- Implementation remains blocked until `P1-V7-01` and `P1-V7-02` receive clean verification.
- Executable/generated/exact-sidecar/Avalonia/Windows evidence remains later proof.

Human decisions: none.

## Lineage and Dispositions

V0 initial; V1 `P1-CB-01`–`07`; V2 `P1-CB-08`–`10`; V3 `P1-V3-01/02`; V4 `P1-V4-01/02`; V5 `P1-V5-01/02`; V6 `P1-V6-01/02`; V7 `P1-V7-01/02`; V8 this candidate. Every earlier file remains immutable. V7 review task: `session-id-0091`.

| Finding | Disposition | V8 repair |
| --- | --- | --- |
| `P1-V7-01` incomplete child proof state | accepted; direct repair | total Unknown/Fresh/Supplied/Malformed/Ambiguous/ReceiptOnly state, explicit relations/provenance/uniqueness, generation on any transition |
| `P1-V7-02` incorrect/conceptual manifest | accepted; direct repair | exact boundary-indexed paths and correct `state.input.subagent_type` canonical field |

All earlier V7 mechanisms remain current. No new architecture is admitted.

## Goal, Scope, Assumptions, Acceptance

After a later explicit implementation request, implement clean Candidate B: ordinary bodies only; transactional metadata index and exact classifier; bounded catalog targeting; compact events plus authoritative typed reads; complete active/managed-child/revert/demand/snapshot convergence; one virtualized UI; total failed-code deletion; exhaustive deterministic proof.

Included: selected current-RID custom sidecar; EventV2/internal/official/custom adapters; history/replay/warp; active/child routes; catalog/neighborhood/page/get/import; Core/Runtime/Controls; generated/sample/tool/docs/tests/handoff.

Excluded: implementation now; durable disconnect replay; V2 bodies; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; legacy migration; new chrome/icons; LLM-judged tests.

Assumptions: one EventV2/import writer; one Runtime owner/session; one compact topology; V1 cursor opaque; official contracts preserved; logical/part revert, noReply, child reuse/routing, fork/import/delete/update/snapshot supported; preview repo-owned shapes cleanly replaceable.

Acceptance remains the complete V7 set: sole body authority; index restart/locality/writers; gapless classifier; exact page/cut/catalog; event contract; uncapped demand; sync/nonresident/revert/child/compaction/UI/lifecycle/snapshot; deletion; limits; full proof.

No executable proof exists.

## Stable Candidate B Architecture

### Region/index/classifier

`compaction_region` stores marker/start ordered keys, physical/semantic counts, summary ID, preview; primary/marker-order/start-order indexes. Idempotent transaction projection after message/part writes/removals; replay same projectors; import validates/inserts/derives atomically; no startup scan/rebuild/lease/body/revision.

Gapless marker partitions and first ignored replay/continuation owner/source envelope feed one shared classifier. Preserve ordinary/canonical replay/assistants/Working/final/zero-part; suppress raw protocol/duplicate replay; alias children; reject contradiction; validate counts/predecessor once. Structural invalidation inherits earliest start to successor or becomes current tail.

### Catalog target/APIs

Internal `.2` full mutation carries owner-message `(id,time)` target captured/validated with preimage. Main catalog pages 100/no total cap. Descriptor returns ordered keys, opaque end cursor, counts, summary. Neighborhood by anchor returns authoritative 0–3 adjacent span. Runtime tickets/replaces only span; no repage/retry/repair/decode.

### Event projection

Internal `.2` full; official default V1 full; official synchronized `.1`; family-specific transactional `.1→.2`; fixed compact `/global/event/opencode-avalonia` and `/event/opencode-avalonia?sessionID=...`; no custom sync/negotiation/fallback. Compact manifest fixes message/part GET/tombstone/delta, session transition+GET, compacted, status, idle, diff GET, todo payload, permission/question aggregate, error, control, managed-child and deleted old families. Mechanical selected-type agreement required.

### Typed reads/coordinator/UI/snapshot

One-cut message page/get; typed L2 for body/catalog/neighborhood/session/child/children/diff/operator aggregates. Universal ticket/journal/tombstone/completion coordinator handles every compact operation/read/response, normal/descriptor demand, catalog, cutoff, child route, snapshot, lifecycle. One compact topology active. Controls use one stable-key virtualizing ItemsRepeater preserving current compact/replay/Working/final/predecessor/copy-only/focus/anchor/one-open behavior. Snapshot body/cursor/demand/revision-free and one-baseline.

## Total Managed-Child Authority Contract

### Structural route tuple

```text
T = (parentSessionId, sourceMessageId, toolCallId,
     childSessionId, childTurnMessageId, executionMode)
```

### Total proof-state components

```text
TaskInputClass = Unknown | Fresh | Supplied | Malformed | Ambiguous
SuppliedIdRelation = NotApplicable | EqualChild | DifferentChild | Missing | Invalid
AgentRelation = Unknown | Match | Mismatch | Missing | Invalid
ModeRelation = Unknown | Match | Mismatch | Missing | Invalid
MetadataRelation = Unknown | Match | Mismatch | Missing | Invalid
Uniqueness = None | ExactlyOne | MultipleEquivalent | MultipleConflicting
ReceiptAuthority = None | CurrentNavigable | VerifiedReceiptOnly
```

### Authority fingerprint

```text
A = (
  T,
  TaskInputClass,
  normalizedSuppliedTaskId,
  SuppliedIdRelation,
  normalizedParentSubagentType,
  normalizedTaskOriginSubagentType,
  AgentRelation,
  parentExecutionMode,
  taskOriginExecutionMode,
  ModeRelation,
  parentMetadataChildId,
  parentMetadataTurnId,
  MetadataRelation,
  Uniqueness,
  ReceiptAuthority
)
```

`ChildBindingGeneration` advances whenever any A field/value/state changes, including valid→invalid, invalid→valid, Unknown→resolved, uniqueness changes, receipt-authority changes, or same-T authority replacement.

### Evidence derivation

- `state.input.task_id` absent/blank with otherwise valid evidence → Fresh/NotApplicable.
- Nonblank schema-valid task_id → Supplied; compare exactly with childSessionId.
- Wrong type/prefix/limit/conflicting aliases → Malformed.
- Multiple incompatible Task parts/origins or unresolved competing evidence → Ambiguous.
- Absence before required evidence is loaded → Unknown, never silently Fresh.
- Parent `state.input.subagent_type` and taskOrigin subagent type normalize under their owning schema and produce AgentRelation.
- Parent `state.input.background`, taskOrigin mode, and current activity source produce ModeRelation.
- Parent metadata child/turn values versus T produce MetadataRelation.
- Search all current parent Task candidates for the source/tool/turn relation and compute Uniqueness.
- ReceiptAuthority is CurrentNavigable only with current valid exact authority; a source-verified immutable completed receipt after route retirement is VerifiedReceiptOnly.

### Publication outcomes

| Total state | Route/activity/navigation/operator outcome |
| --- | --- |
| Fresh + Equal/NA + Match relations + ExactlyOne + current authority | navigable current binding; current foreground/background behavior; Fresh-only TaskStarted/TaskFinished |
| Supplied + EqualChild + Match relations + ExactlyOne + current exact turn | resumed activity/receipt as current contract permits; no Fresh-only lifecycle events |
| Unknown | no route/activity/operator publication; retain pending evidence only |
| Malformed or Ambiguous | no route/activity/navigation/operator ownership; explicit affected binding unavailable |
| DifferentChild/Mismatch/Missing/Invalid relation | no current authority; retire prior generation before any new hydration |
| VerifiedReceiptOnly | immutable verified receipt may display; no navigation, live activity, Task lifecycle, permission/question routing |
| None/MultipleEquivalent/MultipleConflicting uniqueness | no current route unless ExactlyOne; equivalent duplicates are still ambiguous until canonical source proves one |

Any transition retires old session/message/page/aggregate/permission/question tickets, activity/navigation, and routes before new-turn hydration can publish. Late old-generation completion cannot alter current or receipt-only state.

Reparent fans out previous/current parent exactly once. Cold baseline uses typed-L2 `/children`, exact child session GET, total A derivation, exact child turn GET. Retire on any A change, reparent/delete/reset/switch/attachment/snapshot/shutdown/disposal/tombstone.

## Boundary-Indexed Semantic Identity Manifest

Every manifest row records:

```text
(semanticName,
 producerPath,
 internalEventV2DataPath,
 officialPropertiesPath,
 globalPayloadPropertiesPath,
 syncEventDataPath,
 eventTableDataPath,
 aggregateOrImportPath,
 persistencePath,
 customCompactPath,
 csharpDtoPath,
 owningSchema,
 aliases,
 requiredBound)
```

Missing/not-applicable cells are explicit; conceptual categories are forbidden. Each live schema/consumer path must map to exactly one semantic row or an explicit non-identity classification.

### Canonical Task rows

| Semantic name | Producer/persistence canonical path | Required aliases/boundaries |
| --- | --- | --- |
| task part call | `message.parts[].callID` | internal part data; official/event/global/sync/EventTable part `callID`; import/persistence part JSON; custom notification `partID` plus exact GET; C# tool-part `CallId` |
| supplied task child | `message.parts[].state.input.task_id` | same part paths across internal/official/global/sync/EventTable/import/persistence/exact GET; C# Task input `TaskId` |
| parent subagent type | `message.parts[].state.input.subagent_type` | same part boundaries; taskOrigin subagent alias is a separate semantic row; C# parsed Task input subagent property |
| parent mode | `message.parts[].state.input.background` | enum/bool authority fact, explicitly non-identity at every boundary |
| parent metadata parent | `message.parts[].state.metadata.parentSessionId` | part boundaries/import/persistence/GET/C# metadata DTO |
| parent metadata child | `message.parts[].state.metadata.sessionId` and intentionally retained alias `.childSessionId` | aliases explicitly equivalent only when source contract permits; conflict → Malformed |
| parent metadata turn | `message.parts[].state.metadata.childTurnMessageId` | part boundaries/import/persistence/GET/C# metadata DTO |

### TaskOrigin rows

Canonical session metadata paths:

- `session.metadata.taskOrigin.parentSessionId`
- `.sourceMessageId`
- `.toolCallId`
- `.childSessionId`
- `.childTurnMessageId`
- `.subagentType` (and only source-proven alias, if any)
- `.background`/mode is an enum/bool authority fact, not identity

Map each through session producer, internal session event data, official properties/global/sync/EventTable, session GET/children/import/persistence, custom compact session notification+GET, and C# `OpenCodeTaskOrigin` property.

### Permission rows

| Semantic name | Canonical source path | Required boundary aliases |
| --- | --- | --- |
| permission request | `permission.id` | asked/read EventV2 `properties.id`; global payload; sync data; aggregate item `id`; reply `requestID`; custom edge/aggregate; C# request/reply ID |
| permission session | `permission.sessionID` | asked/read/replied official/custom/aggregate/C# paths |
| permission tool message | `permission.tool.messageID` | asked/read properties/tool, global/sync/EventTable, aggregate, custom/C# tool context |
| permission tool call | `permission.tool.callID` | same boundaries |

### Question rows

| Semantic name | Canonical source path | Required boundary aliases |
| --- | --- | --- |
| question request | `question.id` | asked/read EventV2 `properties.id`; global/sync/EventTable; aggregate item; replied/rejected `requestID`; custom/C# paths |
| question session | `question.sessionID` | asked/read/replied/rejected official/custom/aggregate/C# paths |
| question tool message | `question.tool.messageID` | asked/read properties/global/sync/EventTable/aggregate/custom/C# tool context |
| question tool call | `question.tool.callID` | same boundaries |

### Core rows

Explicit rows also exist for EventV2 ID/aggregate, session/message/part IDs, parent/previous-parent, catalog marker/start/summary/anchor/pivot/invalidation, protocol owner/source, child turn, custom route directory/project/workspace identity, and every C# counterpart. V7’s exact canonical paths remain, now expressed in the full boundary tuple above.

All identity rows use 1–4,096 UTF-16 units plus owning prefix/schema. `subagent_type` is a routing identity and uses the same bound. Enum/bool mode facts use exact enum/type validation, not identity length.

Generated manifest is checked against TS producer/schema/consumer AST inventory, EventV2 registry, official/custom generated schema, import/replay decoders, persistence JSON paths, aggregate DTOs, and C# DTO/parser references. Any unclassified live path or stale manifest row fails source-policy tests.

Enforce at production/HTTP/ingress/EventV2/custom/protocol/task/operator/import/replay/persistence/C# decode with transactional rollback. Cursor remains canonical max 32,792 ASCII bytes/units and Runtime opaque.

## Remaining Candidate B Plan

V7 mechanisms remain unchanged and current:

- typed L2 one-cut body/catalog/neighborhood/session/child/children/diff/operator reads;
- universal coordinator with journal/tombstones/completions/orphans, normal/region demands, revert, snapshots, lifecycle/drain;
- exact L1–L5 limits/deadlines and no aggregate history cap;
- flat virtualized Controls/current affordance brief;
- complete old transcript and dedicated incident deletion, official/generic preservation;
- dependency-safe implementation sequence and no implementation during planning.

## Deterministic Proof Matrix

Retain EC-01–EC-53 and add:

| ID | Class |
| --- | --- |
| `EC-54` | total authority-state cross product: Unknown/Fresh/Supplied/Malformed/Ambiguous × relation states × uniqueness × receipt authority, with every valid→invalid/invalid→valid/same-T transition and stale completion |
| `EC-55` | exact Fresh/Supplied/VerifiedReceiptOnly publication semantics and Fresh-only lifecycle events |
| `EC-56` | generated boundary-indexed manifest agreement for every TaskOrigin/Task/permission/question row, exact aliases, omission/stale-row/conflict detection |
| `EC-57` | correct `subagent_type` provenance and mode/metadata agreement through producer/EventV2/official/global/sync/EventTable/import/persistence/custom/C# boundaries |

Coverage manifests reject unclassified event/identity/authority/operation tuples. Exact selected-sidecar gates include authority replacement and boundary-path identity violations. No timing guesses/retries.

## Limits, Deletion, UI, and Implementation Handoff

L1 catalog 100/no total cap; L2 exact body/metadata JSON profile and 30s; L3 preview512; L4 one descriptor/control; L5 exact compact event profile/30s. Breach once/no partial/retry/failover. No region/history aggregate cap.

Preserve current compact Button/`+`/`-`/keyboard/automation/focus/anchor/one-open and flat virtualized timeline; no new chrome. Later Avalonia/Windows proof not run.

Delete all old window/index/range/turn/retry/stale/static archive and dedicated compaction-incident surfaces; preserve official event/sync adapters, generic diagnostics/safety, child-task limits, historical plans. Update task-activity/control/current-state/transcript/smoke/test/provenance docs with total A and exact manifest.

Implementation sequence remains failing manifests/EC/gates → schema/classifier/APIs → event adapters/custom streams → clean Core contracts → coordinator/child authority/demands/revert/snapshot → flat Controls/drain → complete deletion → focused/build/fast/slow/exact/generated/docs/Windows proof → local upstream/parent commits, no publication.

Validation status: **not run — planning only**.

## Coverage and Saturation Register

| Obligation | V7 result | V8 repair | Verification |
| --- | --- | --- | --- |
| total child proof/generation | `P1-V7-01` | total enums/relations/outcomes and any-change generation | targeted pending |
| exact boundary manifest | `P1-V7-02` | boundary tuple, canonical paths, aliases, correct subagent_type | targeted pending |
| prior mechanisms | unchanged V3–V7 baseline | unchanged | carry forward after applicability |
| implementation/runtime/manual | later proof | routes explicit | not applicable to planning verification |

## Expansion Options

Progressive regions, faster batching, simultaneous expansion, legacy migration, V2 bodies, durable disconnect replay, empty successful summaries, alternate child-route index remain excluded absent promotion. None blocks Candidate B.

## Done and Manual Ledger

- [x] Preserve V0–V7.
- [x] Complete V7 targeted review.
- [x] Consolidate `P1-V7-01/02` into V8.
- [x] Freeze V8.
- [ ] Run targeted verification.
- [ ] Declare planning saturation if clean; otherwise create/verify next version.
- [ ] Implement only after later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V8 verification | pending | blocks saturation | none |
| executable/exact-sidecar | not run | no correctness claim | later implementation |
| Avalonia/Windows | not run/operator-owned | visible acceptance unproved | no WSL substitute |
| existing idle candidate | rejected evidence | must not be staged/extended | later delete/replace |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / TARGETED(P1-V7-01, P1-V7-02 plus material adjacency)` against V8. If clean, reconcile the unchanged comprehensive baseline and declare planning-saturated. Do not implement.
