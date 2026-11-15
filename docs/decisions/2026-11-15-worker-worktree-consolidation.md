# Same-Prompt Worker Consolidation

Date: 2026-11-15
Status: Accepted user-directed policy; helper validated and reviewed, operational cleanup pending

## Decision And Authority

Parallel work is allowed when useful. Concurrent writers still require separate worktrees/branches and stable bounded assignments. The defect was leaving completed workers behind until the primary task reached `dev_local`, not the use of parallelism.

The user explicitly directs coordinators to merge and clean up their workers **within the prompt that performed the parallel work**, without waiting for the user to push/integrate the primary task. This is standing authority for the coordinator's own disposable, terminal worker allocations after successful containment and safety proof. It is not authority to reclaim arbitrary old worktrees, delete another owner's work, advance integration refs, publish, or remove the retained parent task. Sequential workers may inherit one workspace after terminal/quiescent transfer and preflight; thread identity alone does not require another allocation.

## Decisions For Review

- **W1 — used:** retain parallel implementation and require one consolidated task handoff. A coordinator records its worker paths/branches, terminal ownership, source/destination tips and actual integration; it preserves full Git history and verifies exact ordered parents for divergent merges. Integrate all required capabilities and phase-owned proof before removing workers. Do not interpret a source-stage handoff as final QA acceptance.
- **W2 — used:** `agent-cleanup-task-worktree.sh --into-task` changes only the parent containment destination to a named, clean, committed, registered retained `ai/*` worktree in the same repository and immediate allocation parent. Both exact physical paths must match helper allocation names, differ, and have no branch upstream. Run it from the retained task. It deletes only the named worker branch/worktree and worker provenance, using `branch -d` from the retained destination; it advances no parent/upstream ref.
- **W3 — used:** reuse the existing shared lock, complete artifact classification, fixed 900-second foreground readiness/delete/rescan worker, operation guards, submodule deinit, root-registration restoration and single guarded Git force-removal allowance. Unknown artifacts, uncontained upstream final/outgoing/HEAD/local-branch tips, changed identities, or missing proof block cleanup. Preserve the retained task's ignored outputs and verify its submodule remains registered/aligned. Freeze/recheck worker, retained, protected-root and permanent-authority identities around destructive transitions. Existing upstream durability requirements remain; do not publish or advance an authority merely to unlock cleanup.
- **W4 — used:** outgoing-history and local-upstream-branch enumeration must finish successfully before its output can establish containment. Empty or partial output with a nonzero producer exit is a failure, not proof that nothing remains.

The full retained task's eventual cleanup still requires separately authorized `dev_local` closeout. Worker consolidation does not run that closeout. Planning cleanup is part of allocating workers; preserve required component evidence in the retained task before discarding admitted generated worker output. If a genuine guard blocks cleanup, retain that worker and name the exact blocker rather than claiming a one-worktree finish or weakening the guard.

## Pre-Edit Review And Scope

Read-only pre-edit review `review-143f18f7563d` verified both responsiveness workers were already contained by retained `db3f5774e`, not protected `dev_local`, with exact two-parent merges and unchanged upstream `1102e0fbb1`. It identified the two unchecked containment producers and required preservation/freshness tests. Its proposed restriction on parallel allocation was **not adopted**: the user clarified that effective parallelism should remain available, with cleanup owned by the same prompt.

Current authority graph: `AGENTS.md`, `.github/copilot-instructions.md`, `docs/README.md`, current-state, repo-map, decisions index and plans index; worktree-authority/local-integration/no-out-of-repo/manual-blocker/proportional-routing decisions; dispatch, workflow-script, Codex, head-down, gap-check, docs-maintenance and Live Smoke playbooks; and the external `worktree-flow` precedence edge. Current task ownership/cleanup wording is reconciled; historical remote/Windows recipes remain labelled historical/operator-only, and unrelated product/release decisions and archived plans are not rewritten. Global agents/skills are unchanged.

## Validation And Operational State

- Earliest isolated fixture failed with the previous unsupported cleanup interface. After the helper repair and correction of the fixture's protected-root detached-submodule precondition, two genuinely merged workers were removed while primary/root/upstream tips and retained proof stayed unchanged.
- Focused deterministic workflow suite: **passed**, 27 cases/groups covering successful consolidation, default-route preservation, destination/path/ownership/dirty/unknown/operation/provenance rejection, uncontained upstream branches, complete-producer failures, post-artifact ref changes, fixed worker timeout and guarded removal failure.
- Logs remain under ignored `artifacts/worker-consolidation/` in the retained task. Product code/build/runtime/contracts are untouched; product application tests are **not applicable** to this workflow-only delta.
- Full deterministic workflow suite: **passed**, 136 cases/groups, including the existing cleanup-readiness suite and the new worker cases. Bash syntax and generated web/SQLite whole-collection safety fixtures also **passed**. The first full run caught a changed default cleanup output contract; the old default receipt was restored, its exact two-case observability group passed, and the full suite passed afterward. An extra direct SQLite-fixture invocation initially omitted its required arguments; the corrected isolated invocation passed. No guard deadline, retry or artifact admission was relaxed.
- Final read-only safety review `review-d519f6381abb` verified staged tree `2ee0d75675e1354761a05c09e28078e9e2c830e8` against `db3f5774e`, with no material finding in the bounded destructive/ownership/containment seam. The reviewer independently confirmed current worker containment/ordered merges, clean worktrees and upstream authority; worker quiescence remains coordinator-supplied evidence, and real artifact admission must run fresh in the helper. Only this review receipt was added after that candidate review.
- Real worker cleanup remains pending until the retained candidate is committed and the guards run. No real task was removed during fixture testing. Blockers: none currently. Human decisions: none.

This policy is committed with the retained task; it becomes the default for new tasks from `dev_local` when the user normally integrates that task. No protected-root policy file is edited in place to bypass that integration boundary.
