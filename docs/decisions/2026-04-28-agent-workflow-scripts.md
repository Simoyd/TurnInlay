# Agent Workflow Scripts

Date: 2026-04-28

Supersession note, 2026-05-08: this decision is narrowed by `docs/decisions/2026-05-08-preflight-first-agent-workflow.md`. Scripts remain supported guard helpers, but agents should evaluate documented preconditions before invoking them and must not run monolithic scripts as probes for expected failure.

WSL migration note, 2026-05-15: reusable protected-root/task-worktree/merge/cleanup procedure now lives in the `worktree-flow` skill, and current WSL repo parameters live in `AGENTS.md`. Historical helper-script behavior may still reflect Windows-path assumptions; WSL agents should prefer native `worktree-flow` Git steps unless a helper has been validated for the current path model.

Correction note, 2026-08-22: current WSL agents use the local `dev_local` shell helpers documented in `docs/playbooks/agent-workflow-scripts.md`, including guarded exact-filesystem `local` fetch/push. The restored PowerShell Internet publication/recovery helpers remain operator-owned capability and do not authorize agent Internet/network remote mutation. Historical `origin/dev` agent-closeout wording below is superseded.

## Decision

Agents may use the repo-local workflow scripts as guard helpers for routine worktree, commit, upstream submodule publication, and merge-to-`origin/dev` phases when their documented preconditions are true, rather than manually re-deriving every guard from scratch.

The scripts are helper tooling for the existing policy. They do not expand permissions, bypass preflight review, force-push, resolve conflicts automatically, or replace validation selection and the completion-integrity gate.

## Script Set

| Script | Purpose |
| --- | --- |
| `scripts/agent-start-task-worktree.ps1` | Create a task branch and task worktree under the exact configured worktree parent from fetched `origin/dev`. |
| `scripts/agent-commit-task.ps1` | Commit staged or explicitly selected task-worktree changes with branch/root/secret-name/conflict guards. |
| `scripts/agent-opencode-submodule.ps1` | Initialize `upstream/opencode`, prepare local `avalonia/...` branches, explicitly publish an exact task commit when requested, and verify approved parent gitlink reachability. |
| `scripts/agent-merge-to-dev.ps1` | Run authorized closeout: validate before publication, automatically publish/verify every outgoing gitlink, update task-ahead `origin/dev`, explicitly prefetch changed root gitlinks, align, and clean up. |
| `scripts/agent-merge-to-dev-fastpath.ps1` | Run the same publication/root-alignment transaction from prior validation evidence without auto-integration or new validation. |
| `scripts/agent-recover-merge-closeout.ps1` | Re-verify/publish the current task gitlink when possible, retry explicit root-submodule prefetch/alignment, then complete guarded cleanup after a successful parent push. |
| `scripts/agent-workflow-common.ps1` | Shared guard functions. It is dot-sourced by the entrypoint scripts, not normally run directly. |

## Operating Rules

- Use these scripts with the assigned task worktree as the current working directory after it exists, except fast-path merge closeout must run from the protected root working directory with explicit `-TaskWorktree <task-worktree>` so cleanup is not trying to delete its own executing task-worktree script file or the process current directory. Use `agent-start-task-worktree.ps1` only for initial task-worktree creation.
- `agent-start-task-worktree.ps1` must be launched from the protected root checkout's script copy and must not be used by an existing task worktree to create a second sibling task worktree.
- Treat script failures as workflow blockers or script defects to report, not as permission to bypass policy manually. Do not run a script when preflight already proves that it will block on a known missing precondition.
- If a script reports `[agent-workflow:blocked]`, preserve the stage, reason, command, working directory, branch, commit, remote, and next-action details in the plan/final response.
- Do not pass protected branch names, arbitrary remote names, external worktree paths, or force-push options to work around a guard.
- For conflict resolution, fix the conflict manually inside the assigned task worktree, validate, commit, and then continue with the documented native closeout sequence or a helper script whose preconditions are true.
- Local upstream implementation uses a clean local `avalonia/...` commit plus a local parent candidate; `PublishCurrent` is not required before build/test.
- `PublishCurrent` and automatic closeout publish an exact local branch tip without resetting source, accept an already-ahead remote branch that contains the commit, and refuse divergence/non-fast-forward mutation.
- Every actual push requires one exact effective fetch/push URL, rejects multiple/rewritten destinations plus mirror/follow-tags widening, and uses an explicit single refspec with mirror/follow-tags disabled. Final gitlink removal and any unrelated outgoing gitlink lineage fail closed.
- `agent-merge-to-dev.ps1 -SkipValidation` requires explicit prior validation evidence, and changed-gitlink merges require an explicit sidecar proof posture.
- Both merge helpers classify equal, task-contained, task-ahead, and divergent histories. Equal/task-contained closeout skips parent push but still proves upstream recoverability before cleanup; task-ahead closeout keeps validation, exact-gitlink publication, sidecar, and non-force parent-push gates; divergence stops for intent review and integration inside the task worktree.
- `agent-merge-to-dev-fastpath.ps1` requires explicit `-TaskWorktree`, requires explicit prior validation evidence, refuses to integrate `origin/dev`, refuses missing changed-gitlink sidecar proof posture on task-ahead publication, classifies ignored/untracked cleanup artifacts, and blocks before cleanup when executed from inside the task worktree it will delete.
- Recovery verifies the exact task Git root/branch, protected-root worktree registration, tracked cleanliness, conflict absence, exact equality with the freshly fetched coordinator `origin/dev`, and task containment before automatic upstream publication.
- Merge, fast-path, and recovery cleanup clear a workflow-owned proof namespace, explicitly fetch all configured-fork heads, and block before submodule deinitialization when any local branch tip is not reachable there. They also require the protected root to be clean on ancestor local `dev` before removing the task worktree. Changed-gitlink root sync initializes when needed, fetches/verifies approved reachability before parent fast-forward, and aligns with `--no-fetch`.

## Why Guard Scripts Still Exist

The repo workflow has many repeated state checks: exact task-worktree parent, protected root avoidance, branch type, dirty status, `origin/dev` ancestry, changed gitlink reachability, submodule remote, protected root fast-forward eligibility, and Windows cleanup constraints.

Ad hoc command loops make agents re-derive this state each time and can omit context in blocked outputs. The scripts standardize guard checks for phases they own, fail closed on unsafe state, and print a compact summary for downstream agent reporting. They are not a replacement for the preflight-first workflow in the 2026-05-08 decision.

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
- No mutation outside the assigned task worktree, the task worktree's initialized submodule when upstream policy applies, the configured worktree parent only for creating/removing/pruning this thread's task worktree, and the documented protected-root root-sync operations only when merge closeout authorizes them.
- No claim that source-level upstream publication proves runtime artifact availability.

## Playbook

See `docs/playbooks/agent-workflow-scripts.md` for concrete command examples and expected outputs.
