# 2026-08-02 OpenCode 1.18.11 Sidecar Upgrade Plan

Last updated: 2026-08-04

## Control State

- **Active artifact:** this file. The planning-saturated `2026-07-28` v1.18.9 plan is historical planning evidence only; it did not complete an implementation and does not control this target.
- **Phase:** **Plan v2 — latest `origin/dev` integrated and QA refresh complete; post-merge whole-candidate adversarial review was not performed in this packet**.
- **Closed baseline:** B1–B7 below, sourced only from the user request, current repository policy, locked decisions, and controlled callers/tests.
- **Design and ownership thesis:** start a clean custom lineage from exact official `v1.18.11`, port only required semantic mechanisms into target-native owners, and preserve the parent-owned exact source/provenance/security boundary through a fresh selected artifact.
- **Locked:** supported observable behavior, explicit sidecar/security/provenance contracts, semantic owners, and proof predicates.
- **Revisable:** patch/file inventory, target-native placement, helpers, internal schemas/state, adapters, commit decomposition, and each retain/adapt/delete realization.
- **Open planning-critical questions:** none. The human approved the behavior choices below after the implementation review exposed lifecycle, provenance, notification, and state-isolation gaps.
- **Current candidate:** upstream remains clean at final local commit `a31db02889e408af06c87469ebe2b09f97399989` on `avalonia/opencode-1-18-11`. Parent merge commit `ba20ce971e61519406bd3662890efe42ffeb7a4b` integrates fetched `origin/dev` `29bec18accc96f3e983f6bb239c86f17f3fec2a5` while retaining that exact gitlink and both pins on `ai/sidecar-1-18-9-plan`; the final additive QA repair/ledger handoff commit is reported by the canonical receipt because a commit cannot record its own identity.
- **Generated/source outputs:** upstream commit `13de2bce1` includes generated `packages/core/schema.json`, `packages/core/src/database/migration.gen.ts`, `packages/core/src/database/schema.gen.ts`, `packages/client/src/generated/client.ts`, and `packages/sdk/js/src/v2/gen/{sdk.gen.ts,types.gen.ts}`; `0714d97d2` closes Basic-auth coverage; adjacent `10d6cfbbe` preserves Runner predecessor-settlement ordering; `980eaf0a9` adds exact assistant-parent completion and the single-successor provider repair; final `a31db0288` replaces that one-user move with complete accepted-user cohort ordering and deterministic plus HTTP proof. Frozen install, generated client/SDK drift, core migration drift, package typecheck, HTTP route exercise, and source build all passed.
- **Exact artifact:** forced source-workspace-cold linux-x64 build from committed parent candidate `2165cb461c26baeab45dfe2acd99a1d4a7a44049` produced `1.18.11-avalonia.dev` at `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode`, SHA-256 `026b2b00660e5644c33a8bc6c4c622050619881057c5ce2b8f1a0ab3f96deeb6`, mode 755, size 179,701,888 bytes. Detached authority is `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json`, SHA-256 `b61b1109bc048c3ea9670bfab2861222282db61bce976f3bba8938320f3b6619`, mode 600, size 231 bytes; app-local DebugHost staging contains the same executable and authority bytes. The integration changed no gitlink, upstream source, pin, or sidecar build input, so that forced artifact identity remains current; final helper routes revalidated and reused the exact app-local artifact rather than claiming a new forced build.
- **Deferred proof:** operator-owned Windows current-RID launch/package, managed-WSL lifecycle, and visual checks only. Publication remains unrequested and is not local QA work.
- **Review state:** the canonical QA generation 1/logical attempt 1 completion claim was disproved by final review on complete accepted-user cohort ordering. Coordinator-selected PATCH is repaired and fully reproven in logical attempt 2. Pre-merge external acceptance/review evidence applies only to the old candidate and does not accept the post-merge tree. This integration owner completed executable QA and gap review but does not self-certify an independent whole-candidate adversarial review. Counted completion-claim/review failures remain one; this owner did not increment the count.
- **Next transition:** optional independent whole-candidate adversarial review of the post-merge local candidate; publication, remote integration, protected-root sync, and cleanup remain separately unauthorized.

## Decisions for Review

- **none.** The decisions required to continue are approved and locked below.

## Blockers

- Planning blockers: **none**.
- Human decisions: **none**.
- Remaining local QA blockers: **none**.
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
- The retained worktree contains the completed broad parent Runtime upgrade atop that baseline. Upstream source review, generation, focused source proof, and clean local commits through final `a31db02889e408af06c87469ebe2b09f97399989` are complete; parent candidate `2165cb461c26baeab45dfe2acd99a1d4a7a44049`, fresh exact-artifact proof, reached risks, canonical fast, and all-slow validation passed.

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

- **Strategy hypothesis:** a clean v1.18.11-based port preserves current contracts with a target-native custom seam while retaining exact provenance, security, isolation, and lifecycle boundaries.
- **Selected causal signature:** physically latest terminal assistant mismatches the physically latest user → identify every user physically after that assistant's exact parent → preserve non-pending model history, then the predecessor assistant, then the complete pending user cohort in physical order → one existing successor provider request consumes the cohort without another owner, queue, retry, or fallback.
- **Earliest representative executable falsifier:** deterministic upstream persisted order `user1 → user2 → user3 → terminal assistant(parent=user1)` reached one successor provider request but initially produced tail `user2 → assistant1 → user3`. The selected same-mechanism repair then passed exact 1/1 with 11 assertions, yielding `assistant1 → user2 → user3` while retaining every marker message/part exactly once.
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

### 2026-08-04 latest-dev integration refresh

- Fetch and ancestry: fetched `origin/dev` is `29bec18accc96f3e983f6bb239c86f17f3fec2a5`; merge base with pre-merge task tip `d8a74454ff2bf7012ab51239d9dd2953e03175c4` is `c18e80b6bb413d243e25c654f3646c847e16d386`; neither tip contained the other before integration. Incoming commits were `5bb1e25d`, `d51b8afc`, `aa9a95df`, `4a9994ff`, `000e2864`, and `29bec18a`.
- Incoming mechanism inventory: selected-current-RID complete historical transcript page/exact-response parity; selected-current-RID complete global-event parity; retained managed/external bounds and malformed-event fail-closed behavior; metadata-only Runtime/control/Zellij diagnostics; provider-free selected-artifact proof; and two test-harness cleanup/proof repairs. Incoming `origin/dev` did not change `upstream/opencode`, pins, or upstream source.
- Non-working-tree analysis predicted exactly three content conflicts and no gitlink conflict. `docs/architecture/current-state.md` retained incoming parity/diagnostic truth with current source `a31db0288`; `OpenCodeRuntimeSessionSharedSidecarTests.cs` retained incoming parity tests plus the task's stricter unsupported-event fail-closed theory; `OpenCodeServerProcessLaunchTests.cs` retained the fully drained startup-health bookkeeping clear. No divergent product choice remained unclear.
- Parent integration commit `ba20ce971e61519406bd3662890efe42ffeb7a4b` records both parents and the unchanged `a31db0288` gitlink. Focused compilation passed with 0 warnings/errors; earliest historical-response plus live-event tests passed 2/2; transcript parity passed 10/10; live-event/protocol/diagnostics initially passed 9/10, then passed exact 1/1 and owning matrix 10/10 after aligning the privacy test with the locked unsupported-event terminal outcome; Zellij diagnostics/privacy passed 5/5.
- Committed identity/gitlink passed 2/2. Initial `Risk=RuntimeSidecar` passed 66/69 and exposed two incoming artifact tests whose manually acquired producer lease omitted the task's now-authoritative explicit private state root plus one nonrepeating staged-context timeout. Adding the same explicit private root to both producer/Runtime fixtures repaired process identity; all three exact tests passed 3/3 and final `Risk=RuntimeSidecar` passed 69/69. `Risk=RuntimeLifecycle` passed 12/12.
- Solution build passed with 0 warnings/errors. Initial canonical fast failed three integration-only tests after 2,511 passes and 8 expected skips: one reflection helper omitted the new selected-event-policy argument and one unsupported-sync assertion expected the superseded diagnostic shape. Exact repairs passed 3/3; final canonical fast passed 2,514 with 8 expected skips and 0 failures. Final all-slow passed 54/54 (Runtime 33; Controls 21).
- Artifact/provenance: gitlink/source/pins/build inputs remained unchanged, every sidecar-aware route reported the app-local linux-x64 artifact current, and live selected-artifact tests passed. The prior forced executable and detached-authority hashes therefore remain current; no new forced artifact or upstream source validation was required by this parent-only merge.
- Windows current-RID/package/UI/visual and `Risk=RuntimeWslLifecycle` were not run because they remain operator-owned outside WSL. No Windows interop, push, publication, remote integration, protected-root mutation, or cleanup was attempted.

- Prior parent focused evidence remains valid where the final candidate did not alter the mechanism: provisioning-disabled build passed with 0 warnings/errors; staged-terminal 5/5, observer/disposal/private-root/reconnect/publication 19/19, prompt/protocol/provider 99/99, reached-risk 3/3, and retained process/security 393/393 passed.
- Upstream logical-attempt-2 falsifier: initial exact run failed with one provider call and tail `user2 → assistant1 → user3`; the selected complete-cohort repair then passed exact 1/1 with 11 assertions in 2.87s. The two-follow-up HTTP proof passed 1/1 with 14 assertions and exactly three provider requests: title, delayed predecessor, and one successor containing both users in order. Final affected prompt/HTTP/Runner suites passed 93, skipped 1, failed 0 with 347 assertions in 48.73s.
- Tooling-route chronology: two initial nested-Bun invocations were blocked because the shell `PATH` did not expose Bun. The same operations subsequently passed through the already-installed WSL-native Bun path; no Windows interop, tool installation, or product change was used.
- Upstream source: `bun install --frozen-lockfile --ignore-scripts` passed with 2,429 installs/2,709 packages and no changes; `packages/opencode` typecheck passed in 7.10s after one test-only unknown-array correction; HTTP exercise passed coverage/auth/effect with 214 passed and 0 failed/skipped/missing/extra per mode in 2m10.80s; client generated drift passed in 0.78s, legacy SDK generation/drift in 5.26s, and core migration `--check` in 1.94s; exact-version current-target source build passed in 23.16s and linux-x64 plus linux-x64-baseline version smokes reported `1.18.11-avalonia.dev`.
- Parent pre-artifact: provisioning-disabled solution build passed with 0 warnings/errors in 22.48s. The pre-candidate committed-gitlink test correctly rejected the uncommitted gitlink while identity passed; after candidate `2165cb461c26baeab45dfe2acd99a1d4a7a44049` recorded final gitlink/pins, exact selected identity and committed gitlink passed 2/2 in 1.42s.
- Forced exact artifact: passed in 30.57s from final committed source, recorded as source-workspace-cold rather than dependency-cache-cold. linux-x64 executable SHA-256 is `026b2b00660e5644c33a8bc6c4c622050619881057c5ce2b8f1a0ab3f96deeb6`, mode 755, size 179,701,888 bytes; detached authority SHA-256 is `b61b1109bc048c3ea9670bfab2861222282db61bce976f3bba8938320f3b6619`, mode 600, size 231 bytes, and exactly identifies version/source/RID/hash. DebugHost app-local bytes match; selected checkout remained clean and aligned.
- Live artifact: new two-follow-up, existing single-follow-up, and existing session-runner smokes passed 3/3 in 1m30.83s; `Risk=RuntimeSidecar` passed 67/67 in 1m45.28s; combined `RuntimeLifecycle|RuntimeReconnect|BuildIntegration` passed 3/3 in 26.98s.
- Canonical fast: the first run passed 2,508 with 8 expected skips and failed one Zellij test during Avalonia.Headless initialization because another thread owned the render loop. The exact test passed 1/1, the containing project passed 327/327, and final fast passed 2,509 with 8 expected skips and 0 failures in 2m53.94s; no product or test-limit change was made.
- All-slow: final helper-driven all-slow passed 41, skipped 0, failed 0 in 3m32.88s (Runtime 20; Controls 21). The prior attempt-1 ledger's unnamed “runner artifact smoke” maps to the sole exact runner artifact test `CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider`, but no raw causal diagnostic was retained; exact runner, RuntimeSidecar, and all-slow proof passed on this candidate, leaving no current actionable reliability unknown and no invented historical cause.
- Windows current-RID launch/package, `Risk=RuntimeWslLifecycle`, and visual checks were **not run** because they are operator-owned outside WSL. No Windows interop was attempted.

### QA Finding Dispositions

- **Terminal assistant ownership:** verified and repaired. `SessionPrompt.runLoop` now exits only when the physically latest terminal assistant is the exact child of the physically latest user; a predecessor assistant persisted after its manual successor cannot falsely answer that successor.
- **Admitted P1 — complete accepted-user cohort:** verified and repaired in the same `SessionPrompt` mechanism. When a predecessor terminal assistant physically follows two or more accepted successor users, provider preparation moves every user physically after that assistant's exact parent as one stable cohort, preserving non-pending model-consumption history and ending in the latest user. Deterministic, direct HTTP, parent Runtime, and selected-artifact two-follow-up proof all passed without duplicate/lost marker content.
- **HTTP/manual admissions:** verified. Two direct `/prompt_async` admissions persist before the delayed predecessor settles and produce exactly title, predecessor, and one successor provider request with both users ordered after the predecessor assistant. Repeated Runtime active-follow-up acceptance is separately proven through optimistic reconciliation and distinct ids while the predecessor remains non-ready.
- **Compaction, staged context, and plugin boundary:** closed. Cohort membership uses `MessageV2.compareHydratedMessagePhysicalOrder` while preserving the existing compacted/model-consumption sequence for non-cohort history. Reordering occurs before `SessionStagedContext.prepare`, so claimed provider-only context remains immediately adjacent to its owning user. The intentionally mutable `experimental.chat.messages.transform` receives correct ordered input; no concrete controlled consumer requires post-transform enforcement, so no speculative override/fail-closed plugin branch was added.
- **Reached lifecycle/entry siblings:** closed. Command and summarize admissions share the same Runner successor and their persisted user carriers participate in the same physical cohort; shell remains exclusive, Task child Runner remains adjacent/unchanged, and cancellation, error, removal, close, disposal, no-reply, and manual precedence retain existing owners and focused/cumulative proof. No target-only provider/plugin behavior was promoted.
- **Rejected Runner redesign:** remains rejected. `10d6cfbbe` is retained as adjacent predecessor-settlement ordering, not credited as the terminal-ownership repair.
- **Rejected expansions:** no retry, polling, fallback, second queue/state owner, global FIFO, compatibility bridge, dynamic sidecar negotiation, official/ambient path, finite cohort cap, or target-only expansion was added.
- **Reduction Check:** coordinator disposition PATCH was followed; SUBTRACT and REIMPLEMENT remained rejected. Later failures were tooling-path/test-expectation or unrelated Avalonia.Headless initialization outcomes and did not change the causal signature or trigger another Reduction Check.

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
- [x] Commit clean upstream source/generation work as `13de2bce1`, Basic-auth proof as `0714d97d2`, adjacent Runner settlement as `10d6cfbbe`, single-successor assistant-parent/provider-order repair as `980eaf0a9`, and complete accepted-user cohort repair as final `a31db0288`; verify upstream clean at the final SHA.
- [x] Repair staged-prompt terminal receipt settlement and pass the earliest focused 5/5 parent regression set after two test-expectation corrections.
- [x] Complete QA generation, build/typecheck, focused and cumulative tests, exact current-RID artifact proof, docs/ledger reconciliation, and production repairs.
- [x] Create clean local upstream and parent handoff commits with one reconciled gitlink/version/SHA/artifact identity.
- [x] Record the attempt-1 canonical completion claim/final-review disproof as one counted failure and complete QA generation 1/logical attempt 2 without independently changing the count.
- [x] Reproduce admitted P1 with the three-user earliest falsifier, repair the complete cohort at the existing provider boundary, and close direct HTTP, Runtime, artifact, compaction, staged-context, plugin, lifecycle, and rejected-expansion siblings.
- [x] Reconcile the second final-review lanes: semantic/source review is clean; the identity/proof lane's sole bounded nested-Bun tooling-route chronology omission is repaired; one counted active-run failure remains and final whole-candidate re-review is next.
- [x] Fetch latest `origin/dev`, recompute both ancestry directions and the merge base, inventory all six incoming commits/mechanisms/files, and perform non-working-tree conflict/gitlink analysis before mutation.
- [x] Merge `origin/dev` `29bec18a` into the task branch, resolve all three content conflicts by preserving both mechanism owners, retain unchanged upstream/gitlink/pins, and create parent merge commit `ba20ce97`.
- [x] Repair the directly reached integrated test fixtures for unsupported-event diagnostics, selected-event reflection, and explicit private sidecar process identity without changing product ownership or adding an alternate path.
- [x] Pass earliest, incoming focused, identity/gitlink, exact-failure, `RuntimeSidecar`, `RuntimeLifecycle`, solution-build, canonical-fast, and all-slow proof on the integrated tree.
- [x] Reconcile this plan with the integration identities, conflict rationale, failure history, validation, unchanged artifact provenance, and honest post-merge review limitation.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed for | Current state | Bypass/decision | Status |
| --- | --- | --- | --- | --- | --- |
| Human behavior decisions | Product/architecture | Complete source implementation | Observer, notification, lifecycle, provenance, and state-root decisions are approved in Plan v2 | Implement the locked decisions without another planning cycle | Resolved |
| Consolidated source candidate | Implementation evidence | Source-completion handoff | Consolidated source review is complete; QA repaired the final staged-receipt defect and earliest 5/5 focused proof passed | Continue through committed parent and exact artifact; no second implementation owner | Resolved |
| Generated core schema and OpenAPI/SDK | Derived production output | Fresh database and typed protocol contracts | Generated core schema/migration, client, and SDK outputs are committed in clean upstream `13de2bce1`; final drift checks passed | Review canonical outputs; no hand edits | Resolved |
| Final target-based source and artifact | Implementation evidence | Exact source/build/runtime acceptance | Final clean upstream source is `a31db0288`; parent integration `ba20ce97` retains that gitlink/pins; the merge changed no sidecar build input, warm authority validation passed, and final live artifact proof passed 69/69 | No source/fake substitute for artifact proof | Resolved |
| Windows current-RID and managed-WSL live proof | Platform/operator | Corresponding platform/release claims | Not run from WSL; no corresponding claim made | Report `not run`; operator route only | Deferred claim boundary |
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
| QA generation 1 / logical attempt 1 | Fresh terminal ownership finding, deterministic/source/HTTP proof, exact artifact, parent cumulative validation, docs and local handoff | Covered, then disproved | PATCH repaired exact assistant ownership and one-successor provider ordering without Runner redesign; canonical completion claim was disproved by final review on multiple accepted successor users. One counted failure. |
| QA generation 1 / logical attempt 2 | Complete accepted-user cohort P1, all reached siblings, fresh source/artifact/cumulative proof, docs and local handoff | Covered | Selected PATCH now stably orders the complete accepted-user cohort at the existing provider boundary; no later result triggered Reduction Check or causal replanning. Complete candidate advanced to the second final-review lanes. |
| Second final-review lanes | Complete semantic/source review plus identity, provenance, artifact, proof, and handoff review | Semantic/source clean; identity/proof bounded omission repaired | No semantic or source gap remains. The identity/proof lane's sole nested-Bun tooling-route chronology omission is now recorded; one counted active-run failure remains, and final whole-candidate adversarial re-review is next. |
| Latest-dev integration refresh | Fetched ancestry/incoming inventory, non-working-tree conflict analysis, merged mechanisms, focused/live/cumulative proof, artifact identity, docs and local handoff | Covered by this QA owner | Parent merge `ba20ce97` preserves both selected parity features and the v1.18.11 sidecar/private-state/lifecycle candidate; all executable proof passed after bounded test-fixture repairs. No independent post-merge adversarial acceptance is claimed. |

## Implementation Handoff

- Planning worktree: `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan`.
- Planning branch/base: `ai/sidecar-1-18-9-plan` at `c18e80b6bb413d243e25c654f3646c847e16d386`; the retained workspace is reused despite its historical slug.
- Active plan: this v1.18.11 file; reconciled in the final additive docs/ledger handoff commit reported by the canonical receipt.
- Upstream implementation branch: local `avalonia/opencode-1-18-11`, clean at final local commit `a31db02889e408af06c87469ebe2b09f97399989` (`13de2bce1` source/generation, `0714d97d2` Basic-auth tests, `10d6cfbbe` adjacent Runner settlement, `980eaf0a9` single-successor assistant-parent/provider-order repair, and `a31db0288` complete accepted-user cohort repair).
- Exact target: `v1.18.11` / `012c2f57f976489d88bd4598a056b4bdcdd428ee`.
- Locked implementation instruction: preserve the completed consolidated source strategy; QA repairs only direct executable defects and does not introduce a second owner, fallback, replay, or polling path.
- Integrated parent candidate: merge commit `ba20ce971e61519406bd3662890efe42ffeb7a4b`; the final additive QA repair/ledger commit is reported externally to avoid impossible self-reference. Upstream remains clean at `a31db02889e408af06c87469ebe2b09f97399989` on `avalonia/opencode-1-18-11` and the parent records that exact gitlink.
- Current owner: local QA integration/handoff completion. Executable proof and the bounded repair/ledger pass are complete; no independent post-merge adversarial review is self-certified.
- Next action: retain the local worktree for optional independent post-merge review or a later explicitly authorized publication/`origin/dev` closeout. Remote integration, protected-root sync, cleanup, and operator-only platform proof remain separate.
