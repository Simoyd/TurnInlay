# Preflight-First Agent Workflow

Date: 2026-05-08

WSL migration note, 2026-05-15: this decision remains the safety rationale for preflight-first operation. The reusable operational procedure now lives in the `worktree-flow` skill, and current OpenCodeAvalonia WSL parameters live in `AGENTS.md`.

Correction note, 2026-08-22: current ordinary integration is local `dev_local` under `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`. Internet remote reads/fetches and guarded exact-filesystem `local` fetch/push remain available; Internet/network remote mutation, publication, and recovery are operator-owned. Historical `origin/dev` closeout checks below do not authorize ordinary agents.

## Decision

OpenCodeAvalonia agent Git workflow is preflight-first and safety-invariant-first. Agents must inspect observable state before choosing a mutation step, then use either native Git commands or a helper script only when the relevant preconditions are already true.

Workflow scripts remain supported guard helpers when their preconditions are true for the current environment, but they are not probes for expected failure and not substitutes for judgment, diff review, validation selection, or completion integrity.

## Supersedes And Narrows

This decision narrows `docs/decisions/2026-04-28-agent-workflow-scripts.md`. That earlier decision remains useful evidence for why guard scripts exist, but it no longer means agents should invoke monolithic scripts to discover known-false preconditions.

## Operating Rule

Before any mutating workflow phase, an agent must answer the relevant preflight questions:

- Am I in read-only mode? If yes, stop before fetch/build/test/restore/submodule/worktree/stage/commit/push/merge/cleanup.
- Am I in the assigned task worktree, not the protected root or another agent's worktree?
- Is the branch a task branch, not `dev`, `main`, or `master`?
- Is the worktree clean or are all staged/unstaged files intentionally in scope?
- Have I reviewed the diff and checked conflicts, staged scope, and secret-looking filenames before commit?
- For merge-to-`origin/dev`, did the user explicitly authorize closeout, is the task branch committed, and did both ancestry directions classify the state as equal/already-contained (no push), `origin/dev` ancestor of task (fast-forward push), or true divergence (stop for intent review)?
- Did validation run after the final integration point, or is prior validation evidence explicitly recorded and still applicable?
- If `upstream/opencode` changed, is the local upstream commit recorded by parent `HEAD`, and is required runtime sidecar proof/capability-gating posture recorded? Remote gitlink reachability is checked only for authorized parent integration/publication or cleanup, never as a prerequisite for the local parent candidate, local build/test, or local handoff commit.
- Is remote update a fast-forward-safe `git push origin HEAD:dev` with no force push and no task-branch push unless explicitly requested?
- Is protected-root sync limited to clean local `dev` fast-forward and recorded-gitlink submodule alignment?
- Is cleanup delayed until the remote update succeeded, the task branch tip is reachable from `origin/dev`, the task worktree is clean, and ignored/untracked artifacts have been classified so unknown artifacts block deletion?

## Script Posture

| Phase | Script posture |
| --- | --- |
| Task worktree creation | Use `worktree-flow` with the WSL parameters in `AGENTS.md`. `scripts/agent-start-task-worktree.ps1` is only preferred when validated for the current path model. |
| Local commit | `scripts/agent-commit-task.ps1` is an optional guard helper after manual status/diff/validation review; native `git add`/`git commit` is acceptable only when the same guards are explicitly satisfied. |
| Upstream submodule publication | `scripts/agent-opencode-submodule.ps1` remains preferred for specialized publication/reachability checks, but actions that initialize/update/fetch are write-mode only and not read-only queries. |
| Merge-to-`origin/dev` | Native preflight/classification/push/root-sync/cleanup phases are the default mental model. Equal/already-contained tips are no-push closeouts, task-ahead tips may fast-forward push, and true divergence stops for intent review and task-worktree integration. Full merge scripts are optional convenience helpers for clean paths. |
| Fast-path closeout | Run only after preflight proves the branch is clean, current, already integrated, already validated, and the explicit `-TaskWorktree` is known. Do not run it to discover those facts. |
| Recovery | Recovery scripts are post-push helpers only after the remote update is known to have succeeded. |

## Failure Contract

A script failure is not normal planned control flow. If a script reports `[agent-workflow:blocked]`:

1. If it found a policy violation or unsafe state, stop and fix the named state in the assigned task worktree or report the blocker.
2. If it exposed a script limitation after every documented preflight invariant is satisfied, use the documented native sequence or report a script defect; do not skip any protected-root, worktree, ancestry, validation, sidecar-proof, ledger, or cleanup guard.
3. Record the blocked stage, reason, command/working directory, and next honest action in the active plan or final response when relevant.

## Non-Goals

- No permission to edit the protected root for normal work.
- No permission for out-of-repo writes.
- No force push, history rewrite, remote branch deletion, or task-branch push for a bare `push it`.
- No weakening of validation, manual blocker/bypass ledgers, completion integrity, sidecar proof, cleanup reachability, or cleanup artifact-classification requirements.
- No requirement in this decision to immediately rewrite existing scripts; future script splitting can follow this policy.

## Future Tooling Gap

The current scripts still combine multiple judgment-heavy phases. Future cleanup should consider a preflight-only merge report, parent-only changed-gitlink check, and smaller post-push root-sync/cleanup helpers so scripts help agents choose phases instead of requiring expected-failure discovery.
