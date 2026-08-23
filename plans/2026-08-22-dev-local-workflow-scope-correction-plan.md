# Dev-Local Workflow Scope Correction Plan

**Status:** Strategy-generation-2 logical-attempt-2 cleanup repair and Controls prerequisite proved together; additive commit and targeted review pending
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

- None for the combined QA completion packet. The user-authorized Controls prerequisite replaced all 341 classified readiness delays with the existing deterministic layout barrier, preserved the exact 13 time-owned delays, and passed focused, canonical fast, and reached slow-risk proof.
- A fresh independent targeted review of the final additive repair remains a later coordinator phase and is not self-certified by the QA owner.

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

The generation-2 logical-attempt-2 Reduction Check keeps that selected causal model. Direct patching/subtraction is selected for the two cleanup-boundary defects because the existing state owners, lifecycle, ordering, and synchronization remain valid. The PowerShell outcome helper loses its automatic prune branch, and normal WSL cleanup reuses allocation-base provenance plus the existing final-gitlink assertion before deletion. Required operator PowerShell publication/recovery remains separate. Reimplementation, a second operation engine/admin-path resolver, hostile commit attestation/concurrent-filesystem architecture, zero-egress, custom tools, retries/fallbacks, and firewall/global hardening remain rejected expansions.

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

## Strategy-Generation-2 Barrier And Failure State

- Stable baseline: local `dev_local` `bb71c64c6ab911ec7ff37d8ab98725d1ef016208`.
- Strategy generation 1 has two lifetime counted canonical-claim/review failure pairs. Pair 1 starts from the canonical claim at `296fb4dacf6dbf3389b06e570cb25dc5cde00082`; pair 2 ends at frozen candidate `6db3775ff7f57857ffdf47e75cdb32cbbec9be2a`. Both reviews disproved the same two implicated mechanisms: documentation-authority closure was manifestation/file based rather than graph closed, and cleanup operation state was localized to `MERGE_HEAD` rather than generic per-repository Git-owned state. Lifetime counted failures are `2`.
- ROOT-CAUSE barrier 1's comprehensive attempt was incomplete and returned no canonical receipt. Completed specialist coverage slices were **documentation authority**, **Git operation state**, and **least-route/proof**; identifiers remain coordinator-held.
- The coordinator-synthesized canonical barrier outcome is `materially-different`. Strategy generation 2 began at within-generation failure count `0` / logical attempt `1`; the later attempt-1 claim/review result and current logical-attempt-2 accounting are recorded below. No counter increment is independently applied by QA.
- Generation-2 selected causal signature remains: (1) documentation truth is a finite current-authority graph whose workflow matches are ownership-classified; (2) cleanup truth is one generic exact-Git-path predicate per retained language, aggregated across parent and initialized submodule and consumed before destruction; (3) final-gitlink durability is independently consumed by every normal destructive entry point from exact allocation-base provenance; and (4) proof is organized by semantic family × repository role × destructive caller/preservation.
- The exact generation-2 QA COMPLETE CLAIM at `1629b3d8fb554bc5e1d377b418ac2693039b9264` plus its complete whole review was directly disproved by `QA-GIT-OP-01` and `WF-G2-QA-01`. The pair is one canonical claim/review failure: generation-2 within-generation failure count is `1`; lifetime generation-1 failures remain `2`; barrier 1 remains `materially-different`; this is logical attempt `2`. QA applies no independent counter increment.
- Reduction Check: `not-triggered`. Direct subtraction/repair preserves the existing owners and causal mechanism; no retry, fallback, alternate protocol, synchronization owner, or architecture is added. Both earliest focused falsifiers passed without invalidating ownership/order assumptions.

## Generation-2 Logical-Attempt-2 Repair Inventory

| Finding | Root mechanism and complete repair | Focused proof state |
| --- | --- | --- |
| `QA-GIT-OP-01` | PowerShell recovery treated path absence as authority to prune retained registration. Automatic pruning is subtracted from `Get-WorkflowWorktreeRemovalOutcome`; absence is complete only when registration is already absent after a prior guarded Git-managed removal. Absent/residual recovery callers report postcondition inspection rather than pruning, while the existing explicit prune remains after guarded removal and operation-state consumption. | `passed` source/order proof; deterministic aged/prunable absent registration with `rebase-merge` admin provenance and absent/unregistered success are added to `WorkflowScripts.Tests.ps1`; native execution remains dependent on an already-installed PowerShell engine. |
| `WF-G2-QA-01` | Normal WSL cleanup trusted containment without independently consuming final-gitlink durability. It now reads the exact branch-scoped allocation base, validates exact identity/ancestry, and reuses `oca_assert_final_gitlink_unchanged` before Live Smoke/artifact deletion, submodule deinit, worktree remove/prune, branch deletion, or provenance clearing. | `passed` earliest direct contained changed-gitlink fixture with preservation; full fixtures cover initialized submodule/sentinels, missing/invalid base, change-then-restored success, and unchanged success. |

Remaining terminal subtraction set was the PowerShell outcome helper's automatic prune block; it was deleted as the first QA mutation. No retained caller depends on automatic pruning: absent registration blocks, already-absent registration succeeds, and existing registered-worktree removal retains its guarded explicit prune downstream.

## Documentation Authority Closure Inventory

The finite graph was traversed from the required roots and each current workflow edge. Semantic matches were classified across identity, start/acquisition, mutation, closeout, cleanup, and ownership; closure means no unscoped active-ordinary remote route.

| Reached nodes | Classification and disposition |
| --- | --- |
| `AGENTS.md`, `.github/copilot-instructions.md`, `docs/README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/decisions/README.md`, `plans/README.md`, this active plan | Active ordinary routing consistently selects local `dev_local`, local task branches, no agent remote mutation, guarded local closeout, and operator-owned remote publication/recovery. Publication-history and product/release matches are classified product/release-only. |
| `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` | Active ordinary source of current integration/cleanup truth; operator PowerShell capability is explicitly operator-only. |
| `docs/decisions/2026-04-27-no-out-of-repo-writes.md` | Active ordinary protected-root edge repaired from merge-to-`origin/dev` wording to guarded local `dev_local` closeout. Historical Windows path examples remain explicitly historical. |
| `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md`, `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`, `docs/decisions/2026-04-27-agent-completion-integrity-gate.md` | Active ordinary ledger/checkpoint/completion policy; parallel allocation and coordinator integration were repaired to local `dev_local`. Manual evidence cannot override workflow authority. |
| `docs/decisions/2026-04-23-worktree-branch-authority.md`, `docs/decisions/2026-04-23-remote-dev-and-root-fast-forward.md`, `docs/decisions/2026-04-28-agent-workflow-scripts.md`, `docs/decisions/2026-05-08-preflight-first-agent-workflow.md`, `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` | Current correction/supersession headers classify retained `origin/dev`, fetched-start, remote closeout, and Windows cleanup bodies as explicitly historical or operator-only; none is ordinary current authority. |
| `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md`, `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` | Active ordinary local-completion portions require local upstream-plus-parent completion; all publication/push/remote-containment bodies are explicitly operator-only historical closeout context under the 2026-08-22 correction notes. |
| `docs/decisions/2026-07-12-proportional-workflow-coordination-and-purpose-routing.md`, `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md`, `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md` | Active proportional safety/ownership rules; fixed-count and superseded workflow segments are explicitly historical. No ordinary remote integration route. |
| `docs/decisions/2026-05-02-future-consideration-promotion-gate.md`, `docs/playbooks/future-consideration-promotion-gate.md` | Active non-promotion rule with older ask-gated behavior explicitly superseded; remote/product examples are unrelated to ordinary integration. |
| `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/agent-dispatch-prompt-standard.md`, `docs/playbooks/codex-workflow.md`, `docs/playbooks/head-down-implementation-skill.md`, `docs/playbooks/implementation-gap-check-skill.md`, `docs/playbooks/docs-maintenance.md`, `docs/playbooks/test-selection.md` | Active ordinary local workflow/test guidance; remote PowerShell routes are explicitly operator-only and historical examples are labeled. Docs maintenance now records this finite graph and semantic-token classification method without a wording test or scorecard. |
| External `worktree-flow` skill | Reusable precedence edge only; `AGENTS.md` and the current 2026-08-22 decision own repository-specific local `dev_local` parameters. |

Targeted scans found ten retained old-route phrases. Every one is under an explicit correction/supersession or Windows-only/operator context. The two previously unscoped active-ordinary lines were repaired. Final closure: zero active-ordinary remote integration or mutation routes.

## Git Operation-State Closure Inventory

| Family | Exact Git-owned entries | Role/caller closure |
| --- | --- | --- |
| Merge | `MERGE_HEAD`, `MERGE_AUTOSTASH` | Linked parent and initialized submodule; clean/full preflight plus all cleanup callers. |
| Merge/apply rebase and `git am` | `rebase-merge`, `rebase-apply` | Linked parent and initialized submodule; real continue/abort/quit lifecycle proof. |
| Cherry-pick/revert | `CHERRY_PICK_HEAD`, `REVERT_HEAD`, `sequencer` | Linked parent and initialized submodule; real continue/abort/quit lifecycle proof. |
| Bisect | `BISECT_LOG`, `BISECT_START` | Linked parent and initialized submodule; real reset lifecycle proof. |
| Notes merge | `NOTES_MERGE_PARTIAL`, `NOTES_MERGE_REF`, `NOTES_MERGE_WORKTREE` | Linked parent and initialized submodule; real commit/abort proof. Git 2.43 retains an empty worktree directory after the Git command; the lone recognized entry remains blocked until explicit operator resolution and is never auto-deleted. |

- Bash and PowerShell resolve every entry through that repository's actual absolute `--git-path`; resolution/inspection errors fail closed, and presence inspection does not follow the operation entry.
- Bash `oca_assert_clean` and `oca_assert_tracked_clean` reuse the same per-repository predicate. `oca_assert_cleanup_operation_state` aggregates the parent and initialized `upstream/opencode`. PowerShell `Assert-WorkflowNoOperationInProgress` is generic and `Assert-WorkflowCleanupOperationState` is semantically identical at the aggregate boundary.
- Caller closure is complete before Live Smoke deletion, known-artifact deletion/worktree removal, submodule deinit, normal/force worktree removal, pruning, and branch deletion in WSL cleanup and PowerShell normal/fastpath/recovery/direct Live Smoke/direct removal. Source-order assertions prove the shared guard precedes each destructive sequence; force removal rechecks.
- Rejection preserves operation entries, Live Smoke and known-artifact sentinels, parent/submodule paths and tracked cleanliness, worktree registration, task branch, merge provenance, and unchanged gitlink. Negative controls prove `ORIG_HEAD`, `FETCH_HEAD`, `COMMIT_EDITMSG`, and an ordinary stash ref do not block.
- The inventory targets repository-supported Git 2.43/core families. It does not claim hostile attestation/TOCTOU resistance or universal future-Git coverage; future supported-Git changes require inventory review rather than a runtime version gate.

## QA Reconciliation And Validation

- Documentation authority closure: `passed`; exact remaining stale ordinary lines repaired, complete graph classified, zero active-ordinary remote routes.
- Earliest focused falsifiers: `passed`; initialized-submodule clean-index `rebase-merge` and direct contained changed-gitlink cleanup both blocked before destructive action while preservation evidence remained. This continuation reran `bash tests/AgentLocalWorkflow.Tests.sh --early-falsifier-only` successfully after one nonexecuting usage-only invocation with an invalid argument.
- `bash tests/AgentLocalWorkflow.Tests.sh`: this fresh sequential QA owner's complete run and the inherited final runs `passed`; 24 exact operation-entry role cases, 18 real lifecycle controls, 4 negative controls, Bash/PowerShell matrix parity, caller ordering, absent-registration no-prune source proof, direct allocation-base gitlink gating, and every retained merge/gitlink/known/mixed/unknown/link/enumeration/rescan/force scenario. Two earlier complete runs `failed` only while ordering newly added disposable fixtures after terminal fixture states; the harness ordering was repaired without production-mechanism changes.
- `bash -n` for four WSL scripts and the focused test: `passed`. ShellCheck for the same five files: `passed`, including a fresh continuation rerun after the final script state.
- PowerShell deterministic source and CI wiring: `passed` by source inspection and cross-language parity/order assertions. Native Linux `pwsh` execution/parser: `not run` because `pwsh` is unavailable and installation is prohibited. Windows PowerShell 5.1/native Windows CI: `not run`; operator-owned. No executable local PowerShell pass is claimed.
- `bash scripts/run-fast-tests.sh`: `passed` freshly on the combined workflow-plus-Controls candidate with 2,580 passed/8 expected platform skips: Core 36; Runtime 1,463 passed/8 skipped; Controls 608; DebugHost 89; Zellij 336; LSP Broker 13; LiveSmoke 30; shaping 5. Fresh exact Controls proof also passed both original cold falsifiers, representative geometry/command proof, all 608 focused fast Controls tests, `Risk=TranscriptRendering` 126/126, and `Risk=ControlRichSurface` 38/38. Restore emitted NU1900 vulnerability-feed availability warnings only.
- Exact excluded equality against `dev_local` `bb71c64c6ab911ec7ff37d8ab98725d1ef016208` for `src`, samples, SidecarEnsure, Runtime tests, the slow route, `opencode.json`, and `upstream/opencode`: `passed`. Product slow tests: `not applicable` because those product/runtime/artifact surfaces are equal.
- Docs maintenance, conflict/deleted-path/stale-route classification, `git diff --check`, CI routing, local metadata/no-upstream/provenance checks, submodule status, and `git fsck --no-dangling --no-progress`: `passed` before this ledger capture; final post-ledger and commit-state proof remains required below.
- Configured external Git remote contact/mutation, local `dev_local` integration, protected-root sync, actual task closeout/cleanup, OpenCode current-session restart, native PowerShell, and Windows interop: `not run` under this assignment. Disposable local repositories/file remotes were deterministic fixtures only.
- Previous `WF-QA-01`, `QA-CLEAN-01` through `QA-CLEAN-05`, and `U-01` remain closed by inherited candidate proof plus this generation-2 reproof. Generation-2 admitted items A (authority graph), B (generic predicate), C (family/role/caller matrix), D (barrier ledger), and E (exclusions/operating envelope) are complete.
- The prior generation-2 attempt-1 receipt/review pair is recorded above as one within-generation failure. `QA-GIT-OP-01` and `WF-G2-QA-01` are repaired and focused/affected proof is complete in logical attempt 2; combined canonical fast validation now passes, while the additive commit and targeted review remain pending.
- This ledger does not make a canonical QA COMPLETE CLAIM and does not self-certify review acceptance.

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
- [done] Preserved two lifetime counted generation-1 canonical-claim/review failure pairs across documentation-authority closure and cleanup Git-operation state; recorded barrier 1's incomplete comprehensive attempt, completed specialist scope coverage, `materially-different` outcome, and generation-2's initial logical-attempt-1 state before the later counted attempt-1 disproof.
- [done] Repaired `WF-QA-01`, `QA-CLEAN-01`, `QA-CLEAN-02`, `QA-CLEAN-03`, `QA-CLEAN-04`, `QA-CLEAN-05`, and `U-01` across their complete reached sibling sets.
- [done] Closed the parent/submodule operation, complete discovery, category, link/reparse/nested-Git/tracked/containment, deletion/rescan, recoverability/deinit/removal/force, provenance/order, docs, terminal-subtraction, CI, equality, and status inventory.
- [done] Closed the finite authority graph, generic Bash/PowerShell operation predicate, exact family×role matrix, destructive-caller ordering, preservation/negative controls, and required validation/equality/metadata inventories.
- [done] Recorded the completed barrier specialist scope labels and consolidated synthesis without copying coordinator-held task identifiers.
- [done] Recorded the generation-2 attempt-1 canonical receipt/review disproof pair as one within-generation failure while preserving lifetime generation-1 count `2` and the materially-different barrier outcome.
- [done] Subtracted absent-path automatic PowerShell pruning and repaired every absent/residual/removal caller and deterministic proof sibling for `QA-GIT-OP-01`.
- [done] Added the independent allocation-base/final-gitlink gate before every normal WSL cleanup mutation and covered direct containment, initialized-submodule preservation, missing/invalid provenance, restored final state, and unchanged state for `WF-G2-QA-01`.
- [done] Completed every in-packet focused/affected workflow, parser, ShellCheck, source/static/CI, documentation, equality, metadata, and preservation proof available in WSL.
- [done] Diagnosed the canonical Controls failure through exact output inspection, failure-only realized-tree evidence, a dispatcher-barrier causal falsifier, an adjacent exact sibling, clean/rebuild reproof, and fixed-wait family inventory; reverted all temporary Controls mutations and restored excluded equality.
- [done] Completed the user-authorized Controls headless synchronization prerequisite across its closed 341-site readiness family, retained exactly 13 time-owned delays, and passed focused/fast/slow combined proof.
- [done] Canonical fast validation now passes on the combined workflow and Controls candidate; the additive local QA commit is unblocked.
- [done] Fresh sequential QA ownership reverified both admitted workflow findings, the complete Controls closure, all required focused/affected/canonical/slow proof, excluded-tree equality, local provenance/no-upstream state, submodule identity, ignored-artifact classification, and fsck state.
- [pending] Obtain independent targeted review of the generation-2 logical-attempt-2 additive QA candidate.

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
| Canonical fast suite | passed after the user-authorized complete Controls readiness migration | no bypass, retry, larger timeout, or one-test patch was used | Does not block the additive QA commit |
| Hostile concurrent filesystem replacement | excluded operating model | no object-bound attestation fallback | Cleanup is supported only under the documented cooperative-filesystem assumption |
| Independent targeted cleanup-boundary review | pending independent owner | QA cannot self-certify independence | Next coordinator phase after the additive local QA commit; does not block this QA completion packet |

## Expansion Options

None. Zero-egress, hostile attestation/TOCTOU, universal future-Git guarantees, custom tools/services/manifests, retries/fallbacks/limits, compatibility paths, local object stores, and host/global hardening remain rejected and unpromoted.

## Next Primary-Agent Action

`Coordinator`: after the additive local QA commit, dispatch independent targeted review of `QA-GIT-OP-01`, `WF-G2-QA-01`, and the Controls synchronization closure while treating the authority graph and generic operation matrix core as inherited passing evidence. Do not create a review-of-review loop, activate config claims without an OpenCode restart, mutate the configured external remote, integrate into `dev_local`, or clean up the worktree without separate authority.
