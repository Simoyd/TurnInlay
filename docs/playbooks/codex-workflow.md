# Codex Workflow

This note captures how Codex should work in this repository during the current bootstrap phase.

## Current Repo Reality
- the repo is docs-first right now
- no solution or source projects exist yet
- the workspace is the single active surface
- the repo is not yet using Git-backed worktrees here, so treat it as a single-writer root workspace unless that changes later

## Default Workflow
1. read `AGENTS.md`
2. read `docs/architecture/current-state.md`
3. read the area-specific authority docs
4. create or update a dated plan for nontrivial work
5. make the repo-local changes
6. update durable docs in the same turn
7. run the strongest honest validation available

## Product Boundary Rule
Always preserve the repo split:

- product code under `src/`
- sample code under `samples/`
- durable docs under `docs/`
- dated execution notes under `plans/`

If a change starts to push sample orchestration concerns into the reusable control boundary, stop and correct the split.

## Subagent Use
- use subagents only for clean, bounded splits
- keep the root agent responsible for synthesis and durable docs
- prefer `2` to `3` agents for normal work
- use up to `6` total agents only when there are clearly separable planning or architecture tracks

For product planning or boundary design, prefer `gpt-5.5` with `xhigh` reasoning when the tool exposes explicit controls.

## Future Git-Backed Parallelism
If this repo later becomes Git-backed and uses parallel worktrees, adopt these rules:

- keep one integration surface
- give each workspace one owned file scope and one end-to-end deliverable
- keep product and sample ownership boundaries explicit
- do not let two active writers own the same files
- keep multi-agent state in the active dated plan, not only in chat
