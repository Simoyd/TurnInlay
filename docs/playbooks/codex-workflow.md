# Codex Workflow

This note captures how Codex should work in this repository now that normal write work is isolated in Git worktrees.

## Current Repo Reality
- the repo has product, sample, docs, and test projects
- normal write work uses Git worktrees branched from local `dev`
- the root checkout is protected and should not be edited during normal task work
- a thread keeps using its first assigned task worktree until the user asks to merge, end, or explicitly switch
- the worktree directory is only the execution sandbox; the task branch commit is the durable authority and handoff surface

## Default Workflow
1. read `AGENTS.md`
2. read `docs/architecture/current-state.md`
3. read the area-specific authority docs
4. enter the thread's assigned task worktree, or create one from local `dev` only if the thread has no assigned task worktree yet
5. create or update a dated plan for nontrivial work
6. make the repo-local changes inside the task worktree
7. update durable docs in the same turn
8. run the strongest honest validation available
9. commit completed work to the task branch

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

## Git-Backed Worktree Rules
Use these rules for normal write work:

- keep one integration surface: local `dev`
- give each task branch one owned file scope and one end-to-end deliverable
- do not create a second task worktree in a thread that already has one assigned
- continue follow-up reads, edits, docs updates, validation, and commits in the thread's assigned task worktree
- keep product and sample ownership boundaries explicit
- do not let two active writers own the same files
- keep multi-agent state in the active dated plan, not only in chat
- commit completed work to the task branch so the branch, not the worktree directory, is the authority
