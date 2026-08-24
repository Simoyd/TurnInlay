# Local Upstream Integration Authority Plan

Status: **QA candidate complete; the requested targeted adversarial review wave is reconciled; final whole-candidate review and acceptance belong to the coordinator receipt and are not claimed by this plan**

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
- Independent implementation review covered bootstrap/start, closeout/graph, and cleanup/root seams, followed by cumulative targeted re-review. Its first complete adversarial QA review found the source/proof/documentation packet incomplete on final upstream merge authentication, production-entry rollback proof, cleanup negative proof, and documentation conformance; QA repaired that admitted packet in logical attempt 2. Targeted source/proof re-review of repair commit `ee6e41f834b400d7b14a77ed776b7b6f7765bce5` completed with no findings and complete closure for those seams, terminal subtraction, and owner validation adequacy. The targeted documentation/commit review found one stale future destructive instruction in the superseded fork-cleanup plan; this docs-only successor repairs that historical-plan closure gap without changing source or proof mechanisms. Final whole-candidate coordinator review or acceptance is not claimed here.

## QA Evidence

- Earliest focused proof: `bash tests/AgentLocalWorkflow.Tests.sh --early-falsifier-only` passed the isolated offline B → U lifecycle after the repair, with the final run completing in 2.05s.
- Final-review focused proof: `bash tests/AgentLocalWorkflow.Tests.sh --repair-focused-only` passed 18 actual-Git cases/groups in 19.64s: four production-entry allocation rollback/retention cases, seven accepted/adversarial final upstream transition shapes, and seven cleanup gate/preservation cases. Two fixture-only setup defects were repaired before the complete focused rerun passed.
- Broad proof: `bash tests/AgentLocalWorkflow.Tests.sh` passed 51 actual-Git cases/groups in 37.89s. It retains the prior bootstrap, exact marker/type ownership, offline start, rollback-shape, local-only transport, FF/stale/missing/uncontained/divergence, root recovery, dual-cleanup, authority-preservation, and operation/artifact coverage and adds the final-review repair groups above.
- `bash -n` and ShellCheck passed for all five production scripts plus the Bash harness.
- Static Bash/PowerShell operation-state agreement and PowerShell caller-safety checks passed inside the deterministic harness. WSL-native `pwsh` is absent, so `tests/WorkflowScripts.Tests.ps1` is `blocked`; Windows interop was not attempted.
- Source/proof validation through `ee6e41f834b400d7b14a77ed776b7b6f7765bce5` remains current because this successor changes only the two dated plans. For the docs-only successor, `git diff --check`, Markdown conflict scan, targeted stale/destructive wording scans across both plans and current routing, status/diff/stat, and secret-like/generated/noise/conflict review passed. No source test or workflow executable was rerun.
- Product build, .NET fast/slow, runtime, sidecar, and UI tests are `not applicable`: no product/build/runtime/contracts/sample source changed.

## Validation Results

| Check | Result | Evidence |
| --- | --- | --- |
| Final-review focused repairs | passed | 18 cases/groups; final run 19.64s |
| Earliest offline lifecycle | passed | 1 case; final run 2.05s |
| Full local workflow harness | passed | 51 cases/groups; final run 37.89s |
| Bash parser | passed | five production scripts plus harness |
| ShellCheck | passed | same six files |
| Static PowerShell agreement/safety | passed | deterministic source checks in full harness |
| Native `WorkflowScripts.Tests.ps1` | blocked | WSL-native `pwsh` absent; no installation or Windows interop |
| Documentation/diff/stale-wording checks | passed | docs-only successor whitespace, conflict, current-routing, stale/destructive wording, status/diff/stat, and noise review; source proof inherited from `ee6e41f834b400d7b14a77ed776b7b6f7765bce5` |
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
- [x] Broad deterministic workflow proof passed 51 cases/groups.
- [x] Syntax, ShellCheck, static PowerShell agreement, documentation, and final-diff validation completed.
- [x] QA logical attempt 2 canonical ledger reconciliation completed for the admitted repair packet.
- [x] One additive local task-branch repair commit contains the final source/test/doc/plan snapshot; its exact identity is recorded in the QA receipt, and inherited commit `0ddeac8d48e80ba5a56a33be22966fa7fec5836e` was not amended.
- [x] Coordinator-requested targeted source/proof re-review completed with no findings.
- [x] Targeted documentation/commit review finding repaired: the superseded fork-cleanup plan records the user-reported final deletion state without fresh-verification claims or stale destructive next action.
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
| Protected-root local authority not yet activated | Future ordinary task start and local closeout | Operator runs `agent-bootstrap-local-upstream.sh` from the clean protected root after integration | This packet forbids protected-root mutation, activation, integration, and closeout | None; no Internet fallback | User explicitly assigned activation to the later operator step | Pending later operator step; outside current QA completion | After integration, run the documented WSL bootstrap command from the clean protected root |
| Windows-native execution | Windows-only operator routes | Separate Windows-native operator context | WSL agents must not invoke Windows interop | None | WSL-only scope explicitly confirmed | Not applicable to this workflow repair | Use a separate operator context only if a later Windows route is requested |
| WSL-native `pwsh` absent | Native execution of `tests/WorkflowScripts.Tests.ps1` | An already-installed WSL-native `pwsh` | Installation and Windows interop are prohibited in this packet | None; static Bash/PowerShell agreement is supplemental proof, not a native-run claim | User instructed exact blocked status when native `pwsh` is absent | Blocked for the native PowerShell route; all assigned WSL Bash proof passed | Retain blocked status; an operator may run the script later in an authorized native PowerShell context |

## Expansion Options

- Optional later backup/export of the local bare authority is outside current scope.
- OS/network-level prevention of an intentionally explicit URL push is outside repository workflow enforcement; the user's GitHub `origin` remains available for manual use while ordinary agent policy/helpers categorically prohibit it.

## Terminal QA Handoff

The QA candidate and requested targeted review wave are complete. Final whole-candidate disposition belongs to the coordinator receipt rather than a mutable plan acceptance claim. After later local integration, the operator activates the real protected-root authority with `bash scripts/agent-bootstrap-local-upstream.sh /home/operator/source/repos/worktrees`; QA did not run that command here.
