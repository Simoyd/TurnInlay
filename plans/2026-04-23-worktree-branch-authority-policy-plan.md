# Worktree Branch Authority Policy Plan

Date: 2026-04-23

## Goal
Lock the workflow correction that a single thread works in one assigned task worktree and commits completed work to its task branch, making the branch the authority instead of the worktree directory.

## Assumptions
- `dev` remains the local integration branch for task work.
- The root checkout remains protected for normal write work.
- A thread may receive follow-up requests after its first commit, but it should continue in the same assigned task worktree unless the user explicitly redirects it.

## Checklist
- status: completed
- owner: coordinating agent
- file scope: `AGENTS.md`, workflow playbooks, decision note, this plan
- deliverable: durable docs requiring one worktree per thread and automatic task-branch commits for completed work
- verification: documentation diff review and git status before commit
- blocker: none
- done-when: policy is committed to the task branch

## Outcome
The workflow docs now state that the worktree is an execution sandbox, the task branch commit is the durable authority, completed work should be committed without a separate routine permission prompt, and a thread must not switch to or create a second task worktree unless explicitly told to do so.
