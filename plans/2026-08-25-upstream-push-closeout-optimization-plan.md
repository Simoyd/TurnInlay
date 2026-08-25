# Upstream Push And Cleanup Closeout Optimization Plan

**Status:** Counted-review repair QA validated and additive local repair commit-ready; closeout/cleanup not run or authorized
**Date:** 2026-08-25
**Outcome:** Make an authorized upstream-code local push detect cleanup blockers before refs move, report unknown generated outputs compactly, validate cleanup changes through a focused-first test route, finish without a second docs-only worktree, and retain bounded fail-closed execution.

## Decisions for Review

- None.

## Accepted Decisions

- **Artifact/operation readiness before mutation:** add a supported non-deleting gate before any local ref refresh, protected-root recovery/alignment, upstream advancement, parent `dev_local` advancement, or provenance completion. It reuses cleanup inventory and safety semantics, requires zero unknowns, and rejects every currently knowable artifact/operation blocker; post-closeout containment remains cleanup-owned because it cannot be proven before refs advance.
- **Bounded grouped diagnostics:** unknown artifacts remain blockers, but output uses deterministic diagnostic groups with at most 32 groups and three example paths per group, plus total/omitted counts, instead of printing every leaf path. Grouping has no deletion-authority effect.
- **Focused-first proof:** validate cleanup-classifier changes through one narrow cleanup-focused route before one full deterministic workflow-suite run.
- **Operational receipt ownership:** the final response and verified Git/worktree state are the operational cleanup receipt. The task plan freezes at closeout readiness and must not force a second docs-only worktree after successful cleanup.
- **Explicit closeout bounds:** cleanup preflight has a 10-minute bound. The potentially long artifact classification/prevalidation/deletion/rescan phase has a 15-minute bound and must finish before submodule deinitialization or worktree removal begins. At or above either bound, fail closed, retain the worktree/branch/provenance, report the timed-out phase, and do not auto-retry. Existing post-artifact Git removal guards remain unchanged rather than killing Git mid-removal.
- **No cleanup-owner centralization:** retain directly auditable literal owner rules; do not introduce a generic declarative owner table in this scope.

## Blockers

- None.

## Review Status

- Repository-required independent hard-risk review completed against the discovery draft.
- Review disposition: two corrections admitted—replace full-clean admission with tracked-clean plus exact identity/operation/artifact readiness before the first local fetch, and make inventory production plus known-owner/Live-Smoke prevalidation fail closed. Diagnostic grouping is changed to a lexical display projection rather than a second ignore-ancestry query. Required proof deltas are incorporated below.
- Implementation source review then found two concrete fail-open producer classes: unchecked tracked-status/conflict substitutions and unchecked Live Smoke/known-owner `ls-files`/filesystem-search producers. A fresh implementation owner repaired the consolidated packet by explicitly distinguishing error, match, and no-match results. Final cumulative production-source review returned `review-complete-clean`; reviewer/session identifiers were not supplied to QA, so this ledger records the transferred outcome without inventing provenance.
- QA inherited no implementation commit or merge: the three production scripts were modified and this plan was untracked at baseline `bcf05781ead973b7ac8b2d685f3217a227f65216`. QA semantically reconciled the previously unchanged test harness and current docs in the same authorized task worktree.
- The resulting canonical QA-complete claim was committed as `9c6fae72745ca332d99371cc68243588629d826f`, then directly disproved by one complete fresh whole-candidate review. That review admitted two same-mechanism fail-open producer findings: unchecked NUL status production during post-fast-forward protected-root recovery and unchecked nested-Git filesystem-search production before recursive partial-allocation deletion. This receipt/review pair is the one counted canonical-QA-claim failure in strategy generation 1; the current sequential repair remains QA logical attempt 2 and does not independently increment the counter.
- PATCH remains selected: both corrections add producer-status checking inside the existing safety owners without changing control ownership, sequencing, fixed limits, deletion authority, fallback behavior, or architecture. The supplied Reduction Check disposition remains `not-triggered`; subtraction would remove required fail-closed checks, while reimplementation would duplicate workflow owners.

## Human Decisions

- None. The user accepted the recommended scope above; implementation must not broaden it into generic cleanup-owner architecture or Internet publication.

## Constraints And Authority

- `AGENTS.md` and `docs/playbooks/agent-workflow-scripts.md` own the repository-specific WSL/local-`dev_local` closeout and cleanup contract.
- `worktree-flow` owns generic protected-root, integration-history, cleanup-containment, and completion principles.
- Planning workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-push-closeout-plan` on `ai/push-closeout-plan`, allocated from local `dev_local` `bcf05781ead973b7ac8b2d685f3217a227f65216`.
- Design was limited to this artifact. The transferred implementation/QA unit now owns the three workflow scripts, deterministic shell harness, current workflow authorities, routing/current-truth docs, and this ledger in the same task worktree. Integration refs, protected root, permanent authority, task cleanup state, product/runtime/UI/upstream source, and Internet remotes remain untouched by this task.
- Preserve upstream-first then parent-local integration, exact outgoing-gitlink containment, protected-root alignment, no Internet mutation, unknown-content rejection, tracked/nested-Git/symlink/path safeguards, and the single guarded-force removal policy.
- Every new timeout is an explicit accepted operational decision, not an adaptive retry or fallback.
- Do not add LLM-evaluated workflow tests or subjective Markdown wording tests.

## Initial Scope

1. Add a supported non-deleting artifact/operation readiness route for the actual task cleanup inventory before closeout refreshes or mutates local refs, recovers/aligns the protected root, advances permanent upstream or parent refs, or completes provenance.
2. Reuse one cleanup classification source of truth between preflight and destructive cleanup without introducing a second algorithm.
3. Replace unbounded leaf-path blocker output with bounded grouped owner/class diagnostics that remain sufficient for exact remediation.
4. Add a focused cleanup-classifier test entry point and preserve one final full deterministic workflow-suite run.
5. Define plan/receipt semantics so successful cleanup does not require allocating, committing, closing, and deleting a second docs-only task worktree.
6. Apply an explicit 10-minute preflight bound and a 15-minute artifact classification/prevalidation/deletion/rescan bound with fail-closed timeout reporting and no automatic retry.
7. Update required workflow tests, playbook/policy wording, active execution ledger, and validation evidence during implementation.

## Exclusions

- Internet publication, remote branch/tag/release/API mutation, or changing bare `push` into a network push.
- Rebase, squash, cherry-pick, replacement history, manual artifact deletion, cleanup bypass, or alternate cleanup algorithm.
- Generic cleanup-owner registry/table, auto-discovery that authorizes deletion, owner heuristics, glob broadening, or owner-policy generation from `.gitignore` alone.
- Changes to product/runtime/control behavior, upstream OpenCode source, sidecar identity, packaging, release, Windows interop, or multi-RID scope.
- Polling, hidden retries, timeout widening after failure, or cleanup continuation after a failed preflight.

## Provisional Assumptions

- The existing cleanup collection/classification and known-owner safety paths can be composed into one non-deleting readiness worker without duplicating semantics.
- Grouped diagnostics can be derived from captured repository scope, status class, and relative path without reading file contents, querying ignore ancestry again, or exposing sensitive values.
- The existing workflow test harness can admit a cleanup-focused selector rather than creating another test project or runner.
- Final-response operational receipt semantics can be made explicit without weakening the requirement that implementation/QA docs be current before closeout begins.

## Baseline Mechanism Facts (Superseded By This Candidate Where Noted)

- `agent-closeout-dev-local.sh` validates task/root/provenance/upstream state, refreshes filesystem-local authority evidence, then may recover root alignment, advance permanent upstream `dev_local`, and fast-forward parent `dev_local`. It does not inspect ignored/untracked cleanup inventory before those mutations.
- `agent-cleanup-task-worktree.sh` first requires parent containment and protected-root/upstream readiness. Only then does it delete dedicated Live Smoke evidence, call `oca_assert_cleanup_artifacts_safe`, remove known generated owners, rescan, deinitialize the task submodule, restore root readiness, remove the worktree, and delete branch/provenance.
- `oca_assert_cleanup_artifacts_safe` is already the sole classifier for parent plus initialized upstream status. It collects every `??`/`!!` leaf, collapses known leaves to generated owners, and stores every unknown leaf, but emits the complete raw unknown array on failure.
- Normal closeout currently applies full-clean checks to the task parent and initialized upstream before the first local fetch, while cleanup uses tracked-clean checks and then classifies `??`/`!!` entries. That mismatch prevents classifier-admissible untracked owners and grouped unknown diagnostics from reaching an automatic gate.
- Current inventory production consumes `git status` through process substitution without checking the producer exit status; partial output followed by failure can therefore appear complete. Known-owner symlink/path/tracked/nested-Git checks and Live Smoke shape checks also occur only on the destructive cleanup path.
- The expensive prior inventory contained roughly 300,000 ignored leaves but collapsed to 115 generated owners. A generic 120-second caller timeout expired; later 10/15-minute caller bounds completed the classification/cleanup route.
- The deterministic shell harness runs 66 cases/groups in its full route. Existing focused selectors cover early lifecycle, final-review repair, parent retry, and cleanup observability, but none selects artifact classification/preflight parity directly.
- Current authority already says one thread keeps one worktree and explicitly forbids creating another worktree because documentation needs updating. The extra receipt worktree was process drift, not a missing product requirement.
- Current timeout precedent is `timeout --signal=TERM --kill-after=15s` in the test-only watchdog. Cleanup must use agent-workflow-specific status names and must not reuse test-only wording or kill a Git removal operation mid-transition.

## Selected Implementation Shape

### M1 — Shared non-deleting artifact/operation readiness

- Name the pre-closeout contract **artifact/operation readiness**, not complete cleanup readiness: post-closeout parent/upstream containment remains independently cleanup-owned. Keep cleanup inventory, owner classification, operation-state checks, and owner safety policy as the single source of truth.
- Replace task-parent and initialized-upstream full-clean admission on the normal closeout route with exact gitlink identity, tracked cleanliness, and absence of merge/rebase/cherry-pick/other disallowed operation state. Keep protected-root full-clean requirements unchanged. This permits classifier-admissible known `??` owners to reach the shared gate while ordinary tracked changes still block.
- Add one shared non-deleting readiness worker in `agent-workflow-local.sh` that: resets state; obtains complete checked `git status --porcelain=v1 -z --untracked-files=all --ignored` inventories for parent and initialized upstream; rejects any producer failure even after partial output; classifies every `??`/`!!` entry; rejects unknowns; checks Live Smoke shape without deleting it; and runs the existing tracked-content, symlink/path, and nested-Git prevalidation for every known owner. It emits bounded counts/diagnostics and changes no refs, files, provenance, registration, or worktree state.
- Add an intentional `--cleanup-preflight` mode to `agent-closeout-dev-local.sh` for early operator/agent diagnosis from the assigned task worktree.
- Standalone preflight acquires the same local workflow lock and uses the same prerequisite envelope and worker, then exits without refreshing refs, recovering/aligning the protected root, pushing, fast-forwarding, updating provenance, or deleting artifacts.
- The normal `--validation-evidence` closeout path automatically reruns the same bounded worker under the existing local workflow lock after tracked-clean/identity/operation checks and immediately before the first task-submodule filesystem-local fetch. A prior standalone pass is advisory; only the in-closeout pass admits mutation. No later full-clean guard may reject classifier-admissible known `??` owners before mutation.
- `--prepare-divergence` does not run cleanup preflight because it does not advance either authority and its later merge/validation may create a different final artifact inventory.
- Cleanup independently reruns the same non-deleting readiness after containment and before deleting Live Smoke or any known owner, then performs deletion and final rescan inside the bounded artifact worker.

### M2 — Bounded diagnostic projection without policy authority

- Preserve complete in-memory unknown enumeration and fail-closed classification.
- Retain repository scope (`parent` or `upstream`), captured status class (`??` or `!!`), and relative path for each unknown. Derive deterministic display groups after classification from repository scope + status class + lexical parent directory; a root-level file uses its exact filename as the final group component. Do not query Git ignore ancestry again. Grouping is display-only and never authorizes deletion.
- Emit one machine-readable blocker summary with total owners, unknown leaves, groups, displayed groups, and omitted groups. Emit at most 32 sorted groups and at most three sorted relative-path examples per displayed group; include per-group leaf and omitted-example counts.
- Do not read file contents, print absolute paths, add verbose/unbounded output, write a manifest, or infer a cleanup owner from diagnostic grouping.

### M3 — Safe phase bounds

- Add an agent-workflow-specific bounded-phase primitive in `agent-workflow-local.sh` that requires GNU `timeout`, emits started/passed/failed/timed-out status with the fixed phase/deadline, uses TERM then 15-second KILL escalation, and has no caller/environment timeout override.
- Run the automatic/standalone cleanup preflight in a child process under the fixed 600-second bound.
- Move readiness rerun, Live Smoke safety/deletion, known-artifact classification/prevalidation/deletion, and final checked rescan into one foreground internal artifact-phase entry point and run it under the fixed 900-second bound. Keep all arrays/counts and their consumers inside that child; the parent consumes only bounded output and exit status. Only after the child exits successfully may the parent cleanup process deinitialize the submodule or remove worktree/branch/provenance state.
- A preflight timeout performs no deletion or authority mutation. An artifact-phase timeout may leave only a partially reduced set of already admitted generated outputs, while task worktree, submodule registration, branch, provenance, and protected-root state remain intact; rerun is never automatic.
- Preserve existing normal-removal then single guarded-force behavior outside the artifact-phase watchdog.

### M4 — Focused-first proof and one full route

- Add `--cleanup-classification-focused-only` to `AgentLocalWorkflow.Tests.sh` and route it to cleanup operation/artifact safety, owner collapse/parity, new preflight admission, grouped diagnostics, and timeout fixtures without running unrelated lifecycle suites.
- First falsifier: a clean committed upstream-changing task with one classifier-admissible known owner and unknown entries in both parent and initialized upstream. Standalone and automatic closeout preflight must return nonzero with the same normalized bounded summary; permanent upstream, parent `dev_local`, task remote-tracking ref/FETCH_HEAD, protected-root parent/submodule HEAD, task files, branch, and all provenance fields remain byte/ref-identical.
- Add deterministic fake-`timeout` fixtures to prove exact 600/900-second invocation, missing-timeout blocking, status classification, no override, no auto-retry, and retained task/root state without waiting for wall-clock deadlines. Source-level assertions must also prove one foreground child, no detached/background route, and parent waiting before lock release or any later lifecycle step.
- Run syntax and ShellCheck, the new focused selector until it passes, then the full 66-plus deterministic workflow route exactly once on the final candidate. Do not query an LLM or test subjective Markdown phrasing.

### M5 — One-worktree receipt semantics

- Before closeout, implementation/QA must leave source, tests, current workflow docs, and the dated execution ledger complete and committed in the assigned worktree. The ledger may say the candidate is validated/closeout-ready; it must not preclaim ref movement or cleanup success.
- After successful closeout/cleanup, exact refs, root/submodule readiness, branch/worktree/provenance absence, validation evidence, and any failed-then-remediated phase are reported in the final response and final one-sentence state line. Do not allocate a second task worktree solely to rewrite the dated plan after its owning worktree is removed.
- This changes operational receipt ownership only. It does not allow stale product/workflow documentation, uncommitted implementation, unresolved ledger blockers, skipped validation, or cleanup success claims before proof.

## Directly Affected Authority And Implementation Surfaces

- Source: `scripts/agent-workflow-local.sh`, `scripts/agent-closeout-dev-local.sh`, `scripts/agent-cleanup-task-worktree.sh`.
- Deterministic proof: `tests/AgentLocalWorkflow.Tests.sh`; `.github/workflows/ci.yml` remains on the full harness unless source evidence requires command routing changes.
- Current workflow authority to update: concise route/safety facts in `AGENTS.md`, the durable local-closeout/cleanup contract in `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`, and exact command/phase behavior in `docs/playbooks/agent-workflow-scripts.md`.
- Current authority to inspect for agreement, editing only if implementation exposes stale wording: `docs/playbooks/agent-dispatch-prompt-standard.md`, `docs/decisions/2026-04-23-worktree-branch-authority.md`, `docs/playbooks/codex-workflow.md`, and `docs/playbooks/docs-maintenance.md`. Their existing one-worktree/final-response rules are already compatible with M5.
- Routing/current truth to update: `docs/architecture/current-state.md`, `plans/README.md`, and this same dated implementation/QA ledger.
- Historical plans and operator-only Internet publication procedures remain historical/operator-only and are not rewritten globally.

## Executable Proof Matrix

| Mechanism | Earliest/focused proof | Acceptance predicate |
| --- | --- | --- |
| Shared preflight parity | Upstream-changing task with a known owner plus parent and upstream unknowns through standalone and automatic modes | Same worker and normalized summary block both; no file/ref/root/provenance mutation |
| Complete inventory production | Fake Git emits partial NUL status output and exits nonzero for parent, then upstream variants | Readiness blocks as producer failure; partial inventory never admits mutation |
| Zero-unknown admission | Known-owner-only fixture including an unignored `??` recognized owner | Tracked-clean + classifier semantics admit the owner; closeout proceeds through the existing ancestry route |
| Known blocker admission guard | Owner/ancestor symlink, nested Git, tracked file inside owner, and Live Smoke symlink fixtures | Every currently knowable safety blocker rejects before the first local fetch/ref/root/provenance mutation |
| Grouped diagnostics | More than 32 groups and more than three leaves in one group | Deterministic cap, total/omitted counts, no absolute/content output, nonzero result |
| Grouping non-authority | Unknown path whose diagnostic group resembles a known owner | Remains unknown and blocks; no owner/deletion state added |
| Pre-mutation snapshot | Automatic failure snapshots permanent upstream/parent refs, task remote-tracking ref/FETCH_HEAD, protected-root parent/submodule HEAD, task branch/files, and provenance | Every snapshot is identical before/after failure |
| Contained/recovery sibling | Already-contained/root-misaligned fixture with unknown inventory | Gate blocks before root realignment or provenance completion |
| Divergence preparation exclusion | Unknown inventory with `--prepare-divergence` | Automatic gate is not invoked; no authority advances; only intended task merge/pending state may change |
| Preflight bound | Fake timeout/missing-timeout fixtures plus foreground source assertion | Exact 600 seconds, one foreground invocation, fail-closed status, no refs/files changed, no override/retry |
| Artifact-phase bound | Fake timeout around the internal artifact phase plus foreground source assertion | Exact 900 seconds; parent waits; no deinit/removal/branch/provenance mutation; no background survivor or auto-retry |
| Destructive parity | Existing known/unknown/symlink/tracked/nested-Git fixtures | Existing safeguards and owner deletion behavior remain unchanged |
| Receipt semantics | Direct policy review plus helper/worktree lifecycle tests | No helper creates a receipt worktree; final response owns post-cleanup operational receipt |
| Focused route | `bash tests/AgentLocalWorkflow.Tests.sh --cleanup-classification-focused-only` | Reached cleanup mechanisms pass before broad route |
| Full route | `bash tests/AgentLocalWorkflow.Tests.sh` | All existing and new groups pass once on final candidate |

## Implementation And QA Sequence

1. **Implementation—shared readiness kernel:** repair checked inventory production; retain scope/status/path metadata; compose operation-state, unknown, Live Smoke, and known-owner non-deleting safety checks; add lexical bounded diagnostics. Add the narrow selector and the first-falsifier fixtures with no closeout mutation yet.
2. **Implementation—closeout admission:** change only task/upstream admission from full-clean to tracked-clean plus exact identity/operation checks; wire standalone and automatic 600-second readiness under the shared lock immediately before the first local fetch; preserve root full-clean and the `--prepare-divergence` exclusion. Run the earliest falsifier before proceeding. If any ref/root/provenance/file snapshot changes, repair this mechanism before timeout, cleanup, docs, or broad-edge expansion.
3. **Implementation—bounded destructive phase:** split Live Smoke assertion from deletion; rerun readiness, delete admitted owners, and checked-rescan in one foreground 900-second worker; leave deinit/removal/branch/provenance lifecycle outside and strictly after successful worker exit. Preserve normal-removal then one guarded-force behavior.
4. **Implementation—candidate construction:** complete all focused fixtures, syntax/static checks, current workflow docs, current-truth/routing docs, and this execution ledger in the same assigned worktree; inspect the finite current-authority graph for agreement; create the normal local candidate commit without closeout.
5. **QA—semantic reconciliation and canonical proof:** inherit the exact candidate tree/history; reconcile tests/docs against source behavior; run the focused selector until passing, then `bash -n scripts/agent-workflow-local.sh scripts/agent-closeout-dev-local.sh scripts/agent-cleanup-task-worktree.sh tests/AgentLocalWorkflow.Tests.sh`, `shellcheck -x` over those same files, and `bash tests/AgentLocalWorkflow.Tests.sh` exactly once on the final QA candidate. Run `git diff --check`, changed-Markdown conflict-marker scans, and targeted closeout/cleanup/receipt stale-route scans; add only necessary fixes/commits.
6. **Later explicit closeout—not part of implementation authority:** after user authorization, use the guarded local route. The in-closeout 600-second gate is the mutation admission proof; cleanup uses the 900-second artifact worker. Report final refs, validation evidence, retained/remediated timeout state, and worktree/branch/provenance disposition in the final response rather than creating a second receipt worktree.

## Reduction Check

- **Patch current shape — selected:** compose the existing inventory, literal owner collapse, operation-state checks, and known-owner safety into one checked non-deleting worker, then call it at the two lifecycle points that need it. This retains one semantic source of truth and makes a direct testable prediction: a currently knowable blocker stops closeout before the first local fetch and stops cleanup before deletion.
- **Subtract optional machinery:** remove the shallowest-ignore-ancestor query, manifests, adaptive bounds, retries, and owner centralization. Subtracting the pre-mutation gate itself fails the requested outcome because closeout can still move refs before artifact blockers are known.
- **Reimplement the mechanism:** rejected. A new classifier, owner registry, or second cleanup algorithm duplicates destructive authority and adds parity burden without solving a contract the current literal rules cannot express.
- **Disposition:** this is a direct repair of the current mechanism, not a lifecycle/ownership pivot. Helper names and internal data representation remain implementation-revisable; admission predicates, sequencing, fixed bounds, and proof snapshots are locked by this plan.

## Known Mechanism And Work Areas

- `scripts/agent-closeout-dev-local.sh`: closeout sequencing and pre-mutation admission point.
- `scripts/agent-cleanup-task-worktree.sh`: destructive phase sequencing, progress, and worktree removal.
- `scripts/agent-workflow-local.sh`: artifact collection, owner collapse, unknown handling, and deletion safety.
- `tests/AgentLocalWorkflow.Tests.sh`: focused selectors, cleanup fixtures, containment, artifact, symlink, and removal proof.
- `docs/playbooks/agent-workflow-scripts.md`, current workflow decisions, and `AGENTS.md`: user-visible closeout/receipt/timeout contract.
- Dated execution plan and final response: durable implementation evidence versus operational completion receipt.

## Open Investigation Questions

- None. Current authority already forbids a second worktree for documentation updates; lexical grouping avoids a second Git ignore query; and one foreground child with parent wait plus retained post-artifact lifecycle state is the selected timeout boundary. Implementation remains free to choose helper decomposition that preserves these predicates.

## Current Decisions And Blockers

- The stable safety baseline is the current guarded local closeout and cleanup route at parent `bcf05781e…` and permanent upstream `ad194a862…`.
- The strategy hypothesis is one shared artifact/operation readiness mechanism invoked non-destructively before closeout mutation and rerun inside the destructive artifact phase after containment; failure predicts no local fetch/ref/root/provenance mutation before closeout and no post-artifact lifecycle mutation on timeout.
- Earliest representative falsifier is an upstream-changing fixture with a classifier-admissible known owner and parent/upstream unknowns: standalone and automatic modes must report the same normalized grouped unknowns, return nonzero, leave every enumerated ref/file/provenance snapshot unchanged, and prevent closeout.
- Blockers: none.

## Owner Reconciliation

- The requested outcome is closed across pre-mutation detection, compact diagnostics, focused-first validation, one-worktree receipt ownership, and bounded fail-closed execution.
- Producer-to-consumer coverage includes parent/upstream inventory producers, standalone and automatic closeout admission, contained/root-recovery and divergence-preparation siblings, Live Smoke and every existing known-owner safety class, artifact timeout retention, post-containment destructive parity, and final receipt/cleanup outcomes.
- No speculative compatibility, alternate classifier, centralized owner architecture, adaptive timeout, retry, Internet publication, product change, or post-cleanup docs workspace entered current scope.
- For QA logical attempt 2, the complete remaining terminal subtraction set contained exactly the recovery NUL `mapfile < <(git status ...)` expression and the partial-allocation nested-Git `find | grep` expression. The first QA product mutation removed both expressions before replacement handling or tests. The earlier subtraction set remains absent: task/upstream full-clean admission, unchecked cleanup inventory, display-only raw/unbounded unknown state, monolithic Live Smoke assertion/deletion, the old inline cleanup block, and every reached fail-open tracked/full/conflict/`ls-files`/filesystem-search expression have no retained wrapper, comment copy, stale caller, or dependency. Protected-root full-clean and guarded-force full-clean semantics remain required and unchanged.
- QA added deterministic fixtures for standalone/automatic parity and mutation snapshots, checked parent/upstream partial-output producer failures, tracked/conflict and every named Live Smoke/known-owner producer failure, known-only `??` admission, known blockers, bounded grouping/non-authority, contained root recovery, divergence exclusion, fixed-timeout classification/quiescence, destructive parity, and guarded-force behavior.
- Initial focused proof passed 37 cases/groups after four harness-only corrections (narrowing a branch-name substring assertion, matching absolute fake-`find` paths, removing owner-order coupling, and enabling fail-fast in a direct child-shell fixture). The first broad route then exposed one stale full-clean wording assertion; after repair it passed 93 cases/groups.
- The subsequent terminal-subtraction/gap scan found a directly retained production sibling despite the transferred clean-review verdict: `oca_assert_clean`, protected-root status admission, and post-fast-forward staged/conflict checks still had unchecked producer substitutions. QA changed only producer status handling while preserving protected-root/guarded-force full-clean semantics, added protected-root full-status/conflict failures before fetch, and reran focused/static/full proof. Final focused proof passed 39 cases/groups; final parser and ShellCheck passed; final full route passed 95 cases/groups.
- QA logical attempt 2 replaced the two newly removed expressions with checked handling: post-fast-forward recovery now consumes the complete NUL status stream and rejects partial output followed by nonzero before alignment; partial-allocation rollback now distinguishes filesystem-search error, nested-Git match, and valid no-match before recursive deletion. Exact fixtures preserve protected-root alignment, permanent authority, parent/task refs and files, nested identity/evidence, registration, branch, and provenance on those failures.
- The rebuilt closure inventory found no further admitted sibling: full/tracked/recovery status, conflict, cleanup-inventory, Live Smoke/known-owner `ls-files`, Live Smoke symlink/nested-Git search, known-owner nested-Git search, and partial-allocation nested-Git search producers are checked before their covered movement/deletion consumer. The unrelated package script status probe does not authorize fetch/ref/root/provenance movement or recursive/exact-path deletion and is outside this mechanism. Focused proof passed 42 cases/groups after three harness/setup-only corrections; Bash parser and ShellCheck then passed. No production repair failed and no Reduction Check trigger occurred.
- The final complete deterministic workflow route passed 98 cases/groups on the repaired source/test/ledger candidate. M5 remains intentionally frozen before closeout: Git and the final response own the exact additive commit/tree identity; no second receipt worktree is created.

## QA Validation Outcomes

| Proof | Status | Final evidence |
| --- | --- | --- |
| Earliest/focused route | passed | `bash tests/AgentLocalWorkflow.Tests.sh --cleanup-classification-focused-only` — 42 cases/groups after F1/F2 repair |
| Bash parser | passed | `bash -n scripts/agent-workflow-local.sh scripts/agent-closeout-dev-local.sh scripts/agent-cleanup-task-worktree.sh tests/AgentLocalWorkflow.Tests.sh` |
| ShellCheck | passed | `shellcheck -x` over the same four files |
| Full deterministic workflow route | passed | `bash tests/AgentLocalWorkflow.Tests.sh` — 98 cases/groups after the three added F1/F2 fixtures |
| Diff/Markdown/current-authority checks | passed | `git diff --check`, changed-Markdown conflict scan, targeted stale-route/terminal-subtraction/timeout/receipt/agreement scans, secret-signature scan, and complete source/test/docs/plan diff review |
| Product build/tests | not applicable | No product/runtime/build/package/sidecar/control/sample/UI surface changed |
| Sidecar, app, UI/manual, Windows proof | not applicable | The task changes local workflow scripts, shell fixtures, and workflow documentation only; no Windows interop or app launch was run |
| Local closeout, protected-root alignment, authority advancement, cleanup | not run | Explicitly not authorized in this assignment; final response and ledger must not claim those later operations |

## Next Primary-Agent Action

- **QA completion owner** — complete final diff/docs/secret/unrelated review, then create and verify one additive local repair commit. Local closeout and cleanup are not authorized and must remain not run.

## Actual Changed Surfaces

- Production workflow: `scripts/agent-workflow-local.sh`, `scripts/agent-closeout-dev-local.sh`, `scripts/agent-cleanup-task-worktree.sh`.
- Deterministic proof: `tests/AgentLocalWorkflow.Tests.sh`.
- Counted-review repair delta relative to inherited candidate `9c6fae727...`: `scripts/agent-workflow-local.sh`, `tests/AgentLocalWorkflow.Tests.sh`, and this ledger only. Existing current authority docs remain semantically accurate and intentionally unchanged by the producer-status repair.
- Current authority and exact procedure: `AGENTS.md`, `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`, `docs/playbooks/agent-workflow-scripts.md`.
- Current truth/routing/ledger: `docs/architecture/current-state.md`, `plans/README.md`, this plan.
- Inspected and intentionally unchanged as already compatible: `docs/playbooks/agent-dispatch-prompt-standard.md`, `docs/decisions/2026-04-23-worktree-branch-authority.md`, `docs/playbooks/codex-workflow.md`, `docs/playbooks/docs-maintenance.md`, and the finite current-authority roots/edges. Their `origin/dev` matches are explicitly superseded or operator-only history rather than active ordinary routes.

## Flat Done Ledger

- [x] Allocate the protected-root-safe planning worktree.
- [x] Create the bootstrap plan with accepted scope, constraints, exclusions, decisions, assumptions, and first falsifier.
- [x] Map current producer-to-consumer mechanisms and same-mechanism siblings.
- [x] Select the minimal implementation shape and explicit proof matrix.
- [x] Complete the repository-required independent hard-risk review and admit M1/proof corrections (initial review identifier unavailable in retained context; source correction evidence re-established read-only in session `review-ab7aa12ba327`).
- [x] Reconcile docs, receipt semantics, timeout behavior, blockers, and implementation handoff.
- [x] Implement the shared checked artifact/operation readiness kernel and bounded diagnostic projection.
- [x] Wire standalone/automatic fixed 600-second preflight under lock before the first local fetch while excluding `--prepare-divergence`.
- [x] Wire the fixed 900-second foreground post-containment readiness/delete/rescan worker before deinit/removal.
- [x] Complete transferred production-source review repairs for tracked/conflict, Live Smoke, and known-owner producer failures.
- [x] Verify the remaining terminal subtraction set is empty before the first QA product mutation.
- [x] Reconcile `tests/AgentLocalWorkflow.Tests.sh` and add `--cleanup-classification-focused-only` with required A–E fixtures.
- [x] Pass the initial `bash tests/AgentLocalWorkflow.Tests.sh --cleanup-classification-focused-only` route (37 cases/groups), then the final repaired route (39 cases/groups).
- [x] Pass Bash parser validation over the three scripts and shell harness.
- [x] Pass `shellcheck -x` over the same four files.
- [x] Update `AGENTS.md`, the durable workflow decision, exact helper playbook, current-state dashboard, plan routing, and this ledger.
- [x] Inspect the finite current-authority graph; retain explicitly superseded/operator-only `origin/dev` history and confirm current ordinary routes agree.
- [x] Repair the reached full-clean producer-status sibling without changing full-clean admission semantics.
- [x] Repass final focused route (39 cases/groups), parser, ShellCheck, and full route (95 cases/groups).
- [x] Pass final diff/docs/agreement/conflict/secret/status/history checks and complete the whole-unit gap review.
- [x] Record one counted canonical-QA-claim review failure in strategy generation 1 / QA logical attempt 2 without independently changing the counter.
- [x] Remove the two exact remaining fail-open expressions as the first QA product mutation and verify the complete prior subtraction set remains absent.
- [x] Repair F1 recovery status and F2 partial-allocation nested-Git producer handling without changing the selected mechanism.
- [x] Add and pass the three exact focused producer-failure fixtures; final focused count is 42 cases/groups.
- [x] Rebuild and close the complete admitted safety-producer sibling inventory; no additional repair is required.
- [x] Repass Bash parser and ShellCheck over the three scripts and harness.
- [x] Pass the final 98-case/group full deterministic workflow route.
- [x] Refresh final diff/docs/agreement/conflict/secret/status/history evidence.
- [ ] Create and verify one additive normal local task-branch repair commit without push, closeout, or cleanup.

## Manual Blocker And Bypass Ledger

| Item | State | Required handling | Bypass status |
| --- | --- | --- | --- |
| Artifact/operation readiness | Implemented; focused proof passed | Reuses actual cleanup classifier/safety semantics and remains non-deleting before closeout | No bypass |
| 10-minute preflight bound | Implemented as fixed 600 seconds; fake-timeout proof passed | Fail closed and retain task state at timeout | No bypass or override |
| 15-minute artifact phase bound | Implemented as fixed 900 seconds; fake-timeout/quiescence proof passed | Finish before submodule deinit/worktree removal; fail closed with task/root state retained at timeout | No bypass or retry |
| Unknown artifacts | Implemented blocker with bounded groups | Emit scope/status/lexical-parent evidence and require owner-policy repair | Manual deletion prohibited |
| Final operational receipt | Current docs and ledger prepared before handoff | Final response owns later closeout/cleanup facts; do not create a second docs-only worktree | No bypass of pre-closeout docs |
| Product/runtime/sidecar/UI/Windows proof | Not applicable | No product, runtime, build, package, sidecar, UI, or Windows surface changed | No substitute proof used |
| Local closeout and task cleanup | Not run; not authorized in this assignment | Retain task branch/worktree after the local candidate commit | No bypass; do not preclaim |
| Internet publication | Excluded and not run | Preserve filesystem-local-only policy without performing closeout in this assignment | Not applicable |

## Expansion Options

- A centralized cleanup-owner catalog remains deferred unless repeated owner-rule drift later proves the literal rules materially unmaintainable.
- Classification performance redesign beyond the accepted bounds requires separate evidence and planning; this plan does not replace Git inventory semantics.
