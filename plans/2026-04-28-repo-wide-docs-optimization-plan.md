# Repo-Wide Docs Optimization Plan

Date: 2026-04-28

## Status
- Status: implemented and ready for local task-branch commit
- Owner: current coordinating agent thread
- Branch: `ai/post-land-gap-check-20260428`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-post-land-gap-check-20260428`

## Goal
Clean and optimize the repo documentation as a system, not just one file. The requested scope is all repo docs: front-door docs, architecture notes, reference docs, decisions, playbooks, and the historical plans archive.

## External Best-Practice Inputs
- Diataxis: keep tutorials/how-tos/reference/explanation separate so one doc does not carry every user need.
- Google developer docs style: prefer project-specific style first, clarity and consistency, active voice, specific links, and caution around future/excessive claims.
- Write the Docs docs-as-code: keep docs in Git, review them with code, and validate docs changes through repeatable checks.

## Six-Lane Review Inputs
| Lane | Result |
| --- | --- |
| Front door docs | `current-state.md` had become a long chronology; `repo-map.md` duplicated the plan archive; docs needed a clearer authority hierarchy. |
| Architecture docs | Product boundary mostly held, but historical adapter strategy and upstream investigation notes needed supersession context. |
| Reference docs | `control-contract.md` mixed current contract and future notes; release/accessibility/compatibility docs needed clearer evidence/status language. |
| Decisions/playbooks | `codex-workflow.md` drifted on upstream publication; ADR supersession and docs-maintenance rules needed tightening. |
| Plans archive | `plans/README.md` needed route-by-area guidance and stronger warnings for visible/staged-context, sidecar, compaction, and pre-route plans. |
| Global hygiene | Top-level Markdown layout was clean, but historical sidecar wording, ambiguous path references, and long-doc navigation remained risks. |

## Done Ledger
| Item | State | Evidence |
| --- | --- | --- |
| Dispatch six xhigh read-only audit lanes | done | Six audit reports returned in the task thread. |
| Look online for docs best practices | done | Diataxis, Google developer docs style, Write the Docs docs-as-code, and Divio documentation system were reviewed. |
| Add durable plan for this cleanup | done | This plan. |
| Shorten live current-state dashboard | done | `docs/architecture/current-state.md` rewritten as current truth/gaps/validation dashboard. |
| Stop repo-map duplicating plan archive | done | `docs/architecture/repo-map.md` rewritten to route plans through `plans/README.md`. |
| Strengthen docs authority hierarchy | done | `docs/README.md`, `plans/README.md`, `docs/playbooks/docs-maintenance.md`, `README.md`, and `AGENTS.md` updated. |
| Add supersession notes to hazardous historical docs/plans | done | Adapter strategy docs, older workflow/sidecar ADRs, context/staged/fake-compaction plans, and stale official-sidecar matrices marked or reworded. |
| Clarify reference docs status | done | Contract, release, accessibility, compatibility, and website handoff docs now distinguish current contract, pre-release posture, evidence requirements, and website strategy. |
| Validate docs diff | done | `git diff --check` passed with line-ending warnings only; targeted stale-wording scan found no remaining high-risk phrases from this pass. |
| Commit handoff | pending | Commit after validation. |

## Acceptance Criteria
- A new reader can find current truth through `README.md`, `docs/README.md`, `current-state.md`, `repo-map.md`, and `plans/README.md` without reading the whole historical archive.
- Historical plans remain preserved but high-risk stale guidance has visible supersession routing.
- Current first-RC sidecar wording stays single/current-RID and custom-sidecar-only.
- SampleHost is consistently described as a debug/proof sample, not the product architecture authority.
- Reference docs distinguish current public contract from pre-release, advanced, design-only, and future material.
- Docs-only validation is run and recorded before the task-branch commit.

## Validation Plan
- `git diff --check`
- targeted stale-wording scans for official sidecar, multi-RID RC, old context-byte/composer staging, and stale active-plan routing
- inspect `git diff --stat` and `git status --short`

Product build/tests are not required for wording-only docs changes unless this pass changes commands, contracts, or validation policy.

## Validation Results
- `git diff --check`: passed; Git reported line-ending normalization warnings only.
- Targeted stale-wording scan for the high-risk phrases named in the validation plan: no files found after cleanup.
- `git diff --name-only` and `git diff --stat` reviewed to confirm this is docs-only.
- Product build/tests: not run because this pass changes documentation routing, supersession notes, and claim wording only.
