# Preflight-First Agent Workflow Docs Cleanup Plan

Date: 2026-05-08

## Status
- Status: implemented and validation complete; local handoff commit is reported in the final response because the commit hash is produced after this file is committed
- Owner: current coordinating agent thread
- Branch: `ai/agent-docs-implementation`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-agent-docs-implementation`
- Scope type: semantic workflow-policy documentation change, docs-only implementation; workflow script code changes are not in this pass

## User Request
Continue cleaning up agent docs and optimize the git workflow. The current script-first workflow is producing bad operator behavior where agents run scripts that are known to fail and then do follow-up recovery. Investigate online, use xhigh subagents, favor lean worktree usage, and work the findings into repo docs while reporting remaining cleanup gaps.

## Synthesis
The workflow should be preflight-first and safety-invariant-first. Agents must inspect observable state before choosing a step. Native Git commands are the default way to satisfy known workflow preconditions; helper scripts are optional guarded wrappers for phases whose preconditions are already true, not probes to discover expected failure states.

This pass changes durable docs and decisions only. It does not edit `scripts/agent-*.ps1`; script splitting/preflight-only tooling remains a recommended future cleanup unless explicitly promoted.

## Read-Only Review Lanes
| Lane | Session | Mode | Scope | Verdict | Synthesis |
| --- | --- | --- | --- | --- | --- |
| Online workflow research | `session-id-1103` | read-only xhigh investigation with online research | Official Git/worktree/merge/push/workflow evidence plus scripting guidance | validated | Short-lived task branches and linked worktrees are appropriate; use explicit fast-forward/ancestry/refspec checks; small/simple guard scripts are preferable to monolithic judgment-heavy scripts. |
| Local script/docs audit | `session-id-1102` | read-only xhigh local audit | Current `AGENTS.md`, playbooks, decisions, and scripts | validated | Docs still over-center monolithic merge scripts and fastpath blockers; update docs to evaluate preconditions before script invocation and preserve useful guardrails. |
| Policy safety review | `session-id-1101` | read-only xhigh policy review | Safety posture for semantic workflow-policy change | validated | Safe if framed as preflight-first, not manual-Git-whenever-annoyed; add a new decision record and keep protected-root, worktree, validation, ancestry, cleanup, and ledger invariants. |
| Post-implementation safety review | `session-id-1100` | read-only xhigh review | Current uncommitted preflight-first docs implementation | minor gaps | Confirmed safety invariants were preserved; found one stale RC-plan script-first row and pending plan ledger/validation rows, both corrected before commit. |

## Online Evidence Baseline
- Official Git worktree docs: linked worktrees support multiple checked-out branches; clean removal/prune semantics matter for cleanup.
- Official Git merge docs: commit/stash local work before merge; `--ff-only` refuses unsafe non-fast-forward updates.
- Official Git push docs: explicit refspecs such as `HEAD:dev` target exactly one remote branch; force pushing is unsafe and rejected here.
- Git workflows / GitHub Flow guidance: short-lived topic branches are normal; fetch remote refs before integration; delete topic branches after merge.
- Shell/PowerShell scripting guidance: scripts should be small/simple, check return values, and expose informative failures or dry-run/preflight behavior when they orchestrate risky steps.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Reread `AGENTS.md` after compact/resume | Complete | Full `AGENTS.md` was read from the assigned task worktree before continuing. |
| Verify assigned task worktree | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` verified `ai/agent-docs-implementation` in the assigned worktree and no status output before edits. |
| Run required xhigh read-only lanes | Complete | Three lanes above satisfy the foundational workflow-policy change gate. |
| Freeze implementation scope | Complete | This plan scopes the pass to docs/decision/playbook updates; script code changes are future tooling unless promoted. |
| Implement preflight-first docs | Complete | Updated `AGENTS.md`, `docs/playbooks/agent-workflow-scripts.md`, `docs/decisions/2026-05-08-preflight-first-agent-workflow.md`, narrowed script/upstream/cleanup decisions, current-state, docs/decision/repo/plan indexes, derivative workflow docs, and stale shared-sidecar future-tense wording. |
| Run post-implementation review lane | Complete | Review lane `session-id-1100` found no safety-regression gaps and one stale RC-plan command row, which was fixed. |
| Validate docs-only changes | Complete | Validation results recorded below: diff review, `git diff --check`, conflict-marker scan, stale script-first wording scan, and status/diff/stat review completed. |
| Commit local task branch | Final handoff step | Commit hash is reported in the final response because it is produced after this plan file is committed. |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Script refactor/splitting | User concern that scripts should be fixed or broken up if they do not help all cases | Explicit promotion of script code changes, desired interface shape, and validation budget | Current request emphasizes agent-doc cleanup and working findings into docs; script code changes would require separate implementation/validation beyond docs-only cleanup | Document preflight-first workflow now; record future tooling gap for preflight-only/split closeout helpers | Not requested as current implementation scope | Explicitly out of scope for this pass | Report as recommended next cleanup gap |

## Validation Plan
- Review changed file list and diff to confirm docs/decision/plan-only scope.
- Run `git diff --check`.
- Search edited Markdown for conflict markers.
- Search for stale script-first phrasing and verify any remaining matches are supersession or historical context.
- Product build/tests: not applicable for docs-only workflow wording unless script code, build/test files, runtime behavior, or product contracts change.

## Validation Results
- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only; no whitespace-error output.
- Conflict-marker scan over Markdown with grep pattern `^(<<<<<<<|=======|>>>>>>>)`: passed; no files found.
- Stale script-first wording scan: reviewed. The remaining match is historical/supersession-context wording in the RC plan; the stale RC common-command row found by post-review was fixed.
- `git status --short`, `git diff --name-only`, and `git diff --stat`: reviewed; changed files are docs/decisions/playbooks/plans plus new preflight-first decision and this plan.
- Protected root status: checked clean after ensuring the active plan exists only in the assigned task worktree.
- Product build/tests: not run; not applicable for this docs-only workflow documentation change because no script code, product code, build/test files, runtime behavior, or public contracts changed.

## Completion Criteria
- `AGENTS.md` states preflight-first workflow and no expected-failure script probes while preserving all safety invariants.
- `docs/playbooks/agent-workflow-scripts.md` documents helper-script posture, preconditions, side effects, native merge/closeout phases, and recovery boundaries.
- Durable decisions route to a new preflight-first decision and narrow the earlier script decision without rewriting history.
- Current-state, docs indexes, plan index, repo map, and derivative workflow quick reference align with preflight-first workflow.
- Manual blocker/bypass ledger is reported.
- Docs-only validation is recorded.
- The task branch is committed locally.
