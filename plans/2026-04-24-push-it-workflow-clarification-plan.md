# Push It Workflow Clarification Plan

Date: 2026-04-24

## Goal
Lock the repo instruction that a bare `push it` request to an agent means merge the committed task branch to remote `dev` (`origin/dev`) through the normal documented merge-to-dev procedure, not push the task branch itself.

## Assumptions
- The agent has already created a commit on its assigned task branch when the user says `push it` without other context.
- Remote `dev` remains the integration authority for normal task handoff.
- Task branches remain local by default and are pushed only when the user explicitly asks to push that specific branch.

## Unknowns
- None for this docs-only clarification.

## Checklist
| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | current agent | `AGENTS.md`, workflow docs, decision records, current-state docs | Bare `push it` semantics documented consistently | Markdown inspection plus git diff review | none | Agents can distinguish merge-to-`origin/dev` from explicit branch pushes |

## Result
Repo instructions now treat `push it` with no other context as authorization for the existing merge-to-`origin/dev` closeout flow after the agent has committed task-branch work. Pushing the task branch itself requires explicit branch-targeted wording from the user.
