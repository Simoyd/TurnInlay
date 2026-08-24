# Local Upstream Integration Authority Plan

Status: **QA complete; local task handoff committed by this candidate**

## Decisions for Review

- **Selected:** create one permanent bare OpenCode repository at `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git`.
- **Selected:** use `refs/heads/dev_local` as the sole local upstream integration ref, matching the parent repository; it has no upstream and is never an Internet publication ref.
- **Selected:** bare `push it` performs upstream-local integration first and parent-local integration second, with no Internet mutation.
- **Selected:** in every initialized `upstream/opencode` checkout, keep `origin` pointed at `https://github.com/Simoyd/opencode.git` and name the permanent local bare repository remote `local`; ordinary agent helpers may mutate only exact `local` and must never push `origin`.
- **Outstanding decisions:** none. The user selected a permanent, non-agent-reserved repository under the existing worktree parent.

## Blockers

- **None for implementation or QA.** Protected-root activation remains a later operator step after local integration and is not a QA bypass.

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

- Independent discovery covered current parent/submodule topology, changed-gitlink blocking, storage alternatives, local authority lifecycle, divergence, cleanup, fresh-worktree initialization, network-push boundaries, and manual publication order.
- Admitted finding: one missing local upstream integration authority causes changed-gitlink closeout, cleanup, and fresh-worktree availability failures.
- Recommended reduction: one permanent bare repository plus one monotonic integration ref; reject bundles, patches, alternates-only durability, parent-object import, and retention-only workarounds.
- Independent implementation review covered bootstrap/start, closeout/graph, and cleanup/root seams, followed by cumulative targeted re-review. The final marker-byte and registered-rollback-shape repairs received a no-finding targeted synthesis; no review task/session identifiers are retained here.

## QA Evidence

- Earliest focused proof: `bash tests/AgentLocalWorkflow.Tests.sh --early-falsifier-only` passed the isolated offline B → U lifecycle after one harness-only invocation-context repair.
- Broad proof: `bash tests/AgentLocalWorkflow.Tests.sh` passed 33 actual-Git cases/groups covering bootstrap, exact marker/type ownership, offline start, partial/exact rollback, registered `.git` shapes, local-only transport, FF/stale/missing/divergent integration, ordered merge parents, all-outgoing containment, root recovery, dual cleanup containment/task locality, permanent-authority preservation, and operation/artifact safety.
- Final focused proof passed again in 2.09s; final broad proof passed 33 cases/groups in 18.13s.
- `bash -n` and ShellCheck passed for all five production scripts plus the Bash harness after five harness-only ShellCheck repairs.
- Static Bash/PowerShell operation-state agreement and PowerShell caller-safety checks passed inside the deterministic harness. WSL-native `pwsh` is absent, so `tests/WorkflowScripts.Tests.ps1` is `blocked`; Windows interop was not attempted.
- `git diff --check`, Markdown conflict scan, terminal-subtraction/current-authority/network-route scans, changed-gitlink inspection, and complete task diff/status inspection passed. Intentional old wording remains only in historical plans or Windows/operator-only records.
- Product build, .NET fast/slow, runtime, sidecar, and UI tests are `not applicable`: no product/build/runtime/contracts/sample source changed.

## Validation Results

| Check | Result | Evidence |
| --- | --- | --- |
| Earliest offline lifecycle | passed | 1 case; final run 2.09s |
| Full local workflow harness | passed | 33 cases/groups; final run 18.13s |
| Bash parser | passed | five production scripts plus harness |
| ShellCheck | passed | same six files |
| Static PowerShell agreement/safety | passed | deterministic source checks in full harness |
| Native `WorkflowScripts.Tests.ps1` | blocked | WSL-native `pwsh` absent; no installation or Windows interop |
| Documentation/diff/stale-wording checks | passed | current-authority, terminal-subtraction, conflict, whitespace, and route scans |
| Product/build/runtime suites | not applicable | those surfaces are untouched |

## Done Ledger

- [x] User outcome, permanent location, and no-network-push boundary captured.
- [x] Current parent-only and changed-gitlink mechanisms mapped.
- [x] Storage alternatives reduced to one bare authority and one integration ref.
- [x] Upstream-first closeout, fresh-worktree, cleanup, and manual-publication order defined.
- [x] Minimal script/doc/test surfaces identified.
- [x] Earliest executable falsification proof defined.
- [x] Implementation completed by the write owner.
- [x] Hard-risk workflow review completed with final no-finding targeted synthesis.
- [x] Terminal subtraction completed before replacement.
- [x] Earliest offline lifecycle proof passed.
- [x] Broad deterministic workflow proof passed 33 cases/groups.
- [x] Syntax, ShellCheck, static PowerShell agreement, documentation, and final-diff validation completed.
- [x] QA canonical ledger reconciliation completed.
- [x] Local task-branch commit completed by the final QA handoff candidate.
- [ ] On a later explicit bare `push it`, the task is contained by local `dev_local` with no Internet mutation.

## Manual Blocker And Bypass Ledger

| Item | Status | Required handling | Bypass |
| --- | --- | --- | --- |
| Permanent bare authority missing or malformed | Implementation-time gate | Bootstrap/repair only through the guarded exact-path helper | None |
| Local authority unavailable or gitlink unreachable | Closeout blocker | Retain task worktree and refs; repair local authority | No GitHub publication fallback |
| Upstream divergence | Supported guarded path | Real two-parent merge in upstream task branch, parent gitlink update, revalidation | No rebase/squash/cherry-pick |
| Parent divergence | Supported existing path | Real two-parent merge in parent task branch and revalidation | No history substitution |
| Ordinary helper reaches a network/`origin` push path | Hard blocker | Stop before any ref mutation and repair the helper/policy | None |
| Worktree parent deleted/damaged | Local durability loss | Restore from manual publication/backup if available | No false durability claim |
| Protected-root local authority not yet activated | Post-integration operator step | User runs the documented WSL bootstrap command; future task startup then configures task submodules automatically | No Internet publication fallback |
| Windows-native execution | Not applicable | WSL-native shell workflow only | No Windows interop |
| WSL-native `pwsh` absent | Optional native PowerShell route blocked | Static PowerShell agreement/safety checks passed; retain exact blocked result | No install and no Windows interop |

## Expansion Options

- Optional later backup/export of the local bare authority is outside current scope.
- OS/network-level prevention of an intentionally explicit URL push is outside repository workflow enforcement; the user's GitHub `origin` remains available for manual use while ordinary agent policy/helpers categorically prohibit it.

## Immediate Next Action

Coordinator requests adversarial QA review of the committed candidate. After later local integration, the operator activates the real protected-root authority with `bash scripts/agent-bootstrap-local-upstream.sh /home/operator/source/repos/worktrees`; QA did not run that command here.
