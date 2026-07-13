# Docs Maintenance Playbook

Use this playbook when repo docs become noisy, stale, or contradictory.

## Principles
- Docs are code: keep them in Git, update them with behavior changes, and validate diffs before commit.
- Keep current truth separate from historical execution records.
- Prefer short current-state summaries plus dated plans over long mixed chronology pages.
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
| Transcript rendering, work-boundary collapse, and compaction projection detail | `docs/reference/transcript-projection.md` |
| Release, compatibility, accessibility posture | `docs/reference/` |
| Durable decisions | `docs/decisions/`, routed by `docs/decisions/README.md` |
| Repeatable commands/workflows | `docs/playbooks/` |
| Dated implementation or review record | `plans/` |
| Manual blockers, unavailable resources, and bypass/fallback state for active work | active dated plan under `plans/`, using the ledger from `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` |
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
- When review is triggered, record scopes, task/session identifiers when available, synthesis, flat done ledger, and `Manual Blocker And Bypass Ledger` in the required active dated plan before editing. Honor explicit user-requested lane counts.
- Preserve merge-conflict branch-intent investigation, protected-root/publication constraints, one initial review wave, direct owner remediation, and targeted re-review unless a named material invalidation requires a cumulative pass.

## First-RC Sidecar Wording
Use this canonical wording when relevant:

```text
First RC is single/current-RID only: it supports the repo-selected validated custom sidecar identity supplied through the app-local or override path for the host's current RID, currently release `1.16.2-avalonia.20260608.1` or stamped dev `1.16.2-avalonia.dev`; it preserves RID-aware resolver/provenance seams for future multi-RID packaging and does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix.
```

## Docs-Only Validation Commands

Use these checks for docs-only edits, then add the relevant gate/review/parser/agreement checks when the docs edit changes command semantics, workflow policy, public contracts, build/test files, runtime behavior, sidecar expectations, or validation obligations. Run them from the assigned task worktree for write work.

```powershell
git diff --check
```

Search edited Markdown for unresolved conflict markers. In PowerShell, prefer `rg` when available:

```powershell
rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples -g "*.md"
```

Run targeted stale-wording scans that match the touched docs. Common examples:

```powershell
rg "SampleOrchestration|OpenCodeAvalonia\.SampleHost|tests/OpenCodeAvalonia\.SampleHost" AGENTS.md README.md docs plans samples -g "*.md"
rg "push it|task branch|protected root|read-only|worktree" AGENTS.md docs/playbooks docs/decisions plans/README.md -g "*.md"
rg "official sidecar|ambient .*PATH|multi-RID|dynamic sidecar" AGENTS.md README.md docs plans -g "*.md"
```

Review the changed-file list and diff/stat before committing:

```powershell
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
- When proportional planning triggers apply, does the plan include a `Manual Blocker And Bypass Ledger`, and does status text say whether it is clear?
- Could any future-looking, deferred, research-only, historical, external/upstream-owned, or transient item silently alter current scope, routing, validation, API promises, or completion criteria? If yes, use the future-consideration promotion gate.
