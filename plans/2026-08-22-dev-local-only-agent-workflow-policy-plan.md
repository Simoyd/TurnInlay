# Dev-Local-Only Agent Workflow Policy Plan

**Status:** Paused for scope correction; narrowed handoff recorded
**Date:** 2026-08-22
**Outcome:** Replace remote-backed agent integration with a strictly local workflow: every task worktree starts from local `dev_local`, every completed task integrates only into local `dev_local`, the protected root fast-forwards to `dev_local` after successful local integration, and agents never contact or mutate any Git remote.

## Decisions for Review

- “Push it” becomes a compatibility phrase for **local closeout into `dev_local`**. Agents never execute `git push`; `dev_local`, `ai/*`, upstream `avalonia/*`, tags, releases, and every other ref remain local-only.
- “Do not touch a remote” means zero agent-initiated remote contact, not only zero mutation. Fetch, pull, push, `ls-remote`, remote update/prune, remote branch/tag/release/API operations, remote CI dispatch, network submodule initialization, and repository-backed dependency acquisition are prohibited. Existing remote-tracking refs are inert local evidence and never an authority.
- Because arbitrary shell/interpreter execution can bypass lexical permission rules, plugins, Git hooks, and Git configuration, the strongest repository-contained boundary is deny-first project OpenCode configuration plus a repository-owned launcher that may use an already-available host isolation capability to give child processes loopback-only, no-external-egress execution. The implementation must not install, configure, or modify any host/global facility; if the required capability is absent, executable agent work remains denied.
- Local `dev_local` is checked out in the protected root. Therefore the protected-root `git merge --ff-only <final-task-tip>` is the atomic operation that advances `dev_local`; moving `refs/heads/dev_local` elsewhere and trying to synchronize the root later is prohibited because it would desynchronize the checked-out root index/worktree.
- Divergence is resolved only in the task worktree by merging the latest local `dev_local` into the task branch with a real two-parent merge, validating that result, and then retrying the protected-root fast-forward. Rebase, squash, cherry-pick, manual replay, reset, and force-update remain prohibited.
- Upstream-changing closeout is disabled until a canonical local object/ref owner proves that the selected submodule commit survives task-worktree cleanup and is available to protected-root alignment without fetch. The safe interim behavior is to retain the task worktree and block that closeout path, not to publish or copy Git objects manually.

## Blockers

- none for planning or implementation handoff; host-sandbox availability and canonical upstream-object retention are fail-closed implementation gates recorded below.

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
- Upstream/submodule local commit ownership, gitlink durability, protected-root alignment, SidecarEnsure, and slow-test acquisition behavior.
- Local Git metadata hardening: `dev_local` has no upstream; agent checkouts have no usable configured network remote; stale remote-tracking refs are non-authoritative and need not be destructively deleted.
- Deterministic machine-readable configuration, command-guard, local Git topology, script, and application tests that perform no remote operation, including no `file://` remote fixture.

## Exclusions

- Product/runtime/control behavior under `src/`, samples, and ordinary application tests.
- Any actual remote access, remote mutation, publication, fetch, push, or remote-state validation during implementation or proof.
- Rewriting historical plans; historical records receive supersession routing only where current readers could mistake them for authority.
- Designing, retaining, or documenting a human publication route. Operator-owned release/CI history may remain descriptive, but no agent procedure may invoke it.
- Global changes to the reusable installed `worktree-flow` skill for unrelated repositories; OpenCodeAvalonia supplies an explicit stricter repository override.
- Any change under `~/.config/opencode`, the installed sidecar/global OpenCode configuration tree, or another user/system configuration location. OpenCode enforcement is project-local through this repository's `opencode.json` and project-owned `.opencode/` files only.

## Applicable Repository Authority

- `AGENTS.md` currently declares `worktreeAllocationModel: dynamic-task-worktrees`, remote `origin/dev` integration authority, remote push closeout, upstream publication, and protected-root fast-forward after remote containment. Those rules are the primary replacement target.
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

1. **Deny-first execution owner.** Repository `opencode.json` denies arbitrary Bash and remote-capable web/search tools by default. A repository-owned project plugin may expose a local execution tool only through a fixed in-repo launcher that proves an already-available host capability supplies loopback-only, no-external-egress isolation for the complete child process tree. The plan does not change global OpenCode configuration or host policy. Plugin/tool absence, load failure, unavailable host capability, or failed isolation proof leaves execution denied. Lexical command rules, `GIT_ALLOW_PROTOCOL`, neutralized repo-local Git remotes, and helper verb allowlists remain secondary guards, never the proof of zero contact. Project config/plugin changes require a full OpenCode restart before they are considered active.
2. **Local metadata preflight.** Before allocation or closeout, require the protected root at its exact configured path, clean and on `dev_local`; require `dev_local` to exist with no upstream; reject any usable network remote configuration in the parent or canonical upstream store. Do not delete stale remote-tracking refs merely to satisfy policy; reject any use of them as an input.
3. **Task allocation.** Under one repository-common no-wait integration/allocation lock, record the exact `dev_local` SHA and create `ai/<slug>` plus its worktree from that SHA. No fetch, branch collision query against a remote, or fallback baseline exists. Lock contention or an unowned/stale lock blocks for operator resolution; there is no timeout, retry, or automatic reclamation policy.
4. **Task preparation.** Implementation stays in the exclusive task worktree and commits locally. At closeout, compare task `HEAD` and current local `dev_local` in both ancestry directions. Equal or already-contained tips are local no-ops. If `dev_local` is an ancestor of task `HEAD`, the task is ready for root advancement. True divergence is merged inside the task branch with `git merge --no-ff dev_local`, preserving the recorded task tip then integration tip as the exact parents; conflicts are resolved and validation reruns there.
5. **Atomic integration/root advancement.** Acquire the same no-wait integration lock, recheck expected SHAs, root path/branch/cleanliness, task cleanliness/conflicts/validation, changed-gitlink local availability, and `dev_local` ancestry. From the protected root, run only `git merge --ff-only <final-task-tip>`. This single operation advances both checked-out root state and local `dev_local`. On any mismatch, release the lock and block without switching, resetting, cleaning, rebasing, merging with conflicts, or updating refs out of band.
6. **Upstream local durability.** Replace isolated per-task submodule repositories with one canonical local upstream object/ref owner and task-scoped linked worktrees. Every parent-selected gitlink receives a durable local retention ref before parent integration. Before root fast-forward, prove the object exists in the canonical store and root alignment can complete with `git submodule update --no-fetch`. The earliest executable topology proof gates all upstream-changing closeout and cleanup; if it fails, retain the full task worktree and do not advance `dev_local` to an unusable gitlink.
7. **Cleanup/recovery.** After local `dev_local` containment, root alignment, clean task state, and artifact classification, clean up only the assigned task worktree. Delete its branch only after proving local `dev_local` contains the exact final tip and all selected upstream commits have canonical retention refs. Recovery uses expected local SHAs, registered-worktree identity, and the same lock; it never fetches or publishes. Preserve the exact guarded Live Smoke deletion and one Git-managed force-removal retry only after their containment and classification predicates are rewritten to local authority.
8. **Offline validation consumers.** SidecarEnsure and slow routes must use already-present submodule objects and dependency caches in explicit offline/fail-closed mode. Missing source, Git dependency objects, Bun cache, packages, or exact sidecar artifacts are `blocked`; no init/fetch/download fallback is attempted. Product/runtime network behavior is unchanged, but agent-run validation executes inside the no-egress sandbox and therefore can use loopback only.

## Admitted Hard-Risk Findings

- `HR-01` (P1): current allocation, closeout, recovery, upstream, cleanup, SidecarEnsure/Bun, and workflow-test routes actively contact or mutate remotes. Disposition: delete publication machinery and replace remote predicates with local `dev_local`/offline predicates; no dormant compatibility path.
- `HR-02` (P1): repository prose, wildcard permissions, plugins, Git environment/config, hooks, and helper wrappers cannot guarantee zero contact while arbitrary execution remains. Disposition: deny arbitrary execution in project configuration; expose only a repository-owned execution route when an existing host capability proves no-egress child-process isolation. No global/host modification is authorized, and implementation cannot claim executable completion without exact-host proof.
- `HR-03` (P1): moving `dev_local` outside the root while it is checked out would desynchronize protected-root state. Disposition: protected-root fast-forward is the integration transaction.
- `HR-04` (P1): parent `dev_local` containment does not preserve a commit stored only in a task-specific submodule Git directory. Disposition: canonical local object/ref ownership, with upstream-changing closeout blocked until executable proof passes.

## Affected Surfaces

- **Primary authority/config:** `AGENTS.md`, repository `opencode.json`, new project-owned `.opencode/` enforcement plugin/tool files, and a repository-owned sandbox/attestation wrapper. No global OpenCode or host configuration path is in scope.
- **Durable routing:** a new `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`; `docs/decisions/README.md`; `docs/README.md`; `docs/architecture/current-state.md`; `docs/architecture/repo-map.md`; `plans/README.md`.
- **Current procedures/templates:** `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/test-selection.md`, `docs/playbooks/codex-workflow.md`, `docs/playbooks/agent-dispatch-prompt-standard.md`, `docs/playbooks/head-down-implementation-skill.md`, `docs/playbooks/implementation-gap-check-skill.md`, and directly reached current workflow wording elsewhere.
- **Executable workflow:** replace or delete remote behavior in `scripts/agent-start-task-worktree.ps1`, `agent-merge-to-dev*.ps1`, `agent-recover-merge-closeout.ps1`, `agent-opencode-submodule.ps1`, and remote/publication sections of `agent-workflow-common.ps1`; retain local commit behavior in `agent-commit-task.ps1`. Add a WSL-native local start/closeout route rather than keeping remote scripts as aliases.
- **Offline acquisition:** `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`, its focused tests, `scripts/run-slow-tests-with-sidecar.sh`, and test-route assertions.
- **Deterministic policy proof:** replace remote/publication fixtures in `tests/WorkflowScripts.Tests.ps1`; update `tests/TestRouteScripts.Tests.sh`, `tests/OpenCodeAvalonia.Runtime.Tests/RepositoryPolicyTests.cs`, and focused SidecarEnsure subprocess/environment tests.
- **Superseded decisions:** add top-level supersession notes and index routing rather than rewriting history in `2026-04-23-remote-dev-and-root-fast-forward.md`, `2026-04-23-worktree-branch-authority.md`, `2026-04-24-upstream-opencode-update-workspace-policy.md`, `2026-04-28-upstream-submodule-task-branch-publication.md`, `2026-04-28-agent-workflow-scripts.md`, and `2026-05-08-preflight-first-agent-workflow.md`.
- `.gitmodules`, operator-owned manual CI/release docs, repository URLs used only as provenance text, and historical plans may remain, provided current agent execution fails before consuming them and indexes clearly route around obsolete publication instructions.

## Implementation Sequence And Proof Gates

1. **Install repository-local deny-first policy.** Add the new decision and `AGENTS.md` non-negotiables; update only this repository's `opencode.json` and project-owned `.opencode/` files so unsandboxed Bash/web/repository-capable routes are denied and only the fixed local executor can be exposed. Implement the executor's no-egress wrapper inside the repository, using an existing host capability without installing or changing global/host configuration. Validate project config against the exact installed OpenCode schema/version, then quit and restart OpenCode. A missing/broken plugin, wrapper, or host capability must leave execution unavailable.
2. **Earliest enforcement falsifier.** Before broader workflow work, prove loopback succeeds while direct Git/SSH/HTTP, absolute-path tools, interpreters, scripts, environment overrides, `gh`, and a parent-namespace/external sentinel cannot egress. Put fake transport binaries first in `PATH`; forbidden paths must fail before any sentinel writes a marker. Failure blocks all later executable work rather than permitting an unsandboxed fallback.
3. **Replace allocation/integration.** Implement the common no-wait local lock, exact-`dev_local` allocation, ancestry classification, divergence preparation, and atomic protected-root fast-forward. Delete fetch/push/live-remote branches rather than retaining disabled modes. The earliest workflow falsifier is two task branches from one base: first closeout advances root; second closeout fails stale, merges latest `dev_local` with exact two parents, validates, then fast-forwards root.
4. **Prove upstream retention before enabling it.** Implement the canonical upstream store/task linked-worktree shape and durable retention refs. In a no-remote fixture, create a local upstream commit and parent gitlink, integrate the parent, remove the task checkout, prune, align root with `--no-fetch`, and prove the object/ref and SidecarEnsure provenance remain. Until this passes, upstream-changing closeout stays blocked and its worktree stays retained.
5. **Make validation offline.** Remove network submodule initialization and remote-backed dependency fallbacks from SidecarEnsure/slow routes. Prove pre-provisioned source/cache success and missing-input failure before any fake Git/Bun transport marker. Preserve exact-gitlink/artifact provenance and existing runtime proof distinctions.
6. **Reconcile cleanup/recovery.** Replace every remote containment/recoverability predicate with local `dev_local` containment plus canonical upstream retention. Preserve ownership, root cleanliness, exact-path artifact classification/deletion, branch deletion, and force-removal limits; remove publication recovery entirely.
7. **Update current authority.** Route all current docs/templates/indexes to the new decision, add concise supersession notes to hazardous prior decisions, and leave historical plans as evidence. Remove language suggesting credentials/network/publication are later agent concerns; for agents they are permanently out of scope.
8. **QA and hard-risk re-review.** Run the deterministic proof set below on the exact final tree, then obtain targeted independent read-only review of enforcement fail-closed behavior, protected-root integration/locking, and upstream object retention. Repair through additive commits only; do not weaken zero-contact acceptance to make tests pass.

## Deterministic Validation Plan

- **OpenCode/config:** exact-schema parse and merged-config inspection; arbitrary Bash and remote-capable tools denied; custom local executor absent when plugin/wrapper load fails; restart recorded. No LLM-response or subjective Markdown tests.
- **Isolation:** loopback-positive/external-negative sandbox fixture; fake `git`, remote helpers, `ssh`, `gh`, HTTP client, Bun, interpreter, and script sentinels remain uninvoked for forbidden paths.
- **Local Git workflow:** temporary repositories with no remotes; equal, already-contained, task-ahead, divergence with exact parents, stale expected tip, competing closeouts, dirty/wrong-branch root, lock contention, cleanup containment, recovery, and branch deletion.
- **Metadata:** `dev_local` exists, has no upstream, protected root is clean/on `dev_local`, no agent checkout has a usable network remote, and no helper reads `refs/remotes/*` as authority.
- **Upstream:** canonical-store retention survives task checkout removal/prune; protected-root alignment and SidecarEnsure use `--no-fetch`; missing objects block before integration.
- **Offline SidecarEnsure:** pre-provisioned exact source/cache succeeds; cold/missing Git dependency input blocks before transport; source proof, built artifact proof, and runtime proof remain distinct.
- **Repository suites:** run updated workflow/config/route/policy tests, `git diff --check`, conflict-marker and targeted current-authority stale-wording scans. Run the canonical fast suite and matching slow risk routes only when their dependencies are already local; otherwise report `blocked`, never download.
- **No remote proof caveat:** tests may create ordinary local repositories and worktrees but must not configure or contact a Git remote, including a local `file://` remote fixture.

## Flat Done Ledger

- [done] Captured the requested local-only integration outcome and zero-remote-contact constraint.
- [done] Selected this file as the sole active plan artifact for the task.
- [done] Inventoried current authority, OpenCode configuration, workflow helpers/tests, indirect SidecarEnsure/Bun acquisition, and same-mechanism remote siblings.
- [done] Selected host-enforced no-egress execution as the fundamental boundary and deny-first OpenCode/config/helper controls as defense in depth.
- [done] Mapped local allocation, divergence handling, atomic protected-root integration, cleanup/recovery, and upstream local-object retention end to end.
- [done] Synthesized repository-required comprehensive hard-risk review findings `HR-01` through `HR-04`.
- [done] Reconciled the plan against the user request, authority, same-mechanism siblings, deterministic proof, and no-speculative-compatibility constraint.
- [done] Removed the remote-capable PowerShell workflow stack and remote-fixture test.
- [done] Added project-local OpenCode deny rules, pre-execution guard, no-egress local executor, and deterministic namespace/workflow proof.
- [done] Added local `dev_local` allocation, closeout, lock, and conservative cleanup helpers.
- [done] Made SidecarEnsure require already-local upstream inputs and use offline Bun installation.
- [done] Reconciled current policy/docs/test surfaces and removed current remote-backed routing.
- [done] Validated project OpenCode config loading, local-only shell syntax/workflow, test-route scripts, focused SidecarEnsure behavior, and the canonical fast suite inside the no-egress executor.
- [done] Froze provisional implementation commit `8e5c5b90e56314e018882147592ea75526768975` and completed targeted hard-risk review.
- [pending] Remediate the accepted review findings before any local `dev_local` closeout.

## Manual Blocker And Bypass Ledger

| Item | State | Bypass | Completion effect |
| --- | --- | --- | --- |
| Existing host no-egress capability unavailable or unproven | implementation gate | none; do not install/configure anything outside the repo, and keep arbitrary execution denied | Blocks executable agent work and completion of `DL-3`/`DL-6` |
| New OpenCode config/plugin written but current process not restarted | implementation gate | none | Old process is not proof; restart is mandatory before subsequent agent execution |
| Canonical upstream object/ref topology unproven | accepted fail-closed limitation | retain task worktree only; no changed-gitlink closeout | Blocks upstream-changing integration/cleanup, not independent parent work |
| Dependency/submodule/package input absent locally | environment gate | none; no network acquisition | Affected build/test/sidecar proof is `blocked` |
| Remote access during implementation or validation | prohibited | none | Any attempted contact is a policy failure; remote state can never satisfy proof |
| Human publication workflow | out of scope | none | Does not block local-only agent integration |
| Global OpenCode/host configuration change | prohibited | none | Never perform it; project-local deny mode remains the safe result |
| Project plugin bootstrap and unsandboxed LSP startup | accepted review finding | none | Move the guard outside `.opencode` bootstrap and route/disable LSP before acceptance |
| Bash prefix exception permits outer-shell composition | accepted review finding | none | Replace with structured argv execution or disable executable shell access |
| Cold SidecarEnsure build still has remote-default generation | accepted review finding | none | Fail before cold build or provide authoritative local inputs before acceptance |
| Endpoint-only gitlink comparison | accepted review finding | none | Reject any outgoing-history gitlink change, including change-then-restore |
| Cleanup lacks exact worktree/branch binding and ignored-artifact classification | accepted review finding | none | Add both guards and deterministic fixtures before cleanup is accepted |

## Validation Evidence

- `passed`: `opencode debug config` inside `agent-local-exec.sh`; project configuration and plugin loaded without modifying global configuration.
- `passed`: shell syntax plus `tests/AgentLocalWorkflow.Tests.sh`; local allocation/closeout and loopback-only namespace proof.
- `passed`: `tests/TestRouteScripts.Tests.sh` inside the no-egress executor.
- `passed`: SidecarEnsure build and focused RepositoryPolicy, native Bun workspace, Windows Bun workspace, and managed WSL package tests.
- `passed`: `bash scripts/run-fast-tests.sh` inside the no-egress executor; 2,583 passed and 8 platform skips, with expected NU1900 warnings because vulnerability-feed access is unavailable.
- `blocked`: `Risk=RuntimeSidecar` slow route reached offline Bun installation but the local Bun cache lacked required manifests/tarballs. The no-egress namespace prevented external access; no download fallback was used.
- `passed`: `git diff --check` and unresolved-conflict scan.

## Expansion Options

- A separately requested operator publication process may exist outside agent authority, but it must not be callable, documented as an agent fallback, or required for local completion.
- Broader package-cache provisioning automation may be planned later; it cannot reacquire dependencies from a repository during agent execution.

## Next Primary-Agent Action

Resume from provisional commit `8e5c5b90e`. Remediate review findings `REMOTE-01` and `IR-P1-01` through `IR-P1-04`, rerun focused and canonical offline validation, then request targeted re-review. Do not integrate into `dev_local`, clean up the worktree, contact a remote, or modify global OpenCode/host configuration before that work is complete.

## Paused Handoff

- Review receipts: `review-dbfa8cf2631e` (execution boundary) and `review-6821b3d042a1` (comprehensive integration/offline lifecycle).
- Current candidate: provisional commit `8e5c5b90e56314e018882147592ea75526768975` on `ai/post-closeout-summary`.
- Passed proof: project config load; local workflow/no-egress fixture; route-script fixture; focused SidecarEnsure tests; canonical fast suite (2,583 passed, 8 platform skips).
- Blocked proof: `Risk=RuntimeSidecar` because required Bun dependencies were absent from the local cache; the no-egress namespace prevented external acquisition.
- Remote state: no remote operation was run. Repo-local `remote.origin` configuration was removed; stale remote-tracking refs were not used as authority.
- Completion state: not ready for local closeout because the accepted review findings above remain open.

## Scope Clarification Handoff

- Intended scope is limited to repository workflow policy/docs, project-local OpenCode configuration, and the local `dev_local` worktree/integration workflow.
- SidecarEnsure production changes, SidecarEnsure-focused test changes, and slow-route offline behavior are unnecessary scope expansion and must be reverted before final handoff.
- A custom structured execution tool was review-proposed only and is not implemented; do not add one without a new explicit user request.
- Keep only review repairs that directly protect the project configuration or local `dev_local` allocation/integration/cleanup mechanics.
- `dev_local` has not been advanced. The provisional implementation and both status commits remain only on `ai/post-closeout-summary`.
- Next action: revert the SidecarEnsure/test expansion, reconcile the narrowed policy/config/local-workflow diff, validate that narrowed candidate, and commit locally without remote contact.
