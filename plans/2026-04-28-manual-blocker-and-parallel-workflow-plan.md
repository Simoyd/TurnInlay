# Manual Blocker And Parallel Workflow Plan

Date: 2026-04-28

## Status
- Status: implemented in workflow docs
- Owner: current agent thread
- Branch: `ai/manual-blocker-ledger`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-manual-blocker-ledger`

## Goal
Fold the user's manual-resource and bypass concern into the repo workflow so future agents surface the boundary clearly every work unit.

The motivating problem: agents can build useful fallbacks or source-only proof when a resource is missing, then later status reports blur that fallback into completion. The workflow must force agents to say: the user wanted X, I could not supply Y, I used or proposed Z, and this is still blocked/incomplete unless the user accepts the changed scope.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Done Ledger
| Item | State | Evidence |
| --- | --- | --- |
| Add durable decision for manual blocker/bypass ledger | done | `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` |
| Update `AGENTS.md` workflow rules | done | Completion integrity, planning default, dispatch standard, and current truth updated |
| Update dispatch/head-down playbooks | done | Prompts now require the ledger and separate worktrees for write-capable parallel implementation |
| Update docs maintenance and plan index | done | `docs/playbooks/docs-maintenance.md` and `plans/README.md` point to the new workflow |
| Validate docs diff | done | `git diff --check` passed with line-ending warnings only; targeted grep confirmed the ledger appears in workflow docs |
| Commit local task branch | pending | Commit after validation |

## Parallel Work Interpretation
- Read-only subagents remain useful for audits and design reviews.
- Real parallel implementation should use separate agent threads, each with its own worktree and branch.
- Those branches may be temporarily broken during implementation, but every branch handoff must be honest: committed/validated, incomplete, or blocked.
- The coordinator integrates branches after review and validation; no shared-worktree write race is allowed.

## Validation Plan
- `git diff --check`
- targeted grep for new ledger terms in workflow docs
- `git status --short`

Product build/tests are not required because this is workflow documentation only.

## Validation Results
- `git diff --check`: passed; Git reported line-ending normalization warnings only.
- Targeted grep for `Manual Blocker And Bypass Ledger`, `manual blocker/bypass`, `separate task worktrees`, and `write-capable parallel`: confirmed the new workflow appears in `AGENTS.md`, dispatch/head-down/docs playbooks, docs index, current-state, plan index, this plan, and the new decision record.
- Product build/tests: not run because this is workflow documentation only.
