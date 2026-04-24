# Worktree Branch Authority Policy Plan

Date: 2026-04-23

## Goal
Lock the workflow correction that a single agent thread works in one assigned exclusive task worktree and commits completed work to its task branch, making the branch the authority instead of the worktree directory.

## Assumptions
- `dev` remains the local integration branch for task work.
- The root checkout remains protected for normal write work.
- A thread may receive follow-up requests after its first commit, but it should continue in the same assigned task worktree unless the user explicitly redirects it.
- No other agent thread is expected to work inside a thread's assigned task worktree.
- If the user wants a separate workspace, they will open a new context and that context will create its own worktree from `dev`.

## Checklist
- status: completed
- owner: coordinating agent
- file scope: `AGENTS.md`, workflow playbooks, decision note, this plan
- deliverable: durable docs requiring one exclusive worktree per thread and automatic task-branch commits for completed work
- verification: documentation diff review, `git diff --check`, and git status before handoff
- blocker: none
- done-when: policy docs are updated consistently and validation passes

## Outcome
The workflow docs now state that the worktree is an execution sandbox, the task branch commit is the durable authority, completed work should be committed without a separate routine permission prompt, and a thread must not switch to or create a second task worktree unless explicitly told to do so. The policy also states that each task worktree is exclusive to its agent thread, other threads must not share or borrow it, and separate workspace ownership requires a separate user-created context with its own worktree.
