# Documentation Index

This index is the human-facing entry point for repo docs. It keeps current authority separate from historical execution records.

## Start Here
| Need | Read |
| --- | --- |
| Agent/contributor workflow | `AGENTS.md` |
| Build, test, and sample run path | `README.md` |
| Current repo truth | `docs/architecture/current-state.md` |
| Product boundary | `docs/architecture/product-boundary.md` |
| Public control/runtime contract | `docs/reference/control-contract.md` |
| Repo layout and wayfinding | `docs/architecture/repo-map.md` |
| Release/RC posture | `docs/reference/release-readiness.md` |
| Compatibility posture | `docs/reference/compatibility-versioning.md` |
| Accessibility acceptance | `docs/reference/accessibility-acceptance.md` |
| Current plan index | `plans/README.md` |
| Manual blocker/bypass workflow | `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` |
| Accessibility validation policy | `docs/decisions/2026-04-28-accessibility-post-rc-validation-policy.md` |
| Windows worktree/submodule cleanup | `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` |

## Authority Hierarchy
When docs disagree, use this order:

1. `AGENTS.md` for workflow mechanics, write boundaries, branch authority, completion integrity, and final handoff rules.
2. `docs/decisions/` for locked product, runtime, sidecar, and process policy.
3. `docs/architecture/product-boundary.md` for the normative product-vs-sample and host-vs-control split.
4. `docs/architecture/current-state.md` for live implementation truth and current gaps.
5. `docs/reference/control-contract.md` for host-facing API and lifecycle contracts.
6. `plans/README.md` for current plan routing and historical-plan warnings.
7. Dated plans as execution evidence only, unless a current authority routes to one.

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
- Obvious accessibility improvements should be included when UI is touched, but formal accessibility validation is post-RC unless a later plan opts in.
- Historical plans are evidence, not current authority, unless the current-state doc or `plans/README.md` routes to them.

## Maintenance Rules
- Keep `current-state.md` short enough to answer what is true now; move chronology to dated plans.
- Add supersession notes to hazardous historical plans instead of rewriting history.
- Prefer descriptive links and exact file paths.
- Do not pre-announce future features as shipped behavior.
- Keep release claims tied to recorded validation evidence.
- Keep `repo-map.md` as path wayfinding; do not duplicate the full plan archive outside `plans/README.md`.
- For nontrivial write or durable handoff work, keep manual blockers, unavailable resources, product decisions, and bypass/fallback use in the active plan's `Manual Blocker And Bypass Ledger`; read-only reviews report recommended ledger rows without creating plans.
