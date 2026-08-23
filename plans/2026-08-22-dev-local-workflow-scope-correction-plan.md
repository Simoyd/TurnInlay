# Dev-Local Workflow Scope Correction Plan

**Status:** Logical QA attempt 2 repaired and canonically validated local candidate; fresh targeted hard-risk re-review pending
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

- None for this QA completion packet. A fresh independent targeted review of the final additive repair remains the next coordinator phase and is not self-certified by the QA owner.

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

The coordinator's attempt-2 Reduction Check keeps that selected causal model. Direct patching is selected for cleanup guards, complete enumeration, deterministic tests, and ledger reconciliation because the state owner, lifecycle, ordering, and synchronization remain valid. Stale current documentation is subtracted rather than amended with another live correction. Required operator PowerShell publication/recovery remains. Reimplementation, hostile commit attestation/concurrent-filesystem architecture, zero-egress, custom tools, and firewall/global hardening remain rejected expansions.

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

## QA Reconciliation And Validation

- Logical QA attempt 1 made a canonical completion claim at `296fb4dacf6dbf3389b06e570cb25dc5cde00082`; the complete three-scope review wave directly disproved its documentation and cleanup claims. This counts once in strategy generation 1. This consolidated repair is logical QA attempt 2; no independent counter increment is applied here.
- `WF-QA-01` is repaired across the complete current sibling set: the dispatch template no longer instructs agents to publish or close to remote `origin/dev`, its final-state example is local, current-state no longer presents remote publication as the normal current mechanism, and Live Smoke cleanup wording now uses local `dev_local` containment. Explicitly historical decision bodies/correction notes and required operator-only publication/recovery capability remain.
- `QA-CLEAN-01` is repaired before destructive action in every supported route: WSL checks the initialized submodule with the shared tracked-clean/`MERGE_HEAD` guard before Live Smoke deletion; PowerShell merge, fast-path, recovery, direct Live Smoke, and worktree-removal paths share parent/submodule operation-state checks. A clean-index active submodule merge retains the merge, branch, submodule, Live Smoke evidence, and worktree.
- `QA-CLEAN-02` is repaired consistently: dedicated WSL and PowerShell Live Smoke cleanup rejects and retains a linked/reparse target or descendant before deletion, preserves external targets, and retains exact containment, tracked-content, and nested-Git refusal.
- `QA-CLEAN-03` is repaired with one PowerShell discovery algorithm: `Get-WorkflowCleanupArtifacts` reads `git status --porcelain=v1 -z --ignored --untracked-files=all` bytes, decodes strict UTF-8, preserves exact nested paths, and classifies complete `bin`/`obj`, known, mixed unknown, nested-Git, and link/reparse evidence without a finite discovery limit.
- `QA-CLEAN-04` focused proof now includes WSL Live Smoke target/descendant symlink retention, clean-index initialized-submodule active-merge retention, and test-owned PATH interception that rematerializes a known artifact immediately before the source-of-truth rescan and proves removal blocks. PowerShell deterministic source adds complete nested `bin`/`obj`, mixed known/unknown, nested Git, symlink, root/descendant reparse, and clean-index active-submodule merge cases; CI still executes it under PowerShell 7 and Windows PowerShell 5.1.
- `QA-CLEAN-05` is documented as a restrictive operating assumption: cleanup assumes no hostile concurrent filesystem replacement between checks and path-based deletion. Object-bound/attested deletion hardening is excluded and not claimed.
- `U-01` provenance is resolved without another network request. The initial Python schema transport attempt received HTTP 403. A subsequent normal read-only HTTP client retrieval of the same authoritative schema succeeded; the bytes were SHA-256 `c5de4f6feddbbdfece59821bbe33933eb454e839d58cd906d9fb6f69a586f7bb`, size 38,773, and schema validation passed. This is a resolved first-client transport failure followed by fresh successful authoritative proof, not an unknown schema result.
- Review synthesis is complete for the terminated three-scope wave: **merge/publication** found stale current publication instructions while preserving exact ordered two-parent/local authority behavior; **cleanup/filesystem/submodule** found clean-index merge deletion, Live Smoke link/reparse, and PowerShell path-collapse defects; **proof/docs/commit closure** found missing focused cases, the undocumented cooperative-filesystem assumption, and incomplete ledger/provenance. All admitted findings are consolidated above. Coordinator-held review task identifiers are intentionally not copied. Fresh targeted re-review remains pending.
- Mechanism closure inventory is complete: parent/submodule operation-state cleanliness; WSL/PowerShell complete path discovery; exact known categories; general and Live Smoke link/reparse/nested-Git/tracked/containment guards; deletion consumption and residual rescan; submodule fresh recoverability/deinit/normal removal/one-force/no raw deletion; branch provenance ordering; current normal/operator docs; terminal subtraction; config/tests/CI; and excluded source/gitlink/history/status.
- `bash tests/AgentLocalWorkflow.Tests.sh`: `passed` on the final script/test candidate, including every new focused scenario and all retained merge/gitlink/known/mixed/unknown/force semantics.
- `bash -n` for the four WSL scripts and focused shell test: `passed`. ShellCheck for those five files: `passed`.
- PowerShell cleanup source-shape and CI wiring inspection: `passed`. Native Linux `pwsh` execution/parser: `not run` because `pwsh` is unavailable and installation is prohibited. Windows PowerShell 5.1/native Windows CI: `not run`; operator-owned. No executable PowerShell pass is claimed locally.
- `opencode.json` JSON shape and published schema validation remains `passed` from the fresh unchanged-config receipt above. Fresh OpenCode `1.18.20` `debug config --pure` resolution remains `passed`, with exact `csharp-ls`, no deny plugin, and no Bash/web/LSP permission denial. The current long-running session still requires quit/restart before relying on project-config activation.
- Representative local Bash and native `csharp-ls 0.24.0.0` remain `passed`. Focused repository policy remains `passed` 1/1. LSP broker remains `passed` 13/13; these unchanged receipts were not rerun.
- `bash scripts/run-fast-tests.sh`: `passed` with 2,580 passed and 8 expected platform skips: Core 36; Runtime 1,463 passed/8 skipped; Controls 608; DebugHost 89; Zellij 336; LSP Broker 13; LiveSmoke 30; shaping 5. Restore emitted NU1900 vulnerability-feed availability warnings only.
- Product slow tests: `not applicable`; QA repairs remain confined to workflow scripts/tests/docs and final product/Runtime/sample/SidecarEnsure/slow-route/gitlink equality with `dev_local` passed.
- Docs maintenance, conflict/deleted-path/current stale-route scans, `git diff --check`, CI routing agreement, local metadata/no-upstream checks, and `git fsck --no-dangling --no-progress`: `passed`. Remaining remote-publication matches are explicitly historical/operator-only decision bodies under current correction notes.
- Configured external Git remote contact/mutation, local `dev_local` integration, protected-root sync, and actual task-worktree cleanup: `not run` and prohibited for this QA assignment. Disposable local repositories/file remotes were used only by deterministic tests.

## Flat Done Ledger

- [done] Captured the clarified no-remote-mutation outcome and preserved basic development capabilities.
- [done] Selected this file as the sole active correction plan artifact.
- [done] Recorded the comprehensive audit findings, stable baseline, scope, exclusions, mechanism map, first falsifiers, acceptance, and validation routes.
- [done] Closed the implementation evidence questions, completed the Reduction Check, and selected additive subtraction plus narrow reuse/direct repair.
- [done] Additively subtracted the seven-commit overbuilt layer in the required newest-to-oldest order while preserving `495809e7f` and this plan.
- [done] Implemented the configuration, local Git metadata, WSL workflow, final-gitlink, cleanup, restored operator capability, test/CI wiring, and current-authority source candidate.
- [done] Removed the deny plugin, policy test, mandatory execution wrapper, project denial configuration, and live authority dependencies; retained historical evidence only through explicit supersession routing.
- [done] Constructed the required additive local task-branch source handoff represented by this ledger revision; no remote closeout or cleanup was performed.
- [done] QA reconciled the operationally changed tests/docs/CI, repaired the reached cleanup and repeated-merge defects, expanded focused proof, and ran canonical validation.
- [done] Recorded one counted attempt-1 QA completion-claim/review disproof in strategy generation 1 and completed consolidated logical QA attempt 2 without changing strategy.
- [done] Repaired `WF-QA-01`, `QA-CLEAN-01`, `QA-CLEAN-02`, `QA-CLEAN-03`, `QA-CLEAN-04`, `QA-CLEAN-05`, and `U-01` across their complete reached sibling sets.
- [done] Closed the parent/submodule operation, complete discovery, category, link/reparse/nested-Git/tracked/containment, deletion/rescan, recoverability/deinit/removal/force, provenance/order, docs, terminal-subtraction, CI, equality, and status inventory.
- [done] Recorded the three completed review scope labels and consolidated synthesis without copying coordinator-held task identifiers.
- [pending] Obtain a fresh targeted independent hard-risk review of the final additive QA repair; the prior cumulative review applies only through `c2a9b93ec`.

## Manual Blocker And Bypass Ledger

| Item | State | Bypass | Completion effect |
| --- | --- | --- | --- |
| OpenCode restart after config changes | fresh subprocess proof passed; current session restart still required | none; the running session is not activation proof | Does not block the validated candidate; blocks claiming this existing session activated the project config |
| Parent remote metadata restoration | resolved local evidence | no external query; use the trusted repository identity and standard fetch refspec | Does not block implementation |
| Native PowerShell and Windows-native workflow test execution | native Linux `pwsh` unavailable; Windows routes operator-owned | no install and no WSL-to-Windows interop | Native `pwsh` and Windows PowerShell 5.1 are `not run`; shell/static/CI proof remains separate |
| Configured external remote mutation during correction | prohibited | none; disposable local file-remotes are test fixtures only | Any configured external mutation is a workflow failure and cannot satisfy proof |
| Product/SidecarEnsure/upstream change discovered | out of scope | subtract the change; do not validate it as accepted scope | Blocks clean correction handoff until final equality is restored |
| Custom structured tool or host/global hardening | excluded expansion | none | Does not block this reasonable-effort correction |
| Canonical workflow/config proof | passed under QA | no bypass; local disposable fixtures only | Does not block local candidate |
| Hostile concurrent filesystem replacement | excluded operating model | no object-bound attestation fallback | Cleanup is supported only under the documented cooperative-filesystem assumption |
| Fresh targeted hard-risk review | pending independent owner | prior cumulative review ended at `c2a9b93ec`; QA cannot self-certify independence | Next coordinator phase; does not block the additive local QA commit or this QA completion packet |

## Expansion Options

- Adversarial zero-egress enforcement only after a new explicit security requirement demonstrates repository-only no-mutation guards are insufficient.
- Canonical local submodule object storage only if current changed-gitlink work must integrate and survive cleanup without any publication/read reachability.
- Host firewall or global OpenCode changes only under a separately authorized host-security task.

## Next Primary-Agent Action

`Coordinator`: dispatch the fresh targeted hard-risk re-review against the exact committed attempt-2 candidate. Do not activate config claims without an OpenCode restart, mutate the configured external remote, integrate into `dev_local`, or clean up the worktree without separate authority.
