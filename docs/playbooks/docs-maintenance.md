# Docs Maintenance Playbook

> Historical maintainer procedure, not instructions for this distribution. See [Contributing](../../CONTRIBUTING.md).

Use this playbook when repo docs become noisy, stale, or contradictory.

## Principles
- Docs are code: keep them in Git, update them with behavior changes, and validate diffs before commit.
- Keep current truth separate from historical execution records.
- Prefer short current-state summaries with linked historical evidence over mixed chronology pages. Preserve failures and their later disposition without leaving obsolete partial states as current blockers; do not create a formal plan merely to retain receipts.
- Use Diataxis as the default information architecture: reference, explanation, how-to/playbook, and tutorial/sample material should not blur together.
- Avoid pre-announcing future work as current capability.
- Use active voice, descriptive links, and exact file paths.
- Optimize for agents first: mode selection, authority hierarchy, exact routes, and small current-state surfaces are more valuable than narrative completeness.
- Prefer one authoritative reference plus short links from dashboards and indexes when detailed behavior is volatile.

## Where Content Goes
| Content | Location |
| --- | --- |
| Current live repo truth | `docs/architecture/current-state.md` |
| Product and sample boundary | `docs/architecture/product-boundary.md` |
| Exact public API/contract | `docs/reference/control-contract.md` |
| Transcript rendering and semantic compaction projection detail | `docs/reference/transcript-projection.md` |
| Release, compatibility, accessibility posture | `docs/reference/` |
| Durable decisions | `docs/decisions/`, routed by `docs/decisions/README.md` |
| Repeatable commands/workflows | `docs/playbooks/` |
| Dated implementation or review record | `plans/` |
| Retained sidecar intake/QA history moved out of the dashboard | `docs/architecture/2026-11-01-sidecar-validation-history.md`; explicitly historical, not policy or a second blocker register |
| Manual blockers, unavailable resources, and bypass/fallback state for active work | owning repository documentation, or an existing plan when the active role may maintain it; evidence requirements in `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` |
| Future/deferred/speculative classification and promotion decisions | `docs/playbooks/future-consideration-promotion-gate.md` for procedure; active plan or owning authority doc for explicit user promotion decisions |

## Supersession Rules
- Do not rewrite historical plans wholesale unless they are still presented as active authority.
- Add a short `Supersession Note` near the top of a stale plan when old guidance is likely to mislead agents.
- Name the current authority file in the note.
- If a front-door doc links to a stale plan, either update the link or label it as historical.

## ADR Maintenance
- Keep ADRs as durable decision records, not long operational playbooks when `AGENTS.md` already owns current procedure.
- Prefer `Date: YYYY-MM-DD`, `Status: Accepted`, and an optional `Supersession Note` near the top when touching decision docs.
- Use `Accepted; superseded in part by ...` or a short `Supersession Note` when an older decision remains historically valid but later policy narrows operational behavior.
- Never delete historical ADRs just because later decisions changed the current procedure.
- Name the current authority files in supersession notes, usually `AGENTS.md`, a newer ADR, `docs/architecture/current-state.md`, or `plans/README.md`.

## Semantic Workflow-Policy Edits
- Semantic changes to agent workflow, reasoning policy, filesystem boundaries, worktree or branch authority, merge/cleanup procedure, completion integrity, or subagent dispatch policy are not routine docs-only cleanup.
- Before implementation, apply the risk-triggered workflow-policy review in `AGENTS.md`. Ordinary bounded edits need no independent lane solely because they are semantic; security, destructive cleanup, publication, filesystem/worktree/branch authority, parallel integration, broad cross-cutting policy, locked contracts, and equivalent hard-risk changes require one read-only lane per distinct risk/evidence seam.
- When review is triggered, record its scope, privacy-safe task/session aliases when available, synthesis, and any blockers in owning repository documentation, or an existing plan when the active role may maintain it. For a session alias use `review-` plus the first 12 hex characters of SHA-256 of the ID (UTF-8, no newline), not the ID itself. Keep a lightweight acceptance checklist and satisfy the pre-edit review gate without automatically requiring a new formal plan or design switch. Honor explicit user-requested lane counts.
- Preserve merge-conflict branch-intent investigation, protected-root/publication constraints, one initial review wave, direct owner remediation, and targeted re-review unless a named material invalidation requires a cumulative pass.

### Finite Current-Authority Graph Review

For workflow-policy maintenance, review a finite authority graph instead of treating a named-file or zero-string scan as closure:

1. Start at `AGENTS.md`, `.github/copilot-instructions.md`, `docs/README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/decisions/README.md`, `plans/README.md`, and any designated plan. Do not create a plan merely to perform this review.
2. Follow every current workflow edge from those roots, including the manual blocker/checkpoint decisions, out-of-repo boundary, upstream local-completion decisions, workflow/dispatch/docs-maintenance playbooks, current integration decision, and external `worktree-flow` precedence edge. Do not traverse unrelated product/release detail merely because an index links to it.
3. Inspect semantic matches by category: identity (`origin/dev`, remote `dev`, `dev_local`); start/acquisition (fetch/fetched, remote-tracking, branch/worktree source); mutation (push, publication, `PublishCurrent`, refs, tags, releases, APIs, parent push); closeout (bare `push it`, merge-to-dev, root sync, fast-forward); cleanup (remote/local containment and post-push behavior); and ownership (ordinary agent, operator-only, historical/superseded, product/release-only, unrelated).
4. Classify every reached match as `active ordinary`, `active operator-only`, `explicitly historical/corrected`, `product/release-only`, or `unrelated`. Historical and operator-only matches are expected evidence; do not delete them globally.
5. Closure requires zero unscoped `active ordinary` remote-mutation or remote-integration routes. Record the reached node inventory, classifications, repairs, and excluded historical/product branches in the owning policy documentation, or an existing plan when the active role may maintain it.

This is a direct semantic review method, not a subjective Markdown test, wording scorecard, or requirement to query an LLM.

## First-RC Sidecar Wording
Use this canonical wording when relevant:

```text
First RC is single/current-RID only: it supports exact stamped dev `2.5.1-avalonia.dev` supplied through the app-local or override path for the host's current RID and pinned to the repo gitlink/source/RID/executable-name/hash identity; it preserves RID-aware resolver/provenance seams for future multi-RID packaging and does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix.
```

## Docs-Only Validation Commands

For native upgrade reconciliation, update the actual live reference body rather than placing a disclaimer over obsolete V1 engine/routes/schema claims. Current session snapshots are schema 3; managed-WSL package manifests still use their independent schema 2, and Bun text lock v1 is unrelated to the retired engine. Keep historical source pins, failures and plan ledgers intact and labeled; current selection/proof routes through `current-state.md`.

Use these checks for docs-only edits, then add the relevant gate/review/parser/agreement checks when the docs edit changes command semantics, workflow policy, public contracts, build/test files, runtime behavior, sidecar expectations, or validation obligations. Run them from the assigned task worktree for write work.

```bash
git diff --check
```

Search edited Markdown for unresolved conflict markers with WSL-native `rg` when available:

```bash
rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples -g "*.md"
```

Run targeted stale-wording scans that match the touched docs. Common examples:

```bash
rg "SampleOrchestration|OpenCodeAvalonia\.SampleHost|tests/OpenCodeAvalonia\.SampleHost" AGENTS.md README.md docs plans samples -g "*.md"
rg "push it|task branch|protected root|read-only|worktree" AGENTS.md docs/playbooks docs/decisions plans/README.md -g "*.md"
rg "official sidecar|ambient .*PATH|multi-RID|dynamic sidecar" AGENTS.md README.md docs plans -g "*.md"
```

Review the changed-file list and diff/stat before committing:

```bash
git status --short
git diff --name-only
git diff --stat
```

Product build/tests are `not applicable` for wording-only docs updates when product code/contracts/build/test/runtime behavior are untouched. Workflow-policy or validation-guidance docs changes need the matching gate/agreement checks, and script changes need parser checks. If a stale-wording scan returns intentional historical matches, confirm the surrounding text labels them as historical, superseded, rejected, or future-only.

## Review Checklist
- Does the doc describe current behavior, future work, or historical evidence?
- Is the sidecar/RID claim current-RID, release-grade, or explicitly future work?
- Are official OpenCode sidecars correctly rejected for the built-in path?
- Does a historical plan need a supersession note?
- Are release/accessibility/compatibility claims backed by recorded validation?
- Does the doc belong in `reference`, `architecture`, `decisions`, `playbooks`, or `plans`?
- Does `repo-map.md` stay path-focused while `plans/README.md` owns plan archive routing?
- Does any long current-behavior detail belong in a dedicated reference doc instead of `AGENTS.md`, `current-state.md`, or `plans/README.md`?
- Does the evidence record preserve real blockers/bypasses and scoped manual acceptance without creating an unnecessary formal-plan prerequisite? If a formal plan is explicitly required, does its allowed owner include the ledger?
- Could any future-looking, deferred, research-only, historical, external/upstream-owned, or transient item silently alter current scope, routing, validation, API promises, or completion criteria? If yes, use the future-consideration promotion gate.
