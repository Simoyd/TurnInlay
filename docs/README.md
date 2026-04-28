# Documentation Index

This index is the human-facing entry point for repo docs. It keeps current authority separate from historical execution records.

## Start Here
| Need | Read |
| --- | --- |
| Current repo truth | `docs/architecture/current-state.md` |
| Product boundary | `docs/architecture/product-boundary.md` |
| Public control/runtime contract | `docs/reference/control-contract.md` |
| Repo layout and wayfinding | `docs/architecture/repo-map.md` |
| Release/RC posture | `docs/reference/release-readiness.md` |
| Compatibility posture | `docs/reference/compatibility-versioning.md` |
| Accessibility acceptance | `docs/reference/accessibility-acceptance.md` |
| Current plan index | `plans/README.md` |

## Documentation Shape
The repo follows a lightweight docs-as-code model: docs live in Git, change with the code they describe, and should be reviewed as part of implementation work.

Use the Diataxis split as the default organization guide:

- `docs/reference/` for precise contracts, release posture, compatibility, and acceptance criteria
- `docs/architecture/` for product boundaries, current truth, and explanatory architecture notes
- `docs/decisions/` for durable decisions and policy records
- `docs/playbooks/` for repeatable operating procedures
- `plans/` for dated execution records, gap ledgers, and historical work traces

## Current RC Guardrails
- First RC is single/current-RID only for runtime sidecar support.
- First RC does not publish, download, bundle, validate, or claim a complete multi-RID custom sidecar matrix.
- `SampleHost` is a debug/proof sample, not a canonical ADE shell or polished public starter.
- Historical plans are evidence, not current authority, unless the current-state doc or `plans/README.md` routes to them.

## Maintenance Rules
- Keep `current-state.md` short enough to answer what is true now; move chronology to dated plans.
- Add supersession notes to hazardous historical plans instead of rewriting history.
- Prefer descriptive links and exact file paths.
- Do not pre-announce future features as shipped behavior.
- Keep release claims tied to recorded validation evidence.
