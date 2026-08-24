# Upstream Fork Branch Cleanup Plan

Status: **Closed historical record** — superseded for active planning by `plans/2026-08-23-local-upstream-integration-authority-plan.md`

Supersession/evidence note: deletion/default-branch outcomes below are retained as user-reported historical facts from the earlier task. The user later reported deleting the two remaining historical refs, leaving `main` as the intended sole branch. This local-authority QA did not refresh or independently verify public-fork state, and no current local-authority requirement depends on that remote state. This closed plan authorizes no further remote deletion or cleanup action.

## Decisions for Review

- **Outstanding decisions:** none.
- **Historical recommendation, now consumed:** deletion of `ai/oca-v1.15.10-sidecar` was limited to reviewed tip `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`, and deletion of `ai/staged-context-seam` was limited to reviewed tip `e715efaa1b15fa76d57480648ae42700785da842`. The user reports both deletions are complete; this QA did not freshly verify that remote state.
- **User-reported retained source of truth:** `main` at `66744099780f2a379219f23a4eb972e73a91a00f` contains the strengthened implementations and was left as the intended sole branch and parent-gitlink source. This QA did not freshly verify the remote default or branch inventory.
- **Safety source of truth:** exact branch names and expected tip SHAs, not author identity or a dynamic “everything except three” predicate at deletion time.

## Blockers

- **None for this closed historical record.** No current remote action is authorized here. Any future remote-maintenance task requires fresh authority and live evidence rather than relying on this plan.

## Human Decisions

- The user explicitly accepts discarding all branch histories that do not preserve unique work from the audited identity cluster, including third-party-only work, fork workflow branches, and the current fork `dev` default branch.
- The user executed the remote cleanup outside this design task, renamed the selected branch to `main`, made it the GitHub default, and later reported deleting both remaining historical refs so that `main` was the intended sole branch.
- Any remaining local cleanup will run in WSL, not PowerShell or Windows Command Prompt.
- The user's C-drive checkout is a backup and is excluded from cleanup.

## Historical Outcome And Constraints

The original task produced one pasteable, fail-closed WSL Bash runbook for the operator to:

1. operate only on `Simoyd/opencode` from the authorized WSL checkout;
2. retain exactly the three observed remote branches;
3. remove obsolete local branches and prune remote-tracking refs only in the WSL checkout;
4. leave the C-drive backup untouched;
5. verify the parent-selected gitlink commit `66744099780f2a379219f23a4eb972e73a91a00f` remains reachable through `main`.

Constraints:

- No force push, mirror push, tag mutation, release mutation, history rewrite, or official `anomalyco/opencode` mutation.
- No dynamic deletion of a branch that appeared or moved after the manifest freeze.
- No WSL-to-Windows interoperability.
- No implementation or remote mutation during design.
- The three names retained by the original runbook were `main`, `ai/oca-v1.15.10-sidecar`, and `ai/staged-context-seam`; the user later reported deleting the latter two.

## Scope

### Historically Included

- Live fork head inventory and exact-SHA manifest.
- Default-branch transition from `dev` to `avalonia/opencode-1-18-20`.
- Remote deletion commands for exactly 408 named refs.
- WSL local-branch cleanup and `origin/*` pruning after successful remote proof.
- Before/after count, name, SHA, and selected-gitlink verification.
- Failure behavior that stops before deletion when the live map differs.

### Historically Excluded

- C-drive backup inspection or mutation.
- Tag deletion; all 993 audited tags matched official tags and the user requested branch cleanup.
- Product, test, documentation, sidecar, or parent-history changes.
- Preserving third-party-only branch histories beyond the three user-selected survivors.
- Deleting the retained branches after later integration.

## Applicable Authority

- `AGENTS.md`: no agent remote mutation; operator-owned remote publication/recovery; WSL-native-only boundary; destructive work requires a dated plan and blocker/bypass ledger.
- `worktree-flow`: destructive ref operations require exact source/destination evidence and must not orphan required commits unintentionally.
- `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`: operator-only remote mutation boundary.
- `plans/README.md`: dated plans are execution records, not independent authority.
- Explicit user instruction in the original task: discard every branch except the three then-named survivors and provide WSL commands without executing them.

## Current Evidence

This section preserves the earlier task's local candidate and selected-gitlink identities. The user-reported final state is that both historical refs were later deleted and `main` remained; public-fork deletion/default/alignment state was not freshly verified in this QA packet.

- Parent candidate: `3b571bedefed7cca20a82eaa4b6d06c3454a42a5`.
- Submodule selected commit: `66744099780f2a379219f23a4eb972e73a91a00f`.

## Historical Mechanisms And Work Areas

1. **Remote proof:** require exactly three live heads with the exact expected tips and default `main`.
2. **Local cleanup:** branch deletion, remote-tracking pruning, and symbolic `origin/HEAD` alignment to `origin/main` are verified.
3. **Parent durability proof:** verify the parent gitlink equals and remains contained by retained `main`.

## Open Investigation Questions

- None.

## Two-Branch Retention Findings

### `ai/oca-v1.15.10-sidecar`

- Five commits are unique relative to current `main`: the official v1.15.10 release base plus four fork-owner commits implementing the then-current Avalonia sidecar seams, auth hardening, and stream diagnostics.
- The branch was not ancestry-merged, rebased, or cherry-picked into `main`; its supported seams were manually ported through v1.16.2, v1.18.11, and the selected v1.18.20 lineage.
- Current `main` retains and strengthens staged context, workspace routing, Basic-only auth, PTY/UI protection, event subscription, and matching tests.
- The old `/turns` and `/compacted_range` routes were intentionally replaced by the current compaction catalog, and the old stream-diagnostics machinery was intentionally removed.
- No current parent tip, gitlink, pin, artifact stamp, source/test caller, workflow, PR, release, or branch-name consumer depends on this branch.
- Deletion loses advertised recovery of four exact historical user-authored commits and may weaken recursive checkout of old parent revisions; it loses no current supported behavior or current recursive-fetch support.

### `ai/staged-context-seam`

- One user-authored commit is unique relative to current `main`: `e715efaa1b15fa76d57480648ae42700785da842`, adding the original staged-context route.
- The commit was exactly patch-replayed on a later release and then manually ported through v1.15.10, v1.16.2, v1.18.11, and retained v1.18.20 `main`.
- Current `main` materially strengthens the behavior with validation, claim/rollback ownership, lifecycle serialization, provider-start semantics, generated SDK support, and broader tests.
- No current parent tip, gitlink, pin, provenance stamp, source/test caller, workflow, PR, release, or branch-name consumer depends on this branch.
- Deletion loses advertised recovery of the exact historical commit and may weaken recursive checkout of old parent revisions; it loses no current behavior or current recursive-fetch support.

### Synthesis

Both branches are historical source-recovery anchors, not current implementation authorities. The user has explicitly rejected speculative preservation of historical-only lineages. Retaining `main` preserves the current semantic implementations and every current parent branch tip's gitlink.

## Strategy And Earliest Falsification Proof

Historical strategy assumption: an explicit frozen manifest plus exact pre/post verification prevented unintended ref deletion while satisfying the user's then-chosen three-branch end state.

Earliest representative proof: before any mutation, recompute the live sorted name/SHA map and require byte-for-byte equality with the embedded manifest and exact retained tips. Any mismatch falsifies the strategy's stale-state assumption and stops the runbook before changing the default branch or deleting refs.

## Done Ledger

- [x] User outcome and three retained branches captured.
- [x] WSL Bash execution environment captured.
- [x] Remote mutation classified as operator-owned; design remains non-mutating.
- [x] Failure, rollback limitation, and postcondition proof reconciled.
- [x] Final owner reconciliation completed.
- [x] `ai/oca-v1.15.10-sidecar` retention investigation synthesized into historical deletion advice at the exact reviewed tip.
- [x] `ai/staged-context-seam` retention investigation synthesized into historical deletion advice at the exact reviewed tip.
- [x] Two-branch final keep/delete advice reconciled without mutation.
- [x] Later user-reported deletion of both historical refs recorded without claiming fresh remote verification or authorizing another destructive action.

## Manual Blocker And Bypass Ledger

| Item | Status | Required handling | Bypass |
| --- | --- | --- | --- |
| Earlier fork deletion/default outcome | User-reported historical state; not refreshed by this QA | Reverify only if a later remote-publication or branch-cleanup task needs it | Not an acceptance gate for local authority |
| `ai/oca-v1.15.10-sidecar` historical live-tip gate | Consumed historical precondition; user reports the ref deleted | Require fresh authority and investigation if a future task encounters this ref | None |
| `ai/staged-context-seam` historical live-tip gate | Consumed historical precondition; user reports the ref deleted | Require fresh authority and investigation if a future task encounters this ref | None |
| C-drive backup | Explicitly excluded | Do not inspect, fetch, prune, or mutate it | None |

## Closed-Plan Terminal State

The user reports that both exact reviewed refs were deleted and `main` was left as the intended sole branch. That remote state was not freshly verified in this QA packet. This closed plan authorizes no further remote deletion, pruning, or verification action; any later remote-maintenance work requires a newly authorized task and fresh evidence.
