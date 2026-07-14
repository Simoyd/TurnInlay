# Task Activity Event Model And Paused Regression

## Status

- The Task secondary-line repair is paused while the reusable real-provider Live Smoke tool is built.
- The current task-branch product candidate is not manually accepted. Windows `run-windows.cmd` QA against the checkout reported the same regression after repeated attempts: the Task secondary line that existed before this work was absent.
- Do not treat the automated edge-event proof or the earlier `targeted-verified` source review as live UI acceptance. They proved the candidate's modeled path, not equivalence with the operator's working pre-change event path.

## Proven Change Chronology

| Commit | Child activity behavior |
| --- | --- |
| `14bca04` | Pre-repair baseline; aggregate child `message.updated` activity extraction still existed. |
| `67f3dc0` | Initial pending-observation candidate; aggregate `message.updated` activity extraction still existed. |
| `6094461` | Removed/deauthorized aggregate `message.updated` child activity extraction and retained edge `message.part.updated` plus status processing. |
| `3b93c6f`, `ef27438`, `7857192` | Inherited the aggregate-path removal while hardening expiry, lifecycle, disqualification, and generation behavior. |

The removal at `6094461` was intentional at the time: planning/source review classified `message.part.updated` as canonical and treated `message.updated` part arrays as noncanonical, potentially ambiguous, and potentially unbounded. That classification overrode the observed product precedent without a representative live-provider UI proof. The operator repeatedly asked whether a working path had been deleted; the correct answer is that aggregate activity extraction was removed at `6094461`.

## Working Aggregate Observation Path

Before `6094461`, child activity accepted a `message.updated` event carrying a child message and its current `parts[]`. The runtime parsed identified tool parts and projected the latest safe title or observed tool-call count.

This path had an important state-recovery property:

1. an individual tool-part edge could occur before exact parent/child Task binding existed;
2. the edge could be missed, rejected, or arrive in an inconvenient order;
3. a later aggregate message update still carried the current identified parts;
4. after exact/fresh/foreground authorization existed, the runtime could derive the current secondary-line observation.

The aggregate event supplied observations, not binding authority. Exact structural Task identity and freshness/provenance gates still owned publication. The aggregate's value was snapshot-like catch-up across event-order races.

## Current Edge-Only Candidate

The current candidate uses `message.part.updated` for low-latency child tool activity and `session.status` for retry/status observations. Unknown same-directory activity can enter a bounded private pending state and later promote after one exact/fresh/foreground binding.

This path is edge-triggered:

- it can update immediately when the expected event is emitted and delivered;
- it observes one transition rather than reconstructing the current child message;
- it depends on the live sidecar/provider route emitting the expected envelope and shape;
- without a later state-bearing recovery source, a missed or differently-shaped edge can leave no secondary-line data.

The candidate's deterministic fake-server tests manufactured `message.part.updated`. Its selected-sidecar test proved an attached Control result for one deterministic provider scenario, but did not establish that the operator's configured provider/model and Windows development route supplied activity through the same event source. The Windows result is the stronger evidence for the exercised live route: the expected second line remained absent.

## Correct Future Direction

Do not frame aggregate and edge processing as mutually exclusive.

- Use `message.part.updated` as the preferred low-latency observation path.
- Preserve or restore a bounded aggregate/state reconciliation path for catch-up when edges are missed, reordered, or unavailable.
- Treat both paths as non-authoritative activity observations.
- Continue requiring exact/fresh/foreground structural authorization before public summary projection.
- Deduplicate observations by bounded stable message/tool-part identity.
- Cap aggregate part inspection and retained identities; normalize bounded presentation strings before constructing summaries.
- Never expose or persist raw child transcript content through the summary path.

An edge is better for immediacy. A state-bearing aggregate or route reconciliation is better for recovery. Reliability requires edge-first processing plus bounded reconciliation, not edge-only processing.

## Required Evidence Before Resuming The Bug

The Live Smoke utility must exist before another product repair is presented for operator QA. A resumed repair should prove:

1. the repo-selected real sidecar runs with the normal authorized WSL development profile;
2. the requested real model/variant and `build` primary agent are verified without fallback;
3. redacted event provenance records which live event type supplied Task activity;
4. a real headless `OpenCodeControl` renders the running secondary line with positive bounds;
5. the same run captures completed behavior and, when separately authorized, child-Task behavior;
6. deterministic tests cover both edge immediacy and aggregate/reconciliation recovery;
7. no further Windows run is requested until the live headless scenario is green.

The Live Smoke tool is manual, opt-in evidence. It must not become CI, a model-response scorecard, a gold-answer fixture, or an LLM-as-judge test suite.

## Current Non-Claims

- The current branch does not prove that `message.updated` is the only live source.
- It does prove that removing the aggregate path did not preserve the operator-observed behavior.
- The exact event mix for GPT 5.6 Luna/low under the WSL development profile remains to be captured by Live Smoke.
- No further Task secondary-line product changes are authorized in the Live Smoke implementation scope.
