# OpenCode 1.18.29 Selected-Sidecar Update Plan

**Status:** QA-complete local handoff candidate
**Date:** 2026-09-06
**Outcome:** Update the repository-selected custom OpenCode sidecar from the current `1.18.22-avalonia.dev` source to an exact OpenCode 1.18.29-based custom sidecar, preserving required fork behavior and proving the resulting current-RID artifact and parent integration locally.

## Decisions for Review

- **History-preserving integration:** current selected source `ad194a862a5b125cd6c1130ecba23b48bbe54e60` and exact official `v1.18.29` commit `16747470f976aca3d362ad730bcd3fe82ecc2c9a` are divergent. Merge the target into a branch at the current selected source and retain current-selected first / official-target second as the exact merge parents. Do not use the release-page parent `02a167e048d3bd7299225068d79e4fce5c830d67`, rebase, squash, cherry-pick, manual replay, or replacement history.
- **Target build state:** resolve version/dependency/package conflicts to official 1.18.29, adopt target patch files and removal of `--conditions=browser`, and use the target `bun.lock` after manifest reconciliation. Preserve the custom strict `test:httpapi --progress --trace` script and environment-scrubbed direct-process CLI test harness.
- **Custom ownership:** retain every existing custom chronology/provenance, compaction, selected-event/HttpApi, environment/auth, provider-runtime, GPT-5.6 limit, Runner, Tool/Task, Permission/Question, blocked-rejection, and Ready owner. Current evidence finds no official 1.18.29 change that replaces one.
- **Tool-test reconciliation:** adapt target-added `packages/opencode/test/session/tools.test.ts` to the custom `registerToolCall` processor contract rather than weakening atomic tool-call registration.
- **Provider timeout ownership:** adopt the official 300,000 ms `headerTimeout` and `chunkTimeout` defaults and `false` disable semantics as upstream provider behavior. They do not change OpenCodeAvalonia Runtime transport deadlines.
- **Test-only headless layout barrier:** use four Render/Background dispatcher passes before the Runtime smoke fixture reads Task visual state. This is the existing proven Controls headless-layout precedent: fewer than four passes were not proven by the cold falsifier, four is the first established bound, and additional passes would add no accepted readiness contract. The barrier has no elapsed delay, retry, timeout, production path, or fallback.

## Blockers

- none.

## Human Decisions

- none. The narrow safe default is the exact 1.18.29 update with retained custom owners, current-RID proof, no compatibility layer, and no product-boundary expansion.

## Constraints And Authority

- `AGENTS.md` is the repository workflow and product-boundary authority.
- `docs/architecture/current-state.md`, current decisions under `docs/decisions/`, and `plans/README.md` define current selected-sidecar policy and routing.
- Built-in runtime support remains custom-sidecar-only, exact version/source/hash/stamp/authority locked, and first-RC current-RID only.
- This is an upstream/submodule task. Implementation must use the retained assigned worktree, create a clean local upstream commit, record its gitlink and aligned parent pins in a local parent candidate, prove the exact artifact, and finish local parent validation/commit without requiring Internet publication.
- Internet publication, Windows interop, Windows-native launch/lifecycle/UI proof, release work, multi-RID expansion, and unrelated product refactoring are excluded unless separately authorized.
- Planning may edit only this plan artifact. Product, test, configuration, other documentation, Git history, and external systems remain unchanged during planning.

## Scope

1. Merge exact official OpenCode v1.18.29 into the current selected custom source with both histories retained and every textual or silent overlap reconciled.
2. Adopt the reached provider/session, V2 config/Azure auth, database recovery, Bedrock/Anthropic reasoning, tool, Copilot/Codex, timeout, dependency/build, and generated-contract changes under existing owners.
3. Align the parent gitlink, Runtime and SidecarEnsure source/version pins, controlled fixtures, current documentation, and artifact provenance to one final `1.18.29-avalonia.dev` identity.
4. Prove the exact committed source through a forced current-RID artifact build and the selected runtime route, then reprove affected and retained custom mechanisms.
5. Produce clean local upstream and parent handoff commits. Internet publication, local `dev_local` closeout, and cleanup remain separate later operations requiring explicit authority.

## Exclusions

- Official-sidecar fallback, ambient `PATH` acquisition, dynamic sidecar negotiation, arbitrary custom suffixes, old-cache compatibility, or weakening fail-closed provenance checks.
- Multi-RID support or release/publication packaging beyond existing current-scope paths.
- Host-shell, control UI, provider-account UX, or unrelated runtime behavior changes.
- Compatibility machinery for hypothetical consumers or historical plan shapes.

## Established Baseline And Source Findings

- Parent baseline is local `dev_local` `579853694cd5dbad86ebb25040cb42bdd8fb7711`; the assigned workspace is `$HOME/source/repos/worktrees/OpenCodeAvalonia-opencode-1-18-29-plan` on `ai/opencode-1-18-29-plan`.
- Parent gitlink and operational pins select custom source `ad194a862a5b125cd6c1130ecba23b48bbe54e60`, tree `490d31802515d123e424e5bbfd19af603c2d8854`, stamped version `1.18.22-avalonia.dev`, and ordered parents Q20 `66744099780f2a379219f23a4eb972e73a91a00f` then official v1.18.22 `47b6b6f5f4f9b42d2bce7af1c4e5bf6efaf22ba7`.
- Official lightweight tag `v1.18.29` resolves to `16747470f976aca3d362ad730bcd3fe82ecc2c9a`, parent `02a167e048d3bd7299225068d79e4fce5c830d67`, tree `6d8cc725d9c0945d7259b78e2f60cdec6c493a26`, package version `1.18.29`, and root package manager `bun@1.3.14`.
- Official v1.18.29 is 130 official-comparison commits ahead and one release-topology commit behind v1.18.22, while current custom and target share merge base `2a6be0a03b93a6734070e10a6c3b56863475f214`. Neither selected tip contains the other, so a real two-parent merge is mandatory.
- The official v1.18.22-to-v1.18.29 comparison changes 308 files (`+15,260/-2,602`). Current custom changes 181 files relative to official v1.18.22. A merge-base forecast finds 43 overlapping paths and 31 likely textual-conflict paths/58 hunks: `bun.lock` (28 hunks), 28 version-bearing package manifests plus `sdks/vscode/package.json`, and `packages/opencode/test/lib/cli-process.ts`.
- Fourteen retained-custom paths also appear in the official delta, including the OpenCode manifest, session processor/tools, Copilot/Codex, CLI-process and session/LLM tests, database migration test, generated OpenAPI/v2 types, GitHub handler, app authority, and web config documentation. Every overlap requires semantic inspection even when Git auto-merges.
- Target-added `packages/opencode/test/session/tools.test.ts` assumes the official processor surface and is the known silent incompatibility with custom atomic `registerToolCall` ownership.
- Final merge/source SHA, tree, artifact hashes, stamps, normalized-build fingerprints, sizes, and test counts are implementation evidence and must not be predeclared.

## Official Delta And Required Disposition

| Mechanism | Reached change | Required disposition |
| --- | --- | --- |
| Provider routing/session identity | Parent-session header placement, Cloudflare AI Gateway fixes, SSE cancellation handling | Adopt under existing session/provider owners; preserve Task provenance, selected-event transport, and one Runtime reducer. |
| V2 config and Azure auth | V2-to-V1 compatibility and Azure CLI auth without the temporary Bun dependency | Adopt source/tests only; do not add parent provider/account UI or credential handling. |
| Database recovery | Recover legacy Drizzle history and default missing workspace names | Adopt and prove beside custom compaction-region migration in Core migration tests. |
| Bedrock/Anthropic reasoning | Filter unreplayable reasoning, SDK updates, thinking-block binding/opt-out/diagnostics, `none` effort | Adopt while preserving the custom processor `step-finish`, provenance sanitization, and Runtime reasoning normalization owners. |
| Tool lifecycle | Empty apply-patch move omission and preservation of original running-tool `time.start` | Adopt inside existing atomic Tool/Task registration and abort ownership; adapt the target test fixture, not production ownership. |
| Provider timeouts | 300,000 ms default header/chunk timers with `false` disable behavior | Adopt upstream schema/source/tests; do not alter parent Runtime deadlines or add negotiation. |
| Copilot/Codex | Interaction ID and integer/major-minor GPT recognition | Adopt while retaining provenance-derived Copilot initiator and explicit GPT-5.6 `500k/372k/128k` limits/exclusion. |
| Dependencies/build | Bedrock `4.0.166`, Anthropic `3.0.111`, GitLab provider `6.13.0`, exact patches/lock, removal of browser conditions | Take target versions, patches, commands, and lock; retain custom HttpApi flags and CLI environment/process isolation. |
| Generated contracts | Timeout schema/docs plus OpenAPI/v2 type updates | Regenerate canonically from reconciled sources; linewise merge success is not acceptance. |
| Peripheral app/TUI/web/stats/release changes | Imported by target ancestry | Retain ancestry without creating Avalonia shell, release, provider UX, or product-contract work. |

## Semantic Mechanism Map

### M1 — Exact lineage and selected identity

**Flow:** exact official v1.18.29 tag -> current-selected-first/target-second merge -> clean local upstream commit -> parent gitlink plus Runtime/SidecarEnsure pins -> `1.18.29-avalonia.dev` stamps and detached authorities -> current-RID immutable launch.
**Acceptance:** exact parents/ancestry and all package, gitlink, pin, stamp, source, RID, executable-name/hash, build-provenance, authority, cache, and app-local facts agree. Official, stale, release-only, arbitrary-suffix, source-launch, or ambient binaries remain rejected.

### M2 — Provider/session/config/database delta

**Flow:** official provider/session/config/database inputs -> existing provider resolution, session ownership, migrations, and custom `/provider/runtime` output -> existing parent normalized consumers.
**Acceptance:** target gateway, parent-session, cancellation, Azure/config, migration, and timeout tests pass; custom provider facts, session/Task provenance, compaction migrations, selected-event semantics, and separate parent transport limits remain intact without another owner.

### M3 — Tool/reasoning/Copilot lifecycle under retained custom owners

**Flow:** model/tool/provider updates -> custom SessionTools registration and callback abort -> existing processor/Runner/Permission/Question settlement -> persisted messages/events -> Runtime/control projection.
**Acceptance:** original tool start time, apply-patch move behavior, Bedrock/Anthropic reasoning, Codex and Copilot changes coexist with atomic registration, one Runner/successor, typed provenance, blocked-rejection `stop`, singular Ready, and existing GPT-5.6 limits. The target tool test uses the real custom processor contract.

### M4 — Frozen dependencies and generated contracts

**Flow:** target manifests/patches plus reconciled custom scripts -> exact target lock -> frozen install -> canonical generators -> legacy/v2/client SDK and OpenAPI outputs -> typecheck/build/test.
**Acceptance:** frozen install and generator reruns produce no drift; target timeout schema and all custom routes/contracts remain represented; no generated output is hand-preserved against its source.

### M5 — Artifact intake, runtime proof, docs, and local handoff

**Flow:** clean upstream commit -> committed parent gitlink/pins -> SidecarEnsure disposable exact-gitlink workspace -> forced current-RID executable/cache/app-local copies -> immutable Runtime launch and selected-artifact tests -> current docs/ledger -> clean local commits.
**Acceptance:** source-workspace-cold artifact production, version/stamp/authority/hash/copy agreement, selected runtime cases, matching risk groups, canonical fast/all-slow proof, current docs, and local upstream/parent commits complete. Dependency-cache-cold, Windows, publication, and release proof are not implied.

## Parent Update Inventory

- `upstream/opencode` gitlink.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`: selected dev version and expected source commit.
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`: default dev version, expected source commit, and help text.
- Current-authority fixtures in `SidecarEnsureIdentityTests`, `SidecarEnsureNativeBunWorkspaceTests`, `SidecarEnsureManagedWslPackageTests`, and `ZellijSampleHostTests`. Preserve deliberately stale, malformed, changed-byte, legacy, and negative fixtures whose purpose is rejection.
- `OpenCodeRuntimeSmokeTests`: retain exact selected-artifact source-cut, unknown-finish, provider catalog/default, reasoning timing, Tool/Task, read permission, compaction/Stop, auth, shared topology, route, identity, gitlink, and fail-closed cases. Add a new artifact case only if implementation discovery proves a newly consumed 1.18.29 behavior is not covered by these existing routes.
- Current identity/proof wording in `README.md`, `plans/README.md`, `docs/architecture/current-state.md`, `docs/architecture/upstream-opencode-investigation.md`, current sidecar decisions, `docs/reference/control-contract.md`, `docs/reference/compatibility-versioning.md`, `docs/reference/release-readiness.md`, `docs/reference/alpha-status-and-known-limitations.md`, and `docs/playbooks/docs-maintenance.md`.
- This plan becomes the execution/proof ledger. Historical v1.18.22 and earlier plans remain unchanged evidence.

## Implementation And QA Sequence

1. **Transfer and preflight the retained workspace.** Re-read parent/upstream authority; verify assigned parent path/branch/status, detached upstream `ad194a862…`, configured GitHub `origin` plus filesystem `local`, and current parent `dev_local` relationship. Reuse this worktree and allocate no second workspace.
2. **Create the upstream branch and acquire exact target.** Create an upstream branch of at most three hyphenated words, such as `sidecar-11829`, from `ad194a862…`. Fetch exact official tag `v1.18.29` from `https://github.com/anomalyco/opencode.git` only if missing; do not reconfigure remotes or mutate Internet refs. Verify tag/commit/parent/tree/package/Bun identities and both ancestry directions.
3. **Perform the required merge.** Run a no-ff, no-commit merge of exact `16747470…` into the current selected tip so the eventual merge has current selected first and target second. Preserve the active merge while resolving all native conflicts; inspect all 43 forecast overlaps and the target-added tool test. Resolve manifests/version/patches/lock and CLI-process semantics according to the decisions above.
4. **Run the earliest falsifiers.** At upstream root run `bun install --frozen-lockfile --ignore-scripts`; from `packages/opencode`, run `bun test test/patched-dependencies.test.ts`, then `bun test test/session/tools.test.ts test/session/tools-abort.test.ts test/session/processor-effect.test.ts`. Stop broad expansion until dependency/lock integrity and the known Tool timing/custom-interface/abort seam pass.
5. **Close direct upstream overlaps.** Run focused CLI process; Copilot/Codex/session-LLM; provider/gateway/transform/header-timeout/Azure/config; apply-patch; and Core database-migration tests. Inspect target-added/changed assertions for actual implementation coverage, not merely merge success. Exact-rerun every repaired failure.
6. **Regenerate and prove upstream contracts.** Run the canonical root generator and legacy SDK generator, Client generation if reconciled Protocol/HttpApi sources require it, then generated drift checks, package-local typechecks/tests, strict HttpApi tests, Core/OpenCode full tests, root typecheck/turbo test, `packages/opencode/script/build-node.ts`, and exact `OPENCODE_VERSION=1.18.29-avalonia.dev bun run build --single --baseline --skip-install`. Re-run generators and prove clean tracked output.
7. **Commit the clean upstream candidate.** Verify exact ordered merge parents/ancestry, source tree, conflict dispositions, no operation state, no unrelated/generated/cache content, and clean tracked state; create the local conventional commit on the upstream branch.
8. **Reconcile the parent frontier.** Compare parent task tip and current local `dev_local` in both directions. Already-contained is a no-op, ancestor permits advancement, and divergence requires a real task-first/dev-second two-parent merge inside this task worktree before continuing. Re-evaluate affected proof after any integration.
9. **Create the parent artifact candidate.** Record the final gitlink; update Runtime/SidecarEnsure pins/help and current fixtures to `1.18.29-avalonia.dev`; reconcile current docs provisionally; preserve intentional historical/negative identities; commit this coherent parent candidate because SidecarEnsure reads `HEAD:upstream/opencode`.
10. **Implementation-to-QA handoff.** Transfer the exact upstream and parent candidate history. QA semantically reconciles tests/docs and adds only necessary commits; implementation does not claim canonical validation.
11. **Run parent deterministic proof.** Build with sidecar provisioning disabled as appropriate; run focused `FullyQualifiedName~SidecarEnsure`, selected identity/gitlink tests, and affected Runtime/Controls/Zellij tests before live artifact production.
12. **Run the artifact falsifier.** Execute the documented SidecarEnsure `--force` command from committed parent `HEAD`. Verify source-workspace-cold exact-gitlink production, unchanged selected source/lock, current portable RID, executable mode/version/hash, source/version/RID/name/build facts, detached authority, and byte agreement across fresh cache/cumulative/app-local outputs. Do not claim dependency-cache-cold without a separately isolated empty cache.
13. **Run selected-artifact and risk proof.** Exact-run the retained selected-artifact source-cut, unknown-finish, provider/default, reasoning, Tool/Task, permission/read, compaction/Stop, auth, sharing, and identity/gitlink cases affected by M1-M3. Run `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, and `Risk=BuildIntegration`; run `Risk=RuntimeReconnect` only if final implementation changes the selected-event/global transport owner.
14. **Run cumulative validation.** Run a zero-warning appropriate solution build, `bash scripts/run-fast-tests.sh`, and `bash scripts/run-slow-tests-with-sidecar.sh`. Diagnose any named timeout/failure; do not widen watchdogs, skip, retag, or quarantine tests to obtain a pass.
15. **Reconcile current truth and handoff.** Replace current v1.18.22 routing/identity with final v1.18.29 facts without rewriting historical evidence. Run stale-current-identity, diff/conflict, generated-drift, secret/private-artifact, ignored-output, gitlink/pin/ancestry, and clean-state checks; finish this ledger and create final local upstream and parent handoff commits. Retain the worktree/branches because publication and closeout are not requested.

If implementation changes strategy while retaining an implicated source owner, lifecycle/order, synchronization/handoff, selected-event transport, artifact path, or proof burden, run the ordinary lightweight Reduction Check before adding machinery: compare patching the current owner, subtracting optional machinery, and reimplementing only the affected mechanism from the stable baseline.

## Executable Proof Matrix

| Layer | Command / proof | Acceptance predicate |
| --- | --- | --- |
| Target identity | Official tag/object/package inspection | Exact `16747470…`, parent/tree, package `1.18.29`, Bun `1.3.14`; no remote reconfiguration or Internet mutation. |
| Merge structure | Exact-parent and both-direction ancestry checks | Required merge records `ad194a862…` first and `16747470…` second; final source contains both histories. |
| Frozen inputs | Root `bun install --frozen-lockfile --ignore-scripts`; patched-dependency test | Target lock/patches and reconciled manifests/scripts agree with no lock drift. |
| Earliest semantic falsifier | `packages/opencode`: tools, tools-abort, processor-effect | Official tool timing and target fixture coexist with custom atomic registration/abort/processor ownership. |
| Direct official/custom overlaps | Focused CLI, Copilot/Codex/LLM, provider/gateway/timeout/Azure/config/apply-patch, Core migration tests | Every reached 1.18.29 behavior lands under retained custom owners without duplicate ownership. |
| Generated contracts | Canonical generators, generated checks, SDK/client tests/typechecks | Timeout schema/dependencies and custom routes/contracts are canonical; second generation is clean. |
| Upstream broad/build | Core/OpenCode typecheck/full tests, strict HttpApi, root typecheck/turbo, build-node | Reconciled source and dependency graph pass upstream package and monorepo proof. |
| Exact source build | `OPENCODE_VERSION=1.18.29-avalonia.dev bun run build --single --baseline --skip-install` | Clean final upstream source emits the exact custom identity. |
| Parent deterministic | Solution build plus focused SidecarEnsure/identity/reached Runtime/Controls/Zellij tests | Gitlink, pins, fixtures, normalized consumers, and fail-closed behavior agree before live proof. |
| Forced artifact | Documented SidecarEnsure `--force` route | Committed exact-gitlink current-RID executable, stamps, authorities, hashes, copies, and provenance agree. |
| Live selected artifact | Reached `OpenCodeRuntimeSmokeTests` exact cases | Running selected sidecar exposes retained and newly consumed semantics through the default immutable launch route. |
| Risk groups | `RuntimeSidecar`, `RuntimeLifecycle`, `BuildIntegration`; conditional `RuntimeReconnect` | Reached artifact/lifecycle/build/transport seams pass with no source-only substitution. |
| Cumulative | Canonical fast and all-slow helpers | Final candidate passes both supervised suites; every earlier failure is accounted for and exact-rerun. |
| Handoff hygiene | Stale identity/generated/diff/conflict/secret/artifact/gitlink/ancestry/status checks | One current identity, clean local upstream/parent commits, classified ignored evidence, no Internet mutation. |
| Operator-only | Windows package/UI/managed-WSL and `Risk=RuntimeWslLifecycle` | Report `not run` from WSL unless separate operator evidence is supplied. |

## Acceptance Criteria

- Final upstream source contains exact current selected and official v1.18.29 histories through the required ordered two-parent merge and emits package/dev identity `1.18.29` / `1.18.29-avalonia.dev`.
- All reached official changes and all 43 overlap paths are reconciled; target tool timing and fixture changes preserve custom atomic registration/abort, and no retained custom owner is silently dropped or duplicated.
- Target manifests, patches, exact lock, generated timeout contracts, and SDK/client outputs are canonical and drift-free while custom HttpApi and CLI isolation behavior remains.
- Parent gitlink, Runtime pin, SidecarEnsure pin/help, current fixtures/docs, package version, frozen build inputs, stamp, detached authority, and current-RID executable all agree on the final source.
- Focused/full upstream, exact source build, parent deterministic, forced exact-gitlink artifact, selected-artifact live, risk-targeted, fast, and all-slow results are recorded honestly. Source-only and fake-server-only evidence remains supplemental.
- Clean local upstream and parent handoff commits exist in the retained assigned worktree. Internet publication, `dev_local` closeout, cleanup, Windows proof, real-provider quality, and multi-RID/release proof are not claimed.

## QA Completion Evidence — 2026-09-07

### Candidate, subtraction, and repair

- The inherited parent candidate was `6b15334dee9475a95186a319014d5a05ce038411`; the inherited upstream candidate remains clean at `8b5013a9c1f36f1f3a2d28f2e22a59f0c4a17471`, tree `175915c61e86fd2ae59c5a3551d7f06f34d72dbb`, on `sidecar-11829`.
- Required merge `a32cbc28e1859501fa2a8a26c8f68231451937a4` has exact parents prior selected source `ad194a862a5b125cd6c1130ecba23b48bbe54e60` then official v1.18.29 `16747470f976aca3d362ad730bcd3fe82ecc2c9a`; both are ancestors of final upstream source.
- Remaining terminal subtraction set: `none`. Current 1.18.22 references are historical/prior-ancestry evidence only, negative fixtures remain intentional, and no obsolete tracked package lock, sidecar build browser condition, tool-start schema, gitlink, pin, compatibility shim, or stale current consumer remains.
- The only QA source repair is test-harness synchronization in `OpenCodeRuntimeSmokeTests.cs`: after `Window.Show()` and before each visual-state read, the fixture drains four Render/Background dispatcher cycles. This matches `plans/2026-08-22-controls-headless-layout-synchronization-plan.md` and `OpenCodeControlTests.WaitForLayoutAsync(4)`. Semantic projection and positive-bounds assertions are unchanged; no delay, retry, timeout, production fallback, or DevTools surface was added.

### Upstream focused, generated, full, and build proof

- Existing Bun `1.3.14` was used. Root `bun install --frozen-lockfile --ignore-scripts` passed with no dependency changes. Patched dependencies passed 18/18; Tool/Task, abort, and processor-effect passed 37/37.
- Focused CLI, Codex/Copilot/LLM, provider/gateway/transform/header-timeout/Azure/config, HttpApi config, and apply-patch selection initially passed 993/1,005 with all 12 failures confined to CLI subprocesses that could not find Bun because the noninteractive shell omitted its installed directory. The exact CLI rerun with command-local existing-Bun PATH passed 43/43. Core migration passed 20/20. No source repair was required.
- Canonical root, legacy SDK, and required Client generators ran twice. Client `check:generated` passed twice and final tracked output had no drift. Client typecheck/tests passed 16/16; legacy SDK typecheck/tests passed 1/1; sdk-next typecheck/tests passed 5/5.
- Core typecheck/full passed 1,107/1,107. OpenCode typecheck/full passed 3,642 with 22 expected skips and one todo across 3,665 tests. Strict HttpApi coverage, auth, and effect each passed 216 with zero fail/skip/missing/extra.
- Focused app server-session/V2 reducer passed 77/77; app typecheck/full passed 711 unit and 41 browser tests. Root Turbo typecheck passed 30/30 tasks. Root `bun turbo test` passed 10/10 keyed tasks for the unchanged source tree, including function 5, UI 27, Core 1,107, app 711 plus 41, session-ui 83, and OpenCode 3,642 with the expected skips/todo.
- `packages/opencode/script/build-node.ts` passed. `OPENCODE_VERSION=1.18.29-avalonia.dev bun run build --single --baseline --skip-install` passed and smoke-verified `1.18.29-avalonia.dev` for Linux x64 current and baseline outputs. Upstream tracked source remained clean after install, generators, tests, and builds.

### Parent, artifact, selected-runtime, and cumulative proof

- Provisioning-disabled solution build passed with 0 warnings/errors. Focused SidecarEnsure passed 350 with one Windows-only skip; Runtime non-slow passed 1,463 with eight expected platform skips; Controls non-slow passed 611/611; Zellij passed 336/336.
- The documented committed-HEAD `SidecarEnsure --force` route passed as source-workspace-cold with existing dependency caches retained; dependency-cache-cold is not claimed. Generated time is `2026-09-07T09:30:03.6293127+00:00`; identity hash is `29185826C6870859601BC1BD0BD1F07A705BBC6FC52FEDDE985FB341B5610C0B`. Identity records source/gitlink `8b5013a9c1f36f1f3a2d28f2e22a59f0c4a17471`, package `1.18.29`, dev version `1.18.29-avalonia.dev`, RID `linux-x64`, distribution `opencode-linux-x64-baseline`, executable `opencode`, authoritative workspace `packages/opencode`, Bun `1.3.14`, frozen install, exact custom build, zero mutable pins, and zero normalized changed files.
- Fresh cache and cumulative app-local executables are byte-identical: 185,030,784 bytes, mode `0755`, SHA-256 `95613C1028AB5E4C65B6A5969AAFA60D6A742746C0F91E69235235B78A19D572`; both report `1.18.29-avalonia.dev`. Cache stamp is 2,478 bytes/mode `0600`/SHA-256 `B42498E3974E5D9EE576DF65A492DC52D12D703D3274D322885FFE154D6A028E`; cumulative stamp is 2,603 bytes/mode `0600`/SHA-256 `28A6BB64A080C66C9F8800A1E7D95EFFEACFAC0CD3BC9A64B7DE5225D722599`; cumulative authority is 231 bytes/mode `0600`/SHA-256 `219CC70C30EA7EFC7F9B64236321F2AFF9A390CBB9B89A9BBC705D3FB48CDBFF` and records the same executable hash/source/version/RID.
- Exact repaired Task parity passed 1/1, then passed again inside all-slow and final RuntimeSidecar. RuntimeLifecycle passed 12/12; BuildIntegration passed 1/1. RuntimeReconnect was not run because no parent selected-event/global transport source changed.
- A 34-test Runtime smoke-class run passed 33 and failed `SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly` while waiting for Ready after provider capture; unchanged exact rerun passed 1/1 in 4 seconds. The first RuntimeSidecar run passed 73 and failed `CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor` while still WaitingForApproval; unchanged exact rerun passed 1/1 in 3 seconds. Both tests passed in final all-slow and the final RuntimeSidecar rerun; no timeout, retry, skip, retag, quarantine, or fallback was added.
- Canonical fast passed Core 36, Runtime 1,463 with eight expected platform skips, Controls 611, DebugHost 89, Zellij 336, LSP Broker 13, deterministic LiveSmoke 30, and Controls shaping 5: 2,583 passed, eight skipped, zero failed. Final all-slow passed Runtime 38/38 and Controls 21/21. Final `Risk=RuntimeSidecar` passed 74/74.

### Exclusions and handoff state

- Windows-native launch/UI/package/managed-WSL proof and `Risk=RuntimeWslLifecycle` were not run from WSL. Real-provider proof is not applicable. Multi-RID, release/publication, official/fallback sidecars, local `dev_local` closeout, and cleanup were not performed or claimed.
- Generated `node_modules`, `.turbo`, package build `dist`, SDK `tsconfig.tsbuildinfo`, parent `bin`/`obj`, and sidecar artifact outputs are ignored tool-owned evidence. They are not task-manifest changes and contain no intended committed runtime configuration or credentials.

## Flat Done Ledger

- [x] Allocated exclusive planning worktree `ai/opencode-1-18-29-plan` from local `dev_local`.
- [x] Created this bootstrap plan before broad discovery.
- [x] Read current sidecar/local-completion decisions, current state, prior v1.18.22 ledger, upstream authority, test selection, and docs guidance.
- [x] Resolved exact official v1.18.29 identity, divergence, release delta, conflict forecast, and custom-overlap classification.
- [x] Close M1-M5 producer-to-consumer source/pin/artifact/runtime/package/docs and failure-behavior map.
- [x] Select conflict dispositions, earliest falsifiers, focused/broad/artifact proof, acceptance, and local handoff route.
- [x] Perform final owner reconciliation against the user outcome, authority, same-mechanism siblings, exclusions, and proof limitations.
- [x] Implementation complete.
- [x] QA reconciliation and final validation complete.
- [x] Clean local upstream and parent handoff commits created.
- [x] Internet publication/local closeout correctly left unperformed because neither was authorized.

## Manual Blocker And Bypass Ledger

| Item | State | Required handling | Bypass status |
| --- | --- | --- | --- |
| Exact official target object | Complete | Exact official source and ordered merge parents/ancestry reverified locally. | No bypass used |
| Current-RID custom artifact | Complete for WSL current RID | Committed-HEAD source-workspace-cold build, copy/stamp/authority facts, selected runtime, risk, fast, and all-slow proof passed. | No source/fake-server substitution used |
| Windows-native launch/lifecycle/package/UI proof | Operator-owned and excluded from WSL local completion | `not run`; no Windows interop attempted. | WSL bypass prohibited and not used |
| Provider credentials/real-provider quality | Not required | Deterministic local provider inputs only; credentials were not inspected and model output was not judged. | Not applicable |
| Internet publication | Not requested | No Internet mutation or push; retain local commits/worktree. | No bypass used |
| Local `dev_local` closeout/cleanup | Not requested | Assigned worktree and branches retained. | No bypass used |
| Other bypasses/fallbacks | none | Keep source, artifact, runtime, and workflow gates fail closed. | None authorized |

## Expansion Options

- Multi-RID packaging/publication/signing, official or arbitrary-sidecar compatibility, parent auto-update behavior, provider/account UX, real-provider quality, and Windows-native managed-WSL/UI evidence require separate explicit promotion.
- Peripheral upstream app/TUI/console/web/stats/release changes remain ancestry-only and do not expand the reusable Avalonia product boundary.

## Final Reconciliation And Handoff

- **Synthesis:** complete for exact target/current identities, divergence and merge ordering, official delta, custom owners, conflict and silent-overlap set, M1-M5 producer-to-consumer mechanisms, parent identity consumers, artifact intake, failure behavior, proof, docs, and local handoff.
- **Retained decisions:** current-selected-first/target-second real merge; target version/dependencies/patches/lock and condition-free sidecar build commands; retained custom lifecycle/transport/provenance owners; canonical regeneration; no parent Runtime timeout change; no compatibility or scope expansion.
- **Proof limitations:** dependency-cache-cold, Windows-native lifecycle/package/UI, `Risk=RuntimeWslLifecycle`, real-provider quality, multi-RID, release, publication, closeout, and cleanup were not run or claimed. All WSL-authorized local source, artifact, runtime, risk, fast, all-slow, docs, and handoff obligations are complete.
- **Review status:** QA reconciliation and validation complete for this local candidate; coordinator acceptance remains separate.
- **Next action:** retain the clean local upstream and parent task branches/worktree. Publication, local `dev_local` closeout, and cleanup require separate explicit authority.
