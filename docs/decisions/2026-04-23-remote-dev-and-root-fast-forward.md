# Remote Dev And Root Fast-Forward

Date: 2026-04-23

## Supersession Note
This record remains the original decision that made remote `origin/dev` the integration authority. It is historical for ordinary agents after the 2026-08-22 correction: current agent integration uses local `dev_local`, permits guarded exact-filesystem `local` fetch/push, and prohibits agent Internet/network remote mutation under `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` and `AGENTS.md`. Internet publication/recovery is operator-owned.

## Decision
Remote `dev` (`origin/dev`) is the integration authority for normal task merges.

The protected root checkout stays on local `dev`. Task worktrees branch from fetched `origin/dev`, commit completed work to local task branches by default, and do not push task branches to the server unless the user explicitly asks to push that specific branch.

When the user explicitly asks to merge work back to `dev`, or says `push it` with no other context after the agent has created a task-branch commit, the assigned task worktree integrates the latest `origin/dev` into the task branch, validates, verifies `origin/dev` is an ancestor of the finalized task branch, and then updates remote `dev` by a fast-forward push from the task branch. The task branch itself is not pushed.

After remote `dev` is updated, the root checkout may be fast-forwarded to `origin/dev` only when it is clean, already on local `dev`, and local `dev` is an ancestor of `origin/dev`.

## Rationale
Keeping local `dev` checked out only in the root workspace avoids agents trying to check out or mutate shared integration branches inside task worktrees. Using remote `dev` as the integration authority lets task worktrees perform merge preparation on their own branches and update the shared integration branch without needing to check out local `dev` elsewhere.

Fast-forward-only updates prevent overwriting another agent's integrated work. If remote `dev` moved, the task branch must fetch and reintegrate before trying again.

## Rules
- Keep root on local `dev` during normal operation.
- Create task worktrees from fetched `origin/dev`, not by checking out local `dev` inside the task worktree.
- Stay inside the thread's assigned task worktree for all task reads, edits, validation, conflict resolution, and task-branch commits.
- Do not move into the root checkout or another agent's worktree to switch branches, edit, resolve conflicts, merge, commit, or advance the task.
- The only routine cross-workspace exception is the post-merge root synchronization check; it is limited to status, branch, fetch, ancestry, and fast-forward operations and must not include checkout, edits, conflict resolution, or normal commits.
- Commit completed work to the task branch by default after validation.
- Do not push task branches to the server unless the user explicitly asks to push that specific branch.
- Do not merge back to `dev` unless the user explicitly asks for merge-to-dev or says `push it` with no other context after this agent created a task-branch commit.
- When merge-to-dev is authorized, update remote `dev` only by fast-forward push from the finalized task branch after verifying `origin/dev` is an ancestor, such as with `git merge-base --is-ancestor origin/dev HEAD`.
- Never force-push remote `dev`.
- After remote `dev` is updated, fast-forward the root checkout only if it is clean, already on local `dev`, and local `dev` is an ancestor of `origin/dev`, such as verified with `git merge-base --is-ancestor dev origin/dev`.
- If the root checkout is dirty, on another branch, or diverged from `origin/dev`, stop and report the exact state instead of switching branches or resolving root conflicts.
