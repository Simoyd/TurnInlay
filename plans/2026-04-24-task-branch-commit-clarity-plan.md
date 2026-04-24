# Task Branch Commit Clarity Plan

Date: 2026-04-24

## Goal
Clarify repo policy so agents do not leave completed write work only in a task worktree when the repo expects a local task-branch commit as the durable handoff surface.

## Trigger
The reasoning trace and thinking-indicator task was implemented and validated, but not committed. The miss came from applying a generic commit-safety habit too broadly instead of following the repo-specific worktree-first rule that completed write work is committed locally to the task branch by default.

## Assumptions
- Local task-branch commits are part of normal completion for repo write tasks.
- Pushing remains separate and still requires explicit user authorization.
- Agents must still stop before committing secrets, unrelated user changes, unresolved conflicts, known failing validation that should block handoff, or files outside scope.

## Work Items

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `AGENTS.md` | Make local task-branch commit authorization explicit for completed write tasks | policy diff review | None | Future agents see commit as required completion, not optional extra permission |
| completed | OpenCode | `docs/playbooks/`, `docs/decisions/`, `docs/architecture/current-state.md` | Align durable workflow docs and record the correction | policy diff review | None | Docs consistently say local commit is the handoff |
| completed | OpenCode | task branch | Commit completed UI and policy work locally | `git status --short`, commit hash | None | Branch contains the completed handoff commit |

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`
- `git diff --check`

## Result
Completed. Repo workflow docs now state that a user write-task request is standing authorization for the routine local task-branch commit after validation, while pushes and merge-to-dev still require explicit user authorization. Validation passed with `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln`, and `git diff --check`.
