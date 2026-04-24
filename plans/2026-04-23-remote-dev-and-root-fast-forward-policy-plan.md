# Remote Dev And Root Fast-Forward Policy Plan

Date: 2026-04-23

## Goal
Lock the workflow correction that remote `dev` is the integration authority, task worktrees commit locally by default, task branches are not pushed by default, merge-to-dev requires explicit user approval, and the protected root checkout stays on local `dev` and only fast-forwards to `origin/dev` when safe.

## Assumptions
- The root checkout is the only normal workspace with local `dev` checked out.
- Task worktrees can branch from fetched `origin/dev` without checking out local `dev`.
- Merge-to-dev should update remote `dev` by fast-forward push from the finalized task branch, not by checking out local `dev` in a worktree.

## Checklist
- status: completed
- owner: coordinating agent
- file scope: `AGENTS.md`, workflow playbooks, decision notes, current-state docs, this plan
- deliverable: durable policy for remote `dev` authority, local task-branch commits, no task-branch pushes, no cross-workspace branch switching, and safe root fast-forward sync
- verification: documentation diff review, grep for stale root-branch mirror instructions, `git diff --check`, and task-branch commit
- blocker: none
- done-when: policy docs consistently describe `origin/dev` merge authority and local `dev` root fast-forward behavior

## Outcome
The workflow policy now keeps task agents inside their assigned task worktrees, commits completed work locally by default, prohibits task-branch pushes unless explicitly requested, and requires explicit user approval before integrating a task branch into `dev`. Authorized merge-to-dev work updates remote `dev` only by fast-forward push after verifying `origin/dev` is an ancestor of the finalized task branch. The root checkout remains on local `dev` and is fast-forwarded to `origin/dev` only when clean and safely ancestral.
