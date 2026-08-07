# OpenCode 1.18.15 Selected Sidecar Update Plan

**Status:** QA-complete local candidate; coordinator acceptance remains external; publication deferred/not requested
**Date:** 2026-08-07
**Outcome:** Update OpenCodeAvalonia's version-locked, custom selected sidecar from OpenCode `1.18.14` to `1.18.15`, preserving the current first-RC current-RID runtime contract and producing exact-source, artifact, focused, broad-validation, documentation, and local handoff evidence.

## Decisions for Review

- **Source integration:** branch from current selected source `1fb6fc040a18c7557512e173f37e8ac97931db40` and create a real two-parent merge with exact official `v1.18.15` source `d7b115f623760e68a4749d16508a9eca350f246f`; do not cherry-pick the release, replay the custom lineage onto the target, or use an ancestry-only stitch.
- **Compaction/order ownership:** integrate the target's repeated/orphaned compaction serialization and truncation-mtime fixes, but keep the existing custom physical-order/model-turn, exact revert/fork boundary, typed-continuity, plugin-isolation, and compact-catalog owners. Port target chronology predicates/tests to those owners rather than adding duplicate ordering logic.
- **Retained tool-result boundary:** use the inherited/target `2,000` UTF-16-code-unit limit for tool results serialized into compaction history. Below and at `2,000` remain unchanged; above retains the first `2,000` code units, including the existing JavaScript surrogate-split behavior, then appends `\n[truncated]`. Completed-tool attachment markers participate in the same aggregate before the boundary is applied. This is an adopted existing behavior, not a new compatibility or configuration surface.

## Blockers

- `none` currently known.

## Constraints And Locked Baseline

- The built-in runtime remains custom-sidecar-only, repository-selected-version-locked, and first-RC current-RID only.
- Do not add official/ambient sidecar fallback, arbitrary version negotiation, cache fallback, multi-RID claims, or public exposure of managed endpoint/auth/process internals.
- The implementation must use one exact clean upstream `1.18.15` source commit and record that commit through the parent gitlink and selected-source lock/provenance surfaces.
- Complete upstream source, parent integration, docs/tests, current-RID sidecar proof, validation, and local upstream-plus-parent handoff commits before any publication request. Local-only gitlink reachability is not a local completion blocker.
- WSL-native work may validate only WSL-native/current-RID routes. Windows launch, lifecycle, packaging, and UI proof remain operator-owned and must be reported honestly if relevant.
- Preserve current observable Runtime/Controls contracts and supported consumers unless the `1.18.15` delta proves a current contract change; repo-owned preview APIs may change only when the smallest correct current-scope adaptation requires it.

## Initial Scope

1. Identify and audit the exact upstream `1.18.14` → `1.18.15` delta, including same-mechanism siblings that can affect selected-sidecar build, startup, HTTP/SSE behavior, sessions/messages, permissions/questions, tool/task lifecycle, compaction/history, provider catalog, or packaging.
2. Advance the initialized `upstream/opencode` submodule on a clean task-scoped `avalonia/...` branch to an exact `1.18.15`-based commit, carrying only still-required OpenCodeAvalonia patches/adaptations.
3. Update parent version lock, gitlink, artifact/provenance expectations, tests, and current documentation needed to make `1.18.15` the sole selected source.
4. Build/provision the current portable artifact-RID sidecar and prove that the exact selected source produced the exercised artifact.
5. Run focused delta-driven proof, canonical fast tests, every matching risk-targeted slow group/exact slow test, and the sidecar-aware all-slow suite required by repository policy.
6. Create clean local upstream and parent handoff commits, with deferred publication recorded as not requested rather than blocked.

## Exclusions

- Publishing either the upstream task branch or parent task branch, merging to `origin/dev`, protected-root synchronization, or cleanup without a later explicit push/closeout request.
- Multi-RID support or proof, official-sidecar compatibility, dynamic sidecar negotiation, release-download/signature policy, or unrelated upstream feature adoption.
- Windows-native validation from this WSL session.
- Refactoring unrelated Runtime, Controls, sample-host, workflow, or test architecture while performing the version update.

## Applicable Authority

- `AGENTS.md` and the loaded `worktree-flow` procedure.
- `plans/README.md`, which now routes current selected-source authority through this `1.18.15` update ledger on the task branch.
- Current sidecar policy, version-lock, current-RID, upstream-workspace, and publication decisions under `docs/decisions/`.
- Current implementation truth and proof routes in `docs/architecture/current-state.md`, `docs/playbooks/agent-workflow-scripts.md`, and `docs/playbooks/test-selection.md`.
- Source, current callers, tests, selected-source lock/provenance files, and exact upstream history remain ground truth.

## Established Baseline Facts

- Parent baseline is fetched `origin/dev` commit `73e2ffb4ba6ceae4681d282be01816d83d97a3a3`. It records current selected upstream source `Q=1fb6fc040a18c7557512e173f37e8ac97931db40` and identity `1.18.14-avalonia.dev`.
- Exact official lightweight tag `v1.18.15` resolves to `d7b115f623760e68a4749d16508a9eca350f246f`, parent `325529761beb79a004de6d86e48b8db69cf4eba3`, tree `1b5500abd3b02c0822f699b53395cfd194883643`, package `1.18.15`, and Bun `1.3.14`.
- Exact official `v1.18.14` is `65cf14df16c191f3e9684f0d9a8bae69103ced6d`. It is not an ancestor of `v1.18.15`; both release commits branch after merge base `709c195905c260299facd5b566d9ab537c48c3bc`. The target is 32 commits ahead and one release commit behind `v1.18.14`.
- Q and `v1.18.15` are also diverged from merge base `709c1959...`; the target is 32 commits ahead and 86 behind Q. A real merge is therefore required to preserve exact target ancestry and current custom lineage.
- The complete official direct-tree delta is 294 files. Most volume is release/version synchronization, localization, app/TUI/web/desktop/stats/console content, and generated guidance outside the OpenCodeAvalonia product boundary. Selected-sidecar-relevant production changes are narrow: repeated-compaction serialization, truncation cleanup ordering, chronological message/revert/fork behavior, and embedded HttpApi UI CSP.
- Root dependencies and patch files do not change; Bun stays `1.3.14`; `packages/opencode/package.json` changes only version; `bun.lock` changes workspace-version records; no public protocol/schema/client/SDK source change is present in the official final-tree diff. Canonical generated/drift checks remain required because the custom selected lineage owns generated output.

## QA Execution Evidence

### Sequential QA transfer preflight

- The fresh QA owner re-read repository/worktree authority and verified the assigned workspace `/home/operator/source/repos/worktrees/opencode-1-18-15-update` on `ai/opencode-1-18-15-update`; no second worktree was allocated and the transferred prior writer is terminal/quiescent.
- Parent `HEAD` is inherited implementation commit `618b9431fea3b3243c81d8ebf5d5479fb1617607`, one commit ahead of fetched `origin/dev` `73e2ffb4ba6ceae4681d282be01816d83d97a3a3`; `origin/dev` is an ancestor and the reverse ancestry check is false.
- The parent had no staged or unmerged files. Its task-owned dirty candidate contained the Q15 gitlink, aligned pins/help, controlled fixtures, current docs/routing, and this sole untracked durable ledger. Full HEAD-to-working and `origin/dev`-to-working diffs were inspected before staging.
- `HEAD` recorded gitlink `9e3564bbcf3ad64e7c02e6cc77706af24b67db4e`; the clean working submodule on `avalonia/opencode-1-18-15` was exactly final Q15 `6f6ad604f49620bfc95de0e9a420e5fec722b9b8`. Recent parent/upstream history and both Q/official-target ancestry checks agreed with the transferred identities.
- Current docs were narrowed before the candidate commit so they identify the selected source while explicitly marking artifact, live Runtime, and cumulative proof as pending rather than claiming future QA results.

### Exact identities

- Parent stable baseline and fetched `origin/dev`: `73e2ffb4ba6ceae4681d282be01816d83d97a3a3`.
- Inherited provisional parent commit: `618b9431fea3b3243c81d8ebf5d5479fb1617607`, tree `1ff1f1cff1ba78efaed876a08dcf8259743a2ae5`, parent `73e2ffb4...`.
- Upstream selected baseline Q: `1fb6fc040a18c7557512e173f37e8ac97931db40`.
- Exact official target: `d7b115f623760e68a4749d16508a9eca350f246f` (`v1.18.15`, tree `1b5500abd3b02c0822f699b53395cfd194883643`, Bun `1.3.14`).
- Inherited real merge: `9e3564bbcf3ad64e7c02e6cc77706af24b67db4e`, tree `798fff9bf0043d62de5734b11651979fb7501a86`, parents Q then exact target.
- Final QA upstream Q15: `6f6ad604f49620bfc95de0e9a420e5fec722b9b8`, tree `fb5242698f6ae1b226601edcde2e03d6c0342fe2`, parent `9e3564bb...`, branch `avalonia/opencode-1-18-15`. Q and the exact target are both ancestors. The branch and submodule are clean; publication is not requested.

### Upstream repairs

- Ported target repeated/orphaned compaction serialization, physical chronology, completed-parent, revert/fork, mtime cleanup, blob CSP, and release/build identity assertions onto retained custom test owners.
- Added explicit below/at/above `2,000` UTF-16-code-unit compaction tool-result proof, including a split surrogate and attachment-marker aggregation.
- Replaced the stale compaction conversion-spy assertion with direct proof of the new one-user-message serialized model input while retaining plugin-input/output provenance stripping and persisted-source immutability checks.
- Repaired the retained `modelTurn` task projection so unstarted compaction/subtask work at or before the physical terminal boundary is not re-admitted; the existing physical-time/UTF-8-ID comparator remains the only order owner.
- Repaired `packages/sdk-next/test/embedded.test.ts` so its global `Database.node` and test database directory share one module-lifetime owner. The prior per-test flag/path mutation deleted the first path after the node had captured it, causing deterministic post-first-test `SQLITE_CANTOPEN` failures.

### Upstream validation and failure history

| Command / proof | Result |
| --- | --- |
| `bun --version` through existing `$HOME/.bun/bin` fallback | passed: `1.3.14`; no install/profile mutation |
| First `bun test test/session/compaction.test.ts` | blocked before tests: missing `@opentui/solid/preload`; frozen install was required |
| `bun install --frozen-lockfile --ignore-scripts` | passed: 4,715 packages; no lock drift |
| Earliest compaction run after install | failed: stale conversion-spy assertion and one overbroad repeated-history expectation; tests repaired to the selected serialization owner |
| Exact compaction rerun after repair | passed: 56 passed, 1 skipped, 0 failed |
| Initial chronology/model-turn/prompt group | failed: new terminal-boundary predicate received two tasks rather than one; production owner repaired |
| Exact `message-v2.test.ts` rerun | passed: 44/44 |
| Consolidated target files | passed: 275 passed, 2 skipped, 0 failed across eight files |
| Retained M4 sibling selection | passed: 461 passed, 1 skipped, 0 failed across 19 processor/Runner/Tool/Task/Permission/Question/abort/retry/provider/auth/event/ACP/proxy/HttpApi files |
| `bun run typecheck` from `packages/opencode` | passed |
| `bun run test` from `packages/opencode` | passed: 3,327 passed, 22 skipped, 1 todo, 0 failed |
| `bun run test:httpapi` | passed: 216 pass, 0 fail/skip/missing/extra |
| Client `check:generated`, typecheck, tests | passed: 16/16; no tracked generated drift |
| Legacy SDK build/drift/typecheck/tests | passed: 1/1; no tracked generated drift |
| Initial SDK-next typecheck/tests | typecheck passed; tests failed 3/5 with deterministic `SQLITE_CANTOPEN` after the first test |
| Exact SDK-next embedded rerun after lifetime repair | passed: 4/4 |
| Final SDK-next typecheck/tests | passed: 5/5 |
| Root `bun run typecheck` | passed: 30/30 Turbo tasks |
| Core migration `--check`, typecheck, full tests | passed: 1,090/1,090; no migration drift |
| `bun run script/build-node.ts` | passed; emitted bundle contains the exact `Script.version` generated for this branch |
| Extra direct `node dist/node/node.js --version` probe | failed before application startup because the intentionally externalized `@lydell/node-pty` package is absent from the frozen `--ignore-scripts` staging shape; classified as a non-acceptance diagnostic because no current authority or caller requires that noncanonical staging route |
| `OPENCODE_VERSION=1.18.15-avalonia.dev bun run build --single --baseline --skip-install` | passed; current and baseline `linux-x64` smoke each reported `1.18.15-avalonia.dev` |
| Upstream formatting and exact post-format compaction/SDK-next reruns | passed: compaction 56/1/0; SDK-next 5/5 |
| Upstream commit preflight | one initial read-only shell-quoting syntax error; corrected status/diff/staged/conflict/secret/generated-noise checks passed before additive commit |

### Parent candidate and deterministic proof

- Additive aligned parent candidate `90cf5fa80bf3ffe912e3a1b686e9e2f0cd2cff86`, tree `646285e75646da08826fefda157b05770d7f6530`, parent `618b9431fea3b3243c81d8ebf5d5479fb1617607`, records exact gitlink Q15 before artifact production. Its commit contains aligned Runtime/SidecarEnsure pins/help, controlled Runtime/Zellij fixtures, current docs/routing, and this ledger.
- The first commit attempt stopped safely when `git diff --cached --check` found two inherited trailing-space lines in this plan. Removing those spaces and rerunning the complete staged check produced the additive commit; no hook mutation followed.
- Provisioning-disabled `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false` passed with 0 warnings and 0 errors.
- Focused `FullyQualifiedName~SidecarEnsure` passed 350 with one expected Windows-only skip and 0 failures.
- Complete non-slow reached project proof passed: Runtime 1,463 with eight expected platform/fixture skips; Controls 608; Zellij SampleHost 329; 0 failures. This closes deterministic compaction/source-cut/chronology/provenance/startup/security/session/event/lifecycle/Tool/Task/Permission/Question/provider/retry consumers before live proof.

### Immutable ignored artifact snapshot

All paths below are ignored local QA evidence, not staged release payloads. Provenance is committed parent `90cf5fa8...`, exact gitlink/source Q15, `1.18.15-avalonia.dev`, portable artifact RID `linux-x64`, authoritative workspace `packages/opencode`, a source-workspace-cold forced SidecarEnsure build with retained dependency caches, and Bun `1.3.14`.

| Artifact | Size | Mode | SHA-256 |
| --- | ---: | ---: | --- |
| `artifacts/opencode-sidecars/dev/1.18.15-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | 184,064,128 | `0755` | `048281E2C9187BED595CBAEEC4D5CD23EB5CA5CF6293A6D56DA9E9465BB9A8F9` |
| `artifacts/opencode-sidecars/dev/1.18.15-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | 2,448 | `0600` | `0DDB9DDCA3FAFECBE890B00A62CF0A17EBF6B45A019064A0C32CBCBCFCF459AA` |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | 184,064,128 | `0755` | `048281E2C9187BED595CBAEEC4D5CD23EB5CA5CF6293A6D56DA9E9465BB9A8F9` |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | 2,558 | `0600` | `B878F44A2F0AC48D9224A358D3A3734970D5C5BEC7F85BE9D8B271B4B1A4586B` |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | 231 | `0600` | `89D5EA0299F00B7CF97211391DA48B8E3ECA052F467A4BE8E47B9162F2EAAA71` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | 184,064,128 | `0755` | `048281E2C9187BED595CBAEEC4D5CD23EB5CA5CF6293A6D56DA9E9465BB9A8F9` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | 2,571 | `0600` | `96E638FD6870D7417E8EC179B4EFE26C2B014EA2A23FFD5943736662F4756619` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | 231 | `0600` | `89D5EA0299F00B7CF97211391DA48B8E3ECA052F467A4BE8E47B9162F2EAAA71` |

- Cache, cumulative app, and final DebugHost executable bytes are equal. Cumulative and DebugHost detached authorities are equal. All stamps share identity hash `06D7AC5CCFBB542BD034A90659256FFA0CEECEDD77EF1D86E039F656924073CD`; timestamp/path-specific stamp bytes correctly differ while their complete `identity` objects agree.
- Detached authority schema 1 agrees on version `1.18.15-avalonia.dev`, RID `linux-x64`, source Q15, and executable SHA-256 `048281E2...A8F9`. The cumulative app executable also reported `1.18.15-avalonia.dev` under the canonical packaged binary route.
- Identity records parent gitlink/upstream Q15, package `1.18.15`, distribution `opencode-linux-x64-baseline`, executable `opencode`, frozen install, and exact dev build commands. Normalization schema 2 records workspace `packages/opencode`, no mutable pins or changed normalized files, source-lock SHA-256 `F418235546178580D1EA6733A29AAC3B826F4BD4FE9A19649929C7320E44B70B`, plan fingerprint `CE96FAED...F1DE`, and normalizer SHA-256 `E071322D...5C37`.
- Rehashing source/build inputs matched the stamp: root package `90619341...CA`; OpenCode package `185A4B3B...F567`; Bun lock `F4182355...B70B`; build script `C98C0685...F19D`; SidecarEnsure source `82621DF5...BFF`; project `FF04A717...EE4`.
- `--force` materialized a fresh disposable exact-gitlink workspace and reran frozen install/build, proving source-workspace-cold only. Existing Bun dependency caches were retained, so dependency-cache-cold is not claimed.
- Two read-only metadata probes initially failed on the stamp's UTF-8 BOM and then on an incorrect top-level hash-key assumption. Corrected BOM-aware/nested-key reads passed and verified all identities/hashes; these were proof-harness diagnostics and did not mutate source, artifact bytes, or candidate state.

### Live, risk-targeted, and cumulative parent validation

| Command / proof | Result |
| --- | --- |
| Exact compaction release/convergence plus both source-cut topology cases through the slow helper | passed: 3/3 against the selected artifact |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | passed: 73/73 |
| same helper with `Risk=RuntimeLifecycle` | passed: 12/12 |
| same helper with `Risk=RuntimeReconnect` | passed: 1/1 |
| same helper with `Risk=BuildIntegration` | passed: 1/1 |
| `bash scripts/run-fast-tests.sh` | passed: Core 36, Runtime 1,463 plus eight expected skips, Controls 608, DebugHost 89, Zellij 329, LSP Broker 13, deterministic LiveSmoke 30, shaping 5; 2,573 passed total |
| `bash scripts/run-slow-tests-with-sidecar.sh` | passed: Runtime 37 and Controls 21; 58/58 total |
| Windows current-RID/package/UI/managed-WSL live and `Risk=RuntimeWslLifecycle` | not run: operator-owned Windows-native boundary |
| Real-provider response quality, provider accounts, OAuth, and provider UX | not applicable: excluded from this deterministic selected-artifact update |

Every repository watchdog stage passed. No parent production/test repair was required after the committed Q15 alignment. The final docs/ledger change records proof only and does not stale the product/artifact evidence.

### QA starting issues and mechanism closure

- **Target test/docs reconciliation — complete:** upstream target/custom tests are reconciled; parent pins, controlled fixtures, README, current routing, architecture, reference, playbook identity wording, and current-status decision notes identify Q15/`1.18.15-avalonia.dev`; historical identities/hashes remain intact.
- **Upstream executable closure — complete:** all supplied upstream focused/full/typecheck/generated/build evidence is retained; the noncanonical direct Node probe is correctly classified as a non-acceptance diagnostic.
- **Exact-gitlink artifact/runtime proof — complete:** committed parent Q15 produced the forced source-workspace-cold selected artifact; stamp/authority/app-local bytes and live Runtime routes agree.
- **Cumulative validation/docs/commit closure — complete:** deterministic, exact live, reached risk, canonical fast, all-slow, docs, hygiene, artifact classification, and additive local handoff are closed. The final additive docs/ledger commit is the commit containing this completed record; its exact SHA/tree is reported in the QA receipt after Git derives it.
- **M1 complete:** Q15 has Q and exact official-target ancestry; package/Bun/dev identity, gitlink, both pins/help, fixtures, stamps, authority, executable, and docs are coherent with no stale current fallback/negotiation identity.
- **M2 complete:** one repeated-compaction textual user message retains text/files/reasoning/tool calls/inputs/results, the adopted 2,000 UTF-16 boundary and marker aggregation, current head/tail/summary/plugin-provenance/catalog/continuity/source-cut/Stop/Runner ownership, and seven-day mtime cleanup semantics.
- **M3 complete:** one physical-time/UTF-8-ID comparator and `modelTurn` own chronology; terminal-boundary task selection, completed-parent prompt, exact revert/fork boundaries, fail-closed missing boundary, and typed/provenance/attachment/message/part remap all pass.
- **M4 complete:** custom HttpApi/auth/workspace/global-event/ACP/retry/provider/Runner/Tool/Task/abort/Permission/Question/rejection/Ready/catalog/provenance and target CSP/build-node siblings retain one owner and pass source, deterministic, and selected-artifact proof.
- **M5 complete:** clean Q15 → committed aligned parent → forced exact-gitlink artifact → stamp/detached authority/app-local immutable launch → live Runtime → current docs/ledger → additive local commits is complete.
- Same-mechanism sibling search is complete for M1–M5. No unresolved caller, route, lifecycle edge, alternate owner, proof lead, fallback, compatibility shim, dynamic negotiation, or multi-RID promotion remains.

## Known Mechanism And Work Areas

- Upstream source identity: release/tag/commit, local patch ancestry, clean task-scoped branch, and parent gitlink.
- Parent selection/provenance: selected-version lock, expected source commit, artifact metadata, SidecarEnsure, packaging, and stale-version guards.
- Build/artifact route: repository-selected source → current artifact RID sidecar → DebugHost/test consumption with exact provenance.
- Runtime compatibility: managed startup/security, HTTP/SSE transport and global event stream, workspace/session/message/catalog flows, permission/question/tool/task lifecycle, transcript/compaction behavior, and failure closure.
- Proof and documentation: delta-targeted tests, fast/slow suites, current truth, plan routing, and exact local handoff state.

## Official Delta And Custom-Lineage Disposition

| Target mechanism | Official source/tests | Required disposition |
| --- | --- | --- |
| Repeated/orphaned compaction history (`b7f93633...`) | `packages/opencode/src/session/compaction.ts` plus `test/session/compaction.test.ts` | Integrate one textual user-message serialization, including tool calls/results, while retaining custom head/tail selection, previous-summary prompt, plugin transformation, server-provenance isolation, compact catalog, and typed continuity. |
| Truncation cleanup (`d4682019...`) | truncation production/test paths | Adopt file-mtime ordering instead of wrap-prone ID-derived time; no current custom owner conflicts. |
| Chronological revert/fork (`a54a693a...`) | `src/session/revert.ts`, `session.ts`, related tests | Retain the stronger custom exact-index boundary, fail-closed missing-boundary, fork-tail, provenance, and continuity remap owner; import target nonmonotonic-ID predicates/tests. |
| Chronological legacy message loop (`db581e47...`) | `message-v2.ts`, `prompt.ts`, pagination/prompt tests | Keep custom `compareHydratedMessagePhysicalOrder`/`modelTurn` as sole time-first plus ID-tie-break chronology owner; port target completed-parent/nonmonotonic-ID test cases rather than duplicate production sorting. |
| Embedded HttpApi UI CSP (`23bbc5cd...`, `24470e52...`) | HttpApi UI source/test and `build-node.ts` | Import as upstream source content and run its focused test/build path; no new parent route or UI product scope. |
| Release/build synchronization | 28 workspace manifests, `bun.lock`, VS Code manifest, Nix/publish/build files | Resolve official version conflicts to `1.18.15`; preserve no stale custom package-version record. Keep Bun `1.3.14`. |
| Structured stream-error generated test | `processor-effect.test.ts` call-shape adjustment | Current Q already has the corrected `MessageV2.parts({ sessionID, messageID })` shape; retain the current broader processor lifecycle proof. |
| App/TUI/web/localization/stats/console/desktop | Upstream-only surfaces | Import through exact target ancestry but do not create OpenCodeAvalonia product, UI, provider/account, or release claims from them. |

The true merge-base forecast reaches 43 overlapping files: 30 mechanical release/version paths, six semantic source/test paths with eight conflict regions (`compaction.ts`, `message-v2.ts`, `prompt.ts`, `revert.ts`, `session.ts`, and `message-v2.test.ts`), and seven clean test overlaps. Actual conflict output and final tree remain implementation evidence.

## Selected Strategy And Reduction Check

- **Patch current shape:** selected. Create `avalonia/opencode-1-18-15` from Q and merge exact target `d7b115f6...`, preserving both as ancestors. Resolve mechanical versions to `1.18.15`; resolve semantic files by the ownership matrix above.
- **Subtract optional machinery:** remove no current custom owner merely because the target added narrower chronology predicates. A custom patch may be deleted only when the final target-equivalent owner covers its current callers, lifecycle/failure behavior, and tests.
- **Reimplement from target:** rejected. Replaying the custom 86-commit side would reopen broad HttpApi, session, compaction, provenance, Tool/Task, Permission/Question, provider-catalog, and event ownership with no current benefit.
- **Cherry-pick/apply target delta:** rejected because it loses exact official target ancestry and complicates the gitlink publication/recoverability proof.
- **Earliest falsifier:** the actual two-parent merge plus ancestry/conflict-scope checks, immediately followed by `bun test test/session/compaction.test.ts`. Failure of the target repeated-compaction regression alongside current custom tail/summary/plugin/provenance cases invalidates the bounded semantic-resolution strategy before generated, artifact, or broad validation work.

## Semantic Mechanism Map

### M1 — Exact source lineage and selected identity

**Flow:** official tag/package identity → current custom Q → real two-parent merge → clean local final source `Q15` → parent gitlink and Runtime/SidecarEnsure pins → stamps, detached authority, executable, and app-local selected artifact.

**Acceptance/failure:** both Q and `d7b115f6...` must be ancestors of `Q15`; package and stamped identity must be `1.18.15` / `1.18.15-avalonia.dev`; wrong ancestry, an `ours` stitch, stale version, configured-remote mutation, generated drift, or pin/gitlink mismatch fails the gate. Final Q15 SHA/tree and artifact hashes are implementation evidence, not predeclared design.

### M2 — Compaction input serialization, history ownership, and truncation

**Flow:** persisted physical message history → current physical/model-turn ordering → compact head/tail and prior-summary selection → target one-user-message serialization for repeated/orphaned compaction history → provenance-safe plugin/model input → summary/marker/status/catalog persistence → Runtime selected source cut and transcript convergence. Truncation cleanup separately orders eligible files by filesystem mtime.

**Acceptance/failure:** no orphan assistant tool turn begins repeated-compaction input; tool calls/results remain represented; current compact catalog, typed continuity, plugin provenance stripping, source cut/order, Stop independence, and one Runner/successor remain intact. Missing boundary/provenance remains fail closed. Do not introduce a second ordering, summary, replay, or continuity owner.

### M3 — Chronological session, prompt, revert, and fork behavior

**Flow:** hydrated messages → one physical time-first/ID-tie-break comparator and `modelTurn` grouping → completed-parent prompt-loop selection → exact-index revert/fork boundary → remapped fork tail/typed continuity/provenance → current Runtime consumers.

**Acceptance/failure:** nonmonotonic IDs cannot reorder physical chronology or choose the wrong completed assistant/revert/fork boundary. Retain current exact-boundary failure and typed remap behavior; target tests attach to the existing custom owner.

### M4 — Retained selected-sidecar contracts and siblings

The target has no production replacement for authenticated custom HttpApi and workspace routing, `/global/event`, ACP drain/cache usage, compatible stream retry, provider runtime catalog/default/context, one Runner plus successor, atomic per-call Tool/Task, callback AbortSignal ownership, Permission/Question one-winner settlement, blocked-rejection `finish:"stop"`, Ready publication, compact catalog, or typed/plugin provenance. Preserve these owners and run focused retained regressions before broad source proof.

### M5 — Trusted build, artifact intake, and local handoff

**Flow:** clean Q15 → committed parent gitlink/pins → SidecarEnsure exact-gitlink disposable tracked source → frozen Bun `1.3.14` install/build → current portable artifact-RID executable → provenance stamp plus detached authority → app-local staging → immutable launch ticket → live Runtime/Controls proof → current docs and clean local parent handoff.

**Acceptance/failure:** old cache, mismatched source/version/RID/name/hash/provenance, unsupported RID, absent executable permission/authority, source-only proof, or fake-server substitution fails closed. Publication is a later closeout concern, not an implementation prerequisite.

## Parent Update Inventory

### Operational identity owners

- Parent gitlink `upstream/opencode`.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`: `CustomDevVersion` and `ExpectedForkCommit`.
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`: `DefaultDevVersion`, `ExpectedForkSourceCommit`, and CLI-help default text.
- Controlled current-version/source fixtures in `tests/OpenCodeAvalonia.Runtime.Tests/SidecarEnsureIdentityTests.cs`, `SidecarEnsureNativeBunWorkspaceTests.cs`, and `SidecarEnsureManagedWslPackageTests.cs`.
- Selected-version fixtures in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- Update package-version fixtures from `1.18.14` to `1.18.15` only where they model the current selected checkout; retain intentional stale/malformed/negative versions.

### Current truth and routing after proof

- `README.md` and `plans/README.md`.
- `docs/architecture/current-state.md` and the current selected-source section of `docs/architecture/upstream-opencode-investigation.md`.
- `docs/reference/control-contract.md`, `compatibility-versioning.md`, and `release-readiness.md`.
- `docs/playbooks/docs-maintenance.md` exact first-RC identity text; keep generic test-selection commands unchanged unless reached behavior changes their required route.
- Current-status/supersession wording in `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `2026-04-28-first-rc-current-rid-sidecar-scope.md`, `2026-05-03-repo-sidecar-version-lock-policy.md`, `2026-05-03-shared-app-process-sidecar-topology.md`, and `2026-07-16-exact-dev-sidecar-immutable-launch.md`.
- Preserve historical plans, old artifact hashes, and deliberate negative/stale fixtures. Add only minimal supersession routing where a current statement would otherwise remain false.

## Implementation Sequence And Gates

1. **Transfer and verify the assigned workspace.** Re-read authority; verify `/home/operator/source/repos/worktrees/opencode-1-18-15-update`, branch `ai/opencode-1-18-15-update`, tracked state containing only this plan, and fetched `origin/dev` ancestry. Continue in this workspace; do not allocate another.
2. **Initialize only this worktree's submodule.** Initialize/update `upstream/opencode`, prove recorded start Q, clean status, and configured fork remote; create local `avalonia/opencode-1-18-15` from Q.
3. **Acquire and verify exact target.** Fetch explicit `refs/tags/v1.18.15` from the official URL without changing configured remotes. Verify `d7b115f6...`, parent/tree, package `1.18.15`, Bun `1.3.14`, and diverged topology.
4. **Run the structural/behavioral falsifier.** Merge target into Q as a real two-parent merge. Prove both ancestors; resolve the 30 mechanical paths to target version and semantic paths by M2/M3 ownership. Run `test/session/compaction.test.ts` immediately. Stop broad work if one-owner compaction/provenance behavior cannot satisfy both target and current predicates.
5. **Close the reached source mechanisms.** Run focused chronology/model-turn/prompt, revert/fork, truncation, HttpApi UI, processor/Runner/Tool/Task/Permission/Question/abort, compact catalog, typed provenance, provider catalog, auth, event, ACP, proxy, retry, and HttpApi tests. Add or adapt tests only where the target predicate lacks coverage under the retained custom owner.
6. **Close upstream package/build contracts.** Run frozen install, package typecheck/full tests/strict HttpApi, client generated check/tests, canonical legacy SDK build/drift, root and SDK checks required by current upstream scripts, core migration/typecheck/tests, and exact `OPENCODE_VERSION=1.18.15-avalonia.dev` single baseline build. Repair failures at their semantic owner and exact-rerun before broad reruns.
7. **Commit clean upstream source.** Commit final Q15 on `avalonia/opencode-1-18-15`; record parents/tree, target/Q/custom-anchor ancestry, exact source validation, conflict dispositions, and clean status. Do not push.
8. **Reconcile current parent authority.** Fetch/classify parent `origin/dev` in both ancestry directions. Integrate only if necessary on this task branch, resolve by mechanism, and recompute outgoing gitlink ancestry before pinning.
9. **Create the committed parent candidate.** Update gitlink, Runtime/SidecarEnsure pins/help, controlled current fixtures, and provisional current docs to Q15 / `1.18.15-avalonia.dev`. Commit this candidate before artifact production because SidecarEnsure reads `HEAD:upstream/opencode`.
10. **Run parent deterministic proof.** Build with sidecar provisioning disabled where appropriate; run focused SidecarEnsure identity/native/managed-WSL-package tests and reached Runtime/Controls compaction, source-cut, chronology, provenance, startup/security, lifecycle, session, event, Tool/Task, Permission/Question, provider, and retry siblings.
11. **Run the artifact falsifier.** Force SidecarEnsure from the committed parent candidate. Verify source-workspace-cold current-RID executable, mode, byte identity across cache/app-local copies, version/source/RID/name, normalization/build inputs, stamp identity, and detached authority. Record ignored artifact paths, sizes, modes, SHA-256 values, and provenance without staging them; do not claim dependency-cache-cold unless separately proven.
12. **Run live and cumulative proof.** First run the exact selected-artifact compaction release/convergence and source-cut tests, then `Risk=RuntimeSidecar`; run reached `Risk=RuntimeLifecycle`, `Risk=RuntimeReconnect`, and `Risk=BuildIntegration` groups when final touched paths still reach them. Run canonical fast and all-slow at final state.
13. **Reconcile docs and local handoff.** Replace current identity/proof routing with Q15 / `1.18.15-avalonia.dev` and this ledger, retain historical evidence, run stale-current-identity/hygiene scans, record all source/artifact/test results, and create the final clean local parent handoff commit. Retain the worktree while the gitlink is local-only.

If implementation nominally pivots while retaining the implicated source owner, ordering/lifecycle, gitlink/artifact handoff, or proof burden, repeat the lightweight Reduction Check before adding machinery. A real pivot must replace/reassign a causal owner and make a different executable prediction.

## Validation Matrix

| Layer | Required command/proof | Acceptance predicate |
| --- | --- | --- |
| Target identity | Explicit official-tag fetch plus Git/package inspection | Exact `d7b115f6...`, parent/tree, package `1.18.15`, Bun `1.3.14`; configured fork remotes unchanged. |
| Merge/compaction falsifier | Real merge and `bun test test/session/compaction.test.ts` from `packages/opencode` | Both target/Q ancestry; target repeated-compaction serialization and retained tail/summary/plugin/provenance cases pass under one owner. |
| Chronology/model-turn | `bun test test/session/message-v2.test.ts test/session/messages-pagination.test.ts test/session/prompt.test.ts` | Nonmonotonic IDs preserve physical order and completed-parent selection through existing custom owner. |
| Revert/fork | `bun test test/session/revert-compact.test.ts test/session/session.test.ts` | Exact index boundaries, failure behavior, fork tail, continuity, and provenance remain coherent. |
| Truncation/UI | `bun test test/tool/truncation.test.ts test/server/httpapi-ui.test.ts` | mtime cleanup and target CSP behavior pass without parent product expansion. |
| Retained lifecycle | Focused current processor, Runner, Permission, Question, abort, Tool/Task, compaction/catalog/provenance, provider, auth/event/proxy/retry suites | Target merge retains one lifecycle/order/retry owner and all supported selected-sidecar routes. |
| Upstream closure | Frozen install; package typecheck/full test/`test:httpapi`; client generated check/tests; canonical SDK/core/root checks | Lock/build/generated/schema/migration surfaces are canonical and no unintended tracked drift remains. |
| Exact source build | `OPENCODE_VERSION=1.18.15-avalonia.dev bun run build --single --baseline --skip-install` | Clean Q15 emits exact stamped identity for current baseline distribution. |
| Parent deterministic | `dotnet build OpenCodeAvalonia.sln -m:1` with provisioning controlled; focused `FullyQualifiedName~SidecarEnsure`; reached exact Runtime/Controls tests | Gitlink, both pins, fixtures, provenance, compaction/source-cut, lifecycle, and consumers agree before live proof. |
| Forced artifact | Forced SidecarEnsure command from `docs/playbooks/test-selection.md` | Committed exact-gitlink current-RID executable/stamp/detached authority agree on final identity and bytes; source-workspace-cold proven. |
| Live selected artifact | Exact compaction/source-cut live tests, then `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | Exact selected artifact proves target compaction/history changes plus retained supported routes/events/session lifecycle. |
| Reached risk siblings | Same helper with `Risk=RuntimeLifecycle`, `Risk=RuntimeReconnect`, and `Risk=BuildIntegration` when reached | Lifecycle/reconnect/build integration remain coherent; exact tests may replace a group only when final reach is demonstrably narrower. |
| Cumulative | `bash scripts/run-fast-tests.sh`, then `bash scripts/run-slow-tests-with-sidecar.sh` | Final task-branch state passes canonical fast and all-slow; every repaired failure has an exact rerun. |
| Hygiene/handoff | Conflict, diff-check, secret/private-data, stale-current-identity, gitlink/pin, ancestry, clean-status, ignored-artifact classification | One final current identity; clean local upstream and parent commits; generated evidence remains ignored/classified. |
| Operator-only | Windows current-RID/package/UI and `Risk=RuntimeWslLifecycle` | `not run` from WSL unless a separate Windows-native operator records it; never infer success. |

Repository watchdogs must own timeout diagnosis; caller timeouts must not preempt them. Do not widen a timed-out repository gate without diagnosing its named stage.

## Acceptance Criteria

- Final Q15 descends from both current selected Q and exact official `d7b115f6...`; its package/stamped identity is `1.18.15` / `1.18.15-avalonia.dev`; configured remotes remain unchanged.
- Target repeated-compaction serialization and mtime truncation land; target chronology/revert/fork predicates are satisfied by the retained single custom order/model-turn/boundary owners without duplicate lifecycle or compatibility machinery.
- Existing custom HttpApi/auth/event, ACP/proxy/retry, provider catalog, Runner, Tool/Task, Permission/Question, rejection/Ready, compact catalog, typed continuity, and plugin-provenance responsibilities remain covered.
- Parent gitlink, Runtime pin, SidecarEnsure pin/help, controlled current fixtures, current docs, stamps, authority, and current-RID artifact all agree on Q15 / `1.18.15-avalonia.dev`.
- Focused/full upstream, exact source build, parent deterministic, forced current-RID artifact, reached risk groups, canonical fast, and all-slow validation are honestly recorded. Windows-only proof remains explicitly `not run`/operator-owned.
- Current docs route selected-source/artifact truth to this plan while `1.18.14` and older artifacts remain historical evidence.
- Clean local upstream and parent handoff commits exist. Deferred publication remains a separate unrequested closeout state.

## Current Decisions And Blockers

- Use a direct, breaking selected-version replacement from `1.18.14` to `1.18.15`; do not retain dual-version compatibility.
- Do not change parent Runtime/Controls behavior unless focused target source and selected-artifact proof exposes a real current consumer incompatibility; the known target delta is upstream session/build work, not a new parent API.
- No blocker is established. Failure to obtain exact source, build the current-RID artifact, or prove required runtime behavior must be recorded against the affected ledger item rather than bypassed.

## Done Ledger

- [x] Allocate exclusive planning worktree `/home/operator/source/repos/worktrees/opencode-1-18-15-update` on `ai/opencode-1-18-15-update` from fetched `origin/dev`.
- [x] Create the bootstrap plan artifact before broad discovery.
- [x] Map current sidecar authority, `1.18.14` predecessor evidence, selected-source/provenance surfaces, callers, tests, docs, and validation routes.
- [x] Audit exact upstream `1.18.14` → `1.18.15` source/release/dependency delta and carried patch ancestry.
- [x] Synthesize implementation slices, earliest falsification proofs, same-mechanism sibling coverage, and documentation obligations.
- [x] Reconcile the final plan against the user outcome, repository policy, supported consumers, proof routes, exclusions, and manual ledger.
- [x] Implementation/QA: create clean local upstream `1.18.15` source commit Q15 with exact target/Q ancestry and complete upstream closure.
- [x] Implementation/QA: commit the aligned parent Q15 gitlink/pins, required adaptations, fixtures, and provisional docs.
- [x] QA: provision and verify exact current-RID artifact; run focused, fast, risk-targeted slow, and all-slow validation.
- [x] QA: commit the final local parent handoff and record deferred publication state.

## Manual Blocker And Bypass Ledger

| Item | Current state | Required handling |
| --- | --- | --- |
| Upstream/parent publication | Not requested; not a local blocker | Clean local commits and retained worktree are the handoff. Publish only after explicit closeout authorization and the exact gitlink publish gate. |
| Windows-native validation | Not run; outside this WSL execution route | Operator-owned Windows current-RID/package/UI/managed-WSL lifecycle proof remains separate; no Windows interop was attempted. |
| Provider credentials/accounts | Not applicable to this deterministic update | No credential-dependent proof, provider/account UX, or real-LLM quality claim was introduced. |
| Artifact or tooling failure | Closed; exact artifact and runtime proof passed | No source-only/fake-server bypass was used. Metadata parser diagnostics were corrected read-only proof harness issues. |

## Expansion Options

- Multi-RID artifact publication, signing/attestation, download/update infrastructure, official or arbitrary-sidecar compatibility, provider/account UX, and adoption of upstream app/TUI features require separate explicit promotion.
- Windows current-RID/package/UI or managed-WSL lifecycle evidence may be added later by a Windows-native operator; it does not expand this WSL implementation route.

## Planning Reconciliation And Handoff

- **Original outcome:** fully represented by exact target/source integration, current parent pin/docs inventory, selected-artifact proof, broad validation, and local upstream-plus-parent handoff.
- **Mechanism coverage:** M1–M5 cover source producer through merge/transform, persisted session/compaction behavior, Runtime consumers, artifact ownership, failure closure, same-mechanism siblings, and executable proof routes.
- **Important defaults:** real target merge from Q; one existing chronology/model-turn/boundary owner; integrate only target compaction serialization and truncation semantics not already subsumed; no parent API change unless focused evidence requires it; no compatibility/fallback/multi-RID expansion.
- **Proof limitations:** WSL-native exact source/artifact/runtime/cumulative proof is complete. Windows current-RID/package/UI/managed-WSL lifecycle remains operator-owned and not run; real-provider/account/OAuth quality proof is not applicable. Dependency-cache-cold is not claimed because the forced source-workspace-cold build retained existing Bun dependency caches.
- **Speculative machinery:** none admitted. App/TUI/localization/provider/account/release-distribution work remains outside scope.
- **Independent QA review:** after the canonical QA-complete receipt, two fresh read-only QA-REVIEW scouts independently reviewed the whole candidate. One covered M1–M4 source, tests, and docs; the other covered M5 artifact/proof, Git, and ledger state. They rechecked the source/tests/docs, exact parent and upstream identities and cleanliness, Git history/gitlink state, artifact hashes and metadata, and ledger consistency without rerunning canonical executable validation. Both reviews completed cleanly: no actionable P0/P1 finding, production defect, blocker, unresolved sibling, or unresolved proof edge remained.
- **Coordinator dispositions:** extra focused tests for truncation-removal failure, stale revert cleanup, and nested attachment remapping remain unpromoted proof-hardening expansion because current source, focused and broad tests, canonical validation, and the completed review satisfy current acceptance evidence without an exhaustive branch-specific-test requirement. Deleting the self-declared stale managed-WSL `--version` clause in `docs/architecture/current-state.md` remains unrelated pre-existing docs hygiene: the adjacent correction is authoritative, and the suggestion was explicitly non-blocking and outside the `1.18.15` scope.
- **Post-review reconciliation:** the only admitted correction is this plan-only replacement of the superseded no-review statement. It does not change source, tests, tools, other docs, the gitlink, upstream, artifacts, or any recorded product/artifact/test outcome, so the canonical executable-validation and artifact evidence remain fresh. Coordinator acceptance is not claimed in this pre-acceptance ledger correction.
- **Exact next coordinator action:** after this additive post-review docs-only commit, obtain one final current QA-REVIEW scout review of that exact final candidate, then decide coordinator acceptance. Retain the worktree and local branches until a separately authorized publication closeout.
