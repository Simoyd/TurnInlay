# RC Working Integration Plan

Date: 2026-05-04

## Scope

Consolidate the local RC research and implementation branches into one current RC working branch/worktree for continued pre-RC implementation.

This integration does not push to `origin/dev`, merge into `dev`, or clean up the older task worktrees. Cleanup should happen only after the single RC branch is accepted or merged through the normal closeout flow.

## Branches Consolidated

| Branch | Commit | Integration state | Notes |
| --- | --- | --- | --- |
| `ai/rc-broad-research` | `07f238f` | Merged | Adds the completed broad research synthesis and routing updates. |
| `ai/runtime-session-runner-foundation` | `7d6b977` | Merged | Adds runtime session runner foundation, cross-workspace/WU6 isolation, sidecar startup security, docs, tests, and handoff notes. |
| `ai/cross-workspace-sidecar-isolation` | `fabf4af` | Not merged directly | Superseded by the later cross-workspace/WU6 implementation already present in `ai/runtime-session-runner-foundation`; keep as a stale artifact until cleanup is explicitly authorized. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create single RC integration worktree | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug rc-working-integration` created branch `ai/rc-working-integration` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-working-integration`. |
| Merge broad research branch | Complete | `git merge --no-ff ai/rc-broad-research` succeeded. |
| Merge runtime implementation branch | Complete | `git merge --no-ff ai/runtime-session-runner-foundation` required docs conflict resolution in `AGENTS.md`, `docs/architecture/current-state.md`, and `plans/README.md`. |
| Reconcile current routing docs | Complete | Conflict resolution preserves the broad research synthesis route plus the newer implementation truth that runner foundation, cross-workspace/WU6 isolation, and sidecar startup security are implemented. |
| Review old cross-workspace branch | Complete | The standalone branch remains separate because its scope is superseded by the later implementation branch; do not merge it unless a future review finds unique needed content. |
| Run validation | Pending | Validation section will record commands and results. |
| Commit single RC working branch handoff | Pending | Commit hash will be recorded after validation and commit. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Old task worktree cleanup | Single visible working branch/worktree hygiene | User authorization after accepting or merging the integrated branch | Cleanup deletes task worktrees/branches and should not be done implicitly during this local consolidation request | Leave stale worktrees in place and report them | Not requested | Open, non-blocking | Ask or wait for explicit cleanup/merge-to-dev instruction. |

## Validation Plan

- `git status --short --branch` after conflict resolution.
- Conflict-marker search for Markdown and `AGENTS.md`.
- `git diff --check`.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.

## Validation

Pending.
