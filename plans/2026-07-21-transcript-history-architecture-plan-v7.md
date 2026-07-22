# Clean Candidate B Transcript History Plan — V7

Date: 2026-07-21

Phase: **Frozen Plan V7 — targeted verification barrier**

Confidence: discovery-complete; comprehensive V1–V3 and targeted V4–V6 reviews completed; all eighteen admitted planning findings are consolidated; not yet independently verified, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- Ordinary V1 message/part storage and transactional page/get remain the only body authority.
- One metadata-only gapless region index, exact classifier, catalog target, and bounded neighborhood own compacted-history discovery.
- Internal full `.2`, official V1/`.1` adapters, and fixed compact OpenCodeAvalonia endpoints are separate, explicit contracts.
- One Runtime coordinator owns every active/child event, compact notification, body/session/children/diff/aggregate read, catalog result, demand, revert, snapshot, and lifecycle transition.
- Managed child authority consists of a structural tuple plus an authority fingerprint; any change—including same-parent reuse with unchanged tuple—advances generation and retires old activity/interactions before new publication.
- Event, operation, authority, and structural-identity manifests enumerate exact semantic field paths; schema/category inference cannot substitute.
- Controls retain one flat virtualized timeline and current disclosure/action/focus behavior; Runtime owns I/O/residency/drain.
- L1–L5 typed limits/deadlines are exact; no retry/poll/fallback/whole-body compact event/compatibility path.
- Delete all old transcript and dedicated incident-diagnostic machinery; preserve official sync and independent generic diagnostics.

## Blockers

- **None for targeted V7 verification.**
- Implementation remains blocked until `P1-V6-01` and `P1-V6-02` are independently verified.
- Executable/generated/exact-sidecar/Avalonia/Windows evidence remains later proof.

Human decisions: none.

## Version and Finding Lineage

V0 initial; V1 `P1-CB-01`–`07`; V2 `P1-CB-08`–`10`; V3 `P1-V3-01/02`; V4 `P1-V4-01/02`; V5 `P1-V5-01/02`; V6 `P1-V6-01/02`; V7 this candidate. Every prior file remains immutable. V6 review task: `session-id-0092`.

## V6 Finding Dispositions

| Finding | Disposition | V7 repair |
| --- | --- | --- |
| `P1-V6-01` child authority omitted Task reuse/provenance | accepted; direct repair | complete authority fingerprint, generation on every proof change, exact Fresh/Supplied/activity/receipt outcomes |
| `P1-V6-02` manifest lacked concrete parent Task/operator paths | accepted; direct repair | canonical field-path table plus explicit EventV2/custom/C# aliases and generated omission test |

All earlier mechanisms retain V6 repairs. No new architecture is admitted.

## Goal, Scope, Assumptions, and Acceptance

After a later explicit implementation prompt, implement clean Candidate B: ordinary bodies only; transactional metadata index; exact replay/continuation classifier; bounded catalog targeting; compact operations plus authoritative typed reads; complete active/child/revert/demand/snapshot convergence; one virtualized Controls timeline; total failed-code deletion; exhaustive normal-operation proof.

Included: selected current-RID custom sidecar; EventV2/internal/official/custom adapters; history/replay/warp; active and child routes; catalog/neighborhood/page/get/import; Core/Runtime/Controls; generated/sample/tool/docs/tests/handoff.

Excluded: implementation now; durable disconnect replay; V2 body architecture; official/ambient sidecars; multi-RID first-RC; multi-writer/owner; legacy migration; new UI chrome/icons; LLM-judged tests.

Assumptions: one EventV2/import writer; one Runtime owner/session; one compact topology; V1 cursor opaque; official contracts preserved; logical/part revert, noReply, managed child reuse/routing, fork/import/delete/update/snapshot supported; preview repo-owned shapes cleanly replaceable.

Acceptance remains V6’s complete set: body authority; index restart/locality/writers; classifier; page/cut; catalog neighborhood; event contracts; uncapped demand; exact convergence/nonresident/revert/child/compaction/UI/lifecycle/snapshot; deletion; limits; complete proof.

No executable proof exists.

## Current Architecture Plan

### 1. Region/index/classifier

Persist one `compaction_region` row keyed session+marker with marker/start ordered keys, physical/semantic counts, summary ID, 512-unit preview. Primary, marker-order, start-order indexes; deterministic query-plan proof. Project after synchronized message/part writes/removals with preimages; import atomically validates/inserts/derives; replay uses projectors; logical revert filters only.

Partitions are first row→marker1 and successor previous marker→next marker. Replay/continuation users carry first ignored owner/source envelope. Shared TS/C# classifier preserves ordinary/canonical replay/assistants/Working/final/zero-part, suppresses raw protocol/duplicates, aliases replay children, rejects contradiction, validates physical/semantic counts/predecessor once. Invalidation inherits earliest start to successor; no successor becomes current tail. No body/ordinal/predecessor/cursor/revision/rebuild state.

### 2. Catalog target/APIs

Internal `.2` message/part full mutation facts contain required owner-message `(id,time)` target; producer captures pre-delete key; projector validates; body/index/event commit together.

Catalog pages 100/no total cap and returns marker/start IDs+times, opaque end cursor, physical/semantic counts, summary ID/time/preview. Neighborhood by explicit anchor returns authoritative 0–3 predecessor/pivot/successor span with edge/invalidation facts. Runtime invalidates/tickets/replaces only span, applies visibility, journals install; no repage/retry/repair/decode.

### 3. Internal/official/custom event contracts

- Internal EventV2/EventTable `.2`: full facts+target.
- Official default event/global: exact current V1 full.
- Official synchronized egress: exact current `.1`.
- Workspace live/history/replay/warp `.1→.2`: family-specific transactional enrichment; part uses owning-message preimage; missing target rejects.
- Fixed custom `/global/event/opencode-avalonia` and `/event/opencode-avalonia?sessionID=...`: compact only, no sync/negotiation/fallback.

Selected manifest: message/part update→IDs+target+exact GET; removal→tombstone/neighborhood; delta→L5 fragments; session transition→session+old/new parent+session GET; compacted→catalog; status payload; idle identity; diff L2 GET; todo bounded L5 payload; permission/question current edge+typed aggregate; error bounded/redacted; lifecycle/control current metadata; managed child same rules+parent facts; sync omitted; old reconciled/incident deleted. Mechanical comparison to actual selected types is mandatory.

### 4. Managed child structural tuple and authority fingerprint

#### Structural route tuple

```text
T = (
  parentSessionId,
  sourceMessageId,
  toolCallId,
  childSessionId,
  childTurnMessageId,
  executionMode
)
```

#### Authority fingerprint

```text
A = (
  T,
  taskInputClass,          // Fresh or Supplied
  suppliedTaskId,         // absent for Fresh; exact childSessionId for Supplied
  parentInputAgent,
  taskOriginAgent,
  parentInputMode,
  taskOriginMode,
  parentMetadataChildId,
  parentMetadataTurnId,
  uniquenessOutcome       // exactly-one-authoritative or conflict
)
```

The coordinator’s `ChildBindingGeneration` advances whenever any field of A changes, including unchanged T with Fresh→Supplied, agent/mode/metadata change, or uniqueness change.

#### Authority validation

Before route, navigation, parent activity, Task lifecycle event, or routed permission/question ownership:

1. taskOrigin.childSessionId equals enumerated/current child;
2. parent ID equals active parent;
3. sourceMessageId identifies current parent Task message;
4. toolCallId equals the exact current Task part callID;
5. childTurnMessageId equals exact current child turn when required;
6. classify parent `state.input.task_id`:
   - absent/blank → Fresh;
   - nonblank → Supplied and must equal childSessionId;
7. parent input agent and taskOrigin agent both exist as required and agree;
8. foreground/background mode from parent input, taskOrigin, and current task/activity source agree;
9. parent Task metadata child/turn fields agree with T when retained;
10. exactly one authoritative origin exists for parent/source/tool/child-turn; duplicate/conflict sets `uniquenessOutcome=conflict` and makes only that route unavailable.

#### Required outcomes by class

- **Fresh exact binding:** navigable active route; current foreground/background behavior; only Fresh emits current `TaskStarted`/`TaskFinished` lifecycle events.
- **Supplied/resumed exact-turn binding:** validates suppliedTaskId==childSessionId and exact turn; may publish current resumed activity/receipts but does not emit Fresh-only lifecycle events.
- **Verified receipt-only completion:** preserve immutable verified receipt outcome but keep route/activity nonnavigable when current authority is absent/retired.
- **Malformed/ambiguous/conflicting binding:** no route, activity, Task lifecycle, or child operator ownership; unrelated parent/child state remains.

#### Generation transition

On any A change, under application lane:

1. advance generation;
2. retire old session/message/page/aggregate/permission/question tickets and route/activity/navigation ownership;
3. reject all old-generation events/GETs;
4. validate/hydrate new child session and exact turn;
5. publish only new-authority outcomes.

Previous/current parent fanout goes once to both affected custom parent routes. Same-parent A→B still follows full retirement. Cold baseline uses typed-L2 `/children`, exact session GET, A validation, exact child-turn GET before publication. Retire on any A change, reparent/delete/reset/switch/attachment/snapshot/shutdown/disposal/tombstone.

### 5. Exact semantic field-path manifests

All structural identity paths are 1–4,096 UTF-16 units plus required prefix/schema. The canonical manifest names exact paths and every deliberately retained alias.

#### Event/session/catalog/protocol paths

- `EventV2.id`
- `EventV2.aggregateID` / session aggregate
- `session.id`
- `message.id`, `message.sessionID`, `message.parentID`
- `part.id`, `part.sessionID`, `part.messageID`
- catalog `markerID`, `startMessageID`, `summaryMessageID`, anchor/pivot/invalidation marker IDs
- session transition `previousParentSessionID`, `parentSessionID`
- protocol envelope `compaction_owner_message_id`, `compaction_replay_source_message_id`
- taskOrigin canonical paths:
  - `session.metadata.taskOrigin.parentSessionId`
  - `.sourceMessageId`
  - `.toolCallId`
  - `.childSessionId`
  - `.childTurnMessageId`
  - `.agent` when agent is routing authority

#### Parent Task message/part paths

- `message.parts[].callID`
- `message.parts[].state.input.task_id`
- `message.parts[].state.input.agent`
- `message.parts[].state.input.background` is an enum/bool authority fact, not an ID
- `message.parts[].state.metadata.parentSessionId`
- `message.parts[].state.metadata.sessionId`
- `message.parts[].state.metadata.childSessionId` when retained
- `message.parts[].state.metadata.childTurnMessageId`

#### Permission paths

- asked/read: `permission.id`, `permission.sessionID`, `permission.tool.messageID`, `permission.tool.callID`
- replied: `permission.sessionID`, `permission.requestID`
- exact EventV2 `properties` aliases, custom compact projection paths, aggregate response DTO paths, and C# DTO property paths for each above

#### Question paths

- asked/read: `question.id`, `question.sessionID`, `question.tool.messageID`, `question.tool.callID`
- replied/rejected: `question.sessionID`, `question.requestID`
- exact EventV2 `properties` aliases, custom compact projection paths, aggregate response DTO paths, and C# DTO property paths for each above

#### Compact routing paths

- custom envelope directory/project/workspace routing identity where semantically an identity
- child compact operation `childSessionID`, `previousParentSessionID`, `parentSessionID`
- catalogTarget `messageID`

Generated manifest includes all exact producer, official ingress, internal `.2`, custom projection, import/replay/history, persistence, L2/L5 decode, and C# DTO aliases. Untyped `Record<String,Any>` and plain strings require these semantic entries; branded schema walking is supplemental only. Source-policy test fails any accepted path absent from manifest or any manifest path with no live schema/consumer.

Provider/model labels, visible text and files retain their owning contracts. Agent identifiers used as routing authority follow the structural identity bound; executionMode/background is enum/bool, not an ID.

Enforce at production/HTTP/ingress/EventV2/custom/protocol/task/operator/import/replay/persistence/C# decode. Transactional rollback on any breach.

Cursor remains canonical base64url `{id,time}`, max 32,792 ASCII bytes/units, bounded ID, safe nonnegative ms; reject before DB; Runtime opaque.

### 6. Typed reads and universal coordinator

One-cut message page/get. Typed L2: message page/get, noReply, catalog, neighborhood, active/child session/message/page, `/children`, diff, permission/question aggregate. Compact notification exact GET; removal tombstone; delta preframed; session GET.

Coordinator owns generations including ChildBindingGeneration, physical/semantic state, tombstones/completions/orphans/aliases, overlays, catalog, normal/region demand, full child authority/tickets, revert, snapshots, journal. Every event/response/read tickets and journals install. Baseline subscribes first and hydrates active/children/catalog/current seam. Demands/revert/lifecycle/drain follow V6 unchanged.

### 7. Turns, Controls, snapshots

Runtime derives Working/final from semantic rows; Controls use one stable virtualizing ItemsRepeater/StackLayout preserving current compact/replay/Working/final/predecessor/copy-only/focus/anchor/one-open behavior and no new chrome. Snapshot body/cursor/demand/revision-free and hydrates one coordinator baseline.

## Limits

L1 100 catalog rows/no total cap; L2 83,886,080 bytes, 80,000,000 units, combined 201,326,592, depth64, 4m tokens, 1.5m nodes, exclusive30s; L3 preview512; L4 one descriptor/control; L5 same data/memory/depth/token/node + line83,890,176 + identity4096 + exclusive30s complete-event deadlines. All conjunctive, fail once/no partial/retry/failover. Delta fragments prepublication. No aggregate region/history cap.

## UI Brief

Preserve current dense disclosure/`+`/`-`/pointer/keyboard/automation/focus/anchor/one-open; flat keyed OpenCode/Avalonia virtualization; no new icon/toolbar/card/scroller/list/partial UI. Later Avalonia/Windows proof not run.

## Deterministic Proof Matrix

Retain EC-01–EC-50 and add:

| ID | Class |
| --- | --- |
| `EC-51` | unchanged structural tuple with Fresh→Supplied, supplied child mismatch, agent/mode/metadata authority change, uniqueness conflict; generation retirement and reverse GET |
| `EC-52` | Fresh-only lifecycle versus Supplied resumed activity/no Fresh events versus receipt-only nonnavigable completion |
| `EC-53` | every exact Task/permission/question producer→EventV2/custom/import/replay/persistence/C# field path at 1/4096/4097, duplicates/conflicts, rollback, omitted-path manifest failure |

Coverage manifests reject unclassified event/identity/authority/operation tuples. Gate commit/projection/acceptance/reducer/query/session/children/message/part/response/install/Controls. Exact sidecar gates authority replacement/routing and identity paths. No timing guesses/retries.

## Deletion/Preservation and Implementation Sequence

Delete all old transcript window/index/lease/range/turn/retry/stale/static-owner APIs/source/tests/docs/generated and dedicated incident diagnostics; preserve official V1/.1 through adapters, generic diagnostics/safety/child-task limits/actions/historical plans. Update custom schemas/manifests/task-activity/current-state/control/transcript/smoke/test/provenance docs and Zellij generalized drain.

Implementation sequence: failing manifests/EC/gates → schema/reconciler/classifier/APIs → internal/official adapters → custom streams/parent fanout → clean Core contracts → universal coordinator/child authority/demands/revert/snapshot → flat Controls/drain → complete deletion → focused/build/fast/slow/exact/generated/docs/Windows proof → clean upstream/parent local commits; no publish without authorization.

Validation status: **not run — planning only**.

## Coverage and Saturation Register

| Obligation | V6 result | V7 repair | Verification |
| --- | --- | --- | --- |
| child authority/generation | `P1-V6-01` | complete fingerprint, any-proof-change generation, exact class outcomes | targeted pending |
| semantic field paths | `P1-V6-02` | canonical Task/operator paths and aliases | targeted pending |
| prior event/identity/profile mechanisms | V6 otherwise coherent | unchanged | carry forward after applicability |
| comprehensive V3 baseline | applicable to unchanged mechanisms | unchanged | carry forward |
| implementation/runtime/manual | later proof | routes explicit | not applicable to planning verification |

## Expansion Options

Progressive regions, faster batching/streaming, simultaneous expansion, legacy migration, V2 bodies, durable disconnect replay, empty successful summaries, alternate child-route index remain excluded absent promotion. None blocks Candidate B.

## Done and Manual Ledger

- [x] Preserve V0–V6.
- [x] Complete V6 targeted review.
- [x] Consolidate `P1-V6-01/02` into V7.
- [x] Freeze V7.
- [ ] Run targeted verification.
- [ ] Declare planning saturation if clean; otherwise create/verify next version.
- [ ] Implement only after later explicit prompt.

| Manual item | State | Effect | Bypass |
| --- | --- | --- | --- |
| V7 verification | pending | blocks saturation | none |
| executable/exact-sidecar | not run | no correctness claim | later implementation |
| Avalonia/Windows | not run/operator-owned | visible acceptance unproved | no WSL substitute |
| existing idle candidate | rejected evidence | must not be staged/extended | later delete/replace |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / TARGETED(P1-V6-01, P1-V6-02 plus material adjacency)` against V7. If clean, reconcile unchanged comprehensive baseline and declare planning-saturated. Do not implement.
