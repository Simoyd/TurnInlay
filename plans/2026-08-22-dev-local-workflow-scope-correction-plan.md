# Dev-Local Workflow Scope Correction Plan

**Status:** Source implementation candidate; canonical QA validation and review pending
**Date:** 2026-08-22
**Outcome:** Correct the overbuilt local-only workflow candidate so agents integrate through local `dev_local` and do not mutate remotes while retaining normal Bash, web, C# LSP, build/test/commit, dependency-read, recovery, submodule, and cleanup capabilities.

## Decisions for Review

- Keep local `dev_local` as the sole agent integration authority and keep it without an upstream.
- Interpret the user constraint as **no agent remote mutation**, not zero remote contact: prohibit push, remote ref/tag/release/API mutation, and implicit publication while allowing reads, fetches, dependency acquisition, and ordinary web research.
- Restore normal OpenCode Bash, web, native C# LSP, and `.NET` LSP broker access; remove the deny-all plugin and mandatory no-egress execution model.
- Preserve protected-root fast-forward-only integration, task-worktree two-parent divergence merges, exact worktree/branch binding, clean-state gates, containment, no-force behavior, and explicit closeout authority.
- Reuse or restore established commit, recovery, submodule, cleanup, and deterministic workflow-test capabilities instead of maintaining a smaller replacement that loses coverage.
- Gate gitlink and cleanup behavior on actual final risk: final local-only changed gitlinks lacking durability block; change-then-restore history, clean initialized submodules, and classified disposable artifacts do not automatically block.

## Blockers

- none.

## User Outcome And Constraints

- Lock agent integration to local `dev_local` and make a reasonable effort to prevent agents from modifying remotes.
- Preserve basic development: task worktrees, Bash, Git preflight/commit, builds, tests, package/dependency reads, web research, native C# LSP, and the existing `.NET` LSP broker.
- Do not contact or mutate the configured external remote while planning. Implementation and validation may use disposable local repositories/file remotes as deterministic fixtures; configured external reads are allowed only where the corrected ordinary workflow requires them, and configured external mutation remains prohibited without separate authority.
- Do not change product/runtime/control/sample behavior, SidecarEnsure production behavior, selected upstream gitlink, global OpenCode configuration, host policy, credentials, profiles, or external repositories.
- Preserve the current task branch/worktree and use additive history; do not rewrite or orphan the existing candidate commits.

## Scope

- `AGENTS.md` and directly reached current workflow authority, decisions, indexes, playbooks, and dispatch templates.
- Project `opencode.json` and the candidate deny-only plugin under `tools/OpenCodeAvalonia.OpenCodePolicy`.
- Local `dev_local` allocation/integration/cleanup scripts and the deleted/replaced guarded workflow, commit, recovery, submodule, tests, and CI surfaces.
- Shared local Git metadata needed to restore ordinary remote reads while keeping `dev_local` without an upstream; restoration must be local-only and evidence-backed.
- Deterministic no-configured-external-remote-mutation, local integration, cleanup, configuration, script-reference, and CI-route proof.

## Exclusions

- Product code under `src/`, samples, Runtime contracts, SidecarEnsure production/tests/slow-route behavior, upstream source/gitlink changes, releases, deployment, and UI work.
- Adversarial zero-egress sandboxing, a custom structured execution tool, host firewall/global OpenCode hardening, or a new canonical local submodule object store.
- Rewriting historical decision bodies or old plans; only current routing and concise supersession/correction notes may change.
- Remote publication during implementation or validation. Operator-owned publication may remain explicit and separate but must not become an implicit agent path.

## Applicable Authority And Evidence

- Current repository authority: `AGENTS.md`, `plans/README.md`, `docs/decisions/README.md`, `docs/architecture/current-state.md`, and directly referenced workflow playbooks.
- Generic workflow authority: `worktree-flow`; repository-specific local integration remains authoritative where intentionally retained.
- OpenCode configuration authority: published config schema plus the loaded `customize-opencode` guidance; configuration changes require restart before activation claims.
- Audit evidence: comprehensive read-only audit of `bb71c64c6..77213248c`, route status `comprehensive-complete`, compatibility verdict `changes-recommended`, with admitted findings `WF-01` through `WF-04`.
- Stable baseline: final SidecarEnsure production/tests/slow-route tree, `src/`, samples, and `upstream/opencode` gitlink match local `dev_local`; intermediate reverted content is history only.

## Locked Baseline And Assumptions

- Preexisting branch commit `495809e7f` is outside the overbuilt workflow layer and must be preserved. It updates publication-history documentation only.
- The overbuilt layer is exactly these seven commits, newest-to-oldest for additive revert: `77213248c`, `70f46883e`, `72ac93ee9`, `0f498649e`, `7fd5bc852`, `12443db3a`, and `8e5c5b90e`.
- The correction uses additive `git revert --no-commit` semantics followed by one coherent direct implementation; no reset, rebase, squash, cherry-pick, replacement branch, manual history replay, or orphaning is allowed.
- Trusted local evidence agrees on the parent repository identity: `Directory.Build.props`, `SECURITY.md`, and historical validated workflow evidence identify `https://github.com/Simoyd/OpenCodeAvalonia.git`. Implementation restores local `remote.origin.url` plus the ordinary heads fetch refspec without contacting it, leaves explicit push URL unset, and keeps `dev_local` without branch upstream configuration.
- Baseline `opencode.json` is the correct simple configuration: preserve `$schema` and the existing `csharp-ls` LSP entry; add no Bash/web denial, plugin, custom execution tool, or no-egress requirement.
- The baseline PowerShell common/commit/recovery/submodule/publication files and `WorkflowScripts.Tests.ps1` are restored as established reusable/operator capability. Current agent authority routes ordinary work through WSL-native local `dev_local` scripts and never authorizes those remote-mutating operator paths implicitly.
- Known disposable artifact classification reuses the established categories (`artifacts`, `TestResults`, `.vs`, `.idea`, `coverage`, nested `bin`/`obj`, and upstream build/cache directories); unknown content remains a blocker.
- Final SidecarEnsure production/tests/slow route, product/sample source, and selected gitlink remain byte/tree-equal to `dev_local`.

## Reduction Check

| Strategy | Result |
| --- | --- |
| Patch the current deny/no-egress candidate | Rejected: retains the unauthorized execution owner, absolute no-contact assumptions, duplicated lifecycle code, and broad stale authority. |
| Subtract optional machinery and repair from the stable branch baseline | **Selected:** additive-revert the seven overbuilt commits, preserve `495809e7f`, then reapply only local `dev_local`, no-agent-remote-mutation, and narrowly required WSL workflow behavior. |
| Reimplement on a replacement branch from `dev_local` | Rejected: would discard/orphan the current task history and correction evidence without user authorization. |

The pivot removes the implicated deny plugin, Bash/LSP/web denial, no-egress owner, zero-contact policy, blanket gitlink/cleanup blockers, and replacement-only workflow stack. Its different testable prediction is that ordinary Bash/LSP/build/test/commit work succeeds while local closeout never invokes configured external mutation.

## Mechanism Work Areas

1. **Execution capability:** restore Bash/web/LSP configuration, remove deny-only enforcement, preserve `$schema`, and prove the existing native and broker LSP routes are reachable after restart.
2. **Remote-mutation boundary:** rewrite zero-contact policy to no-mutation, keep `dev_local` without upstream, restore local remote metadata for reads, and make every agent publication path explicit-deny unless separately authorized.
3. **Workflow reuse:** reconcile the new WSL local allocation/closeout path with established commit, recovery, submodule, cleanup, and operator-only publication guards; avoid duplicate competing algorithms.
4. **Gitlink lifecycle:** evaluate final selected gitlink durability rather than any intermediate tree; preserve local-only gitlink handoff semantics and block only integration/cleanup that would lose the selected object.
5. **Cleanup lifecycle:** retain exact identity, cleanliness, containment, and unknown-artifact guards while restoring classified artifact cleanup and safe initialized-submodule handling.
6. **Proof and authority:** restore deterministic workflow/CI coverage, update current docs and plan routing, and prove no final product/SidecarEnsure/upstream change.

## Selected Implementation Shape

1. **Subtract the overbuilt layer.** From clean `ai/post-closeout-summary`, apply the seven explicit reverts newest-to-oldest with `--no-commit`. Preserve `495809e7f` and this correction plan. Resolve only additive-revert conflicts in the assigned worktree, keeping the stable baseline unless the current correction below explicitly changes it.
2. **Restore ordinary OpenCode capability.** Final `opencode.json` matches the baseline `$schema` plus `csharp-ls` object. Delete `tools/OpenCodeAvalonia.OpenCodePolicy`, `tests/OpenCodePolicy.Tests.mjs`, and the mandatory no-egress `agent-local-exec.sh`; remove their config, tests, docs, and authority wording. Bash and web remain at normal project defaults.
3. **Restore local Git metadata.** Without fetching, set the parent `origin` URL and standard heads fetch refspec from the trusted local identity above. Leave `dev_local` and `ai/*` without upstreams. Do not set a push URL, contact the configured remote, or infer freshness during this correction.
4. **Keep one agent-local WSL workflow.** Reintroduce/rework `agent-workflow-local.sh`, `agent-start-task-worktree.sh`, `agent-closeout-dev-local.sh`, and `agent-cleanup-task-worktree.sh` as the normal agent path. They use local `dev_local`, the existing common lock, exact registration/branch/path checks, clean state, protected-root `merge --ff-only`, and no push, remote-ref update, release/API mutation, or implicit publication.
5. **Narrow gitlink behavior.** Local closeout compares only base `dev_local` and final task-tip gitlinks. An unchanged final gitlink allows closeout even if intermediate commits changed and restored it. A final changed gitlink blocks local closeout with an explicit operator publication/durability handoff; local implementation/commit remains valid.
6. **Narrow cleanup behavior.** Cleanup requires `dev_local` containment, exact worktree/branch ownership, clean tracked state, no conflicts, and classified untracked/ignored content. Reuse the established known-disposable categories; unknown paths block. A clean initialized submodule may be deinitialized only after every local branch tip is proven recoverable by the restored read-only reachability route; otherwise retain the worktree. Preserve exact Live Smoke and Git-managed single-force-removal safety semantics where applicable.
7. **Restore established capability without making it the agent path.** Restore `agent-workflow-common.ps1`, `agent-commit-task.ps1`, `agent-opencode-submodule.ps1`, remote closeout/fastpath/recovery scripts, and `WorkflowScripts.Tests.ps1`. Current authority labels remote-mutating closeout/publication entry points operator-owned and never a bare-agent-`push it` route. Native Git commit remains allowed when equivalent guards are satisfied.
8. **Restore and extend proof.** Restore both Windows workflow-test CI steps. Retain a WSL/Linux workflow test for local `dev_local` allocation/closeout/gitlink/cleanup semantics, remove no-egress/plugin assertions, and add a manual Ubuntu workflow-policy CI job or equivalent existing Linux job invocation so the shell route is not orphaned from CI.
9. **Reconcile current authority.** Rewrite `AGENTS.md`, the 2026-08-22 decision, current-state/index/playbook/dispatch surfaces, and historical supersession notes to say no **agent remote mutation**. Route ordinary agents to local `dev_local`, normal Bash/web/LSP, and WSL helpers; route explicit publication/recovery separately. Remove the obsolete overbuilt plan from current routing; its commits remain historical evidence, while this plan is the active ledger.
10. **Construct the local candidate.** Run focused proof before broad validation, update this ledger, create local additive commits, obtain the required targeted workflow-policy review, repair any admitted finding additively, and stop at local handoff unless the user separately authorizes `dev_local` closeout.

## Earliest Falsifiers

- **Configuration:** a restarted/sanitized merged-config check must expose Bash, web, and C# LSP while loading no deny-all plugin; a local Bash and LSP command must execute without granting remote mutation authority.
- **Integration:** disposable no-remote repositories must prove task creation from exact local `dev_local`, task-ahead fast-forward, real two-parent divergence preparation, and no implicit push.
- **Remote boundary:** deterministic agent-route guards and static scans must show no push/remote mutation path while permitting representative reads in disposable local file-remote fixtures; no configured external remote is contacted by focused proof.
- **Cleanup:** disposable fixtures must prove final changed-gitlink blocking, change-then-restore acceptance, clean initialized-submodule handling, known ignored-artifact classification, unknown-artifact refusal, exact binding, and containment.

## Resolved Investigation Questions

- Restore the complete baseline guarded PowerShell/common test stack because commit, cleanup, submodule durability, recovery, root alignment, and publication checks are coupled; authority separation, not partial deletion, keeps remote-mutating entry points operator-owned.
- Restore parent remote metadata from aligned local repository identity evidence; no external query is needed.
- Delete the no-egress wrapper and deny plugin from current workflow because neither is required by the clarified reasonable-effort boundary.
- Restore the two existing Windows workflow-test CI steps and add/invoke the WSL shell test from a Linux CI job; WSL agents do not execute Windows CI locally.

## Acceptance Criteria

- `dev_local` remains the local agent integration branch with no upstream; agents cannot implicitly push or mutate remote refs/APIs.
- Bash, webfetch/websearch, native C# LSP, and the `.NET` LSP broker are available under project configuration after restart.
- Ordinary task allocation, Git preflight, build/test, staging, local commit, local integration, and cleanup are executable from the assigned task worktree.
- Expected parent remote metadata exists for future read/fetch use, restored locally without contacting the configured remote; no correction validation depends on external remote state.
- Commit/recovery/submodule/cleanup safeguards and deterministic workflow/CI proof are restored or equivalently covered without a second competing workflow engine.
- Final changed local-only gitlinks remain safely blocked where durability is absent; restored intermediate history is allowed.
- Clean initialized submodules and classified disposable artifacts can complete guarded cleanup; unknown artifacts remain visible blockers.
- Current authority consistently states no agent remote mutation rather than zero contact, and stale deny/no-execution wording is removed.
- Final `src/`, samples, SidecarEnsure production/focused tests/slow route, and upstream gitlink remain identical to `dev_local`.
- Validation is reported exactly, required local handoff commits are created, no configured external remote mutation occurs, and `dev_local` closeout/cleanup is not performed without separate authorization.

## Validation Plan

- Validate `opencode.json` against the installed/published schema and inspect sanitized merged config; quit/restart before activation claims.
- Run deterministic project-policy tests for allowed Bash/web/LSP and denied remote mutation.
- Run restored/reworked workflow script tests, including disposable local-repository/file-remote allocation, divergence, closeout, gitlink, submodule, artifact, recovery, and cleanup fixtures; these local fixtures do not authorize configured external mutation.
- Verify CI references every retained workflow test route and contains no stale deleted-script path.
- Run docs-only agreement scans and `git diff --check`; run the canonical fast suite because repository policy tests/configuration and workflow test wiring change.
- Run no product slow risk group unless implementation unexpectedly reaches product/runtime/SidecarEnsure behavior; such reach is a scope defect to subtract first.
- Prove final SidecarEnsure/source/sample/upstream-gitlink equality to `dev_local`, clean tracked status, no conflicts, and exact local commit history.
- Obtain the repository-required targeted independent read-only review of the final workflow-policy/security/publication/cleanup mechanisms; repair admitted findings additively and revalidate affected proof.

## Owner Reconciliation

- The plan directly closes audit findings `WF-01` through `WF-04` without promoting audit recommendations into unrelated scope.
- Every changed mechanism has one producer-to-consumer route: project config to tools; task allocation to local `dev_local`; local commit to protected-root fast-forward; final gitlink to durability gate; containment/artifact/submodule proof to cleanup; and current authority/tests/CI to future agent behavior.
- Same-mechanism siblings are covered: Bash/web/native LSP/broker access, parent and submodule remote mutation, commit/recovery/publication routes, intermediate/final gitlinks, known/unknown ignored artifacts, initialized submodules, Windows workflow tests, and WSL shell tests.
- Product, sample, SidecarEnsure, upstream source/gitlink, host/global configuration, adversarial sandboxing, and publication execution remain excluded and have explicit final-equality or no-mutation proof.
- The selected route is the smallest history-preserving correction: subtract the seven overbuilt commits, preserve `495809e7f`, reuse established guards, and add only the local `dev_local` behavior the user requested.
- No speculative compatibility, custom tool, local object store, host firewall, new retry/timeout/capacity limit, or alternate closeout algorithm entered acceptance.

## Flat Done Ledger

- [done] Captured the clarified no-remote-mutation outcome and preserved basic development capabilities.
- [done] Selected this file as the sole active correction plan artifact.
- [done] Recorded the comprehensive audit findings, stable baseline, scope, exclusions, mechanism map, first falsifiers, acceptance, and validation routes.
- [done] Closed the implementation evidence questions, completed the Reduction Check, and selected additive subtraction plus narrow reuse/direct repair.
- [done] Additively subtracted the seven-commit overbuilt layer in the required newest-to-oldest order while preserving `495809e7f` and this plan.
- [done] Implemented the configuration, local Git metadata, WSL workflow, final-gitlink, cleanup, restored operator capability, test/CI wiring, and current-authority source candidate.
- [done] Removed the deny plugin, policy test, mandatory execution wrapper, project denial configuration, and live authority dependencies; retained historical evidence only through explicit supersession routing.
- [done] Constructed the required additive local task-branch source handoff represented by this ledger revision; no remote closeout or cleanup was performed.
- [pending] QA must reconcile the operationally changed tests/docs/CI, run focused and canonical validation, obtain the targeted hard-risk review, and repair any admitted finding additively.

## Manual Blocker And Bypass Ledger

| Item | State | Bypass | Completion effect |
| --- | --- | --- | --- |
| OpenCode restart after config changes | required operator activation | none; current process is not activation proof | Blocks claiming changed Bash/LSP/web configuration active |
| Parent remote metadata restoration | resolved local evidence | no external query; use the trusted repository identity and standard fetch refspec | Does not block implementation |
| Windows-native workflow test execution | operator-owned when required | no WSL-to-Windows interop | Report `not run`/`blocked`; retain cross-platform static or Linux proof separately |
| Configured external remote mutation during correction | prohibited | none; disposable local file-remotes are test fixtures only | Any configured external mutation is a workflow failure and cannot satisfy proof |
| Product/SidecarEnsure/upstream change discovered | out of scope | subtract the change; do not validate it as accepted scope | Blocks clean correction handoff until final equality is restored |
| Custom structured tool or host/global hardening | excluded expansion | none | Does not block this reasonable-effort correction |
| Canonical workflow/config proof and hard-risk review | pending QA ownership | implementation ran source-only diagnostics, not semantic tests | Source candidate may be handed to QA but is not validated or accepted |

## Expansion Options

- Adversarial zero-egress enforcement only after a new explicit security requirement demonstrates repository-only no-mutation guards are insufficient.
- Canonical local submodule object storage only if current changed-gitlink work must integrate and survive cleanup without any publication/read reachability.
- Host firewall or global OpenCode changes only under a separately authorized host-security task.

## Next Primary-Agent Action

`QA`: inherit this exact committed task-branch candidate, inspect the additive subtraction/replacement diff and operationally changed test/docs/CI surfaces, run the deterministic local workflow/config proof plus canonical policy checks, obtain the required targeted hard-risk review, and repair findings additively. Do not activate config claims without an OpenCode restart, mutate the configured external remote, integrate into `dev_local`, or clean up the worktree without separate authority.
