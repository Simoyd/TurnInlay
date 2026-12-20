# Future Consideration Promotion Gate Playbook

> Historical maintainer procedure, not instructions for this distribution. See [Contributing](../../CONTRIBUTING.md).

Use this playbook when a future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational item could shape current work.

## Core Rule
Do not promote speculative or transient items into active implementation scope, current gaps, roadmap obligations, public API or compatibility promises, validation requirements, current-plan routing, or completion criteria unless the current user request, current authority docs, or active plan explicitly makes that item current scope.

When the plan, API, code, docs, validation, routing, or completion criteria could differ, inspect the current user request, current authority docs, and active plan. If none promotes the item, keep it out of current scope and continue the unaffected work.

If a required path depends on an unresolved current contract or scope decision, block only that path and record the evidence gap and genuine human decision in the handoff. Do not interrupt an active run for speculative promotion, and do not stop routine current-scope work, targeted supersession notes that only prevent stale guidance, or docs wording that clearly labels an item as future-only, historical, superseded, rejected, external-owned, or out of scope.

## Practical Taxonomy
| Classification | Meaning | Normal action |
| --- | --- | --- |
| Locked/current scope | Required by the current user request, current authority docs, or active plan. | Implement, validate, document, and include in completion criteria. |
| Current gap | Missing work that current authority says is still in scope. | Route through the active plan or current gap ledger. |
| Future consideration | Plausible later work with no current commitment. | Label as future-only; do not implement or validate unless promoted. |
| External/upstream-owned possibility | Possible work owned by upstream, external providers, release channels, or host apps. | Do not make it a repo obligation; evaluate only if later promoted and sourced. |
| Explicit non-goal/rejected | A direction the repo has decided not to pursue. | Preserve the non-goal and stop if current work would reintroduce it. |
| Historical evidence | Execution record, prior plan, or prior investigation result. | Use as context only after checking current authority and supersession notes. |
| Advanced escape hatch | Supported only for advanced hosts or specialized integration paths. | Keep optional and clearly labeled; do not turn it into the normal path. |
| Capability-gated optional seam | Optional behavior that must fail closed unless runtime/artifact support is proven. | Keep gate/fail-closed behavior; do not claim broad availability. |
| Current decision unresolved | Available current authority does not settle a classification required by one path. | Block only that path, continue independent safe work, and record the evidence gap and genuine human decision in the handoff. |
| Superseded/removed | Previously discussed or planned item that current authority removed or narrowed. | Do not revive it unless the current user request, current authority docs, or active plan explicitly promotes it and the owning authority docs are updated. |

## Unattended Resolution
1. Inspect the explicit current user request, current authority docs, and active plan.
2. If they do not promote the item, classify it as future-only, historical, external-owned, rejected, or otherwise out of scope as the evidence supports.
3. Continue every current-scope path that does not depend on the unresolved item.
4. If one required path depends on a real unresolved current contract or scope decision, block that path with the exact evidence needed to resume and record the choice under `Human Decisions` in the final handoff.
5. If the user explicitly promotes the item in a later instruction, record the decision in the active plan, decision record, or current authority doc that owns the affected scope before relying on it.

## Transient Conversation Handling
- Treat chat-only future-consideration items as non-authoritative by default.
- A casual brainstorm, maybe-someday note, research lead, or prior conversation memory is not current scope.
- After compact, compaction, resume, or context loss, only the explicit current user request, current authority docs, and active plan count as scope unless the user explicitly re-promotes transient future context.
- If a transient item could affect current work but current authority does not promote it, apply the non-promotion default. If a required path cannot proceed without a current decision, block only that path and record the evidence needed to resume; write any later explicit promotion into durable docs before relying on it.

## Plan Ledger Template
Use this lightweight ledger row set in active plans when future-context classification is material:

| Item | Classification | Current authority unresolved? | Current-scope effect | Decision/evidence | Durable record |
| --- | --- | --- | --- | --- | --- |
| `<item>` | `<taxonomy value>` | `Yes/No` | `<none, affected-path blocker, or exact effect>` | `<authority, blocker, later explicit promotion, or not needed>` | `<plan/doc path>` |

If there are no material future-context items, a short statement is enough:

```text
Future-consideration promotion gate: clear; no speculative or transient item was promoted into current scope.
```

## Examples
- Current gap: `plans/README.md` routes command/action resolution as a current post-route gap; it can shape planning until superseded.
- Future consideration: multi-RID sidecar publication remains future release work; do not add validation requirements for it to first-RC current-RID tasks.
- External/upstream-owned possibility: a future upstream event replay protocol should be evaluated only if upstream ships one; do not keep it as an OpenCodeAvalonia-owned roadmap obligation.
- Explicit non-goal/rejected: do not create `samples/OpenCodeAvalonia.SampleOrchestration`; product-worthy integration belongs under `src/`, and sample-shell/demo convenience stays inside sample-host projects.
- Advanced escape hatch: direct session/runtime APIs may remain advanced host seams without becoming the normal sample/debug path.
- Superseded/removed: event cursor replay wording in older plans is historical; do not reintroduce it as a current roadmap item.
