# Upstream Local Completion Policy Clarification

Date: 2026-07-20
Status: Complete

## Goal

Make the OpenCodeAvalonia workflow unambiguous: when a task changes `upstream/opencode`, the worker completes the whole local unit of work before any publication request. The worker commits the clean upstream change locally, records the gitlink in a local parent candidate, finishes parent implementation/docs/tests, builds and validates from that exact candidate, and creates the local parent handoff commit. Missing push authorization, credentials, or remote reachability cannot block that local implementation phase.

Publication remains a separate closeout phase. Only an explicit upstream-publication request, merge-to-dev request, or bare `push it` authorizes the existing guarded upstream publication and parent `origin/dev` update.

## Investigation Findings

1. Commit `c5a93c94` already removed the product/tooling push-before-build dependency. `tools/OpenCodeAvalonia.SidecarEnsure` reads `HEAD:upstream/opencode` and explicitly directs workers to make a local parent candidate; remote publication is not required for local build/test.
2. Current repo decisions and playbooks generally describe deferred publication, but the rule is distributed and is not stated as a repo-specific override at the top of `AGENTS.md` or in completion classification.
3. The loaded reusable workflow guidance still contains the generic rule `Do not point the parent repo at a local-only submodule commit`, and generic commit preflight language treats a local-only/unpublished gitlink as a commit blocker. Those generic rules are safe defaults for remote handoff but conflict with this repo's required local exact-gitlink validation candidate.
4. The owning repo decision still says agents may stop for missing credentials without limiting that condition to authorized publication, and its block-condition list can be read as applying during implementation. The preflight decision similarly asks for gitlink reachability without an explicit phase boundary.
5. Historical plans contain older publication-first instructions. `plans/README.md` identifies plans as historical evidence but does not specifically warn that publication-before-parent-candidate wording is superseded.

## Root Mechanism

The implementation and publication phases are being collapsed into one safety gate. Once the worker creates the upstream commit, generic unpublished-gitlink wording is interpreted as prohibiting the local parent candidate. That prevents SidecarEnsure from seeing the intended gitlink in parent `HEAD`, so the worker stops before parent implementation and validation even though no remote operation is needed.

The repair is documentation-only and preserves the remote safety invariant:

- **Local implementation/handoff:** local upstream commit and local parent commits with a local-only gitlink are required and valid in the retained assigned worktree.
- **Remote closeout:** every outgoing gitlink must be published and verified before the parent tip is pushed to `origin/dev`.

## Scope

- Strengthen `AGENTS.md` with the repo-specific override and mandatory end-to-end local sequence.
- Clarify the owning upstream-workspace/publication and completion/preflight decisions.
- Align agent-facing quick-reference, dispatch, and helper playbooks.
- Add a targeted historical-plan warning and update current workflow truth.
- Do not change publication guards, helper scripts, SidecarEnsure, product code, test code, or external/global agent configuration.

## Review Posture

This is a bounded clarification of the already-landed deferred-publication policy. It does not weaken or change upstream remote selection, reachability, parent-push, force-push, outgoing-history, protected-root, or cleanup guards, so it does not introduce a new hard-risk publication mechanism. The user explicitly required this investigation and implementation to be performed without subagents. Direct source/history review plus final agreement scans are the review route for this change.

## Acceptance Criteria

- Current repo authority explicitly says generic unpublished-gitlink commit prohibitions do not apply to the retained local validation candidate in this repo.
- Workers are ordered to complete upstream source, parent integration, docs/tests, current-RID sidecar proof when required, final local validation, and local handoff commits before waiting for `push`.
- Lack of publication authorization, credentials, network access, or remote reachability is classified as not applicable during local implementation and cannot produce `Blocked`/`Incomplete` by itself.
- Publication reachability remains mandatory before parent remote integration and cleanup remains prohibited while local-only upstream work is unrecoverable.
- Historical publication-first plan wording is explicitly superseded for current work.
- Docs validation and targeted consistency scans pass; product tests are reported `not applicable` because product/build/runtime/script behavior is unchanged.

## Flat Done Ledger

- [x] Read repo authority, current decisions/playbooks, recent publication-workflow history, SidecarEnsure diagnostics, and generic workflow collision text.
- [x] Identify the implementation/publication phase collapse as the root mechanism.
- [x] Add the repo-specific local-candidate override and mandatory completion order to `AGENTS.md`.
- [x] Align upstream, completion-integrity, and preflight decisions.
- [x] Align agent-facing quick-reference, dispatch, helper, current-state, and plan-routing docs.
- [x] Run docs validation, conflict-marker scan, and targeted stale/contradiction scans.
- [x] Review final status/diff/staged scope and create local task-branch handoff commit `c8d62d9c4dfb8591605ede8595ec3be879329373`.

## Validation

- **passed:** `git diff --check`.
- **passed:** conflict-marker scan across `AGENTS.md`, root docs, `docs/`, `plans/`, and sample Markdown.
- **passed:** current-authority negative scan found none of the generic/local stop rules that prohibit a local-only parent candidate or make publication a prerequisite for local build/test. The only broad scan match was the new explicit supersession warning in `plans/README.md`; the current-authority-only rerun had no matches.
- **passed:** positive agreement scan found the local-completion rule in the top-level operating contract, workspace/publication decisions, completion-integrity and preflight decisions, docs/decision indexes, current-state truth, agent quick-reference/dispatch/head-down/helper playbooks, existing test-selection guidance, and historical-plan routing.
- **passed:** remote-gate scan confirmed that outgoing gitlink reachability remains required before the parent push/merge-to-dev and during cleanup.
- **not applicable:** product build/tests; this task changes documentation policy only and does not change product, build, runtime, helper-script, or test behavior.

## Handoff

- Policy implementation commit: `c8d62d9c4dfb8591605ede8595ec3be879329373` (`docs: require complete local upstream work`).
- Publication/merge status: not requested; the task branch remains local in its retained assigned worktree.

## Manual Blocker And Bypass Ledger

| Item | Status | Effect | Bypass | Resolution |
| --- | --- | --- | --- | --- |
| External/global generic agent and `worktree-flow` wording conflicts with this repo's local-candidate policy | Out of scope; repo mitigation implemented | Can bias workers toward the wrong generic stop condition | No external mutation; add an explicit repo-specific override in current repo authority | `AGENTS.md` and current repo decisions now define the OpenCodeAvalonia exception at every agent-facing phase boundary; any global cleanup remains separately owned |
| Independent subagent review | Not applicable to the bounded clarification; user also prohibited subagents | No independent lane evidence | None; direct comprehensive review and deterministic agreement scans only | The clarification preserves all existing remote publication guards and does not add a new hard-risk mechanism |
| Product build/tests | Not applicable | No product proof produced | None | Documentation-only workflow clarification; no product, build, runtime, script, or test behavior changes |
