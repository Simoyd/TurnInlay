# Codex Workflow

This note captures how Codex should work in this repository now that normal write work is isolated in Git worktrees.

## Current Repo Reality
- the repo has product, sample, docs, and test projects
- normal write work uses Git worktrees branched from local `dev`
- the root checkout is protected and should not be edited during normal task work
- feature and fix edits do not happen directly on `main` or `dev`
- the reusable control is the product anchor; sample code remains secondary teaching material
- a thread keeps using its first assigned task worktree until the user asks to merge, end, or explicitly switch
- each task worktree is exclusive to one agent thread; separate workspace ownership requires a separate user-created context with its own worktree
- the worktree directory is only the execution sandbox; the task branch commit is the durable authority and handoff surface

## Default Workflow
1. read `AGENTS.md`
2. read `docs/architecture/current-state.md`
3. read the area-specific authority docs
4. enter the thread's assigned exclusive task worktree, or create one from local `dev` only if the thread has no assigned task worktree yet
5. verify location with `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`
6. create or update a dated plan for nontrivial work
7. make repo-local changes only inside the task worktree
8. update durable docs in the same turn
9. run the strongest honest validation available
10. commit completed work to the task branch

## Product Boundary Rule
Always preserve the repo split:

- product code under `src/`
- sample code under `samples/`
- durable docs under `docs/`
- dated execution notes under `plans/`

If a change starts to push sample orchestration concerns into the reusable control boundary, stop and correct the split.

## Subagent Use
- use subagents only for clean, bounded splits
- keep the coordinating integration agent responsible for synthesis and durable docs
- prefer `2` to `3` agents for normal work
- use up to `6` total agents only when there are clearly separable planning or architecture tracks

For product planning or boundary design, prefer `gpt-5.5` with `xhigh` reasoning when the tool exposes explicit controls.

## Git Worktree Workflow
Worktrees are required for normal write tasks:

- use local `dev` as the integration branch
- give each task worktree one owned file scope and one end-to-end deliverable
- keep each task worktree exclusive to the thread that created or was assigned it
- do not create a second task worktree in a thread that already has one assigned
- do not share, borrow, or reuse another thread's task worktree for write work
- if the user wants a separate workspace, they will create a new context and that context will create its own worktree from `dev`
- continue follow-up reads, edits, docs updates, validation, and commits in the thread's assigned task worktree
- keep product and sample ownership boundaries explicit
- do not let two active writers own the same files
- merge back to local `dev` only when the user explicitly asks
- perform merge and conflict-resolution work from inside the task worktree
- keep multi-agent state in the active dated plan, not only in chat
- commit completed work to the task branch so the branch, not the worktree directory, is the authority
