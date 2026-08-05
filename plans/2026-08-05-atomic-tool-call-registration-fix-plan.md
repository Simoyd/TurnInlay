# Atomic Tool-Call Registration Fix Plan

Date: 2026-08-05

Status: QA complete locally after an additive docs-only correction. Initial atomic registration is committed at `353b5b278d0c8f66332478dd05f85b10c39f6eb2`; the reached Task-admission sibling is repaired by additive upstream commit `ef0d4a3c709b22de11ef8b722e325227d17ff196`, and parent realignment commit `e932413c7bb8d359f04bcee78f57ae056a6f8784` records that exact gitlink and both pins. Parent commit `fc24465d468f6c2069e2b3d4a02e9bffc962d621` is the final product/artifact candidate before this documentation correction; the correction's containing commit is reported in its QA receipt because a commit cannot record its own identity. Fresh source-workspace-cold artifact provisioning, exact Task parity, `Risk=RuntimeSidecar`, canonical fast, serialized rebuild, and product hygiene proof remain current; QA attempt 2 corrects and validates documentation only. Publication, merge, root sync, cleanup, Windows UI, and real-provider invocation were not requested and were not performed.

Planning confidence: high for the source race, ownership boundary, and downstream symptom chain; exact attribution of the captured Windows occurrence still lacks a sanitized event/part trace but is not required to reproduce and repair the deterministic race.

Scope saturation: current MVP scope is closed around one upstream `SessionProcessor` creation race, its existing `SessionTools` callers, persisted tool-part truth, selected-artifact integration, and the directly reached Runtime/Controls outcomes. No new UI, public API, persistence schema, polling, retry, or fallback path is authorized.

## Decisions for Review

- none. The accepted realization refines the initial creation-only claim into one processor-private `ToolCallSlot` lifecycle owner per call identity. It synchronously owns creation, admitted facts, every same-call read/modify/write, terminal settlement, and cleanup behind an independent semaphore while distinct identities remain parallel.

## Blockers

- none for implementation, WSL-owned deterministic/source/artifact validation, or local handoff.
- A sanitized capture from the reported Windows run is unavailable. It would confirm whether that occurrence used this exact interleaving rather than another malformed producer sequence, but source history proves the race exists and the deterministic falsifier below can establish the repair.
- Windows-native Zellij visual confirmation is operator-owned and will be reported `not run` unless separately performed; it is not a local implementation blocker.

## Goal

Ensure concurrent stream observation and tool execute-before registration for one logical tool call create exactly one durable OpenCode tool part, so that part alone transitions through `Pending`/`Running` to `Completed` or `Error`, cleanup can always settle it, completed child aggregation can publish the correct `↳ N toolcalls` summary, and Runtime does not remain in `Using tools` because of an unreachable orphan Pending row.

## Baseline And Root Cause

- Parent comparison authority begins at merge-base `29bec18accc96f3e983f6bb239c86f17f3fec2a5`; `125021dbde61ac69221ac40ac545f3954ceff034` is the inherited pre-fix parent baseline, while `fc24465d468f6c2069e2b3d4a02e9bffc962d621` is the final product/artifact candidate before this docs-only correction.
- The merge-base selected sidecar was `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`; `e01919439dd1dc9098363ca7e1740c2150fc6f94` is the inherited pre-fix selected-sidecar baseline, while final selected upstream/gitlink remains `ef0d4a3c709b22de11ef8b722e325227d17ff196`.
- The race predates the parent branch. Pre-baseline commit `7e9b8598822094a95313fbb4bd2c5f1f808daa79` added execute-before `registerToolCall(...)` use over the pre-existing check-then-create mechanism; current source preserves both legitimate producers.
- `upstream/opencode/packages/opencode/src/session/llm/ai-sdk.ts` publishes streamed tool-call facts. `upstream/opencode/packages/opencode/src/session/tools.ts` independently calls `registerToolCall(...)` before plugin/tool execution so metadata and progress have a durable owner.
- Both paths enter `SessionProcessor.ensureToolCall(...)`. Its current missing-entry path awaits durable `session.updatePart(...)` before publishing `ctx.toolcalls[callID]`. Two callers can therefore both observe absence, create different `PartID`s for the same assistant message/call, and overwrite the in-memory map entry.
- Settlement and cleanup visit only the surviving map entry. The overwritten durable part can remain `Pending` even when its sibling reaches `Completed`.
- Runtime correctly retains persisted source rows and treats any Pending/Running row as active. The orphan therefore produces stale `Using tools`.
- Completed child aggregation correctly rejects two distinct parts for one `{ messageId, callId }` as `call-conflict`. That private failure produces no final count receipt, so Controls correctly omits `↳ N toolcalls`.
- Commit `125021dbde61ac69221ac40ac545f3954ceff034` is defensive presentation containment only: it prevents duplicate block identities from crashing Controls while preserving source order and data. It must remain; it is not the producer repair.

## Required Observable Behavior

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

## End-To-End Mechanism And Ownership

1. **Provider/adapter producer:** AI SDK/provider streaming supplies one logical call identity and stream lifecycle. No provider-specific alias or fallback is added for this race.
2. **Tool execution producer:** `SessionTools.resolve(...)` registers the call before plugin/tool execution so execution metadata has a durable target. All existing registration sites remain on this path.
3. **Atomic source-of-truth owner:** `SessionProcessor` owns one in-flight or created durable part per assistant-message/call identity. It must publish the creation claim before any effectful persistence gap, share its result among same-call callers, and retire the claim only under defined success/failure/settlement behavior.
4. **Persistence owner:** `Session.updatePart(...)` persists one part identity whose state is updated in place. No database migration or second reconciliation store is needed.
5. **Settlement owner:** normal result, error, interruption, retry, and cleanup operate on that one map-owned part; no orphan scan or terminal deduplication fallback is added.
6. **Runtime consumer:** Runtime continues to parse and retain persisted rows, derive active status, and reject conflicting identities. It does not repair producer corruption or deduplicate transcript data.
7. **Controls consumer:** Controls keeps the current one-row/two-line Task presentation and duplicate-safe crash containment. No visible chrome or affordance changes are planned.
8. **Proof owner:** upstream deterministic collision tests prove atomic creation and distinct-call parallelism; selected-artifact Runtime proof demonstrates the committed gitlink contains the repair and yields terminal status plus the correct count.

## Selected Strategy

Introduce one `SessionProcessor`-local, per-call single-flight creation owner around `ensureToolCall(...)`:

1. Atomically claim the missing call identity before awaiting durable creation.
2. Let concurrent same-call callers await/reuse the claimed creation result.
3. Keep different call identities independent and concurrently creatable.
4. Publish exactly one created part into the existing tool-call state used by update, result, error, and cleanup.
5. Merge the existing allowed late provider-executed enrichment onto that part.
6. On creation failure/cancellation, settle every waiter consistently and remove only that failed claim so a later valid attempt is not poisoned.
7. Reject contradictory same-call tool names rather than creating a second part or selecting by arrival order.

The exact Effect synchronization primitive and internal state representation remain implementation choices. The locked semantics are per-call claim-before-await, shared outcome, distinct-call parallelism, and one durable part.

### Accepted Realization Refinement And Strategy History

- Implementation strategy generation 1 initially used a split creation-only claim. One canonical source completion claim was disproved because post-commit interruption and concurrent stale full-part writes remained reachable.
- The coordinator-triggered Reduction Check selected reimplementation of only the affected ownership mechanism from the stable baseline. The accepted realization is one private `ToolCallSlot` per call ID with synchronously published ownership, shared `created`/`done` Deferreds, one per-slot semaphore, lifecycle state, durable coordinates, authoritative/provisional tool-name facts, and monotonic `providerExecuted` enrichment.
- Creation is uninterruptibly masked through durable publication; waiters remain interruptible. A pre-commit failure retires only the exact slot, settles all waiters with the same failure, and permits a later ordinary attempt. A successful slot remains reachable through terminal settlement until cleanup fences and removes it.
- All same-call full-part reads/writes, Running transition, progress, result/error, abort, and cleanup serialize through the slot. Distinct call IDs own distinct semaphores; no session/global lock, retry, polling, fallback, or downstream deduplication was added.
- Streamed `tool-input-*` names are provisional because AI SDK repair can redirect an unknown provider tool to the authoritative `invalid` execution target. Execute-before registration and final `tool-call` names remain authoritative; contradictory authoritative names fail closed.
- Exact selected-artifact Task parity reached one omitted same-mechanism writer: transactional Task admission updated the processor-owned parent part directly. The triggered Reduction Check retained the slot strategy and admitted one internal `Handle.admitToolCall`/`TaskPromptOps.admitToolCall` handoff. Live prompt ops validate the bound assistant session/message, run the existing child-session/prompt/parent-part transaction under the call slot, return the exact persisted parent part, and update slot coordinates before later title/metadata/progress/terminal writes. The legacy subtask path keeps one narrow local owner adapter because it creates its Task part outside a live processor. No second owner, public API, alternate transaction, retry, polling, fallback, or global lock was added.

## Implementation And QA Chronology

1. The inherited processor candidate was inspected in full with the actual `SessionProcessor`, `SessionTools`, AI SDK adapter, persistence, Runtime, and Controls consumers.
2. The deterministic same-call barrier was added against actual processor/session persistence. A reversible processor-only stash restored baseline `e01919439dd1dc9098363ca7e1740c2150fc6f94`; the test failed with two persisted rows, then the exact inherited candidate was restored by verified patch digest and the test passed with one row/shared part ID. The adjacent different-ID test observed both creations enter independently.
3. Focused QA added creation-failure sharing/retry, post-commit creator interruption, joiner cancellation, callback-defect semaphore release, authoritative conflict, missing durable part, provider-executed/provisional-name reconciliation, terminal metadata merge, and existing cleanup/error coverage.
4. Owning prompt tests exposed one real regression: AI SDK's intentional `invalid` repair target conflicted with provisional streamed input name `first`. The source was repaired by treating every `tool-input-*` name as provisional until execute-before or final `tool-call` authority. Both exact continuation failures then passed.
5. Upstream source and tests were formatted, package typecheck passed, processor tests passed 25/25, and the serialized owning selection passed 139 with one expected skip. Later broad reruns exposed unrelated timing/shared-fixture failures; each exact failed test passed on immediate rerun, and the previously complete serialized owning selection remains the current broad upstream proof.
6. Upstream commit `353b5b278d0c8f66332478dd05f85b10c39f6eb2` (`fix(opencode): make tool registration atomic`) was created cleanly on `avalonia/opencode-1-18-13`; publication was not requested.
7. Exact selected-artifact Task parity then reached a same-mechanism sibling: the Task admission transaction rewrote the processor-owned parent part outside the slot gate. The coordinator-triggered Reduction Check selected patching the current strategy with one internal gate-bound admission callback; subtraction and reimplementation were rejected.
8. Additive upstream commit `ef0d4a3c709b22de11ef8b722e325227d17ff196` (`fix(opencode): gate task admission by tool call`) binds live Task prompt ops to the active processor handle, executes the existing child-session/prompt/parent-part transaction under that call's slot, adopts the exact persisted part coordinates, preserves authoritative Task input, and adds callback-failure/coordinate-handoff plus Task transaction proof.
9. The transferred test seam initially failed typecheck because `MessageV2.get(...)` leaked `NotFoundError` and `Database.Service`. The repaired helper captures the actual test database, closes `NotFound` as a defect, and requires one exact persisted Task part before admission. Typecheck then passed; two Task error-string expectations failed and passed exact reruns after the pre-existing fail-closed text was retained.
10. The additive six-file owning selection first failed one timing/shared-fixture case (`prompt submitted during an active run is included in the next LLM input`, one observed LLM call instead of two). Its exact rerun passed 1/1 without source mutation, then the complete six-file selection passed 192 with two expected skips. This failed-then-passed result is retained rather than dismissed.
11. Parent provisional commit `99a89ecb6e5791cbf67312717686794c047ce6e4` (`chore: select atomic tool sidecar`) recorded the initial upstream commit. Additive parent realignment commit `e932413c7bb8d359f04bcee78f57ae056a6f8784` (`chore: select task admission sidecar`) records final upstream `ef0d4a3c709b22de11ef8b722e325227d17ff196`, both operational pins, and current selected-source docs.
12. Fresh source-workspace-cold provisioning produced the final `linux-x64` app-local/override artifact for `1.18.13-avalonia.dev`: executable SHA-256 `0f1385177d0d3a4d019bc93362de5aa627f0cfdf31fd66682c5c5270920fc230`, size `180766848`, mode `755`. The detached authority and app-local stamp both identify final upstream/gitlink `ef0d4a3c709b22de11ef8b722e325227d17ff196`.
13. Exact selected-artifact Task parity passed through persisted-row assertions for fresh and resumed calls: one unique terminal row per logical call, terminal Runtime `Ready`, visible running/final Controls summary, exact one-tool count per invocation, and no stale active sibling. The unchanged Runtime `call-conflict` guard passed separately; `Risk=RuntimeSidecar` passed 70/70.
14. Final parent regression passed: SidecarEnsure-focused 350 with one Windows-only skip, resolver/gitlink identity 10/10, canonical fast 2,531 with eight expected skips, and serialized solution rebuild with zero warnings/errors. Implementation generation 1 retains one counted completion-claim/review disproof from the earlier creation-only realization.
15. QA strategy generation 1 attempt 1 ended with one counted completion-claim/review failure: its canonical receipt claimed all documentation current, while complete review disproved only A11 because the baseline bullets still called inherited pre-fix parent `125021dbde61ac69221ac40ac545f3954ceff034` and selected sidecar `e01919439dd1dc9098363ca7e1740c2150fc6f94` the current candidates.
16. QA strategy generation 1 attempt 2 is the docs-only correction: it labels those inherited identities historically, records parent `fc24465d468f6c2069e2b3d4a02e9bffc962d621` as final before the correction, retains final upstream/gitlink `ef0d4a3c709b22de11ef8b722e325227d17ff196`, and qualifies slot ownership as processor-backed while preserving the legacy no-live-processor subtask adapter. Product source, tests, pins, gitlink, version, RID, and artifact remain unchanged, so product build/tests/provisioning are not applicable and were not rerun.

## Rejected Alternatives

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

## Earliest Falsifying Proof

Before pin, Runtime, broad edge-case, documentation, or artifact expansion, add one deterministic upstream processor test in `upstream/opencode/packages/opencode/test/session/processor-effect.test.ts` (or the narrow existing processor test owner selected by current test structure):

1. Drive one AI SDK streamed `tool-call(C)` and the matching execute-before `registerToolCall(C)` into the same `SessionProcessor`.
2. Use a deterministic barrier at the creation boundary so both producers overlap; do not depend on timing, sleep, provider nondeterminism, or an LLM.
3. Release both, complete the tool, and let processor cleanup finish.
4. Assert exactly one persisted tool part for `{ assistantMessageId, C }`, one stable part id across status updates, terminal status, and zero Pending/Running siblings.

Current code predicts two durable parts are possible under the forced overlap. If this test does not fail before the repair, stop and re-open the causal assumption rather than adding synchronization or downstream work.

A directly adjacent proof must also gate performance semantics: force two different call identities to overlap and establish that both creations can enter independently before either is released. Do not introduce or assert a wall-clock performance threshold.

## Implementation Sequence

### Phase 1 — Upstream focused falsifier

Affected tests:

- `upstream/opencode/packages/opencode/test/session/processor-effect.test.ts`
- existing local test fixture/helper files only if the current processor test owner cannot deterministically coordinate the two producers without duplication

Work:

1. Add the forced same-call dual-producer collision test and prove it fails on current source for duplicate durable creation or orphan Pending state.
2. Add the distinct-call overlap test to lock non-global serialization.
3. Reuse actual `SessionProcessor`, persistence, AI SDK tool execution wrapper, and `SessionTools` registration path; do not reproduce `ensureToolCall` logic in a mock test.

### Phase 2 — Upstream atomic creation repair

Affected source:

- `upstream/opencode/packages/opencode/src/session/processor.ts`
- `upstream/opencode/packages/opencode/src/session/tools.ts` only if caller contract typing or contradictory-name propagation must be clarified; do not move ownership out of `SessionProcessor`

Work:

1. Implement the per-call creation claim and shared outcome in the processor.
2. Keep the existing `registerToolCall`, streamed `tool-input-*`/`tool-call`, update, complete, fail, and cleanup callers on one owner.
3. Preserve provider-executed enrichment and richer state updates.
4. Define failure/cancellation retirement so no waiter hangs and no partial map/claim survives.
5. Fail closed on contradictory same-call identity facts.
6. Keep different calls fully independent; add no new cap, timeout, queue, retry, or global lock.
7. Run the focused collision, distinct-call, ordinary completion, cleanup/interruption, retry, and tool-suite siblings before broader upstream validation.

### Phase 3 — Parent integration and exact pin alignment

After clean focused upstream proof:

1. Commit the upstream repair on the retained local `avalonia/opencode-1-18-13` lineage.
2. Record that exact commit in the parent gitlink.
3. Update both operational pins:
   - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
   - `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`
4. Update all current selected-source documentation that names `e01919439dd1dc9098363ca7e1740c2150fc6f94`; retain stamped version `1.18.13-avalonia.dev` unless implementation evidence reaches a version contract requiring otherwise.
5. Update controlled pin/gitlink/provenance tests and stale exact-SHA fixtures.
6. Create a local parent candidate before SidecarEnsure provisioning; lack of publication is not a local blocker.

### Phase 4 — Downstream proof without workaround

Affected parent tests/docs, as reached:

- selected custom-sidecar task parity coverage in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`
- focused resolver/SidecarEnsure identity tests
- `docs/architecture/current-state.md`
- selected-source policy/reference documents reached by the pin change
- this plan's validation and artifact ledger during implementation/QA

Work:

1. Extend the existing deterministic selected-artifact Task route only as needed to assert one persisted/normalized child tool row per logical call, terminal `Ready`, no stale Pending/Running row, and the exact final count.
2. Preserve Runtime `call-conflict` rejection and Controls source-preserving rendering; do not add C# production repair logic.
3. Force-build and stage the exact committed selected source, then run the selected-artifact route through production Runtime.
4. Update current-state truth to identify atomic tool registration as upstream ownership and the C# crash guard as retained defensive containment.

## Same-Mechanism Sibling Inventory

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

## Validation Plan

Report every command as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`.

1. **Focused upstream falsifier and repair:** run the exact processor collision test, then its distinct-call and directly reached completion/cleanup/retry siblings from `upstream/opencode/packages/opencode`.
2. **Upstream package validation:** run the owning session/processor/tool test selection and package typecheck/build route required by upstream authority.
3. **Parent pin/identity proof:** run focused resolver, SidecarEnsure, gitlink, stamp, and source-identity tests.
4. **Exact selected-source provisioning:** after upstream and parent candidate commits, run the repository's forced source-workspace-cold SidecarEnsure command from `docs/playbooks/test-selection.md`.
5. **Selected-artifact behavior:** run the exact deterministic custom-sidecar Task parity test and `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`.
6. **Parent regression:** run `bash scripts/run-fast-tests.sh`.
7. **Build:** run a serialized solution build/rebuild appropriate to final touched files and require zero warnings/errors.
8. **Hygiene:** verify parent/submodule status, final gitlink and both pins, conflict markers, `git diff --check`, selected-source stale SHA wording, generated/provenance artifacts, and absence of credentials/raw local data.
9. **Windows UI:** operator may reproduce the three-tool Scout scenario and confirm three terminal rows, `↳ 3 toolcalls`, and child `Ready`; report `not run` unless actually performed.

Source tests and fake-server tests are supplemental. They do not replace current-RID exact selected-artifact proof.

### Current Validation Evidence

| Command/check | Outcome |
| --- | --- |
| Baseline same-call deterministic falsifier | `failed` as expected: 1 test, expected one persisted part, received two. |
| Candidate same-call plus distinct-call proof | `passed`: 2/2. |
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
| QA attempt 2 docs-only correction | `passed`: complete Markdown diff review, `git diff --check`, conflict-marker scan, and targeted current/historical SHA wording scans; product build/tests/artifact provisioning are `not applicable` because only Markdown changed and the final product tree, pins, gitlink, version/RID, and artifact remain unchanged. |

### Artifact Identity Chronology

| Identity | Source/gitlink | Version/RID | Executable SHA-256 | Size/mode | Status |
| --- | --- | --- | --- | --- | --- |
| Provisional initial atomic artifact | `353b5b278d0c8f66332478dd05f85b10c39f6eb2` | `1.18.13-avalonia.dev` / `linux-x64` | `0583c1e97a1a7b74b4d47a9d707129bff79625b6d24c768a8bc9bdc332f05a32` | `180766848` / `755` | historical only; stale after additive upstream commit |
| Final selected artifact | `ef0d4a3c709b22de11ef8b722e325227d17ff196` | `1.18.13-avalonia.dev` / `linux-x64` | `0f1385177d0d3a4d019bc93362de5aa627f0cfdf31fd66682c5c5270920fc230` | `180766848` / `755` | accepted local app-local/override proof with detached authority |

Final ignored validation-artifact manifest, anchored by this plan for parent candidate `e932413c7bb8d359f04bcee78f57ae056a6f8784` and source/gitlink `ef0d4a3c709b22de11ef8b722e325227d17ff196`:

| Snapshot path | SHA-256 | Size/mode/kind | Provenance and intended status |
| --- | --- | --- | --- |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | `0f1385177d0d3a4d019bc93362de5aa627f0cfdf31fd66682c5c5270920fc230` | `180766848` / `755` / regular file | source-workspace-cold final executable; ignored validation artifact, not a release payload or commit input |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | `83b5bb656a2ff51c4d780ec8f9c1a543bf61501c2354b3f4fe7e5f9086082394` | `2546` / `600` / regular file | final app-local provenance stamp for the same selected source/version/RID/executable hash; ignored validation artifact |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | `cc5c018d90d167f5d6d39bbaeed510b0649b3cbc017772853b167072ecbfd993` | `231` / `600` / regular file | detached final authority receipt for the same selected source/version/RID/executable hash; ignored validation artifact |

## Flat Done Ledger

- [x] Add and run the deterministic same-call collision falsifier against the current upstream source.
- [x] Add distinct-call overlap proof that rejects global serialization.
- [x] Implement one per-call claim/shared creation outcome in `SessionProcessor`.
- [x] Preserve registration, enrichment, completion, error, retry, interruption, and cleanup siblings.
- [x] Add failure/cancellation and contradictory-name proof.
- [x] Pass focused and owning upstream tests/typecheck/build.
- [x] Commit clean initial and additive upstream repairs on the retained `avalonia/opencode-1-18-13` lineage.
- [x] Update parent gitlink, Runtime pin, SidecarEnsure pin, controlled fixtures, and selected-source docs.
- [x] Create provisional and additive realignment parent candidates before artifact provisioning.
- [x] Force-provision the exact committed current-RID sidecar and record source-workspace-cold provenance.
- [x] Prove one-row terminal child behavior and exact count through the selected artifact and production Runtime.
- [x] Pass `Risk=RuntimeSidecar`, canonical fast, serialized rebuild, and final hygiene.
- [x] Update this plan with exact commands, outcomes, provisional/final artifact identities, commit chronology, failure history, and remaining manual status.
- [x] Create the final local parent handoff commit; publication remains deferred until explicitly authorized.
- [x] Correct the inherited baseline/current-candidate wording, record the counted QA attempt 1 documentation failure, and complete QA attempt 2 as a docs-only correction.
- [x] Qualify current slot ownership as processor-backed while retaining the narrow legacy no-live-processor subtask adapter.
- [x] Pass docs-only diff, conflict-marker, targeted stale-wording/SHA, scope, and clean-state hygiene without rerunning unchanged product proof.

## Manual Blocker And Bypass Ledger

| Item | Current status | Required handling |
| --- | --- | --- |
| Sanitized failing Windows trace | unavailable; not a repair blocker | Do not read/copy credentials, prompts, arguments, outputs, paths, or personal data. If exact occurrence attribution is requested later, capture only stable opaque equality/order tokens, event source, part/call identity relation, status transition, and acquisition classification. |
| Real provider/LLM invocation | not required | Deterministic source and selected-artifact fixtures are authoritative. Do not spend model calls or use an LLM judge to validate behavior. |
| Windows-native Zellij visual check | not run | Optional operator checkpoint after automated closure; WSL agents must not invoke Windows interop. It does not block this scoped WSL completion. |
| Local-only upstream commit/gitlink | complete local handoff state | Upstream source, parent integration, artifact proof, docs, validation, and local commits are complete without publication. Retain the worktree until authorized closeout. |
| Fallback/bypass | none authorized | Do not deduplicate downstream, weaken `call-conflict`, poll, retry, refresh, or suppress Pending rows to claim success. |

## Expansion Options

- A bounded opaque producer diagnostic could be added later if deterministic proof passes but Windows occurrence attribution remains important. It is not part of the current fix and must not expose tool names, prompts, arguments, outputs, raw identifiers, provider/account data, paths, or credentials.
- Broader upstream cleanup of tool lifecycle architecture is out of scope. Revisit only if new evidence directly disproves slot ownership or reaches another controlled same-part writer; the final focused, artifact, risk, and regression proof does not provide that evidence.

## Local Handoff

The complete local upstream-plus-parent unit is retained in `/home/operator/source/repos/worktrees/sidecar-1-18-9-plan` on parent branch `ai/sidecar-1-18-9-plan` with upstream branch `avalonia/opencode-1-18-13`. Publication, merge to `origin/dev`, protected-root sync, and cleanup require a later explicit closeout instruction. The final containing parent commit identity and exact base-to-final delta are reported in the QA receipt because a commit cannot record its own hash.
