# Agent Workflow Tooling Plan

Date: 2026-04-28

## Purpose

Turn the repeated manual Git/worktree/submodule/merge closeout procedures into repo-local, agent-facing PowerShell scripts with clear preflight checks, explicit failure reports, and durable documentation.

The scripts are guardrails, not permission expansion. They must preserve the existing worktree-first workflow, no-out-of-repo-write boundary, submodule publication policy, and merge-to-`origin/dev` closeout rules.

## Scope

- Add repo-local scripts for task worktree creation, local task commits, OpenCode submodule branch/publication checks, and merge-to-`origin/dev` closeout.
- Add a concise playbook that tells agents when to use each script and what the script output means.
- Fold the scripts into `AGENTS.md`, `docs/architecture/repo-map.md`, `docs/architecture/current-state.md`, and `plans/README.md` as current workflow tooling.
- Validate scripts with syntax checks and safe Git probes.
- After the first implementation pass, dispatch three xhigh review agents to look for missed failure modes and unclear outputs, then fold feedback back into scripts/docs.

## Out Of Scope

- Replacing human judgment for conflict resolution, secret review, product scope decisions, or failed validation repair.
- Force pushing, deleting remote branches, changing global Git config, or writing outside this repo or this task worktree.
- Making scripts mutate another agent's worktree.
- Creating release artifacts, tags, or GitHub releases.

## Assumptions And Unknowns

- Scripts should be Windows PowerShell 5.1 compatible because this repo primarily runs on Windows today.
- Scripts may use standard Git commands but must stop before destructive actions unless existing policy already authorizes them.
- Merge-to-dev scripting can automate only the safe path. Conflicts, dirty root checkout, unreachable gitlinks, or missing credentials must become explicit blocked outputs.
- Disposable push probes are allowed by the user, but they should be avoided unless needed to prove a real path that syntax/local Git checks cannot cover.

## Done Ledger

| Item | Status | Evidence | Remaining |
| --- | --- | --- | --- |
| Merge-closeout recovery script | Complete | `scripts/agent-recover-merge-closeout.ps1`; parser passed and expected-commit guard blocks safely | None |
| Task worktree creation script | Complete | `scripts/agent-start-task-worktree.ps1`; parser passed and root-copy guard blocks task-worktree self-bootstrap | None |
| Local commit helper script | Complete | `scripts/agent-commit-task.ps1`; parser passed; no-staged guard blocks safely; pre-staged guard, secret-name guard, validation-evidence summary implemented | None |
| OpenCode submodule workflow script | Complete | `scripts/agent-opencode-submodule.ps1`; parser passed; gitlink verification succeeds; publish no longer resets to parent gitlink and refuses detached publication | None |
| Merge-to-`origin/dev` closeout script | Complete | `scripts/agent-merge-to-dev.ps1`; parser passed; dirty preflight blocks safely; explicit prior-validation evidence, sidecar proof posture, coordinator preflight, origin-only gitlink refs, non-false cleanup fallback implemented | None |
| Agent playbook | Complete | `docs/playbooks/agent-workflow-scripts.md` | None |
| Agent guidance integration | Complete | `AGENTS.md`, current-state, repo-map, plans index, workflow and submodule decisions | None |
| Three xhigh workflow reviews | Complete | Parent workflow, submodule workflow, and operator UX review agents returned findings | Folded into scripts/docs |
| Review feedback folded in | Complete | Fixed high/medium findings and added recovery script for post-push closeout retry | Final validation |
| Validation | Complete | Final parser suite passed; safe probes covered start root guard, commit empty-index guard, submodule gitlink success, publish detached guard, merge dirty guard, recovery expected-commit guard, and `git diff --check` had no whitespace errors beyond line-ending warnings | None |
| Task branch handoff | Pending | None yet | Commit completed work locally |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Run PowerShell parser/syntax checks for every new script.
- Run safe script preflights against the current task worktree.
- Exercise task-worktree creation with a disposable local branch/worktree if safe.
- Exercise submodule verification paths without changing upstream source unless a disposable source commit becomes necessary.
- Run docs-oriented validation checks for changed docs and scripts.

## Review Routing

After the first implementation pass is complete, dispatch three xhigh agents:

- one focused on parent repo worktree creation, local commit, and merge-to-dev closeout failures
- one focused on `upstream/opencode` submodule publication, gitlink reachability, and runtime artifact proof reporting
- one focused on documentation/operator UX, script output clarity, and missing handoff/error information

## Review Feedback Folded In

- Blocked `agent-start-task-worktree.ps1` when launched from a task-worktree script copy, preserving one task worktree per thread.
- Added pre-staged index protection to `agent-commit-task.ps1 -Paths` plus optional validation-evidence summary output.
- Split upstream submodule init from publication so `PublishCurrent` does not reset valid upstream source work back to the parent gitlink.
- Required `PublishCurrent` to run on the exact local `avalonia/...` branch, refusing detached `HEAD` publication.
- Limited gitlink reachability checks to fetched `origin/*` refs after verifying the configured submodule remote.
- Required merge skip-validation to carry explicit prior validation evidence.
- Added changed-gitlink sidecar proof posture to merge closeout output and blocked the explicit `Blocked` state.
- Added protected-root cleanup coordinator preflight before remote `origin/dev` push.
- Replaced false blocked cleanup fallback output with a non-emitting worktree-remove attempt and Windows long-path fallback.
- Added `scripts/agent-recover-merge-closeout.ps1` for idempotent post-push root-sync/worktree-cleanup recovery.
- Expanded playbook guidance for risk-targeted validation, parent gitlink handoff after upstream publication, conflict investigation, and final reporting fields.

## Completion Integrity Notes

Clean completion requires implemented scripts, updated durable docs, folded review feedback, validation evidence, a clear manual blocker/bypass ledger, and a local task-branch commit.
