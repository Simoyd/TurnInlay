# 2026-04-24 Upstream OpenCode Update Workspace Policy Plan

## Status
Completed

## Why This Plan Exists
The repo needed an explicit policy for user requests to update upstream OpenCode. The key ambiguity was whether upstream work should be treated as separate from the OpenCodeAvalonia worktree policy or still locked into this repo.

## Decision
Upstream OpenCode update requests are OpenCodeAvalonia write tasks. They start in this repo's assigned exclusive task worktree and end with a parent repo task-branch commit.

Because `upstream/opencode` is a submodule, upstream source edits use two workspaces within the coordinated task:

- the parent OpenCodeAvalonia task worktree for coordination, docs, plans, integration code, and the final handoff commit
- the `upstream/opencode` submodule checkout initialized inside that same task worktree for upstream source edits and upstream commits

Pointer-only updates to an existing upstream commit or release do not need an upstream source commit, but they still require a parent repo commit that records the gitlink move and rationale.

## Assumptions And Unknowns
- `upstream/opencode` remains a git submodule at the repo path recorded in `.gitmodules`.
- The default parent-repo integration target remains `origin/dev`.
- Upstream branch pushes are not implicit. If a parent repo merge would publish a gitlink to an upstream commit that is not reachable from the configured submodule remote, the agent must stop unless pushing that upstream commit is explicitly authorized.

## Work Completed
- Added `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md`.
- Updated `AGENTS.md` with the upstream update task workflow.
- Updated `docs/decisions/2026-04-23-worktree-branch-authority.md` to clarify that the upstream submodule workspace is not a second OpenCodeAvalonia task worktree.
- Updated `docs/playbooks/codex-workflow.md` with the operational steps.
- Updated `docs/architecture/current-state.md` and `docs/architecture/repo-map.md` to point at the new durable policy.

## Validation
- Documentation-only policy change.
- Verified the parent repo tracks `upstream/opencode` as a submodule gitlink.

## Result
Future upstream OpenCode update requests must be committed back to this repo's task branch, even when the upstream source itself also requires an upstream submodule commit.
