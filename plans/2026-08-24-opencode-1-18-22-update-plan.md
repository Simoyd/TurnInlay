# OpenCode v1.18.22 Selected Sidecar Update Plan

**Status:** Complete — QA accepted, locally integrated, cleanup remediation reviewed, and guarded cleanup finished
**Date:** 2026-08-24
**Outcome:** Update OpenCodeAvalonia's version-locked, custom current-RID sidecar from OpenCode `v1.18.20` to `v1.18.22`, preserve every still-required local upstream patch and runtime contract, prove the exact selected source through the built artifact and live runtime route, and leave a validated local upstream-plus-parent handoff without Internet publication.

## Decisions for Review

- **D-CLEANUP-01 (adopted):** authorize only the current ignored QA owners `upstream/opencode/packages/app/e2e/playwright-report`, `upstream/opencode/packages/app/e2e/test-results`, and `upstream/opencode/packages/sdk/js/tsconfig.tsbuildinfo` for guarded task cleanup. Their repository ignore/producer configuration and current inventory establish generated provenance. Broad report/result/extension globs remain rejected; unignored instances, exact-owner symlinks, tracked content, nested Git metadata, and unknown siblings remain fail-closed.
- **History-preserving integration:** selected Q20 and exact official `v1.18.22` are divergent. Implementation must merge the exact target into a branch at Q20 and retain Q20 first / target second as the real merge parents; version/build conflicts resolve to the target while semantic conflicts preserve current custom owners unless source evidence proves replacement. Final branch/SHA remain implementation evidence.
- **Boundary default:** adopt reached v1.18.21/v1.18.22 fixes under existing owners, but do not add provider/account UX, arbitrary-sidecar compatibility, auto-update behavior, or host-shell features merely because upstream changed those areas.
- **Prompt lifecycle:** adopt upstream's `finish:"unknown"` continuation inside Q20's existing prompt/lifecycle owner. Parent Runtime and Controls already classify `unknown` as nonterminal; add selected-artifact proof that a real built sidecar requests the successor provider turn and does not publish Ready at the intermediate unknown finish.
- **Generated contracts:** adopt the explicit-semver `/global/upgrade` contract without adding a parent updater. Reconcile the custom selected-event HttpApi first, then regenerate OpenAPI/client/SDK outputs canonically; do not hand-preserve an accidental generated-file auto-merge.
- **Provider/account changes:** adopt Vertex continental REP routing, restricted OpenAI-only `textVerbosity`, HTTP(S)-validated device verification URL resolution, the Bedrock dependency update, and the Go upsell-copy correction. Preserve custom `/provider/runtime` and GPT-5.6 OAuth limits `500k/372k/128k`; no real-provider/account proof is required.

## Blockers

- None.

## Human Decisions

- None. The narrow default is an exact `v1.18.22` version upgrade with no compatibility layer, no unrelated upstream feature adoption, and no first-RC scope expansion.

## Constraints And Authority

- `AGENTS.md` is the repository operating and product-boundary authority.
- `plans/README.md` routes the current selected sidecar to `plans/2026-08-21-opencode-1-18-20-update-plan.md`; that ledger is implementation evidence to inspect, not authority to copy blindly.
- Current decisions lock the built-in runtime to the repo-selected custom sidecar, one exact source/version, and current portable artifact RID for first RC. Official/ambient sidecars, arbitrary version negotiation, stale caches, and multi-RID claims remain excluded.
- The implementation must use the assigned task worktree and its initialized `upstream/opencode` checkout. Upstream changes and the parent gitlink/pins must be committed locally; lack of Internet publication is not a local implementation or validation blocker.
- WSL-native commands only. Windows launch, lifecycle, packaging, and UI proof remain operator-owned and must be reported honestly if not run.

## Scope

1. Merge exact official `v1.18.22` into selected Q20 with both histories retained and reconcile every textual or silent overlap.
2. Adopt the reached prompt, provider, account, global-upgrade, dependency, build, and generated-contract changes while preserving all current custom runtime owners.
3. Align the parent gitlink, Runtime and SidecarEnsure identity pins, controlled fixtures, current documentation, and artifact provenance to one final `1.18.22-avalonia.dev` source identity.
4. Prove the new unknown-finish continuation through the exact selected current-RID artifact, then reprove the retained selected-event, compaction/Stop, Task, provider-catalog, lifecycle, build, and cumulative routes.
5. Leave clean local upstream and parent task-branch commits in the retained assigned worktree. Publication and protected-root closeout remain separate later authority.

## Exclusions

- Official-sidecar support, ambient `PATH` fallback, arbitrary sidecar negotiation, automatic update behavior, multi-RID first-RC support, release publication, and Internet mutation.
- Unrelated upstream feature work, speculative compatibility for unknown consumers, provider/account UX, or host-shell changes.
- Windows-native validation performed from WSL; any required Windows checkpoint is an operator handoff.

## Established Baseline Facts

- Parent planning baseline is local `dev_local` commit `aeaad73a6cd7c281a839cc2cd14e8a0bbc177df5`; the assigned workspace is `$HOME/source/repos/worktrees/OpenCodeAvalonia-opencode-1-18-22-plan` on `ai/opencode-1-18-22-plan`.
- The parent records selected upstream source/gitlink `Q20=66744099780f2a379219f23a4eb972e73a91a00f` and stamped identity `1.18.20-avalonia.dev`. Q20 is one additive test-reconciliation commit after real merge `6578e4cfce5a68a34aea36973ecbba4b747e5373`, whose parents are selected Q15 `6f6ad604f49620bfc95de0e9a420e5fec722b9b8` then exact official `v1.18.20` source `7248bc1964b13fa67e601733f89ee9dc6dfa0563`.
- Q20 retains custom owners for physical chronology/provenance, one-message repeated compaction and the 2,000 UTF-16 tool-result boundary, compact catalogs, authenticated HttpApi/global events/workspace routing, ACP/proxy, provider runtime, one Runner/successor, atomic per-call Tool/Task, callback abort, Permission/Question settlement, blocked-rejection terminalization, and Ready publication. It also adopts v1.18.20 compaction, terminal Task-error/resumable-ID, finite retry/WebSocket fallback, provider/workspace, and Core behavior.
- Parent identity owners are the `upstream/opencode` gitlink; `OpenCodeRuntimeSidecarResolver` version/source constants; `SidecarEnsure` version/source/help defaults; controlled Runtime, SidecarEnsure, managed-WSL, and Zellij fixtures; selected-version statements in current docs/decisions; and artifact stamps/detached authorities.
- SidecarEnsure selects `HEAD:upstream/opencode`; a clean final upstream commit must therefore be recorded in a committed parent candidate with aligned pins before forced artifact production.
- Current reusable validation authority requires focused SidecarEnsure tests, a forced source-workspace-cold exact-gitlink current-RID build, `Risk=RuntimeSidecar`, every other reached slow risk group, canonical fast, and—because a selected-version upgrade spans runtime/artifact/build surfaces—the all-slow suite. Source or fake-server tests remain supplemental.
- The v1.18.20 ledger's exact artifact hashes, sizes, source SHA, test counts, and implementation branch name are historical evidence only; the v1.18.22 task must derive and record fresh final identities and outcomes rather than predeclare them.
- Official lightweight tag `v1.18.22` resolves to commit `47b6b6f5f4f9b42d2bce7af1c4e5bf6efaf22ba7`, parent `2a6be0a03b93a6734070e10a6c3b56863475f214`, tree `b3e0c168000e8ff8923226077bed9f29f3622130`, package `1.18.22`, and root package manager `bun@1.3.14`. Official `v1.18.21` resolves to `826d9ad46a22bef0294998e08daa3c4904fea28f`.
- Q20 and the target share merge base `35fe5b7212d6cd69308d4006048740a351d27a52`; neither is an ancestor of the other. The target has 50 merge-base-only commits and Q20 has 92, so a real two-parent merge is mandatory.
- The official v1.18.20-release-tree to v1.18.22 direct comparison changes 209 paths. Q20 changes 181 paths relative to the official v1.18.20 release tree, with eight overlapping paths: the OpenCode package manifest; global HttpApi group/handler; legacy prompt source/test and CLI run test; and generated v2 SDK source/types.
- A read-only `git merge-tree --write-tree Q20 v1.18.22` forecast reports 32 textual conflicts: `bun.lock`, 28 version-bearing package manifests, `packages/opencode/src/session/prompt.ts`, `packages/opencode/test/cli/run/run-process.test.ts`, and `sdks/vscode/package.json`. Global HttpApi and generated SDK overlap auto-merge but still require semantic/generated-drift review.
- Reached official runtime deltas are currently narrow: `finish:"unknown"` continues the legacy prompt loop; Google Vertex `eu`/`us` uses REP endpoints; generic OpenAI-compatible providers stop receiving OpenAI-only `textVerbosity`; account/Core device verification URLs are parsed and restricted to HTTP(S); `/global/upgrade` requires an explicit semantic version and generated SDK/OpenAPI updates; the Go retry upsell copy changes. The remaining official delta is release/dependency metadata and upstream app/console/stats/docs behavior outside the supported product shell.
- Target increases `@ai-sdk/amazon-bedrock` from `4.0.112` to `4.0.158` in Core/OpenCode and updates the frozen lock/Nix hashes. No official target source changes Protocol, Schema, Client, migration, ACP/proxy, compaction catalogs, Runner, Tool/Task, Permission/Question, selected-event producers, or custom provider-runtime producers.
- Q20's custom `test:httpapi` script flags have no lock representation, so target `bun.lock` is the correct whole-file resolution while the custom script flags remain in `packages/opencode/package.json`.
- No custom patch becomes obsolete or upstream-equivalent. The target unknown-finish change complements existing Runtime/Controls nonterminal classification; it does not replace any custom owner. The removed raw upgrade parser is inherited official behavior, not a custom contract.

## Official Delta And Required Disposition

| Mechanism | Principal paths | Required disposition |
| --- | --- | --- |
| Unknown finish continuation | `packages/opencode/src/session/prompt.ts`, prompt and CLI-run tests | Add `unknown` beside `tool-calls` as nonterminal inside Q20's retained prompt/lifecycle implementation. Preserve all physical/provenance, compaction, processor, abort, terminalization, and Ready ownership. Update both direct and subprocess recovery cases. |
| Vertex endpoints | `packages/opencode/src/provider/provider.ts` and tests | Adopt `global`, `eu`/`us` REP, and ordinary regional endpoint selection. No parent endpoint adapter is needed. |
| GPT-5 request options | `packages/opencode/src/provider/transform.ts` and tests | Stop sending OpenAI-only `textVerbosity` to generic compatible providers; retain Codex GPT-5.6 OAuth limits `500k/372k/128k` and their tests. |
| Device verification URL safety | OpenCode account and Core provider plugin source/tests | Resolve origin-rooted URLs against configured server/base paths and reject malformed or non-HTTP(S) URLs. Adopt as upstream behavior only; do not add provider/account UX or credential handling to OpenCodeAvalonia. |
| Global upgrade HttpApi | global group/handler/tests, OpenAPI, v2 SDK | Require explicit valid semver, typed JSON payload, 400 invalid payload/version, 415 unsupported content type, and explicit 500 failure. Preserve custom global-event selectors/registration/filtering/acknowledgement and add no parent updater, auto-update, or negotiation path. |
| Retry copy | `packages/opencode/src/session/retry.ts` and test | Adopt the `$10/month` text. Do not change the current five-retry/jitter/classification/WebSocket or parent SSE-reconnect owners. |
| Dependencies/build | Core/OpenCode manifests, `bun.lock`, Nix hashes | Take target `1.18.22` versions, Bedrock `4.0.158`, exact target lock, and Nix hashes; retain `bun@1.3.14` and Q20's strict HttpApi script flags. |
| Peripheral upstream | app, console, stats, UI, web/docs/localization | Import through exact ancestry only. Do not create Avalonia product, shell, provider/account, release, or validation obligations from these paths. |

## Conflict And Silent-Risk Forecast

- Resolve the 28 version-bearing `packages/**/package.json` conflicts plus `sdks/vscode/package.json` to `1.18.22`; preserve non-version Q20 script customizations and take target Bedrock dependencies.
- Take the target `bun.lock` as a whole after manifest reconciliation, then prove `bun install --frozen-lockfile --ignore-scripts` leaves it unchanged.
- In `session/prompt.ts`, keep Q20's implementation and apply the narrow target `unknown` continuation predicate. Do not take either whole side.
- In `test/cli/run/run-process.test.ts`, retain all Q20 subprocess/lifecycle coverage while adopting target's two unknown-finish recovery-turn expectations.
- Inspect all eight overlapping paths even when Git auto-merges. The prompt test must contain the new target case plus retained Q20 cases; global HttpApi must combine target upgrade behavior with custom event behavior.
- Regenerate OpenAPI/client/SDK outputs from reconciled source. Generated-file linewise merge success is not acceptance evidence.
- Guard silent regressions in custom selected-event eager registration/filter/ack behavior, GPT-5.6 limits, one Runner/successor, one per-call Tool/Task owner, Permission/Question settlement, callback abort, blocked-rejection `finish:"stop"`, and sole Ready publication.

## Semantic Mechanism Map

### M1 — Exact lineage and selected identity

**Flow:** official `v1.18.22` tag/commit -> Q20-first/target-second real merge -> any additive upstream test reconciliation -> parent gitlink plus Runtime/SidecarEnsure pins -> `1.18.22-avalonia.dev` stamp/detached authority/executable -> immutable current-RID launch.
**Acceptance:** Q20 and exact target are ancestors of the final source; the required merge has the recorded tips as its exact ordered parents; package/dev identity, parent gitlink, both pins, controlled fixtures, source-lock plan, stamp, detached authority, executable bytes, and loaded asset agree. Source-only, old-cache, release-version-only, or fake-sidecar substitution fails.

### M2 — Unknown-finish continuation and terminal ownership

**Flow:** selected artifact receives a provider response ending `unknown` -> existing sidecar prompt owner persists a nonterminal assistant turn -> the same run requests a successor provider turn -> final `stop` completes -> selected events/Runtime converge -> Ready publishes only after terminal completion.
**Acceptance:** focused source and CLI subprocess tests prove continuation, current Runtime/Controls classifiers remain nonterminal for `unknown`, and a live selected-artifact test observes two provider requests, no intermediate terminal/Ready outcome, final response projection, and final Ready without a second retry, refresh, or lifecycle owner.

### M3 — Provider/account/global/build delta under retained custom owners

**Flow:** target provider/account inputs and frozen dependencies -> existing provider/model resolution and custom `/provider/runtime` projection; target typed `/global/upgrade` source -> canonical generated clients while custom selected-event/global routing remains unchanged.
**Acceptance:** target Vertex, generic-compatible verbosity, device-URL, upgrade, retry-text, frozen-lock, generated, and typecheck cases pass; custom provider default/context facts, global-event auth/filter/ack, workspace/proxy, Codex limits, and strict HttpApi coverage remain intact. No parent updater, provider/account UX, OpenCodeAvalonia public contract, or dynamic sidecar support is introduced.

### M4 — Artifact intake, runtime proof, and local handoff

**Flow:** clean committed final upstream source -> committed parent gitlink/pins -> SidecarEnsure disposable exact-gitlink frozen workspace -> current portable artifact-RID custom executable -> byte-identical cache/cumulative/app-local copies plus stamps/detached authority -> focused live/risk/cumulative proof -> current docs/ledger -> clean local commits.
**Acceptance:** forced source-workspace-cold production, selected-artifact M2 plus retained route/lifecycle proof, canonical fast/all-slow suites, identity/docs/hygiene checks, and local upstream/parent commits pass. Dependency-cache-cold, Windows, publication, and release proof are not implied.

## Parent Update Inventory

- `upstream/opencode` gitlink.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`: selected dev version and expected source commit.
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`: default dev version, expected source commit, and CLI help text.
- Current controlled version fixtures in `SidecarEnsureIdentityTests`, `SidecarEnsureNativeBunWorkspaceTests`, `SidecarEnsureManagedWslPackageTests`, and `ZellijSampleHostTests`; preserve deliberately stale, malformed, changed-byte, and negative fixtures that are not current-authority expectations.
- `OpenCodeRuntimeSmokeTests`: add or extend exact selected-artifact coverage for unknown-finish continuation before Ready; retain existing source-cut, compaction/Stop, Task, and provider-runtime artifact cases.
- Current identity/proof statements in root `README.md`; `plans/README.md`; `docs/architecture/current-state.md` and `upstream-opencode-investigation.md`; current control/compatibility/release/alpha references; `docs/playbooks/docs-maintenance.md`; and current-status portions of custom-sidecar, current-RID, shared-topology, version-lock, and immutable-launch decisions.
- This plan becomes the v1.18.22 execution/proof ledger during implementation/QA. Do not rewrite the completed v1.18.20 ledger or other historical plans.
- Fresh ignored artifact evidence must be recorded only after production. Never predeclare the final source SHA, tree, artifact hashes, sizes, normalization fingerprint, stamp, authority receipt, or test counts.

## Implementation And QA Sequence

1. **Transfer the existing workspace.** Re-read root/upstream authority; verify the assigned worktree, `ai/opencode-1-18-22-plan`, clean parent state except this plan, detached Q20 submodule, and current local `dev_local` relationship. Reuse this worktree; allocate no second workspace.
2. **Create a compliant upstream branch.** From exact Q20, create one short hyphenated branch of at most three words (for example `sidecar-11822`); verify `origin` and filesystem `local` remain unchanged and do not push.
3. **Reverify the target.** Confirm tag/commit/parent/tree/package/Bun identities and both ancestry directions. Fetch by explicit official URL only if the local tag is missing; do not add/change configured remotes.
4. **Perform the required merge.** Merge exact `47b6b6f5…` into Q20 with `--no-ff --no-commit`, keeping Q20 then target as exact parents. Resolve all 32 forecast conflicts and inspect all eight overlaps using the dispositions above. Do not abort and substitute rebase, squash, cherry-pick, manual porting, partial replay, or replacement history.
5. **Run the earliest falsifier before broad work.** At upstream root run `bun install --frozen-lockfile --ignore-scripts`; from `packages/opencode`, first run the exact `loop continues when finish is unknown` prompt test, then the unknown-stream CLI subprocess cases and `httpapi-global.test.ts`. If the existing prompt/lifecycle owner cannot satisfy target continuation or selected-event/global target semantics, repair that owner before expanding proof.
6. **Close reached upstream mechanisms.** Run focused provider/transform/Codex, account/Core device URL, retry, prompt/message/processor, compaction, Runner, Task/tool-abort, Permission, Question, global HttpApi/auth/workspace/proxy/ACP, and custom selected-event tests. Exact-rerun every repaired failure.
7. **Regenerate and close upstream build contracts.** Run the root generator, client generated check/typecheck/tests, legacy SDK build/typecheck/tests and clean-output check, sdk-next typecheck/tests, Core migration check/typecheck/tests, OpenCode typecheck/full tests/strict HttpApi, root typecheck, `script/build-node.ts`, and exact `OPENCODE_VERSION=1.18.22-avalonia.dev bun run build --single --baseline --skip-install`. Verify no unintended lock/generated/migration drift.
8. **Commit the clean upstream candidate.** Record final source SHA/tree, required merge SHA/exact parents, ancestry, conflict dispositions, source proof, branch, and clean state. Keep it local.
9. **Reconcile the parent authority frontier.** Compare the task branch and current local `dev_local` in both ancestry directions. Already-contained is a no-op; if `dev_local` advanced and diverged, integrate it in this task branch through a real task-first/dev-second two-parent merge and re-evaluate reached proof. Never rebase or replay the task.
10. **Create a committed parent candidate before artifact work.** Record the final gitlink; update `1.18.22-avalonia.dev` Runtime/SidecarEnsure pins/help and current controlled fixtures; add the selected-artifact unknown-finish proof seam; update provisional current identity docs. Commit this coherent parent candidate so SidecarEnsure reads the exact selected gitlink from `HEAD`.
11. **Hand implementation to QA.** QA inherits the exact upstream and parent history, semantically reconciles tests/docs, exact-reruns focused parent failures, and makes only additive commits. Implementation does not claim canonical validation.
12. **Run parent deterministic proof.** Build with sidecar provisioning controlled; run focused `FullyQualifiedName~SidecarEnsure`, Runtime non-slow identity/session/event/lifecycle, Controls non-slow unknown-finish projection, and Zellij current-version fixtures before live artifact proof.
13. **Run the artifact falsifier.** Execute the documented forced SidecarEnsure `--force` route from committed parent `HEAD`. Verify source-workspace-cold exact-gitlink production, unchanged selected source/lock, current portable RID, executable mode, byte equality across fresh cache/cumulative/app-local copies, version/source/RID/name/hash/build inputs, stamp, and detached authority. Do not claim dependency-cache-cold unless separately proven with an empty isolated dependency cache.
14. **Run live and risk proof.** Exact-run the new selected-artifact unknown-finish continuation/Ready case and existing selected-artifact source-cut, provider-runtime, compaction/Stop, and Task cases. Run `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, and `Risk=BuildIntegration`. Run targeted `Risk=RuntimeReconnect` only if final source/parent resolution changed global-event transport ownership; the final all-slow suite still exercises its normal selection.
15. **Run cumulative validation.** Run `bash scripts/run-fast-tests.sh` and `bash scripts/run-slow-tests-with-sidecar.sh` on the final candidate. Use repository watchdogs; diagnose a timed-out named stage rather than widening it by default.
16. **Reconcile docs, ledgers, and handoff.** Replace current `1.18.20` source/proof routing with final v1.18.22 identities while preserving historical evidence. Run stale-current-identity, diff/conflict, generated-drift, known-secret/private-artifact, ignored-output, gitlink/pin/ancestry, and clean-state checks; finish this ledger and create the final local parent handoff commit. Retain the worktree and both local branches because publication/closeout is not requested.

If implementation changes strategy while retaining an implicated source owner, lifecycle/order, selected-event handoff, gitlink/artifact path, or proof burden, run a lightweight Reduction Check before adding machinery. Compare patching the current owner, subtracting optional machinery, and reimplementing only the affected mechanism from the stable baseline.

## Executable Proof Matrix

| Layer | Command / proof | Acceptance predicate |
| --- | --- | --- |
| Target identity | Git tag/object/package inspection | Exact `47b6b6f5…`, parent/tree, lightweight tag, package `1.18.22`, Bun `1.3.14`; configured remotes unchanged. |
| Merge structure | Exact-parent and ancestry checks | Required merge parents are Q20 then target; final source contains both and no replacement history. |
| Frozen install | Upstream root: `bun install --frozen-lockfile --ignore-scripts` | Target lock is accepted and remains unchanged. |
| Earliest falsifier | `packages/opencode`: exact unknown-finish prompt test | One existing prompt/lifecycle owner continues after `unknown`; failure stops broad expansion. |
| CLI/global conflict proof | `bun test test/cli/run/run-process.test.ts -t "unknown stream finish"`; `bun test test/server/httpapi-global.test.ts` | Text/JSON subprocess recovery and typed explicit-semver upgrade coexist with custom global event behavior. |
| Provider/account/retry | `packages/opencode`: provider, transform, Codex, account, retry tests; `packages/core`: provider plugin test | Target fixes pass; GPT-5.6 limits and no-provider-UX boundary remain. |
| Retained lifecycle | `packages/opencode`: prompt, message-v2, processor, compaction, Runner, Task, tool-abort, Permission, Question tests | Unknown continuation does not create a second lifecycle/retry/Ready owner or regress custom mechanisms. |
| HttpApi/routing | Global, SDK, authorization, workspace-routing, proxy, ACP, selected-event tests plus strict `bun run test:httpapi` | Target upgrade contract and custom auth/global-event/workspace/proxy contracts agree with no skipped/missing cases. |
| Generated contracts | Root `bun run script/generate.ts`; client `bun run check:generated`; SDK build/drift checks | Canonical outputs contain target upgrade and all custom selected-event/routes; rerun is clean. |
| Upstream broad | Package-local typechecks/tests; Core migration; root `bun typecheck`; OpenCode `bun run script/build-node.ts` | Full reached source/build/dependency closure passes without unintended tracked drift. |
| Exact source build | `packages/opencode`: `OPENCODE_VERSION=1.18.22-avalonia.dev bun run build --single --baseline --skip-install` | Clean final source emits the exact custom identity. |
| Parent deterministic | Controlled solution build; focused SidecarEnsure; reached Runtime/Controls/Zellij tests | Gitlink, pins, fixtures, nonterminal classifiers, source identity, and consumers agree before live proof. |
| Forced artifact | SidecarEnsure command in `docs/playbooks/test-selection.md` with `--force` | Committed exact-gitlink current-RID executable/stamp/detached authority agree; source-workspace-cold is proven. |
| Live selected artifact | New unknown-finish continuation/Ready case plus existing source-cut, provider-runtime, compaction/Stop, and Task cases | Real selected sidecar exposes target M2 and retained custom routes/lifecycle; local fake provider is input only, not a sidecar substitute. |
| Risk groups | `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, `Risk=BuildIntegration`; conditional targeted `Risk=RuntimeReconnect` | Reached artifact/lifecycle/build seams pass; reconnect remains unchanged unless directly reached. |
| Cumulative | `bash scripts/run-fast-tests.sh`; `bash scripts/run-slow-tests-with-sidecar.sh` | Final candidate passes canonical fast and all-slow; every observed failure is accounted for and exact-rerun after repair. |
| Handoff hygiene | Diff/conflict/stale-identity/generated/secret/private-artifact/gitlink/pin/ancestry/clean-state checks | One current identity; clean local upstream and parent commits; ignored evidence classified; no Internet mutation. |
| Operator-only | Windows package/UI/managed-WSL and `Risk=RuntimeWslLifecycle` | No newly reached requirement. Report `not run` from WSL unless separate operator evidence is supplied. |

## Acceptance Criteria

- The final upstream source descends from a verified Q20-first/official-v1.18.22-second merge and emits package/dev identity `1.18.22` / `1.18.22-avalonia.dev`.
- Target unknown-finish, Vertex, verbosity, device-URL, global-upgrade, retry-copy, Bedrock/lock, and generated-contract changes land under the dispositions above.
- The selected artifact performs a successor provider request after `finish:"unknown"`, does not publish Ready at that intermediate boundary, and converges final text/Ready after a terminal response.
- Existing physical chronology/provenance, compaction/catalogs, selected-event/auth/workspace/proxy, provider runtime, GPT-5.6 limits, Runner, Tool/Task, Permission/Question, abort, rejection, and Ready owners remain covered without duplicate paths.
- Parent gitlink, Runtime pin, SidecarEnsure pin/help, controlled fixtures, current docs, package version, frozen source/lock inputs, stamp, detached authority, and current-RID executable agree on the same final source.
- Focused/full upstream, exact source build, parent deterministic, forced exact-gitlink artifact, selected-artifact live, risk-targeted, canonical fast, and all-slow outcomes are recorded honestly. Source-only and fake-server-only evidence is supplemental.
- Clean local upstream and parent handoff commits exist in the retained assigned worktree. Internet publication, protected-root integration, cleanup, Windows proof, real-provider quality, and multi-RID release proof are not claimed.

## Flat Done Ledger

### QA Execution Evidence

- **Inherited candidate identities:** upstream merge/source `ad194a862a5b125cd6c1130ecba23b48bbe54e60`, tree `490d31802515d123e424e5bbfd19af603c2d8854`, exact parents selected Q20 `66744099780f2a379219f23a4eb972e73a91a00f` then official v1.18.22 `47b6b6f5f4f9b42d2bce7af1c4e5bf6efaf22ba7`; inherited parent QA tip `444093be1cd93b7b046558c0aa26a5e740f3c934`, tree `a8bee382096f75e1176a98621b7e48ea37630036`, on `ai/opencode-1-18-22-plan`. Both repositories remained tracked-clean throughout proof. No upstream QA repair or commit was required. The final additive parent ledger commit is the commit containing this evidence and is recorded by Git history and the QA receipt.
- **Terminal subtraction:** `none`. Current controlled source, fixtures, and docs select v1.18.22. Retained v1.18.20/Q20 values are historical provenance, completed historical ledgers, or deliberate negative fixtures; no current route depends on the old identity, a raw unknown terminal, a latest-value fallback, or planning-only final state.
- **Upstream focused proof:** frozen `bun install --frozen-lockfile --ignore-scripts` passed under Bun 1.3.14 with no lock drift. Unknown prompt passed 1/1; CLI unknown text/JSON passed 2/2; global HttpApi passed 4/4. Provider/transform/Codex/account/retry passed 612/612; prompt/message-v2/processor/compaction/Runner/Task/tool-abort/Permission/Question passed 422 with two expected skips; SDK/auth/workspace/proxy/ACP/selected-event passed 264/264; Core plugin/provider/device-URL siblings passed 259/259. Two initial CLI cases and one initial client-generator command failed only because nested subprocesses could not resolve an existing Bun omitted from noninteractive `PATH`; exporting the repository-approved `$HOME/.bun/bin` route produced the exact passing reruns without source change.
- **Upstream canonical closure:** canonical root generation produced no drift. Client generation/typecheck/tests passed 16/16; legacy SDK build/drift/typecheck/tests passed 1/1; sdk-next typecheck/tests passed 5/5. Core migration/typecheck/full passed 1,103/1,103. OpenCode typecheck/full passed 3,385 with 22 expected skips and one todo across 3,408 tests; strict HttpApi coverage/auth/effect each passed 216 with zero fail/skip/missing/extra. Root typecheck passed 30/30 tasks, `script/build-node.ts` passed, and exact `OPENCODE_VERSION=1.18.22-avalonia.dev bun run build --single --baseline --skip-install` passed current and baseline Linux x64 version smokes. Lock, generated, migration, and tracked source remained unchanged.
- **Parent deterministic proof:** controlled solution build with sidecar provisioning disabled passed with zero warnings/errors. Focused SidecarEnsure passed 350 with one expected Windows-only skip; Runtime non-slow passed 1,463 with eight expected skips; Controls non-slow passed 611/611, including `unknown` nonterminal classification; Zellij non-slow passed 336/336.
- **Forced artifact proof:** the documented committed-HEAD `--force` command passed from a fresh disposable exact-gitlink source workspace. This is source-workspace-cold with existing dependency caches retained; dependency-cache-cold is not claimed. Stamp generation time is `2026-08-25T12:56:59.7265350+00:00`; identity hash is `CB3612468833F7E1204291A28EABF518B6AF780FE90676B01E8592DBC2577799`. It records package `1.18.22`, version `1.18.22-avalonia.dev`, source/gitlink `ad194a862a5b125cd6c1130ecba23b48bbe54e60`, RID `linux-x64`, distribution `opencode-linux-x64-baseline`, executable `opencode`, authoritative workspace `packages/opencode`, frozen install and exact custom-version build commands, Bun 1.3.14, source-lock/Bun-lock SHA-256 `7810480724772C8DA828F036AEFB57FBFEA2796093B76B0B2D3FB23B3856E512`, plan fingerprint `CE96FAEDCBC818ADF075E49F2D9899A6BFA5406EFE313292B2281AB9C003F1DE`, normalizer SHA-256 `E071322DCDDD6A6F4102207D879A115F67C884EF0D26CCAD0307CB81AE4D5C37`, zero mutable pins, and zero changed normalized files.
- **Ignored artifact snapshots:** cache, cumulative, and refreshed DebugHost executables are byte-identical: 184,936,576 bytes, mode `0755`, SHA-256 `77DE7CFA4EDF2EF1061FCAD4B52EDC70BA47CB7F7D4EE30E41A8A94B047A3CB0`; all report `1.18.22-avalonia.dev`. Cumulative and DebugHost detached authorities are byte-identical: 231 bytes, mode `0600`, SHA-256 `79AC3166367DACAA49C4CFCCB7FC402FB2DF9F1926C5226F0962909B822EC671B`. Cache stamp: 2,478 bytes, mode `0600`, SHA-256 `E8CBEB476624DC1D985932E3C85E3F3F54D5D887884EAF3F609D18394D3C61C6`; cumulative stamp: 2,603 bytes, mode `0600`, SHA-256 `FC8AB42BC35AA7951ECE1594360CF54C064286918EEE9E9216CAC64CCBADE6D9`; DebugHost stamp: 2,616 bytes, mode `0600`, SHA-256 `760D04EC0702B8E947B49D040D1BC0898CE4909E37DBED64E74F390333BF6DE8`. Stamp bytes differ only by copy metadata/path; identity and executable facts agree. These are ignored local QA outputs, not release artifacts, and remain intentionally uncommitted.
- **Live and risk proof:** the selected-artifact set passed 6/6: unknown-finish continuation, both source-cut event topologies, provider-runtime catalog, compaction/Stop handoff, and Task receipt/resume/isolation/pagination. The unknown case observed exactly two provider requests, no Ready/Faulted/Disposed publication before final response release, final text projection, and final Ready. `Risk=RuntimeSidecar` passed 74/74, `Risk=RuntimeLifecycle` passed 12/12, and `Risk=BuildIntegration` passed 1/1. Targeted `Risk=RuntimeReconnect` was not applicable because no global-event transport owner changed; the all-slow suite retained normal reconnect coverage.
- **Cumulative proof:** canonical `bash scripts/run-fast-tests.sh` passed 2,583 with eight expected skips (2,591 total). Canonical `bash scripts/run-slow-tests-with-sidecar.sh` passed 59/59: Runtime 38 and Controls 21. Repository watchdogs passed; no test was skipped, retagged, quarantined, or given a wider timeout to hide a failure.
- **Limits and operator-only states:** no new limit, alternate path, compatibility route, updater, provider/account UX, multi-RID owner, or fallback was introduced. Windows package/UI/managed-WSL and `Risk=RuntimeWslLifecycle` were not run from WSL and remain operator-owned. Real-provider/network proof was not required or run. Internet publication, local `dev_local` closeout, protected-root mutation, and cleanup were not requested or attempted.
- **Review state:** QA reconciled the complete M1-M4 mechanism and same-mechanism sibling inventory. Independent scout review and coordinator acceptance remain pending outside this QA execution; they are not represented as completed by this ledger.
- **Independent review and acceptance:** the exact parent `617ff3be5466c9b99200d3e7885d0454bbe6d010` and upstream `ad194a862a5b125cd6c1130ecba23b48bbe54e60` candidate received a complete clean independent review with no findings, unknowns, decision candidates, blockers, or unresolved M1-M4 leads; coordinator QA acceptance followed without candidate mutation.
- **Authorized local closeout:** guarded closeout advanced permanent upstream `dev_local` to `ad194a862a5b125cd6c1130ecba23b48bbe54e60`, parent/protected-root `dev_local` to `617ff3be5466c9b99200d3e7885d0454bbe6d010`, and aligned the protected-root gitlink without Internet mutation. Cleanup then failed closed during artifact classification because canonical upstream QA creates documented disposable `.turbo`, `dist`, and `node_modules` owners below package directories while the classifier recognized those owners only at the upstream root. The retained worktree, branch, submodule, and authorities remained clean and aligned.
- **Cleanup classifier repair:** terminal subtraction is `none`. The additive repair extends the existing generated-owner classifier to root- or package-level upstream `node_modules`, `.bun`, `.turbo`, `.cache`, and `dist`, collapses each leaf to its first generated owner, preserves ignored-only handling for `.opencode` package state, and retains owner/ancestor symlink, nested-Git, tracked-file, unknown-content, and path-escape rejection. `bash -n`, ShellCheck, `git diff --check`, and the complete deterministic `bash tests/AgentLocalWorkflow.Tests.sh` suite passed all 66 cases/groups. Product build/runtime tests are not applicable to this workflow-only additive repair; the accepted selected-sidecar source/gitlink and artifact inputs remain unchanged. The initial repair was committed at `c0ae2fa14132242099802e5d2a8b14f163f8a3d3`; its comprehensive review and exact-owner remediation are recorded below.
- **Cleanup repair review and Reduction Check:** comprehensive independent review `review-58f6390d92c9` verified the existing owner-collapse, `.opencode`, status, symlink/path, tracked/ignored, nested-Git, cross-filesystem, tests, and docs mechanisms but found seven current unknown entries under three generated QA owners. The same-baseline Reduction Check selected an exact allowlist patch: subtraction would violate required guarded cleanup, and reimplementation would add unnecessary destructive surface. D-CLEANUP-01 adopts only those three ignored owners; broad globs and manual deletion remain rejected. `bash -n`, ShellCheck, and `git diff --check` passed; the complete deterministic workflow suite passed all 66 cases/groups; and a classification-only scan of the retained QA worktree reported 115 generated owners and zero unknowns without deletion. Two intermediate fixture assertions failed closed because the fixture first lacked the real ignore rules and then treated directory- and file-pattern symlinks as one Git status class; fixture-only corrections preserved ignored-only product enforcement, and exact reruns passed. At that checkpoint targeted review, re-closeout, and guarded cleanup were still required.
- **Targeted cleanup review:** exact-owner remediation commit `441e34b42f079b70e008b46f5f047783dc885db9` received clean targeted review `review-eeb6983b8d61`. The review confirmed all seven entries map only to D-CLEANUP-01's three exact owners, broad/unignored/sibling paths remain rejected, symlink/tracked/nested-Git/unknown/path/cross-filesystem guards remain intact, and the live non-deleting inventory remains 115 owners with zero unknowns. P1-DC-01 is resolved; no blockers, unknowns, decision candidates, expansion signals, or same-mechanism leads remain. At that checkpoint re-closeout and guarded cleanup were still required and were not preclaimed.
- **Final local closeout and cleanup:** guarded re-closeout advanced parent/protected-root `dev_local` to `97ca461d862b97f28dc32c1907e8f5d56454ea25` while permanent upstream `dev_local` remained `ad194a862a5b125cd6c1130ecba23b48bbe54e60`; the protected-root gitlink and initialized submodule were aligned without Internet mutation. Guarded cleanup classified 115 generated owners with zero unknowns, prevalidated and removed those owners, deinitialized the task submodule, restored protected-root submodule readiness after each removal transition, used the documented single guarded-force worktree removal after normal Git refusal, and removed `ai/opencode-1-18-22-plan` plus its provenance. Final verification found the protected root clean at `97ca461d8…`, permanent upstream clean/contained at `ad194a862…`, and the original task path/branch absent.

- [x] Allocate the exclusive planning worktree and create the bootstrap artifact.
- [x] Establish exact target/source identities, divergence, required merge ordering, direct delta, overlap, and conflict forecast.
- [x] Inventory retained custom owners, parent identity consumers, current docs, and proof surfaces.
- [x] Audit target prompt/provider/account/global/dependency/generated changes and classify same-mechanism siblings.
- [x] Select the minimal implementation shape, earliest falsifier, selected-artifact predicate, validation matrix, and handoff route.
- [x] Reconcile the plan against user outcome, authority, exclusions, and speculative-scope guardrails.
- [x] Implementation created and locally committed the exact upstream candidate and committed parent gitlink/pin candidate; QA retained the transferred selected-artifact test after semantic inspection.
- [x] QA reconciles tests/docs, proves the exact current-RID artifact/runtime route, runs risk/cumulative validation, and commits additive closure.
- [x] Final ledger records exact source/artifact/test/handoff evidence and honest unrun/operator-only states.

## Manual Blocker And Bypass Ledger

| Item | State | Required handling | Bypass status |
| --- | --- | --- | --- |
| Exact official target | Available and verified locally as `47b6b6f5…` | Preserve exact object and ordered merge ancestry | No bypass |
| Current-RID custom artifact | Built and proven for v1.18.22 | Forced exact-gitlink source-workspace-cold build, byte/copy/stamp/authority checks, selected-artifact cases, risk groups, fast, and all-slow passed. | No bypass used |
| Credentials/real provider | Not required | Use a local fake provider only as controlled input to the real selected sidecar artifact test; do not inspect credentials or claim provider quality. | Not applicable |
| Windows-native lifecycle/UI/package proof | Not newly reached; operator-owned | Do not invoke Windows interop from WSL. Report existing checkpoint `not run` unless separate Windows-native evidence is supplied. | WSL bypass prohibited |
| Internet publication | Not requested | Ordinary local closeout mutates only exact filesystem `local`; Internet publication remains separate. | No bypass |
| Local closeout / cleanup | Complete | Upstream-first and parent-local integration, protected-root alignment, generated-owner cleanup, submodule deinit/restoration, worktree removal, branch removal, and final containment proof passed. | Initial guard/review failures stayed fail-closed; no manual deletion bypass used |

## Expansion Options

- Multi-RID packaging/publication/signing, official or arbitrary-sidecar compatibility, parent auto-update UX, provider/account UX, real-provider response quality, and Windows-native managed-WSL/UI evidence require separate explicit promotion.
- Upstream app/console/stats/TUI/web changes remain ancestry-only and do not expand the reusable Avalonia product boundary.

## Planning Reconciliation And Handoff

- **Synthesis:** complete for exact lineage, M1-M4 producer-to-consumer ownership, all reached official changes, retained custom siblings, 32 textual conflicts/eight overlaps, parent identity consumers, exact artifact handoff, failure behavior, docs, proof, and local commit boundaries.
- **Important defaults:** Q20-first/target-second real merge; target version/lock/dependency state; narrow unknown-finish integration into the existing owner; canonical regeneration; fresh selected-artifact proof; no parent code change unless focused evidence requires it.
