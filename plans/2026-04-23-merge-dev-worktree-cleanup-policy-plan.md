# Merge Dev Worktree Cleanup Policy Plan

Date: 2026-04-23

## Status
Completed.

## Scope
- Lock `merge to dev` as merge to remote `origin/dev`.
- Require the merge-to-dev agent to review the protected root checkout under the existing root-sync policy and fast-forward clean local `dev` when allowed.
- Require successful merge-to-`origin/dev` flows to remove the completed task worktree and prune stale worktree metadata.
- Prevent automatic workspace cleanup for any non-`origin/dev` handoff unless the user explicitly confirms cleanup.

## Assumptions
- `dev` means remote `origin/dev` in repo policy when the user says `merge to dev`, unless the user explicitly names a different target.
- The task branch remains the durable authority until the finalized commit is confirmed reachable from `origin/dev`; after that, `origin/dev` is the integration authority.
- Workspace cleanup means removing the completed task worktree and stale worktree metadata. Local task branch deletion is allowed only when its tip is confirmed reachable from `origin/dev`.

## Changes
- Updated `AGENTS.md` merge-to-dev policy to include origin-dev semantics, root review/sync, task worktree removal, worktree metadata pruning, and non-dev no-cleanup behavior.
- Updated `docs/decisions/2026-04-23-worktree-branch-authority.md` with the durable cleanup rule.
- Updated Codex workflow and dispatch prompt standards so future agents inherit the cleanup boundary.
- Updated current-state and repo-map docs to point at this execution record.

## Validation
- Documentation review by diff.
- No product build required because this change is documentation and policy only.
