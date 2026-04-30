# Agent Workflow Scripts

Date: 2026-04-28

## Decision

Agents should use the repo-local workflow scripts for routine worktree, commit, upstream submodule publication, and merge-to-`origin/dev` operations instead of manually replaying long Git command sequences.

The scripts are the supported operator tooling for the existing policy. They do not expand permissions, bypass review, force-push, resolve conflicts automatically, or replace the completion-integrity gate.

## Script Set

| Script | Purpose |
| --- | --- |
| `scripts/agent-start-task-worktree.ps1` | Create a task branch and task worktree under the exact configured worktree parent from fetched `origin/dev`. |
| `scripts/agent-commit-task.ps1` | Commit staged or explicitly selected task-worktree changes with branch/root/secret-name/conflict guards. |
| `scripts/agent-opencode-submodule.ps1` | Initialize `upstream/opencode`, prepare `avalonia/...` upstream branches, publish submodule commits for gitlink fetchability, and verify parent gitlink reachability. |
| `scripts/agent-merge-to-dev.ps1` | Run the authorized merge-to-`origin/dev` closeout: integrate current `origin/dev`, validate, verify changed gitlinks, fast-forward push `HEAD:dev`, root-sync when safe, and clean up the completed task worktree. |
| `scripts/agent-merge-to-dev-fastpath.ps1` | Run a strict prepared-branch closeout only when the task branch is already clean, already contains current `origin/dev`, and prior validation evidence is supplied. It does not auto-integrate or run validation. |
| `scripts/agent-recover-merge-closeout.ps1` | Retry root-sync, task-worktree cleanup, pruning, and local branch deletion after a successful remote push when closeout was blocked or interrupted. |
| `scripts/agent-workflow-common.ps1` | Shared guard functions. It is dot-sourced by the entrypoint scripts, not normally run directly. |

## Operating Rules

- Use these scripts with the assigned task worktree as the current working directory after it exists, except fast-path merge closeout should run from the protected root working directory with `-TaskWorktree <task-worktree>` so cleanup is not trying to delete its own executing task-worktree script file or the process current directory. Use `agent-start-task-worktree.ps1` only for initial task-worktree creation.
- `agent-start-task-worktree.ps1` must be launched from the protected root checkout's script copy and must not be used by an existing task worktree to create a second sibling task worktree.
- Treat script failures as workflow blockers, not as permission to bypass policy manually.
- If a script reports `[agent-workflow:blocked]`, preserve the stage, reason, command, working directory, branch, commit, remote, and next-action details in the plan/final response.
- Do not pass protected branch names, arbitrary remote names, external worktree paths, or force-push options to work around a guard.
- For conflict resolution, fix the conflict manually inside the assigned task worktree, validate, commit, and rerun the safe script.
- For upstream runtime-consuming source changes, `agent-opencode-submodule.ps1 -Action PublishCurrent` proves source commit fetchability only; sidecar artifact proof or capability-gated fail-closed behavior is still required.
- `PublishCurrent` must publish the currently checked-out `avalonia/...` submodule branch without resetting it to the parent gitlink.
- `agent-merge-to-dev.ps1 -SkipValidation` requires explicit prior validation evidence, and changed-gitlink merges require an explicit sidecar proof posture.
- `agent-merge-to-dev-fastpath.ps1` requires explicit prior validation evidence, refuses to integrate `origin/dev`, refuses missing changed-gitlink sidecar proof posture, accepts `-TaskWorktree` for root-launched closeout, blocks before push when executed from inside the task worktree it will delete, and is only for already-prepared task branches. If its ancestry, script-location, or expected-commit guards fail, use the full merge script or reintegrate and revalidate before rerunning fast path from the protected-root script copy.

## Why Scripts Instead Of Manual Loops

The repo workflow has many repeated state checks: exact task-worktree parent, protected root avoidance, branch type, dirty status, `origin/dev` ancestry, changed gitlink reachability, submodule remote, protected root fast-forward eligibility, and Windows cleanup constraints.

Manual command loops make agents re-derive this state each time and can omit context in blocked outputs. The scripts standardize the order, fail closed on unsafe state, and print a compact summary for downstream agent reporting.

## Failure Contract

Every script uses this output shape on guard failures:

```text
[agent-workflow:blocked] stage: <stage>
[agent-workflow:blocked] reason: <reason>
[agent-workflow:blocked] <key>: <value>
```

The stage names are intended to be durable enough for final status lines, plans, and follow-up fixes.

## Non-Goals

- No automatic force-push, branch deletion from remotes, tag push, release creation, or history rewrite.
- No automatic conflict resolution.
- No global Git config writes.
- No mutation outside this repo, the current task worktree, the authorized worktree parent, or the task worktree's initialized submodule.
- No claim that source-level upstream publication proves runtime artifact availability.

## Playbook

See `docs/playbooks/agent-workflow-scripts.md` for concrete command examples and expected outputs.
