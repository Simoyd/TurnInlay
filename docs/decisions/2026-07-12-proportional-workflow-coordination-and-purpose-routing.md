# Proportional Workflow Coordination And Purpose Routing

Date: 2026-07-12
Status: Accepted; direct-build planning and evidence ownership corrected 2026-11-01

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

### Implementation Does Not Imply A Formal Planning Phase

Every write task needs a lightweight scope/acceptance check. Authorized implementation defaults to direct `build`, including work across multiple projects. The canonical operating rule is `AGENTS.md`, under **Planning, Evidence, And Completion Integrity**.

The former category-based dated-plan triggers are removed. Task size, cross-layer work, risk labels, upstream/sidecar/artifact/release work, parallelism/integration, or an unavailable resource/manual checkpoint do not alone establish a formal-plan requirement. They still require the applicable review, proof, authorization, and honest reporting.

Formal planning remains for an explicit user planning/max-confidence request or a named current task-specific pre-implementation design-approval contract. Read designated plans, but respect configured role ownership: do not require build to write or maintain them, clone global instructions locally, or rename a formal plan to evade that restriction.

Record actual blockers, review findings, scoped manual acceptance, and proof limits in the relevant owning repository documentation and handoff, or an existing plan when the active role may maintain it. This removes the indirect plan prerequisite without permitting silent bypasses or weakening required evidence. No global configuration change is part of this correction.

### Handoff Follows The Active Phase

Direct build and final QA remain end-to-end. A coordinated source pass supplies the complete substantial foundation, not merely stubs or an upstream-only commit; ordinary finishing work and unrun QA transfer as required `QA Starting Issues`. Safe provisional candidate commits are not final correctness claims. QA owns finishing proof and retains the human checkpoint for a genuinely missing major capability or necessary material architectural departure. The absence of a dated plan never relaxes final docs, validation, blocker reporting, or the local task-branch commit.

### Roles Are Chosen By Purpose And Reach

Choose the role before choosing model or reasoning depth:

| Purpose | Route |
| --- | --- |
| Implement, repair, validate, commit, and hand off | One write owner |
| Answer one bounded evidence gap or perform a light review | `scout` |
| Deep, comprehensive, root-cause, max-confidence, or hard-risk read-only work | `investigate` |

Words such as `high`, `xhigh`, or a requested model describe reasoning intent; they do not select a role by themselves. Parallel writers require separate worktrees/branches, stable disjoint seams, and one integration owner. That owner also consolidates and cleans terminal workers during the same prompt under the [standing worker-cleanup direction](2026-11-15-worker-worktree-consolidation.md), without waiting for `dev_local` closeout. Sequential workspace transfer remains allowed after terminal/quiescent ownership preflight.

## Preserved Constraints

This decision does not weaken protected-root/worktree ownership, read-only non-mutation, secret review, explicit parent push authority, no-force behavior, publication reachability, outgoing-history checks, cleanup artifact classification, manual evidence, current-RID sidecar provenance, or completion integrity.

## Supersedes And Narrows

This decision supersedes the fixed review count and shorthand-based role routing in `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md`, narrows the foundational-review and planning consequences in `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md`, and narrows the broad nontrivial-plan rule in `docs/decisions/2026-04-22-repo-bootstrap-and-control-first-boundary.md`.

## Consequences

- Authorized implementation proceeds directly with owner validation and a local task commit unless an explicit planning/approval requirement applies.
- Risky work still receives independent review, but lane count follows distinct risk seams rather than a fixed quota.
- Formal plans remain available for explicit planning; required evidence does not depend on creating or maintaining one.
- Agent role and reasoning depth can be selected independently without converting an implementation request into preliminary investigation.

## 2026-11-01 Repository-Only Correction Evidence

The correction was implemented from task base `44e63a02bd884c43b673b2b2623dc2abe68cafec` on `ai/repo-build-workflow`. The reviewed design snapshot in `plans/2026-11-01-repo-build-workflow-plan.md` remains unchanged; this section records actual implementation evidence, not another plan or a global-role override.

- Pre-edit policy review: passed, recorded in the design snapshot (`review-cf0b21afd385`). The repository-only scope and preserved gates remain the reviewed choices.
- Current-authority discovery: the initial audit at parent base `22b5f1b6f` (`review-764092b7767a`) and bounded frozen-base consumer lookup (`review-8f4f3a2e00f3`) supplied evidence; the owner reconciled the actual delta rather than treating either report as acceptance.
- Reached roots: `AGENTS.md`, `.github/copilot-instructions.md`, `docs/README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/decisions/README.md`, `plans/README.md`, and the designated design snapshot. The changed policy consumers are the proportional/completion/manual-blocker/manual-QA/upstream-workspace/upstream-local-completion decisions and the dispatch, Codex, head-down, gap-check, docs-maintenance, workflow-script, test-selection, and code-style playbooks. The shared-topology decision needed only its proof-record location corrected.
- Preserved boundary nodes: worktree authority, no-out-of-repo writes, preflight-first, local-`dev_local` integration, and upstream-runtime artifact intake. Ordinary operations remain task-worktree-local or separately guarded filesystem-`local` closeout; Internet publication remains operator-only. Old remote/Windows procedures and the old future-promotion question rule remain explicitly historical/corrected, not active ordinary routes. Bootstrap/hardening supersession notes now point to the current planning rule. Product/release-only approval contracts and unrelated historical plans were not rewritten.
- Owner semantic agreement review: passed for ordinary no-plan multi-project implementation, manual-blocker/review evidence without forced plan maintenance, explicit planning/max-confidence, non-mutating investigations, source-to-QA readiness, final artifact/manual proof, and separate publication/cleanup authority. Targeted scans found the old stop-and-ask wording only in the already-superseded decision, not the active dispatch template.
- Documentation checks: `git diff --check`, `git diff --cached --check`, edited-Markdown conflict scans, and protected product/configuration/script/gitlink/design-plan scope checks passed. The owner reviewed the complete delta and classified the remaining historical/product-only references rather than treating a zero-string scan as proof.
- Independent implementation-diff review: passed. Read-only `investigate` session `review-aac9efcb2bac` reviewed all 21 Markdown changes in frozen staged tree `d5b2c5197ecb66b13fae412e0451e02016318d1b`, verified identity before/after, and returned acceptable with no material findings. The owner adopted that result; the subsequent change records this receipt only, with no policy alteration, and final diff checks are repeated before committing.
- Product builds/tests: not applicable; no product code, runtime contracts, test implementation, scripts, gitlinks, or configuration changed. Runtime/model-response replay: not run; no model-response evaluation or subjective wording test was created.
- Manual blocker/bypass ledger: clear. Human decisions: none. Global configuration and project agent/skill overrides were not changed. The unrelated divergence-preparation and inherited upstream `/commit` descriptions remain outside this task, as the reviewed scope requires.

Local commit identity and any separately authorized integration are reported in the final handoff; this record does not imply protected-root integration or replacement of instructions already loaded in another session.
