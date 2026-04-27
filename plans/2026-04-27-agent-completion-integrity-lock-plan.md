# 2026-04-27 Agent Completion Integrity Lock Plan

## Status
- Status: implemented locally; docs validation passed.
- Owner: coordinating implementation agent.
- Branch: `ai/agent-completion-lock`.

## Why This Plan Exists
Agents were allowed to report clean completion after moving a task in the right direction but leaving material parts unfinished. In this repo that is a severe workflow failure: incomplete requested work, missing validation, missing docs, or an uncommitted handoff is not "no problem".

This plan locks a stricter completion contract into the durable repo instructions so future agents must prove completion against requested scope before using any clean final state wording.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/playbooks/codex-workflow.md`
- `docs/playbooks/agent-dispatch-prompt-standard.md`
- `docs/playbooks/test-selection.md`
- `docs/decisions/2026-04-23-worktree-branch-authority.md`

## External Research Inputs
- Anthropic Claude Code best practices emphasize giving agents verification criteria, separating explore/plan/implement/commit for nontrivial work, and using hooks for zero-exception actions rather than relying only on advisory instructions.
- Anthropic Claude Code hooks documentation exposes `Stop`, `SubagentStop`, and `TaskCompleted` lifecycle points that can block premature stopping or premature task completion when a platform supports deterministic hook enforcement.
- GitHub Copilot coding-agent best practices emphasize clear, well-scoped tasks, explicit acceptance criteria, file-scope direction, build/test validation, and repository custom instructions that document validation commands.
- OpenAI Agents SDK guardrails describe output guardrails and tripwire behavior as the durable pattern: final output should be checked after work completes, and policy failures should halt or be reported explicitly instead of passing silently.

## Repo Findings
- The repo already has strong worktree, branch, validation, docs, and final-state-line rules.
- The missing lock was not infrastructure; it was a final completion integrity gate that says exactly when an agent may claim work is done.
- Existing examples used `No problems` as a state prefix, which can train agents to treat partial completion as success if branch/commit mechanics happened.
- Existing dispatch guidance required end-to-end completion but did not require an explicit done ledger or acceptance-criteria audit before final reporting.

## Decision
Add a repo-wide completion integrity gate:

- Nontrivial write work must derive a flat done ledger from the user request, active plan, affected docs, validation expectations, and handoff requirements.
- An item can be marked complete only when the code/docs/tests/commit evidence for that item exists, or when the user explicitly narrowed it out of scope.
- Partial implementation, unrun required validation, stale docs, uncommitted completed work, unresolved acceptance criteria, or "I moved it in the right direction" progress are incomplete/problem states.
- Final responses must not use `No problems`, `complete`, `done`, or equivalent clean state wording unless every requested item is implemented and validated or explicitly out-of-scope.
- If any part remains incomplete, the final state line must start from `Incomplete` or `Blocked`, name the remaining work, and say where the partial state lives.
- Subagent reports are evidence, not authority. The coordinating agent owns the final completion audit against diff, docs, validation, and commit state.

## Implementation Checklist
- [x] Create this dated plan.
- [x] Update `AGENTS.md` with a completion integrity gate and state-line wording changes.
- [x] Update `docs/playbooks/codex-workflow.md` with the done-ledger workflow.
- [x] Update `docs/playbooks/agent-dispatch-prompt-standard.md` so dispatched agents cannot close partial work as success.
- [x] Add a durable decision record under `docs/decisions/`.
- [x] Update `docs/architecture/current-state.md` and `docs/architecture/repo-map.md`.
- [x] Validate the documentation diff.
- [x] Commit the completed task branch locally.

## Validation Plan
- `git diff --check` passed with line-ending warnings only.
- Changed markdown diff was reviewed for contradictions with the existing worktree-first workflow.

## Done When
The durable repo instructions make incomplete requested work a first-class incomplete/problem state, clean completion wording is reserved for audited completion, and the task branch is committed locally.
