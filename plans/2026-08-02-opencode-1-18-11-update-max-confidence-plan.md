# 2026-08-02 OpenCode 1.18.11 Sidecar Upgrade Plan

Last updated: 2026-08-03

## Control State

- **Active artifact:** this file. The planning-saturated `2026-07-28` v1.18.9 plan is historical planning evidence only; it did not complete an implementation and does not control this target.
- **Phase:** **Plan v2 — QA completion; pre-artifact parent candidate preparation**.
- **Closed baseline:** B1–B7 below, sourced only from the user request, current repository policy, locked decisions, and controlled callers/tests.
- **Design and ownership thesis:** start a clean custom lineage from exact official `v1.18.11`, port only required semantic mechanisms into target-native owners, and preserve the parent-owned exact source/provenance/security boundary through a fresh selected artifact.
- **Locked:** supported observable behavior, explicit sidecar/security/provenance contracts, semantic owners, and proof predicates.
- **Revisable:** patch/file inventory, target-native placement, helpers, internal schemas/state, adapters, commit decomposition, and each retain/adapt/delete realization.
- **Open planning-critical questions:** none. The human approved the behavior choices below after the implementation review exposed lifecycle, provenance, notification, and state-isolation gaps.
- **Current candidate:** upstream is clean at final local commit `10d6cfbbea8957b454c956b10a2600daabc9cc9c` on `avalonia/opencode-1-18-11`; parent is the additive QA repair candidate atop `4d3c631d2755c48ea4a7cb3fa7845c7b922f53ca`, with the working gitlink and both pins selecting that final upstream SHA. The parent source includes the expected new split file `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ChangeProjection.cs`.
- **Generated/source outputs:** upstream commit `13de2bce1` includes generated `packages/core/schema.json`, `packages/core/src/database/migration.gen.ts`, `packages/core/src/database/schema.gen.ts`, `packages/client/src/generated/client.ts`, and `packages/sdk/js/src/v2/gen/{sdk.gen.ts,types.gen.ts}`; `0714d97d2` closes Basic-auth coverage; final additive `10d6cfbbe` settles the active runner before opening its manual successor and adds direct, prompt-service, and HTTP provider-message proof. Upstream is clean; generated drift proof remains part of validation.
- **Deferred proof:** parent candidate commit; exact current-RID compiled bytes/hash/detached receipt and build provenance; selected-artifact startup/create/prompt/event/cancel and `/provider/runtime`; cumulative reached-risk, fast, and all-slow validation; final docs/ledger evidence; and operator-owned Windows evidence.
- **Review state:** Plan v1 passed its planning reviews under frozen identity `4ccc4d6ed57e586a64d2d849a40ad84bd85f73dc`. Later full source review and root-cause barriers found implementation gaps; the human has now resolved the material behavior choices and authorized one consolidated implementation pass.
- **Next transition:** finish provisioning-disabled focused parent validation and docs truth, create the committed parent candidate, then run the exact-artifact falsifier before cumulative validation.

## Decisions for Review

- **none.** The decisions required to continue are approved and locked below.

## Blockers

- Planning blockers: **none**.
- Human decisions: **none**.
- The dirty parent candidate, absent selected artifact, and incomplete validation are remaining QA work, not planning blockers.
- Windows current-RID launch/package, managed-WSL lifecycle, and visual proof remain operator evidence for claims that require them; they do not block WSL implementation planning.

## Locked Human Decisions

1. **Exact target and lineage:** use lightweight tag `v1.18.11` at `012c2f57f976489d88bd4598a056b4bdcdd428ee`, whose package reports `1.18.11`; reject release parent `f67e80c2756ac0d9d05a31da59483b0a7a6cd0c3`. Keep the clean target-based `avalonia/opencode-1-18-11` lineage rather than replaying the historical custom stack.
2. **Selected identity:** use provisional dev identity `1.18.11-avalonia.dev`; the final custom commit and artifact digest remain implementation/build outputs.
3. **No product/framework pivot:** retain Avalonia, the reusable control/runtime boundary, the custom selected sidecar, current-RID first-RC scope, and the current product boundary. Do not switch UI frameworks or replace this work with an official/ambient sidecar path.
4. **Observer disposal:** disposal stays nonblocking. Close callback admission, freeze the externally observable session projection, and allow callbacks already admitted before the stop boundary to finish. Do not wait synchronously for arbitrary host callbacks and do not mutate the frozen projection underneath them.
5. **Notification ownership:** once a public-state change commits, its notification remains valid across connection replacement within the same session/event-loop generation. A new session or event-loop generation still rejects old contributions.
6. **Initial publication:** one baseline owner merges the pending attach/create contribution with baseline changes and publishes the complete semantic union exactly once; waiters consume data only and never replay publication authority.
7. **Session-tree lifecycle:** use one atomic lifecycle coordinator for session-tree admission, draining, removal, workspace close, and finalization. Once removal/close begins, reject new prompt/Task/child/background admission, settle already admitted work without self-wait, then delete postorder.
8. **Task provenance:** parent Task provenance, child `taskOrigin`, and the exact child prompt turn must become visible atomically. A failed/interrupted admission leaves no partial exact provenance. Realization may use one transaction or one equivalent authoritative persistence seam, but not compensation after observable publication.
9. **Private state root:** Runtime owns a private default sidecar-state root for built-in current-RID startup, distinct from host transcript/snapshot persistence. Hosts may override it with an approved private root. Null host persistence must never fall back to the user's ambient OpenCode state.
10. **Compatibility and safety:** preserve current supported outcomes and locked external contracts, update controlled callers directly, and add no arbitrary-version bridge, release-version acceptance, alias, dynamic negotiation, retry/polling correctness path, second state owner, or official/ambient fallback.

## Execution Lock

- Complete **all** remaining approved production source/config changes in one consolidated implementation pass before requesting the first independent source-completion review.
- Ordinary source inspection and local gap checking are part of implementation, but do not stop for mechanism-by-mechanism milestone reviews or handoffs. Stop early only for a genuine no-safe-route blocker not resolved by the locked decisions above.
- After the consolidated source pass, run one complete source review across B1–B7/M1–M5 and the locked decisions. Repair significant source gaps from that review before handoff.
- The following QA completion phase is authorized to repair production defects as well as generate derived output, build, test, run exact-artifact proof, update docs/ledgers, reconcile pins/gitlink, and create the required local upstream and parent commits.
- Small issues discovered only through compilation, generation, or executable tests belong to that QA completion loop; they are not a reason to restart incremental source-review milestones.

## Goal

Upgrade OpenCodeAvalonia's selected custom sidecar from exact `1.16.2-avalonia.dev` source `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` to one exact custom-dev sidecar based on official OpenCode `v1.18.11`, while preserving every current supported Runtime/control contract, minimizing the fork seam, proving the exact current-RID artifact end to end, and completing the local upstream-plus-parent handoff before any optional publication.

## Closed Baseline Requirements

| ID | Requirement | Direct authority |
| --- | --- | --- |
| B1 | Select exact official `v1.18.11` source identity, not a release-label approximation. | User request; version-lock and artifact-intake decisions. |
| B2 | Keep built-in support custom-only, exact-dev/source/RID/name/hash/provenance locked, immutable at launch, fail closed, and current-RID-only for first RC. | `AGENTS.md`; current sidecar decisions and implementation. |
| B3 | Preserve or deliberately update every current supported route/event/session/security/environment outcome reached by controlled Runtime callers/tests. | Current source, callers, tests, control contract, and transcript reference. |
| B4 | Minimize the fork, but delete custom behavior only when target equivalence is demonstrated through focused source proof and the fresh selected-artifact path. | User upgrade outcome; upstream-intake policy; current supported contracts. |
| B5 | Align gitlink, Runtime and SidecarEnsure pins, version/cache/stamp/receipt/package identities, controlled tests, samples, and current docs to one final custom source commit. | Version-lock, immutable-launch, local-completion decisions, and current consumers. |
| B6 | Keep target identity, source behavior, deterministic parent behavior, cold exact-source build/provenance, live Runtime behavior, and manual platform evidence as distinct proof layers. | Artifact-intake decision; `AGENTS.md`; test-selection playbook. |
| B7 | Finish clean local upstream and parent commits with required validation; publication remains a separate later closeout. | `AGENTS.md`; upstream workspace/publication decisions. |

## Scope And Exclusions

### In scope

- Exact target verification and semantic-class reconciliation against the currently selected custom sidecar.
- Required target-based custom source work under `upstream/opencode` plus directly reached parent Runtime, tools, scripts, sample build integration, tests, and current docs.
- Exact current-RID SidecarEnsure build/provenance, app-local or approved override staging, Runtime launch, and managed-WSL package-source deterministic behavior.
- Clean local upstream and parent handoff commits and an honest deferred-publication state.

### Out of scope

- A new planning/max-confidence cycle before the approved consolidated implementation pass.
- Official/ambient sidecars, unknown versions, source-launch fallback, arbitrary custom suffixes, release-version-only artifacts, compatibility shims, or dynamic route/version negotiation.
- Multi-RID expansion, public release, signing/attestation, installers, download/update infrastructure, or release artifact identity.
- Target-only Desktop/TUI, provider/account/settings, MCP/LSP/browser/editor, PTY UI, or host-shell features unless a narrow change is required for an existing supported path.
- Real-provider response-quality evaluation, LLM-as-judge tests, and Windows interop from WSL.

## Authority And Evidence Summary

- Current authority: `AGENTS.md`, `docs/architecture/current-state.md`, current sidecar/security/topology/provenance decisions, `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, current callers/tests, and test-selection/build playbooks.
- Parent baseline in the retained planning worktree is `c18e80b6bb413d243e25c654f3646c847e16d386`; current selected source/gitlink is `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`, stamped `1.16.2-avalonia.dev`, based on official `v1.16.2` `76c631d198f9ff620e15468e45f3457d50481b57`.
- Official `v1.18.11` tag identity was confirmed without changing repository refs: tag `012c2f57f976489d88bd4598a056b4bdcdd428ee`, parent `f67e80c2756ac0d9d05a31da59483b0a7a6cd0c3`, package `1.18.11`; the parent/release target still reports `1.18.10`.
- GitHub comparison reports the v1.18.11 line 45 commits ahead and one release-tag commit behind v1.18.9; the early challenge resolved its planning classification, and the delta remains evidence rather than a replay manifest.
- The planning-saturated v1.18.9 plan is fully read evidence for established semantic classes and proof shape. Its target identity, branch name, version, and review completion do not transfer to this plan.
- Early challenge inspected the bounded 45-commit/188-file delta and found no server, session, event, or auth source change. Reached runtime-relevant changes are provider/plugin discovery/schema, generated provider types, an MCP dependency patch, package versions, and lock inputs; these fit M1–M3 and create implementation proof obligations rather than another planning class.
- The retained worktree contains broad parent Runtime changes atop that baseline. Upstream source review, generation, focused source proof, and clean local commits through `10d6cfbbe` are complete; parent QA repair compilation/focused proof passed 6/6, while the committed parent candidate, exact-artifact, and cumulative validation remain pending.

## Operating Envelope

- Pre-first-RC, one selected custom sidecar identity, one implementation writer, current WSL/Linux route, separately operator-owned Windows checkpoints, and no legacy compatibility.
- Target source is authoritative for v1.18.11 behavior; generated OpenAPI/SDK output is derived evidence rather than a substitute for handler/service proof.
- The fork may be smaller than the current custom stack only where target-native behavior satisfies the same supported outcome and proof predicates.
- No new technical threshold, fallback, retry algorithm, background owner, or compatibility mechanism is adopted by this kernel.
- The approved lifecycle coordinator, atomic Task provenance seam, lock-owned notification commits, and Runtime private sidecar-state default are replacements/owners for existing responsibilities, not parallel fallback paths.

## Semantic Mechanism Classes

### M1 — Exact target and custom lineage

**Flow:** official tag/package identity → clean target-based task branch → semantic retain/adapt/delete/retire dispositions → focused source/type/route proof → clean local upstream commit → parent gitlink candidate.

**Owner/outcome:** target-native server/session/event/build owners implement required behavior; the parent gitlink and exact pins select source identity. Custom groups are compressed into distinct classes: event admission/routing/diagnostics; compact history and staged/provider context; prompt/message/Task lifecycle; security/workspace/environment; build/version/source fixes. Exact files and instances are implementation inventory.

**Sibling/proof boundary:** inspect all current supported producer/consumer siblings reached by the same state/order/security mechanism; do not enumerate analogous target-only features. Focused source tests, frozen-install validation including the target MCP dependency patch, typecheck, HTTP API/route exercise, and the early exact-artifact gate decide each disposition.

### M2 — Selected source, trusted build, and immutable execution

**Flow:** committed parent gitlink plus Runtime/SidecarEnsure pins → clean exact-source and lock-authoritative validation → disposable normalized build workspace → current-RID executable → candidate stamp plus detached per-RID authority receipt → staging/package path → Runtime exact-byte revalidation → one-shot launch ticket → platform launcher.

**Owner/outcome:** SidecarEnsure owns trusted staging; Runtime resolver owns strict acceptance; platform launchers own exact-byte execution and containment. Version/source/RID/name/hash/provenance mismatch, stale or candidate-controlled evidence, mutable substitution, or unsupported platform fails closed.

**Sibling/proof boundary:** Runtime and SidecarEnsure constants/defaults/cache keys, detached receipts, native and managed-WSL manifests/stamps, sample targets, provider launchers, fixtures, and stale scripts must converge on one final identity. Deterministic tests plus cold build and live artifact proof are distinct.

### M3 — Sidecar protocol through Runtime and Controls

**Flow:** target-based authenticated HTTP/SSE handlers and session/event stores → built-in shared lease/global-event hub or supported external session route → Runtime parsing, convergence, snapshots, capabilities, catalogs, and actions → `OpenCodeControl` and sample consumers.

**Locked outcomes:** current supported session/catalog/message/todo/status, prompt/follow-up/cancel/revert/fork, permission/question, provider/model/agent/command, selected transcript events, compact catalog/history/region, staged context, and fail-closed route-state behavior remain coherent. Public change notifications describe every and only committed semantic lane change, survive same-generation reconnect, and publish initial attach/create plus baseline once. Target-only capabilities do not become scope.

**Sibling/proof boundary:** schema/handler changes sharing one parser, ordering, lifecycle, or ownership rule form one semantic class. Focused upstream/Runtime tests establish adapters; target provider tests plus deterministic and selected-artifact Runtime bootstrap prove current `/provider/runtime` provider/model facts; the production-Runtime artifact gate and final slow suites establish integrated behavior.

### M4 — Security, state isolation, process environment, and lifecycle

**Flow:** private launch options/fingerprint → generated Basic credentials and loopback endpoint → authenticated health/HTTP/SSE/PTY → isolated OpenCode state root → scrubbed sidecar-only child process environments → shared lease/fail-stop/process containment → cancellation/disposal.

**Locked outcomes:** no endpoint/credential leak; no query-token or ticket bypass; normal provider/user variables remain where policy permits; unsupported inherited OpenCode controls are scrubbed; compatible identities share safely; first non-cancellation startup failure latches; built-in current-RID startup always uses a Runtime-owned or approved private sidecar-state root; session-tree admission/removal/finalization is atomic under one coordinator; resources cancel and dispose in owned order without waiting on arbitrary host callbacks.

**Sibling/proof boundary:** target process-spawn classes include tool/shell, plugin, MCP, LSP, PTY, formatter/command, and generic process helpers only where they construct supported child environments. Auth/environment source tests, Runtime security/lifecycle tests, and exact-artifact unauthorized/authorized behavior cover the class.

### M5 — Samples, packaging, managed WSL, documentation, and handoff

**Flow:** sample/package build targets → SidecarEnsure current-RID stage and managed-Ubuntu package artifacts → app output/package marker → Runtime/provider launch revalidation → final source/artifact evidence → current docs and plan ledger → clean local upstream and parent commits → retained-worktree handoff.

**Locked outcomes:** both sample hosts and package helpers receive one exact source/provenance identity without extra RIDs or trusted-archive shortcuts; current docs state only proven truth; publication is deferred rather than treated as a local blocker; Windows/manual claims remain honest.

**Sibling/proof boundary:** deterministic packaging/build-integration tests, stale-identity scans, current-RID Runtime proof, canonical fast/reached slow/all-slow suites, docs hygiene, and clean gitlink/pin reconciliation cover the class.

## Selected Design And Proof Gates

- **Strategy hypothesis:** a clean v1.18.11-based port can preserve current contracts with a target-native custom seam while retaining exact provenance, security, isolation, and lifecycle boundaries.
- **Causal signature:** target semantic owners plus retained custom hooks → exact local upstream commit → parent gitlink/pins → SidecarEnsure trusted artifact → Runtime shared built-in path → normalized state/control outcomes.
- **Earliest representative executable falsifier:** after the consolidated source pass and its one complete source review, create the local committed upstream/parent candidate needed by SidecarEnsure, force-build the exact current-RID artifact, then pass authenticated startup/health and one create → prompt stream/event → cancel path through production `OpenCodeAvalonia.Runtime`. QA runs this before cumulative expansion.
- **End-to-end proof:** final clean upstream validation; deterministic parent tests; final exact-source rebuild/provenance; focused `Risk=RuntimeSidecar` and reached lifecycle/reconnect/build-integration risks; canonical fast and all-slow suites; docs/handoff hygiene; separate operator evidence where claimed.

## Implementation Plan Kernel

1. Reverify the assigned parent/upstream worktrees, exact target, inherited dirty candidate, and current generated/pin state without discarding existing work.
2. In one consolidated production source/config pass, implement every locked decision and close all remaining B1–B4/M1–M4 gaps: notification/disposal semantics, same-generation publication ownership, initial publication union, atomic session-tree lifecycle, atomic Task provenance, Runtime-owned private state root, and all directly reached protocol/security/compaction/provider siblings.
3. Finish the complete source gap check across current callers and same-mechanism siblings, then run one independent complete source review. Repair significant source omissions before declaring the candidate ready for QA.
4. QA generates core database schema/migration artifacts and OpenAPI/SDK output, reconciles generated drift without hand edits, compiles/typechecks the upstream and parent candidates, and repairs all resulting production defects.
5. Create the clean local upstream commit, update the parent gitlink plus Runtime/SidecarEnsure `1.18.11-avalonia.dev` and exact-SHA owners, create the local parent candidate, and run the cold current-RID SidecarEnsure build plus the early Runtime create → prompt/event → cancel and `/provider/runtime` falsifiers.
6. Complete focused deterministic tests, every reached slow-risk group, canonical fast/all-slow suites, exact artifact/provenance/package proof, docs/current-state/ledger reconciliation, stale-identity scans, and final clean local upstream and parent handoff commits.
7. Retain the local-only gitlink/worktree after local completion; publication and `origin/dev` closeout remain a later explicit request.

## Validation Strategy

| Layer | Required proof | Meaning |
| --- | --- | --- |
| Identity | Exact tag/commit/package and ancestry/release-parent checks | Correct source selected; no behavior claim. |
| Upstream source | Frozen install including target MCP dependency handling, target typecheck, focused mechanism/provider tests, HTTP API/route exercise, diff hygiene | Custom source compiles and source contracts are exercised without creating an MCP product claim. |
| Parent deterministic | Identity/provenance/security/package/build-integration plus affected Runtime parser/session/event/provider tests | Controlled adapters, `/provider/runtime` facts, and fail-closed boundaries agree. |
| Cold exact-source build | Forced SidecarEnsure current-RID build from committed final gitlink/pins | Final source can produce a freshly staged trusted artifact. |
| Early live artifact gate | Authenticated health plus create/stream/event/cancel and `/provider/runtime` bootstrap through production Runtime | Core ownership/integration and provider-fact hypotheses survive before expansion. |
| Cumulative WSL | `bash scripts/run-fast-tests.sh`, every reached slow risk group, then `bash scripts/run-slow-tests-with-sidecar.sh` | Supported WSL/current-RID regressions are closed at final candidate. |
| Docs/handoff | Diff/conflict/stale-pin scans, exact identity reconciliation, clean upstream/parent status | Final local handoff is internally consistent. |
| Operator-only | Windows current-RID, managed Ubuntu WSL lifecycle/package, and visual smoke when claimed | Separate manual/platform evidence; `not run` is not a pass. |

## Acceptance Criteria

- B1–B7 are satisfied without an unclassified current supported semantic mechanism.
- Final custom source starts exactly from `v1.18.11`, retains only required/adapted seams, and has a clean local task-scoped upstream commit.
- Parent gitlink, Runtime/SidecarEnsure pins, `1.18.11-avalonia.dev`, caches/stamps/receipts/manifests, samples, tests, and current docs identify one final source commit.
- Every current custom semantic class is retained/adapted, deleted with equivalence proof, or deliberately retired/fail-closed under current authority.
- Nonblocking disposal freezes observable state after callback admission closes; already admitted callbacks may finish without blocking disposal or seeing unflagged projected cleanup.
- Every committed semantic change is delivered within the same session/event-loop generation even across connection replacement; initial attach/create and baseline changes publish once through one owner.
- Session-tree removal/workspace close rejects new admission, drains admitted work without self-wait, and deletes safely under one coordinator.
- Task provenance and exact child prompt persistence are all-or-none under failure, interruption, and concurrent admission.
- Built-in current-RID startup with null host persistence still receives a private Runtime-owned sidecar-state root and never uses ambient OpenCode state.
- Required source, deterministic, cold-build, exact-artifact, fast, reached-risk, and all-slow proof is `passed`, or the exact affected claim is honestly `blocked`.
- Local upstream and parent handoff commits exist; deferred publication is reported separately and is not treated as unfinished local implementation.

## QA Completion Evidence

- Provisioning-disabled solution build: **passed**, 0 warnings and 0 errors in 17.91s.
- Earliest staged-terminal receipt regressions: initial 5-test run exposed two test-expectation defects; exact rerun passed 2/2 and the complete set passed 5/5. Subsequent directly reached prompt-mechanism repair preserved unknown-dispatch safety while restoring definitive rejection, disposal cancellation, no-staged-context admission release, and canonical prompt-alias ownership.
- Observer/disposal/private-root/reconnect/publication focus: **passed**, 19/19.
- Prompt/protocol/provider focus after direct repairs: **passed**, 99/99. Direct `RuntimeReconnect|RuntimeLifecycle|BuildIntegration` selection: **passed**, 3/3.
- Refreshed retained process/security aggregate: **passed**, 393/393 in 21.5357s; receipt at `artifacts/qa-complete/process-security-refreshed/process-security-refreshed.trx` with sanitized console summary beside it. This ignored evidence is intentionally untracked and will be retained in the assigned worktree.
- Pre-candidate SidecarEnsure/resolver/provenance/package selection: 414 passed, 1 expected Windows-only skip, and 14 package cases reached the intentionally retained parent-`HEAD` gitlink mismatch gate. The gate is not weakened; those cases must be rerun after the local parent candidate records `0714d97d2`.
- Exact selected-artifact, reached helper-driven risks, canonical fast, all-slow, final docs/scans, and parent handoff commits remain pending.

## Expansion Options

- Multiple/official OpenCode versions, dynamic negotiation, multi-RID publication, signed/public artifacts, or package download/update require a later explicit promotion.
- Target-only Desktop/TUI/provider/MCP/LSP/PTY product features require a concrete current supported-path need or separate user promotion.
- Windows release-readiness evidence may follow the local candidate; it does not expand WSL execution authority.

## Historical Planning Review

- **Early challenge:** complete against the original Plan v1 kernel.
- **Planning-critical corrections:** none.
- **Implementation proof obligations admitted:** deterministic and selected-artifact `/provider/runtime` coverage, committed parent candidate before SidecarEnsure build, frozen-install/source validation of the target MCP dependency patch, and final identity/artifact revalidation.
- **Rejected/non-authorizing expansion:** target-only Modal discovery and MCP reconnect behavior absent a current controlled caller/test or explicit user promotion.
- **Blockers and human decisions:** none.
- **Coordinator transition:** `FREEZE_FOR_FINAL_REVIEW`; no bounded discovery action passed the five-condition gate.

## Plan v1 Final Review Outcome

- **Review:** comprehensive-complete against frozen Plan v1 hash `4ccc4d6ed57e586a64d2d849a40ad84bd85f73dc`.
- **Coverage:** B1–B7, M1–M5, exact target evidence, semantic ownership, lifecycle/failure and sibling classes, security/provenance/artifact handoffs, locked/revisable boundary, proof gates, validation, and local handoff.
- **Material findings, decision candidates, planning blockers, unnecessary architecture, expansion signals, and human decisions:** none.
- **Residual uncertainty:** implementation/runtime/manual proof only, as listed in Control State and the validation/ledger sections.
- **Historical transition:** Plan v1 required no additional planning review before implementation. Plan v2's later human decision barrier and Execution Lock supersede its implementation-review sequencing.

## Flat Done Ledger

- [x] Read current repository authority and current-state routing.
- [x] Read the full planning-saturated v1.18.9 plan as evidence.
- [x] Load the current `worktree-flow` and reworked `max-confidence` procedures.
- [x] Verify retained planning worktree path, branch, base, and existing plan-only status.
- [x] Verify exact v1.18.11 tag, tag parent, package version, and release-parent mismatch without changing repository refs.
- [x] Create the new v1.18.11 compact kernel artifact.
- [x] Run the early independent assumption challenge and admit/reject every delta.
- [x] Apply coordinator admission; no bounded discovery question passed the five-condition gate.
- [x] Freeze implementation-ready Plan v1 for final comprehensive review.
- [x] Run the fresh final comprehensive Plan v1 review; verdict `comprehensive-complete` with no material findings under the stated coverage.
- [x] Apply terminal coordinator admission; no semantic correction or targeted review was required.
- [x] Reach planning saturation and hand off to implementation.
- [x] Build a broad exact-target parent/upstream source candidate in the retained worktree.
- [x] Run full source review across lifecycle, Task provenance, protocol/events, compaction, security/environment, provenance, generated-output ownership, and parent Runtime change publication.
- [x] Reach the human decision barrier for observer lifecycle, notification ownership, initial publication, session-tree lifecycle, Task provenance, and private state-root ownership.
- [x] Lock the human-approved behavior decisions and no-pivot direction in Plan v2.
- [x] Complete all remaining approved production source/config changes in one consolidated implementation pass.
- [x] Run one complete source-completion review after the consolidated pass and repair significant source gaps.
- [x] Commit clean upstream source/generation work as `13de2bce1`, Basic-auth proof as `0714d97d2`, and active-run manual-successor settlement/proof as `10d6cfbbe`; verify upstream clean at the final SHA.
- [x] Repair staged-prompt terminal receipt settlement and pass the earliest focused 5/5 parent regression set after two test-expectation corrections.
- [ ] Complete QA generation, build/typecheck, focused and cumulative tests, exact current-RID artifact proof, docs/ledger reconciliation, and production repairs.
- [ ] Create clean local upstream and parent handoff commits with one reconciled gitlink/version/SHA/artifact identity.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed for | Current state | Bypass/decision | Status |
| --- | --- | --- | --- | --- | --- |
| Human behavior decisions | Product/architecture | Complete source implementation | Observer, notification, lifecycle, provenance, and state-root decisions are approved in Plan v2 | Implement the locked decisions without another planning cycle | Resolved |
| Consolidated source candidate | Implementation evidence | Source-completion handoff | Consolidated source review is complete; QA repaired the final staged-receipt defect and earliest 5/5 focused proof passed | Continue through committed parent and exact artifact; no second implementation owner | Resolved |
| Generated core schema and OpenAPI/SDK | Derived production output | Fresh database and typed protocol contracts | Generated core schema/migration, client, and SDK outputs are committed in clean upstream `13de2bce1`; final drift checks remain | Review canonical outputs; no hand edits | Generated, validation pending |
| Final target-based source and artifact | Implementation evidence | Exact source/build/runtime acceptance | Final clean upstream source is `10d6cfbbe`; parent QA repair candidate is not yet committed and the selected artifact is not yet built | Commit parent candidate before SidecarEnsure; no source/fake substitute for artifact proof | Proof deferred |
| Windows current-RID and managed-WSL live proof | Platform/operator | Corresponding platform/release claims | Not available from WSL | Report `not run`; operator route only | Deferred claim boundary |
| Real provider credentials | External resource | Only separately promoted provider observation | Not required for deterministic upgrade acceptance | Use deterministic provider path; make no response-quality claim | Not applicable |
| Upstream publication and parent closeout | External mutation | Remote integration/recoverability | Not requested and not needed for local completion | Retain local commits/worktree; later guarded closeout | Deferred, not a blocker |
| Public release/signing/multi-RID assets | Release scope | Public release claim | Out of scope | No release claim | Not applicable |

## Review Register

| Phase | Coverage | State | Result/next transition |
| --- | --- | --- | --- |
| Early challenge | Missing authority, assumptions, ownership, distinct mechanism classes, proof sufficiency, unnecessary architecture | Covered | No planning-critical invalidations; implementation proof deltas admitted; Plan v1 frozen. |
| Plan v1 final review | Comprehensive B1–B7 and M1–M5 semantic-class, ownership, contract, lifecycle, sibling, proof, and handoff coverage | Covered | Frozen Plan v1 hash `4ccc4d6ed57e586a64d2d849a40ad84bd85f73dc`; no planning-critical finding. |
| Implementation source review | Full current source producer/consumer, same-mechanism sibling, lifecycle/order/failure, security/provenance, generated-owner and parent integration coverage | Covered | Found significant source gaps and repeated source-only review loops; no executable acceptance was claimed. |
| Human decision barrier | Observer/disposal, notification/reconnect, initial publication, session-tree lifecycle, Task provenance, Runtime private state root, and execution sequencing | Covered | Recommended defaults approved; Plan v2 locks one consolidated implementation pass before the first source-completion review, then QA completion. |

## Implementation Handoff

- Planning worktree: `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan`.
- Planning branch/base: `ai/sidecar-1-18-9-plan` at `c18e80b6bb413d243e25c654f3646c847e16d386`; the retained workspace is reused despite its historical slug.
- Active plan: this v1.18.11 file; currently part of the dirty parent candidate and not yet committed.
- Upstream implementation branch: local `avalonia/opencode-1-18-11`, clean at final local commit `10d6cfbbea8957b454c956b10a2600daabc9cc9c` (`13de2bce1` source/generation, `0714d97d2` Basic-auth tests, and `10d6cfbbe` active-run successor settlement/proof).
- Exact target: `v1.18.11` / `012c2f57f976489d88bd4598a056b4bdcdd428ee`.
- Locked implementation instruction: preserve the completed consolidated source strategy; QA repairs only direct executable defects and does not introduce a second owner, fallback, replay, or polling path.
- Current owner: QA completion for builds, tests, direct production repairs, docs/ledgers, exact artifact proof, and clean local parent commits.
- Next action: commit the additive parent QA candidate with exact gitlink `10d6cfbbe`, then run the forced exact-artifact falsifier.
