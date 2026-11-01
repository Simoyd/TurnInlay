# Philosophy And Agent Workflow Hardening

Date: 2026-05-01

## Status
Accepted

Supersession note, updated 2026-11-01: the foundational-review, planning, and lane-count consequences below are narrowed by `AGENTS.md` and `docs/decisions/2026-07-12-proportional-workflow-coordination-and-purpose-routing.md`. Risk-triggered review does not itself require a formal plan or design switch. Current evidence-location and role-ownership rules replace plan-only ledger requirements; authority, read-only, safety, and proof principles remain accepted.

## Context
The repository was initially transcribed from prior repo patterns with weaker reasoning than the workflow now requires. The user requested a source-backed review of DayTrading, BurnWindow, PnL-Drive, this repo's docs, and current online agent-practice guidance so OpenCodeAvalonia can keep the best philosophy without becoming subordinate to older repos.

## Decision
1. OpenCodeAvalonia is the current authority for its product boundary, workflow, branch/worktree model, filesystem boundary, and completion discipline.
2. DayTrading, BurnWindow, and PnL-Drive are historical source inspirations. They are useful evidence for intent, but their current docs, branches, scripts, or implementation patterns do not override this repo's checked-in docs and decisions.
3. Import DayTrading's durable principles only where they fit this repo: docs as durable truth, support surfaces subordinate to the real product boundary, evidence-backed capability claims, fail-closed status, explicit fallback/blocker reporting, and end-to-end completion.
4. Do not import DayTrading's root-branch workflow, user-overridable outside-repo writes, or repo-specific search-tool bans.
5. Import PnL-Drive's Avalonia/UI discipline only where it fits this repo: explicit keyboard behavior, UI evidence when practical, change-based validation maps, and avoiding duplicated instruction-file drift.
6. Keep BurnWindow as a secondary recorded influence for fresh-start reading order and wayfinding unless its exact repo becomes available for renewed source-backed review.
7. Treat read-only investigation as non-mutating. Fetching, package restore, submodule initialization, sidecar setup, builds, and tests are mutations unless the user has moved the task into write/implementation mode.
8. Semantic foundational workflow-policy changes require evidence from read-only `gpt-5.5`/`xhigh` review lanes before implementation. If those lanes are unavailable, broad policy edits are blocked unless the user explicitly narrows the change as an emergency fix.
9. Keep critical safety rules near the top of `AGENTS.md` because agent ecosystems differ in instruction discovery, precedence, and truncation behavior.
10. Use scripts, preflight checks, validation evidence, and explicit ledgers where possible; do not rely only on natural-language instructions for high-risk constraints.

## Online Guidance Considered
- Git worktree documentation supports isolated parallel checkouts and warns that submodule behavior across multiple worktrees has caveats, which reinforces this repo's task-worktree and submodule-cleanup rules.
- OpenAI Codex, Anthropic Claude Code, GitHub Copilot coding-agent, and OpenCode guidance generally support plan-first complex work, clear task context, branch/worktree isolation, explicit validation, and review-before-merge discipline.
- Agent-platform instruction discovery and permission defaults vary, so this repo keeps root `AGENTS.md` canonical, uses `.github/copilot-instructions.md` only as a pointer, and treats read-only prompts as insufficient by themselves when a tool can still mutate.

## Consequences
- Future agents should not treat older sibling repos as live authority when they conflict with this repo.
- Read-only review playbooks must not ask agents to fetch or run commands that write outputs.
- Follow `AGENTS.md` for formal-planning ownership and durable blocker evidence; read-only reviews report evidence in the response without mutation.
- Larger user-requested audits may use more than the normal agent count, but lanes must remain bounded and run in waves when needed.
- Docs should keep current truth compact and route detailed chronology to dated plans.
