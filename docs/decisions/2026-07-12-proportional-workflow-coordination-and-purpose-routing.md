# Proportional Workflow Coordination And Purpose Routing

Date: 2026-07-12
Status: Accepted

## Context

OpenCodeAvalonia accumulated fixed review counts, broad dated-plan triggers, and role selection based on phrases such as `xhigh agent`. Those rules made ordinary bounded work inherit ceremony without improving its evidence, while genuinely risky work still needs independent review, durable planning, and strict publication/cleanup controls.

## Decision

### Review Is Risk-Triggered

Independent review is exceptional for ordinary bounded work and required when a change or operation materially affects a named hard-risk boundary, including:

- security, secrets, credentials, privacy, or trust;
- destructive cleanup, deletion, data loss, durable migration, or corruption-relevant recovery;
- publication, push, release, outgoing-history safety, or submodule reachability;
- filesystem containment, protected-root, worktree, branch, or ownership authority;
- parallel-writer integration or a shared cross-cutting seam with independently coupled consumers;
- broad cross-cutting workflow policy or a locked public/external contract;
- another equivalently hard current-scope risk required by the user or current repo authority.

Use one independent read-only lane for each materially distinct risk or evidence seam. There is no repo-wide fixed lane count. An explicit user-requested count remains authoritative. Complete one initial review wave, consolidate findings by mechanism, send accepted findings directly to the informed write owner, and use targeted re-review after local fixes. Repeat cumulative review only after a named material invalidation.

### Planning Is Proportional

Every write task still needs a lightweight acceptance/done check. A dated plan with a flat done ledger and `Manual Blocker And Bypass Ledger` is required when any of these apply:

- broad, cross-cutting, materially multi-phase, or high-uncertainty work;
- a hard-risk boundary listed above;
- multiple write owners, branch integration, or coordinated upstream/submodule publication;
- runtime sidecar, artifact provenance, release, or package evidence;
- an actual manual blocker, bypass/fallback, unavailable resource, or manual acceptance checkpoint;
- an explicit user request for a durable plan.

Ordinary bounded work may use a lightweight todo/acceptance check instead. The absence of a dated plan never relaxes documentation, validation, blocker reporting, completion integrity, or the required local task-branch commit.

### Roles Are Chosen By Purpose And Reach

Choose the role before choosing model or reasoning depth:

| Purpose | Route |
| --- | --- |
| Implement, repair, validate, commit, and hand off | One write owner |
| Answer one bounded evidence gap or perform a light review | `scout` |
| Deep, comprehensive, root-cause, max-confidence, or hard-risk read-only work | `investigate` |

Words such as `high`, `xhigh`, or a requested model describe reasoning intent; they do not select a role by themselves. Parallel writers still require separate worktrees/branches, stable disjoint seams, and one integration owner.

## Preserved Constraints

This decision does not weaken protected-root/worktree ownership, read-only non-mutation, secret review, explicit parent push authority, no-force behavior, publication reachability, outgoing-history checks, cleanup artifact classification, manual evidence, current-RID sidecar provenance, or completion integrity.

## Supersedes And Narrows

This decision supersedes the fixed review count and shorthand-based role routing in `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md`, narrows the foundational-review and planning consequences in `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md`, and narrows the broad nontrivial-plan rule in `docs/decisions/2026-04-22-repo-bootstrap-and-control-first-boundary.md`.

## Consequences

- Clear bounded implementation proceeds directly with owner validation and a local task commit.
- Risky work still receives independent review, but lane count follows distinct risk seams rather than a fixed quota.
- Plans remain durable coordination and blocker artifacts instead of mandatory ceremony for every semantic change.
- Agent role and reasoning depth can be selected independently without converting an implementation request into preliminary investigation.
