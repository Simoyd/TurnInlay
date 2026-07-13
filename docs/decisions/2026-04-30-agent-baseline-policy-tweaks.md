# Agent Baseline Policy Tweaks

Date: 2026-04-30

Supersession note, 2026-07-12: fixed workflow-review counts and shorthand-based `investigate` routing below are superseded by `docs/decisions/2026-07-12-proportional-workflow-coordination-and-purpose-routing.md`. Read-only non-mutation and the remaining safety rules stay in force.

## Decision
Read-only investigations and reviews are a separate operating mode from write work. They do not require a task worktree, plan file, docs update, commit, or mutation, and they must report stale docs or recommended edits instead of applying them unless the user explicitly asks for implementation.

Foundational workflow-policy changes require stronger review: changes to agent workflow, reasoning policy, filesystem boundaries, worktree or branch authority, merge/cleanup procedure, completion integrity, or subagent dispatch policy require `2` to `3` read-only `investigate` lanes using `gpt-5.5` with `xhigh` reasoning before implementation unless the user explicitly scopes a smaller emergency fix.

User shorthand such as `xhigh agent`, `high-reasoning agent`, or `xhigh review lane` means a read-only `investigate` subagent by default unless the user explicitly asks for a write-capable implementation lane or names a different agent type.

Repo-specific agent operating policy remains centralized in `AGENTS.md`. The unused `.github/agents/` catalog is not part of the current repo baseline; if repo-local agent definitions are reintroduced later, they must require reading `AGENTS.md` in full before substantive work and rereading it in full after every compact, compaction, resume, or context loss.

Windows cleanup wording must keep the cleanup target explicit: task-worktree cleanup and Git operations target the completed task worktree. Repo-local scripts may coordinate the flow only when task-worktree Git operations use explicit targets such as `git -C <task-worktree>`.

## Rationale
The previous baseline made read-only reviews too heavy by implying write-work ceremony even when the user only wanted investigation. It also let foundational repo-operating policy changes look like normal docs edits, even though mistakes in those rules can create expensive branch, cleanup, or filesystem-boundary failures.

## Consequences
- Read-only reviews can stay fast and non-mutating while still respecting `AGENTS.md` and filesystem boundaries.
- Durable gap ledgers and documentation fixes still use the normal worktree-first workflow once implementation is requested.
- Foundational workflow changes get explicit high-reasoning review before broad policy edits.
- Ambiguous user requests for an `xhigh agent` route to the `investigate` agent instead of silently falling back to normal implementation agents or unspecified defaults.
- Agent instruction drift is reduced by keeping the active repo policy in `AGENTS.md` and `.github/copilot-instructions.md` only.
- Windows closeout remains safe because scripts and manual commands must target the completed task worktree, not the protected root checkout.
