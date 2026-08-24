# Local Upstream Integration Authority Plan

Status: **Cleanup parity, owner-collapse scale repair, literal tracked-path safety, local closeout, and real built-worktree cleanup complete**

## Decisions for Review

- **Selected:** create one permanent bare OpenCode repository at `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git`.
- **Selected:** use `refs/heads/dev_local` as the sole local upstream integration ref, matching the parent repository; it has no upstream and is never an Internet publication ref.
- **Selected:** bare `push it` performs upstream-local integration first and parent-local integration second, with no Internet mutation.
- **Selected:** in every initialized `upstream/opencode` checkout, keep `origin` pointed at `https://github.com/Simoyd/opencode.git` and name the permanent local bare repository remote `local`; ordinary agent helpers may mutate only exact `local` and must never push `origin`.
- **Outstanding decisions:** none. The user selected a permanent, non-agent-reserved repository under the existing worktree parent.

## Blockers

- **None for implementation or QA.** Protected-root activation remains a later operator step after local integration and is not a QA bypass.

## Cleanup Parity Follow-Up — 2026-08-24

### Current User Outcome

- Run the complete applicable WSL-native build and test routes after the workflow repair; do not invoke Windows interoperability or PowerShell.
- Review the complete historical PowerShell cleanup inventory and retain every reasonable generated-artifact category in the ordinary Bash cleanup route.
- Automatically remove recognized task-generated outputs, including recurring generated OpenCode package state, while preserving fail-closed behavior for unknown content, nested Git metadata, tracked files, operation state, persistent data, and arbitrary binaries.
- Restore the historical post-cleanup protected-root `upstream/opencode` readiness invariant before cleanup reports success or a removal blocker.

### Adopted Decisions

- `CLEAN-D1` — Preserve the historical path-owned disposable categories and repair Bash matching for top-level as well as nested `bin/` and `obj/`. Binary extensions remain irrelevant outside an admitted generated owner.
- `CLEAN-D2` — Admit only ignored generated children under upstream `.opencode`: `node_modules/**`, `package.json`, `package-lock.json`, and `bun.lock`. The `.opencode` tree itself, authored agents/commands/skills/plugins/themes/configuration, plans, and references remain blocking.
- `CLEAN-D3` — Reinitialize and verify the protected-root submodule from the exact filesystem authority immediately after task-submodule deinitialization, then verify it again after successful worktree removal. This reuses the existing offline exact-gitlink mechanism and adds no fallback or Internet route.
- `CLEAN-D4` — Keep direct cleanup limited to exact recognized paths after complete prevalidation. Owner and ancestor symbolic links block, while generated symlinks strictly below a recognized owner are unlinked without traversal. Preserve the single Git-managed force-removal attempt and all current containment, operation-state, nested-Git, tracked-file, and unknown-artifact blockers.

### Historical Cleanup Inventory And Gap Disposition

| Historical category or lifecycle behavior | Current disposition |
| --- | --- |
| `artifacts/**`, `TestResults/**`, `.vs/**`, `.idea/**`, `coverage/**` | Retain current Bash classification and exact-path deletion. |
| Upstream `node_modules/**`, `.bun/**`, `.turbo/**`, `.cache/**`, and `dist/**` | Retain current Bash classification and exact-path deletion. |
| Any top-level or nested `bin/**` and `obj/**` | Repair Bash component matching; current `*/bin` and `*/obj` forms omit top-level paths. |
| Dedicated `artifacts/live-smoke/**` deletion | Preserve its stricter exact-path owner and pre-containment cleanup order. |
| Unknown ignored/untracked content | Preserve as a cleanup blocker. |
| Owner/ancestor links or reparse points, nested Git metadata, tracked files, Git operation state | Preserve as cleanup blockers; generated symlink leaves below recognized owners are unlinked without traversal. |
| Normal removal plus one guarded Git force attempt | Preserve unchanged. |
| Raw residual-directory recursive deletion | Keep excluded from ordinary cleanup. |
| Post-cleanup protected-root submodule initialization/alignment verification | Restore in Bash using the permanent local authority and exact parent gitlink. |
| Generated upstream `.opencode` package files observed after the historical classifier was written | Add the narrow ignored-only classification in `CLEAN-D2`; do not classify `.opencode` wholesale. |

### Terminal Subtraction Set

- **None.** Every current cleanup guard, category owner, containment gate, removal route, and root-readiness assertion has a terminal role. No compatibility surface, duplicate producer, obsolete route, or superseded artifact owner is retained by this follow-up.

### Cleanup Follow-Up Acceptance And Proof

- Historical and current category inventories are reconciled by semantic owner rather than file extension.
- Positive fixtures cover every historical category, top-level/nested `bin` and `obj`, generated ignored upstream `.opencode` package state, and binary files inside admitted owners.
- Negative fixtures preserve unknown siblings, authored/unignored `.opencode` content, arbitrary binaries outside admitted owners, and nested Git metadata.
- Actual-Git lifecycle proof shows task deinitialization cannot leave the protected root unregistered, misaligned, attached, dirty, or without exact `origin` plus filesystem `local` remotes after successful cleanup.
- Focused workflow proof, complete Bash workflow harness, Bash parser, ShellCheck, full WSL-native build, canonical fast tests, and the all-slow sidecar-aware suite run on the final candidate. Native PowerShell remains `blocked` by explicit platform scope rather than worked around.
- Independent hard-risk workflow review covers the complete final candidate before handoff.

### Cleanup Follow-Up Done Ledger

- [x] User outcome and WSL-only validation boundary recorded.
- [x] Historical PowerShell and current Bash cleanup inventories reviewed comprehensively.
- [x] Same-mechanism sibling search completed for generated categories, `.opencode`, binary placement, and root-submodule lifecycle.
- [x] Terminal subtraction set recorded as `none`.
- [x] Cleanup classifier and protected-root lifecycle repaired.
- [x] Deterministic positive/negative and lifecycle proof added.
- [x] Current workflow decision/playbook reconciled.
- [x] Focused and full WSL-native validation passed or honestly classified.
- [x] Initial independent hard-risk review completed; one artifact-link claim was later invalidated by the built-worktree scan and remediated.
- [x] Targeted generated-symlink deletion-boundary re-review completed with no admitted findings.
- [x] Final additive handoff commit contains the complete review/remediation ledger; its identity is reported externally because a commit cannot record its own hash.

### Cleanup Follow-Up Validation Results

| Check | Result | Evidence |
| --- | --- | --- |
| Full actual-Git workflow harness | passed | `bash tests/AgentLocalWorkflow.Tests.sh`: 66 cases/groups, including every historical disposable category, top-level/nested build output, narrow ignored `.opencode` package state, arbitrary-binary/authored-content preservation, generated-link unlink/owner-link/nested-Git boundaries, literal tracked-owner rejection, and root readiness after successful/failed removal. |
| Bash parser | passed | Five production workflow scripts plus `tests/AgentLocalWorkflow.Tests.sh`. |
| ShellCheck | passed | Same five production workflow scripts plus the Bash harness. |
| Full solution build | passed | `dotnet build OpenCodeAvalonia.sln -m:1`: 0 warnings, 0 errors. |
| Canonical fast suite | passed | `bash scripts/run-fast-tests.sh`: 2,580 passed, 8 skipped, 0 failed; repository watchdog passed. |
| Sidecar-aware all-slow suite | passed | `bash scripts/run-slow-tests-with-sidecar.sh`: current linux-x64 sidecar provision/verification passed; Runtime 37 and Controls 21 passed, 0 failed; repository watchdog passed. |
| Diff/Markdown conflict hygiene | passed | `git diff --check` and changed-Markdown conflict-marker scan. |
| Native `WorkflowScripts.Tests.ps1` | blocked | PowerShell/Windows execution is explicitly excluded in this WSL task; no interop or installation was attempted. Static PowerShell safety/agreement checks remain covered by the Bash harness. |
| Interactive Windows/UI routes | not run | Operator-owned and unrelated to this workflow-script repair. |

The workflow harness, Bash parser, ShellCheck, and diff hygiene were rerun after generated-symlink remediation and passed. The full build, fast suite, and all-slow suite remain applicable because the remediation changes only cleanup shell policy, its deterministic shell harness, and workflow documentation; no product, build, runtime, sidecar, contracts, sample, or .NET test source changed. The post-build artifact scan additionally proved 9,296 generated artifact symlinks, zero unsupported symlink leaves under the final policy, zero nested Git identities, and zero unknown classifier entries.

### Cleanup Follow-Up Independent Review

- Comprehensive hard-risk review `review-13639fdfdeee` inspected exact base-to-candidate delta `ab433aa753622f0caf906ad0f4c9f0536355d588..adaea72414024cf860a8696e85cd3e5d9fe5ab77`, the complete final tree, artifact deletion boundaries, shared linked-worktree submodule lifecycle, success/failure ordering, tests, docs, and this plan. Result: `comprehensive-complete`, with no admitted P0/P1 findings, decision candidates, expansion signals, or human decisions.
- Historical deletion-parity specialist `review-981e36ea5ef5` compared the complete PowerShell classifier/removal inventory, final Bash classifier/removal behavior, exact upstream ignore contracts, and deterministic proof. Result: every reasonable historical generated category is preserved, top-level `bin`/`obj` parity is restored, ignored `.opencode` handling is narrow, and no concrete current-path category is missed or overbroad.
- Owner synthesis at the initial barrier: both independent lanes agreed with candidate `adaea72414024cf860a8696e85cd3e5d9fe5ab77` and admitted no remediation. The later built-worktree scan below supplied materially new producer evidence that invalidated only its descendant-link claim; unchanged review coverage remains applicable.

### Built-Worktree Artifact Scan And Reduction Check

- Post-validation read-only classification of the actual task worktree found 157,214 recognized ignored/untracked entries and zero unknown entries.
- Filesystem-shape inspection found 9,296 generated symlinks below `artifacts/opencode-sidecars/dev/native-build-inputs/...` and zero nested Git identities. These symlinks are normal Bun workspace/package links produced by the repository’s full build and sidecar validation routes.
- This concrete producer-to-consumer evidence invalidated the reviewed claim that all descendant links should block: the candidate at `adaea72414024cf860a8696e85cd3e5d9fe5ab77` would reject normal post-validation cleanup.
- Reduction Check selected subtraction of the optional descendant-link prohibition. The exact deletion route remains `rm -f` for a symlink leaf or `rm -rf --one-file-system` for a real directory; neither follows a symbolic link. Owner/ancestor links, unknown paths, nested Git metadata, tracked files, and escaping paths remain blockers.
- The prior comprehensive review remains applicable to unchanged mechanisms. Artifact-link deletion-boundary coverage is stale and requires one targeted re-review after focused proof; no new comprehensive barrier is admitted.

### Generated-Symlink Targeted Review

- Targeted hard-risk review `review-a9cf81505153` inspected exact remediation delta `57e52cffd0a78249c0ce34ac32d8edb871f1e75f..4e1f00c5a079f9bf46f25f6f887fb812062c9913`, the classifier-to-leaf boundary, SidecarEnsure native-workspace producer, prevalidation/deletion consumer, focused fixtures, current docs, and the retained actual artifacts.
- Result: `targeted-verified`, with no admitted P0/P1 findings, decision candidates, expansion signals, or human decisions. The reviewer independently reproduced all 9,296 generated symlinks and confirmed zero linked owner ancestors and zero nested Git entries.
- Closure: a leaf helper cannot classify independently; every admitted symlink first passes the generated-owner classifier. Exact owner forms are absent from the leaf allowlist, ancestor components reject links, symlink leaves use `rm -f`, real directories alone use `rm -rf --one-file-system`, all targets are prevalidated before deletion starts, and the external-target fixture remains intact.
- No source remediation or further review barrier is admitted. The additive ledger update changes no source, tests, cleanup behavior, validation applicability, or prior proof.

### Post-Closeout Cleanup Scale Repair

- Explicit local closeout advanced protected-root `dev_local` to `850c6c07b65b6224bfa7ffe14b95151ec3314048` with the upstream authority unchanged at exact gitlink `66744099780f2a379219f23a4eb972e73a91a00f`; no Internet remote was mutated.
- Required task cleanup then timed out after 900 seconds with no output while prevalidating 157,214 recognized leaves individually. The process exited before deletion: the workflow lock cleared, `artifacts/` remained, parent/task tracked state stayed clean, task branch/worktree/registration remained, and protected-root submodule readiness stayed exact.
- Root cause is repeated expensive path/Git validation per leaf, not incomplete classification. Complete NUL-delimited status enumeration remains mandatory for unknown-content proof.
- Selected direct repair maps every recognized leaf to its nearest generated owner, deduplicates by repository plus owner, then runs the existing path confinement, tracked-file, ignored-status, nested-Git, owner-link, prevalidation-before-deletion, and exact deletion checks once per owner. Fixed owners remain exact; each nested `bin`/`obj` collapses only through that path component; `.opencode` package files remain separate exact owners.
- No timeout, retry, fallback, alternate deletion command, extension rule, manifest, or dynamic ignore compiler is introduced. The same cleanup invocation will be retried only after focused/full workflow proof, parser/ShellCheck, built-worktree owner-count proof, targeted review, additive commit, and a second local fast-forward.
- Final source proof passed: `bash tests/AgentLocalWorkflow.Tests.sh` passed 66/66 cases/groups; Bash parser, ShellCheck, and diff hygiene passed; the duplicate-leaf representative cleanup matrix collapses to 18 owners; production prevalidation of the retained built task worktree completed with 39 deduplicated owners and zero unknown entries.
- The prior full solution build, canonical fast suite, all-slow sidecar suite, root-lifecycle review, category review, and generated-symlink review remain applicable: this repair changes only the internal recognized-leaf-to-owner projection, its deterministic shell proof, and matching workflow documentation.
- [x] Timed-out invocation stopped before deletion and retained clean recoverable state.
- [x] Complete classification plus generated-owner collapse implemented.
- [x] Full workflow harness, parser, ShellCheck, and actual retained-worktree prevalidation passed.
- [x] Targeted owner-collapse review completed; its sole literal-path finding was repaired and verified closed.
- [x] Repair committed through `4beabe8ca01300fa76b22f10a98ba88dc7fded36`, locally fast-forwarded to `dev_local`, and cleanup rerun successfully.
- Targeted review `review-dfdc9fab2154` admitted `OCA-CLEAN-OWNER-P1-01`: free-form nested `bin`/`obj` owners can begin with Git pathspec magic, so the collapsed-owner tracked-file query must force literal pathname semantics before recursive deletion.
- Selected direct repair uses Git’s `--literal-pathspecs` mode for the owner `ls-files` guard. An actual-Git fixture commits a tracked sentinel below `:retained/bin`, adds an ignored generated sibling, requires the tracked-file blocker, and proves both remain. The representative matrix now also includes duplicate leaves under existing owners so its owner count proves deduplication rather than one-leaf-per-owner coincidence.
- Targeted repair review `review-a8e5345c8734` inspected exact delta `dad372337971f68d40b08ee5febae8028697e087..7b954b862748ab7f9cf4d7129cd6d894617c5445` and verified `OCA-CLEAN-OWNER-P1-01` closed. `--literal-pathspecs` is a valid Git global option before `ls-files`; all collapsed owners use this one guard; no sibling nonliteral owner query remains; existing confinement, owner/ancestor-link, ignored-status, Live Smoke, nested-Git, prevalidation-before-deletion, and exact deletion behavior is unchanged.
- Review result: `targeted-verified`, with no decision candidates, expansion signals, human decisions, or further review requirement. This ledger-only update does not stale source proof.
- Second guarded local closeout advanced parent `dev_local` from `850c6c07b65b6224bfa7ffe14b95151ec3314048` through repair/receipt tip `4beabe8ca01300fa76b22f10a98ba88dc7fded36`, retained upstream authority/gitlink `66744099780f2a379219f23a4eb972e73a91a00f`, aligned the protected root, and performed no Internet mutation.
- The real cleanup retry completed within the 300-second command boundary: it deleted recognized generated owners, deinitialized only task `upstream/opencode`, restored protected-root registration, used the existing guarded Git force-removal path after normal Git refused the initialized-submodule worktree, deleted task branch `ai/cleanup-artifact-parity`, and removed its registered worktree.
- This closeout ledger is documentation-only. Product/build/runtime/sidecar source and all validated cleanup mechanisms remain unchanged; no further product or workflow proof is required.

## Human Decisions

- Agents must never push or otherwise mutate Internet remotes for either OpenCodeAvalonia or `upstream/opencode`.
- Bare `push it` means validated local integration, not Internet publication.
- The local upstream authority should live permanently under the already-permitted worktree parent so no additional OpenCode filesystem permission is needed.
- The repository is shared workflow state, not an agent worktree, task lease, or disposable artifact.
- Both parent and upstream local integration repositories use the branch name `dev_local` for consistency.
- The parent OpenCodeAvalonia repository keeps only its normal GitHub `origin`; the second `local` remote belongs to the root and task-worktree `upstream/opencode` repositories because parent and submodule object histories are different.
- After implementation, QA, and local parent integration, the user will run the final local bootstrap/activation command from the protected root. That command creates/validates the permanent bare authority and adds `local` to the protected-root `upstream/opencode` checkout; it does not add the OpenCode remote to the parent repository and performs no Internet mutation.
- Manual Internet publication remains a later human/operator action.

## Outcome

Allow an upstream-changing task to close locally and become the base for later worktrees without publishing either repository:

```text
task upstream commit
  -> permanent local bare OpenCode integration ref
  -> parent task gitlink/commit
  -> parent protected-root dev_local
  -> fresh task worktree initializes exact gitlink from local bare authority
```

## Constraints And Exclusions

- No agent push, remote-ref mutation, tag/release mutation, or API mutation against GitHub or any other network destination.
- No rebase, squash, cherry-pick, manual replay, replacement commit, force update, or history deletion during local integration.
- Parent and upstream divergence retain both histories in real two-parent merges.
- Keep `.gitmodules` portable for external/manual use; ordinary WSL helpers override initialization with the exact local authority.
- The permanent bare repository is local durability, not a backup. Loss of the worktree parent can lose unpublished upstream history.
- Do not implement bundles, patches, parent-repo object import, alternates-only durability, a registry/lease service, or automatic Internet publication.
- Do not rewrite historical PowerShell publication tooling beyond narrowly marking it operator-only where current wording conflicts.

## Applicable Authority

- `AGENTS.md`: protected-root/task-worktree flow, parent/permanent-upstream local `dev_local`, no agent Internet mutation, WSL-only operation, proportional planning, and hard-risk workflow review.
- `worktree-flow`: apply ancestry-preserving integration separately to parent and submodule repositories.
- `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`: current parent/permanent-upstream local integration and no-Internet-mutation boundary.
- `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` and `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`: local upstream-plus-parent completion and historical publication boundary.
- `upstream/opencode/AGENTS.md`: source-repository branch naming and repository-local development rules.
- User instruction for this plan: permanent local upstream authority under the worktree parent; update corresponding current processes/scripts without overbuilding.

## Minimal Implementation Shape

### 1. Permanent Local Bare Authority

- Resolve the repo-declared worktree parent and canonicalize `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git`.
- Create/validate it as a bare OpenCode repository, never as a parent worktree or submodule checkout.
- Seed it from the currently selected root submodule commit and create `dev_local` with symbolic `HEAD` pointing there.
- Configure no network remote in the bare repository; reject deletes and non-fast-forward updates.
- Declare the exact path permanent, workflow-owned, outside task allocation, and excluded from cleanup.
- Derive it from the canonical worktree-parent argument already used by task allocation; do not introduce a registry, lease, or user-specific committed absolute path.

### 2. Upstream-First Local Closeout

- Continue current local upstream commit, parent gitlink commit, sidecar proof, validation, and handoff before closeout.
- Under the existing shared integration lock, inspect every changed gitlink in the outgoing parent range.
- Compare the upstream task tip with upstream local `dev_local`:
  - equal/already contained: no-op;
  - local integration tip is an ancestor: fast-forward the local ref;
  - divergence: merge upstream `dev_local` into the upstream task branch with a real two-parent merge, update the parent gitlink, revalidate, and retry;
  - task tip older than local integration: require the parent gitlink to move to the containing local tip or block as stale.
- Prove every outgoing parent gitlink is contained by final upstream `dev_local` before advancing parent `dev_local`.
- Run the existing parent no-op/fast-forward/two-parent local closeout only after upstream durability succeeds.

### 3. Root And Fresh-Worktree Availability

- Before root parent fast-forward, fetch the target gitlink from the local bare authority into the protected-root submodule repository and verify it.
- Align the protected-root submodule to the parent gitlink without an Internet fetch.
- Extend task-worktree startup/submodule initialization to obtain the exact gitlink from the local bare authority, check it out detached, and fail rather than fall back to GitHub when local authority is required.
- In each initialized root/task `upstream/opencode` checkout, keep GitHub as `origin` and add exactly one filesystem remote named `local` at the canonical bare path. The bare repository itself needs no remotes.
- Ordinary helpers explicitly address `local` for guarded local integration and contain no `git push origin`, explicit GitHub push URL, or implicit publication path. The user's manual `origin` remains unchanged.
- Initialize every helper-created task worktree's submodule from the local authority at allocation time. This keeps the existing SidecarEnsure `git submodule update --init` calls local-object-only and avoids changing SidecarEnsure unless the earliest offline proof disproves that assumption.

### 4. Cleanup

- Permit cleanup after parent `dev_local` contains the task and upstream `dev_local` contains every task-owned upstream tip/outgoing gitlink.
- Never delete or garbage-collect the permanent bare repository while any local parent history depends on it.
- Remove only task-local upstream branches/worktrees after local-authority containment proof and existing clean/artifact checks pass.

## Focused Source And Policy Changes

Keep the change narrow:

- `scripts/agent-workflow-local.sh`
  - canonical local-authority path/shape validation;
  - exact local-only writable-destination guard;
  - changed-gitlink enumeration and local-authority reachability helpers.
- `scripts/agent-start-task-worktree.sh`
  - derive/validate the permanent authority from its existing worktree-parent argument;
  - initialize/fetch `upstream/opencode` from it at the parent gitlink and install the consistent GitHub `origin` plus filesystem `local` remote shape.
- `scripts/agent-closeout-dev-local.sh`
  - replace the unconditional changed-gitlink rejection with upstream-first local integration and proof before existing parent closeout.
- `scripts/agent-cleanup-task-worktree.sh`
  - replace configured-GitHub recoverability as the ordinary gate with permanent local-authority containment.
- Add at most one small WSL helper if bootstrap/repair cannot remain readable in the shared library; do not add a second workflow framework.
- `tests/AgentLocalWorkflow.Tests.sh`
  - extend deterministic local file-repository fixtures for changed-gitlink closeout, offline fresh-worktree initialization, divergence, stale tips, cleanup, and network-push rejection.
- Current authority only: `AGENTS.md`, the 2026-08-22 decision, upstream workspace/publication decisions, `docs/architecture/current-state.md`, `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/agent-dispatch-prompt-standard.md`, and `plans/README.md` routing.
- Reconcile local upstream task-branch naming with `upstream/opencode/AGENTS.md`; do not preserve stale `avalonia/...` naming solely for historical operator tooling.
- Do not change `tools/OpenCodeAvalonia.SidecarEnsure` unless the offline fresh-worktree proof shows that start-time local initialization cannot satisfy its existing exact-gitlink update path.

## Proof Plan

### Earliest Falsification Proof

In an isolated local fixture with network unavailable:

1. seed the permanent-style bare authority at upstream commit `B`;
2. create a parent task from local `dev_local`;
3. create upstream commit `U` only in that task submodule and record `U` in the parent task;
4. run local upstream-first and parent closeout;
5. remove the original task worktree so it cannot supply hidden objects;
6. create a fresh parent task worktree from updated `dev_local`;
7. initialize the submodule only from the local bare authority;
8. prove parent gitlink, submodule `HEAD`, and upstream `dev_local` all select/contain exact `U`, with no network operation.

Failure to materialize `U` in step 7 falsifies the architecture and blocks broader lifecycle work.

### Required Deterministic Coverage

- initial bootstrap and idempotent validation;
- unchanged-gitlink behavior remains unchanged;
- changed-gitlink fast-forward local closeout;
- upstream and parent divergence each produce correct ordered two-parent merges;
- stale/missing/uncontained gitlinks fail before parent `dev_local` advances;
- configured GitHub/network push destinations are never invoked by ordinary routes;
- deterministic source/command tests prove ordinary helpers write only exact filesystem remote `local` and contain no network/`origin` push route;
- cleanup retains task state until both parent and upstream local containment pass;
- permanent authority is never treated as a task worktree or cleanup target;
- fresh worktree initializes exact unpublished gitlink offline;
- retained parent operation/artifact and PowerShell agreement safety remains passing alongside the replacement lifecycle cases.

Product build/test suites are not required unless implementation touches product/build/runtime code. Workflow shell syntax, ShellCheck, deterministic workflow tests, static PowerShell safety checks, and docs validation are required.

## Integration And Manual Publication Semantics

- Bare `push it` after validated task commits:
  1. integrate upstream locally when needed;
  2. integrate parent locally to `dev_local`;
  3. align protected-root submodule locally;
  4. clean the task only after dual containment;
  5. perform no Internet mutation.
- Later human publication:
  1. publish the local upstream integration history first;
  2. verify every outgoing parent gitlink is Internet-reachable;
  3. publish parent `dev_local` second.

## Independent Hard-Risk Evidence

- `DOCS-CURRENT-PATH-AUTHORITY`, 2026-08-24: the inherited candidate reused `/home/operator/source/repos/...` as current ordinary-agent authority even though the user confirms `/home/operator` has never existed on their only development system. Git provenance shows agent-authored commit `811073c8956fac6a0cf60cada841dd410a7baa96` first hardcoded the corresponding `C:\Users\operator` plan path under coordinating-agent ownership, and agent-authored migration commit `ea36a8a896b54573cbc94dc6c4bb1ad6f4b49c5b` mechanically converted it to `/home/operator` while recording unsupported existence/user-request claims. This is a current documentation/authority defect, not an upstream OpenCode fact.
- Selected repair: retain the locked permanent bare authority, sole `dev_local`, no-Internet ordinary route, upstream-first closeout, exact ordered divergence, retry provenance, offline acquisition, root alignment, and dual-containment cleanup exactly as implemented. Use verified `$HOME/source/repos/OpenCodeAvalonia` and `$HOME/source/repos/worktrees` only where repo-specific exact paths are required; use existing `<worktree-parent>`/`<task-worktree>` notation in reusable examples. No discovery layer, alias, migration, dual-path support, fallback, registry, helper, script change, product/runtime change, test-fixture rewrite, upstream change, or gitlink change is introduced.
- Remaining terminal subtraction was completed first across the reached active ordinary authority, commands, examples, supersession notes, and this plan. Historical execution bodies, operator-only Windows paths, representative fixtures, package leak needles, and the unrelated Live Smoke default remain classified rather than rewritten.
- Current-path strategy state: same open QA-completion packet, no independently applied counter increment, and `Reduction Check: not-triggered`; this correction changes only current authority/docs realization and adds no owner, lifecycle, synchronization, helper, fallback, limit, or alternate route.
- Independent discovery covered current parent/submodule topology, changed-gitlink blocking, storage alternatives, local authority lifecycle, divergence, cleanup, fresh-worktree initialization, network-push boundaries, and manual publication order.
- Admitted finding: one missing local upstream integration authority causes changed-gitlink closeout, cleanup, and fresh-worktree availability failures.
- Recommended reduction: one permanent bare repository plus one monotonic integration ref; reject bundles, patches, alternates-only durability, parent-object import, and retention-only workarounds.
- Independent implementation review covered bootstrap/start, closeout/graph, and cleanup/root seams, followed by cumulative targeted re-review. Its first complete adversarial QA review found the source/proof/documentation packet incomplete on final upstream merge authentication, production-entry rollback proof, cleanup negative proof, and documentation conformance; QA repaired that admitted packet in logical attempt 2. Targeted source/proof re-review of repair commit `ee6e41f834b400d7b14a77ed776b7b6f7765bce5` completed with no findings and complete closure for those seams, terminal subtraction, and owner validation adequacy. The targeted documentation/commit review found one stale future destructive instruction in the superseded fork-cleanup plan, repaired by `6bc9646e8bb84d34a29cde1d4e8972a719085fab`. Source/proof final review of inherited candidate `686642df31de1b4034b263bdf8d7d9611bb20358` then completed with no findings. Documentation remote-boundary barrier 1 found the root `AGENTS.md` bare-`push it` row materially different from the already repaired derivative wording; this docs-only successor closes that admitted root-first gap without changing source, tests, scripts, or proof mechanisms. Final whole-candidate coordinator review or acceptance is not claimed here.

### Parent Exact-Divergence Root-Cause Barrier And Repair

- Parent exact-divergence barrier 1 completed `materially-different`. For this invariant, strategy generation 2 is logical attempt 1, within-generation failures are `0`, and lifetime exact-divergence failures are `2`; QA applies no independent counter increment. This invariant-specific accounting does not rewrite the earlier local-authority review-wave chronology above.
- The selected causal signature moves parent pending-provenance consumption from immediate exact-merge authentication to successful closeout completion. The rejected same strategy was to retain early clearing and add another downstream guard.
- Stable baseline for this repair is `3b571bedefed7cca20a82eaa4b6d06c3454a42a5`; inherited frozen candidate is `6bc9646e8bb84d34a29cde1d4e8972a719085fab` with tree `769d43d4e4cb01926c86dde917c535d6cb7a77ba`, parent `ee6e41f834b400d7b14a77ed776b7b6f7765bce5`, and unchanged gitlink `66744099780f2a379219f23a4eb972e73a91a00f`.
- `WF-PARENT-RETRY-01` is repaired without a new state category, journal, protocol, recovery command, owner, closeout path, upstream pending provenance, or general history validator. Authentication leaves persistent `verified` and the complete pending pair unchanged while using authenticated `pending-dev` as the invocation frontier. The pair survives upstream refresh/integration, outgoing/final/stale checks, root preparation, parent fast-forward, root alignment, readiness, and all failures.
- When parent `dev_local` advances again, closeout first authenticates the old pair and then replaces both pending values through one lock-file-backed local-config transaction before preparing the next merge. A failed transaction leaves the old complete pair; the new task parent retains the old exact merge. Successful parent containment plus root readiness transactionally advances `verified` and clears both pending values.
- Existing direct FF/no-op behavior, upstream final-transition re-derivation/authentication, cleanup allocation-base semantics, common locking, exact-filesystem `local` transport, no-Internet boundary, terminal subtraction, and root recovery path remain the same.
- Reduction Check: `not-triggered`. The repair changes the selected pending-consumption lifecycle and its narrow pair transaction only; it adds no fallback, retry, alternate closeout, new owner, mutable upstream provenance, technical limit, or superseded machinery.

### Parent Retry Closure Matrix

| Required case | Final proof disposition |
| --- | --- |
| Exact parent merge, deterministic failure after authentication and before parent FF | Passed; persistent `verified`, pending task/dev, parent `dev_local`, and upstream authority remain unchanged. |
| Linear/rebased substitution after that failure | Passed; retry rejects the missing exact ordered merge before either authority advances. |
| Upstream authority advances, then parent pre-FF fails | Passed; upstream final tip remains durable, parent remains unmoved, pending remains complete, and substituted retry cannot advance either authority again. |
| Root preparation fails before parent FF | Passed; parent remains unmoved and pending remains complete. |
| Parent FF succeeds, root alignment fails | Passed; parent contains the exact task, pending remains, root mismatch is limited to `upstream/opencode`, and authenticated contained/no-op recovery consumes only after readiness. |
| Parent `dev_local` advances again | Passed; old pair authenticates, injected replacement failure preserves it, successful replacement records a complete new pair, and the second ordered merge closes successfully. |
| Newer-frontier substitution | Passed; wrong-order replacement retains the old exact merge but fails exact new-pair authentication before authority movement. |
| Successful normal FF and contained/no-op | Passed; both consume pending and advance `verified` only at completion. Existing direct FF remains covered by the broad harness. |

### Current Remote-Boundary Documentation Closure

- `DOCS-CURRENT-REMOTE-BOUNDARY` was first repaired in nine reached active ordinary statements across `docs/playbooks/agent-workflow-scripts.md` (intro and local-closeout rule), `docs/playbooks/codex-workflow.md`, `docs/playbooks/head-down-implementation-skill.md` (guardrail and reusable prompt), `docs/playbooks/implementation-gap-check-skill.md`, and the current correction notes in three workflow decisions.
- Documentation remote-boundary barrier 1 completed `materially-different`. For this invariant, documentation strategy generation 2 is logical attempt 1, within-generation failures are `0`, and lifetime remote-boundary failures are `2`; QA applies no independent counter increment. The selected route is **PATCH/ROOT-FIRST CLOSURE**, not the failed named derivative-list scan.
- Root cause: the derivative-first scan treated `AGENTS.md` as already closed because its global no-Internet rule was correct, but did not reconcile the root workflow-facts row. That row's unqualified “never execute a remote push” wording conflated prohibited Internet/network push with the required guarded exact-filesystem `local` push used by upstream-local closeout.
- Exact repair: the `AGENTS.md` bare-`push it` workflow-facts row now prohibits Internet/network push and implicit publication while stating that guarded exact-filesystem `local` upstream integration is part of authorized local closeout. The global boundary, local-closeout sequence, current-truth summary, and derivative playbooks retain the same semantics.
- Root-first direct semantic review traversed identity, acquisition, mutation, closeout, cleanup, and ownership wording from the current authority roots and reached workflow edges. Closure requires and achieved zero `active ordinary` unqualified remote-mutation/push prohibitions that conflict with exact filesystem `local`. Operator PowerShell publication/recovery text, explicitly superseded historical bodies, product/release-only language, and the closed historical fork-cleanup plan remain intact.

#### Root-First Current-Authority Graph Ledger

| Reached node/group | Classification | Disposition |
| --- | --- | --- |
| `AGENTS.md` | `active ordinary` plus explicit `active operator-only` boundary | Repaired the sole contradictory bare-`push it` row; global no-Internet rule, local sequence, and current truth agree. |
| `.github/copilot-instructions.md` | `active ordinary` routing only | Correctly routes back to `AGENTS.md`; no independent mutation route. |
| `docs/README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md` | `active ordinary` routing/truth, with operator-only references labeled | Exact-filesystem `local`, upstream-first/parent-second closeout, no-Internet boundary, and path roles agree. |
| `docs/decisions/README.md`, `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` | `active ordinary` plus `active operator-only` | Current route explicitly permits guarded filesystem-`local` fetch/push and reserves Internet publication/recovery for the operator. |
| `plans/README.md`, this active plan | `active ordinary` routing/execution evidence | Current route is the permanent local authority plan; root cause, barrier accounting, repair, proof, and coordinator-owned acceptance are reconciled here. |
| `docs/playbooks/docs-maintenance.md`, `agent-workflow-scripts.md`, `agent-dispatch-prompt-standard.md`, `codex-workflow.md`, `head-down-implementation-skill.md`, `implementation-gap-check-skill.md` | `active ordinary`, with named `active operator-only` PowerShell routes | Ordinary route consistently permits guarded exact-filesystem `local`; Internet/network mutation remains prohibited; operator routes are not ordinary alternates. |
| `docs/decisions/2026-04-23-remote-dev-and-root-fast-forward.md`, `2026-04-28-agent-workflow-scripts.md`, `2026-05-08-preflight-first-agent-workflow.md`, and `2026-04-23-worktree-branch-authority.md` | `explicitly historical/corrected` for `origin/dev` bodies | Current correction/supersession notes govern; retained bodies remain historical/operator context and do not authorize ordinary remote closeout. |
| `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` and `2026-04-28-upstream-submodule-task-branch-publication.md` | `active ordinary` local-completion rule plus explicitly operator-only/historical publication body | Current correction notes and quick rules select local upstream/parent closeout; retained PowerShell/publication procedure is operator-only. |
| Completion-integrity, proportional-review, manual-blocker/checkpoint, and out-of-repo decisions | `active ordinary` governance; remote wording is scoped | No unqualified prohibition conflicts with filesystem `local`; protected-root and explicit-closeout ownership remain preserved. |
| `plans/2026-08-23-upstream-fork-branch-cleanup-plan.md` | `explicitly historical/corrected` | Closed; preserves user-reported history, claims no fresh remote verification, and authorizes no deletion or cleanup. |
| Release/publication references outside the workflow graph | `product/release-only` or `unrelated` | Excluded from ordinary local-closeout authority; no repair required. |

### Current Path Authority Closure

| Reached node/group | Classification | Disposition |
| --- | --- | --- |
| `AGENTS.md`, `docs/architecture/current-state.md`, `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/codex-workflow.md` | `active ordinary` root/truth/commands | Replaced false root/worktree/platform/start/activation authority with verified `$HOME` paths; locked local-`dev_local` behavior is unchanged. |
| `docs/playbooks/agent-dispatch-prompt-standard.md`, `head-down-implementation-skill.md`, `implementation-gap-check-skill.md` | `active ordinary` reusable write prompts | Replaced the stale task-worktree parent while preserving exclusive-worktree, no-Internet, closeout, and handoff rules. |
| `docs/playbooks/csharp-lsp-broker.md` | `active ordinary` reusable command example | Replaced the user-specific stale worktree prefix with the existing `<task-worktree>` notation; broker behavior is unchanged. |
| `docs/decisions/2026-04-23-worktree-branch-authority.md`, `2026-04-27-no-out-of-repo-writes.md`, `2026-04-28-upstream-submodule-task-branch-publication.md` | `active ordinary` current statements plus historical bodies | Corrected current/supersession/rule statements or used `<task-worktree>` while preserving historical `origin/dev`, Windows, and operator publication bodies. |
| `docs/decisions/README.md`, `plans/README.md` | `active ordinary` routing | Current routes no longer treat the false-path migration record as authority; the 2026-08-22 decision and current root docs govern. |
| `plans/2026-05-15-wsl-agent-workflow-migration-plan.md` | `explicitly historical/corrected` | Added a narrow top correction rejecting its false path and unsupported user-request claim; preserved the body as historical execution evidence. |
| This active plan | `active ordinary` execution/proof ledger | Recorded provenance, subtraction-first repair, selected narrow realization, proof, blocker state, activation command, and no-operation boundaries. |
| Package leak needles, representative tests, operator-only Windows paths, historical plan evidence, and Live Smoke `/home/operator/source/repos/chat` default | `safety needle`, `test data`, `active operator-only`, `explicitly historical/corrected`, or `unrelated expansion` | Preserved and classified; none authorizes an ordinary agent root/worktree/start/activation route. |

## QA Evidence

- Earliest focused proof rerun after the current-path repair: `bash tests/AgentLocalWorkflow.Tests.sh --early-falsifier-only` passed the isolated offline B → U lifecycle (1 case).
- Parent retry lifetime proof rerun: `bash tests/AgentLocalWorkflow.Tests.sh --parent-retry-focused-only` passed 8 actual-Git cases/groups.
- Final-review focused proof rerun: `bash tests/AgentLocalWorkflow.Tests.sh --repair-focused-only` passed 18 actual-Git cases/groups: four production-entry allocation rollback/retention cases, seven accepted/adversarial final upstream transition shapes, and seven cleanup gate/preservation cases.
- Broad proof rerun: `bash tests/AgentLocalWorkflow.Tests.sh` passed 59 actual-Git cases/groups. It retains bootstrap, exact marker/type ownership, offline start, rollback-shape, local-only transport, FF/stale/missing/uncontained/divergence, upstream exact retry, root recovery, dual-cleanup, authority-preservation, operation/artifact, common-lock, and no-Internet coverage and includes all eight parent lifetime groups.
- `bash -n` and ShellCheck passed for all five production scripts plus the Bash harness.
- Static Bash/PowerShell operation-state agreement and PowerShell caller-safety checks passed inside the deterministic harness. WSL-native `pwsh` is absent, so `tests/WorkflowScripts.Tests.ps1` is `blocked`; Windows interop was not attempted.
- Root-first documentation proof passed after the current-path repair: the reached active ordinary authority/commands use verified `$HOME` parameters or existing reusable placeholders, with zero stale `/home/operator/source/repos` literals. Direct graph traversal still finds zero unqualified remote-mutation/push prohibitions conflicting with exact filesystem `local`; operator PowerShell and historical bodies remain classified rather than rewritten.
- Docs-only repair scope changes 15 current/historical-routing Markdown files relative to inherited candidate `faca194fb870111a2bd44eccfffb56f141bc47c6`; all scripts, tests, product/runtime/build/source files, and unchanged gitlink `66744099780f2a379219f23a4eb972e73a91a00f` remain identical.
- Documentation/diff/current-authority/terminal/network/conflict scans passed after path and routing repair; exact final commit/status/artifact integrity is recorded in the QA receipt.
- Product build, .NET fast/slow, runtime, sidecar, and UI tests are `not applicable`: no product/build/runtime/contracts/sample source changed.

## Validation Results

| Check | Result | Evidence |
| --- | --- | --- |
| Parent retry lifetime repairs | passed | 8 cases/groups on repaired tree |
| Final-review focused repairs | passed | 18 cases/groups on repaired tree |
| Earliest offline lifecycle | passed | 1 case on repaired tree |
| Full local workflow harness | passed | 59 cases/groups on repaired tree |
| Bash parser | passed | five production scripts plus harness |
| ShellCheck | passed | same six files |
| Static PowerShell agreement/safety | passed | deterministic source checks in full harness |
| Native `WorkflowScripts.Tests.ps1` | blocked | WSL-native `pwsh` absent; no installation or Windows interop |
| Root-first current-authority graph review | passed | root/sequence/path/truth agreement, reached-node classification, zero stale active ordinary `/home/operator/source/repos`, and zero conflicting active ordinary unqualified remote-push prohibitions |
| Documentation/diff/current-authority checks | passed | whitespace, Markdown conflict, targeted category scans, current/historical routing, plan ledger, terminal subtraction, status/diff/stat, and noise review |
| Product/build/runtime suites | not applicable | those surfaces are untouched |

## Done Ledger

- [x] User outcome, permanent location, and no-network-push boundary captured.
- [x] Current parent-only and changed-gitlink mechanisms mapped.
- [x] Storage alternatives reduced to one bare authority and one integration ref.
- [x] Upstream-first closeout, fresh-worktree, cleanup, and manual-publication order defined.
- [x] Minimal script/doc/test surfaces identified.
- [x] Earliest executable falsification proof defined.
- [x] Implementation completed by the write owner.
- [x] Initial hard-risk workflow review completed; its first complete adversarial QA review supplied the admitted repair packet.
- [x] Terminal subtraction completed before replacement.
- [x] Earliest offline lifecycle proof passed.
- [x] Final-transition authentication blocks reversed, wrong-parent, octopus, replacement, and hidden post-merge shapes before either authority advances while the exact prepared merge passes.
- [x] Production entry proves owned pre-registration and post-registration rollback plus fail-closed ambiguous/linked retention.
- [x] Cleanup negative actual-Git proof preserves task/registration/branch/provenance/artifacts/authority/unrelated registration across root-readiness, authority-shape, final/outgoing/HEAD-containment, and task-remote gates.
- [x] Broad deterministic workflow proof passed 59 cases/groups on the final source tree.
- [x] Syntax, ShellCheck, static PowerShell agreement, documentation, and final-diff validation completed.
- [x] QA logical attempt 2 canonical ledger reconciliation completed for the admitted repair packet.
- [x] Prior additive task-branch repair commits and inherited commit `0ddeac8d48e80ba5a56a33be22966fa7fec5836e` remain unamended.
- [x] Coordinator-requested targeted source/proof re-review completed with no findings.
- [x] Targeted documentation/commit review finding repaired: the superseded fork-cleanup plan records the user-reported final deletion state without fresh-verification claims or stale destructive next action.
- [x] Recorded exact-divergence barrier 1 as `materially-different`, strategy generation 2 logical attempt 1, within-generation failures `0`, lifetime exact-divergence failures `2`, with no QA counter increment.
- [x] Repaired `WF-PARENT-RETRY-01` by retaining authenticated parent pending provenance until closeout completion and transactionally replacing/consuming the existing pair.
- [x] Passed all eight parent retry/lifetime actual-Git closure groups, retained focused/early/full proof, parser, ShellCheck, and static PowerShell agreement/caller safety.
- [x] Repaired `DOCS-CURRENT-REMOTE-BOUNDARY` across all nine reached derivative active ordinary statements while preserving historical/operator-only PowerShell language.
- [x] Recorded documentation remote-boundary barrier 1 as `materially-different`, strategy generation 2 logical attempt 1, within-generation failures `0`, lifetime remote-boundary failures `2`, with no QA counter increment.
- [x] Applied the selected PATCH/ROOT-FIRST CLOSURE rather than repeating the failed named derivative-list scan.
- [x] Repaired the root `AGENTS.md` bare-`push it` row to prohibit Internet/network push and implicit publication while preserving guarded exact-filesystem `local` upstream integration as part of authorized local closeout.
- [x] Traversed and classified the finite current-authority graph by identity, acquisition, mutation, closeout, cleanup, and ownership; zero conflicting active ordinary unqualified remote-push prohibitions remain.
- [x] Preserved operator-owned PowerShell publication/recovery wording, explicitly historical/corrected bodies, product/release-only references, and the closed historical fork-cleanup plan.
- [x] Proved all scripts, tests, product/runtime/build/source files, and the gitlink are identical to inherited candidate `faca194fb870111a2bd44eccfffb56f141bc47c6`; only the 15 task-owned Markdown repair/routing files changed.
- [x] Reverified the complete terminal subtraction set as absent before and after repair.
- [x] Repaired `DOCS-CURRENT-PATH-AUTHORITY` across every reached current active ordinary authority/command while preserving historical/operator/test/leak-needle/Live-Smoke exclusions.
- [x] Added a narrow correction to the 2026-05-15 migration record and changed `plans/README.md` routing so that record cannot authorize its false path or user-request assertion.
- [x] Re-ran focused/full workflow proof, parser, ShellCheck, static PowerShell agreement/safety, root-first semantics, and docs validation on the repaired tree.
- [x] Preserved inherited additive commits without amendment; the containing current-path QA commit identity is recorded in the QA receipt because a commit cannot record its own hash.
- [ ] Final whole-candidate review and acceptance remain coordinator-owned and are not claimed by this plan.
- [ ] On a later explicit bare `push it`, the task is contained by local `dev_local` with no Internet mutation.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Permanent bare authority missing or malformed | Exact local upstream durability and later task initialization | Clean protected-root access plus the guarded bootstrap/repair command | QA may not activate or repair permanent authority from this task worktree | None; all ordinary routes fail closed | User selected protected-root operator activation after local integration | Contingency gate; not exercised against the real authority in QA | Operator runs the documented bootstrap after integration; retain state and repair only through that route if it blocks |
| Local authority unavailable or gitlink unreachable | Upstream-first closeout and dual-containment cleanup | Restored exact local authority/object reachability | Agent cannot manufacture missing durable history or substitute Internet publication | None; no GitHub fallback | No bypass confirmed; fail-closed behavior is selected | Contingency closeout/cleanup blocker | Retain task worktree and refs, then restore/repair the local authority before retrying |
| Upstream divergence | Exact task-first/authority-second history preservation | Human-authored merge resolution when Git reports conflicts | The helper prepares but does not own conflict intent or create the merge commit | None; rebase, squash, cherry-pick, replacement, octopus, reversed parents, and hidden post-merge finals are rejected | Exact ordered two-parent strategy selected | Supported guarded path | Resolve and commit the active upstream merge, update parent gitlink, revalidate, and retry |
| Parent divergence | Exact task-first/`dev_local`-second parent history preservation | Human-authored merge resolution when Git reports conflicts | The helper prepares but does not own conflict intent or create the merge commit | None; no history substitution | Exact ordered two-parent strategy selected | Supported guarded path | Resolve and commit the active parent merge, revalidate, and retry |
| Ordinary helper reaches a network/`origin` push path | No agent Internet mutation | Workflow repair and renewed deterministic proof | Agent authority categorically excludes Internet mutation | None | User explicitly selected no agent Internet mutation | Hard blocker if observed; not observed in final proof | Stop before ref mutation and repair the route/policy |
| Worktree parent deleted or damaged | Durability of unpublished local upstream history | Operator backup/manual publication or restoration source | Repository QA cannot recreate lost external durable state | None; no false durability claim | No backup bypass accepted | Residual local-durability limitation | Restore from an operator-owned source if available; otherwise report loss accurately |
| Protected-root local authority not yet activated | Future ordinary task start and local closeout | Operator runs `agent-bootstrap-local-upstream.sh` from the clean protected root after integration | This packet forbids protected-root mutation, activation, integration, and closeout | None; no Internet fallback | User explicitly assigned activation to the later operator step | Pending later operator step; outside current QA completion | After integration, run `bash scripts/agent-bootstrap-local-upstream.sh $HOME/source/repos/worktrees` from the clean protected root |
| Windows-native execution | Windows-only operator routes | Separate Windows-native operator context | WSL agents must not invoke Windows interop | None | WSL-only scope explicitly confirmed | Not applicable to this workflow repair | Use a separate operator context only if a later Windows route is requested |
| WSL-native `pwsh` absent | Native execution of `tests/WorkflowScripts.Tests.ps1` | An already-installed WSL-native `pwsh` | Installation and Windows interop are prohibited in this packet | None; static Bash/PowerShell agreement is supplemental proof, not a native-run claim | User instructed exact blocked status when native `pwsh` is absent | Blocked for the native PowerShell route; all assigned WSL Bash proof passed | Retain blocked status; an operator may run the script later in an authorized native PowerShell context |
| Final whole-candidate review/acceptance | Independent coordinator disposition after this additive QA handoff | Coordinator review of the final commit and receipt | This QA owner does not self-certify independent acceptance | None | User requested the final review after canonical QA receipt | Outside this plan's completion claim | Coordinator reviews the whole candidate; no new mutable docs loop is required by this plan |

## Expansion Options

- Optional later backup/export of the local bare authority is outside current scope.
- OS/network-level prevention of an intentionally explicit URL push is outside repository workflow enforcement; the user's GitHub `origin` remains available for manual use while ordinary agent policy/helpers categorically prohibit it.

## Terminal QA Handoff

The parent-retry lifetime, remote-boundary repair, current-path authority repair, terminal subtraction, inherited source/test proof, root-first current-authority closure, and assigned docs/static proof are complete for the additive task-branch candidate identified by the canonical QA receipt. Final whole-candidate disposition belongs to the coordinator rather than a mutable plan acceptance claim. The later activation command is `bash scripts/agent-bootstrap-local-upstream.sh $HOME/source/repos/worktrees`; QA did not run it, activate the authority, integrate, push, publish, align the protected root, or clean up.
