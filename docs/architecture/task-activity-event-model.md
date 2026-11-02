# Task Activity State-Plus-Stream Model And Verified Repair (Historical V1)

Retained regression/repair evidence for the former V1 Task mechanism. Native 2.2.5 uses typed Subagent origin and invocation receipts, not the child-message crawler/state-plus-stream implementation below. Current authority is [transcript projection](../reference/transcript-projection.md#native-tools-and-exact-child-tasks); historical real-provider observations do not prove native quality or restore deleted owners.

## Status

- The Task secondary-line regression is repaired through one bounded state-plus-stream lifecycle; no aggregate-event, polling, or conditional fallback path was added.
- A single absent or blank-string optional `task_id` matches upstream fresh-Task semantics. Nonblank strings are supplied/resumed, and duplicate or non-string values remain fail-closed.
- Each exact fresh foreground Task waits for stable `Running` state, initializes current child activity from bounded `session.messages(childSessionId)` state, merges canonical live `message.part.updated` observations received during initialization, and continues from the live stream. An exact supplied invocation uses that same lifecycle only when the supplied child id and private child-turn boundary agree across parent metadata, child origin, and child prompt; assistant activity and completion totals are filtered to that turn. Reconnection repeats exact-turn initialization.
- One post-repair real-provider Live Smoke with the exact selected sidecar, `build`, and `openai/gpt-5.6-luna`/`low` showed the existing running secondary line and final count/duration line in the rendered headless `OpenCodeControl`.

## Proven Change Chronology

| Commit | Child activity behavior |
| --- | --- |
| `14bca04` | Pre-repair baseline; aggregate child `message.updated` activity extraction still existed. |
| `67f3dc0` | Initial pending-observation candidate; aggregate `message.updated` activity extraction still existed. |
| `6094461` | Removed/deauthorized aggregate `message.updated` child activity extraction and retained edge `message.part.updated` plus status processing. |
| `3b93c6f`, `ef27438`, `7857192` | Inherited the aggregate-path removal while hardening expiry, lifecycle, disqualification, and generation behavior. |

The removal at `6094461` was intentional at the time: planning/source review classified `message.part.updated` as canonical and treated `message.updated` part arrays as noncanonical, potentially ambiguous, and potentially unbounded. That classification overrode the observed product precedent without a representative live-provider UI proof. The operator repeatedly asked whether a working path had been deleted; aggregate activity extraction was removed at `6094461`, but the current selected sidecar contract also confirms that restoring that historical shape is not the correct forward repair.

## Working Aggregate Observation Path

Before `6094461`, child activity accepted a `message.updated` event carrying a child message and its current `parts[]`. The runtime parsed identified tool parts and projected the latest safe title or observed tool-call count.

This path had an important state-recovery property:

1. an individual tool-part edge could occur before exact parent/child Task binding existed;
2. the edge could be missed, rejected, or arrive in an inconvenient order;
3. a later aggregate message update still carried the current identified parts;
4. after exact/fresh/foreground authorization existed, the runtime could derive the current secondary-line observation.

The aggregate event supplied observations, not binding authority. Exact structural Task identity and freshness/provenance gates still owned publication. Its apparent value was snapshot-like catch-up across event-order races.

The exact selected sidecar source now defines `message.updated` as session/message information only and `message.part.updated` as the event carrying a complete part. The selected sidecar's own run client initializes subagent detail from bounded `session.messages(childSessionId)` state and then consumes live part events. Therefore, a `message.updated` payload with an embedded `parts[]` array is not the current authoritative protocol and must not be restored as a compatibility fallback.

## Rejected Pre-Repair Edge-Only Candidate

The rejected candidate used `message.part.updated` for low-latency child tool activity and `session.status` for retry/status observations. Unknown same-directory activity could enter a bounded private pending state and later promote after one exact/fresh/foreground binding.

That path was edge-triggered:

- it can update immediately when the expected event is emitted and delivered;
- it observes one transition rather than reconstructing the current child message;
- it depends on the live sidecar/provider route emitting the expected envelope and shape;
- without a later state-bearing recovery source, a missed or differently-shaped edge can leave no secondary-line data.

The candidate's deterministic fake-server tests manufactured `message.part.updated`. Its selected-sidecar test proved an attached Control result for one deterministic provider scenario, but did not establish that the operator's configured provider/model and Windows development route supplied activity through the same event source. The Windows result is the stronger evidence for the exercised live route: the expected second line remained absent.

## Verified Live Failure Mechanism

Seven authorized Live Smoke parent submissions were used; the final representative runs explicitly required the child scout to call Glob. The evidence established all of the following without model-response acceptance checks:

1. the parent Task acquired one exact live child origin with an origin agent present and `OriginBackground=false`;
2. the fresh Task invocation carried a single blank-string optional `task_id`;
3. upstream Task execution treats a blank/falsy `task_id` as a new session, but the pre-repair `ClassifyTaskInputSource` classified any present blank string as `Malformed`;
4. `FreshForegroundInvocation` therefore remained false even though identity, agent, and foreground provenance were exact;
5. runtime publication requires `InputClassification=Fresh`, so every known-child event remained a same-directory candidate and was rejected as definitively disqualified;
6. the bounded collector hit no retention cap and its sampled parent-runtime diagnostics contained no child `tool` part edge—only child text, reasoning, step, status, and message information events; this does not claim the upstream sidecar never emitted an edge before observation;
7. the authoritative bounded child-message query contained a completed `glob` tool part with title and stable part/message/call/session identifiers;
8. the rendered parent Task stayed visibly running while runtime activity summaries remained empty, reproducing the missing secondary line.

The immediate gating bug was the blank optional `task_id` contract mismatch. Independently, the authoritative child state proved that this real tool observation could not be reconstructed from the parent runtime's received edge set alone.

## Implemented Canonical Mechanism

The repair uses one defined state-plus-stream subscription lifecycle:

1. Match upstream Task semantics exactly: a single absent or blank-string `task_id` is a fresh Task; a nonblank string is a supplied/resumed Task; duplicate or non-string values remain malformed/fail-closed.
2. Continue using exact live parent/message/tool/child identity plus agent and foreground provenance as publication authority.
3. When one exact fresh foreground child binding reaches stable `Running` state, initialize its bounded current activity from the authoritative `session.messages(childSessionId)` route. For supplied/resumed bindings, additionally require exact supplied-child and child-turn agreement. Start the same one-shot initialization after the child user-boundary ownership event or after a canonical valid tool edge retained before/after exact-running promotion; in every case the snapshot must prove that exact user boundary before publication and only assistant messages whose `parentID` equals it are included. Pending observations remain unpublished and are discarded when authority does not resolve exactly. Task events remain fresh-only.
4. Use `message.updated` only to establish bounded user/assistant message ownership. Buffer same-child `message.part.updated` observations while initialization or ownership is pending, then merge/deduplicate authorized observations by stable message/part/call identity and continue with those live edges for low-latency updates. Require one unique valid `running`/`completed` state; malformed state, pre-ownership overflow, and part/call/ownership conflicts fail the invocation without publication.
5. Repeat the same initialization only when a new binding generation or event-stream reconnection starts. Do not poll, parse `message.updated` part arrays, or switch mechanisms after an edge appears absent.
6. Keep bounded part/message counts and identifiers, normalize presentation strings, publish summary-only data, and never expose child transcript/tool input/output through the control contract.

This is the selected sidecar's identifiable contract: authoritative state establishes the starting point and the live part stream advances it. Initialization failure remains fail-closed until a new binding generation or reconnection; live edges are not used as a fallback.

## Repair Validation

The implemented repair is covered by:

1. the repo-selected real sidecar runs with the normal authorized WSL development profile;
2. the requested real model/variant and `build` primary agent are verified without fallback;
3. pre-repair redacted cumulative event provenance and authoritative child-state shapes identify the failure without serializing raw payloads/input/output;
4. pre-repair rendered evidence reproduces the running exact Task with positive bounds and the missing secondary line;
5. that regression evidence captures exact binding, completed child state, and the real Glob tool part;
6. deterministic state initialization, exact resumed-turn ownership/isolation, missed-boundary and tool-before-ownership ordering, prebinding and pending-to-running tool promotion, malformed-state rejection, full-buffer identity conflict, in-flight edge merge, richer canonical ordering preservation, reconnection, pending-to-supplied exclusion, initialization-failure, stale undo, disposal-drain, and blank-input classification tests;
7. the canonical fast command with exact reruns for unrelated suite-only races, plus a passing 54-test selected-sidecar `Risk=RuntimeSidecar` suite;
8. one exact-final-candidate real-provider run where initialization completed, an exact-bound live Glob part was applied, the running control rendered `↳ Glob: …`, and completion rendered `↳ 1 toolcall · 21.8s`.
9. one explicitly approved resumed-candidate real-provider submission where two exact parent Task rows reused one child, the fresh receipt remained `↳ 1 toolcall · 3.4s`, the supplied row rendered `↳ Glob: …` while running, and that row finalized independently as `↳ 1 toolcall · 3.3s`.

The Live Smoke tool is manual, opt-in evidence. It must not become CI, a model-response scorecard, a gold-answer fixture, or an LLM-as-judge test suite.

## Current Boundaries

- The real-provider results verify both fresh and supplied/resumed functional behavior for the observed runs; they do not claim that arbitrary model responses or tool choices are deterministic.
- The repair does not restore noncanonical `message.updated.parts[]`, add polling, or retain a hidden fallback.
- Child transcript, tool input/output, raw identifiers, routes, headers, and initialization failures remain private and absent from the control contract.
- The pre-repair runs remain valid regression evidence; the exact-final fresh run plus the explicitly approved supplied/resumed run are the real-provider acceptance observations for the implemented repair.
