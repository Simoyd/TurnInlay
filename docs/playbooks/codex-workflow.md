# Codex Workflow

Current workflow mechanics are canonical in `AGENTS.md`. This playbook is a quick-reference and must not override `AGENTS.md`, current decision records, or the current-state dashboard.

This note captures how Codex should work in this repository now that normal write work is isolated in Git worktrees.

## Current Repo Reality
- the repo has product, sample, docs, and test projects
- normal write work uses Git worktrees branched from fetched `origin/dev`
- read-only investigation/review work must not mutate files or git state; do not fetch, build, test, restore packages, initialize submodules, set up sidecars, create plans, or create worktrees unless the user asks for implementation/write work
- task worktrees for this repo are created under `C:\Users\operator\source\repos\worktrees`
- remote `dev` is the integration authority
- the root checkout is protected, should not be edited during normal task work, and should stay on local `dev`
- feature and fix edits do not happen directly on `main` or `dev`
- normal write tasks end with a local task-branch commit after validation
- completed write work must not be left only in the task worktree
- clean completion wording is allowed only after the requested scope has passed the completion integrity gate: implementation, docs, validation, and handoff evidence must satisfy the user request or the item must be explicitly out-of-scope
- incomplete requested work, missing required validation, stale docs, or unsafe handoff must be reported as `Incomplete` or `Blocked`, never as `No problems`
- task branches are not pushed to the server unless the user explicitly asks to push that specific branch
- a bare `push it` after the agent has committed work on a task branch means merge that task branch to `origin/dev` through the normal documented procedure, not push the task branch itself
- upstream OpenCode update requests still start in this repo's task worktree and must end with a parent repo task-branch commit that records the `upstream/opencode` gitlink and docs/plan notes
- when upstream source edits are needed, the second workspace is the `upstream/opencode` submodule checkout initialized inside the assigned task worktree, not the protected root checkout or another agent's upstream checkout
- merge-to-dev is the only routine server update, requires explicit user approval, and fast-forward-pushes the finalized task branch to remote `dev` (`origin/dev`)
- after a successful task merge to remote `dev`, root synchronization means fetching, fast-forwarding clean local `dev` to `origin/dev`, and aligning initialized submodule working trees to any changed recorded gitlinks
- after merge-to-`origin/dev` and root sync review, the completed task worktree is removed and stale worktree metadata is pruned
- the reusable control is the product anchor; sample code remains secondary teaching material
- a thread keeps using its first assigned task worktree until the user asks to merge, end, or explicitly switch
- each task worktree is exclusive to one agent thread; separate workspace ownership requires a separate user-created context with its own worktree
- the worktree directory is only the execution sandbox; the task branch commit is the durable authority and handoff surface

## Default Workflow
This is the normal write-work workflow. Read-only investigations use the carveout above and report recommended edits instead of applying them.

1. read `AGENTS.md` in full, and reread it in full after every compact, compaction, resume, or context loss
2. read `docs/README.md`
3. read `docs/architecture/current-state.md`
4. read the area-specific authority docs
5. enter the thread's assigned exclusive task worktree, or fetch and create one under `C:\Users\operator\source\repos\worktrees` from `origin/dev` only if the thread has no assigned task worktree yet
6. verify location with `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`
7. create or update a dated plan for nontrivial write or durable handoff work
8. derive a flat done ledger from the user request, active plan, docs, validation, and handoff requirements
9. make repo-local changes only inside the task worktree
10. update durable docs in the same turn
11. run the strongest honest validation available
12. commit completed work to the task branch without pushing that task branch; this local commit is part of normal task completion
13. audit the done ledger before final reporting, and use `Incomplete` or `Blocked` if any requested item remains unfinished or unverified

## Product Boundary Rule
Always preserve the repo split:

- product code under `src/`
- sample code under `samples/`
- durable docs under `docs/`
- dated execution notes under `plans/`

If a change starts to recreate sample orchestration or push sample-shell concerns into the reusable control boundary, stop and correct the split.

## Upstream OpenCode Updates
Use this workflow when the user asks to update upstream OpenCode, `upstream/opencode`, or the OpenCode fork:

1. stay in this thread's assigned OpenCodeAvalonia task worktree, creating one from fetched `origin/dev` only if the thread has none
2. initialize or update `upstream/opencode` inside that task worktree when upstream inspection or edits are needed
3. never use the protected root checkout's submodule directory or another task's upstream checkout for the current task
4. for pointer-only upstream updates, commit the changed `upstream/opencode` gitlink plus docs/plan notes on this repo's task branch
5. for upstream source edits, commit the upstream OpenCode change inside the task worktree's submodule checkout first, then commit this repo's gitlink plus docs/plan updates
6. before merging a parent task branch that points at a new upstream commit to `origin/dev`, verify the upstream commit is reachable from the configured submodule remote; if it is not reachable, publish the safe task-scoped upstream branch under `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` when allowed, then verify reachability again
7. do not treat an upstream update as complete until the parent OpenCodeAvalonia task branch has a commit recording the upstream update

## Subagent Use
- use subagents only for clean, bounded splits
- keep the coordinating integration agent responsible for synthesis and durable docs
- prefer `2` to `3` agents for normal work
- use up to `6` total agents only when there are clearly separable planning or architecture tracks, unless the user explicitly asks for a larger audit; run larger audits in bounded waves

For product planning, boundary design, workflow/process policy, branch/worktree authority, completion integrity, filesystem boundaries, merge/cleanup, subagent dispatch, and high-uncertainty cross-boundary bugs, prefer `gpt-5.5` with `xhigh` reasoning when the tool exposes explicit controls.

## Git Worktree Workflow
Worktrees are required for normal write tasks:

- keep local `dev` checked out only in the protected root workspace during normal operation
- use remote `dev` as the integration authority
- create task worktrees for this repo under `C:\Users\operator\source\repos\worktrees`
- give each task worktree one owned file scope and one end-to-end deliverable
- keep each task worktree exclusive to the thread that created or was assigned it
- do not create a second task worktree in a thread that already has one assigned
- do not share, borrow, or reuse another thread's task worktree for write work
- if the user wants a separate workspace, they will create a new context and that context will create its own worktree from fetched `origin/dev`
- continue follow-up reads, edits, docs updates, validation, and commits in the thread's assigned task worktree
- do not move into the root checkout or another agent's worktree to check out branches, switch branches, edit, resolve conflicts, merge, commit, or advance the task
- the only routine cross-workspace exceptions are post-merge root synchronization and completed task-worktree removal after merge-to-`origin/dev`
- keep product and sample ownership boundaries explicit
- do not let two active writers own the same files
- commit completed work to the local task branch as the required durable handoff
- if validation fails after an otherwise complete change, document the failure and still commit the best complete task state unless a safe commit is blocked by secrets, unrelated user changes, unresolved conflicts, or out-of-scope files
- do not push task branches to the server unless the user explicitly asks to push that specific branch
- treat a bare `push it` request after a task-branch commit as authorization to merge the committed task branch to remote `dev` (`origin/dev`) through the normal merge-to-dev procedure
- for already-clean, already-integrated, already-validated task branches, the fast-path merge script may close out the authorized `push it` flow using explicit prior-validation evidence; if those preconditions are not true, use the full merge script
- merge back to remote `dev` only when the user explicitly asks for merge-to-dev or gives the bare `push it` instruction after this agent created a task-branch commit
- perform merge and conflict-resolution work from inside the task worktree
- when merge-to-dev is authorized, fetch `origin/dev`, integrate it into the task branch, verify `origin/dev` is an ancestor of the finalized task branch with `git merge-base --is-ancestor origin/dev HEAD`, then fast-forward-push the task branch to remote `dev`
- after remote `dev` is updated, fast-forward the root checkout only when it is clean, already on local `dev`, and local `dev` is an ancestor of `origin/dev` with `git merge-base --is-ancestor dev origin/dev`
- after the root fast-forward, if an initialized submodule is out of sync with a changed recorded gitlink, run `git submodule update --init <path>` for that path as part of root synchronization
- after remote `dev` is updated and the root checkout sync decision is complete, remove the completed task worktree, prune stale worktree metadata, and delete the local task branch only if its tip is reachable from `origin/dev`
- do not clean up the task worktree for any non-`origin/dev` handoff, task-branch push, or ambiguous merge request unless the user explicitly confirms cleanup; state explicitly that cleanup was not performed
- do not check out branches in the root checkout during routine task or merge workflow
- if root synchronization is dirty, not on local `dev`, or diverged from `origin/dev`, stop and report instead of switching root branches or resolving root conflicts
- keep multi-agent state in the active dated plan, not only in chat
- commit completed work to the task branch so the branch, not the worktree directory, is the authority
- do not treat branch mechanics as proof of task completion; the completion integrity gate must pass against requested scope before clean final wording is allowed
