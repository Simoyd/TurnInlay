# Default Local Commit Policy Plan

Date: 2026-04-24

## Goal
Remove local-commit ambiguity from repo policy. Normal write tasks should end with a local task-branch commit after validation. The primary git guardrails are to stay out of the protected root workspace and avoid remote pushes or merges unless explicitly authorized.

## Assumptions
- A local task-branch commit is the default completion mechanism for normal write work.
- Pushing a task branch, merging to `origin/dev`, and touching the protected root checkout remain separate actions with separate authorization rules.
- If a safe commit cannot be made because of secrets, unrelated changes, unresolved conflicts, or out-of-scope files, the agent should stop, leave the task worktree intact, and report the blocker instead of asking whether routine completed work should be committed.

## Work Items

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `AGENTS.md` | Replace permission-framed local commit wording with default-commit wording | policy diff review | None | `AGENTS.md` states normal write tasks end in a local task-branch commit |
| completed | OpenCode | workflow docs and decision docs | Align durable docs and remove permission-framed local commit references | grep and diff review | None | No current policy text frames local commits as needing extra authorization |
| completed | OpenCode | task branch | Commit this policy correction locally | `git status --short`, commit hash | None | Branch contains a clean policy-correction commit |

## Validation Plan
- `git diff --check`
- Targeted grep for removed commit-caution language.

## Result
Completed. Repo policy now states that normal write tasks end with a local task-branch commit after validation, without permission-framed commit language. The primary guardrails are workspace isolation, safe task-branch contents, and no remote push or merge unless explicitly authorized. Validation passed with `git diff --check` and targeted grep for removed commit-caution phrases.
