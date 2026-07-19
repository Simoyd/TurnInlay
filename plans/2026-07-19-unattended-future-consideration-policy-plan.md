# Unattended Future-Consideration Policy Update

Date: 2026-07-19

## Scope

Align the repository's future-consideration and external-contract workflow with unattended execution: speculative items remain out of scope by default, verified current contracts remain constraints, and a genuinely unresolved current contract blocks only its affected path.

## Acceptance

- `AGENTS.md` no longer requires a mid-run question for hypothetical compatibility or speculative promotion.
- `docs/playbooks/future-consideration-promotion-gate.md` provides an unattended authority/default/blocker route and no question template.
- The accepted 2026-05-02 decision clearly identifies its superseded operational question requirement while retaining its historical rationale.
- Targeted agreement and stale-wording checks pass; product tests remain not applicable.

## Independent Review Record

- Bounded audit `session-id-0118` identified the mandatory question path and escalated only to reconcile imported workflow authority.
- Specialist follow-up `session-id-0117` inspected the active `worktree-flow` authority, found no additional conflict, and confirmed direct repair of the repository-local question path.
- Targeted candidate review `session-id-0116` found that two playbook clauses still made promotion user-exclusive, contrary to the active-policy authority order. The owner accepted `FCP-P1-01` for direct repair and expanded focused proof to reject user-exclusive promotion clauses.
- Targeted re-review resumed `session-id-0116` and verified `FCP-P1-01` resolved with no new P0/P1 regression in the directly affected semantics.
- Synthesis: preserve verified current/locked contracts and explicit non-goals; default speculative items to non-promotion; continue unaffected work; block and report only a path that depends on unresolved current authority.

## Decisions For Review

- No new technical limit or alternate execution path is introduced.
- The safe default is non-promotion, not compatibility machinery or silent contract breakage.
- A real unresolved current contract is an affected-path blocker and a final human-decision item; it does not stop unrelated work or trigger a mid-run question.

## Flat Done Ledger

- [x] Read current repository authority and the imported workflow procedure.
- [x] Complete the required independent contract-boundary review.
- [x] Update the two active operational policy documents.
- [x] Mark the older decision's question behavior as superseded in part.
- [x] Run docs-only validation and targeted agreement checks.
- [x] Review the final task-scoped diff and create the local handoff commit.

## Validation Record

- `git diff --check`: passed.
- Markdown conflict-marker scan across `AGENTS.md`, `docs/`, and `plans/`: passed.
- Initial active-authority stale question-rule and unattended-policy scans: passed but were insufficient to detect user-exclusive promotion wording.
- Post-review stale-question, exact user-exclusive-clause rejection, authority-order presence, supersession, and unattended-policy agreement scans: passed.
- Product build/tests: not applicable; product code, contracts, build, test, and runtime behavior are unchanged.

## Manual Blocker And Bypass Ledger

| Item | Status | Effect | Bypass |
| --- | --- | --- | --- |
| Manual blockers | Clear | None | None |
| Bypasses or fallbacks | Clear | None | None |
