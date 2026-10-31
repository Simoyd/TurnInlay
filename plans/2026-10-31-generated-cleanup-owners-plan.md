# Generated snapshot and Husky cleanup owners

Date: 2026-10-31
Status: **Plan v1 — implementation-ready; repository-required design safety review reconciled**. Design-only prerequisite for the user-approved narrow cleanup-helper repair and local closeout. No implementation or deletion has occurred.

## Outcome and authority

Allow existing guarded readiness/cleanup to recognize task-generated UI snapshots and upstream Husky wrappers. Preserve existing hooks during integration, then delete only admitted generated outputs during the existing post-containment cleanup. Do not add hooks, workflow stages, skip switches, alternate deletion routes, or Internet publication.

User authority: approved the snapshot cleanup, clarified that existing hooks should remain intact, then requested fixing cleanup and finishing the push. Repository policy maps that push to filesystem-local upstream integration followed by local parent `dev_local` and guarded task cleanup. Current design work does not implement or execute those operations.

## Workspace and known blocker

- Retained task: `$HOME/source/repos/worktrees/OpenCodeAvalonia-retry-failure-ui-plan`, branch `ai/retry-failure-ui-plan`, clean parent base `fe0e9bd0cc9b28f93531ef47029d75d6ce8b2676`.
- Clean task component: `upstream/opencode`, `retry-failure-ui`, `86706faf99be0d88087172eb833a4a652208ee80`.
- Previous `--cleanup-preflight` failed before any integration on six `.ui-snapshots/run-local/` outputs and seventeen `upstream/opencode/.husky/_/` generated files. Preserve these until the approved route handles them.
- Existing `scripts/agent-workflow-local.sh` owns classification, collapsed generated-owner validation, non-deleting readiness and post-containment deletion; reuse it, not a second classifier or cleanup entry point.
- Original product QA remains accepted; deferred clock work is outside this repair. Existing plans are evidence, not authorization to expand deletion.

## Source evidence and minimal repair

- `tools/OpenCodeAvalonia.UiSnapshots/Program.cs` and `docs/playbooks/ui-snapshot-vision.md` define `.ui-snapshots/run-local/` PNG/manifest/gallery output; the parent `.gitignore` ignores `.ui-snapshots/`. Custom `--out` destinations do not gain cleanup authority.
- Upstream `package.json` pins Husky 9.1.7 and runs it during `prepare`. Its installed `node_modules/husky/index.js` generates fourteen hook launchers, `h`, `husky.sh`, and `.gitignore` under `.husky/_/`, with the inner ignore rule `*`. The project-owned `.husky/pre-push` remains tracked and checks Bun compatibility then runs `bun typecheck`.
- Read-only Git checks confirmed `.ui-snapshots` is ignored, `.husky/_` itself is **not** ignored, `.husky/_/pre-push` is ignored, and the task component's `core.hooksPath` is `.husky/_`. Admitting the whole Husky directory would fail the existing owner-level ignore check; removing that check or deleting wrappers before the local push would be wrong.
- `oca_is_known_disposable_artifact` and `oca_cleanup_artifact_owner_relative` in `scripts/agent-workflow-local.sh:1073–1160` are the narrow classifier/owner boundary. `oca_assert_known_cleanup_artifact_safe` validates literal paths, ignored/tracked status, owner/ancestor links, and nested Git metadata. Checked complete inventories feed both preflight and the later deletion worker.
- `agent-closeout-dev-local.sh:93–100` runs non-deleting readiness before normal closeout's first local fetch; the existing Git push at lines 153–156 must keep invoking its ordinary hooks. `agent-cleanup-task-worktree.sh:38–88` checks parent/upstream containment before the existing artifact worker, then deinitializes/removes the task. Hook scripts and dependencies remain available until integration is finished.

### Admission boundaries

1. **Parent snapshots:** admit only the root-relative `.ui-snapshots` tree with Git status `!!` (ignored). Collapse descendants to the existing generated owner `.ui-snapshots`. This deliberately makes that whole default generated-output tree disposable, like the established artifact trees; no manifest parsing or per-image allowlist is needed. Do not admit unignored `??` snapshots, arbitrary output paths, similarly named siblings, or directories elsewhere merely because they are ignored.
2. **Upstream Husky:** admit only the exact ignored **regular-file leaves** immediately under the assigned `upstream/opencode/.husky/_/` listed below. Enforce that shape: the existing generic remover can recursively remove directories, so a directory occupying an allowed filename is not an admitted Husky file. Map each admitted leaf to itself, not to `.husky` or `_`; this preserves existing owner-level ignore validation. All other content under this Husky generated boundary remains unknown, including extra files or generated-looking nested `bin`/`node_modules` paths; reject it before broad generic generated-folder cases can accidentally admit it. The containing directories are not recursive deletion owners.

   ```text
   .gitignore  h  husky.sh
   pre-commit  pre-merge-commit  prepare-commit-msg  commit-msg  post-commit
   applypatch-msg  pre-applypatch  post-applypatch
   pre-rebase  post-rewrite  post-checkout  post-merge  pre-push  pre-auto-gc
   ```

   This finite set is sourced from the currently pinned generator, not a new configurable registry or authority read dynamically from `node_modules`. If a future generator emits other names, fail closed until separately reviewed. Never admit tracked `.husky/pre-push`, arbitrary `.husky` content, or same-looking paths in the parent/other checkouts.
3. **Keep all existing gates:** ignored status is necessary but not sufficient; literal owner admission plus the existing tracked-file, physical-parent/link, nested-Git, clean-state, producer-success, operation-state and containment checks remain necessary. Do not broaden the symlink-owner allowlist or follow links. Snapshot interior-link handling follows existing generated-tree no-traversal behavior; Husky leaf/ancestor links must fail closed. Reject the entire affected cleanup before deletion when any unknown/unsafe entry is found.
4. **Keep lifecycle order:** standalone and automatic readiness remain non-deleting, including Husky wrappers and dependencies. Only the existing post-containment worker removes admitted outputs. Do not change hook scripts, `core.hooksPath`, `HUSKY`, Git hook invocation, retry/timeout behavior, publication authority, or protected-root/submodule restoration. No manual pre-clean to evade the guard.

Deleting generated outputs loses only reproducible local proof/build tooling, not tracked source. Snapshot images are transient; their already-committed evidence summary remains. Husky wrappers can be regenerated by the existing dependency setup. Neither regeneration nor deletion is an extra closeout stage. Existing partial-cleanup failure semantics remain fail-closed; no automatic restore/retry path is added.

## Build work and proof

**Subtraction:** none at subsystem/file level. Replace only the current unknown classification for the two admitted output families; no guard deletion, alias, bypass, manifest authority, cleanup service, or alternate lifecycle.

One build owner should update the existing classifier/owner mapping and narrow file-shape validation, its deterministic tests, the matching generated-owner description in `docs/playbooks/agent-workflow-scripts.md`, and current-state/ledger wording as needed. In that same playbook, correct the current false statement that `--prepare-divergence` “advances no authority”: the helper can advance eligible upstream filesystem-local `dev_local` before preparing parent divergence. State that incoming readiness, applicable validation and outgoing-history/hook checks must precede invoking it; do not redesign the command to make the old wording true. Preserve unrelated helpers and upstream source/history; no new submodule source commit or sidecar pin change is needed for this fix. Exact helper factoring stays revisable provided admission and deletion bounds above are preserved.

**Earliest executable falsifier:** use `tests/AgentLocalWorkflow.Tests.sh`'s existing isolated Git fixtures to reproduce this real shape: ignored default snapshot tree, tracked `.husky/pre-push`, and the seventeen generated files ignored only by `.husky/_/.gitignore`. Assert standalone readiness succeeds without deleting anything or changing refs. This catches the Husky parent-directory ignore trap before running real closeout.

Required deterministic evidence through the existing helpers:

- Positive admission/owner mapping for snapshots and all seventeen Husky leaves; negative `??`, sibling/extra/nested paths, directory-shaped Husky leaves, tracked content, ancestor/owner/leaf links, nested Git metadata and partial inventory failure. Check external sentinels and unrelated worktrees remain untouched.
- Standalone/automatic preflight parity and non-deletion; unknown or unsafe artifacts block before fetch/ref/root mutation, with existing bounded diagnostics/deadlines unchanged.
- An isolated filesystem-local closeout fixture whose configured hook dispatcher invokes a tracked pre-push hook: prove it still runs, can reject a push without advancing authorities, and has its wrappers/dependency sentinels intact. Cover normal closeout and combined upstream-fast-forward/parent-divergence preparation; the current unchanged-upstream preparation fixture alone is insufficient. A hook rejection may follow an authorized local fetch, so assert unchanged authorities rather than falsely requiring unchanged fetch metadata. A successful variant then proves upstream-first/parent containment and post-containment cleanup, with protected-root hook configuration unchanged. Fixture hooks are test instrumentation, not new product hooks.
- Deletion through the existing artifact worker removes admitted leaves/output tree, preserves the tracked hook and unexpected content on rejected cases, and checked-rescans successfully even though removing Husky's generated `.gitignore` changes later ignore classification. Retain existing timeout, cleanup-failure, root-restoration and local-only component containment tests.

Build validation routes:

```bash
bash -n scripts/agent-workflow-local.sh tests/AgentLocalWorkflow.Tests.sh
bash tests/AgentLocalWorkflow.Tests.sh --cleanup-classification-focused-only
bash tests/AgentLocalWorkflow.Tests.sh
```

Run focused new cases early using the existing focused route, then the whole workflow suite. Review source/test/docs diffs and `git diff --check`; no LLM evaluations or tests solely for Markdown wording. Before real closeout, refresh required application fast validation with `bash scripts/run-fast-tests.sh` from the task worktree. Prior exact-sidecar/slow proof remains applicable only while the relevant source/test/artifact identity is unchanged; rerun affected proof if integration changes it. This plan does not assert unrun checks pass or require a new Windows route.

## Resume the authorized local closeout

After implementation, passing relevant proof, required source safety review, and safe local commits:

- Recheck current root/task/component tips, complete outgoing history and status. Last observed protected root is `17eb31a32783d7799d566ab195337bb43a4bf236`, with parent common ancestor `968fadf12ee915325966e1815009ca30ae2ff39c`; divergence is a separate added plan. These are observations, not frozen integration inputs.
- Run the repaired non-deleting readiness against the retained task to verify the blocker is actually resolved. An unchanged failed worker is not retried; this is a newly implemented/validated candidate. The actual closeout must still run its own readiness under its shared lock immediately before mutation.
- Prepare any real ordered two-parent merge through the repository-approved route, retain both parents and all upstream gitlinks, and validate the integrated candidate. Treat `--prepare-divergence` as mutating: its current source can advance an eligible upstream filesystem-local ref before preparing parent divergence. Do not use its preflight exclusion to bypass artifact readiness or outgoing-history/hook requirements.
- Use existing `agent-closeout-dev-local.sh --validation-evidence <actual summary>` for upstream-first then parent-local integration. Hooks remain active, with existing native Bun available normally. If an actual hook fails, report/fix only justified scope; never disable it or delete its launcher to force progress.
- After containment, use existing `agent-cleanup-task-worktree.sh <task-worktree> <task-branch>` from the clean protected root. Prove dual containment, root alignment and task removal; preserve other registrations. Do not independently delete the worktree or artifacts.

The earlier user approval authorizes this local closeout after its prerequisites, not Internet publication. No hook changes, new workflow stages, clock fixes, Windows execution, runtime feature changes, or unrelated cleanup are included.

## Decisions for Review

- C1 — planned: root `.ui-snapshots` is one ignored generated-tree owner; the exact seventeen ignored upstream Husky files are individual leaf owners because their containing directory is not itself ignored. Other Husky content remains unknown.
- C2 — planned: preserve tracked `.husky/pre-push`, generated hook dispatch and dependency availability until integration completes; no hook/configuration change or bypass.
- C3 — planned: retain existing fail-closed unknown/tracked/link/containment/producer-failure guards and fixed deadlines; no new workflow stage.

These expand deletion authority only at the named literal paths and statuses, not by a numeric cap or generic ignore rule. Existing worker deadlines (600 seconds preflight; 900 seconds post-containment artifact phase) and no-retry behavior are retained. Unsafe/breached boundaries stop the existing operation; rollback/safe handling of already partially removed generated artifacts remains the existing behavior, not a newly promised transaction.

## Flat done ledger

- [x] Verify task/component identity and save bootstrap before broader discovery.
- [x] Trace output producers through classification/readiness/deletion and existing tests.
- [x] Write minimal admission boundaries, implementation/proof and closeout handoff.
- [x] Obtain repository-required independent read-only deletion/hook safety review and reconcile once.
- [x] Validate the design record and prepare its repository-required one-file local handoff for build.

## Manual Blocker And Bypass Ledger

| Item | Status | Effect |
| --- | --- | --- |
| Cleanup readiness | blocked | Current helper rejects the two generated families; no repeated unchanged preflight or manual deletion. |
| Required design safety review | passed | Both scoped read-only reviews completed; necessary playbook correction and explicit file-shape/proof clarifications adopted below. No unaddressed design finding. |
| Implementation/tests/integration/cleanup | not run | Owned by later build; no product or helper changes in design. |
| Human decisions | none currently identified | User approved the narrow outcome; discover any genuine missing authority rather than inventing it. |
| Bypasses | none | Hooks, tracked content, protected root, unrelated files and existing safety gates remain intact. |

## Review and next primary action

Repository-required review scopes: (1) exact filesystem admission/deletion and negative-proof sufficiency; (2) preservation of active hooks and integration/cleanup ordering. Source/tests/process execution: **not run** during design. Current mechanism inspection and Git identity/ignore observations: **passed**. The primary alone edited this plan.

| Review | Receipt | Finding and primary disposition |
| --- | --- | --- |
| Filesystem admission/deletion | `review-c065fc14ac12` | No material design issue found. Adopted explicit regular-file enforcement and the directory-at-known-leaf negative case; generic deletion permits directories, so filename matching alone is insufficient. Existing all-owner validation before deletion supports the inner `.gitignore` layout without a new removal stage. |
| Hooks/integration lifecycle | `review-30d53c3ff709` | Adopted the necessary same-playbook correction for preparation's upstream ref side effect, and clarified normal/prepared hook rejection/success proof. Actual task and root hook states need not match; preserve each. No extra material lifecycle issue found. |

One initial required review wave is complete. Reconciliation clarifies the already-scoped file-leaf contract, proof and operational documentation; it adds no owner, lifecycle stage, deadline, or architecture. Direct owner reconciliation is complete; no new broad review cycle is warranted. This design review does not certify the unwritten helper change: build must validate and obtain the applicable focused source safety review before real destructive cleanup. **Human Decisions: none.** The original readiness blocker remains until implementation/proof; no deletion or closeout success is claimed.

Document readback, current-source reconciliation, whitespace check and conflict/placeholder scan: **passed**. Product/helper tests, hook execution and real readiness/deletion: **not run**. No planning blocker or additional human decision remains; the local task-branch commit containing this record supplies the design handoff without changing helpers or other plans.

Next primary action is **build** to implement, validate and finish the already authorized local closeout. The retained product/clock records remain unchanged by this planning turn.
