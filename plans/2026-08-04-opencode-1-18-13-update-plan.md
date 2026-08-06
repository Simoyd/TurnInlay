# 2026-08-04 OpenCode 1.18.13 Sidecar Upgrade Plan

Last updated: 2026-08-04

## Control State

- **Active artifact:** this file. `plans/2026-08-02-opencode-1-18-11-update-max-confidence-plan.md` remains historical implementation and proof evidence for the starting candidate; it does not control the v1.18.13 target.
- **Later selected-source note:** this ledger remains the completed official-v1.18.13 upgrade record. Current selected-source and executable-proof authority advanced through atomic/SDK source `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f` and permission-lifecycle source `b3b75ad85bd72f47922da996184b27e46a02e531` to rejection-terminalization QA source `5d723a91685af30b276268a955576a9a37f39f99`; use the current Plan v3 permission-lifecycle ledger for current artifact claims.
- **Phase:** **Plan v1 remains frozen; implementation and QA completion are complete with the final local handoff commit containing this ledger**.
- **Assigned workspace:** `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan`, parent branch `ai/sidecar-1-18-9-plan`; committed-parent artifact candidate `ecc8c0d6f5adf7d02d5721a56df64a8286d668ad` records the exact final gitlink and pins, and the final additive local handoff commit records this completed ledger.
- **Starting selected source:** clean local upstream branch `avalonia/opencode-1-18-11` at `a31db02889e408af06c87469ebe2b09f97399989`, selected as `1.18.11-avalonia.dev` by the parent gitlink and both operational pins.
- **Exact target:** lightweight official tag `v1.18.13` at `a105350812f05f914c768e468559dbd6bd508d8e`; its parent is `dc67b7a3bed6334a9639fe1362bb90c56288bc7c`, which still reports `1.18.12`, while the tag commit package reports `1.18.13`.
- **Selected strategy:** create `avalonia/opencode-1-18-13` from current custom tip `a31db02889e408af06c87469ebe2b09f97399989`, merge exact official target `a105350812f05f914c768e468559dbd6bd508d8e`, preserve both ancestry lines and their reached behavior, regenerate derived output, then align the parent to one final custom SHA and fresh selected artifact.
- **Locked:** observable supported behavior, exact target/source/version/RID/hash/provenance and immutable-launch contracts, semantic owners, current-RID first-RC scope, and proof predicates.
- **Revisable:** final custom SHA, generated diff, merge-conflict mechanics, commit decomposition, exact helper placement, artifact hashes/sizes, and test repair details.
- **Review state:** comprehensive discovery complete; initial plan review's ignored-tooling correction and PUB-01 finding admitted; specialist Reduction Check selected the current-lineage exact-target merge; reviewed semantic candidate hash `c5382db254e9a1b33a02a6329a67857110f83dbb48c090d2b4ef390ed1f26c6b` received targeted `comprehensive-complete` disposition with no remaining finding, blocker, or human decision. Post-review edits only record that receipt and freeze state.
- **Final upstream source:** clean local merge commit `bbda729516d99ddce9fa294f571a985601c5a7d1` on `avalonia/opencode-1-18-13`, with first parent custom tip `a31db02889e408af06c87469ebe2b09f97399989` and second parent exact official target `a105350812f05f914c768e468559dbd6bd508d8e`.
- **Parent integration authority:** fetched `origin/dev` remains `29bec18accc96f3e983f6bb239c86f17f3fec2a5` and is already an ancestor of parent baseline `c18deaa66f3c82ccf79be6c31bb726c04ba6f65f`; no new parent merge is required before the committed-parent gate.
- **Local completion state:** upstream and parent implementation are complete and validated. Upstream publication, parent push, `origin/dev` update, protected-root sync, and worktree cleanup were not requested or attempted; retain this worktree because the selected gitlink remains local-only.
- **QA evidence commit:** `47406294a3014a6a292610de675724b1ff8713ca` records the completed validation and whole-unit gap ledger. The final additive handoff tip adds only the immutable ignored-artifact manifest below.

## QA Execution State

- Exact target fetch and real merge: complete. Configured upstream remotes were unchanged, every conflict was the predicted package/lock identity overlap, and the custom `test:httpapi` route plus target Azure/GitHub behavior were retained.
- Earliest focused proof: passed (target Azure completion/responses split 4/4, Runner settlement 1/1, pending-user cohort 1/1, HTTP repeated follow-up cohort 1/1).
- Source repairs: dependency-ordered HttpApi context-test cleanup now uses the same scoped `InstanceStore` owner; four reached core Runner tests now wait on the fake provider's published request-start signal instead of scheduler timing.
- Source proof: frozen install, package typecheck, reached OpenCode suites 859 passed/3 skipped, reached core suites 212/212, strict HttpApi coverage/auth/effect 214/214 each, client/legacy SDK/core migration drift, and exact `1.18.13-avalonia.dev` linux-x64/baseline source build passed.
- Committed-parent gate: complete at `ecc8c0d6f5adf7d02d5721a56df64a8286d668ad`. Gitlink, both exact SHA pins, controlled identity fixtures, samples, current docs, decisions, and routing agree on `bbda729516d99ddce9fa294f571a985601c5a7d1` / `1.18.13-avalonia.dev`. Provisioning-disabled solution build passed with zero warnings/errors; focused SidecarEnsure proof passed 350 with one Windows-only skip; the required deterministic Runtime mechanism matrix passed 737 with four intentional skipped event variants and zero failures.
- Forced artifact gate: complete as **source-workspace-cold**; dependency caches were retained and dependency-cache isolation is not claimed. The `linux-x64` cache and app-local executables are mode `755`, size `180734080`, SHA-256 `53030C80C92831ABE1AD2FFBDACE266D845382B0704982940DFDBFD25EA6BE4F`, and byte-identical. Detached app-output authority is mode `600`, size `231`, file SHA-256 `133FD0ED7F2064B0068A0697F0DB6E698D9FF6A6EB7EFA3456DE1B14FBB1691C`; its authorized executable hash matches the app-local bytes. Cache/app stamps share identity hash `A4232BD2014310085B96386E9B4A2A4E01C5D56BF4A61E4DE6C820908442D141` and exact version/source/RID/name/build provenance. The selected source checkout remained clean.
- Live and reached-risk gates: complete. `Risk=RuntimeSidecar` passed 69/69; `Risk=RuntimeLifecycle` passed 12/12; `Risk=RuntimeReconnect` passed 1/1; and `Risk=BuildIntegration` passed 1/1. All had zero failures/skips and used the sidecar-aware helper's verified app-local `linux-x64` artifact.
- Cumulative gate: complete. Final solution build passed with zero warnings/errors; canonical fast passed 2514 with eight expected platform/variant skips and zero failures; final helper-driven all-slow passed 54/54 with zero failures/skips. No validation failure occurred during the final QA continuation.
- Operator/deferred state: Windows current-RID/package/UI, managed-WSL live behavior, `Risk=RuntimeWslLifecycle`, real-provider response quality, and provider/account setup were not run and are not claimed. Publication was not requested and no push, remote-dev update, root sync, interactive app/TUI, or cleanup was attempted.

### Ignored Artifact Snapshot Manifest

This committed table is the immutable snapshot anchor for candidate-relevant non-tree proof artifacts. Every row is intentionally ignored/generated local QA evidence, not a release payload or a file to stage. Provenance for all executable/stamp/authority rows is committed parent candidate `ecc8c0d6f5adf7d02d5721a56df64a8286d668ad`, source/gitlink `bbda729516d99ddce9fa294f571a985601c5a7d1`, `1.18.13-avalonia.dev`, portable RID `linux-x64`, source-workspace-cold forced SidecarEnsure with retained dependency caches, frozen Bun 1.3.14 install, and the exact build command recorded in the stamp. Snapshot location is this section in the final committed parent tree.

| Path | Kind/mode | Size | SHA-256 | Intended status |
| --- | --- | ---: | --- | --- |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | regular executable, `755` | `180734080` | `53030C80C92831ABE1AD2FFBDACE266D845382B0704982940DFDBFD25EA6BE4F` | ignored selected-source cache proof; retain in assigned worktree |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | regular file, `600` | `2440` | `A613924DDB09F69A8A3C5244B92749BDFF02C6C1C8725CE65D0C81ADCD246C5D` | ignored cache provenance proof; retain in assigned worktree |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | regular executable, `755` | `180734080` | `53030C80C92831ABE1AD2FFBDACE266D845382B0704982940DFDBFD25EA6BE4F` | ignored forced app-local proof; retain in assigned worktree |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular file, `600` | `2546` | `694F502740F0C7093277EB2D0BE3A2E7E5FEEF5CE7609F0F4DA778FF0582FB8B` | ignored forced app-local provenance proof; retain in assigned worktree |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | regular file, `600` | `231` | `133FD0ED7F2064B0068A0697F0DB6E698D9FF6A6EB7EFA3456DE1B14FBB1691C` | ignored detached launch-authority proof; retain in assigned worktree |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | regular executable, `755` | `180734080` | `53030C80C92831ABE1AD2FFBDACE266D845382B0704982940DFDBFD25EA6BE4F` | ignored live-test app-local executable; retain in assigned worktree |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular file, `600` | `2559` | `BB4C090A3881312AAA08C7161B318623FC43FB7B7BD81A3C9B472E7AC6DBCA70` | ignored live-test app-local provenance proof; retain in assigned worktree |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | regular file, `600` | `231` | `133FD0ED7F2064B0068A0697F0DB6E698D9FF6A6EB7EFA3456DE1B14FBB1691C` | ignored live-test detached launch authority; retain in assigned worktree |

The three executable paths are byte-identical. Both detached authorities authorize that exact executable digest. Cache, forced app-local, and live app-local stamps share the same selected identity and build provenance; their file bytes differ only because the stamped cache/application placement facts differ.

### Final QA Validation Evidence

| Proof | Final result |
| --- | --- |
| Target provider transform, Runner settlement, complete accepted-user cohort, HTTP repeated-follow-up cohort | Passed 4/4, 1/1, 1/1, and 1/1 respectively |
| Frozen install; client/legacy SDK generation; core migration drift; package typecheck; exact source build | Passed with WSL-native Bun 1.3.14 and `OPENCODE_VERSION=1.18.13-avalonia.dev` |
| Reached upstream OpenCode and core suites | Passed 859 with 3 skips; passed 212/212 |
| Strict `test:httpapi` coverage/auth/effect | Each passed 214/214 with no failure, skip, missing, or extra coverage |
| Provisioning-disabled solution build | Passed, zero warnings/errors |
| Focused SidecarEnsure | Passed 350, skipped 1 Windows-only, failed 0 |
| Required parent Runtime mechanism matrix | Passed 737, skipped 4 intentional event variants, failed 0, total 741 |
| Forced exact-selected-source SidecarEnsure | Passed; source-workspace-cold `linux-x64` artifact facts recorded above |
| `Risk=RuntimeSidecar` | Passed 69/69, failed 0, skipped 0 |
| `Risk=RuntimeLifecycle` | Passed 12/12, failed 0, skipped 0 |
| `Risk=RuntimeReconnect` | Passed 1/1, failed 0, skipped 0 |
| `Risk=BuildIntegration` | Passed 1/1, failed 0, skipped 0 |
| Final `dotnet build OpenCodeAvalonia.sln -m:1` | Passed, zero warnings/errors |
| Final `bash scripts/run-fast-tests.sh` | Passed 2514, skipped 8, failed 0 |
| Final `bash scripts/run-slow-tests-with-sidecar.sh` | Passed 54/54, failed 0, skipped 0 |
| Windows current-RID/package/UI, managed-WSL live, `Risk=RuntimeWslLifecycle` | Not run; operator-owned Windows-native evidence |
| Interactive provider/TUI/LLM quality | Not run and not applicable to deterministic local acceptance |

### Whole-Unit Gap Check

| Obligation | Final closure |
| --- | --- |
| B1 exact official target | Closed: exact tag commit `a105350812f05f914c768e468559dbd6bd508d8e`, not its v1.18.12-reporting parent or an asset/label approximation, is the second parent and ancestor of the final upstream source. |
| B2 exact custom-only identity | Closed: version/source/gitlink/pins/RID/name/hash/provenance and immutable-launch authority agree; official/ambient/source fallback, arbitrary suffixes, dynamic negotiation, and multi-RID claims remain absent. |
| B3 supported behavior | Closed: upstream source suites, strict HttpApi modes, parent deterministic matrix, live artifact group, reached risks, fast, and all-slow cover the reached HTTP/SSE/session/follow-up/compaction/Task/provider/security/environment/lifecycle/Runtime/control outcomes. |
| B4 target Azure and GitHub behavior | Closed: final tree and 4/4 provider proof retain the Azure GPT-5.5+ completions/responses split; final GitHub context contains PR number and URL alongside the custom lifecycle seam. |
| B5 custom lineage and semantics | Closed: `13de2bce1`, `0714d97d2`, `10d6cfbbe`, `980eaf0a9`, `a31db0288`, all four historical outgoing gitlinks, and exact target `a1053508` are ancestors of `bbda7295`; focused and reached suites prove final semantics. |
| B6 one final identity | Closed: parent gitlink, Runtime pin, SidecarEnsure pin, fixtures, samples, current docs, stamps, detached authority, and selected artifact identify `bbda7295` / `1.18.13-avalonia.dev`. Historical and negative fixtures remain explicitly non-current. |
| B7 distinct evidence layers | Closed: exact target, source/generation, committed-parent deterministic, forced artifact, live selected-artifact, cumulative WSL, and operator-only Windows evidence are recorded distinctly. |
| B8 clean local handoff | Closed locally: clean upstream merge and committed parent candidate exist; the additive final parent handoff commit contains this ledger. Publication remains separately deferred and was not attempted. |
| M1 lineage/generation | Closed: real two-parent merge, complete ancestry, canonical generation/drift proof, exact source build, and aligned parent identity passed; final upstream stayed unchanged and clean during artifact/cumulative QA. |
| M2 authenticated HTTP/SSE/reducer | Closed: strict HttpApi coverage/auth/effect, parent security/lease/session matrix, live auth/create/stream/event/cancel, and reconnect proof passed with no fallback or second reducer. |
| M3 predecessor/cohort/successor | Closed: Runner settlement, exact terminal assistant-parent, complete accepted-user cohort, source HTTP repeated follow-up, and live repeated active follow-up proof passed; no second queue/order owner was added. |
| M4 staged context/compaction/Task | Closed: live staged-context, exact Task provenance/resume/pagination, both compaction source-cut event topologies, parent Task/session proof, and control projection passed. |
| M5 private root/auth/environment/process | Closed: deterministic security/environment/process/lease proof plus selected immutable app-local launch passed; unsafe roots, stale/mismatched artifacts, non-loopback/unauthorized paths, and teardown failures remain fail closed. |
| M6 provider execution/catalog | Closed: final Azure transform source/tests passed and live selected artifact explicitly proved compact `/provider/runtime` availability/default model facts. Provider auth/settings UX remains excluded. |
| M7 commit-to-live handoff | Closed: committed exact gitlink/pins produced the forced artifact, detached authority and app-local bytes agree, live Runtime and cumulative proof passed, docs/ledger are reconciled, and local commits are clean. |
| QA starting issue: truncated Runtime matrix | Closed: authoritative terminal summary is 737 passed, 4 skipped, 0 failed, total 741. |
| Reached source repairs | Closed: dependency-ordered scoped `InstanceStore` HttpApi cleanup and fake-provider published request-start synchronization passed exact source reruns and all later broad proof. |

No assigned requirement, same-mechanism sibling, failed/rerun test, source/generator input, artifact fact, documentation obligation, commit requirement, or current operating boundary remains unresolved. No Reduction Check was triggered during final QA; the supplied current-lineage strategy and prior subtraction/dependency-ordering test-repair disposition remained valid.

## Decisions for Review

- **none.** The current-lineage exact-target merge is the narrowest policy-compliant default and does not require a product or policy choice.

## Blockers

- Planning blockers: **none**.
- No-safe-route blockers: **none**.
- Human decisions: **none**.

## Goal

Upgrade OpenCodeAvalonia's selected custom sidecar from exact local source `a31db02889e408af06c87469ebe2b09f97399989` / `1.18.11-avalonia.dev` to one exact custom-dev sidecar based on official OpenCode `v1.18.13`, preserving current Runtime/control contracts and the reached target-native fixes, proving the fresh current-RID artifact end to end, and completing clean local upstream-plus-parent handoff commits before any optional publication.

## Closed Baseline Requirements

| ID | Requirement | Authority/evidence |
| --- | --- | --- |
| B1 | Use exact official tag commit `a105350812f05f914c768e468559dbd6bd508d8e`, not its `1.18.12` parent, a release asset, or a label approximation. | User request; official tag, commit, and package evidence. |
| B2 | Keep the built-in path custom-only, stamped `1.18.13-avalonia.dev`, 1:1 source/version/RID/name/hash/provenance locked, immutable at launch, fail closed, and first-RC current-RID-only. | Current sidecar decisions and Runtime/SidecarEnsure contracts. |
| B3 | Preserve every current supported HTTP/SSE, session, prompt/follow-up, compaction, Task provenance, provider catalog, security, state-isolation, environment, lifecycle, Runtime, and control outcome. | Current source, callers, tests, and v1.18.11 proof. |
| B4 | Preserve target-native Azure GPT-5.5+ completion handling and GitHub PR number/URL context alongside the custom lifecycle seam; do not let merge resolution silently replace either target behavior. | Official v1.18.13 delta. |
| B5 | Retain all five custom commits by ancestry and final semantics because v1.18.13 supplies no target-native equivalent for them; merge the exact target and adapt only where target ownership requires it. | Complete official delta, custom-lineage comparison, and outgoing-gitlink policy. |
| B6 | Align final gitlink, Runtime and SidecarEnsure pins, stamps, receipts, caches, managed-WSL manifests, controlled fixtures, samples, current docs, and plan routing to one final custom SHA and identity. | Version-lock, artifact-intake, and local-completion decisions. |
| B7 | Keep exact target identity, source tests/generation, parent deterministic proof, forced artifact production, live selected-artifact proof, cumulative WSL validation, and operator-only platform checks as distinct evidence layers. | `AGENTS.md`; test-selection and artifact-intake policy. |
| B8 | Finish clean local upstream and parent commits without waiting for publication; publication and `origin/dev` closeout remain a later explicit operation. | Upstream workspace/publication decisions. |

## Scope And Exclusions

### In scope

- Exact target verification and a new target-based upstream branch in the assigned submodule checkout.
- Preservation by ancestry of `13de2bce1`, `0714d97d2`, `10d6cfbbe`, `980eaf0a9`, and `a31db0288` while merging exact target `a1053508` into a new branch from the current custom tip.
- Preservation checks for the target provider transform and GitHub handler changes.
- Required generated schema/client/SDK/database outputs, upstream source tests, and source build.
- Parent gitlink/pin/test/fixture/sample/doc reconciliation.
- Forced current-RID SidecarEnsure build, detached authority, app-local staging, live Runtime proof, canonical fast, reached risk groups, and all-slow validation.
- Clean local upstream and parent handoff commits with publication honestly deferred.

### Out of scope

- Official or ambient sidecars, release-version-only artifacts, unknown custom suffixes, dynamic version negotiation, compatibility shims, source-launch fallback, retry/polling correctness paths, replay fallback, or a second state owner.
- Multi-RID publication, public release assets, signing/attestation, download/update infrastructure, installers, or NuGet sidecar bundling.
- Target-only Desktop/app/TUI/session-ui localization, RTL, Markdown worker, diff viewer, provider-settings/account UX, console/stats, MCP/LSP/PTY product expansion, or host-shell features.
- Real-provider response-quality evaluation, LLM-as-judge tests, and provider credentials.
- Windows interop from WSL. Windows current-RID launch/package/UI and `Risk=RuntimeWslLifecycle` remain separate operator-owned evidence when claimed.
- Push, remote integration, protected-root sync, or cleanup without a later explicit closeout request.

## Investigation Findings

### Exact target and delta

- Official tags resolve as `v1.18.11` → `012c2f57f976489d88bd4598a056b4bdcdd428ee`, `v1.18.12` → `0dd6950d1b06958fbcdcadf0ad56258257ab7fdb`, and `v1.18.13` → `a105350812f05f914c768e468559dbd6bd508d8e`.
- The configured `Simoyd/opencode` fork contains the target commit but not the `v1.18.13` tag. Implementation must fetch the exact tag from `https://github.com/anomalyco/opencode.git` by explicit URL/ref without changing the configured fork fetch/push destination, then verify it resolves to `a1053508` before branching or merging.
- The complete `v1.18.11...v1.18.13` comparison is topologically diverged: 43 commits ahead, one release-tag commit behind, merge base `f67e80c2756ac0d9d05a31da59483b0a7a6cd0c3`, and 342 changed files. The one-behind commit has the same tree as the target line's v1.18.11 sync commit and does not represent missing behavior.
- Runtime-relevant target changes are bounded to:
  - `packages/opencode/src/provider/transform.ts` and its test: Azure completions for GPT-5.5+ omit unsupported `reasoningEffort`; responses API retains it.
  - `packages/opencode/src/cli/cmd/github.handler.ts`: GitHub context gains PR number and URL.
  - release/package/lock inputs: package versions advance to `1.18.13`; lock changes are still trusted build inputs even though `packages/opencode` dependencies do not change.
- The official delta does **not** change server route assembly, Basic auth, workspace routing, `/event`, `/global/event`, prompt persistence, Runner, active follow-up ordering, staged context, compaction, Task provenance, loopback/security/environment/state-root behavior, `/provider/runtime`, custom generated schemas/SDK, or custom database migration owners. No custom seam has target-native equivalence.
- Local `.opencode/package.json` and `.opencode/package-lock.json` files that mention `1.18.11` are ignored tooling state, absent from the official v1.18.13 tree, and not selected-sidecar identity owners. They are neither source-update targets nor stale-current-identity findings.

### Custom preservation matrix

| Commit | Final responsibility | Target overlap | Required disposition |
| --- | --- | --- | --- |
| `13de2bce1` | Foundational event/route/auth/lifecycle/staged-context/compaction/Task/environment/provider/generated-output port | `packages/opencode/package.json`; `packages/opencode/src/cli/cmd/github.handler.ts` | Preserve by ancestry and adapt the target merge. Keep target package version and GitHub PR number/URL while retaining `test:httpapi` and `SessionLifecycle` additions; regenerate derived output. |
| `0714d97d2` | Basic-auth route/listen/UI coverage | none | Preserve by ancestry and retain focused proof unless target test APIs require mechanical adaptation. |
| `10d6cfbbe` | Runner predecessor settlement before successor bookkeeping | none | Preserve by ancestry and retain focused ordering proof. |
| `980eaf0a9` | Exact terminal assistant-parent ownership plus initial successor ordering | none | Preserve by ancestry and retain the parent-ownership predicate. |
| `a31db0288` | Complete physically ordered accepted-user cohort after predecessor assistant | none | Use as the new branch base; retain deterministic and HTTP two-follow-up proof. |

### Publication-lineage invariant

- The current parent outgoing history records four distinct upstream gitlinks: `0714d97d2a6c8b5a5006d2d904930894a3dff61b`, `10d6cfbbea8957b454c956b10a2600daabc9cc9c`, `980eaf0a9d269ffa8e2f1e9997a03a7e2d5a0c64`, and `a31db02889e408af06c87469ebe2b09f97399989`.
- They form one linear chain ending at `a31db0288`. Current closeout policy requires every outgoing gitlink to be an ancestor of the final selected upstream commit.
- These four are the closed current-baseline set, not a substitute for final enumeration. After any required parent `origin/dev` integration, implementation must recompute every distinct outgoing gitlink and apply the same ancestor requirement to the final set.
- A clean target-first replay would create an unrelated final lineage and fail later closeout unless the broad parent history were replaced and the old local upstream branch separately preserved. That route is rejected as unnecessary.
- The selected merge predicts one final commit `F` for which both `a31db0288` and exact target `a1053508` are ancestors; all four outgoing gitlinks are then ancestors of `F` and can become recoverable through publication of only the final task-scoped branch during a later authorized closeout.

## Semantic Mechanism Map

### M1 — Exact source lineage and derived contracts

**Flow:** exact tag/package identity → new branch at current custom tip → exact target merge → target/custom preservation diff → canonical generation/migration checks → clean final upstream commit with both ancestry lines → parent gitlink and pins.

**Outcome/failure:** one auditable final lineage owns all custom and target behavior while satisfying outgoing-gitlink ancestry. Unexpected semantic conflicts, target-version regression, lost target provider/GitHub behavior, hand-edited generated files, generated drift, or a missing required ancestor fail the gate rather than being hidden by a compatibility layer or ancestry-only stitch.

### M2 — Authenticated HTTP/SSE and Runtime projection

**Flow:** custom typed HttpApi groups/handlers plus Basic auth/workspace routing → `/global/health`, session routes, `/global/event`, and `/provider/runtime` → shared sidecar lease/global-event hub → strict Runtime parsers and sole reducer → normalized capabilities/transcript/session state → `OpenCodeControl` and sample consumers.

**Lifecycle/failure siblings:** filtered `/event`, complete selected `/global/event`, first-event contract, route auth, workspace proxying, malformed/unsupported events, reconnect generation, disposal, and shared-lease teardown remain fail closed without unauthenticated retry, plain-event fallback, polling, replay, or a second reducer.

### M3 — Prompt admission, Runner, and active follow-up ownership

**Flow:** Runtime optimistic submission → exact `POST /prompt_async` admission → `SessionLifecycle`/Runner → persisted users and predecessor settlement → one successor provider request → SSE/message convergence → queued adornment and terminal transcript.

**Locked order:** settle the predecessor completion first; accept terminal completion only when the physical terminal assistant is the exact child of the physical terminal user; then move every accepted user physically after that assistant's exact parent as one stable cohort after the predecessor assistant.

**Failure siblings:** command/summarize admissions, cancellation, interruption, removal/close, staged context adjacency, compaction history, plugin transform input, and Task child runners retain their current owners. No second queue, global FIFO, retry, or polling path is permitted.

### M4 — Compaction, staged context, and Task provenance

**Flow:** staged-context routes → atomic claim/prepare/consume beside the owning user; persisted messages → transactional compact-region metadata → catalog/event → Runtime current seam/selected body → control disclosure; parent Task part plus preallocated child turn → atomic child origin/prompt publication → `/children` and event consumers → stable task row/activity.

**Failure siblings:** migration/import, revert/unrevert, predecessor summary, selected-body convergence, fresh/resumed tasks, foreground/background work, cancellation/removal, and pagination must retain all-or-none ownership without a second transcript body store or compensation-after-publication path.

### M5 — Security, private state, environment, and process lifecycle

**Flow:** Runtime private state root and generated credentials → launch fingerprint/lease → loopback authenticated process → sidecar config/data/cache/state/locks → scrubbed tool/shell/plugin/MCP/LSP/PTY child environments → immutable process containment and disposal.

**Failure siblings:** unsafe roots, inherited legacy OpenCode controls, source/version/hash mismatch, non-loopback endpoint, unauthorized requests, startup failure, dead endpoint, and disposal remain fail closed. Normal provider/user variables remain available where current policy permits.

### M6 — Provider execution and catalog

**Flow:** custom `/provider/runtime` → strict Runtime compact provider/model parser → capability/default model/variant state → control picker; selected prompts then reach target-native `ProviderTransform.options`, including the v1.18.13 Azure GPT completion rule.

**Boundary:** preserve target execution behavior and explicitly prove selected-artifact provider/model facts. Provider auth/settings UX and target-only provider features remain excluded.

### M7 — Trusted build, immutable artifact, packaging, and handoff

**Flow:** committed final gitlink plus matching Runtime/SidecarEnsure pins → lock-authoritative disposable source workspace → forced current-RID executable → stamp and detached authority → app-local/managed-WSL package staging → Runtime byte revalidation and one-shot launch ticket → live route/event proof → current docs/ledger → clean local commits.

**Failure:** old v1.18.11 cache/authority, stale source, mutable candidate substitution, mismatched provenance, missing executable permission, or unsupported platform fails closed. Source tests and fake-server tests never substitute for selected-artifact proof.

## Strategy And Proof Gates

1. **Identity gate:** fetch exact `refs/tags/v1.18.13` from the official repository by explicit URL without changing configured fork remotes; verify tag SHA, parent, package `1.18.13`, tree topology, clean worktree, current custom tip, and new branch base.
2. **Earliest strategy falsifier:** merge exact target `a1053508` into a new branch from `a31db0288`. Any unexpected semantic conflict invalidates the predicted bounded merge and requires mechanism analysis before continuing; do not predeclare an exact conflict count before the target object is local.
3. **Target-preservation gate:** before broad testing, prove final source still contains package version `1.18.13`, the Azure completion/responses split and tests, and GitHub PR number/URL alongside `SessionLifecycle`. Run the three-user cohort, two-follow-up HTTP, Runner settlement, and provider-transform tests.
4. **Source-contract gate:** complete frozen install, typecheck, focused same-mechanism suites, all three HTTP API exercise modes, generated client/SDK checks, core migration check, and exact-version source build; commit the clean upstream result.
5. **Committed-parent gate:** after required parent integration, enumerate the complete outgoing gitlink set; prove exact target `a1053508`, current custom tip `a31db0288`, the four current-baseline outgoing gitlinks, and every additional reached outgoing gitlink are ancestors of final upstream commit `F`; then update the parent gitlink and both pins to `F`, reconcile controlled fixtures, and create a local parent candidate. Committed-gitlink and selected-identity tests must pass before SidecarEnsure artifact production.
6. **Artifact falsifier:** force a source-workspace-cold current-RID SidecarEnsure build from that committed parent; verify executable/stamp/detached-authority/app-local byte agreement and record final hashes, modes, sizes, source SHA, RID, name, and build provenance.
7. **Live behavior gate:** through production Runtime and the selected artifact, prove auth, create/stream/event/cancel, repeated active follow-ups, staged context, exact Task provenance/resume/pagination, compaction source cuts in both event topologies, and explicit `/provider/runtime` available/default model facts.
8. **Cumulative gate:** pass the solution build, canonical fast suite, every reached slow risk group, final all-slow suite, identity/stale-wording/docs hygiene, and clean upstream/parent state before local handoff commits are declared complete.

If the exact target merge encounters a semantic conflict and the proposed response retains the same owner/order/handoff while adding machinery, repeat the lightweight Reduction Check: compare a direct target-native patch, subtraction of optional machinery, and reimplementation of only the affected mechanism from the locked baseline. Do not add a fallback, second owner, or ancestry-only stitch merely to preserve an old patch shape.

The planning Reduction Check selected the current-lineage merge: patching the current lineage preserves existing commits and one-branch publication; subtracting the merge cannot deliver v1.18.13; clean target replay requires broad parent-history replacement and separate old-lineage preservation. The merge makes a distinct testable prediction—both `a31db0288` and `a1053508` are ancestors of final `F` while the final tree preserves the intended target and custom behavior.

## Implementation Sequence

1. Re-read authority; verify the assigned parent/upstream paths, branches, clean state, recorded gitlink, pins, and current `origin/dev` ancestry. Refresh refs in write mode. If parent integration authority advanced, classify both ancestry directions and integrate it before final artifact proof; inspect any sidecar/pin/test/doc conflict by mechanism rather than guessing.
2. In the assigned submodule only, fetch exact official `refs/tags/v1.18.13` from `https://github.com/anomalyco/opencode.git` without changing configured fork remotes, verify it resolves to `a105350812f05f914c768e468559dbd6bd508d8e`, create `avalonia/opencode-1-18-13` at current custom tip `a31db02889e408af06c87469ebe2b09f97399989`, and merge the exact target without an ancestry-only or `ours` stitch.
3. Resolve reached overlap surfaces by preserving target package/provider/GitHub behavior and current custom lifecycle/HTTP behavior. Stop the merge path for any genuinely unclear product-direction conflict; do not assume an exact conflict inventory until the merge is executed.
4. Regenerate canonical outputs through upstream-owned generators; run the source-contract gate; repair target API drift directly without adding compatibility layers; create the clean local upstream commit(s).
5. Recompute the complete outgoing parent gitlink set after any parent integration, then prove both source tips, the four current-baseline gitlinks, and every additional reached outgoing gitlink are ancestors of final upstream commit `F`. Update `OpenCodeRuntimeSidecarResolver` and SidecarEnsure to `1.18.13-avalonia.dev` plus `F`, update the parent gitlink, and reconcile controlled tests/fixtures. Ignore local ignored `.opencode` tooling files in selected-identity scans, and retain historical/negative fixtures unless their current test contract intentionally changes.
6. Update current identity/proof routing in `README.md`, `plans/README.md`, `docs/architecture/current-state.md`, `docs/reference/{control-contract,compatibility-versioning,release-readiness}.md`, `docs/playbooks/docs-maintenance.md`, and current status/supersession wording in the sidecar decisions. Keep the v1.18.11 plan unchanged as historical evidence.
7. Create the committed parent candidate, run parent deterministic proof, force the fresh exact artifact, and stop broad expansion if the artifact gate falsifies source/provenance/launch ownership.
8. Run live artifact and cumulative proof, repair only reached defects, reconcile this ledger with exact commits/artifact identities/results, and create clean final local upstream and parent handoff commits.
9. Retain the assigned worktree while the gitlink remains local-only. Report publication as not requested; do not push, update `origin/dev`, sync the protected root, or clean up without later authorization.

## Validation Matrix

| Layer | Required proof | Acceptance meaning |
| --- | --- | --- |
| Target identity | Tag/ref, parent, package version, ancestry/tree, exact branch base | Correct official source selected; no behavior claim. |
| Merge/preservation | Exact target merge; ancestry proof for both tips and all outgoing gitlinks; final diff for target version, Azure transform, GitHub context, and all five custom semantics | Selected strategy survived target ownership and is later-closeout capable. |
| Upstream deterministic | Frozen install; package typecheck; provider transform; Runner/prompt/HTTP; lifecycle/Task/compaction/staged-context/auth/workspace tests; HTTP exercise coverage/auth/effect; generated client/SDK/migration checks; source build | Source contracts compile and behave; still not artifact proof. |
| Parent deterministic | SidecarEnsure identity/native/Windows-workspace/managed-WSL package tests; resolver/provenance/security/environment/shared-lease/provider/prompt/lifecycle/task/session-runner tests; provisioning-disabled solution build | Controlled parent consumers and fail-closed identity agree. |
| Forced artifact | Repo-supported forced SidecarEnsure command from committed parent candidate | Fresh current-RID artifact and detached authority derive from exact source. |
| Live artifact | `Risk=RuntimeSidecar` focused smokes, including explicit provider catalog/default assertion and both event topologies | Supported runnable sidecar exposes retained semantics. |
| Reached risks | `RuntimeSidecar`, `RuntimeLifecycle`, `RuntimeReconnect`, and `BuildIntegration` groups or exact matching tests | Lifecycle, reconnect, and build-integration siblings remain coherent. |
| Cumulative | `bash scripts/run-fast-tests.sh` and final `bash scripts/run-slow-tests-with-sidecar.sh` | Final WSL candidate passes canonical fast and all-slow routes. |
| Docs/handoff | Diff/conflict/secret/stale-identity scans; gitlink/pin/receipt reconciliation; clean statuses; local commits | Durable local handoff is internally consistent. |
| Operator-only | Windows current-RID/package/UI and `Risk=RuntimeWslLifecycle` when separately claimed | Report `not run` from WSL; never infer a pass. |

## Acceptance Criteria

- B1–B8 are satisfied with no unclassified reached mechanism or same-mechanism sibling.
- Exact target `a105350812f05f914c768e468559dbd6bd508d8e`, current custom tip `a31db02889e408af06c87469ebe2b09f97399989`, the four current-baseline outgoing gitlinks, and every additional final outgoing gitlink are ancestors of final custom commit `F`; its tree preserves target Azure/GitHub behavior and all five current custom semantic responsibilities.
- Parent gitlink, Runtime/SidecarEnsure pins, selected identity `1.18.13-avalonia.dev`, artifacts, receipts, manifests, controlled tests, samples, current docs, and active plan routing agree on one final source SHA.
- Selected identity scans exclude ignored local `.opencode` tooling state and distinguish historical plans and negative fixtures from stale current identity owners.
- Generated outputs are canonical and drift-free; source tests and build pass without hand-edited generated files.
- A forced fresh current-RID artifact has recorded provenance and passes production Runtime auth, prompt/event/cancel, repeated follow-up, staged-context, Task, compaction, and provider-catalog proof.
- Required parent deterministic, canonical fast, reached-risk, and all-slow validation is `passed`, or an exact affected claim is honestly `blocked` with the remaining route named.
- Current docs describe only proven v1.18.13 truth and preserve operator-only/first-RC boundaries.
- Clean local upstream and parent handoff commits exist. Deferred publication is reported separately and is not treated as unfinished local implementation.

## Flat Done Ledger

- [x] Read current parent repository authority, current state, plan routing, sidecar decisions, and test-selection policy.
- [x] Reuse and verify the existing assigned clean task worktree rather than allocate a second workspace.
- [x] Verify the current parent candidate, upstream branch, gitlink, pins, and v1.18.11 proof baseline.
- [x] Resolve exact v1.18.13 tag, parent, package version, prior tags, compare topology, and complete 342-file delta without changing repository refs.
- [x] Classify all 43 official commits and close target-only expansion.
- [x] Map the official delta against all five current custom commits and the parent producer-to-consumer/proof paths.
- [x] Initially select and draft the clean-target replay strategy and explicit target-preservation checks.
- [x] Define earliest source, committed-parent, forced-artifact, live-artifact, cumulative, docs, and handoff gates.
- [x] Run independent implementation-readiness review `session-id-0006`; admit its ignored-local-tooling correction and publication-lineage question.
- [x] Complete specialist publication-lineage review `session-id-0005`; admit PUB-01 and run the lightweight Reduction Check.
- [x] Replace target-first replay with the current-lineage exact-target merge and add explicit outgoing-gitlink ancestry proof.
- [x] Complete targeted implementation-readiness re-review `session-id-0004`; disposition `comprehensive-complete` with no material finding.
- [x] Freeze Plan v1 and hand off to implementation.
- [x] Accept exclusive sequential QA transfer and preserve the inherited dirty parent/source candidate before merge.
- [x] Fetch and verify exact official `v1.18.13` without changing configured upstream remotes.
- [x] Merge exact target into the current custom lineage and resolve all reached target/custom overlaps by mechanism.
- [x] Run the earliest ancestry, target/provider, Runner, cohort, and repeated-follow-up falsifiers.
- [x] Run frozen install, package typecheck, canonical client/SDK generation, core migration drift, reached source suites, all three strict HttpApi modes, and exact-version source build.
- [x] Repair and exactly reprove the reached HttpApi lifecycle cleanup and core Runner readiness test failures.
- [x] Commit clean final upstream source as `bbda729516d99ddce9fa294f571a985601c5a7d1` and prove exact-target/custom ancestry.
- [x] Fetch/classify parent `origin/dev`; confirm it is already contained and no integration merge is needed.
- [x] Align parent gitlink, Runtime/SidecarEnsure pins, controlled tests/fixtures/samples, current docs, decisions, and plan routing to v1.18.13.
- [x] Create the local committed-parent candidate required before SidecarEnsure artifact production (`ecc8c0d6f5adf7d02d5721a56df64a8286d668ad`).
- [x] Run parent deterministic identity, provenance, security, environment, lease, provider, prompt, lifecycle, Task, and session-runner proof.
- [x] Force and record a source-workspace-cold current-RID artifact from the committed parent.
- [x] Run selected-artifact RuntimeSidecar, RuntimeLifecycle, RuntimeReconnect, BuildIntegration, solution build, canonical fast, and final all-slow proof.
- [x] Complete final docs/artifact facts, hygiene, B1-B8/M1-M7 gap check, plan reconciliation, and clean local parent handoff commit.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed for | Current state | Bypass/decision | Status |
| --- | --- | --- | --- | --- | --- |
| Exact v1.18.13 source | External source identity | Upstream branch base | Exact official tag commit `a105350812f05f914c768e468559dbd6bd508d8e` fetched by explicit URL/ref and reverified; configured remotes unchanged | No release-asset or label substitute used | Resolved |
| Exact target merge | Implementation evidence | Preserve current semantics and later-closeout ancestry on target | Real merge `bbda7295` has exact target as second parent and custom tip as first parent; all five custom commits are ancestors | No ancestry-only stitch or fallback used | Resolved |
| Bun/packages/generation | Local tool/dependency | Frozen install, generation, source build | Existing WSL-native Bun 1.3.14 resolved from the documented user install; all required source routes passed | No Windows interop or tooling bypass used | Resolved |
| Final source SHA and artifact | Derived implementation evidence | Parent pins and Runtime support | Final source is `bbda729516d99ddce9fa294f571a985601c5a7d1`; parent candidate `ecc8c0d6f5adf7d02d5721a56df64a8286d668ad` records it; forced `linux-x64` executable SHA-256 is `53030C80C92831ABE1AD2FFBDACE266D845382B0704982940DFDBFD25EA6BE4F`; authority/app-local agreement and live proof passed | No old hash reuse or source/artifact substitution | Resolved |
| Windows current-RID and managed-WSL lifecycle | Operator/platform | Corresponding Windows claims only | Not run from WSL; `Risk=RuntimeWslLifecycle`, Windows package/current-RID/UI, and managed-WSL live proof remain unclaimed | Report `not run`; no Windows claim in local WSL acceptance | Deferred claim boundary |
| Real provider credentials | External resource | Only a separately promoted observation | Not needed | Deterministic fake-provider and selected-artifact route proof; no response-quality claim | Not applicable |
| Upstream publication and parent closeout | External mutation | Remote integration/recoverability | Not requested and not attempted | Local commits/proof complete; retain worktree for later guarded closeout | Deferred, not a blocker |
| Public release/signing/multi-RID | Release scope | Public distribution claim | Out of scope | Make no release claim | Not applicable |

## Review Register

| Phase | Coverage | Receipt | Result/transition |
| --- | --- | --- | --- |
| Comprehensive discovery | Exact target, complete official delta, custom replay/equivalence, producer-consumer/lifecycle/failure map, proof routes, parent pins/docs/tests, blockers/exclusions | `session-id-0007` | Comprehensive-complete; no material finding, blocker, or required human decision; clean-target replay admitted. |
| Initial implementation-readiness review | B1–B8, M1–M7, target facts, proof sufficiency, ignored tooling state, outgoing history | `session-id-0006` | Target/product/proof coverage confirmed; found false `.opencode` target ownership and raised the unresolved outgoing-lineage gate. |
| Publication-lineage specialist | Four outgoing gitlinks, strategies A–D, closeout/cleanup invariants, Reduction Check, exact plan corrections | `session-id-0005` | Specialist-complete; admitted PUB-01 and selected current-lineage exact-target merge with no blocker or human decision. |
| Corrected Plan v1 re-review | PUB-01 repair, ignored tooling, official-tag route, final outgoing-set enumeration, merge/commit/artifact gates, and lineage-affected B1–B8/M1–M7 readiness | `session-id-0004`; candidate `c5382db254e9a1b33a02a6329a67857110f83dbb48c090d2b4ef390ed1f26c6b` | Targeted-verified and `comprehensive-complete`; no material finding, blocker, decision, or expansion signal. Plan v1 frozen for implementation. |

## Expansion Options

- Official/multiple OpenCode versions, dynamic negotiation, multi-RID publication, signing, and package download/update require separate explicit promotion.
- Target-only Desktop/TUI/provider UX/MCP/LSP/PTY features require a concrete supported-path need or separate user request.
- Windows release-readiness evidence may follow the local candidate through an operator-owned Windows-native route; it does not expand WSL execution authority.

## Implementation Handoff

- Parent worktree: `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan`.
- Parent branch: `ai/sidecar-1-18-9-plan`; committed-parent artifact candidate `ecc8c0d6f5adf7d02d5721a56df64a8286d668ad`, followed by the additive final local ledger/handoff commit.
- Final upstream branch/source: `avalonia/opencode-1-18-13` at clean merge `bbda729516d99ddce9fa294f571a985601c5a7d1`, with custom parent `a31db02889e408af06c87469ebe2b09f97399989` and exact official parent `a105350812f05f914c768e468559dbd6bd508d8e`.
- Final identity: `1.18.13-avalonia.dev`; forced `linux-x64` executable SHA-256 `53030C80C92831ABE1AD2FFBDACE266D845382B0704982940DFDBFD25EA6BE4F` with exact source/gitlink/pins `bbda729516d99ddce9fa294f571a985601c5a7d1`.
- QA state: B1-B8 and M1-M7 are closed with no unresolved reached sibling or proof lead. The final tree contains no new compatibility, fallback, retry/polling/replay, second-owner, provider-UX, multi-RID, or interactive route.
- Next state: retain the clean assigned worktree and local branches. A later explicitly authorized closeout may publish the exact upstream branch before the parent push, update `origin/dev`, perform guarded root sync, and clean up; none of those operations occurred in this QA packet.
