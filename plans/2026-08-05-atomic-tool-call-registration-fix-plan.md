# Atomic Tool-Call Registration Fix Plan

Date: 2026-08-05

## Status And Final Truth

Temporal role: **CURRENT_FINAL**.

A1-A10 product behavior and the atomic-plan artifact proof are complete. Initial atomic registration is committed at `353b5b278d0c8f66332478dd05f85b10c39f6eb2`, and additive upstream commit `ef0d4a3c709b22de11ef8b722e325227d17ff196` repairs the reached Task-admission sibling. Authorized publication then ran the mandatory upstream pre-push hook, which exposed stale selected-event SDK consumers in the upstream desktop/app graph. Direct upstream repair `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f` aligns those consumers and passes the complete 36-package typecheck plus 702 app unit tests. Fresh source-workspace-cold artifact provisioning, exact Task parity, `Risk=RuntimeSidecar`, canonical fast, serialized rebuild, and product hygiene proof passed for that atomic-plan identity. Repository selected source later advanced through permission-lifecycle commit `b3b75ad85bd72f47922da996184b27e46a02e531` to rejection-terminalization QA source `5d723a91685af30b276268a955576a9a37f39f99`; the current Plan v3 permission-lifecycle ledger owns integrated pin/artifact reproof. All executable hashes in this atomic chronology are therefore preceding-source evidence, not current selected-artifact authority. Coordinator acceptance, publication outcome, root sync, cleanup, Windows UI, and real-provider state are reported externally rather than pre-claimed here.

Planning confidence: high for the source race, ownership boundary, and downstream symptom chain; exact attribution of the captured Windows occurrence still lacks a sanitized event/part trace but is not required to reproduce and repair the deterministic race.

Scope saturation: current MVP scope is closed around one upstream `SessionProcessor` creation race, its existing `SessionTools` callers, persisted tool-part truth, selected-artifact integration, and the directly reached Runtime/Controls outcomes. No new UI, public API, persistence schema, polling, retry, or fallback path is authorized.

## Temporal Reading Guide

Temporal role: **CURRENT_FINAL**.

Every content section has one controlling temporal-role label. Subsections are split where a topic needs a different role; no unlabeled prose inherits a second role.

| Temporal role | Sections it controls | Reading rule |
| --- | --- | --- |
| `CURRENT_FINAL` | Status And Final Truth; Temporal Reading Guide; Final Producer Paths; Final End-To-End Mechanism And Ownership; Final Accepted Realization; Same-Mechanism Closure Inventory | Describes the final local tree and supported behavior. |
| `HISTORICAL_PRE_FIX` | Historical Pre-Fix Baseline And Root Cause | Describes only the inherited state before the repair. |
| `NORMATIVE_ACCEPTANCE` | Goal; Required Observable Behavior; Proof Boundary; Rejected Alternatives | Defines accepted outcomes and boundaries, not chronology. |
| `HISTORICAL_INSTRUCTION` | Historical Initial Selected Strategy; Historical Falsifier Specification | Records instructions or design choices as they stood before implementation. |
| `COMPLETED_CHRONOLOGY` | Strategy And Failure History; Implementation And QA Chronology; Completed Implementation Sequence; Flat Done Ledger | Records completed work in past tense. |
| `VALIDATION_EVIDENCE` | Historical Falsifier Result; Completed Product Validation; Validation Evidence; Artifact Identity Chronology | Records observed proof and exact outcomes. |
| `MANUAL_CURRENT` | Decisions for Review; Blockers; Optional Operator-Owned Windows Checkpoint; Manual Blocker And Bypass Ledger; Local Handoff | Describes present manual, external, or handoff state. |
| `FUTURE_EXCLUDED` | Expansion Options | Records explicitly excluded possible later work. |

Final atomic-mechanism truth comes from upstream source `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`, stamped version `1.18.13-avalonia.dev`, its recorded `linux-x64` artifact evidence, and the `CURRENT_FINAL` sections below. Current repository selected-source/artifact authority is additive descendant `5d723a91685af30b276268a955576a9a37f39f99` and the permission-lifecycle Plan v3 ledger. Historical identities, pre-fix mechanics, instructions, and candidates never override either scoped source of truth.

## Decisions for Review

Temporal role: **MANUAL_CURRENT**.

- none.

## Blockers

Temporal role: **MANUAL_CURRENT**.

- none for implementation, WSL-owned deterministic/source/artifact validation, or local handoff.
- A sanitized capture from the reported Windows run is unavailable. It would confirm whether that occurrence used this exact interleaving rather than another malformed producer sequence, but source history proved the race existed and the deterministic falsifier established the repair.
- Windows-native Zellij visual confirmation is operator-owned and will be reported `not run` unless separately performed; it is not a local implementation blocker.

## Goal

Temporal role: **NORMATIVE_ACCEPTANCE**.

Ensure concurrent stream observation and tool execute-before registration for one logical tool call create exactly one durable OpenCode tool part, so that part alone transitions through `Pending`/`Running` to `Completed` or `Error`, cleanup can always settle it, completed child aggregation can publish the correct `↳ N toolcalls` summary, and Runtime does not remain in `Using tools` because of an unreachable orphan Pending row.

## Historical Pre-Fix Baseline And Root Cause

Temporal role: **HISTORICAL_PRE_FIX**.

- Parent comparison authority began at merge-base `29bec18accc96f3e983f6bb239c86f17f3fec2a5`; `125021dbde61ac69221ac40ac545f3954ceff034` was the inherited pre-fix parent baseline.
- The merge-base selected sidecar was `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`; `e01919439dd1dc9098363ca7e1740c2150fc6f94` was the inherited pre-fix selected-sidecar baseline.
- The race predated the parent branch. Pre-baseline commit `7e9b8598822094a95313fbb4bd2c5f1f808daa79` added execute-before `registerToolCall(...)` use over the pre-existing check-then-create mechanism.
- The two legitimate producers were streamed tool-call facts from `upstream/opencode/packages/opencode/src/session/llm/ai-sdk.ts` and execute-before `registerToolCall(...)` from `upstream/opencode/packages/opencode/src/session/tools.ts`.
- In that inherited baseline, both paths entered `SessionProcessor.ensureToolCall(...)`; its missing-entry path awaited durable `session.updatePart(...)` before it published `ctx.toolcalls[callID]`. Two callers could both observe absence, create different `PartID`s for the same assistant message/call, and overwrite the in-memory map entry.
- Settlement and cleanup visited only the surviving map entry. The overwritten durable part could remain `Pending` even when its sibling reached `Completed`.
- Runtime retained the persisted source rows and treated any Pending/Running row as active, so the orphan produced stale `Using tools`.
- Completed child aggregation rejected two distinct parts for one `{ messageId, callId }` as `call-conflict`. That private failure produced no final count receipt, so Controls omitted `↳ N toolcalls`.
- Commit `125021dbde61ac69221ac40ac545f3954ceff034` provided defensive presentation containment only: it prevented duplicate block identities from crashing Controls while preserving source order and data. It was not the producer repair.

## Final Producer Paths

Temporal role: **CURRENT_FINAL**.

Final source preserves both legitimate producers: AI SDK/provider streaming publishes tool-call facts, and `SessionTools.resolve(...)` registers the call before plugin/tool execution so metadata and progress have a durable target. Both paths now converge on the processor-owned per-call slot described below.

## Required Observable Behavior

Temporal role: **NORMATIVE_ACCEPTANCE**.

| ID | Acceptance |
| --- | --- |
| A1 | Concurrent stream and execute-before registration for the same assistant-message/call identity return the same durable tool part; exactly one part is persisted. |
| A2 | The single part reaches `Running`, then the real terminal `Completed` or `Error` state. Normal cleanup leaves no Pending/Running sibling for that call. |
| A3 | Concurrent registration for different call identities remains parallel. The repair must not serialize all tools, all calls in a session, or different sessions. |
| A4 | Same-call callers share one creation outcome. A failed or cancelled creation leaves no published half-entry or poisoned permanent claim; a later authorized retry can make one fresh creation attempt. |
| A5 | Existing late `providerExecuted` enrichment and subsequent title/input/metadata/progress updates apply to the one shared part without losing richer facts. |
| A6 | A same-call conflicting tool-name claim is not guessed, duplicated, or silently retargeted; it fails closed through the processor's existing error path. |
| A7 | Existing retry, interruption, abort, permission/question, MCP resource, ordinary registry tool, and provider-executed settlement paths retain one reachable map-owned part and existing terminal semantics. |
| A8 | The selected custom sidecar's persisted child transcript contains one tool part per logical call in the deterministic collision scenario. |
| A9 | OpenCodeAvalonia Runtime reaches `Ready` after the terminal child turn, and the completed parent Task receives the exact unique call count rather than no summary or an inflated count. |
| A10 | Runtime's `call-conflict` validation, source-row preservation, status derivation, Controls duplicate-safe rendering, existing Task grammar, focus/expansion behavior, and accessibility surfaces remain unchanged. |
| A11 | Selected source gitlink, Runtime pin, SidecarEnsure pin, stamped dev version, current-RID artifact provenance, and documentation all agree on the final upstream repair commit before local handoff. |

## Final End-To-End Mechanism And Ownership

Temporal role: **CURRENT_FINAL**.

1. **Provider/adapter producer:** AI SDK/provider streaming supplies one logical call identity and stream lifecycle. No provider-specific alias or fallback is added for this race.
2. **Tool execution producer:** `SessionTools.resolve(...)` registers the call before plugin/tool execution so execution metadata has a durable target. All existing registration sites remain on this path.
3. **Atomic source-of-truth owner:** `SessionProcessor` owns one in-flight or created durable part per assistant-message/call identity. It publishes the slot synchronously before any effectful persistence gap, shares its creation result among same-call callers, and retires an exact failed pre-commit slot or a settled slot under its defined lifecycle.
4. **Persistence owner:** `Session.updatePart(...)` persists one part identity whose state is updated in place. The final realization uses no database migration or second reconciliation store.
5. **Settlement owner:** normal result, error, interruption, retry, and cleanup operate on that one map-owned part; no orphan scan or terminal deduplication fallback is added.
6. **Runtime consumer:** Runtime continues to parse and retain persisted rows, derive active status, and reject conflicting identities. It does not repair producer corruption or deduplicate transcript data.
7. **Controls consumer:** Controls keeps its one-row/two-line Task presentation and duplicate-safe crash containment. This repair made no visible chrome or affordance change.
8. **Proof owner:** upstream deterministic collision tests proved atomic creation and distinct-call parallelism; selected-artifact Runtime proof demonstrated that the committed gitlink contains the repair and yields terminal status plus the correct count.

## Historical Initial Selected Strategy

Temporal role: **HISTORICAL_INSTRUCTION**.

The initial strategy proposed one `SessionProcessor`-local, per-call single-flight creation owner around `ensureToolCall(...)`:

1. It would atomically claim the missing call identity before awaiting durable creation.
2. Concurrent same-call callers would await or reuse the claimed creation result.
3. Different call identities would remain independent and concurrently creatable.
4. Exactly one created part would enter the existing tool-call state used by update, result, error, and cleanup.
5. Existing allowed late provider-executed enrichment would merge onto that part.
6. Creation failure or cancellation would settle every waiter consistently and remove only that failed claim so a later valid attempt was not poisoned.
7. Contradictory same-call tool names would fail closed rather than create a second part or select by arrival order.

At that stage, the exact Effect synchronization primitive and internal state representation were undecided. They are no longer undecided: the final accepted realization uses the `ToolCallSlot`, Deferred, and per-slot semaphore mechanism documented in the next section.

## Final Accepted Realization

Temporal role: **CURRENT_FINAL**.

- The final realization is one private `ToolCallSlot` per call ID with synchronously published ownership, shared `created`/`done` Deferreds, one per-slot semaphore, lifecycle state, durable coordinates, authoritative/provisional tool-name facts, and monotonic `providerExecuted` enrichment.
- It refines the initial creation-only claim into one processor-private lifecycle owner per call identity. It synchronously owns creation, admitted facts, every same-call read/modify/write, terminal settlement, and cleanup behind an independent semaphore while distinct identities remain parallel.
- Creation is uninterruptibly masked through durable publication; waiters remain interruptible. A pre-commit failure retires only the exact slot, settles all waiters with the same failure, and permits a later ordinary attempt. A successful slot remains reachable through terminal settlement until cleanup fences and removes it.
- All same-call full-part reads/writes, Running transition, progress, result/error, abort, and cleanup serialize through the slot. Distinct call IDs own distinct semaphores; no session/global lock, retry, polling, fallback, or downstream deduplication exists in the repair.
- Streamed `tool-input-*` names are provisional because AI SDK repair can redirect an unknown provider tool to the authoritative `invalid` execution target. Execute-before registration and final `tool-call` names remain authoritative; contradictory authoritative names fail closed.
- Live Task prompt ops validate the bound assistant session/message, run the existing child-session/prompt/parent-part transaction under the call slot, return the exact persisted parent part, and update slot coordinates before later title/metadata/progress/terminal writes. The legacy subtask path keeps one narrow local owner adapter because it creates its Task part outside a live processor.

## Strategy And Failure History

Temporal role: **COMPLETED_CHRONOLOGY**.

- Implementation strategy generation 1 initially used a split creation-only claim. One canonical source completion claim was disproved because post-commit interruption and concurrent stale full-part writes remained reachable.
- The coordinator-triggered Reduction Check selected reimplementation of only the affected ownership mechanism from the stable baseline, producing the final `ToolCallSlot` realization above.
- Exact selected-artifact Task parity later reached one omitted same-mechanism writer: transactional Task admission had updated the processor-owned parent part directly. The triggered Reduction Check retained the then-current slot strategy and admitted one internal `Handle.admitToolCall`/`TaskPromptOps.admitToolCall` handoff. No second owner, public API, alternate transaction, retry, polling, fallback, or global lock was added.
- QA strategy generation 1 attempt 1 made one counted A11 documentation completion-claim/review failure by presenting inherited pre-fix identities as current.
- QA strategy generation 1 attempt 2 made a second counted A11 documentation completion-claim/review failure: its phrase-level mechanical checks passed, but semantic review found equivalent present-tense pre-fix mechanics, historical instructions, and mixed temporal ownership.
- Authorized root-cause investigation barrier 1 found that the active plan lacked an explicit temporal source of truth. It authorized QA strategy generation 2 with within-generation failure count reset to zero, lifetime history preserved, and a statement-level temporal-role inventory as authority. No human decision or blocker remained.

## Implementation And QA Chronology

Temporal role: **COMPLETED_CHRONOLOGY**.

1. The inherited processor candidate was inspected in full with the actual `SessionProcessor`, `SessionTools`, AI SDK adapter, persistence, Runtime, and Controls consumers.
2. The deterministic same-call barrier was added against actual processor/session persistence. A reversible processor-only stash restored baseline `e01919439dd1dc9098363ca7e1740c2150fc6f94`; the test failed with two persisted rows, then the exact inherited candidate was restored by verified patch digest and the test passed with one row/shared part ID. The adjacent different-ID test observed both creations enter independently.
3. Focused QA added creation-failure sharing/retry, post-commit creator interruption, joiner cancellation, callback-defect semaphore release, authoritative conflict, missing durable part, provider-executed/provisional-name reconciliation, terminal metadata merge, and existing cleanup/error coverage.
4. Owning prompt tests exposed one real regression: AI SDK's intentional `invalid` repair target conflicted with provisional streamed input name `first`. The source was repaired by treating every `tool-input-*` name as provisional until execute-before or final `tool-call` authority. Both exact continuation failures then passed.
5. Upstream source and tests were formatted, package typecheck passed, processor tests passed 25/25, and the serialized owning selection passed 139 with one expected skip. Later broad reruns exposed unrelated timing/shared-fixture failures; each exact failed test passed on immediate rerun, and the complete serialized owning selection became the accepted broad upstream proof.
6. Upstream commit `353b5b278d0c8f66332478dd05f85b10c39f6eb2` (`fix(opencode): make tool registration atomic`) was created cleanly on `avalonia/opencode-1-18-13`; publication was not requested.
7. Exact selected-artifact Task parity then reached a same-mechanism sibling: the Task admission transaction rewrote the processor-owned parent part outside the slot gate. The coordinator-triggered Reduction Check selected patching the then-current strategy with one internal gate-bound admission callback; subtraction and reimplementation were rejected.
8. Additive upstream commit `ef0d4a3c709b22de11ef8b722e325227d17ff196` (`fix(opencode): gate task admission by tool call`) bound live Task prompt ops to the active processor handle, executed the existing child-session/prompt/parent-part transaction under that call's slot, adopted the exact persisted part coordinates, preserved authoritative Task input, and added callback-failure/coordinate-handoff plus Task transaction proof.
9. The transferred test seam initially failed typecheck because `MessageV2.get(...)` leaked `NotFoundError` and `Database.Service`. The repaired helper captures the actual test database, closes `NotFound` as a defect, and requires one exact persisted Task part before admission. Typecheck then passed; two Task error-string expectations failed and passed exact reruns after the pre-existing fail-closed text was retained.
10. The additive six-file owning selection first failed one timing/shared-fixture case (`prompt submitted during an active run is included in the next LLM input`, one observed LLM call instead of two). Its exact rerun passed 1/1 without source mutation, then the complete six-file selection passed 192 with two expected skips. This failed-then-passed result is retained rather than dismissed.
11. Parent provisional commit `99a89ecb6e5791cbf67312717686794c047ce6e4` (`chore: select atomic tool sidecar`) recorded the initial upstream commit. Additive parent realignment commit `e932413c7bb8d359f04bcee78f57ae056a6f8784` (`chore: select task admission sidecar`) recorded final upstream `ef0d4a3c709b22de11ef8b722e325227d17ff196`, both operational pins, and the selected-source docs updated in that phase.
12. Fresh source-workspace-cold provisioning produced the final `linux-x64` app-local/override artifact for `1.18.13-avalonia.dev`: executable SHA-256 `0f1385177d0d3a4d019bc93362de5aa627f0cfdf31fd66682c5c5270920fc230`, size `180766848`, mode `755`. The detached authority and app-local stamp both identify final upstream/gitlink `ef0d4a3c709b22de11ef8b722e325227d17ff196`.
13. Exact selected-artifact Task parity passed through persisted-row assertions for fresh and resumed calls: one unique terminal row per logical call, terminal Runtime `Ready`, visible running/final Controls summary, exact one-tool count per invocation, and no stale active sibling. The unchanged Runtime `call-conflict` guard passed separately; `Risk=RuntimeSidecar` passed 70/70.
14. Final parent regression passed: SidecarEnsure-focused 350 with one Windows-only skip, resolver/gitlink identity 10/10, canonical fast 2,531 with eight expected skips, and serialized solution rebuild with zero warnings/errors. Implementation generation 1 retains one counted completion-claim/review disproof from the earlier creation-only realization.
15. QA strategy generation 1 attempt 1 ended with one counted completion-claim/review failure: its canonical receipt claimed all documentation current, while complete review disproved only A11 because the baseline bullets still called inherited pre-fix parent `125021dbde61ac69221ac40ac545f3954ceff034` and selected sidecar `e01919439dd1dc9098363ca7e1740c2150fc6f94` the current candidates.
16. QA strategy generation 1 attempt 2 made phrase-level corrections, labeled the inherited identities historically, recorded parent `fc24465d468f6c2069e2b3d4a02e9bffc962d621` as final before that correction, retained final upstream/gitlink `ef0d4a3c709b22de11ef8b722e325227d17ff196`, and qualified slot ownership as processor-backed while preserving the legacy no-live-processor subtask adapter. Its mechanical docs checks passed, but complete semantic review found remaining present-tense pre-fix mechanics and pending-looking historical instructions; that canonical completion claim was disproved and counted as QA documentation failure 2.
17. Authorized root-cause investigation barrier 1 inventoried the whole plan and found temporal-role mixing as the root cause. It rejected another phrase-replacement list and authorized generation 2's section-level temporal source of truth, statement classification, final-source agreement review, and additive docs-only commit.
18. QA strategy generation 2 attempt 1 restructured every plan section under exactly one temporal role, converted historical mechanics and instructions to past tense, reclassified the earlier version-lock evidence, and preserved the accepted final realization, exact proof, artifact chronology, ledgers, failure counts, and local-only state. Product source, tests, pins, gitlink, version, RID, and artifact remained unchanged, so product build/tests/provisioning were not applicable and were not rerun.
19. Authorized publication first failed before the hook because Bun was absent from the hook's non-interactive `PATH`. With `$HOME/.bun/bin` explicitly available, the mandatory hook ran and failed the complete monorepo typecheck on three stale generated-SDK consumer shapes. Upstream commit `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f` directly aligned the selected session-error type, generated global-event call signature, and directory-less global-event narrowing. Desktop-focused typecheck, the complete 36-package typecheck, and 702 app unit tests then passed without bypassing the hook.
20. Parent commit `6228f660` recorded repaired upstream gitlink `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`, both operational pins, and current selected-source documentation before artifact construction. The forced exact-source route then produced a fresh `linux-x64` artifact and detached authority for that commit. Exact Task parity passed 1/1, `Risk=RuntimeSidecar` passed 70/70, canonical fast passed 2,531 with eight expected skips, and the serialized solution build passed with zero warnings/errors.

## Rejected Alternatives

Temporal role: **NORMATIVE_ACCEPTANCE**.

| Alternative | Disposition | Reason |
| --- | --- | --- |
| Remove stream registration | Reject | Loses immediate persisted/UI lifecycle ownership and changes provider stream behavior. |
| Remove execute-before registration | Reject | Tool/plugin metadata can run without a durable part owner and recreates the ordering gap that registration was added to close. |
| Add a global processor/session lock | Reject | Correctness needs only same-call coalescing; global serialization unnecessarily harms parallel tools. |
| Add a database uniqueness constraint/migration as the primary fix | Reject | The race and waiter ownership are processor-local; a constraint alone turns it into an exception and does not return one shared part to both callers. |
| Deduplicate in Runtime or Controls | Reject | Hides producer corruption, weakens source fidelity, and leaves persisted state, cleanup, status, aggregation, diagnostics, and other consumers inconsistent. |
| Make child aggregation ignore `call-conflict` | Reject | Would guess which part is authoritative and could publish a false count. |
| Poll/refresh/retry after stale `Using tools` | Reject | Adds a second correctness path instead of repairing durable creation. |
| Remove the Controls duplicate-safe crash guard | Reject | Defensive rendering remains necessary for malformed/external/historical inputs even after the supported producer is repaired. |

## Historical Falsifier Specification

Temporal role: **HISTORICAL_INSTRUCTION**.

Before pin, Runtime, broad edge-case, documentation, or artifact expansion, the plan required one deterministic upstream processor test in `upstream/opencode/packages/opencode/test/session/processor-effect.test.ts`, the narrow processor test owner selected at that time:

1. It would drive one AI SDK streamed `tool-call(C)` and the matching execute-before `registerToolCall(C)` into the same `SessionProcessor`.
2. It would use a deterministic barrier at the creation boundary so both producers overlapped, without timing, sleep, provider nondeterminism, or an LLM.
3. It would release both, complete the tool, and let processor cleanup finish.
4. It would assert exactly one persisted tool part for `{ assistantMessageId, C }`, one stable part id across status updates, terminal status, and zero Pending/Running siblings.

The inherited pre-fix baseline predicted that two durable parts were possible under the forced overlap. The instruction required stopping and reopening the causal assumption if that baseline did not fail before the repair rather than adding synchronization or downstream work.

The adjacent specification also required two different call identities to overlap and establish that both creations could enter independently before either was released, without introducing or asserting a wall-clock performance threshold.

## Historical Falsifier Result

Temporal role: **VALIDATION_EVIDENCE**.

The deterministic barrier demonstrated the inherited pre-fix defect with two persisted rows. Against the repaired source it passed with one row and one shared part ID, while the adjacent different-ID proof observed both creations enter independently. This was the earliest representative focused proof and permitted the remaining lifecycle and artifact proof to proceed.

## Completed Implementation Sequence

Temporal role: **COMPLETED_CHRONOLOGY**.

### Phase 1 — Upstream focused falsifier completed

The affected tests were:

- `upstream/opencode/packages/opencode/test/session/processor-effect.test.ts`
- its existing local fixture/helper seam needed to coordinate the two producers without duplicating processor logic

Completed work:

1. The forced same-call dual-producer collision test was added and failed against inherited pre-fix source with duplicate durable creation.
2. The distinct-call overlap test was added to lock non-global serialization.
3. The proof reused actual `SessionProcessor` and persistence behavior rather than reproducing `ensureToolCall` logic in a mock test.

### Phase 2 — Upstream atomic creation repair completed

The affected source was:

- `upstream/opencode/packages/opencode/src/session/processor.ts`
- the existing callers and the directly reached Task admission handoff under `upstream/opencode/packages/opencode/src/session/`, while ownership remained in `SessionProcessor`

Completed work:

1. The processor gained the per-call slot, shared creation outcome, and lifecycle owner.
2. Existing `registerToolCall`, streamed `tool-input-*`/`tool-call`, update, complete, fail, and cleanup callers converged on that owner.
3. Provider-executed enrichment and richer state updates were preserved.
4. Failure/cancellation retirement was implemented so no waiter hung and no partial map/slot survived a pre-commit failure.
5. Contradictory authoritative same-call identity facts failed closed.
6. Different calls remained independent, with no new cap, timeout, queue, retry, or global lock.
7. Focused collision, distinct-call, ordinary completion, cleanup/interruption, retry, and tool-suite sibling proof preceded broader upstream validation.

### Phase 3 — Parent integration and exact pin alignment completed

After clean focused upstream proof:

1. The upstream repair was committed on the retained local `avalonia/opencode-1-18-13` lineage.
2. The parent gitlink recorded the exact commit.
3. Both operational pins were updated:
   - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
   - `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`
4. Selected-source documentation moved from historical `e01919439dd1dc9098363ca7e1740c2150fc6f94` to final `ef0d4a3c709b22de11ef8b722e325227d17ff196`; stamped version `1.18.13-avalonia.dev` remained unchanged.
5. Controlled pin/gitlink/provenance tests and stale exact-SHA fixtures were updated.
6. A local parent commit was created before SidecarEnsure provisioning; publication was not required for local proof.

### Phase 4 — Downstream proof without workaround completed

The reached parent tests/docs were:

- selected custom-sidecar task parity coverage in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`
- focused resolver/SidecarEnsure identity tests
- `docs/architecture/current-state.md`
- selected-source policy/reference documents reached by the pin change
- this plan's validation and artifact ledger during implementation/QA

Completed work:

1. The existing deterministic selected-artifact Task route asserted one persisted/normalized child tool row per logical call, terminal `Ready`, no stale Pending/Running row, and the exact final count.
2. Runtime `call-conflict` rejection and Controls source-preserving rendering were preserved without C# production repair logic.
3. The exact committed selected source was force-built and staged, then exercised through production Runtime.
4. Current-state truth was updated to identify atomic tool registration as upstream ownership and the C# crash guard as retained defensive containment.

## Same-Mechanism Closure Inventory

Temporal role: **CURRENT_FINAL**.

- ordinary registry tools registered at `SessionTools.resolve(...)`
- MCP resource list/list-template/read wrappers that call `registerToolCall(...)`
- provider-executed tool enrichment arriving after initial creation
- parallel same-turn tools with distinct call identities
- tool result success and tool error settlement
- permission/question rejection and tool interruption
- processor retry and final cleanup of still-active calls
- same-call contradictory tool-name input
- Task admission transaction for child session, child prompt, and processor-owned parent Task part
- Task child transcript aggregation and active status projection
- top-level and nested/monitor Controls rendering of the resulting persisted rows

Structurally similar prompt, reasoning, text, compaction, todo, and Task-parent provenance mechanisms are excluded because they do not share the dual-producer tool-part creation race.

## Proof Boundary

Temporal role: **NORMATIVE_ACCEPTANCE**.

Source tests and fake-server tests are supplemental. They do not replace current-RID exact selected-artifact proof. Validation outcomes use only `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`.

## Completed Product Validation

Temporal role: **VALIDATION_EVIDENCE**.

1. **Focused upstream falsifier and repair:** the exact processor collision test ran, followed by its distinct-call and directly reached completion/cleanup/retry siblings from `upstream/opencode/packages/opencode`.
2. **Upstream package validation:** the owning session/processor/tool selection and package typecheck/build route passed.
3. **Parent pin/identity proof:** focused resolver, SidecarEnsure, gitlink, stamp, and source-identity tests passed.
4. **Exact selected-source provisioning:** after upstream and parent commits, the repository's forced source-workspace-cold SidecarEnsure route ran.
5. **Selected-artifact behavior:** the exact deterministic custom-sidecar Task parity test and `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` passed.
6. **Parent regression:** `bash scripts/run-fast-tests.sh` passed.
7. **Build:** the serialized solution rebuild passed with zero warnings and zero errors.
8. **Hygiene:** parent/submodule status, final gitlink and both pins, conflict markers, `git diff --check`, selected-source wording, generated/provenance artifacts, and absence of credentials/raw local data were reviewed.

## Optional Operator-Owned Windows Checkpoint

Temporal role: **MANUAL_CURRENT**.

An operator may reproduce the three-tool Scout scenario and confirm three terminal rows, `↳ 3 toolcalls`, and child `Ready`. This optional Windows-native checkpoint is `not run`; WSL agents do not invoke Windows interop, and the checkpoint does not block the accepted automated product proof or local docs handoff.

## Validation Evidence

Temporal role: **VALIDATION_EVIDENCE**.

| Command/check | Outcome |
| --- | --- |
| Baseline same-call deterministic falsifier | `failed` as expected: 1 test, expected one persisted part, received two. |
| Final-source same-call plus distinct-call proof | `passed`: 2/2. |
| Focused lifecycle/failure/cancellation/conflict/provider matrix | `passed`: 9/9 before final consolidation. |
| `bun test test/session/processor-effect.test.ts` | `passed`: 25/25, 125 assertions. |
| `bun typecheck` from `upstream/opencode/packages/opencode` | `passed`. |
| Serialized processor/snapshot/prompt/LLM/Task owner selection | `passed`: 139 passed, 1 expected skip, 0 failed. |
| Later broad snapshot race timeout | `failed`, then exact rerun `passed` 1/1; no source mutation was required. |
| Later broad prompt continuation regressions | `failed` 2/2 before the provisional-name repair, then exact reruns `passed` 1/1 each. |
| Later broad manual-successor timeout | `failed`, then exact rerun `passed` 1/1; no source mutation was required. |
| Later prompt-owner queued-loop shared-count failure | `failed`, then exact rerun `passed` 1/1; no source mutation was required. |
| Changed-file upstream lint | `passed` with zero errors; retained warnings are pre-existing assertions/unused locals and one pre-existing generic annotation in the owning files. |
| Transferred additive `bun typecheck` | `failed` at `test/tool/task.test.ts(139,3)` because the stub leaked `NotFoundError`/`Database.Service`; the first local invocation was `blocked` because Bun was absent from non-interactive `PATH`; with `$HOME/.bun/bin` selected, one contextual-inference follow-up failed, then the final command `PATH="$HOME/.bun/bin:$PATH" bun typecheck` passed. |
| Additive exact Task error cases | Initial `bun test test/tool/task.test.ts` was `failed`: 22 passed, 2 failed because the fail-closed error string drifted. Exact mismatched and duplicate cases each passed 1/1 after retaining the established string; final Task file passed 24/24 with 84 assertions. |
| Additive processor Task-admission proof | `passed`: exact new admission/coordinate-handoff/callback-failure case 1/1; final processor file 26/26 with 130 assertions. |
| Final serialized upstream owning selection | First additive run `failed`: 191 passed, 2 skipped, 1 failed (`prompt submitted during an active run...` observed one LLM call); exact rerun passed 1/1 in 2.93s; final six-file run passed 192, skipped 2, failed 0, 698 assertions in 72.07s. |
| Final changed-file upstream lint | `passed`: 0 errors, 24 pre-existing warnings. |
| Final upstream package build | `passed` with Bun on `PATH`; linux-x64 smoke passed and all configured targets built. Earlier initial route failure from missing Bun on `PATH` remains historical failed-then-passed evidence. |
| Parent SidecarEnsure focus | `passed`: 350 passed, 1 Windows-only skip, 0 failed in 15s. |
| Parent resolver/gitlink identity focus | `passed`: 10/10 in 68ms. |
| Forced exact-source provisioning | `passed`: documented `dotnet run ... --force` route; source-workspace-cold with retained dependency caches; command emitted no duration. |
| Exact selected-artifact Task parity | `passed`: 1/1 in 7s through the sidecar-aware helper; reached persisted uniqueness/terminal assertions, Runtime `Ready`, running/final summary, and exact count. Two provisional-artifact attempts had previously failed before these assertions with `HasSummary=false`; the final identity supersedes that artifact. |
| Exact Runtime call-conflict guard | `passed`: 1/1 in 43ms. |
| `Risk=RuntimeSidecar` | `passed`: 70/70 in 1m44s for the Runtime test project. |
| Canonical fast suite | `passed`: 2,531 passed, 8 expected skips, 0 failed. The helper emitted per-project durations but no aggregate duration. |
| Serialized solution rebuild | `passed`: 0 warnings, 0 errors in 35.06s. |
| QA strategy generation 1 attempt 2 docs-only correction | `failed`: its complete Markdown diff review, `git diff --check`, conflict-marker scan, and targeted exact-SHA wording scans passed, but comprehensive semantic review found equivalent present-tense pre-fix mechanics and pending-looking historical instructions. This was counted QA documentation failure 2. |
| Investigation barrier 1 | `passed`: comprehensive root-cause review identified mixed temporal ownership, rejected another reported-phrase replacement list, and authorized generation 2's statement-level inventory. |
| QA strategy generation 2 attempt 1 temporal-currentness repair | `passed`: every plan section has exactly one role, full-plan and decision semantic review agrees with final source/current docs, historical version-lock evidence is reclassified, docs hygiene checks pass, and the additive containing commit records the repair. Product build/tests/artifact provisioning are `not applicable` because only Markdown changed and the final product tree, pins, gitlink, version/RID, and artifact remain unchanged. |
| First authorized upstream push attempt | `failed` before validation because Bun was absent from the hook's non-interactive `PATH`; no ref was published. |
| Mandatory upstream pre-push typecheck after selecting Bun | `failed`: the upstream desktop/app graph exposed three stale selected-event SDK consumer shapes; no ref was published. |
| Upstream desktop-focused typecheck after direct repair | `passed`. |
| Complete upstream `bun turbo typecheck` | `passed`: 30/30 executed tasks across the 36-package scope. |
| Upstream app unit tests | `passed`: 702/702, 2,008 assertions. |
| Final repaired-source forced provisioning | `passed`: source-workspace-cold with retained dependency caches against committed gitlink/pins `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`. |
| Final repaired-source exact Task parity | `passed`: 1/1 in 7s through the sidecar-aware helper. |
| Final repaired-source `Risk=RuntimeSidecar` | `passed`: 70/70 in 1m44s. |
| Final repaired-source canonical fast suite | `passed`: 2,531 passed, 8 expected skips, 0 failed. |
| Final repaired-source serialized solution build | `passed`: 0 warnings, 0 errors in 4.23s. |

## Artifact Identity Chronology

Temporal role: **VALIDATION_EVIDENCE**.

| Identity | Source/gitlink | Version/RID | Executable SHA-256 | Size/mode | Status |
| --- | --- | --- | --- | --- | --- |
| Provisional initial atomic artifact | `353b5b278d0c8f66332478dd05f85b10c39f6eb2` | `1.18.13-avalonia.dev` / `linux-x64` | `0583c1e97a1a7b74b4d47a9d707129bff79625b6d24c768a8bc9bdc332f05a32` | `180766848` / `755` | historical only; stale after additive upstream commit |
| Task-admission artifact | `ef0d4a3c709b22de11ef8b722e325227d17ff196` | `1.18.13-avalonia.dev` / `linux-x64` | `0f1385177d0d3a4d019bc93362de5aa627f0cfdf31fd66682c5c5270920fc230` | `180766848` / `755` | historical only; superseded by the publication-gate SDK consumer repair |
| Final atomic-plan artifact | `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f` | `1.18.13-avalonia.dev` / `linux-x64` | `2795da5132f2c6ed26475f85d24517f8a8040ee3e6148068e30749e7bf309e57` | `180783232` / `755` | accepted for the atomic plan; historical for current selected-source artifact authority after additive `b3b75ad8` |

Historical task-admission validation-artifact manifest, anchored by this plan for parent realignment commit `e932413c7bb8d359f04bcee78f57ae056a6f8784` and source/gitlink `ef0d4a3c709b22de11ef8b722e325227d17ff196`:

| Snapshot path | SHA-256 | Size/mode/kind | Provenance and intended status |
| --- | --- | --- | --- |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | `0f1385177d0d3a4d019bc93362de5aa627f0cfdf31fd66682c5c5270920fc230` | `180766848` / `755` / regular file | source-workspace-cold final executable; ignored validation artifact, not a release payload or commit input |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | `83b5bb656a2ff51c4d780ec8f9c1a543bf61501c2354b3f4fe7e5f9086082394` | `2546` / `600` / regular file | final app-local provenance stamp for the same selected source/version/RID/executable hash; ignored validation artifact |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | `cc5c018d90d167f5d6d39bbaeed510b0649b3cbc017772853b167072ecbfd993` | `231` / `600` / regular file | detached final authority receipt for the same selected source/version/RID/executable hash; ignored validation artifact |

Final ignored validation-artifact manifest for source/gitlink/pins `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`:

| Snapshot path | SHA-256 | Size/mode/kind | Provenance and intended status |
| --- | --- | --- | --- |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | `2795da5132f2c6ed26475f85d24517f8a8040ee3e6148068e30749e7bf309e57` | `180783232` / `755` / regular file | source-workspace-cold final executable; ignored validation artifact, not a release payload or commit input |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | `cbeee681a85751db12e629daa15c23381d22f6f0f79732cdf7cd90d223d8aaed` | `2546` / `600` / regular file | final app-local provenance stamp for the same selected source/version/RID/executable hash; ignored validation artifact |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | `7948e982b9ea2be724f5427f87144c8cf3bbddd5efa011e64935b995e115ea1d` | `231` / `600` / regular file | detached final authority receipt for the same selected source/version/RID/executable hash; ignored validation artifact |

## Flat Done Ledger

Temporal role: **COMPLETED_CHRONOLOGY**.

- [x] Add and run the deterministic same-call collision falsifier against the inherited pre-fix upstream baseline, then prove the final source passes it.
- [x] Add distinct-call overlap proof that rejects global serialization.
- [x] Implement one per-call claim/shared creation outcome in `SessionProcessor`.
- [x] Preserve registration, enrichment, completion, error, retry, interruption, and cleanup siblings.
- [x] Add failure/cancellation and contradictory-name proof.
- [x] Pass focused and owning upstream tests/typecheck/build.
- [x] Commit clean initial and additive upstream repairs on the retained `avalonia/opencode-1-18-13` lineage.
- [x] Update parent gitlink, Runtime pin, SidecarEnsure pin, controlled fixtures, and selected-source docs.
- [x] Create provisional and additive realignment parent commits before artifact provisioning.
- [x] Force-provision the exact committed current-RID sidecar and record source-workspace-cold provenance.
- [x] Prove one-row terminal child behavior and exact count through the selected artifact and production Runtime.
- [x] Pass `Risk=RuntimeSidecar`, canonical fast, serialized rebuild, and final hygiene.
- [x] Update this plan with exact commands, outcomes, provisional/final artifact identities, commit chronology, failure history, and remaining manual status.
- [x] Create the final local parent handoff commit without performing publication.
- [x] Record QA strategy generation 1 attempts 1 and 2 as two counted documentation failures and preserve implementation generation 1's one counted source-strategy failure.
- [x] Record investigation barrier 1's root cause and selected generation-2 route.
- [x] Complete a statement/section temporal-role inventory with every plan section assigned exactly one of the eight roles.
- [x] Semantically compare final source and directly reached current docs for slot ownership, Task admission, legacy adapter, identity, and publication agreement.
- [x] Reclassify the version-lock decision's earlier published-parent and real-provider evidence as historical only.
- [x] Pass docs-only diff, conflict-marker, targeted stale-wording/SHA, scope, and clean-state hygiene without rerunning unchanged product proof.
- [x] Record the generation-2 temporal-currentness repair in its additive containing local docs commit.
- [x] Run the mandatory upstream pre-push hook without bypass; retain both failed attempts and repair the reached selected-event SDK consumer mismatch directly.
- [x] Commit upstream repair `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`, advance the parent gitlink and both operational pins, and update current selected-source documentation.
- [x] Force-build and identify the exact repaired-source artifact, then rerun exact Task parity, `Risk=RuntimeSidecar`, canonical fast, serialized build, docs, and hygiene proof.

## Manual Blocker And Bypass Ledger

Temporal role: **MANUAL_CURRENT**.

| Item | Current status | Required handling |
| --- | --- | --- |
| Sanitized failing Windows trace | unavailable; not a repair blocker | Do not read/copy credentials, prompts, arguments, outputs, paths, or personal data. If exact occurrence attribution is requested later, capture only stable opaque equality/order tokens, event source, part/call identity relation, status transition, and acquisition classification. |
| Real provider/LLM invocation | not required | Deterministic source and selected-artifact fixtures are authoritative. Do not spend model calls or use an LLM judge to validate behavior. |
| Windows-native Zellij visual check | not run | Optional operator checkpoint after automated closure; WSL agents must not invoke Windows interop. It does not block this scoped WSL completion. |
| Publication state at local handoff | complete local product/artifact and generation-2 docs handoff state | Upstream source, parent integration, artifact proof, generation-2 docs repair, validation evidence, and local commits were complete without publication. Coordinator acceptance and any later authorized closeout outcome are recorded externally. |
| Fallback/bypass | none authorized | Do not deduplicate downstream, weaken `call-conflict`, poll, retry, refresh, or suppress Pending rows to claim success. |

## Expansion Options

Temporal role: **FUTURE_EXCLUDED**.

- A bounded opaque producer diagnostic could be added later if deterministic proof passes but Windows occurrence attribution remains important. It is not part of the current fix and must not expose tool names, prompts, arguments, outputs, raw identifiers, provider/account data, paths, or credentials.
- Broader upstream cleanup of tool lifecycle architecture is out of scope. Revisit only if new evidence directly disproves slot ownership or reaches another controlled same-part writer; the final focused, artifact, risk, and regression proof does not provide that evidence.

## Local Handoff

Temporal role: **MANUAL_CURRENT**.

At the local handoff recorded by this plan, the complete upstream-plus-parent product/artifact unit and the generation-2 documentation repair were committed in `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan` on parent branch `ai/sidecar-1-18-9-plan`, with upstream branch `avalonia/opencode-1-18-13`. Coordinator acceptance, any independent review result, and any later authorized closeout outcome are recorded externally rather than pre-claimed in this plan. The additive containing parent commit identity and exact base-to-final delta are reported in the QA receipt because a commit cannot record its own hash.
