# Agent Completion Integrity Gate

Date: 2026-04-27

## Decision
Agents must not report clean completion until requested scope has been audited against actual implementation, docs, validation, and handoff evidence.

For nontrivial write work, derive a flat acceptance checklist from the user request, designated plan if any, affected docs, validation expectations, and branch/handoff requirements. A new formal plan is not required; follow `AGENTS.md` for role ownership and evidence location. Each final-acceptance item must be implemented and validated, explicitly out of scope by user instruction, blocked by a named dependency, or incomplete with the remaining work named.

Completion is phase-specific. Direct build and final QA own full task acceptance. An explicitly coordinated implementation assignment may report `READY_FOR_QA` once its substantial foundation and central connections exist, with ordinary finishing defects and unrun proof transferred as required `QA Starting Issues`. Safe provisional commits preserve that candidate, not a correctness claim. This is neither final product completion nor a reason to impose full QA before source handoff. QA retains the human checkpoint for a genuinely missing major system or necessary material architectural departure.

Incomplete requested work is a problem state. Partial implementation, TODO-only scaffolding, missing required validation, stale durable docs, uncommitted completed work, unresolved acceptance criteria, unsafe commit blockers, or uncertainty about whether scope is satisfied must not be described as `No problems`, `complete`, `done`, or equivalent clean handoff wording.

For an upstream OpenCode task, completion of the requested local implementation is independent from optional remote closeout. A clean local upstream commit and validated local parent handoff commit may intentionally record a local-only gitlink in the retained assigned worktree. If the user has not requested publication or merge-to-dev, remote reachability, publication credentials, and parent push are not acceptance criteria and must not turn that complete local handoff into `Blocked` or `Incomplete`.

Final response state lines must reserve clean state wording for the completed phase/claim. A source handoff names `READY_FOR_QA`, pending QA, and the exact candidate location. If the assigned phase itself is unfinished, use `Incomplete` or `Blocked`, name the remaining work or blocker, and say where the partial state lives. Do not label pending final acceptance as product completion.

Subagent reports are evidence only. The coordinating agent owns the final completion audit against the current diff, docs, validation output, and git state.

## Rationale
The repo already had strong branch/worktree, validation, docs, and final-state-line rules, but those rules did not explicitly define when the requested work itself was complete. This allowed branch mechanics or partial forward motion to be mistaken for successful task completion.

External agent guidance converges on the same fix:

- Strong agents need explicit acceptance criteria and verification commands.
- Repository custom instructions should document build/test validation paths.
- Zero-exception rules are best enforced by deterministic hooks or guardrails when the platform supports them.
- Final output should be checked after work completes, and guardrail failures should halt or be reported explicitly.

This repo therefore treats completion as a checked condition rather than a conversational tone.

## Rules
- Keep an acceptance checklist for nontrivial write tasks; use a todo list or an existing plan when the active role may maintain it.
- Do not mark checklist items complete before the evidence required for their assigned phase is present. Planning/research/source readiness cannot stand in for final implementation/QA acceptance.
- Do not use `No problems` or equivalent clean wording when any requested item is unfinished, unvalidated, undocumented, unsafe to commit, or uncertain.
- Report validation as `passed`, `failed`, `timed out`, `blocked`, `not run`, or `not applicable`; do not blur missing validation into success.
- If a task cannot close fully, explicitly report what finished, what remains, why it remains, and where the partial state lives.
- Distinguish `local implementation/handoff complete; publication not requested` from a publication blocker. Only call publication `blocked` after authorized closeout actually requires it and a concrete guard, credential, network, remote-state, or safety failure prevents it.
- The coordinating agent must verify subagent claims before using them as final completion evidence.
- If future tooling supports repo-enforced stop/completion hooks for the active agent platform, prefer a deterministic hook or guardrail that blocks clean final reporting when the done ledger is incomplete.
