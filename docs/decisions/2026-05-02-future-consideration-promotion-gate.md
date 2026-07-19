# Future Consideration Promotion Gate

Date: 2026-05-02

Status: Accepted; superseded in part by the 2026-07-19 unattended-resolution policy

## Supersession Note

`AGENTS.md` and `docs/playbooks/future-consideration-promotion-gate.md` supersede this decision's mandatory mid-run question behavior. Speculative items still remain out of current scope by default, but agents now inspect available current authority, continue unaffected work, and block only a path that depends on an unresolved current contract or scope decision. The original rationale and non-promotion rule remain valid historical context.

## Decision
Future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational items are not current obligations by default.

Before promoting any such item into active implementation scope, a current gap, roadmap obligation, public API or compatibility promise, validation requirement, current-plan routing, or completion criteria, the agent must stop and ask the user for an explicit current-scope decision.

This gate does not block routine current-scope work, targeted supersession notes that only prevent stale guidance, or docs wording that clearly labels an item as future-only or out of scope.

Chat-only future-consideration items are non-authoritative by default. During write work, if the user explicitly promotes one into current scope, record that answer durably in the active plan or relevant authority doc before relying on it.

After compact, compaction, resume, or context loss, only the explicit current user request, current authority docs, and active plan count as scope. Transient future context from earlier conversation does not become current scope unless the user explicitly re-promotes it.

## Required Taxonomy
When a planning or docs decision could be shaped by ambiguous future context, classify the item using the practical taxonomy in `docs/playbooks/future-consideration-promotion-gate.md`:

- locked/current scope
- current gap
- future consideration
- external/upstream-owned possibility
- explicit non-goal/rejected
- historical evidence
- advanced escape hatch
- capability-gated optional seam
- user decision needed
- superseded/removed

If the classification changes the plan, API, code, docs, validation, routing, or completion criteria, ask before proceeding.

## Rationale
Speculative planning items are useful when they are clearly labeled, but they create implementation knots when future ideas silently become plan obligations or public promises. This repo already separates current authority from historical execution records; this gate applies the same discipline to transient and future-looking context.

The rule keeps future ideas available as evidence without allowing them to redirect current work, validation, or handoff criteria unless the user makes a current-scope decision.

## Consequences
- Plans must distinguish current gaps from future considerations and historical evidence.
- Agents should ask one direct scope question when a speculative item would materially change the work.
- Agents should not delete future-idea docs merely because they are out of scope; label and route them correctly.
- Completion can be blocked or incomplete only by current requested scope, current authority docs, active-plan requirements, or explicitly promoted user decisions, not by unpromoted speculative context.
