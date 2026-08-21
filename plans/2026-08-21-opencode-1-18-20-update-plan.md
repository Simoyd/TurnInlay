# OpenCode v1.18.20 Selected Sidecar Update Plan

**Status:** QA complete — exact source, current-RID artifact/runtime, cumulative validation, docs, and local handoff closed
**Date:** 2026-08-21
**Outcome:** Update OpenCodeAvalonia's version-locked custom sidecar from the currently selected OpenCode source to `1.18.20`, preserving repo-owned patches and producing exact-source, current-RID artifact, runtime, validation, documentation, and local handoff evidence.

## Decisions for Review

- **Source integration:** branch from current selected Q15 `6f6ad604f49620bfc95de0e9a420e5fec722b9b8` and merge exact official `v1.18.20` source `7248bc1964b13fa67e601733f89ee9dc6dfa0563` as a real two-parent merge with Q15 first and the official target second. Do not rebase, squash, cherry-pick, manually port, or use an ancestry-only stitch.
- **GPT-5.6 OAuth limits:** retain the current custom `500,000` context / `372,000` input / `128,000` output limits while adopting target residency/header work. Target's lower `400,000` / `272,000` values would silently regress a current selected-sidecar responsibility.
- **Compaction:** adopt target conversation/prior-summary prompt shape, plugin-context placement, unset-`tail_turns` semantics, and `15,000`-token default budget under the existing single physical-order/provenance owner; retain one-message serialization and the `2,000` UTF-16 tool-result boundary.
- **Retry:** adopt target's five-retry finite policy, `0–25%` exponential jitter, existing no-header `30,000ms` cap, broader capacity/network classification, and WebSocket fallback while preserving existing processor/abort/terminalization ownership.
- **Boundary:** keep first-RC support custom-sidecar-only and current-RID-only; do not add acquisition fallbacks, dynamic negotiation, or multi-RID claims.

## Blockers

- none.

## Human Decisions

- none.

## Scope And Constraints

### In scope

- Integrate exact official OpenCode `v1.18.20` source with the selected custom patch lineage while preserving both histories.
- Update the parent repository's selected-version lock, gitlink, provenance expectations, and every current version-bearing consumer.
- Reconcile the compaction, Task/subagent, retry/stream-failure, provider/model, workspace/config, Core lifecycle, dependency, and build deltas with supported Runtime/contracts/control behavior.
- Build and verify the repo-selected current-RID custom sidecar from the exact committed gitlink, then run focused and broad validation required by current policy.
- Update current architecture/playbook/reference documentation where selected-version or live behavior truth changes.
- Produce clean local upstream and parent task-branch commits; publication remains a later explicitly authorized closeout operation.

### Excluded

- Official or ambient sidecars, arbitrary sidecar negotiation, old-cache fallback, multi-RID first-RC support, release publication, and Windows interop from WSL.
- Unrelated OpenCode feature adoption, product redesign, speculative compatibility, and historical-plan cleanup.
- Windows-native lifecycle/UI proof; any required route is operator-owned and must be reported honestly.

## Applicable Authority

- Root `AGENTS.md`, especially custom-sidecar-only/current-RID policy, upstream local-completion override, WSL boundary, validation policy, and local handoff requirements.
- `worktree-flow` upstream/submodule and repository-universal integration semantics.
- `plans/README.md`, which identifies the v1.18.15 update ledger as current exact-source/artifact evidence until this update supersedes it.
- `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `2026-04-27-upstream-runtime-artifact-intake-gate.md`, `2026-04-28-first-rc-current-rid-sidecar-scope.md`, `2026-04-24-upstream-opencode-update-workspace-policy.md`, `2026-04-28-upstream-submodule-task-branch-publication.md`, `2026-05-03-repo-sidecar-version-lock-policy.md`, and `2026-07-16-exact-dev-sidecar-immutable-launch.md`.
- `docs/architecture/current-state.md`, `docs/architecture/upstream-opencode-investigation.md`, `docs/playbooks/test-selection.md`, and the completed v1.18.15 update ledger.

## Established Baseline Facts

- Parent baseline is fetched `origin/dev` / task start `f1734c38ee6dc2cc1fa4c84378ff2828e6b34df3`; it records gitlink and selected upstream source `Q15=6f6ad604f49620bfc95de0e9a420e5fec722b9b8` with stamped identity `1.18.15-avalonia.dev`.
- Q15 is a clean local-lineage source produced after real merge `9e3564bbcf3ad64e7c02e6cc77706af24b67db4e`; that merge retains prior selected source `1fb6fc040a18c7557512e173f37e8ac97931db40` and exact official `v1.18.15` source `d7b115f623760e68a4749d16508a9eca350f246f` as parents.
- Current retained upstream responsibilities include repeated-compaction serialization and its `2,000` UTF-16 tool-result boundary, physical-time/UTF-8-ID chronology, exact revert/fork boundaries, compact catalog and typed continuity/provenance, custom authenticated HttpApi/global-event/workspace routes, ACP/proxy/retry, provider catalog, one Runner/successor, atomic Tool/Task, callback abort, Permission/Question one-winner settlement, blocked-rejection terminalization, and Ready publication.
- Exact identity owners are the parent gitlink, `OpenCodeRuntimeSidecarResolver` version/source constants, `SidecarEnsure` version/source/help defaults, controlled Runtime and Zellij fixtures, current docs/decisions, provenance stamp/detached-authority output, and the built artifact.
- SidecarEnsure selects `HEAD:upstream/opencode`; therefore the final upstream commit must be recorded in a committed parent candidate before forced artifact production.
- Official lightweight tag `v1.18.20` resolves to commit `7248bc1964b13fa67e601733f89ee9dc6dfa0563`, parent `35fe5b7212d6cd69308d4006048740a351d27a52`, tree `d8b91a6c3bce8c14e150de8712fc85176892e6e6`, package `1.18.20`, and Bun `1.3.14`. The release API's `target_commitish` is the parent, not the tag commit.
- Q15 and the target diverge from merge base `325529761beb79a004de6d86e48b8db69cf4eba3`: target-only `140` commits, Q15-only `89`; neither contains the other. Repository policy therefore requires a real merge.
- The official v1.18.15→v1.18.20 direct-tree comparison changes `231` paths. Current Q15 changes `178` paths relative to v1.18.15, with `16` overlapping paths. Five likely textual conflicts and one silent semantic conflict are identified below; actual conflict output remains implementation evidence.
- No production protocol/schema/client/generated SDK source delta was found; package/version manifests changed. Current generated/drift checks remain required because the custom selected lineage owns HttpApi output.

## QA Execution Evidence

### Established implementation identities

- Inherited parent candidate: `0ccbed79cbc51716ed057d63802fd144d3829d2b`, tree `2fb9001ba0dbb0308d44071417edc3e9f96868a1`, parent/stable baseline `f1734c38ee6dc2cc1fa4c84378ff2828e6b34df3`.
- Required upstream merge: `6578e4cfce5a68a34aea36973ecbba4b747e5373`, tree `022c8229cc27ccbe69396d5a3fd88e1b6497fa8b`, exact parents Q15 then official target.
- Final upstream source after additive QA reconciliation: `66744099780f2a379219f23a4eb972e73a91a00f`, tree `ae1f54f87c6bb875e71a0c0df62da03d54cc5663`, parent `6578e4cf...`, branch `avalonia/opencode-1-18-20`; Q15, exact target, and the required merge are ancestors. Publication is not requested.
- Aligned parent candidate `82420c2006e9b41d34484fe0ed0004cef44063b3`, tree `decbe06cc9ec1ca908978914ceb0760f23b99981`, parent `0ccbed79...`, records final gitlink `667440997...`, Runtime resolver, SidecarEnsure source pin/help, controlled current fixtures, and provisional current docs before artifact production.

### Upstream QA results

- WSL-native Bun was found through the repository-approved `$HOME/.bun/bin/bun` probe and reported exact version `1.3.14`; no tool installation or Windows fallback was used.
- The earliest compaction/Codex falsifier initially stopped before tests because `@opentui/solid/preload` was absent. `bun install --frozen-lockfile --ignore-scripts` passed with 4,715 packages and no lock drift; the immediate rerun passed 82 with one skip.
- Focused lifecycle proof first exposed two deterministic inherited test defects: one `MessageV2.parts` call passed only a message ID, and one pre-target assertion still expected a terminal child error to be projected as completed. QA corrected those assertions and added explicit default WebSocket initial-attempt plus retries 1–5/same-request HTTP fallback proof. All three exact reruns passed; consolidated M3 passed 420 with one skip, M4 passed 813, Core-focused passed 128, and target app/stats tests passed 47.
- OpenCode typecheck passed; full tests passed 3,379 with 22 skips and one todo; strict HttpApi coverage/auth/effect each passed 216 with no failures, skips, missing, or extra cases. Client generation/typecheck/tests passed 16, legacy SDK build/drift/typecheck/tests passed 1, SDK-next typecheck/tests passed 5, Core migration/typecheck/tests passed 1,101, and root typecheck passed 30/30 tasks. `script/build-node.ts` passed. The exact custom-version source build passed current and baseline `linux-x64` version smokes at `1.18.20-avalonia.dev`; ABI-specific musl output is built but not host-smoked by the canonical script.
- One client command attempt scoped the Bun path only to the outer command, so its nested shell could not resolve Bun; exporting the same approved path repaired the harness and the complete route passed. Prettier found one changed test line needing repository formatting; after formatting, all three exact repaired tests passed again. No production repair, generated drift, lock drift, migration drift, alternate retry owner, or Reduction Check trigger resulted.

### Parent artifact, runtime, and cumulative QA results

- Parent deterministic proof against committed `82420c...` passed before continuation: focused SidecarEnsure 350 with one expected Windows-only skip, Runtime non-slow 1,463 with eight expected skips, Controls non-slow 608, and Zellij 336. Fourteen pre-commit provenance failures were resolved by recording the final gitlink in `82420c...`; no source repair was needed.
- Forced SidecarEnsure passed from committed parent `HEAD` through the documented route. It used exact `HEAD:upstream/opencode` source `667440997...`, a fresh disposable tracked-source workspace, frozen `bun install --frozen-lockfile --ignore-scripts`, Bun `1.3.14`, and build command `OPENCODE_VERSION=1.18.20-avalonia.dev bun run build --single --baseline --skip-install`. This proves source-workspace-cold behavior with retained dependency caches; dependency-cache-cold is not claimed.
- The stamp records identity hash `F852050DD83D437F1B9251C53D72BB6D7BB232D6A9F9B0EE0EC7D4DC929BCDDD`, package `1.18.20`, portable artifact RID `linux-x64`, distribution `opencode-linux-x64-baseline`, executable `opencode`, authoritative workspace `packages/opencode`, source-lock/Bun-lock SHA-256 `D5B3FA40CA652A124F708A745416281D0917DDB0DC14CB4283E3C44F7C64B2AC`, plan fingerprint `CE96FAEDCBC818ADF075E49F2D9899A6BFA5406EFE313292B2281AB9C003F1DE`, normalizer SHA-256 `E071322DCDDD6A6F4102207D879A115F67C884EF0D26CCAD0307CB81AE4D5C37`, no mutable pins, and no changed normalized files. The selected checkout, `bun.lock`, parent gitlink, and upstream branch remained clean/aligned.
- Cache, cumulative, and DebugHost app-local executables are byte-identical: 184,850,560 bytes, mode `0755`, SHA-256 `46E432E2D925D6664CD2BF369F426E9580D6C77C34F9B6510C25C30FB46F7666`; each reports `1.18.20-avalonia.dev`. Cumulative and DebugHost detached authorities are 231 bytes, mode `0600`, SHA-256 `D5BC4B20E1054CCC0D0DB2E4008864276A6B407361BAAADEACE23310631531C9` and agree on version/source/RID/executable hash.
- Cache stamp: 2,444 bytes, mode `0600`, SHA-256 `E2C09E9EA70E2E0EB2DF152004EE1925888AA2B6A7CDB58C7725AAC8D9601688`. Cumulative app-local stamp: 2,552 bytes, mode `0600`, SHA-256 `33A4364B3F5487AF81113C09253EB381FA799455882B11C929652D8D48D9C016`. DebugHost app-local stamp: 2,565 bytes, mode `0600`, SHA-256 `8D89F7F6A99C00B7C20EA41C88F952516FC7F13F7D3DD6D44A9A2C10C64C3438`. Stamp bytes differ only because app-local paths/copy metadata differ; their identity and executable facts agree.

All paths below are ignored local QA evidence, intentionally untracked and not release payloads. This committed manifest anchors their proof-time snapshots; later byte changes stale the dependent evidence.

| Snapshot path | Size | Mode | SHA-256 |
| --- | ---: | ---: | --- |
| `artifacts/opencode-sidecars/dev/1.18.20-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | 184,850,560 | `0755` | `46E432E2D925D6664CD2BF369F426E9580D6C77C34F9B6510C25C30FB46F7666` |
| `artifacts/opencode-sidecars/dev/1.18.20-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | 2,444 | `0600` | `E2C09E9EA70E2E0EB2DF152004EE1925888AA2B6A7CDB58C7725AAC8D9601688` |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | 184,850,560 | `0755` | `46E432E2D925D6664CD2BF369F426E9580D6C77C34F9B6510C25C30FB46F7666` |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | 2,552 | `0600` | `33A4364B3F5487AF81113C09253EB381FA799455882B11C929652D8D48D9C016` |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | 231 | `0600` | `D5BC4B20E1054CCC0D0DB2E4008864276A6B407361BAAADEACE23310631531C9` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | 184,850,560 | `0755` | `46E432E2D925D6664CD2BF369F426E9580D6C77C34F9B6510C25C30FB46F7666` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | 2,565 | `0600` | `8D89F7F6A99C00B7C20EA41C88F952516FC7F13F7D3DD6D44A9A2C10C64C3438` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | 231 | `0600` | `D5BC4B20E1054CCC0D0DB2E4008864276A6B407361BAAADEACE23310631531C9` |

- Selected-artifact focused proof passed 5/5: source-cut/convergence in managed and advanced event topologies, Compact/Stop authoritative handoff, Task receipt/resume/isolation/pagination, and provider-runtime no-context/default catalog behavior. Upstream focused proof remains the exact terminal-child-error/resumable-ID test owner; no dedicated parent test duplicates that upstream error-text assertion.
- Required risk groups passed: `Risk=RuntimeSidecar` 73/73, `Risk=RuntimeLifecycle` 12/12, and `Risk=BuildIntegration` 1/1. `Risk=RuntimeReconnect` was not reached because parent event/transport ownership did not change. `Risk=RuntimeWslLifecycle` and Windows package/UI/managed-WSL validation were not run from WSL and remain operator-owned.
- Canonical `bash scripts/run-fast-tests.sh` passed 2,580 with eight expected skips (2,588 total). Canonical `bash scripts/run-slow-tests-with-sidecar.sh` passed 58/58: Runtime 37 and Controls 21. No parent production/test repair, fallback, generated drift, lock drift, migration drift, or Reduction Check trigger resulted.

### Mechanism closure

- **M1 complete:** exact target and Q15 ancestry, required merge parents, final upstream tree, parent gitlink/pins, package/dev identity, executable bytes, stamps, detached authorities, and current docs agree.
- **M2 complete:** upstream focused/full proof plus selected-artifact source-cut, compaction/Stop, transcript-convergence, catalog, and cumulative suites close the one-owner compaction/history path.
- **M3 complete:** terminal child Task errors and resumable identity, finite five-retry policy, deterministic WebSocket initial attempt/retries 1–5/same-request HTTP fallback, retained permission/question/abort/rejection/Ready owners, selected-artifact Task lifecycle, and broad Runtime proof pass without another retry/reconnect owner.
- **M4 complete:** GPT-5.6 remains `500k/372k/128k`; target and retained provider/workspace/Core/HttpApi/proxy/catalog/provenance siblings pass with no generated protocol/client migration drift.
- **M5 complete:** clean committed upstream → committed parent gitlink/pins → forced exact-gitlink source-workspace-cold artifact → stamp/detached authority/app-local immutable launch → live/risk/cumulative proof → current docs/ledger/local commits is closed.
- Terminal Subtraction Set remains `none`; final scans found no obsolete compatibility, official/ambient/cache/source-launch, negotiation, multi-RID, duplicate retry/reconnect, or stale current Q15 production/test/current-doc dependency.

## Official Delta And Retained-Owner Disposition

| Mechanism | Principal paths / behavior | Required disposition |
| --- | --- | --- |
| Identity, dependencies, build | `packages/opencode/package.json`, root `package.json`, `bun.lock`, AI-SDK patches/manifests | Take target `1.18.20` package/lock state and dependency patches; keep Bun `1.3.14`; emit only custom `1.18.20-avalonia.dev` identity. |
| Compaction/history | legacy and Core compaction source/prompts/config/tests | Integrate target conversation/prior-summary shape, plugin placement, all-fitting unset tail, `15,000` budget, Core partial-message behavior, and request metadata into the existing physical-order/provenance owner; retain one-message serialization and `2,000` UTF-16 boundary. |
| Task/subagent lifecycle | `src/tool/task.ts`, Task tests, `cli/cmd/run.ts` | Add target terminal child-assistant/tool-error propagation with resumable `task_id`; retain atomic custom Task admission/provenance and descendant permission ownership. |
| Retry/stream failure | `session/retry.ts`, LLM/AI-SDK, provider errors, OpenAI WebSocket paths/tests | Adopt target finite retry/jitter/error classes and close-code fallback under existing processor/abort/terminalization ownership; do not add a second retry or parent SSE reconnect owner. |
| Provider/model catalog | provider/transform/Codex/Cloudflare/Cerebras/Copilot source/tests | Integrate target provider work and ordinary connected-provider behavior; retain custom `/provider/runtime` owner and GPT-5.6 `500k/372k/128k` OAuth limits. |
| Workspace/config | control-plane workspace, config parser, tests | Adopt experimental workspace-list/sync gating and unknown-config-field behavior while retaining custom HttpApi workspace routing/proxy semantics. |
| Core V2 lifecycle | projector, Runner, compaction, tests | Adopt target context-epoch, correlation-header, and compaction HTTP-metadata behavior; reconcile projector overlap without changing parent wire contracts unless focused evidence requires it. |
| Accounting/small runtime | session cost, tool registry, ripgrep, prompts | Take target non-finite-cost normalization, web-search enablement, surrogate-safe truncation, and prompt-selection behavior with source tests. |
| Protocol/generated/SDK | package manifests only | No parent protocol adaptation planned; run generated/drift checks and preserve custom HttpApi outputs. |
| App/web/console/stats/TUI/UI/localization | remaining peripheral delta | Import through exact ancestry; make no OpenCodeAvalonia product/UI/provider-account claim. |

### Conflict and silent-regression forecast

- Likely textual conflicts: `packages/core/src/session/projector.ts`, `packages/opencode/src/session/compaction.ts`, `packages/opencode/src/tool/task.ts`, `packages/opencode/test/session/compaction.test.ts`, and `packages/opencode/test/tool/task.test.ts`.
- Shared files needing semantic review even if Git auto-merges: Core session-runner tests; OpenCode package manifest; CLI run; control-plane workspace; plugin index; provider handler; session accounting; tool registry; Copilot model; LLM and processor tests.
- Silent semantic conflict: target `plugin/openai/codex.ts` and its tests lower GPT-5.6 OAuth limits despite no expected three-way conflict. Preserve current limits explicitly.
- No current custom owner is approved for deletion. Auth/global-event, ACP/proxy, compact provider runtime, Runner, Tool, callback abort, Permission/Question settlement, blocked-rejection/Ready, compact catalog, typed continuity, physical chronology/revert/fork, and mtime truncation remain distinct or untouched.

## Current Parent Update Inventory

- Parent gitlink `upstream/opencode`.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`: selected version and expected source commit.
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`: selected version/source and CLI help.
- Current-version/source fixtures in Runtime SidecarEnsure identity/native/managed-WSL tests and Zellij SampleHost tests; preserve intentional stale, malformed, or negative fixtures.
- Current selected-source statements in `README.md`, `plans/README.md`, architecture/reference/playbook docs, and current-status notes in the sidecar decisions named above.
- Exact artifact/stamp/authority evidence generated during QA; never predeclare final source SHA, artifact hashes, sizes, or byte reproducibility.

## Semantic Mechanism Map

### M1 — Exact lineage and selected identity

**Flow:** official tag/commit → Q15 plus official target real merge → clean local Q20 → parent gitlink and Runtime/SidecarEnsure pins → stamp/detached authority/executable → app-local selected artifact.
**Acceptance:** Q15 and exact target are both ancestors of Q20; the merge has the recorded tips as its two parents; package/dev identity is `1.18.20` / `1.18.20-avalonia.dev`; gitlink, both pins, artifact source/RID/name/hash, and loaded bytes agree. Wrong ancestry, target parent confusion, configured-remote mutation, stale identity, source-only proof, or fake-server substitution fails.

### M2 — Compaction/history and physical ownership

**Flow:** persisted physical history → one physical-time/UTF-8-ID/model-turn order owner → target conversation/prior-summary and plugin-context transformation → all-fitting `15,000`-token tail → provenance-safe one-message model input with `2,000`-unit tool-result boundary → compact status/catalog/continuity → Runtime source cut and transcript convergence.
**Acceptance:** target prompt/tail/request-metadata cases and all retained repeated-compaction, previous-summary, physical chronology, plugin stripping, typed provenance, catalog, source-cut, Stop, and Runner cases pass under one owner; no second ordering, summary, replay, or continuity path is added.

### M3 — Task, retry, and terminal lifecycle

**Flow:** atomic Task admission → child session execution → target terminal child assistant/tool error classification and resumable task ID → existing Tool/Task/Permission/Question/abort/blocked-rejection/Ready owners; provider/stream errors separately enter one finite five-retry policy and terminal processor path.
**Acceptance:** target terminal child failures propagate without losing task identity; ordinary tool failures, permission/question one-winner settlement, callback abort, blocked `finish:"stop"`, Ready publication, and one Runner/successor remain coherent. Retry attempt/jitter/cap/classification and WebSocket fallback pass without creating parent SSE reconnect semantics.

### M4 — Provider, workspace, and Core siblings

**Flow:** target dependency/provider transforms and connected-provider rules → retained custom `/provider/runtime` catalog/default/context owner → parent catalog consumers; target workspace/config and Core projector/headers/metadata flow through existing custom routing/proxy and typed provenance.
**Acceptance:** GPT-5.6 OAuth remains `500k/372k/128k`; target residency and provider cases pass; custom compact provider runtime, auth/workspace/global-event/ACP/proxy behavior remains covered; no protocol/schema/client-source drift or parent API change is introduced without reached evidence.

### M5 — Trusted artifact intake and handoff

**Flow:** clean committed Q20 → committed parent gitlink/pins → SidecarEnsure disposable exact-gitlink tracked source and frozen install → current portable artifact-RID executable → stamp/detached authority → immutable app-local launch → live Runtime/Controls proof → docs and clean local commits.
**Acceptance:** old cache, unsupported RID, wrong version/source/RID/name/hash/provenance, mutable path handoff, or uncommitted-gitlink build fails closed. Local publication is not required; retained worktree/branches preserve local-only gitlink state.

## Implementation Sequence And Gates

1. **Transfer the allocated workspace.** Re-read authority and verify `/home/operator/source/repos/worktrees/opencode-1-18-20-plan`, branch `ai/opencode-1-18-20-plan`, task-start ancestry, and plan-only dirt. Reuse it; do not allocate another workspace.
2. **Initialize the submodule only there.** Align to recorded Q15, verify clean status and configured fork remote, and create task-scoped `avalonia/opencode-1-18-20` from Q15.
3. **Acquire exact target without changing configured remotes.** Fetch explicit official `refs/tags/v1.18.20`; verify `7248bc1…`, parent/tree, lightweight-tag shape, package `1.18.20`, Bun `1.3.14`, and both ancestry directions.
4. **Perform the real merge.** Merge exact target into Q15, keeping Q15 then target as exact parents. Resolve version/build paths to target and semantic paths by M2–M4. Inspect every overlapping/shared file and the Codex silent-conflict path; do not rely on Git conflict output as semantic coverage.
5. **Run the earliest falsifier immediately:** from `packages/opencode`, run `bun test test/session/compaction.test.ts test/plugin/codex.test.ts`. Stop broad work if one compaction owner cannot satisfy target plus retained predicates or if GPT-5.6 limits/residency cannot coexist.
6. **Close reached upstream mechanisms.** Run focused Task/retry/processor/LLM/provider-error, retained Tool/Task/Permission/Question/abort/rejection/Ready, provider/Codex/OpenAI-WebSocket/Cloudflare/Cerebras/Copilot, workspace/config/HttpApi/auth/proxy, and Core compaction/Runner/projector/migration tests. Repair at the semantic owner and exact-rerun each failure.
7. **Close upstream package/build contracts.** Run frozen install, OpenCode typecheck/full tests/strict HttpApi, client generated checks/tests, canonical legacy SDK build/drift/tests, Core migration check/typecheck/full tests, root typecheck, `script/build-node.ts`, and exact `OPENCODE_VERSION=1.18.20-avalonia.dev` single baseline build.
8. **Commit clean upstream Q20.** Record final SHA/tree, merge parents, ancestry, conflict dispositions, source validation, branch, and clean state; do not push.
9. **Reconcile the parent baseline.** Fetch/classify `origin/dev` in both directions. If divergence exists, integrate it only through a real two-parent merge in this task branch and rerun reached proof; never rebase/replay the upstream or parent candidate.
10. **Commit the aligned parent candidate before artifact work.** Update gitlink, Runtime/SidecarEnsure version/source/help, controlled current fixtures, and provisional current docs to Q20 / `1.18.20-avalonia.dev`; preserve intentional negative/historical values.
11. **Run parent deterministic proof.** Build with provisioning controlled, run focused `FullyQualifiedName~SidecarEnsure`, and reached Runtime/Controls/Zellij tests for identity, compaction/source-cut, Task terminalization, provider runtime, startup/security, session/event, and lifecycle behavior.
12. **Run the artifact falsifier.** Force SidecarEnsure from committed parent `HEAD`; verify source-workspace-cold current-RID executable, mode, byte agreement across copies, version/source/RID/name, normalization inputs, stamp, and detached authority. Record ignored artifact hashes/sizes/modes without staging them; do not claim dependency-cache-cold.
13. **Run live and cumulative proof.** Reprove selected-artifact compaction, Task terminalization, and provider-runtime catalog cases; run `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, and `Risk=BuildIntegration`; then canonical fast and all-slow suites. Run `Risk=RuntimeReconnect` only if implementation changes the parent event/transport owner.
14. **Reconcile docs and local handoff.** Route current identity/proof to this ledger, retain historical evidence, run stale-current-identity/docs/hygiene/secret/conflict/generated-artifact checks, complete the ledgers, and create the final local parent handoff commit. Retain the worktree while Q20 is local-only.

If implementation changes strategy while retaining an implicated source owner, lifecycle/order, gitlink/artifact handoff, or proof burden, run a lightweight Reduction Check before adding machinery. Compare patching the selected shape, subtracting optional machinery, and reimplementing only the affected mechanism from the stable baseline.

## Validation Matrix

| Layer | Required command / proof | Acceptance predicate |
| --- | --- | --- |
| Target identity | Explicit official-tag fetch and Git/package inspection | Exact `7248bc1…`, parent/tree, lightweight tag, `1.18.20`, Bun `1.3.14`; configured fork remotes unchanged. |
| Merge structure | Ancestry and exact-parent checks | Q15 and target are ancestors; real merge parents are the recorded Q15 then target tips; no replacement history. |
| Earliest falsifier | `bun test test/session/compaction.test.ts test/plugin/codex.test.ts` | Target compaction shape and residency pass with retained one-message/physical/provenance/2,000-boundary behavior and `500k/372k/128k` GPT-5.6 limits. |
| Task/retry lifecycle | Focused Task, processor, retry, LLM, provider-error, Permission/Question/abort/rejection/Ready tests | Terminal child errors retain resumable task ID; finite retry policy and existing one-owner lifecycle/failure behavior pass. |
| Provider/workspace/Core | Focused provider/Codex/WS/Cloudflare/Cerebras/Copilot, workspace/config/HttpApi/auth/proxy, Core compaction/Runner/projector/migration tests | Target additions coexist with custom runtime catalog/routing/provenance and no silent contract regression. |
| Upstream closure | Frozen install; OpenCode typecheck/full/HttpApi; generated/client/SDK/Core/root checks; build-node | Lock, generated, migration, package, and build surfaces are canonical with no unintended tracked drift. |
| Exact source build | `OPENCODE_VERSION=1.18.20-avalonia.dev bun run build --single --baseline --skip-install` | Clean Q20 emits exact current baseline custom identity. |
| Parent deterministic | Controlled solution build; focused `FullyQualifiedName~SidecarEnsure`; reached Runtime/Controls/Zellij tests | Gitlink, both pins, fixtures, compaction, Task, provider, startup/security, and consumers agree before live proof. |
| Forced artifact | SidecarEnsure `--force` route from `docs/playbooks/test-selection.md` | Committed exact-gitlink current-RID executable/stamp/detached authority agree on source/version/RID/name/hash/build inputs; source-workspace-cold proven. |
| Live selected artifact | Exact reached live tests; `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, `Risk=BuildIntegration` | The selected artifact proves changed mechanisms and retained routes/lifecycle; source-only and fake-server proof are supplemental only. |
| Conditional reconnect | `Risk=RuntimeReconnect` only if parent event/transport ownership changes | Existing external-endpoint SSE reconnect remains coherent; omit with recorded non-reach otherwise. |
| Cumulative | `bash scripts/run-fast-tests.sh`; `bash scripts/run-slow-tests-with-sidecar.sh` | Final state passes canonical fast and all-slow; each repaired failure has an exact rerun. |
| Handoff hygiene | Diff/conflict/secret/private-data/stale-identity/generated/artifact/gitlink/pin/ancestry/clean-state checks | One current identity, classified ignored evidence, clean upstream and parent local commits, retained worktree for local-only gitlink. |
| Operator-only | Windows package/UI/managed-WSL and `Risk=RuntimeWslLifecycle` | Report `not run` from WSL unless a separate Windows-native operator supplies evidence. |

Repository watchdogs own timeout diagnosis; do not preempt them with narrower caller timeouts or widen a timed-out gate without diagnosing its named stage.

## Acceptance Criteria

- Final Q20 descends from both exact Q15 and official target, with a verified real two-parent merge and package/dev identity `1.18.20` / `1.18.20-avalonia.dev`.
- Target compaction, Task terminal-error, retry/stream, provider/model, workspace/config, Core lifecycle, dependency, and build behavior lands under the selected ownership dispositions.
- GPT-5.6 OAuth limits remain `500k/372k/128k`; current custom auth/global-event/workspace/ACP/proxy/provider-runtime/Runner/Tool/Task/Permission/Question/abort/rejection/Ready/catalog/provenance/chronology responsibilities remain covered without duplicate owners.
- Parent gitlink, Runtime pin, SidecarEnsure pin/help, controlled fixtures, current docs, stamp, detached authority, and current-RID artifact agree on final Q20 / `1.18.20-avalonia.dev`.
- Focused/full upstream, exact source build, parent deterministic, forced exact-gitlink artifact, reached live/risk, canonical fast, and all-slow outcomes are recorded honestly; Windows-only proof remains operator-owned/not run.
- Clean local upstream and parent handoff commits exist; publication remains an unrequested closeout operation and the worktree remains retained while the gitlink is local-only.

## Flat Done Ledger

- [x] Allocate the exclusive planning worktree and create the bootstrap plan.
- [x] Map current authority, exact selected source, current retained mechanisms, version-bearing parent consumers, and proof surfaces.
- [x] Audit exact `v1.18.20` identity, ancestry, release delta, conflict forecast, and retained-patch overlap.
- [x] Finalize mechanism ownership, implementation sequence, earliest falsifier, acceptance predicates, and validation matrix.
- [x] Reconcile the plan against the user outcome, repo authority, same-mechanism siblings, proof routes, exclusions, and speculative-scope guardrails.
- [x] Implementation owner creates and commits the upstream candidate.
- [x] Implementation owner records the provisional gitlink/version in the inherited parent candidate.
- [x] QA commits additive upstream test reconciliation and aligns the final gitlink/version/current fixtures/docs before artifact proof.
- [x] QA verifies exact-source current-RID artifact/runtime behavior and required focused/broad suites.
- [x] QA reconciles docs, blockers, commit state, and local handoff evidence.

## Manual Blocker And Bypass Ledger

| Item | State | Required handling | Bypass status |
| --- | --- | --- | --- |
| Upstream `v1.18.20` exact ref/commit | Verified as `7248bc1964b13fa67e601733f89ee9dc6dfa0563`; final source `667440997...` retains Q15-first/target-second merge ancestry | Preserve exact ancestry and final local branch | No bypass used |
| Current-RID custom sidecar artifact proof | Passed from committed parent `82420c...`; exact cache/cumulative/DebugHost bytes, stamps, detached authorities, version, source, RID, build inputs, focused live, risks, fast, and all-slow agree | Preserve the ignored local artifact snapshot only as validation evidence; rebuild for a later selected source | No bypass used; source-workspace-cold proven, dependency-cache-cold not claimed |
| Upstream and parent publication | Not requested | Retain local branches/worktree and commits; publish only on later explicit authorization | Deferred closeout, not a local blocker |
| Windows-native validation | Not run | Operator-owned separate Windows context if required by final acceptance | WSL-to-Windows interop prohibited |

## Final Local Handoff

No QA implementation or validation action remains. The additive final docs/ledger commit is the local task-branch handoff tip; retain this worktree and local upstream branch because publication was not requested and the selected gitlink remains local-only.

## Expansion Options

- Multi-RID publication/signing/download infrastructure, official or arbitrary-sidecar compatibility, provider/account UX, real-provider response quality, and adoption of upstream app/TUI features require separate explicit promotion.
- A Windows-native operator may later add package/UI/managed-WSL lifecycle evidence; that does not expand this WSL implementation route.

## Planning Reconciliation And Handoff

- **Synthesis:** complete for exact lineage, M1–M5 producer-to-consumer ownership, release-delta dispositions, same-mechanism siblings, parent identity consumers, artifact handoff, failure behavior, and focused/broad proof.
- **Important defaults:** real Q15-first/target-second merge; preserve GPT-5.6 limits; adopt target compaction and finite retry semantics under current owners; no protocol/API, fallback, compatibility, multi-RID, provider-account, or product-UI expansion.
- **Proof limitations:** source-workspace-cold is proven with retained dependency caches; dependency-cache-cold is not claimed. Windows package/UI/managed-WSL lifecycle is not run from WSL. Real provider/account/OAuth response quality, publication, release signing, and multi-RID support are excluded.
- **Review:** implementation review concerns and QA starting issues are closed by upstream deterministic WebSocket initial-attempt/retries/fallback coverage, exact artifact/live proof, complete risk/cumulative validation, and final whole-unit gap checks. No independent comprehensive scout review is claimed by this owner.
- **Exact next primary-agent action:** preserve the clean local parent/upstream handoff and review the canonical receipt; publish/integrate only on later explicit authorization.
