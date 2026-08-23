# Dev-Local Workflow Scope Correction Plan

**Status:** WF-RC2-DOC-01 repaired; coordinator-owned final docs/commit targeted re-review pending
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

- None for the local QA repair, proof, or additive handoff. Coordinator-owned targeted independent re-review remains pending and is not self-certified by this owner.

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
- The coordinator-synthesized canonical barrier outcome is `materially-different`. Strategy generation 2 began at within-generation failure count `0` / logical attempt `1`; the later attempt-1 and attempt-2 claim/review results are recorded below. No counter increment is independently applied by QA.
- Generation-2 selected causal signature remains: (1) documentation truth is a finite current-authority graph whose workflow matches are ownership-classified; (2) cleanup truth is one generic exact-Git-path predicate per retained language, aggregated across parent and initialized submodule and consumed before destruction; (3) final-gitlink durability is independently consumed by every normal destructive entry point from exact allocation-base provenance; and (4) proof is organized by semantic family × repository role × destructive caller/preservation.
- The exact generation-2 QA COMPLETE CLAIM at `1629b3d8fb554bc5e1d377b418ac2693039b9264` plus its complete whole review was directly disproved by `QA-GIT-OP-01` and `WF-G2-QA-01`. The pair is one canonical claim/review failure: generation-2 within-generation failure count is `1`; lifetime generation-1 failures remain `2`; barrier 1 remains `materially-different`; this is logical attempt `2`. QA applies no independent counter increment.
- Provisional QA commit `fbc1085827945f29e6d8754d5e86c69640b1c653` made the next canonical claim, but barrier-2 review disproved its proof/docs closure: the full Bash harness could not reach terminal success because the contained changed-gitlink fixture asserted a Live Smoke file it never created; the early initialized-submodule fixture lacked allocation provenance and accepted any nonzero exit; and both designated plans claimed proof/review/commit state that the candidate did not establish. This is the second counted generation-2 canonical claim/review failure. Generation-2 counted failures are `2`; generation-1 lifetime failures remain `2`; QA applies no independent counter increment. The packet did not supply a new logical-attempt ordinal, so this ledger identifies the current work as the user-authorized post-second-failure repair rather than inventing one.
- Barrier 2 concluded `no-distinct-viable-route`: production ownership and the selected causal signature remain substantially sound, and the least route is proof-fixture plus durable-ledger repair. The user explicitly authorized that same-strategy route. No production owner, lifecycle, synchronization, fallback, retry, technical limit, compatibility path, or second engine changed.
- The exact canonical claim at `196a8126a43691a1ca0176aba5f1a816fa316636` plus the complete workflow final review was directly disproved by `WF-RC2-PROOF-01`: the full initialized changed-gitlink fixture and its cause-blind expected-failure siblings accepted any nonzero exit instead of proving their named gate. This is the third counted generation-2 canonical claim/review failure. Generation-2 counted failures are `3`; generation-1 lifetime failures remain `2`. This targeted continuation applies no independent counter increment and preserves barrier 2's `no-distinct-viable-route` outcome.
- The exact canonical owner claim at `8eadc99820b21d76401f2643baa7f712a92f2ef5` plus the complete targeted review was directly disproved by `WF-RC2-DOC-01`: the active preservation summary universalized state retained by fixtures that intentionally reject only after an earlier authorized cleanup stage. This is the fourth counted generation-2 canonical claim/review failure. Generation-2 counted failures are `4`; generation-1 lifetime failures remain `2`. The coordinator supplied that count; this docs-only continuation applies no independent counter increment, preserves barrier 2's `no-distinct-viable-route` outcome, and does not invent a new logical-attempt ordinal.
- Reduction Check: `not-triggered`. The user-authorized patch preserves production state owners, lifecycle, ordering, synchronization, and diagnostics. It changes only test-fixture prerequisites and cause discrimination; no production abstraction, retry, fallback, technical limit, alternate path, evaluator service, or second harness was added. The repaired early operation-state and contained changed-gitlink falsifiers passed without invalidating the selected causal signature.

## Generation-2 Logical-Attempt-2 Repair Inventory

| Finding | Root mechanism and complete repair | Focused proof state |
| --- | --- | --- |
| `QA-GIT-OP-01` | PowerShell recovery treated path absence as authority to prune retained registration. Automatic pruning is subtracted from `Get-WorkflowWorktreeRemovalOutcome`; absence is complete only when registration is already absent after a prior guarded Git-managed removal. Absent/residual recovery callers report postcondition inspection rather than pruning, while the existing explicit prune remains after guarded removal and operation-state consumption. | `passed` source/order proof; deterministic aged/prunable absent registration with `rebase-merge` admin provenance and absent/unregistered success are added to `WorkflowScripts.Tests.ps1`; native execution remains dependent on an already-installed PowerShell engine. |
| `WF-G2-QA-01` | Normal WSL cleanup trusted containment without independently consuming final-gitlink durability. It now reads the exact branch-scoped allocation base, validates exact identity/ancestry, and reuses `oca_assert_final_gitlink_unchanged` before Live Smoke/artifact deletion, submodule deinit, worktree remove/prune, branch deletion, or provenance clearing. | `passed` earliest direct contained changed-gitlink fixture with preservation; full fixtures cover initialized submodule/sentinels, missing/invalid base, change-then-restored success, and unchanged success. |

### WF-RC2-PROOF-01 Cause-Oracle Repair

- **Bash cause-sensitive inventory — 68 checks.** One early initialized-submodule `rebase-merge` rejection, one early contained changed-gitlink rejection, 24 parent/submodule operation-entry matrix checks, one linked-parent end-to-end operation rejection, one ordinary changed-gitlink closeout, eight prepared/unrecorded-history closeout rejections, 12 destructive cleanup rejections, and 20 real-operation predicate checks now capture output and require stable production diagnostics. The diagnostic classes are exact two-parent/provenance, final gitlink durability, parent/submodule operation state, unknown artifact, symbolic-link target/traversal, Live Smoke target/descendant link, nested Git, post-deletion rescan, submodule branch recoverability, missing/invalid allocation provenance, and tracked Live Smoke policy.
- **Bash intentionally generic inventory — 14 native fixture-setup failures.** Three rebase, three `git am`, three cherry-pick, three revert, and two notes-merge commands need only fail to establish real Git operation state. Each is immediately followed by exact Git-owned entry presence and cause-sensitive workflow-predicate proof, then successful continue/abort/quit/reset/commit lifecycle proof. Usage validation, success routes, and the terminal static remote-mutation scan are not expected workflow-gate failures.
- **PowerShell cause-sensitive inventory — 44 checks.** Every named `Assert-Throws` caller now captures all streams plus the exception and requires stable stage/reason fragments; operation-state cases also require the exact operation entry, and destructive artifact/Live-Smoke/recovery/publication/path-identity cases reject directly competing causes where material. No named PowerShell safety-gate assertion remains intentionally generic. Platform capability skips and successful-state assertions are not rejection proof.
- **Preservation by rejection stage.** Gates that reject before destructive work preserve Live Smoke evidence and known-artifact sentinels. Link/path safety gates preserve unsafe linked targets and descendants. A later unknown-artifact rejection may occur after the authorized dedicated Live Smoke removal, as the `cleanup-unknown` fixture proves. Residual-rescan rejection occurs after known-artifact deletion and preserves the reappeared residual plus worktree registration and task-branch state. Collectively—not in every fixture—the suite covers operation markers, external targets, nested Git metadata, initialized submodules, parent/submodule gitlinks and HEADs, cleanliness, worktree registration, task branches, `dev_local`, remote refs, and allocation/merge provenance.
- **Static/CI closure.** The Linux harness enforces 44/44 PowerShell matcher call shapes with at least stage/reason fragments, Bash/PowerShell operation-entry parity, destructive-caller ordering, no automatic absence-prune, two retained Windows `WorkflowScripts.Tests.ps1` CI invocations, the Linux Bash CI invocation, and no ordinary-agent remote-mutation command.

### WF-RC2 Targeted Review Disposition

- `WF-RC2-PROOF-02`: rejected as speculative hardening. Every current Bash and PowerShell caller supplies nonempty expected fragments, so no concrete supported caller can vacuously pass. The helper and tests remain unchanged; hypothetical future misuse is not promoted into current scope.
- `WF-RC2-DOC-01`: admitted and repaired by replacing the universal preservation claim with the staged account above. Source/test behavior, ordering, and executable proof remain unchanged. Coordinator final docs/commit targeted re-review is pending.

The earlier terminal subtraction set was the PowerShell outcome helper's automatic prune block; it remains absent. The post-barrier-2 QA subtraction removed 60 stale active lines from the two designated plans before replacement edits: false pass/closure claims, pending-commit wording, and obsolete next-action text. `tools/OpenCodeAvalonia.OpenCodePolicy`, `tests/OpenCodePolicy.Tests.mjs`, `agent-local-exec.sh`, active deny/no-egress dependencies, and PowerShell automatic absence-prune remain absent. No retained caller depends on automatic pruning: absent registration blocks, already-absent registration succeeds, and existing registered-worktree removal retains its guarded explicit prune downstream.

This WF-RC2 continuation's terminal subtraction removed the active `196a8126` QA-complete, workflow-pass, whole-inventory-closed, and review-ready statements from both designated plans before any test replacement edit. The remaining terminal subtraction set is `none`: obsolete plugin/evaluator/wrapper/deny machinery and automatic absence-prune remain absent, and no negative fixture, preservation assertion, Controls migration, or terminal scan was removed or weakened.

This docs-only `WF-RC2-DOC-01` continuation first subtracted the overbroad active preservation sentence before replacement. Its remaining terminal subtraction set is `none`; the obsolete plugin/evaluator/wrapper/deny machinery and automatic absence-prune remain absent, while `.opencode/` remains retained unknown/tool-owned cleanup-only state.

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

- `WF-RC2-PROOF-01`: `passed` owner proof. The first full run exposed the ordinary changed-gitlink fixture's missing selected checkout; the next run reached the unrecorded-history sibling's stronger exact provenance diagnostic; the following run exposed the full initialized changed-gitlink fixture's unaligned protected-root checkout. Each was a fixture-local prerequisite/oracle defect with unchanged causal signature. After repairing the complete family, early mode and the full Bash harness passed through terminal success. The full route includes one representative case from every rejection family and the exact full initialized changed-gitlink case.
- Workflow/static proof: `passed`. `bash -n` and the full harness prove Bash syntax, the 68 cause-sensitive checks, 14 intentionally generic native setup failures followed by exact predicates, 24 operation-entry role cases, 18 real lifecycle controls, four negative controls, PowerShell matcher/parity/order/CI source checks, terminal subtraction, and no ordinary remote-mutation command. Native Linux `pwsh` is unavailable and Windows PowerShell remains operator-owned, so native PowerShell execution is `not run`.
- `WF-RC2-DOC-01` docs-only proof: `passed`. `git diff --check`, Markdown conflict scanning, active stale-completion/review scanning with historical-match classification, plan/index routing agreement, terminal-subtraction/deleted-path classification, exact source-order and `cleanup-unknown`/residual-rescan fixture comparison, docs-only scope/freshness comparison, ancestry/gitlink/upstream checks, and sensitive/generated-noise review all passed. The successor changes only this active plan; workflow/product/Controls executable reruns are `not applicable`, and no carried executable result is presented as newly run.
- Configuration capability/schema proof: `passed`. The exact tracked `opencode.json` validated against the fetched current published schema; it retains `csharp-ls` for `.cs`/`.csx` and has no project plugin/permission/tool denial. Bash and web retrieval executed, native `csharp-ls 0.24.0.0` executed, and a fresh OpenCode LSP document-symbol process succeeded. The already-running OpenCode session was not restarted, so current-session activation is not claimed.
- `RC2-PB-03` renewed execution: `passed`. Both original Controls cold falsifiers plus representative geometry/command cases passed 4/4 through the canonical helper; focused Controls passed 608/608; canonical fast passed 2,580 with eight expected platform skips; `Risk=TranscriptRendering` passed 126/126; and `Risk=ControlRichSurface` passed 38/38 after current-RID sidecar provisioning. NU1900 vulnerability-feed availability warnings were non-failing.
- Controls/static proof: `passed`. Baseline-to-candidate source-position comparison found exactly 341 in-place `Task.Delay(...)` to `WaitForLayoutAsync(4)` replacements across the eight files (63/16/85/24/1/22/86/44), and exactly 13 retained delays with the reviewed duration manifest. Product, shared harness, specialized readiness owners, retries, timeouts, skips/traits, and Developer Tools remain unchanged.
- `RC2-AB-04` ignored state: `.opencode/` is retained as present ignored unknown/tool-owned state without content inspection. It blocks eventual cleanup pending later quiescent explicit disposition; it does not block QA source/proof. Known `artifacts/` and `bin`/`obj` outputs remain classified disposable but were not cleaned.
- Excluded equality: `passed` against local `dev_local` `bb71c64c6ab911ec7ff37d8ab98725d1ef016208` for `src`, samples, SidecarEnsure, Runtime tests, the slow helper, `opencode.json`, and final gitlink `66744099780f2a379219f23a4eb972e73a91a00f`. Branch allocation base and verified provenance equal `bb71c64c…`; task and `dev_local` have no upstream.
- Controls proof remains accepted/fresh because this successor changes only the two workflow test harnesses and the paired plan/index ledgers; it does not change Controls files, shared harnesses, project/solution selection, canonical fast/slow scripts, or sidecar selection. Carried-forward exact results remain targeted 4/4, Controls 608/608, canonical 2,580 with eight expected platform skips, `TranscriptRendering` 126/126, and `ControlRichSurface` 38/38.
- Configured external mutation, `dev_local` integration, protected-root sync, cleanup/deinit, Windows interop, UI launch, and provider/LLM execution are `not run` and remain unauthorized. The additive local commit identity and postcommit proof belong in the final receipt; no independent re-review is claimed.

## Flat Done Ledger

- [done] Captured the clarified no-remote-mutation outcome and preserved basic development capabilities.
- [done] Selected this file as the sole active correction plan artifact.
- [done] Recorded the comprehensive audit findings, stable baseline, scope, exclusions, mechanism map, first falsifiers, acceptance, and validation routes.
- [done] Closed the implementation evidence questions, completed the Reduction Check, and selected additive subtraction plus narrow reuse/direct repair.
- [done] Additively subtracted the seven-commit overbuilt layer in the required newest-to-oldest order while preserving `495809e7f` and this plan.
- [done] Implemented the configuration, local Git metadata, WSL workflow, final-gitlink, cleanup, restored operator capability, test/CI wiring, and current-authority source candidate.
- [done] Removed the deny plugin, policy test, mandatory execution wrapper, project denial configuration, and live authority dependencies; retained historical evidence only through explicit supersession routing.
- [done] QA reconciled the operationally changed tests/docs/CI, repaired the reached cleanup and repeated-merge defects, expanded focused proof, and ran canonical validation.
- [done] Preserved two lifetime counted generation-1 canonical-claim/review failure pairs across documentation-authority closure and cleanup Git-operation state; recorded barrier 1's incomplete comprehensive attempt, completed specialist scope coverage, `materially-different` outcome, and generation-2's initial logical-attempt-1 state before the later counted attempt-1 disproof.
- [done] Repaired `WF-QA-01`, `QA-CLEAN-01`, `QA-CLEAN-02`, `QA-CLEAN-03`, `QA-CLEAN-04`, `QA-CLEAN-05`, and `U-01` across their complete reached sibling sets.
- [done] Recorded the completed barrier specialist scope labels and consolidated synthesis without copying coordinator-held task identifiers.
- [done] Recorded the generation-2 attempt-1 canonical receipt/review disproof pair as one within-generation failure while preserving lifetime generation-1 count `2` and the materially-different barrier outcome.
- [done] Subtracted absent-path automatic PowerShell pruning and repaired every absent/residual/removal caller and deterministic proof sibling for `QA-GIT-OP-01`.
- [done] Added the independent allocation-base/final-gitlink gate before every normal WSL cleanup mutation and covered direct containment, initialized-submodule preservation, missing/invalid provenance, restored final state, and unchanged state for `WF-G2-QA-01`.
- [done] Preserved the second counted generation-2 claim/review failure at `fbc108582`, barrier-2's no-distinct-route result, and the user-authorized same-strategy proof/ledger repair without independently changing counters.
- [done] Performed the complete post-barrier terminal subtraction before replacement edits and proved every obsolete workflow/config path remains absent.
- [done] Recorded the canonical claim at `196a8126`, its `WF-RC2-PROOF-01` disproof, generation-2 count `3`, unchanged generation-1 count `2`, and unchanged barrier-2 disposition without independently incrementing counters.
- [done] Classified every Bash and PowerShell expected-failure fixture as cause-sensitive or intentionally generic, repaired all reached cause-blind siblings, and preserved every destructive-state assertion.
- [done] Repaired the ordinary and full initialized changed-gitlink fixture prerequisites so clean selected checkouts reach the intended final-gitlink gate.
- [done] Passed early and full Bash workflow proof through terminal success with PowerShell matcher/parity/order/CI static coverage.
- [done] Preserved the `8eadc998`/`WF-RC2-DOC-01` canonical claim/review pair as the coordinator-supplied fourth generation-2 failure while keeping generation-1 lifetime failures at `2` and applying no independent increment.
- [done] Rejected `WF-RC2-PROOF-02` as unsupported speculative hardening and changed no helper or test.
- [done] Subtracted the universal preservation sentence, reconciled the complete active plan to staged cleanup behavior, and left the Controls plan/index unchanged because their current routing and freshness statements remain accurate.

## Manual Blocker And Bypass Ledger

| Item | State | Bypass | Completion effect |
| --- | --- | --- | --- |
| OpenCode restart after config changes | fresh subprocess proof passed; current session restart still required | none; the running session is not activation proof | Does not block the validated candidate; blocks claiming this existing session activated the project config |
| Parent remote metadata restoration | resolved local evidence | no external query; use the trusted repository identity and standard fetch refspec | Does not block implementation |
| Native PowerShell and Windows-native workflow test execution | native Linux `pwsh` unavailable; Windows routes operator-owned | no install and no WSL-to-Windows interop | Native `pwsh` and Windows PowerShell 5.1 are `not run`; shell/static/CI proof remains separate |
| Configured external remote mutation during correction | prohibited | none; disposable local file-remotes are test fixtures only | Any configured external mutation is a workflow failure and cannot satisfy proof |
| Product/SidecarEnsure/upstream change discovered | out of scope | subtract the change; do not validate it as accepted scope | Blocks clean correction handoff until final equality is restored |
| Custom structured tool or host/global hardening | excluded expansion | none | Does not block this reasonable-effort correction |
| Hostile concurrent filesystem replacement | excluded operating model | no object-bound attestation fallback | Cleanup is supported only under the documented cooperative-filesystem assumption |
| Ignored `.opencode/` directory | retained unknown/tool-owned state; contents not inspected | no deletion or general disposable classification | Does not block QA; blocks eventual cleanup until later quiescent explicit disposition |
| Coordinator final docs/commit targeted re-review | pending after additive handoff | QA owner does not self-certify independence | Does not block local proof/commit; blocks coordinator acceptance of `WF-RC2-DOC-01` closure |

## Expansion Options

None. Zero-egress, hostile attestation/TOCTOU, universal future-Git guarantees, custom tools/services/manifests, retries/fallbacks/limits, compatibility paths, local object stores, and host/global hardening remain rejected and unpromoted.
