# OpenCode 1.18.31 selected custom-sidecar upgrade

**Status:** **QA in progress**, 2026-09-21. Exclusive custody transferred from the terminal prior worker; parent `a1a15c3dd9c7357a02830ec3c136d571d84a51ee` and upstream `868193d5ac8a91098fa68d2df647bfc5b7caa273` were clean and exact at entry. Source readiness is inherited, not acceptance. Package proof and ordinary test repairs are recorded below; selected-artifact and cumulative parent proof remain pending.

## Outcome and boundary

Upgrade the selected custom sidecar from `1.18.29-avalonia.dev` to **`1.18.31-avalonia.dev`**, incorporating exact official v1.18.31 while retaining required fork behavior. Complete the upstream-plus-parent unit locally: committed source, aligned gitlink/pins, rebuilt current-RID artifact, runtime proof, current docs, and local handoff commits.

Preserve custom-only, exact version/source/RID/name/hash/provenance authority and immutable launch. No official binaries, old-cache compatibility, source-launch/ambient-PATH fallback, dynamic negotiation, new runtime owner, retries, or numeric limits. No control/UI work, provider-account UX, live user-profile/DB migration exercise, release/publication, or multi-RID expansion. Imported upstream app/TUI/web changes do not create new Avalonia features or acceptance obligations.

Authority: `AGENTS.md`; `worktree-flow`; current state; the sidecar version-lock, exact-dev immutable-launch, upstream workspace/local-completion and runtime-artifact-intake decisions; test-selection playbook. This plan applies those policies without changing them. Historical upgrade/repair plans supply baseline evidence only.

## Workspace and exact identities

| Item | Baseline / source-stage evidence |
| --- | --- |
| Retained task workspace | `$HOME/source/repos/worktrees/OpenCodeAvalonia-sidecar-1-18-31-plan` |
| Parent branch / baseline | `ai/sidecar-1-18-31-plan` / `d675d5c2b33e25fe3466fee54ea55c49df44894e` |
| Prior selected fork / gitlink / both pins | `d0d46c3a1b091bd4ff322be3894e37aab901c4d4`; clean detached baseline before implementation |
| Prior official base | v1.18.29 `16747470f976aca3d362ad730bcd3fe82ecc2c9a`, retained in selected fork history |
| Exact official target | v1.18.31 **`014614d35b397775e5d397a490fc72368c894ec2`**, published 2026-09-14 |
| Target release-page parent, NOT target | `a97622c801f4ca571530ddc51076af659a9c32cd` |
| Target package manager | `bun@1.3.14`, unchanged; use existing WSL-native tooling, not a machine installation |
| Custom source candidate | `sidecar-11831` / `868193d5ac8a91098fa68d2df647bfc5b7caa273`; tree `80f33c5ec68e3ad1fdfc0b60cd0f7df9e2472a3a`; parent gitlink and both operational pins select this SHA with `1.18.31-avalonia.dev` |
| Artifact | Not produced in source phase; executable/RID/hash/stamp/authority/app-local provenance and behavior remain required QA proof |

The selected fork includes the September 7 child-Task compaction-result repair; starting from earlier upgrade tip `8b5013a9...` would lose it. The unrelated event-handler-diagnostics planning worktree is not part of this task.

Release content comparison is not the GitHub three-dot tag comparison: v1.18.29's release bump is a side commit. Official version-sync `5b1e31988ed74b821b3a7ca6647188446992aafc` has the identical v1.18.29 tree `6d8cc725d9c0945d7259b78e2f60cdec6c493a26`. Comparing that tree to v1.18.31 identifies 143 changed paths. This is a content aid, not an alternate merge target. The initially unknown three-way conflicts were resolved during implementation as recorded below.

## Decisions for Review

- **D1 — used: history-preserving merge.** Merged exact official target into the selected custom fork, with selected-fork first / official-target second parents. Both histories are retained; no rebase, squash, cherry-pick or partial reconstruction. Reverified parent `62c032130bf5bc4698c0edf44cd3459f101cee80` contains unchanged local `dev_local` `d675d5c2b33e25fe3466fee54ea55c49df44894e`; merge starts from selected fork `d0d46c3a1b091bd4ff322be3894e37aab901c4d4`.
- **D2 — used: one selected identity.** Use `1.18.31-avalonia.dev` with source candidate `868193d5ac8a91098fa68d2df647bfc5b7caa273` in the parent gitlink and both operational pins; SidecarEnsure help is aligned. Old version/source artifacts fail closed under existing checks; rebuilding, not compatibility code, is the transition. A later source correction requires repinning and fresh affected artifact proof.
- **D3 — used: adopt upstream changes under existing owners.** Take target manifests, resolved lock and patch registrations together; preserve custom scripts, event typing/abort scoping, chronology/provenance, compaction/Task, lifecycle and environment isolation. No current evidence shows an official replacement for a custom owner.
- **D4 — used: coordinated source then QA.** Implementation constructs the complete merged/pinned foundation and local candidates; QA owns behavioral tests, ordinary finishing, docs, exact-artifact and cumulative acceptance. Earliest dependency and compaction falsifiers precede broad QA. No new threshold or alternate product path is proposed.

## Required mechanism and change map

Paths in the following table are relative to `upstream/opencode/` unless otherwise stated.

| Mechanism / producer-to-consumer path | Upgrade disposition and proof |
| --- | --- |
| Official release + fork -> package graph -> selected-source build | Adopt target version-bearing manifests, `bun.lock`, provider dependencies and the new registered `patches/@ai-sdk%2Fopenai@3.0.88.patch`. Notable changes: OpenAI 3.0.84 -> 3.0.88, Azure 3.0.88 -> 3.0.93, Gateway 3.0.104 -> 3.0.191, GitLab 6.13.0 -> 6.15.0. Frozen install, patched-dependency tests and real artifact build must agree; do not regenerate a drifting lock merely to make installation pass. |
| Provider/config inputs -> model routing/options -> LLM/processor -> normalized Runtime events | Retain explicit OpenAI flex/priority tiers through the new patch; adopt Copilot adaptive `display: summarized`, Bedrock ARN/narrower DeepSeek-prefix fixes, GitLab effort mapping and GPT-6-before-Codex system-prompt selection. Preserve custom provider-runtime/default/context facts, typed Copilot initiator and existing GPT-5.6 limits. Run reached provider/Copilot/Codex/LLM/processor tests. Review prompt content/routing directly; no LLM quality or agent-behavior judging. |
| ACP stored settings -> session restoration -> event chunks | Adopt durable model/variant/agent restoration, explicit default effort and reasoning-part-ID boundaries. Retain custom ACP event typing and `sdk.global.event(undefined, { signal })` cancellation scoping. Reconcile `src/acp/event.ts` and `test/acp/event.test.ts`, plus incoming service/config-option changes; run ACP tests. ACP does not become a new Avalonia transport. |
| Remote configuration -> HTTP middleware/startup failure | Adopt structured 400 `RemoteAuthError` handling and failure exit status. Reprove the reached error/config/CLI tests without adding auth UX or weakening custom server auth/redaction. |
| Task admission -> child runner -> automatic compaction -> persisted summary -> same-run result -> foreground/background Task delivery | Preserve current `src/session/{compaction,prompt}.ts` and `src/tool/task.ts` semantics: exact persisted assistant/error returns; no rerun of exhausted failed prefix; later external work and successor/session isolation; all nonblank summary text parts retained verbatim with two-newline separators; `childTurnMessageId` remains the admitted user prompt. Official blobs for these files and their three test files are unchanged between releases, but provider dependencies change, so repeat causal and selected-artifact regressions. |
| Custom persisted messages/catalog/provenance -> HTTP/SSE/SDK -> Runtime -> control | Preserve transactional metadata-only compact regions, ordinary-message body authority, typed server-owned continuity and plugin sanitization, selected global-event semantics, staged context, custom routes/SDK shapes, one Runner/successor, atomic tool registration, Permission/Question cancellation/one-winner settlement and terminal Ready. Reprove package session/Task/lifecycle suites, strict HttpApi, contract generation when inputs change, and parent selected-artifact suites. |
| Parent source selection -> SidecarEnsure -> cache/app-local stamps/authority -> resolver/immutable launch/shared lease | Align `OpenCodeRuntimeSidecarResolver.cs` and `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`, including help text. SidecarEnsure reads **`HEAD:upstream/opencode`**, requires a clean matching checkout, uses an exact-gitlink disposable source copy and frozen install, then emits artifact/hash/stamp/detached authority. Commit the parent candidate before building. Preserve isolated OpenCode state and scrubbed child environments. |

Source overlap evidence: three non-documentation fork-delta/official-delta intersections are OpenCode's manifest, ACP event source and ACP event test. Other observed overlaps are localized `go.mdx` whitespace. Actual integration produced 48 conflicts (29 manifests, `bun.lock`, 18 Go docs); the ACP source/test merged cleanly and were inspected explicitly. A clean textual merge is not behavioral proof.

**Terminal subtraction:** no custom subsystem replacement is planned (`none`). After candidate-baseline integration, derive any actual obsolete task-scoped code/patch/registration set from the merge and remove it completely before replacement. Replace old current pin/version values; preserve intentional stale/negative fixtures and historical evidence. Do not revive deleted chronology, result-fallback, source-launch or compatibility mechanisms.

Actual subtraction: no custom owner or patch replacement (`none`). The official merge deletes `packages/app/e2e/regression/legacy-new-session.spec.ts` and retires legacy-layout assertions in the sibling timeline test; those are target integration outputs, not source-authored coverage changes. Superseded release versions and the old current parent pins/help are removed from operational source. The official OpenAI patch is new, with no obsolete prior OpenAI patch registration to retain.

## Implementation sequence — complete foundation, not acceptance

1. **Resume this workspace.** Re-read applicable parent/upstream guidance; verify path, branch, status, instructions, operation state, gitlink and upstream HEAD. Compare parent task tip with current local `dev_local`; integrate required advancement within the task branch using ancestry-preserving rules, never by editing the protected root. Reconcile any newly selected upstream frontier before proceeding.
2. **Acquire and integrate the exact target.** Create a short upstream branch such as `sidecar-11831` from the selected fork. Fetch official `v1.18.31` from `https://github.com/anomalyco/opencode.git` if missing; verify it resolves to `014614d...`, record target tree/package facts and ancestry. Preserve configured remotes. Perform the required `git merge --no-ff --no-commit <exact-target>`; resolve conflicts inside that merge, retaining exact ordered parents. No Internet mutation.
3. **Reconcile the whole reached source path.** Apply the mechanism table, target dependencies/patches/lock and version bumps; retain custom strict `test:httpapi --progress --trace` and CLI environment/process isolation. Inspect ACP silent overlaps, changed provider behavior and generated-input differences. Fix necessary central connections in the existing owners. Run permitted package type/API/generation diagnostics; dependency restoration uses the pinned frozen route, never machine-tool installation. Canonically regenerate changed public Protocol/HttpApi/legacy SDK outputs instead of hand-editing generated files.
4. **Commit upstream, then connect the parent.** Review full source/merge/staged scope, required hooks and ordered ancestry, then commit the clean upstream candidate locally. Update parent gitlink and operational version/source pins; create a coherent local parent candidate for `HEAD:upstream/opencode`. Resolve integration-produced tests/docs as needed, but do not turn source readiness into QA convergence.
5. **Hand off as `READY_FOR_QA` once the foundation exists.** Supply exact upstream/parent commits and trees, actual conflict dispositions, subtraction, diagnostics, source-vs-artifact state and required QA Starting Issues: dependency/ACP reconciliation; retained compaction/Task/lifecycle behavior; current identity fixtures/docs; exact artifact and cumulative proof. Major missing capability or a genuine prerequisite blocks readiness; ordinary details and unrun behavioral checks belong to QA.

## QA sequence and executable proof

Run the earliest representative checks promptly after transfer. Resolve local failures at their actual owner and exact-rerun before broader proof; do not add compensating fallbacks, change watchdogs or weaken assertions. A genuinely missing substantial subsystem or necessary material architectural departure requires a human checkpoint, not silent expansion.

### 1. Dependency and behavioral falsifiers

At upstream root, restore only the target-pinned graph:

```bash
bun install --frozen-lockfile --ignore-scripts
```

From `upstream/opencode/packages/opencode`:

```bash
bun test test/patched-dependencies.test.ts
bun test test/session/prompt.test.ts --test-name-pattern "same run returns its exact automatic compaction summary instead of the tool-only predecessor"
bun test test/session test/effect/runner.test.ts test/tool/task.test.ts test/permission-task.test.ts
```

The causal case must return the exact persisted summary with two provider requests and no auto-continuation. The reached aggregate retains failure/abort identity, no-repeat, later-work, concurrent/successor isolation, foreground/background and multipart-result checks. No real provider credentials or LLM judge is needed.

Then run incoming ACP/provider/remote-error tests and reached existing Copilot/Codex/LLM/processor/config/CLI tests. Run `bun typecheck`, full package `bun run test`, and `bun run test:httpapi` from `packages/opencode`; run Core package typecheck/tests for its changed provider/dependency graph. Preserve expected upstream skips/todos explicitly; no new skips or blanket test deletion.

For changed public inputs, use `bun run script/generate.ts` at upstream root (it already invokes the legacy SDK build) and `bun run generate` from `packages/client` when Protocol/Server HttpApi changed. Review generated deltas, rerun for no drift and run Client `bun run check:generated` plus affected SDK/client typechecks/tests. If public inputs are unchanged, record generation as `not applicable`, not a new mandatory regeneration project. Package-local tests are the route; upstream root `bun test` is prohibited.

### 2. Parent finishing and committed-source artifact falsifier

- Reconcile current identity literals in `SidecarEnsureIdentityTests`, `SidecarEnsureNativeBunWorkspaceTests`, `SidecarEnsureManagedWslPackageTests` and `ZellijSampleHostTests`; retain intentionally stale, malformed and changed-byte fixtures. Dynamic source-pin consumers in resolver, launch, security, shared leasing and Windows/managed-WSL fixtures must remain aligned.
- Run a provisioning-disabled solution build and focused SidecarEnsure/identity checks. If QA changes upstream tracked content, commit it, repin the parent and commit that aligned candidate **before** further artifact production.
- Force the documented exact-selected-source build from the task root:

```bash
repo_root="$(git rev-parse --show-toplevel)"
dotnet run --project "$repo_root/tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj" -c Debug -- --target-dir "$repo_root/artifacts/sidecar-ensure-cumulative/app" --configuration Debug --repo-root "$repo_root" --force
```

Verify the selected checkout/lock remain unchanged and the executable, stamp, detached authority and build inputs agree on final custom SHA, `1.18.31-avalonia.dev`, current portable RID and hash. Record source-workspace-cold proof; do not call it dependency-cache-cold when existing download caches remain. Confirm the later DebugHost app-local copy matches the proven executable.

### 3. Selected-artifact, risk and cumulative proof

From task root, run:

```bash
bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~CustomSidecarArtifactDeliversAutomaticChildCompactionSummaryToParentTask"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1
dotnet build OpenCodeAvalonia.sln -m:1
bash scripts/run-fast-tests.sh
bash scripts/run-slow-tests-with-sidecar.sh
```

The first check uses the real selected immutable launch plus a deterministic local provider: exact parent Task output, child summary, user-prompt provenance and request counts must pass. The sidecar risk group covers the retained route/event, provider/default, reasoning, Tool/Task, permission/Stop, shared topology, auth, identity and fail-closed seams. All-slow supplies cumulative reached lifecycle/build/reconnect/control coverage; it does not turn WSL execution into Windows proof. Record actual selections/skips and every failed/timed-out check with its disposition; never inherit earlier candidate test counts.

### 4. Current docs and local handoff

Update current identity and proof claims in `README.md`, `plans/README.md`, `docs/architecture/{current-state,upstream-opencode-investigation}.md`, current sidecar identity decisions, `docs/reference/{control-contract,compatibility-versioning,release-readiness,alpha-status-and-known-limitations}.md`, and the canonical version wording in `docs/playbooks/docs-maintenance.md`. Preserve historical 1.18.29 upgrade/repair evidence, routing it as the prior baseline. This remains QA-owned finishing; source-stage truth is recorded here without preclaiming current-artifact acceptance in those documents.

Finish this ledger; inspect complete task/staged diffs, conflicts, source/generated drift, stale-current-identity matches, secrets/private evidence, ancestry and clean state. Commit only task-owned source/tests/docs and this plan. Retain clean local upstream and parent branches/worktree; local-only gitlinks do not block local completion. Local `dev_local` closeout, root alignment, cleanup and operator Internet publication need separate authority.

## Acceptance and artifact evidence record

Acceptance requires all of the following; planning satisfies none of the executable items:

- Final fork contains the current selected history and exact official v1.18.31 through the recorded ordered merge; target dependencies/patches and required custom owners coexist.
- Parent gitlink, Runtime pin, SidecarEnsure pin/help, current fixtures/docs and emitted version agree; no stale current identity or obsolete parallel implementation remains.
- Frozen-input/package/contract tests and exact-artifact/parent/risk/cumulative proof are recorded against the final candidate. Repaired failures are exact-rerun and proof is refreshed after affected changes.
- Source-versus-artifact record contains: official base, final upstream commit/tree, aligned parent candidate/gitlink, current RID, artifact/app-local/cache path class, version, executable hash, stamp/authority/build provenance, live proof command/results, and unchanged fail-closed unsupported-artifact behavior.
- Local upstream and parent handoff commits exist; docs and ledgers distinguish passed local proof from unrun Windows/provider-quality/release checks.

## Flat Done Ledger

- [x] Read authority; allocate and verify exclusive planning worktree.
- [x] Save bootstrap draft before substantive discovery.
- [x] Trace source/pins, frozen build, artifact/authority, runtime consumers and proof routes.
- [x] Establish exact official target, release-tree delta and retained custom behavior.
- [x] Reconcile decisions, subtraction, foundation/QA sequence, acceptance and exclusions.
- [x] Finish planning scope/identity/diff/conflict hygiene and save the handoff draft; its local commit identity is supplied by Git history and the final response.
- [x] Authorized implementation: merged custom source plus aligned parent foundation and local source-handoff candidate.
- [x] Coordinator IMPLEMENTATION-REVIEW: verify major source coverage and hand the exact candidate to QA with required Starting Issues.
- [ ] QA: upstream/parent finishing, exact-source artifact, behavioral/risk/cumulative proof, docs and local commits.

## Manual Blocker And Bypass Ledger

| Item | State | Effect / next action |
| --- | --- | --- |
| Current source blockers | none | Complete foundation is present; ordinary finishing and executable uncertainties are required QA Starting Issues below. |
| Target local object / real merge | passed | Exact tag fetched without remote reconfiguration; commit `014614d35b397775e5d397a490fc72368c894ec2`, tree `f67881b24a17316ef9507a51bcdc2eb06992dae6`. Committed two-parent merge `868193d5ac8a91098fa68d2df647bfc5b7caa273`; ordered parents and containment verified. |
| Native Bun / frozen dependency restore | passed | Initial bare `bun --version` failed because the noninteractive PATH omitted Bun. Existing `$HOME/.bun/bin/bun` is pinned `1.3.14`; frozen install with `--ignore-scripts` succeeded (4,721 packages), with no lock/source drift or machine installation. |
| Package type/API diagnostics | passed | Package-local OpenCode and Core `bun typecheck` succeeded using existing native Bun. No executable behavioral tests were run. |
| Unfiltered upstream whitespace diagnostic | failed | Exactly two single-space blank-context lines, 208 and 247, in the byte-identical official OpenAI patch. Preserve patch bytes and frozen graph together; non-patch upstream whitespace check passed. No hooks or product checks bypassed. |
| Product tests, parent compilation and runtime artifact | not run | Source phase only; execute the QA sequence against the exact candidate. Artifact build/provenance/live behavior are not implied by frozen restore or typechecks. |
| Windows current-RID/managed-WSL/UI | not run | Operator-owned in a separate Windows-native context, excluded from WSL local acceptance; no interop or interactive launch. |
| Real-provider credentials/quality | not applicable | Deterministic local provider proof suffices for this upgrade; no live profile access or LLM judging. |
| Publication / local closeout / cleanup | not requested | Retain the workspace and local commits; no integration/publication authority follows from this plan. |
| Bypasses or new fallback behavior | none | Existing fail-closed boundaries remain; source-only/fake-server-only evidence is not artifact proof. |

## Evidence, reconciliation and next action

- Primary inspected the current pin/build/resolver/smoke source and current policy/proof routes. Historical evidence: `plans/2026-09-06-opencode-1-18-29-update-plan.md` and `plans/2026-09-07-compaction-task-result-fix-plan.md`; neither proves the proposed target.
- Read-only upstream consultation `review-bc9111c3b73d` supplied official identity, tree/overlap and mechanism evidence, not plan review. Its merge and earliest-regression proposals are adopted as D1/D4; tree-equivalent comparison is an evidence method, not an alternate integration route.
- Official references: [v1.18.31 release](https://github.com/anomalyco/opencode/releases/tag/v1.18.31), [actual release-tree delta](https://github.com/anomalyco/opencode/compare/5b1e31988ed74b821b3a7ca6647188446992aafc...014614d35b397775e5d397a490fc72368c894ec2), and [target root manifest](https://github.com/anomalyco/opencode/blob/014614d35b397775e5d397a490fc72368c894ec2/package.json).
- Owner reconciliation covers the requested version, selected repair baseline, upstream/provider/ACP/custom lifecycle mechanisms, source/artifact/pin consumers, failure boundaries, proof and local completion. No material default or human choice remains unresolved.
- Historical planning source/identity inspection and plan whitespace/conflict/current-versus-target checks: **passed**. Planning commit `62c032130bf5bc4698c0edf44cd3459f101cee80` changed only this Markdown plan; product builds/tests/artifact execution were **not run** during planning. Subsequent source changes and diagnostics are recorded separately below.
- Historical independent plan review: **not run - ordinary planning mode**. This is not workflow-policy modification or max-confidence planning; the current coordinator source review is recorded below.
- **Blockers:** none for source readiness. **Human Decisions:** none.
- **Next primary action:** switch to `@qa` in this retained workspace for required finishing and executable proof; implementation does not start QA automatically.

### Source-stage receipt — 2026-09-21

- Authorization/custody: explicit user `implement`, whole first-pass source assignment, prior writers terminal; clean parent/upstream status, paths and branches reverified before writes. Protected root and local `dev_local` were not changed. No publication, cleanup, app launch, provider calls, secrets/profile access or Windows interop.
- Candidate history: parent starts at `62c032130bf5bc4698c0edf44cd3459f101cee80` (tree `6122e2f701ae9729871510ae13d8c8140df74e0f`). Upstream starts at `d0d46c3a1b091bd4ff322be3894e37aab901c4d4` (tree `ccdbb45b66eb3acd0737064936cc7169c41664ca`). Merge `868193d5ac8a91098fa68d2df647bfc5b7caa273` has exactly ordered parents `d0d46c3a1b091bd4ff322be3894e37aab901c4d4`, `014614d35b397775e5d397a490fc72368c894ec2` and tree `80f33c5ec68e3ad1fdfc0b60cd0f7df9e2472a3a`. Parent source candidate is the commit containing this receipt on `ai/sidecar-1-18-31-plan`; its exact commit/tree are recoverable from Git and supplied in the handoff. Local-only upstream reachability is retained by `sidecar-11831`, the initialized worktree and parent gitlink.
- Integration coverage: all 143 changed paths were classified against the exact target. 140 are byte-identical target outputs (including deletion); the only exceptions are OpenCode's manifest and ACP event source/test, retaining the reviewed fork script/type/abort-call differences. The root manifest, lock and new OpenAI patch exactly match the target. All 48 conflicts were resolved within the active merge. Imported provider/ACP/remote-error/TUI changes remain under existing owners; no architecture, compatibility or threshold expansion.
- Custom preservation: source comparison to the first parent confirms unchanged compaction/prompt/Task source and their three regression files; catalog, message chronology/provenance, plugin sanitization, staged context, Runner/lifecycle, tools, Permission/Question, custom route groups/handlers/auth, Copilot initiator/Codex limits, process isolation, Protocol/Client/SDK outputs remain retained. ACP reasoning-part boundaries coexist with custom event extraction and `sdk.global.event(undefined, { signal })`.
- Generation: **not applicable**. No public Protocol/Schema/Server HttpApi declaration, legacy public input or generated output changed relative to the selected fork. The reached HTTP change is error-middleware handling of the already-existing `RemoteAuthError`, not a schema change; ACP consumes existing SDK session fields. No hand-edited generated output or speculative regeneration.
- Diagnostics: frozen install and OpenCode/Core package typechecks **passed**; target-input equality, retained-owner comparisons, manifest JSON parsing, unresolved-conflict scan, narrow added-line secret-pattern scan and non-patch whitespace checks **passed**. Full upstream whitespace check **failed** only on the two official patch context lines recorded above. Parent build, package/parent tests, selected artifact, risk/cumulative/runtime proof **not run**. An initial Git-diff display decoder failed on a truncated multibyte hunk heading; replacement-decoding of display output succeeded without source mutation.
- Operational provenance: all upstream test/doc changes (including incoming ACP tests, retired app legacy test and Go documentation resolutions) came from the target merge, not proactive source-phase test/doc authoring. No hooks were configured or changed; no lifecycle scripts ran during dependency restore. Semantic QA reconciliation is still required. Parent edits are only gitlink, two operational pins/help and this plan.
- Retained outputs: no known unrelated tracked/untracked work. Upstream ignored root/workspace `node_modules/` directories are from the authorized frozen restore; no sidecar/build artifacts were produced and no cleanup was attempted.
- Worker conclusion: **SOURCE READY**, not coordinator `READY_FOR_QA` or QA acceptance. Decision candidates used within this assignment are the primary-admitted D1–D4; no additional proposed/blocked decision. Source blockers and Human Decisions: **none**.

### Required QA Starting Issues

| Required finishing/proof | Expected behavior and useful first proof |
| --- | --- |
| Dependency/provider/ACP reconciliation | Frozen target graph and OpenAI flex/priority patch work at runtime; ACP durable settings, reasoning boundaries and abort remain correct. Start with `bun test test/patched-dependencies.test.ts`, then ACP and reached provider/remote-error tests from OpenCode's package directory. Review GPT-6-before-Codex prompt routing directly, never through an LLM judge. |
| Latest compaction/Task and lifecycle preservation | Exact persisted same-run summary/error/abort identity, multipart text and admitted `childTurnMessageId` survive changed providers; no rerun of exhausted prefix or cross-run/session leakage. Start with the named automatic-compaction causal test in QA sequence 1, then session/Runner/Task/Permission/Question/HttpApi suites. |
| Current identity fixtures and user-facing docs | Required: reconcile old dev-version and plain package-version literals across `SidecarEnsureIdentityTests`, `SidecarEnsureNativeBunWorkspaceTests`, `SidecarEnsureManagedWslPackageTests`, and `ZellijSampleHostTests`, preserving deliberate stale/malformed/changed-byte cases; refresh the current docs listed in QA sequence 4. Begin with focused SidecarEnsure/identity tests and the provisioning-disabled build. These known finishing items are not claimed passed or optional. |
| Exact-source artifact and cumulative proof | Parent HEAD gitlink, clean upstream HEAD, both source/version pins, emitted current-RID executable, stamps/hash/authority and immutable launch must agree. First force SidecarEnsure against the committed parent candidate, then the real selected-artifact child-compaction regression, RuntimeSidecar risk group and canonical cumulative commands. No prior artifact or test count proves this candidate. |

### Coordinator IMPLEMENTATION-REVIEW — 2026-09-21

- Reviewed the terminal whole-foundation receipt from source owner `review-cebb32b7ff06`, parent `2ce2d4acd85ed43852ecee7eb7e191a7cbedca52` / tree `d2b97eda0d68a2f244ba85dfe7b6d77fb7e052c7`, and upstream merge `868193d5ac8a91098fa68d2df647bfc5b7caa273` / tree `80f33c5ec68e3ad1fdfc0b60cd0f7df9e2472a3a`. This receipt-only follow-up preserves that executable candidate.
- Direct primary Git checks **passed**: exact ordered merge parents and both ancestor containments; committed parent gitlink and both pins/help; clean parent/upstream worktrees and no unresolved index; complete changed-path summary and parent source delta. Target manifest/lock/OpenAI patch, Core manifest and reached ACP/provider/system/Copilot/error source comparisons match the official target where inspected. The reviewed ACP deviations retain only the existing custom event types and abort-scoped SDK signature, and the OpenCode manifest deviation retains custom HttpApi flags.
- Direct baseline comparisons **passed** for the compaction/prompt/Task source and their regression files, Protocol/Schema/Server/Client/SDK source: these retained mechanisms were not dropped or replaced. No substantial capability, central source connection or fundamentally wrong approach was found. Ordinary fixture/docs finishing and unrun executable proof remain the required QA Starting Issues, not another source review cycle.
- Parent whitespace check **passed**; full upstream whitespace check **failed** on the same two context-space lines in the byte-identical official OpenAI patch, while the non-patch check **passed**. D3 retains the exact target patch and frozen inputs together rather than altering dependency patch bytes for formatting. This is a recorded diagnostic limitation, not suppressed failure or artifact proof.
- D1–D4 remain the primary-adopted used decisions; no new architecture/threshold/alternate path or Human Decision. Worker-reported frozen restore and OpenCode/Core typechecks **passed** and were not rerun by the coordinator. Parent compilation, tests and sidecar artifact/runtime validation **not run**. Required QA must preserve imported merge history and semantic test/doc provenance, finish the named issues, and record actual proof against the final identity.
- **READY_FOR_QA.** Next owner action is the manual switch to `@qa`, not another implementation pass. Upstream history is retained locally by the task branch and parent gitlink; no publication, protected-root update, closeout or cleanup was requested or performed. Both repositories are retained for QA; ignored restored dependency output is not a runnable-sidecar artifact.

## Expansion Options

### QA progress — 2026-09-21

- Earliest falsifiers **passed**: patched dependencies 19/19; exact same-run compaction 1/1 (8 assertions); session/Runner/Task/permission aggregate 536 passed, 7 skipped, 1 todo, 0 failed across 23 files. ACP/provider/plugin/config/CLI/remote-error/Permission/Question/background/MCP/LSP/system selection **passed**, 1,848 passed, 8 skipped, 0 failed across 104 files.
- OpenCode/Core package-local typechecks **passed**. Initial OpenCode full tests **passed**, 3,671 passed/22 skipped/1 todo; Core **passed**, 1,107/1,107. No test was skipped or retagged by QA.
- Initial strict HttpApi coverage/auth/effect each **passed**, 216/216, but trace inspection exposed a pre-existing harness isolation defect: XDG isolation did not stop home `.opencode` discovery. No private values were inspected or reproduced; database/config writes were already isolated. QA binds test home and managed-config discovery to the existing exercise root and asserts the `/path` home response. Repeated strict HttpApi and typecheck **passed**, 216/216 per mode, no missing/skipped routes; later traces no longer probe the live home config.
- Added deterministic installed-SDK request checks for OpenAI flex/priority on chat and responses (four cases, fake fetch only). Initial new assertions **failed** because V3 warnings arrive in `stream-start`, not the result object; corrected to consume that event. Initial typecheck **failed** on Bun fetch `preconnect` and stream iterable typing; corrected using the existing typed-fetch convention and a typed WritableStream. Exact four-case rerun **passed**; final OpenCode typecheck and full tests **passed**, 3,675 passed/22 skipped/1 todo/0 failed, 50 snapshots, 10,385 assertions across 256 files (340.02s).
- Parent current-version fixtures updated in all four named files, including plain package versions; malformed/stale mutations and changed-byte distinction retained. Provisioning-disabled solution build **passed**, 0 warnings/errors (32.76s); focused SidecarEnsure **passed**, 350 passed/1 Windows-only skip/0 failed.
- QA decision candidate **used**: repair the existing HttpApi harness's home/managed-config isolation rather than accepting home-profile discovery during required proof. No product architecture, threshold, alternate path or public input changed; generation remains **not applicable**. Remaining terminal subtraction: **none**.
- Next: additive upstream test commit, aligned parent candidate, forced current-RID artifact and canonical parent risk/cumulative proof; final docs/ledger/local handoff remain unfinished. Primary acceptance pending.

Windows-native/managed-WSL/UI proof, real-provider smoke, release packaging/publication and multi-RID support require separate explicit scope and their own authorized evidence. The current assumption is a local WSL/current-RID custom-sidecar update, not a release-readiness claim.
