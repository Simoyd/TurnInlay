# Future Consideration Promotion Gate Playbook

Use this playbook when a future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational item could shape current work.

## Core Rule
Do not promote speculative or transient items into active implementation scope, current gaps, roadmap obligations, public API or compatibility promises, validation requirements, current-plan routing, or completion criteria unless the user explicitly makes that item current scope.

Stop and ask when the plan, API, code, docs, validation, routing, or completion criteria would differ depending on the item.

Do not stop for routine current-scope work, targeted supersession notes that only prevent stale guidance, or docs wording that clearly labels an item as future-only, historical, superseded, rejected, external-owned, or out of scope.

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
| User decision needed | The correct classification would change current work and is not settled. | Ask the user before editing or routing. |
| Superseded/removed | Previously discussed or planned item that current authority removed or narrowed. | Do not revive it without explicit user promotion and updated authority docs. |

## Stop/Ask Template
Use one short question when promotion is ambiguous:

```text
This item is currently only future/deferred/historical/transient context. Should I promote it into current scope for this plan/API/docs/validation change, or keep it explicitly out of scope?
```

If the user promotes the item during write work, record the decision in the active plan, decision record, or current authority doc that owns the affected scope.

## Transient Conversation Handling
- Treat chat-only future-consideration items as non-authoritative by default.
- A casual brainstorm, maybe-someday note, research lead, or prior conversation memory is not current scope.
- After compact, compaction, resume, or context loss, only the explicit current user request, current authority docs, and active plan count as scope unless the user explicitly re-promotes transient future context.
- If a transient item matters enough to affect current work, ask and then write the answer into durable docs during the same write task.

## Plan Ledger Template
Use this lightweight ledger row set in active plans when future-context classification is material:

| Item | Classification | Promotion decision needed? | Current-scope effect | User decision/evidence | Durable record |
| --- | --- | --- | --- | --- | --- |
| `<item>` | `<taxonomy value>` | `Yes/No` | `<none or exact effect>` | `<answer or not needed>` | `<plan/doc path>` |

If there are no material future-context items, a short statement is enough:

```text
Future-consideration promotion gate: clear; no speculative or transient item was promoted into current scope.
```

## Examples
- Current gap: `plans/README.md` routes command/action resolution as a current post-route gap; it can shape planning until superseded.
- Future consideration: multi-RID sidecar publication remains future release work; do not add validation requirements for it to first-RC current-RID tasks.
- External/upstream-owned possibility: a future upstream event replay protocol should be evaluated only if upstream ships one; do not keep it as an OpenCodeAvalonia-owned roadmap obligation.
- Explicit non-goal/rejected: do not create `samples/OpenCodeAvalonia.SampleOrchestration` from old plans; product-worthy integration belongs under `src/`, and only sample-shell/demo glue can justify a future shared sample helper.
- Advanced escape hatch: direct session/runtime APIs may remain advanced host seams without becoming the normal sample/debug path.
- Superseded/removed: event cursor replay wording in older plans is historical; do not reintroduce it as a current roadmap item.
