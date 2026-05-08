# Accepted Agent Workflow Documentation Cleanup Plan

Date: 2026-05-08
Status: Implementation complete; validation passed; awaiting local task-branch commit
Branch: `ai/agent-docs-cleanup`
Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-agent-docs-cleanup`

## Scope

Implement the accepted OpenCodeAvalonia agent-workflow documentation cleanup:

- Do not change repo guidance for rejected findings #1 or #2; external OpenCode/global agent injection/config is out of scope.
- Unify validation guidance.
- Slim and route `AGENTS.md` so must-read content stays compact and detailed procedure lives in playbooks/reference docs.
- Narrow plan/ledger ceremony so small mechanical multi-file edits do not require dated plans/ledgers/docs ceremony.
- Preserve required merge-conflict branch-intent investigation with two high-reasoning/xhigh lanes.
- Preserve the 2-3 read-only `gpt-5.5`/`xhigh` lane gate before foundational workflow-policy edits unless the user explicitly narrows an emergency fix.
- Split read-only/write dispatch templates.
- Harden closeout cleanup against unknown ignored/untracked artifacts.
- Make fastpath `-TaskWorktree` mandatory in docs and script if the script still allows omission.
- Fix stale `dev` vs fetched `origin/dev` wording.
- Add foundational workflow-policy gate reminder to docs-maintenance.
- Fix test-selection stale wording/timeout inconsistency.
- Narrow older workflow-script ADR mutation-target wording.
- Clean `plans/README.md` routing so current authority is separate from historical implementation records.
- Do not implement protected-root override semantics in this pass.

## Assumptions And Unknowns

- Product .NET build/tests are not required unless script changes create a need beyond parser-safe validation; this pass changes documentation and agent workflow scripts, not product/runtime/public contracts.
- PowerShell parser checks are sufficient script validation when paired with source inspection and docs scans because merge/fastpath scripts must not be run as expected-failure probes.
- No manual provider credentials, sidecar artifacts, release signing, or external file mutations are needed.

## Foundational Workflow-Policy Gate Evidence

Semantic workflow-policy documentation edits require 2-3 read-only `gpt-5.5`/`xhigh` investigate lanes before implementation. Gate satisfied before editing with three read-only lanes:

| Lane | Task/session id | Scope | Verdict | Synthesis |
| --- | --- | --- | --- | --- |
| AGENTS/current authority/plan ceremony/validation | `session-id-1099` | `AGENTS.md`, docs index, current-state, plans index, docs-maintenance, codex workflow | Sound cleanup direction; needs targeted narrowing pass | Keep invariants in `AGENTS.md`, route procedure to playbooks, unify validation around `test-selection.md` and `docs-maintenance.md`, preserve conflict/foundational gates, narrow small-mechanical edit plan exemption with negative criteria. |
| Fastpath/scripts/cleanup/ADR wording | `session-id-1098` | workflow script playbook, worktree/branch and scripts ADRs, preflight decision, Windows cleanup decision, fastpath script | Needs implementation before close | `-TaskWorktree` still optional in script/docs; cleanup fallback can delete unknown ignored artifacts; update docs/script cleanup classification and narrow older mutation-target wording. |
| Dispatch/test-selection/docs-maintenance/codex | `session-id-1097` | dispatch prompt standard, docs-maintenance, test-selection, codex quick reference | Cleanup warranted | Split read-only/write templates, scope plan/ledger ceremony to nontrivial/durable/semantic/non-mechanical write work, add foundational gate reminder, fix stale test timing/timeout wording. |

Coordinator synthesis: implement a targeted docs/script cleanup without protected-root override semantics; do not weaken merge-conflict two-lane review or foundational policy gate; make docs and script behavior agree for mandatory `-TaskWorktree` and cleanup artifact classification.

## Flat Done Ledger

| Item | Status | Evidence / done when |
| --- | --- | --- |
| Read required authority docs | Complete | `AGENTS.md`, `docs/README.md`, `docs/architecture/current-state.md`, `plans/README.md`, relevant playbooks/decisions read before edits. |
| Create exclusive task worktree | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug agent-docs-cleanup`; verified root/branch/status for `ai/agent-docs-cleanup`. |
| Satisfy foundational workflow-policy gate | Complete | Three read-only investigate lanes recorded above. |
| Create active plan with blocker ledger | Complete | This plan exists with flat ledger and Manual Blocker And Bypass Ledger. |
| Update `AGENTS.md` validation, routing, ceremony, cleanup summaries without weakening gates | Complete | `AGENTS.md` now routes detailed procedures to playbooks, narrows plan ceremony, preserves merge-conflict and foundational gates, and summarizes cleanup artifact classification. |
| Update workflow script playbook and decisions | Complete | Fastpath mandatory, cleanup artifact classification, fetched `origin/dev`, mutation-target wording, manual-blocker ledger scope, and Windows cleanup posture aligned across current playbooks/decisions. |
| Update dispatch/docs-maintenance/test-selection/codex/docs index/current-state/plans index | Complete | Read-only/write templates split; semantic workflow-policy gate reminder added; stale timing/timeout wording fixed; current authority separated from historical implementation records. |
| Update script behavior for mandatory `-TaskWorktree` and cleanup classification | Complete | `agent-merge-to-dev-fastpath.ps1` no longer infers task worktree from current directory; shared cleanup helpers classify ignored/untracked artifacts and block unknown artifacts before task-worktree deletion paths. |
| Validate docs/script changes | Complete | Validation evidence recorded below. Product .NET build/tests are not applicable because product code/contracts/build/test/runtime behavior were untouched. |
| Commit local task branch handoff | Pending | Completed scoped changes need local task-branch commit; no push. |
| Completion integrity gate | Pending | Final audit after commit must verify every requested item complete or explicitly out of scope, blocker ledger clear, and handoff evidence present. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- `git diff --check`
- Conflict-marker scan over edited docs/plans/scripts.
- Targeted stale-wording scans for fastpath optional wording, stale `dev` creation wording, stale test timing/timeout wording, workflow-policy gate routing, and dispatch template mode separation.
- PowerShell parser checks for changed `.ps1` scripts.
- `git status --short`, `git diff --name-only`, and `git diff --stat` review before commit.
- Product .NET build/tests: not applicable unless changes expand beyond docs/workflow scripts or alter product/runtime/public contract behavior.

## Validation Evidence

| Check | Result | Evidence |
| --- | --- | --- |
| PowerShell parser checks | Passed | `[System.Management.Automation.Language.Parser]::ParseFile` passed for `scripts/agent-workflow-common.ps1`, `scripts/agent-merge-to-dev.ps1`, `scripts/agent-merge-to-dev-fastpath.ps1`, and `scripts/agent-recover-merge-closeout.ps1`. |
| `git diff --check` | Passed | Command completed with no whitespace errors; Git printed line-ending normalization warnings only. |
| Conflict-marker scan | Passed | `git grep -n -E '^(<<<<<<<|=======|>>>>>>>)' -- AGENTS.md README.md docs plans samples scripts` returned no matches. |
| Fastpath stale optional/inference scan | Passed | `git grep` found no `TaskWorktree is optional`, old optional usage, or fastpath `Get-Location).Path` inference matches in current fastpath docs/script scope. |
| Test-selection stale wording scan | Passed | `git grep` found no `2026-04-25`, `sub-1s/default suite`, `current sub-1s`, `any .*Speed=Slow`, or stale `live runtime` matches in `docs/playbooks/test-selection.md`. |
| Plan/ledger ceremony stale wording scan | Passed | `git grep` found no current-authority matches for `Before any multi-file write`, `Every nontrivial active plan`, or `nontrivial write or durable handoff work` in `AGENTS.md`, docs playbooks/decisions, or `plans/README.md`. |
| Foundational workflow-policy gate wording | Passed | `git grep` verified `AGENTS.md`, `docs/playbooks/docs-maintenance.md`, `docs/playbooks/codex-workflow.md`, and dispatch guidance include the `2`-to-`3` read-only `gpt-5.5`/`xhigh` gate wording. |
| Cleanup hardening/fetched-origin/dispatch agreement scans | Passed | `git grep` verified cleanup artifact-classification wording/code, fetched `origin/dev` wording, and split read-only/write dispatch wording across affected current docs/scripts. |
| `rg` stale-wording scan attempt | Failed then superseded | `rg` was unavailable in this environment; equivalent `git grep` targeted scans above passed. |
| Product .NET build/tests | Not applicable | This pass touched agent workflow docs/scripts only and did not change product code, public contracts, build/test files, runtime behavior, or sidecar expectations. |
