# Root Checkout Path Guardrail Plan

Date: 2026-04-25

## Goal
- Prevent future post-push root-sync steps from targeting the parent repository container instead of the protected root checkout.

## Trigger
- During the power-user control roadmap closeout, the remote `origin/dev` push succeeded from the task worktree, but two post-push root inspection commands were incorrectly aimed at `C:\Users\operator\source\repos` instead of `C:\Users\operator\source\repos\OpenCodeAvalonia`.

## Scope
- Update durable workflow guardrails only.
- Keep the existing worktree-first and branch-authority policy intact.

## Checklist
- [x] Finish the previous push closeout using the correct root checkout path.
- [x] Add an explicit protected-root path rule to `AGENTS.md`.
- [x] Add the same durable guardrail to the worktree branch authority decision.
- [x] Validate documentation-only changes.
- [x] Commit the guardrail update on the task branch.

## Validation
- `git diff --check` passed with only Git LF-to-CRLF working-tree warnings.
