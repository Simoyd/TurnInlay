# Agent Compatibility Policy Plan

## Status

- Date: 2026-06-12
- Phase: validation complete
- Branch/worktree: `ai/compat-policy` in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-compat-policy`
- Goal: align repo agent/API compatibility instructions with the shared current-scope/public-contract guidance without overriding it.

## Scope

- Update only repo instruction/documentation files governing agent behavior and repo policy.
- Encode that repo-owned preview APIs are not compatibility-locked by default, future-looking items are not current obligations, and external/upstream/public contracts remain human decision points.
- Do not change product source, tests, generated artifacts, or `upstream/opencode` source.

## Required Review Gate

Foundational workflow-policy gate completed before policy edits:

| Lane | Task/session id | Scope | Result |
| --- | --- | --- | --- |
| 1 | `session-id-0357` | Authoritative placement and minimal documentation scope | Recommended `AGENTS.md` as the operative source, with only tiny supporting references if needed. No human decision needed. |
| 2 | `session-id-0356` | Compatibility semantics, future-gate integration, and avoiding over-ceremony | Recommended splitting repo-owned preview APIs from external/upstream/stable contracts and integrating with the existing future-consideration gate. No human decision needed. |

Synthesis: make `AGENTS.md` the concise operating rule, avoid a new ADR or compatibility matrix, and add only small dashboard/reference alignment if needed. Treat hypothetical future consumers as future caveats, not blockers; preserve current tests, audited callers, active repo policy, explicit user instructions, and locked decisions.

## Current Plan

1. Add a compact repo-owned API compatibility section to `AGENTS.md`.
2. Add only minimal current-state/reference alignment if the authoritative wording would otherwise be hard to discover or contradict existing API posture.
3. Run docs-only validation from the task worktree.
4. Commit the intended documentation changes locally on `ai/compat-policy`.

## Flat Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Read `AGENTS.md` and loaded `worktree-flow` | Done | Coordinator preflight before worktree creation. |
| Required read-only review lanes | Done | Lanes above. |
| Task worktree created from `origin/dev` | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-compat-policy` on `ai/compat-policy`. |
| Active plan created before policy edits | Done | This file. |
| Policy docs updated | Done | `AGENTS.md`, `docs/architecture/current-state.md`, and `docs/reference/compatibility-versioning.md`. |
| Future-consideration promotion gate | Clear | No future/deferred/speculative item was promoted into current scope; speculative host consumers are explicitly caveats, not API locks. |
| Docs-only validation | Done | `git diff --check` passed; conflict-marker scan found no matches; targeted compatibility/future-wording scans were reviewed. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Human compatibility decision | Clear | User supplied the repo-specific policy; no additional decision needed. |
| Product tests | Not applicable | Docs/instructions only; no product code/contracts/build/runtime behavior changed. |
| Manual/UI validation | Not applicable | No UI or runtime behavior changed. |
| Bypasses/fallbacks | None | No bypass used. |

## Validation Plan

- `git diff --check`
- Conflict-marker scan over edited Markdown and repo docs route.
- Targeted stale/agreement scans for public API, compatibility, future-consideration, and external/upstream wording.
- Product tests: not applicable for docs-only instruction changes.

## Validation Results

- Passed: `git diff --check`.
- Passed: conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)` over Markdown files found no matches.
- Passed: targeted compatibility/future-wording scans found the new intended policy wording plus existing historical/future/stable-API caveats; no contradictory current obligation was found.
- Not applicable: product build/tests, because only docs/instructions changed.
