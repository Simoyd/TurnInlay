# Agent Docs Optimization Plan

Date: 2026-05-01

## Scope

Optimize repository documentation for agent-only operation after four read-only `gpt-5.5`/`xhigh` review lanes inspected the repo docs from separate perspectives.

This work is a documentation architecture pass only. It does not change product code, runtime behavior, sidecar policy, validation policy semantics, or the protected root checkout.

## Review Lane Record

| Lane | Task ID | Perspective | Mutation | Key synthesis |
| --- | --- | --- | --- | --- |
| 1 | `session-id-1182` | Product philosophy and boundary consistency | None | `AGENTS.md` and `control-contract.md` are overburdened; historical plans need stronger routing warnings. |
| 2 | `session-id-1181` | Agent workflow safety and online best practices | None | Keep mandatory instructions compact, script-backed, mode-based, and linked to playbooks. |
| 3 | `session-id-1180` | Information architecture and token efficiency | None | Add agent reading routes, reduce compaction duplication, add decision routing, and avoid turning plans into authority. |
| 4 | `session-id-1179` | Validation evidence and docs-as-operating-system quality | None | Add validation matrix, qualify cross-platform wording, and keep manual-ledger semantics visible. |

## Findings Synthesis

- Current authority is mostly correct, but agent startup is noisy because `AGENTS.md`, `current-state.md`, `control-contract.md`, and `plans/README.md` duplicate detailed chronology.
- The highest drift area is transcript/compaction projection wording. It should have one compact current reference route instead of long duplicated paragraphs in dashboard and plan-index files.
- Historical plans are useful evidence but risky for agents unless front-door docs make the current authority path obvious.
- Public README wording should distinguish Avalonia's cross-platform target from current Windows/current-RID validation proof.
- Agent-only docs should use mode selectors, authority hierarchy, status matrices, and exact file routes rather than human-facing narrative.

## Done Ledger

| Item | Status | Evidence target |
| --- | --- | --- |
| Run four read-only xhigh lanes | Complete | Lane task IDs above |
| Add active plan and ledger | Complete | This file |
| Add agent-first documentation route | Complete | `docs/README.md` |
| Add decision index/routing | Complete | `docs/decisions/README.md` |
| Centralize transcript/compaction projection authority | Complete | `docs/reference/transcript-projection.md` plus links from dashboard/contract/index |
| Qualify current validation/support wording | Complete | `README.md` and `docs/architecture/current-state.md` |
| Reduce obvious stale route footguns | Complete | `AGENTS.md`, `plans/README.md`, `docs/playbooks/docs-maintenance.md`, `docs/architecture/repo-map.md` |
| Validate docs-only change | Complete | `git diff --check`; anchored conflict-marker search; targeted stale-wording search |
| Commit local task branch | Complete | Initial docs commit `b47b986f4bb3`; latest `origin/dev` integrated by merge commit `bbb2d15` before final status reporting |
| Integrate latest `origin/dev` | Complete | Incoming manual-only CI docs/workflow update preserved from `origin/dev` commit `1f3da74` |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Run `git diff --check` for whitespace and conflict-marker safety.
- Search edited docs for conflict markers and stale high-risk phrases introduced by this pass.
- Product build/tests are not required because this pass changes docs only and does not change commands, code, runtime contracts, or sidecar behavior.

## Validation Result

- Initial docs validation: `git diff --check` passed with line-ending normalization warnings only.
- Initial conflict-marker and stale-positive wording searches: no matches.
- Product build/tests: not run; not applicable for this docs-only routing/reference pass.

## Latest Origin Dev Integration

- Integrated latest `origin/dev` after the docs refactor. The merge was clean and created merge commit `bbb2d15`.
- Incoming important delta preserved: `.github/workflows/ci.yml` is manual-only through `workflow_dispatch`, `docs/reference/release-readiness.md` documents that posture, `docs/architecture/current-state.md` records that GitHub CI is manual-only and local validation remains the current closure path, and `plans/README.md` routes to `plans/2026-05-01-disable-ci-plan.md`.
- Post-merge validation: `git merge-base --is-ancestor origin/dev HEAD` passed; `git diff --check origin/dev...HEAD` passed; anchored conflict-marker search found no matches; targeted stale-positive wording search found no matches outside this plan's validation prose before wording cleanup.
