# Worktree Location Policy Plan

Date: 2026-04-23

## Goal
Clarify the existing worktree-first workflow so every normal task worktree for this repo is created under `C:\Users\operator\source\repos\worktrees` while preserving task branches as the durable handoff surface.

## Assumptions
- The policy applies to task worktrees created for normal write work in this repository.
- The protected root checkout remains outside the task-worktree parent at `C:\Users\operator\source\repos\OpenCodeAvalonia`.
- The task branch, not the task worktree directory, remains the durable authority after completed work is committed.

## Unknowns
- None for repo policy. OpenCode global path allowance is an operator config action and should be explained, not performed, in this pass.

## Checklist
- [x] status: completed | owner: coordinating agent | file scope: workflow docs | deliverable: verify existing policy language | verification: grep/read workflow docs | blocker: none | done-when: gap is known
- [x] status: completed | owner: coordinating agent | file scope: `AGENTS.md`, `docs/decisions/`, `docs/playbooks/`, `docs/architecture/` | deliverable: canonical task-worktree parent policy | verification: docs reviewed after edit | blocker: none | done-when: workflow authority names `C:\Users\operator\source\repos\worktrees`
- [x] status: completed | owner: coordinating agent | file scope: docs-only validation | deliverable: docs-only verification | verification: `git diff --check` | blocker: none | done-when: diff has no whitespace errors

## Result
The workflow docs now guarantee that normal task worktrees for this repo are created under `C:\Users\operator\source\repos\worktrees`. The task branch remains the durable handoff surface after completed work is committed.
