# Task Activity Event Model And Verified Regression

## Status

- The Task secondary-line product repair remains paused; this diagnostic scope did not change its behavior.
- The prompt-required observational Live Smoke now reproduces the regression with the exact selected sidecar, `build`, `openai/gpt-5.6-luna`/`low`, and a real rendered headless `OpenCodeControl`.
- Repeated read-only child Tasks were exactly bound and visibly running for multiple captured frames, but every frame retained zero child activity summaries and no secondary line.
- The failure mechanism is now verified below. The earlier deterministic edge-event tests modeled a payload that did not represent the complete real binding/input/event lifecycle.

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

## Current Edge-Only Candidate

The current candidate uses `message.part.updated` for low-latency child tool activity and `session.status` for retry/status observations. Unknown same-directory activity can enter a bounded private pending state and later promote after one exact/fresh/foreground binding.

This path is edge-triggered:

- it can update immediately when the expected event is emitted and delivered;
- it observes one transition rather than reconstructing the current child message;
- it depends on the live sidecar/provider route emitting the expected envelope and shape;
- without a later state-bearing recovery source, a missed or differently-shaped edge can leave no secondary-line data.

The candidate's deterministic fake-server tests manufactured `message.part.updated`. Its selected-sidecar test proved an attached Control result for one deterministic provider scenario, but did not establish that the operator's configured provider/model and Windows development route supplied activity through the same event source. The Windows result is the stronger evidence for the exercised live route: the expected second line remained absent.

## Verified Live Failure Mechanism

Seven authorized Live Smoke parent submissions were used; the final representative runs explicitly required the child scout to call Glob. The evidence established all of the following without model-response acceptance checks:

1. the parent Task acquired one exact live child origin with an origin agent present and `OriginBackground=false`;
2. the fresh Task invocation carried a single blank-string optional `task_id`;
3. upstream Task execution treats a blank/falsy `task_id` as a new session, but `ClassifyTaskInputSource` classifies any present blank string as `Malformed`;
4. `FreshForegroundInvocation` therefore remained false even though identity, agent, and foreground provenance were exact;
5. runtime publication requires `InputClassification=Fresh`, so every known-child event remained a same-directory candidate and was rejected as definitively disqualified;
6. the bounded collector hit no retention cap and its sampled parent-runtime diagnostics contained no child `tool` part edge—only child text, reasoning, step, status, and message information events; this does not claim the upstream sidecar never emitted an edge before observation;
7. the authoritative bounded child-message query contained a completed `glob` tool part with title and stable part/message/call/session identifiers;
8. the rendered parent Task stayed visibly running while runtime activity summaries remained empty, reproducing the missing secondary line.

The immediate gating bug is the blank optional `task_id` contract mismatch. Independently, the authoritative child state proves that this real tool observation cannot be reconstructed from the parent runtime's received edge set alone.

## Recommended Canonical Mechanism

Do not add a primary/fallback branch. Implement one defined state-plus-stream subscription lifecycle:

1. Match upstream Task semantics exactly: a single absent or blank-string `task_id` is a fresh Task; a nonblank string is a supplied/resumed Task; duplicate or non-string values remain malformed/fail-closed.
2. Continue using exact live parent/message/tool/child identity plus agent and foreground provenance as publication authority.
3. When one exact fresh foreground child binding is established, always initialize its bounded current activity from the authoritative `session.messages(childSessionId)` route. This is mandatory subscription initialization, not a conditional fallback.
4. Buffer same-child `message.part.updated` observations while initialization is in flight, then merge/deduplicate by stable message/part/call identity and continue with those live edges for low-latency updates.
5. Repeat the same initialization only when a new binding generation or event-stream reconnection starts. Do not poll, parse `message.updated` part arrays, or switch mechanisms after an edge appears absent.
6. Keep bounded part/message counts and identifiers, normalize presentation strings, publish summary-only data, and never expose child transcript/tool input/output through the control contract.

This is the selected sidecar's identifiable contract: authoritative state establishes the starting point and the live part stream advances it. It avoids both an unprovable edge-only assumption and an accidental legacy fallback.

## Evidence Gate Before Product Repair

The diagnostic prerequisites are now satisfied:

1. the repo-selected real sidecar runs with the normal authorized WSL development profile;
2. the requested real model/variant and `build` primary agent are verified without fallback;
3. redacted cumulative event provenance and authoritative child-state shapes identify the failure without serializing raw payloads/input/output;
4. a real headless `OpenCodeControl` reproduces the running Task with positive bounds and the missing secondary line;
5. the same run captures exact binding, completed child state, and the real Glob tool part;
6. the recommended repair has a defined state-plus-stream contract rather than aggregate fallback behavior;
7. no Windows run should be requested until a later implemented repair makes this real headless child-Task scenario show the secondary line.

The Live Smoke tool is manual, opt-in evidence. It must not become CI, a model-response scorecard, a gold-answer fixture, or an LLM-as-judge test suite.

## Current Non-Claims

- The diagnostic branch does not fix the Task secondary line.
- It does not claim that a specific model response or tool choice is deterministic; model behavior remained observational.
- It does prove that the representative exact child was rejected because blank `task_id` was classified malformed and that its authoritative stored Glob part was absent from the sampled parent-runtime child tool-edge set.
- It does not authorize restoring noncanonical `message.updated.parts[]`, adding polling, or retaining a hidden fallback.
