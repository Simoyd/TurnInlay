# First RC Docs And RID Scope Cleanup Plan

Date: 2026-04-28

## Goal
Lock first RC as single/current-RID only for sidecar support and reduce documentation ambiguity after the route-first `/turns` work and post-route gap check.

## External Guidance Used
- Diataxis: separate tutorials, how-to guides, reference, and explanation by reader need.
- Google developer docs style highlights: use clear, active, accessible, descriptive, non-overclaiming language.
- Write the Docs docs-as-code guide: keep documentation in version control, plain text, code review, and validation workflows.

## Done Ledger
| Status | Work item | Evidence | Done when |
| --- | --- | --- | --- |
| completed | Six xhigh review lanes | Runtime/RID docs, docs IA, README, best practices, plan cleanup, reference docs reviews returned findings | Findings synthesized into this plan and docs edits |
| completed | First-RC current-RID decision | `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md` | Decision locks no multi-RID sidecar work for first RC |
| completed | Docs index and plan index | `docs/README.md`, `plans/README.md` | Current authority is easier to find |
| completed | Docs maintenance playbook | `docs/playbooks/docs-maintenance.md` | Future agents have cleanup rules and canonical first-RC wording |
| completed | Public/reference docs updated | README, release, compatibility, control contract, accessibility, website handoff, current-state, repo-map, product-boundary | First-RC single/current-RID scope is visible in front-door docs |
| completed | Historical plan guards | visible/staged/context/deknot/compaction plan notes | High-risk stale guidance has supersession warnings |

## Validation
- Docs-only change.
- Validate with `git diff --check` and staged diff review.

## Remaining Docs Cleanup
- `current-state.md` is still too long; a later cleanup should shrink it into a concise dashboard and leave chronology in plans.
- `repo-map.md` still carries more plan inventory than ideal; `plans/README.md` is now the better long-term plan index.
- `control-contract.md` is useful but overloaded; later split candidates are transcript rendering and lifecycle reference pages.
