# Plans Index

Plans are dated execution records. They are not automatically current authority after later work lands.

## Current Authority
| Area | Current file |
| --- | --- |
| Post-route gap ledger | `plans/2026-04-28-post-route-boundary-gap-check-plan.md` |
| Route-first `/turns` implementation record | `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` |
| Code-reduction options, with `/turns` now treated as landed for current-RID dev | `plans/2026-04-27-code-reduction-deknot-options-plan.md` |
| Locked incomplete non-reduction work, with later supersession notes applied | `plans/2026-04-27-locked-in-incomplete-work-plan.md` |

## Current First-RC Posture
- First RC is single/current-RID only for sidecar support.
- Multi-RID sidecar publication, release cache/download identity, and checksum/signature policy are future release work.
- Existing RID-aware resolver/provenance seams remain, but agents should not implement or validate other RIDs unless a later task explicitly changes the RC scope.

## Historical Records
Older files under `plans/` preserve execution evidence. When they conflict with `AGENTS.md`, `docs/architecture/current-state.md`, a current decision record, or this index, treat them as historical unless they contain a later explicit supersession note.

High-risk historical areas with known supersession notes:

- visible-context and staged-context interpretation plans from 2026-04-27
- pre-route deknot/gap plans that said no authoritative turn-boundary route existed
- compaction-collapse plans that predate route-backed `/turns` facts

## Adding Plans
- Create a dated plan for nontrivial work.
- Include a flat done ledger.
- Record validation and blockers honestly.
- Add a supersession note later if the plan becomes stale enough to mislead future agents.
