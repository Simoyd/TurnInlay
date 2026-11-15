# Worktree Branch Authority

Date: 2026-04-23

Supersession note, updated 2026-08-24: reusable principles live in `worktree-flow`, while `AGENTS.md` and `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` own current WSL parameters. The protected root is `$HOME/source/repos/OpenCodeAvalonia`, task worktrees belong under `$HOME/source/repos/worktrees`, and local `dev_local` is the sole ordinary agent integration authority; `dev_local` and `ai/*` have no upstream, and remote publication/recovery is operator-owned. Windows and `origin/dev` closeout wording below is historical unless an explicit operator route selects it.

## Decision

Normal write work has one exclusive writer per assigned task worktree. Ownership is task-scoped, not permanently tied to a thread: a fresh sequential worker may inherit it after terminal/quiescent transfer and preflight. Current WSL task worktrees belong under `$HOME/source/repos/worktrees`; directory checks target that exact parent, not the parent repository container.

Independent user tasks receive distinct allocations from local `dev_local`. Parallel workers may use additional isolated task branches/worktrees, but the coordinator must consolidate and clean those workers during the same prompt under [the worker consolidation decision](2026-11-15-worker-worktree-consolidation.md). Do not allocate another primary worktree merely because the active thread or agent changes.

The worktree directory is only the execution sandbox. The task branch commit is the durable authority and the handoff surface.

Normal write tasks end with a local commit on the task branch after validation. Agents should not ask whether routine completed work should be committed, and completed write work must not be left only in the task worktree.

Task branches stay local by default. Agents must not push task branches to the server unless the user explicitly asks to push that specific task branch. A bare `push it` request after an agent has committed work on a task branch is not branch-push authorization; it means run the normal merge-to-`origin/dev` procedure for the committed task branch.

When the user says `merge to dev` or says `push it` with no other context after the agent has created a task-branch commit, `dev` means remote `origin/dev` unless the user explicitly says otherwise. Classify both ancestry directions: equal or already-contained task tips need no push; task-ahead tips may fast-forward push; true divergence stops for intent review and deliberate integration inside the task worktree. After remote containment is proven, review the protected root checkout under the root-sync policy, fast-forward clean local `dev` when allowed, synchronize initialized submodule working trees to any changed recorded gitlinks, then close the completed task workspace by removing the task worktree and pruning stale worktree metadata.

For this repo's WSL workflow, the protected root checkout is `$HOME/source/repos/OpenCodeAvalonia`. Agents must use that exact checkout path, the current environment's exact workspace root folder, or a verified `git rev-parse --show-toplevel` result from an already-authorized checkout for post-merge root sync. Agents must not infer the root checkout by truncating a task worktree path, and must not target the parent repository container `$HOME/source/repos` for root status, branch, fetch, ancestry, or fast-forward checks.


Current worker-only cleanup has standing user authority after integration into the retained task; it does not wait for `dev_local` closeout. The retained primary task remains until separately authorized closeout/cleanup. Historical remote-closeout recipes below do not override that distinction or authorize Internet mutation.

Upstream OpenCode update requests do not create a second OpenCodeAvalonia task worktree. They use the assigned parent task worktree plus, when upstream inspection or edits are needed, the `upstream/opencode` submodule checkout initialized inside that same task worktree. The required durable handoff remains a commit on this repo's task branch that records the submodule gitlink and docs/plan notes; see `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md`.

After any final response that reports branch, worktree, commit, push, merge, cleanup, blocked, incomplete, or handoff state, the very last line must be one single sentence that says the current quality/state and where the work lives now. Detailed status may appear earlier, but the last line must be enough for a client that only shows the last few lines.

## Rationale
Exclusive active writers prevent collisions; one retained task handoff prevents completed parallel branches and worktrees from becoming the user's cleanup burden.

Using one canonical parent directory makes task sandboxes predictable for OpenCode permissions, operator cleanup, and cross-agent wayfinding while keeping the protected root checkout separate.

Explicitly avoiding parent-container permission checks prevents avoidable prompts and keeps agents scoped to the documented worktree parent they actually need for task-worktree creation.

Treating the branch as the authority keeps durable work in Git instead of leaving it only in a local worktree directory.

Explicit root-checkout path handling avoids accidental permission prompts or operations against the parent repository container when closing a task branch after a successful remote `dev` update.

## Rules
- Do not create a second primary task worktree because scope changes, a follow-up request arrives, an agent changes, or documentation needs updating.
- Create task worktrees for this repo under `$HOME/source/repos/worktrees`.
- For worktree creation, verify only `$HOME/source/repos/worktrees`; do not request, read, list, or otherwise probe `$HOME/source/repos` merely to create or verify a task worktree.
- Never allow concurrent writers in one worktree. Sequential reuse requires explicit terminal/quiescent ownership transfer and location/branch/status preflight.
- Parallel workers use separate assigned worktrees and branches; their coordinator integrates and cleans them before the prompt's final handoff, preserving the retained task.
- Do not treat an initialized `upstream/opencode` submodule checkout inside the assigned task worktree as a second OpenCodeAvalonia task worktree; it is the upstream workspace for that same coordinated task.
- Continue normal reads, edits, tests, docs and commits inside the assigned task worktree; use only guarded routes for allocation and worker lifecycle cleanup.
- Do not move into the root checkout or another agent's worktree to switch branches, edit, resolve conflicts, merge, commit, or advance the task.
- Commit completed work to the task branch after validation.
- Treat the local task-branch commit as the required durable handoff for completed write work, not as an optional extra operation.
- Do not push task branches to the server by default.
- If a safe task-branch commit cannot be made because the worktree contains secrets, unrelated user changes, unresolved conflicts, or out-of-scope files, stop and report the blocker instead of committing those changes.
- If validation fails after an otherwise complete change, document the failure and commit the best complete task state unless one of the safe-commit blockers above applies.
- Treat a bare `push it` request after a task-branch commit as authorization to merge the committed task branch to `origin/dev` through the normal merge-to-dev procedure.
- Push the task branch itself only when the user explicitly asks to push that specific branch.
- Merge work to `dev` only when the user explicitly asks.
- Treat `merge to dev` as merge to remote `origin/dev`, not only local `dev`.
- After an authorized closeout proves equal/already-contained state or successfully updates `origin/dev`, review the protected root checkout under the root-sync policy and fast-forward local `dev` only when it is clean, already on `dev`, and ancestral to `origin/dev`.
- After fast-forwarding the protected root checkout, run submodule status checks when the pushed parent commit records submodule gitlinks. If an initialized submodule working tree is out of sync with the recorded gitlink, run `git submodule update --init <path>` for that path so the root checkout matches the committed parent tree.
- Root submodule sync is limited to recorded gitlink alignment. It must not include source edits, branch switching, conflict resolution, normal commits, or exploratory upstream work inside the protected root checkout.
- During root-sync review, use only the exact protected root checkout path, the current environment's exact workspace root folder, or a verified `git rev-parse --show-toplevel` result from an already-authorized checkout.
- Do not compute the protected root checkout by trimming `worktrees/<task-name>` from a task worktree path, and do not use the parent repository container `$HOME/source/repos` as a Git command workdir for root-sync checks.
- After remote containment is proven and the root checkout review/sync decision is complete, remove the completed task worktree and prune stale worktree metadata.
- Before removing the task worktree, verify it has no uncommitted changes, ignored/untracked artifacts have been classified so unknown artifacts block deletion, and its finalized branch tip is reachable from `origin/dev`; if not, leave the worktree in place and report the blocker.
- Delete the local task branch only after the worktree is removed and the branch tip is confirmed reachable from `origin/dev`.
- The current `--into-task` route owns same-prompt worker cleanup under standing user authority; it does not authorize deleting the retained primary task for an ambiguous handoff.
- End every branch/worktree closeout response with a single-sentence final state line that names the current quality/state and location, such as committed local task branch plus worktree or commit, pushed `origin/dev` plus remote commit, or blocked/incomplete state plus where the partial work lives.
