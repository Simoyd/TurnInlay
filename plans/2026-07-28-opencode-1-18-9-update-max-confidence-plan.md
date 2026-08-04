# 2026-07-28 OpenCode 1.18.9 Sidecar Upgrade Plan

> **Supersession note:** This is planning-saturated historical evidence only. It did not complete or validate a v1.18.9 implementation. The active upgrade and QA ledger is `plans/2026-08-02-opencode-1-18-11-update-max-confidence-plan.md`.

## Status

- Phase: **Plan v1 — planning-saturated**.
- Planning confidence: high for implementation planning; target identity, required semantic mechanisms, owners, locked contracts, controlled consumers, earliest falsifier, and proof routes are mapped and comprehensively reviewed.
- Planning saturation: reached. The comprehensive Plan v1 review was `comprehensive-complete` with no material findings under A1–A7; no semantic revision or targeted verification barrier was required.
- Planning sufficiency decision: exact patch/file inventories, field matrices, and final retain/adapt/delete choices are safe reversible implementation work gated by focused source tests and the early exact-artifact falsifier; expanding those inventories during planning would overplan the realization.
- Next action: **implementation**, beginning with Plan v1 step 1 in the retained worktree after a fresh preflight and exact tag/branch verification.

## Decisions for Review

1. **Target identity:** interpret the requested “version 18.9” as OpenCode tag `v1.18.9`, whose lightweight tag resolves to `4da7bb44c84e013fa53e9c5d02ac753d1435c81a` and whose `packages/opencode/package.json` reports `1.18.9`. Do not use GitHub release `target_commitish` `f28d72d15e00f51f7e30f9cbf08b810f292bb3ee`, which is the parent release-line commit and still reports `1.18.8`.
2. **Integration shape:** create a clean task-scoped `avalonia/opencode-1-18-9` lineage from the exact official tag, then port/adapt only current supported custom mechanisms. Do not merge the target into the 57-commit selected fork stack or mechanically replay every historical commit; the official delta is 1,375 commits and includes major package/runtime restructuring.
3. **Selected identity:** retain exact-dev-only semantics and provisionally use `1.18.9-avalonia.dev`; the final expected fork commit, artifact hash, detached-authority identity, and package provenance are implementation outputs, not planning constants.
4. **Compatibility:** preserve current supported observable contracts and controlled callers, but add no arbitrary-version compatibility, release-version acceptance, aliases, migration layer, dynamic route negotiation, or official/ambient fallback.
5. **Security default:** retain loopback-only built-in launch, generated Basic authentication on every reached HTTP/SSE/PTY surface, no `auth_token` query credential, no PTY Basic-auth bypass, exact environment isolation/scrubbing, and immutable one-shot launch authority unless a current locked decision is explicitly superseded.
6. **Early falsifier:** after the minimum target-based custom server/runtime seam is source-tested and locally committed, align a minimal parent gitlink/pin candidate and force-build the exact current-RID sidecar. Gate broad parser/lifecycle/package/docs expansion on the selected artifact passing authenticated startup/health plus representative session create, prompt stream, event, and cancel behavior through `OpenCodeAvalonia.Runtime`.

## Blockers

- Planning blockers: **none**.
- Implementation evidence not yet available: final custom fork commit, exact artifact bytes/hash/receipt, target-built route inventory, and runtime behavior. These are proof obligations, not planning blockers.
- Windows-native managed-WSL lifecycle, Windows current-RID packaging/launch, and interactive UI proof cannot be run by a WSL agent. They remain operator checkpoints for claims that require those platforms; they do not authorize WSL-to-Windows interop.

Human decisions: none.

## Goal

Upgrade the repository-selected custom OpenCode sidecar from exact stamped `1.16.2-avalonia.dev` at selected source/gitlink `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` to an exact stamped custom sidecar based on official OpenCode `v1.18.9`, while preserving every current supported OpenCodeAvalonia runtime/control contract, minimizing the fork seam, proving the exact current-RID artifact end to end, and completing a local upstream-plus-parent handoff before any optional publication.

## Closed Baseline Acceptance

| ID | Requirement | Direct authority |
| --- | --- | --- |
| A1 | Select and record the exact official `v1.18.9` source identity rather than a release-label approximation. | User request; repo version-lock and artifact-intake decisions. |
| A2 | Keep built-in support custom-only, exact-dev/source/RID/name/hash/provenance locked, immutable at launch, and current-RID-only for first RC. | `AGENTS.md`; current sidecar decisions. |
| A3 | Preserve or deliberately update every current supported route/event/session/security/environment behavior reached by audited Runtime callers and tests; fail closed rather than silently dropping a required seam. | Current source, callers, tests, `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`. |
| A4 | Reduce the fork where target upstream now supplies equivalent behavior, but retain/adapt custom behavior unless source plus exact selected-artifact proof establishes equivalence. | User-requested upgrade; product boundary and upstream-intake policy. |
| A5 | Align the parent gitlink, Runtime selected identity, SidecarEnsure source/version pins, cache/stamp/receipt/package identities, controlled tests, and current docs to one final custom commit. | Version-lock, immutable-launch, and local-completion decisions. |
| A6 | Prove source, deterministic parent behavior, exact current-RID build/provenance, and live Runtime behavior distinctly; source/fake proof cannot substitute for selected-artifact proof. | Artifact-intake decision; `AGENTS.md`; test-selection playbook. |
| A7 | Finish clean local upstream and parent commits in the retained task worktree; treat publication as deferred unless separately authorized, and report all manual/platform proof honestly. | `AGENTS.md`; upstream local-completion/publication decision. |

## Scope

- Target/ref verification and current custom-seam disposition against official `v1.18.9`.
- Required source work in the assigned worktree's `upstream/opencode` checkout on a local task-scoped `avalonia/...` branch.
- Parent `src/`, `tools/`, scripts, samples, tests, build integration, and docs directly reached by selected sidecar identity or changed supported protocol behavior.
- Current-RID SidecarEnsure build, detached authority, app-local staging, Runtime launch, managed-WSL package-source behavior, and exact selected-artifact proof.
- Local upstream commit, parent candidate/final commits, plan ledger, and deferred-publication handoff.

## Out of Scope

- Implementation during this max-confidence pass.
- Official/ambient sidecars, unknown versions, dynamic negotiation, source-launch fallback, arbitrary custom suffixes, release-version-only artifacts, or compatibility shims.
- Multi-RID publication, signing/attestation, installers, public releases, update infrastructure, or a release artifact identity.
- New Desktop/TUI, PTY UI, provider/account/settings UI, MCP/LSP/browser/editor, or host-shell product scope unless a current required path cannot work without a narrow upstream adaptation.
- Real-provider response-quality evaluation or LLM-as-judge testing.
- Windows interop from WSL.

## Authority and Evidence Inventory

### Current authority

- `AGENTS.md` and `worktree-flow` for WSL task-worktree, local completion, validation, handoff, publication, and platform boundaries.
- `docs/architecture/current-state.md` for selected sidecar/runtime truth.
- `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`.
- `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`.
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`.
- `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`.
- `docs/decisions/2026-05-04-sidecar-startup-connection-security.md`.
- `docs/decisions/2026-05-28-managed-sidecar-process-containment.md`.
- `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md`.
- `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` and `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`.
- `docs/playbooks/test-selection.md`, `docs/playbooks/agent-workflow-scripts.md`, and current callers/tests.

### Planning evidence

- Parent baseline: `origin/dev`/planning branch base `c18e80b6bb413d243e25c654f3646c847e16d386`; current gitlink and both operational pins select `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` and `1.16.2-avalonia.dev`.
- Official target: tag `v1.18.9` = `4da7bb44c84e013fa53e9c5d02ac753d1435c81a`; package version `1.18.9`.
- Current official base: tag `v1.16.2` = `76c631d198f9ff620e15468e45f3457d50481b57`; current custom stack is 57 commits beyond that tag. The target and selected fork share merge base `9b09075bb75cdf75115f89b47c5707396c6a93bc`; selected versus target is 57/1,375 commits in the two ancestry directions.
- A temporary read-only investigation checkout at `/tmp/opencode/opencode-v1-18-9-analysis` contains the exact target and current selected objects; it is disposable evidence, not implementation state.
- `plans/2026-06-08-opencode-1-16-2-update-plan.md` is historical precedent only. Its publication-before-local-validation, release-identity acceptance, candidate `--version` authority, source-launch, polling, and old route assumptions are superseded.

## Operating Assumptions

- Pre-first-RC, one selected sidecar identity, one implementation writer, current supported WSL/Linux route plus separately operator-owned Windows checkpoints, and no legacy compatibility.
- The fork remote remains the configured `https://github.com/Simoyd/opencode.git`; publication is not part of local implementation unless explicitly authorized later.
- The implementation owner may revise files/helpers/internal representation freely, but must preserve the acceptance behavior, semantic owners, locked security/provenance contracts, and proof predicates below.
- Target upstream source is authoritative for target behavior; generated SDK/OpenAPI output is evidence/derived output, not a substitute for handler/service tests.

## Producer-to-Consumer Mechanism Map

### M1 — Target source and custom fork lineage

**Flow:** official tag/commit and package version → task-scoped target-based upstream branch → disposition/port of current custom mechanisms → focused upstream tests/typecheck/route inventory → clean local upstream commit → parent gitlink candidate.

**Owner and contracts:** upstream checkout owns server/session/event/build behavior; parent gitlink and exact pins own selected-source identity. The implementation must start from the tag commit, not graft the target onto the accumulated selected branch. Each reached custom mechanism receives one disposition: `retain/port`, `adapt to target owner`, `delete as target-equivalent with proof`, or `retire/fail closed with authority-backed contract update`.

**Current semantic custom groups requiring closure:**

1. selected event projection, eager global-event admission, directory/session routing, and event diagnostics;
2. compact catalog/history persistence and transactionality, live/current-seam marker/summary behavior, replay/continuation ownership, staged context, and provider catalog;
3. durable prompt/message/part admission, Task parent/child ownership, metadata ordering, status/lifecycle convergence, and current provider/model behavior;
4. Basic-only authorization, public/PTY/SSE coverage, workspace routing, isolated state roots, and subprocess/tool/plugin environment scrubbing;
5. build/frozen-lock normalization, exact version stamping, and still-required narrow source fixes such as skill/Markdown parsing or model-limit behavior;
6. generic bounded stream diagnostics versus deleted incident-specific machinery.

**Sibling rule:** for each group, inspect every current supported producer and consumer reached by the same state/order/security defect; do not expand into unrelated target features merely because files moved.

### M2 — Selected identity, build provenance, and immutable artifact

**Flow:** committed parent `HEAD:upstream/opencode` + Runtime/SidecarEnsure version/source pins → SidecarEnsure validates clean exact source and lock-authoritative inputs → disposable normalized build workspace → compiled current-RID executable → strict candidate stamp and detached per-RID authority receipt → app-local/override/managed-WSL package staging → Runtime reopens and verifies exact bytes → one-shot `VerifiedSidecarLaunchTicket` → platform launcher.

**Owners and failures:** SidecarEnsure owns trusted staging; Runtime resolver owns strict acceptance; launchers own exact-byte execution/containment. Any version/source/RID/name/hash/provenance mismatch, stale cache/workspace/package, missing receipt, candidate-controlled receipt, mutable-path substitution, or unsupported platform fails closed. Candidate `--version` is smoke output only and never verification authority.

**Sibling closure:** Runtime resolver constants, SidecarEnsure defaults/help/cache keys, dev-source guards, detached receipts, native and managed-WSL manifests/stamps, sample MSBuild targets, provider launchers, tests/fixtures, and stale legacy scripts all derive from the same selected identity and must agree.

### M3 — Server protocol through Runtime and Controls

**Flow:** target-based custom HTTP/SSE handlers and session/event stores → authenticated loopback transport → shared built-in lease/global-event hub or advanced external per-session route → Runtime parsing, snapshots, capabilities, session/catalog/action state → `OpenCodeControl` and sample consumers.

**Locked observable outcomes:** current supported session create/get/list/children/messages/todo/status, prompt/follow-up/cancel/revert/fork, provider/model/agent/command catalogs, permission/question routing, selected transcript events, compact history/catalog/region loading, staged context, and current fail-closed route-state behavior remain coherent. Exact current callers/tests decide the reached set; target-only features do not become scope.

**Target intersections already evidenced:** large Effect/core/session/server restructuring; changed message/part/status/session/provider schemas; event service/bridge changes; new Task/background behavior; route/server/package relocation; official query-token and ticketed PTY auth behavior that conflicts with current policy. Parser and handler adaptation remains implementation-revisable, but accepted semantics and proof predicates are locked.

### M4 — Security, environment, and lifecycle

**Flow:** private launch options/environment fingerprint → generated Basic credentials and loopback endpoint → authenticated HTTP/SSE/health → isolated OpenCode state root → scrubbed sidecar-only child environments → shared lease/fail-stop/process containment → cancellation/disposal.

**Required outcomes:** no credentials/endpoints in public contracts or diagnostics; no query-token acceptance; no PTY bypass; no inherited legacy state override; normal provider/user variables preserved where policy allows; same launch identity shares safely; first non-cancellation built-in startup failure latches; process and event resources dispose in owned order. Reinspect every target spawn sibling reached by current scrubbing policy (tool/shell, plugin, MCP, LSP, PTY, formatter/command, generic process helper).

### M5 — Samples, packaging, managed WSL, and provider launch

**Flow:** DebugHost/Zellij build targets or package tooling → SidecarEnsure current-RID stage and optional managed-Ubuntu package archive/manifest → app output/package marker → Runtime/provider-launch helper revalidation/provisioning → immutable current or managed-WSL launch.

**Required outcomes:** version/source/provenance changes flow through both sample hosts and package helpers without adding RIDs or accepting archives as trusted raw source. Deterministic package/source tests are required in WSL; live Windows/Ubuntu WSL and Windows current-RID launch remain operator evidence.

### M6 — Documentation and handoff

**Flow:** final source/gitlink/artifact/runtime evidence → current-state/decisions/references/README/playbooks/plan index → local upstream and parent commits → retained-worktree handoff → optional later guarded publication/`origin/dev` closeout.

**Required outcomes:** current docs state only the final exact identity and proven behavior; historical plans stay historical; publication is reported as deferred rather than a local blocker; no release or Windows/manual claim is implied without evidence.

## Locked Baseline vs Revisable Realization

### Locked

- Acceptance A1–A7 and current supported observable outcomes.
- Exact target tag identity and one selected custom-dev identity for the resulting parent state.
- Custom-only/current-RID/no-fallback posture, immutable launch, Basic/loopback security, state isolation, and source-versus-artifact proof separation.
- Semantic ownership: upstream custom source owns required server behavior; SidecarEnsure owns trusted staging; Runtime owns verification/session mechanics; Controls owns presentation; the task worktree owns local handoff state.
- Proof predicates and fail-closed behavior.

### Revisable during implementation

- Exact files/classes/helpers, patch decomposition, target package placement, adapters, internal schemas, test fixture organization, commit count, and synchronization primitives.
- Whether each custom implementation is directly ported, replaced by target-equivalent behavior, or expressed through a narrower target-native hook, provided the locked outcome and focused proof remain intact.

## Selected Causal Signature and Earliest Proof Gate

- **Hypothesis:** a clean `v1.18.9`-based port can preserve OpenCodeAvalonia's current contracts with a smaller target-native custom seam while retaining the exact source/provenance/security boundary.
- **Causal signature:** target handler/service/state owners + retained custom protocol/security hooks → exact local upstream commit → parent gitlink/pins → SidecarEnsure exact artifact → Runtime shared built-in transport → normalized state/control outcomes.
- **Earliest executable falsifier:** the first committed minimum viable target-based custom source and parent identity candidate must force-build a fresh current-RID artifact and pass authenticated startup/health plus one create → prompt stream/event → cancel route through the production Runtime path. Failure reopens the affected mechanism before broad lifecycle, package, edge-case, or docs expansion.
- **Reduction Check:** not yet triggered; no reviewed strategy has failed. If a nominal pivot keeps the same failing target owner/order/handoff/fallback, compare patching, deleting optional machinery, and reimplementing only the affected mechanism from the tag baseline before adding architecture.

## Implementation Plan (Plan v1 Review Candidate)

1. **Preflight and exact ref lock**
   - Reverify assigned parent worktree/branch/cleanliness; initialize the submodule only there.
   - Verify the configured fork remote, exact official tag `4da7bb44...`, package version `1.18.9`, target asset/build naming, and absence/collision state of `avalonia/opencode-1-18-9`.
   - Capture the final current custom mechanism inventory from `76c631d...` to `fd6c4532...`; do not use commit count as a replay manifest.
2. **Target-native seam port and deletion pass**
   - Create local `avalonia/opencode-1-18-9` from the exact tag.
   - Port by semantic group M1/M3/M4, adapting to target owners. For each group, record retain/adapt/delete/retire disposition and its source proof.
   - Preserve only generated outputs required by target repository contracts; reject transient build/cache output.
   - Run frozen install, target typecheck, focused mechanism tests, and the current route/OpenAPI exercise. Commit the clean upstream candidate locally.
3. **Minimal parent identity candidate and early artifact gate**
   - Update the parent gitlink, provisional `1.18.9-avalonia.dev` pins, dev-source package checks, and minimum identity tests; create a local parent candidate because SidecarEnsure reads committed `HEAD:upstream/opencode`.
   - Run focused SidecarEnsure identity/normalization tests and force a fresh exact-selected-source current-RID build.
   - Run the earliest production-Runtime artifact falsifier. If it fails, repair/reduce the implicated mechanism before continuing.
4. **Complete protocol and parent adaptation**
   - Reconcile target route/event/message/part/status/provider/permission/question/session shapes with every current Runtime caller and controlled sample/control consumer.
   - Complete source siblings for auth/environment/process spawning, event lifecycle, compact-history ownership, Task metadata, prompt admission, package/provisioning, and stale identity fixtures.
   - Update tests at upstream source, parent fake-server/parser, provenance/security/lifecycle, sample build, and exact-artifact levels.
5. **Cumulative proof and documentation**
   - Run final upstream validation from the clean upstream commit.
   - Commit the complete parent candidate, then force rebuild so gitlink/pins/stamps/receipts all name final source.
   - Run focused exact failures, canonical fast tests, every reached slow risk group, then helper-driven all-slow because the upgrade crosses RuntimeSidecar, lifecycle/reconnect, and build-integration boundaries.
   - Record exact artifact identity without storing secrets or raw logs.
   - Update current docs/decisions/references/README/playbooks and `plans/README.md` only to final proven truth; run docs/hygiene/stale-pin checks.
6. **Local handoff; publication remains separate**
   - Create final clean local upstream and parent handoff commits, reconcile this ledger, and retain the worktree while the gitlink is local-only.
   - Do not push, merge, publish, root-sync, or clean up without a later explicit closeout request. On authorized closeout, publish/verify the exact safe upstream branch before the parent `origin/dev` update.

## Validation Strategy

| Layer | Required proof | Acceptance meaning |
| --- | --- | --- |
| Target identity | Exact tag/commit/package-version and ancestry checks | Correct source selected; no behavior claim. |
| Upstream source | Frozen install; target package typecheck; focused event/session/compaction/auth/workspace/environment/Task tests; current HTTP API/route exercise; upstream diff hygiene | Custom source compiles and source contracts are covered. |
| Parent deterministic | Focused SidecarEnsure/resolver/provenance/security/managed-WSL package/build-integration tests; affected Runtime parser/session/event tests | Controlled adapters and fail-closed boundaries agree. |
| Cold selected-source build | Focused SidecarEnsure suite plus forced exact-selected-source build through the documented command | Final committed gitlink/pins can produce a fresh current-RID staged artifact. |
| Earliest exact-artifact gate | Representative production Runtime authenticated health + create/stream/event/cancel test against the new app-local artifact | Core integration hypothesis survives before contingent expansion. |
| Broad WSL acceptance | `bash scripts/run-fast-tests.sh`; matching focused slow groups; final `bash scripts/run-slow-tests-with-sidecar.sh` all-slow | Parent-wide deterministic and selected-artifact regressions are closed for WSL/current RID. |
| Additional route risks | At minimum `Risk=RuntimeSidecar`; run `Risk=RuntimeReconnect`, `Risk=RuntimeLifecycle`, and `Risk=BuildIntegration` when their reached source/tests are changed, even before all-slow | Event reconnect/lifecycle/package seams retain their specific proof. |
| Documentation/handoff | Parent and upstream `git diff --check`, conflict scan, targeted stale `1.16.2`/old-SHA scan excluding historical evidence, clean-status/pin/gitlink reconciliation | Final tree and handoff truth are internally consistent. |
| Operator-only | Windows current-RID package/launch, managed Ubuntu WSL lifecycle, and visual DebugHost/Zellij smoke when a claim depends on them | Separate platform/manual evidence; `not run` from WSL is not a pass. |

Real-provider Live Smoke is not required to prove an upgrade's transport/session semantics; fake-provider exact-artifact Runtime proof is required. Promote provider smoke only if a current accepted provider behavior cannot be exercised deterministically, and never judge model response quality.

## Defaults and Adopted Decisions

| ID | Decision | Impact and proof |
| --- | --- | --- |
| D1 | Target exact tag commit `4da7bb44...`; reject release parent commitish. | Avoids selecting `1.18.8` source under a `1.18.9` label; verify again in implementation worktree. |
| D2 | Build a clean target-based fork lineage and port semantic mechanisms. | Avoids dragging 57 historical commits across 1,375 official commits; source tests and exact artifact determine equivalence. |
| D3 | Exact dev identity `1.18.9-avalonia.dev`; no release identity. | Preserves current immutable-launch decision and avoids unproven release artifacts. |
| D4 | Preserve current security/isolation defaults; reject target query-token/PTY bypass behavior. | Protects locked built-in route; focused auth tests plus exact selected-artifact auth proof. |
| D5 | Publication deferred until explicitly authorized. | Local upstream-plus-parent completion proceeds; retained worktree records local-only recoverability. |

No new technical limit or fallback is adopted by this plan. Existing bounded diagnostics, transport, test watchdogs, catalog page/preview limits, and lifecycle behavior remain independently governed; any target-forced change must return as a separate reviewable decision against A1–A7.

## Findings and Dispositions

The comprehensive Plan v1 review completed across A1–A7 with no material findings under the stated coverage, no decision candidates beyond D1–D5, no blocked or partial planning surfaces, and no human decisions. The following evidenced intersections remain implementation proof obligations, not reasons for more planning:

- Official target query-token and PTY authorization behavior conflicts with locked current security and is provisionally handled by D4.
- Target's major core/server/session relocation makes blind replay/merge unsafe and supports D2.
- Target appears to supply some event/Task/message behavior previously custom, but equivalence and deletion are implementation proof obligations until exact target source, current callers, and selected artifact agree.

## Expansion Options

- Official or multiple OpenCode versions, dynamic route negotiation, multi-RID publication, signed artifacts, public releases, or package download/update support require explicit future promotion.
- New target-only Desktop/TUI/provider/MCP/LSP/PTY product features remain outside current scope unless separately promoted by current authority.
- Windows release-readiness evidence may be scheduled after the local upgrade candidate; it does not authorize WSL interop.

## Acceptance Criteria

- A1–A7 are each evidenced and no current supported mechanism is left partial.
- Final custom source is based exactly on `v1.18.9`, contains only required/adapted custom seams, and has a clean local task-scoped upstream commit.
- Parent gitlink, Runtime and SidecarEnsure pins, `1.18.9-avalonia.dev`, caches/stamps/receipts/manifests, tests, and current docs name one final source commit.
- Every current custom mechanism is retained/adapted, deleted with target-equivalence proof, or deliberately retired/fail-closed under current authority.
- Required upstream, deterministic parent, forced-build, exact current-RID `Risk=RuntimeSidecar`, fast, and reached/all-slow proof passes at the final local candidate, or the exact affected claim is honestly blocked.
- Windows/manual/release/provider claims are made only to the level actually proven.
- Local upstream and parent handoff commits exist in the retained task worktree; deferred publication is reported but is not treated as incomplete local implementation.

## Implementation Handoff

- Planning worktree: `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan`.
- Planning branch: `ai/sidecar-1-18-9-plan` from `origin/dev` at `c18e80b6bb413d243e25c654f3646c847e16d386`.
- Designated plan: this file; it is intentionally uncommitted during planning.
- Intended upstream branch: local `avalonia/opencode-1-18-9` in this same assigned parent worktree after explicit implementation authorization.
- Exact official target: `v1.18.9` / `4da7bb44c84e013fa53e9c5d02ac753d1435c81a`.
- Next primary-agent action after planning saturation: **implementation** in this retained worktree, beginning with fresh preflight and submodule initialization; do not allocate another worktree.

## Flat Done Ledger

- [x] Read repository authority and current state.
- [x] Load `worktree-flow` and `max-confidence`.
- [x] Allocate the exclusive plan-only task worktree from fetched `origin/dev` and verify path/branch/clean status.
- [x] Verify current selected identity, official target tag/commit/package identity, and source ancestry.
- [x] Create a disposable exact-target investigation checkout outside the repository.
- [x] Close planning-level upstream mechanism and same-mechanism sibling coverage; defer exact patch/file dispositions to focused implementation proof.
- [x] Close planning-level parent identity/provenance/runtime/package caller and test coverage; defer exact controlled-file updates to implementation.
- [x] Run the frozen Plan v1 comprehensive max-confidence review across A1–A7; verdict `comprehensive-complete`, with no material findings under the stated coverage.
- [x] Consolidate the clean review result; no admitted finding, semantic plan change, specialist, or targeted verification version was required.
- [x] Reach planning saturation and hand off to implementation.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed for | Current state | Bypass/decision | Status |
| --- | --- | --- | --- | --- | --- |
| Separate implementation authorization | Workflow | Any source/submodule/product/test/doc implementation | Not requested in this planning turn | Stop after planning saturation | Open, expected |
| Target/current-RID build prerequisites | Tooling/artifact | Fresh exact-source build and runtime proof | Not exercised during planning | No source/fake substitute; implementation must fail clearly if unavailable | Proof pending |
| Windows current-RID and managed-WSL live proof | Platform/operator | Windows/managed-WSL lifecycle or release-readiness claims | WSL agent cannot run it | Report `not run`; operator route only | Deferred claim boundary |
| Real provider credentials/account | External resource | Only any separately promoted real-provider observation | Not needed for deterministic upgrade acceptance | Use deterministic fake provider; make no quality claim | Not applicable |
| Upstream publication and parent closeout | External mutation | Remote recoverability and `origin/dev` integration | Not authorized; not required for local completion | Retain local worktree/commits; later guarded closeout only | Deferred, not a blocker |
| Release artifact/signing/publication | Release resource | Public release availability claim | Out of scope | No release identity or claim | Not applicable |

## Review Coverage Register

| Obligation | Authority | State | Evidence/proof route |
| --- | --- | --- | --- |
| Exact target identity | A1 | Covered for planning | Official tag object, package metadata, release-parent discrepancy. |
| Custom seam and target contract reconciliation | A3–A4 | Covered for planning | Semantic groups, owners, sibling rule, controlled outcomes, source proof, and selected-artifact gates defined; exact patch dispositions are implementation work. |
| Selected identity/provenance/immutable launch | A2, A5–A6 | Covered for planning | Current decisions/source mapped; implementation evidence deferred. |
| Security/environment/process siblings | A2–A4 | Covered for planning | Locked invariants, spawn sibling class, failure posture, focused auth/environment proof, and exact-artifact route are mapped. |
| Parent callers/tests/docs/package surfaces | A3, A5–A7 | Covered for planning | Semantic owners, directly reached parent surface classes, controlled outcomes, validation layers, and stale-identity checks are mapped; exact file inventory remains revisable. |
| Validation, local completion, and deferred publication | A6–A7 | Covered for planning | Current playbooks/decisions mapped; exact results deferred. |
| Comprehensive independent challenge | A1–A7 | Covered | Plan v1 review completed against authority, source, callers, tests, Git objects, security/provenance/lifecycle handoffs, and proof routes; no material findings under the stated coverage. |
