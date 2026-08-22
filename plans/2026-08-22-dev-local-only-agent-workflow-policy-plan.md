# Dev-Local-Only Agent Workflow Policy Plan

**Status:** Implemented, validated, and independently reviewed; local task-branch handoff ready
**Date:** 2026-08-22
**Outcome:** Replace remote-backed agent integration with a strictly local workflow: every task worktree starts from local `dev_local`, every completed task integrates only into local `dev_local`, the protected root fast-forwards to `dev_local` after successful local integration, and agents never contact or mutate any Git remote.

## Decisions for Review

- “Push it” becomes a compatibility phrase for **local closeout into `dev_local`**. Agents never execute `git push`; `dev_local`, `ai/*`, upstream `avalonia/*`, tags, releases, and every other ref remain local-only.
- “Do not touch a remote” means zero agent-initiated remote contact, not only zero mutation. Fetch, pull, push, `ls-remote`, remote update/prune, remote branch/tag/release/API operations, remote CI dispatch, network submodule initialization, and repository-backed dependency acquisition are prohibited. Existing remote-tracking refs are inert local evidence and never an authority.
- Because arbitrary shell/interpreter execution can bypass lexical permission rules, Git hooks, and Git configuration, project `opencode.json` denies Bash, LSP, and web retrieval and explicitly loads a deny-only guard outside `.opencode` auto-discovery. The guard prevents per-agent permission overrides from reopening those tools but exposes no custom execution route. The no-egress launcher remains native/operator proof tooling and is not a project permission exception.
- Local `dev_local` is checked out in the protected root. Therefore the protected-root `git merge --ff-only <final-task-tip>` is the atomic operation that advances `dev_local`; moving `refs/heads/dev_local` elsewhere and trying to synchronize the root later is prohibited because it would desynchronize the checked-out root index/worktree.
- Divergence is resolved only in the task worktree by merging the latest local `dev_local` into the task branch with a real two-parent merge, validating that result, and then retrying the protected-root fast-forward. Rebase, squash, cherry-pick, manual replay, reset, and force-update remain prohibited.
- Upstream-changing closeout is disabled until a canonical local object/ref owner proves that the selected submodule commit survives task-worktree cleanup and is available to protected-root alignment without fetch. The safe interim behavior is to retain the task worktree and block that closeout path, not to publish or copy Git objects manually.

## Blockers

- OpenCode restart remains the operator activation step for the changed project configuration. After restart, executable agent work is intentionally blocked until a separately requested structured execution tool exists. Canonical upstream-object retention remains a fail-closed changed-gitlink limitation.

## User Outcome And Constraints

- `dev_local` is the sole integration branch and remains local-only.
- New agent task worktrees and `ai/*` branches are cut from the current local `dev_local` tip, never from `origin/dev` or any other remote ref.
- Task closeout integrates the task branch into local `dev_local` using ancestry-preserving fast-forward or two-parent merge semantics as applicable.
- After successful local integration, the protected root remains on `dev_local` and is fast-forwarded to the integrated tip when its cleanliness and ancestry safety gates pass.
- No agent operation may contact or modify a Git remote under any circumstances; there is no publication route, remote closeout route, remote submodule publication route, or “push it” exception.
- The policy must fail closed at the earliest enforceable command/permission boundary and remain backed by deterministic repository checks.
- All implementation changes stay inside this repository checkout and its own Git metadata. Global OpenCode configuration, installed global agents/skills/plugins, home-profile files, shell profiles, credentials, system packages, firewall/network-namespace/cgroup policy, sibling repositories, and other external paths are not modified.

## Scope

- Current workflow authority and routing: `AGENTS.md`, current decisions/playbooks/indexes, current agent-dispatch templates, and the repository-specific override of generic `worktree-flow` remote defaults.
- OpenCode project configuration and a deny-first execution surface that exposes no arbitrary unsandboxed shell or remote-capable web/repository tool.
- Worktree allocation, task commits, local integration, protected-root advancement, cleanup/recovery, and branch deletion.
- Upstream/submodule local commit ownership, gitlink durability, and protected-root alignment.
- Local Git metadata hardening: `dev_local` has no upstream; agent checkouts have no usable configured network remote; stale remote-tracking refs are non-authoritative and need not be destructively deleted.
- Deterministic machine-readable configuration, command-guard, local Git topology, script, and application tests that perform no remote operation, including no `file://` remote fixture.

## Exclusions

- Product/runtime/control behavior under `src/`, samples, and ordinary application tests.
- Any actual remote access, remote mutation, publication, fetch, push, or remote-state validation during implementation or proof.
- Rewriting historical plans; historical records receive supersession routing only where current readers could mistake them for authority.
- Designing, retaining, or documenting a human publication route. Operator-owned release/CI history may remain descriptive, but no agent procedure may invoke it.
- Global changes to the reusable installed `worktree-flow` skill for unrelated repositories; OpenCodeAvalonia supplies an explicit stricter repository override.
- Any change under `~/.config/opencode`, the installed sidecar/global OpenCode configuration tree, or another user/system configuration location. OpenCode enforcement is project-local through this repository's `opencode.json` only.

## Applicable Repository Authority

- At task start, `AGENTS.md` declared `worktreeAllocationModel: dynamic-task-worktrees`, remote `origin/dev` integration authority, remote push closeout, upstream publication, and protected-root fast-forward after remote containment. Those rules were the primary replacement target.
- `plans/README.md` routes current workflow authority and warns that historical plans are not authority.
- `worktree-flow` currently assumes remote-backed dynamic allocation and merge/push closeout. `AGENTS.md` outranks those generic defaults for this repository and must state the complete local override so no remote fallback remains callable.
- Repository validation policy permits deterministic checks for machine-readable permissions, scripts, and configuration, but prohibits LLM-judged workflow tests and subjective Markdown wording tests.
- This change materially affects publication/outgoing-history and protected-root/worktree authority. The repository-required comprehensive read-only review completed under receipt `review-cc216227e514`; its admitted findings are synthesized below.

## Locked Baseline And Acceptance

- `DL-1`: every parent task worktree and `ai/*` branch starts at the exact local `dev_local` tip observed under the local integration lock; no remote freshness claim exists.
- `DL-2`: closeout prepares history in the task worktree and advances the clean protected root, already on `dev_local`, by fast-forward only; local `dev_local` contains the final task tip afterward.
- `DL-3`: no agent tool, helper, build, test, package manager, submodule route, child process, or delegated task contacts a Git remote or repository API.
- `DL-4`: `dev_local` has no upstream and is never pushed; no user phrase or helper parameter creates an exception.
- `DL-5`: every `upstream/opencode` gitlink integrated into `dev_local` remains reachable from a durable local ref/object owner and can align the root with `--no-fetch` after task cleanup.
- `DL-6`: enforcement and workflow behavior have deterministic no-network proof; absent proof fails closed rather than falling back to network.
- Retained invariants: dynamic exclusive task worktrees, short `ai/<slug>` branches, local committed handoff, real two-parent merges on divergence, no protected-root edits beyond guarded integration/alignment, validation after the final integration point, artifact classification, and completion-integrity reporting.

## End-To-End Mechanism

1. **Deny-first execution owner.** Repository `opencode.json` denies Bash, LSP, and remote-capable web/search tools. It explicitly loads one deny-only guard from `tools/OpenCodeAvalonia.OpenCodePolicy`, outside `.opencode` auto-discovery, to enforce those denials after per-agent permission resolution. The guard exposes no custom tool. The plan does not change global OpenCode configuration or host policy. `agent-local-exec.sh`, neutralized repo-local Git remotes, and helper verb allowlists remain native/operator defense-in-depth only. Project config changes require a full OpenCode restart before they are active.
2. **Local metadata preflight.** Before allocation or closeout, require the protected root at its exact configured path, clean and on `dev_local`; require `dev_local` to exist with no upstream; reject any usable network remote configuration in the parent or canonical upstream store. Do not delete stale remote-tracking refs merely to satisfy policy; reject any use of them as an input.
3. **Task allocation.** Under one repository-common no-wait integration/allocation lock, record the exact `dev_local` SHA and create `ai/<slug>` plus its worktree from that SHA. No fetch, branch collision query against a remote, or fallback baseline exists. Lock contention or an unowned/stale lock blocks for operator resolution; there is no timeout, retry, or automatic reclamation policy.
4. **Task preparation.** Implementation stays in the exclusive task worktree and commits locally. At closeout, compare task `HEAD` and current local `dev_local` in both ancestry directions. Equal or already-contained tips are local no-ops. If `dev_local` is an ancestor of task `HEAD`, the task is ready for root advancement. True divergence is merged inside the task branch with `git merge --no-ff dev_local`, preserving the recorded task tip then integration tip as the exact parents; conflicts are resolved and validation reruns there.
5. **Atomic integration/root advancement.** Acquire the same no-wait integration lock, recheck root branch/cleanliness, task cleanliness/conflicts/validation, `dev_local` ancestry, and every outgoing commit tree for an `upstream/opencode` gitlink change. From the protected root, run only `git merge --ff-only <final-task-tip>`. This single operation advances both checked-out root state and local `dev_local`. On any mismatch, release the lock and block without switching, resetting, cleaning, rebasing, merging with conflicts, or updating refs out of band.
6. **Upstream fail-closed limitation.** Any outgoing-history gitlink change, including a change later restored at the endpoint, blocks closeout. Retain the full task worktree until canonical local object/ref ownership is separately implemented and proven.
7. **Cleanup.** After local `dev_local` containment, require the exact registered task worktree/branch pair, clean task state, no initialized submodule, and no ignored artifact. Delete only that worktree and branch under the shared lock. Unknown or ignored content blocks rather than being deleted.

## Admitted Hard-Risk Findings

- `HR-01` (P1): current allocation, closeout, recovery, upstream, cleanup, and workflow-test routes actively contact or mutate remotes. Disposition: delete publication machinery and replace remote predicates with local `dev_local` predicates; no dormant compatibility path.
- `HR-02` (P1): repository prose, wildcard permissions, plugins, Git environment/config, hooks, and helper wrappers cannot guarantee zero contact while arbitrary execution remains. Disposition: deny arbitrary execution in project configuration; expose only a repository-owned execution route when an existing host capability proves no-egress child-process isolation. No global/host modification is authorized, and implementation cannot claim executable completion without exact-host proof.
- `HR-03` (P1): moving `dev_local` outside the root while it is checked out would desynchronize protected-root state. Disposition: protected-root fast-forward is the integration transaction.
- `HR-04` (P1): parent `dev_local` containment does not preserve a commit stored only in a task-specific submodule Git directory. Disposition: canonical local object/ref ownership, with upstream-changing closeout blocked until executable proof passes.

## Affected Surfaces

- **Primary authority/config:** `AGENTS.md`, repository `opencode.json`, the deny-only guard under `tools/OpenCodeAvalonia.OpenCodePolicy`, and the repository-owned no-egress native/operator wrapper. No global OpenCode or host configuration path is in scope.
- **Durable routing:** a new `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`; `docs/decisions/README.md`; `docs/README.md`; `docs/architecture/current-state.md`; `docs/architecture/repo-map.md`; `plans/README.md`.
- **Current procedures/templates:** `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/test-selection.md`, `docs/playbooks/codex-workflow.md`, `docs/playbooks/agent-dispatch-prompt-standard.md`, `docs/playbooks/head-down-implementation-skill.md`, `docs/playbooks/implementation-gap-check-skill.md`, and directly reached current workflow wording elsewhere.
- **Executable workflow:** replace or delete remote behavior in `scripts/agent-start-task-worktree.ps1`, `agent-merge-to-dev*.ps1`, `agent-recover-merge-closeout.ps1`, `agent-opencode-submodule.ps1`, and remote/publication sections of `agent-workflow-common.ps1`; retain local commit behavior in `agent-commit-task.ps1`. Add a WSL-native local start/closeout route rather than keeping remote scripts as aliases.
- **Deterministic policy proof:** replace remote/publication fixtures in `tests/WorkflowScripts.Tests.ps1`; update `tests/TestRouteScripts.Tests.sh` and `tests/OpenCodeAvalonia.Runtime.Tests/RepositoryPolicyTests.cs`.
- **Superseded decisions:** add top-level supersession notes and index routing rather than rewriting history in `2026-04-23-remote-dev-and-root-fast-forward.md`, `2026-04-23-worktree-branch-authority.md`, `2026-04-24-upstream-opencode-update-workspace-policy.md`, `2026-04-28-upstream-submodule-task-branch-publication.md`, `2026-04-28-agent-workflow-scripts.md`, and `2026-05-08-preflight-first-agent-workflow.md`.
- `.gitmodules`, operator-owned manual CI/release docs, repository URLs used only as provenance text, and historical plans may remain, provided current agent execution fails before consuming them and indexes clearly route around obsolete publication instructions.

## Implementation Sequence And Proof Gates

1. **Install repository-local deny-first policy.** Add the new decision and `AGENTS.md` non-negotiables; set this repository's `opencode.json` to deny Bash, LSP, and web retrieval. Explicitly load a deny-only guard outside `.opencode` auto-discovery; do not expose a shell prefix exception or custom tool. Validate project config against the installed OpenCode version, then quit and restart OpenCode.
2. **Native/operator wrapper falsifier.** Prove the retained no-egress wrapper permits loopback/local commands and blocks external routes. This does not expose the wrapper to OpenCode.
3. **Replace allocation/integration.** Implement the common no-wait local lock, exact-`dev_local` allocation, ancestry classification, divergence preparation, and atomic protected-root fast-forward. Delete fetch/push/live-remote branches rather than retaining disabled modes. The earliest workflow falsifier is two task branches from one base: first closeout advances root; second closeout fails stale, merges latest `dev_local` with exact two parents, validates, then fast-forwards root.
4. **Keep upstream closeout disabled.** Reject a gitlink change in any outgoing commit tree, including change-then-restore history. Canonical upstream retention is not implemented in the narrowed scope.
5. **Reconcile cleanup/recovery.** Replace every remote containment/recoverability predicate with local `dev_local` containment plus canonical upstream retention. Preserve ownership, root cleanliness, exact-path artifact classification/deletion, branch deletion, and force-removal limits; remove publication recovery entirely.
6. **Update current authority.** Route all current docs/templates/indexes to the new decision, add concise supersession notes to hazardous prior decisions, and leave historical plans as evidence. Remove language suggesting credentials/network/publication are later agent concerns; for agents they are permanently out of scope.
7. **QA and hard-risk re-review.** Run the deterministic proof set below on the exact final tree, then obtain targeted independent read-only review of enforcement fail-closed behavior, protected-root integration/locking, and upstream object retention. Repair through additive commits only; do not weaken zero-contact acceptance to make tests pass.

## Deterministic Validation Plan

- **OpenCode/config:** merged-config inspection proves Bash, LSP, and remote-capable web tools denied, with the explicit deny-only guard loaded and no custom executor. Restart remains an operator action. No LLM-response or subjective Markdown tests.
- **Isolation:** loopback-positive/external-negative native/operator wrapper fixture; project permissions do not expose that wrapper to OpenCode.
- **Local Git workflow:** temporary repositories with no remotes; equal, already-contained, task-ahead, divergence with exact parents, stale expected tip, competing closeouts, dirty/wrong-branch root, lock contention, cleanup containment, recovery, and branch deletion.
- **Metadata:** `dev_local` exists, has no upstream, protected root is clean/on `dev_local`, no agent checkout has a usable network remote, and no helper reads `refs/remotes/*` as authority.
- **Upstream:** changed-gitlink closeout blocks before integration until canonical-store retention is implemented and proven.
- **Repository suites:** run updated workflow/config/route/policy tests, `git diff --check`, conflict-marker and targeted current-authority stale-wording scans. Run the canonical fast suite and matching slow risk routes only when their dependencies are already local; otherwise report `blocked`, never download.
- **No remote proof caveat:** tests may create ordinary local repositories and worktrees but must not configure or contact a Git remote, including a local `file://` remote fixture.

## Flat Done Ledger

- [done] Captured the requested local-only integration outcome and zero-remote-contact constraint.
- [done] Selected this file as the sole active plan artifact for the task.
- [done] Inventoried current authority, OpenCode configuration, workflow helpers/tests, and same-mechanism remote siblings.
- [done] Selected complete OpenCode Bash/LSP/web denial because the narrowed scope excludes the structured tool required for safe executable access.
- [done] Mapped local allocation, divergence handling, atomic protected-root integration, cleanup/recovery, and upstream local-object retention end to end.
- [done] Synthesized repository-required comprehensive hard-risk review findings `HR-01` through `HR-04`.
- [done] Reconciled the plan against the user request, authority, same-mechanism siblings, deterministic proof, and no-speculative-compatibility constraint.
- [done] Removed the remote-capable PowerShell workflow stack and remote-fixture test.
- [done] Added project-local OpenCode deny rules, moved enforcement outside `.opencode` auto-discovery as a deny-only explicit guard, retained the no-egress native/operator wrapper, and removed the unsafe shell-prefix exception.
- [done] Added local `dev_local` allocation, closeout, lock, and conservative cleanup helpers.
- [done] Reconciled current policy/docs/test surfaces and removed current remote-backed routing.
- [done] Validated project OpenCode config loading, local-only shell syntax/workflow, test-route scripts, and the canonical fast suite inside the no-egress executor.
- [done] Froze provisional implementation commit `8e5c5b90e56314e018882147592ea75526768975` and completed targeted hard-risk review.
- [done] Reverted the out-of-scope SidecarEnsure production/test/slow-route expansion.
- [done] Remediated plugin/LSP and Bash-prefix findings by disabling Bash/LSP and deleting the project plugin.
- [done] Added outgoing-history gitlink rejection plus exact cleanup worktree/branch and ignored-artifact guards with deterministic fixtures.
- [done] Ran the final canonical fast suite on the narrowed candidate: 2,582 passed, 8 expected platform skips, 0 failures.
- [done] Froze remediation commit `0f498649efdf9d05ef37e05ca826a81322271c99` and completed targeted review `review-67f6a9ebdd05`; accepted two focused proof findings.
- [done] Added executable deny-hook proof plus uncontained/initialized-submodule cleanup fixtures and ran affected validation successfully.
- [done] Created additive proof commit `72ac93ee98fdca2d6d7cf979a925627d6cd269e0`; targeted re-review `review-bc28a388d181` accepted one shadowed-fixture finding.
- [done] Made the initialized-submodule fixture assert its dedicated guard and reran the workflow harness successfully.
- [done] Committed final proof correction `70f46883e9d1efd65809541a0a401c244b73eb9a`; targeted re-review `review-d10215c73830` verified `RR-01` clean with no findings.

## Manual Blocker And Bypass Ledger

| Item | State | Bypass | Completion effect |
| --- | --- | --- | --- |
| OpenCode project configuration not restarted | operator activation gate | none | Current process is not activation proof; restart is mandatory before relying on Bash/LSP denial |
| No structured OpenCode execution tool in narrowed scope | accepted fail-closed limitation | none | Restarted OpenCode sessions cannot perform command-dependent write/validation/commit work |
| Canonical upstream object/ref topology unproven | accepted fail-closed limitation | retain task worktree only; no changed-gitlink closeout | Blocks upstream-changing integration/cleanup, not independent parent work |
| Dependency/submodule/package input absent locally | environment gate | none; no network acquisition | Affected build/test/sidecar proof is `blocked` |
| Remote access during implementation or validation | prohibited | none | Any attempted contact is a policy failure; remote state can never satisfy proof |
| Human publication workflow | out of scope | none | Does not block local-only agent integration |
| Global OpenCode/host configuration change | prohibited | none | Never perform it; project-local deny mode remains the safe result |
| Project plugin bootstrap and unsandboxed LSP startup | resolved | none | Auto-discovered plugin deleted; explicit deny-only guard moved outside `.opencode`; LSP disabled in project config |
| Bash prefix exception permits outer-shell composition | resolved | none | Bash denied entirely; no prefix exception or custom tool remains |
| Endpoint-only gitlink comparison | resolved | none | Every outgoing commit tree is checked against the `dev_local` gitlink |
| Cleanup lacks exact worktree/branch binding and ignored-artifact classification | resolved | none | Exact registered pair required; ignored artifacts block cleanup |
| Deny hook behavior and absence of custom tools lack executable proof | resolved | none | Node harness invokes four denied tools, permits `read`, and verifies no custom `tool` export |
| Uncontained and initialized-submodule cleanup guards lack deterministic fixtures | resolved | none | No-remote fixtures prove rejection with retained worktrees/branches and unchanged `dev_local` |
| Initialized-submodule fixture can be rejected by the later ignored-artifact guard | resolved | none | Fixture asserts the dedicated error plus retained worktree/branch and unchanged `dev_local` |

## Validation Evidence

- `passed`: sanitized `opencode debug config` inside `agent-local-exec.sh`; project configuration loaded with Bash/web/LSP denied, the explicit deny-only guard present, and no global configuration read.
- `passed`: shell syntax plus `tests/AgentLocalWorkflow.Tests.sh`; local allocation/closeout, outgoing-history gitlink rejection, cleanup identity/artifact guards, and loopback-only namespace proof.
- `passed`: focused `RepositoryPolicyTests`; 3 passed with expected NU1900 warnings because the no-egress namespace made vulnerability-feed access unavailable.
- `passed`: final canonical fast suite inside `agent-local-exec.sh`; 2,582 passed, 8 expected platform skips, 0 failures, with expected NU1900 warnings because the no-egress namespace made vulnerability-feed access unavailable.
- `passed`: updated `tests/AgentLocalWorkflow.Tests.sh`, including deny-hook invocation and uncontained/initialized-submodule cleanup rejection.
- `passed`: standalone `node --experimental-strip-types tests/OpenCodePolicy.Tests.mjs`.
- `passed`: focused `RepositoryPolicyTests` after proof repair; 3 passed.
- `passed`: final `tests/AgentLocalWorkflow.Tests.sh` after guard-specific initialized-submodule assertion.
- `passed`: final targeted re-review `review-d10215c73830`; no findings within `RR-01` coverage.
- `passed`: final diff/agreement checks and unresolved-conflict scan.

## Expansion Options

- A separately requested operator publication process may exist outside agent authority, but it must not be callable, documented as an agent fallback, or required for local completion.
- A separately requested structured argv execution tool could restore command-capable OpenCode write sessions without reopening arbitrary shell composition. Until promoted, Bash/LSP remain denied.

## Next Primary-Agent Action

Preserve the local task-branch handoff. Do not integrate into `dev_local`, clean up the worktree, or contact a remote without a separate authorized local-closeout request. Quit and restart OpenCode before relying on the changed project configuration.

## Prior Review Handoff

- Review receipts: `review-dbfa8cf2631e` (execution boundary) and `review-6821b3d042a1` (comprehensive integration/offline lifecycle).
- Provisional candidate: commit `8e5c5b90e56314e018882147592ea75526768975` on `ai/post-closeout-summary`; narrowed remediation is currently uncommitted.
- Passed proof: project config load; local workflow/no-egress fixture; route-script fixture; canonical fast suite (2,583 passed, 8 platform skips).
- Remote state: no remote operation was run. Repo-local `remote.origin` configuration was removed; stale remote-tracking refs were not used as authority.
- Completion state: accepted findings are remediated in the working tree; final validation, remediation commit, and targeted re-review remain.

## Scope Clarification Handoff

- Intended scope is limited to repository workflow policy/docs, project-local OpenCode configuration, and the local `dev_local` worktree/integration workflow.
- SidecarEnsure production changes, SidecarEnsure-focused test changes, and slow-route offline behavior were unnecessary scope expansion and are reverted.
- A custom structured execution tool was review-proposed only and is not implemented; Bash/LSP are denied instead.
- Keep only review repairs that directly protect the project configuration or local `dev_local` allocation/integration/cleanup mechanics.
- `dev_local` has not been advanced. The provisional implementation and both status commits remain only on `ai/post-closeout-summary`.
- Next action: finish validation, commit the narrowed candidate, and complete targeted re-review without remote contact.
