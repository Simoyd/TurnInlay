# Stuck Read Permission Lifecycle — Simplified Repair And Rejection Terminalization Plan

Date: 2026-08-04

Status: **Plan v3 PUBLISHED TO `origin/dev`; CLEANUP UNBLOCKED — focused upstream, Runtime, exact-source, selected-sidecar, solution build, canonical fast, RuntimeSidecar, and RuntimeLifecycle proof pass at upstream `5d723a91685af30b276268a955576a9a37f39f99`; final comprehensive review admitted one Runtime operator-freshness race, and targeted remediation review verified the direct repair with no remaining P0/P1. The selected upstream commit is published on its task-scoped branch and parent `origin/dev` contains the validated candidate. The operator explicitly dispositioned the obsolete local 1.16 branch, and every remaining local upstream branch is freshly proven recoverable. Completed Plan v2 evidence is preserved below as historical where superseded.**

Planning confidence: **high** for the selected terminalization repair and its proof route; **medium-low** for the separately observed post-Stop child-task abort, which is deferred until this repair is implemented and retested.

## Decisions for Review

- **None.** Use the existing assistant finish value `stop` when and only when rejection makes `SessionProcessor` deliberately stop through `ctx.blocked`. Commit that finish through the processor's existing final message update after tool cleanup. Preserve Runtime's generic nonterminal treatment of ordinary `finish:"tool-calls"` continuations and preserve `experimental.continue_loop_on_deny=true`.

## Blockers

- **None for planning or implementing the terminalization repair.** Exact attribution of the later post-Stop child-task abort remains evidence-blocked without an incident trace or post-repair reproduction, but that uncertainty is outside this follow-up's acceptance set.

## Follow-up User Outcome

After one of several concurrent permission requests is rejected, all reached requests may retain their intended terminal Error outcomes, but the run must become terminal and Runtime must return to Ready without requiring Stop. A later same-session prompt must be admitted normally. The work does not attempt to repair the separately observed child-task abort unless it reproduces after this terminalization change.

## Follow-up Constraints And Scope

### In scope

- The upstream processor boundary that turns Permission/Question rejection into a blocked stop while persisting the assistant turn.
- The reached Permission and Question rejection siblings.
- Deterministic upstream proof that both reached rejection classes leave terminal tool parts and a terminal assistant turn.
- Deterministic Runtime proof that terminal `stop` plus terminal error tools and idle status means Ready, while the existing generic `tool-calls` case stays Working.
- Exact selected-sidecar proof that the user's approve-one/reject-next sequence reaches Ready without Stop and accepts a same-session successor.
- Required selected-source gitlink/pin, current-state documentation, exact current-RID sidecar, validation, and local handoff updates for an upstream change.

### Excluded

- Changing same-session permission reject-all behavior, request-specific Question rejection, approval memory, local exact `Always`, or direct-over-routed precedence.
- Treating generic idle plus `finish:"tool-calls"` as terminal in Runtime; valid tool continuation must remain nonterminal.
- Fixing, testing, or speculating about the post-Stop child-task abort before it reproduces after this repair.
- Polling, retries, timeouts, fallback state machines, new protocol fields, new UI, queue redesign, EventV2 redesign, or Runner/AbortController lifecycle redesign.

## Applicable Authority

- The current user decision narrows this pass to the confirmed stuck-Working defect and defers child-task abort work.
- `AGENTS.md` controls the selected custom-sidecar boundary, upstream-plus-parent local completion, proof, documentation, and worktree handoff.
- `plans/README.md` designates this file as the current Stuck Read permission lifecycle record.
- Existing completed Plan v2 behavior remains locked except where the fresh reproduction and exact source path disprove terminal completion.

## Confirmed Producer-To-Consumer Mechanism

| Boundary | Current behavior | Follow-up responsibility |
| --- | --- | --- |
| Permission/Question reply owner | Existing uninterruptible claim/removal settles all same-session Permission waiters on reject and the exact Question waiter on reject. | Preserve unchanged; rejection is not persisted as a deny rule. |
| Tool result owner | `SessionProcessor.failToolCall(...)` persists the tool Error and sets `ctx.blocked = ctx.shouldBreak` for `PermissionV1.RejectedError` and `Question.RejectedError`. | Preserve the two reached sibling errors and the existing `continue_loop_on_deny` opt-in. |
| Provider step owner | The provider's step-finish can persist assistant `finish:"tool-calls"` after the rejected tool results. | Do not reinterpret or rewrite ordinary provider steps globally. |
| Processor finalization owner | `SessionProcessor.cleanup()` settles/aborts residual tool slots, stamps completion time, and performs the final `session.updateMessage(...)`; `process()` then returns `stop` when `ctx.blocked`. | Before that one final message update, set the assistant finish to existing terminal value `stop` only for the blocked rejection-stop path. |
| Runtime projection owner | `HasUnfinishedLatestUserTurn()` treats `tool-calls` as nonterminal, so idle plus terminal tool errors remains Working; `stop` is already terminal and Ready-admissible. | Keep Runtime production classification unchanged; add regression proof for both sides of this distinction. |
| Control/host consumers | Existing controls display Runtime state and gate ordinary submit on Ready. | No UI or public API change. |

## Locked Follow-up Acceptance

| ID | Requirement |
| --- | --- |
| `REJECT-TERM-01` | With default deny behavior, a Permission reject still fails every currently pending same-session Permission waiter; a Question reject still fails only its exact waiter. No rejection is remembered for a future turn. |
| `REJECT-TERM-02` | When either rejection class makes `ctx.blocked` true, all reached tool parts are terminal before the assistant is finally persisted. |
| `REJECT-TERM-03` | The same blocked-stop finalization persists assistant `finish:"stop"` and completion time through the existing final message update; no second lifecycle owner or synthetic Runtime message is added. |
| `REJECT-TERM-04` | Ordinary successful/error tool continuation, provider `tool-calls`, and `experimental.continue_loop_on_deny=true` retain current behavior and are not force-terminalized. |
| `REJECT-TERM-05` | Runtime retains its generic `tool-calls`-means-unfinished rule, but projects the repaired `stop` turn with terminal tool errors and idle upstream status as Ready without operator Stop. |
| `REJECT-TERM-06` | Exact selected-sidecar proof approves the first of four concurrent external Reads, rejects the next, observes one Completed plus three Error tools, zero pending interactions, no execution for the rejected/unanswered files, Ready without Stop, and successful admission of a later ordinary prompt in the same session. |
| `REJECT-TERM-07` | Selected source/gitlink, Runtime pin, SidecarEnsure pin, current-RID artifact provenance, current docs, and local parent handoff all identify the new committed upstream descendant of `b3b75ad8`. |
| `REJECT-TERM-08` | The post-Stop child-task abort is neither claimed fixed nor added to this implementation; it becomes separate work only after a post-repair reproduction with fresh evidence. |

## Lightweight Reduction Check

| Candidate | Result | Testable prediction |
| --- | --- | --- |
| Treat idle plus `finish:"tool-calls"` as terminal in Runtime | Rejected: it patches the consumer and contradicts the existing valid tool-continuation contract/test. | Would incorrectly admit prompts while an ordinary tool continuation is still unfinished. |
| Add response refresh, polling, retry, timeout, synthetic transcript repair, or a second state owner | Rejected: existing refresh already exposes route truth; none changes the persisted nonterminal assistant finish. | Working would recur whenever the same transcript shape is reacquired. |
| Terminalize only the processor's rejection-blocked stop | Selected: it repairs the semantic producer at the existing finalization owner with no new machinery. | Persisted finish becomes `stop`; unchanged Runtime reaches Ready, while generic `tool-calls` remains Working. |

This is a real follow-up pivot from Plan v2's processor exclusion: the new reproduction and exact source path assign the missing terminal semantic to `SessionProcessor.cleanup()`. The previously repaired callback, waiter, Runtime refresh, and Controls owners remain unchanged.

## Earliest Executable Proof Gates

### Gate T1 — processor rejection-stop terminalization

Add the narrowest `processor-effect` harness that emits one tool call, then a real `PermissionV1.RejectedError` or `Question.RejectedError`, followed by provider `tool-calls` finish. Before the production repair this must reproduce `process() == "stop"` with persisted assistant `finish:"tool-calls"`; after the repair it must prove:

1. `process() == "stop"`;
2. the tool part is Error and settled;
3. both the handle and stored assistant finish are `stop` with completion time;
4. ordinary non-rejection tool errors and tool continuations remain unchanged; and
5. `continue_loop_on_deny=true` does not take the blocked terminalization path.

This is the earliest falsification gate. If it fails, repair only the existing processor finalization path; do not expand into Runtime, EventV2, Runner, or tool callback ownership.

### Gate T2 — Runtime terminal/nonterminal distinction

Beside `RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt`, add a focused fake-server regression whose latest turn contains terminal Error tool parts, assistant `finish:"stop"`, and idle status. Prove Runtime becomes Ready and accepts the next ordinary prompt. Keep the existing `tool-calls` regression unchanged as the negative control. No Runtime production change is expected.

### Gate T3 — exact selected-sidecar approve/reject/successor proof

Extend the existing selected-artifact external-Read provider script/proof with a distinct rejection phase:

1. issue four external Reads and observe four tool rows plus one singular actionable approval;
2. approve the first once and prove only its sentinel executes while the next approval becomes actionable;
3. reject the next request and invoke no Stop;
4. prove zero pending interactions, exactly one Completed and three Error Read tools, no rejected/unanswered sentinel execution, and Runtime Ready;
5. submit a distinct ordinary prompt in the same session and prove normal provider admission and terminal completion.

This gate proves the selected binary, sidecar route, transcript/status events, Runtime projection, and public same-session admission together. It deliberately does not dispatch Task children.

Gate T3 failure action: first inspect the selected sidecar's persisted assistant finish. If it is not `stop`, keep repair at processor finalization. If it is `stop` but Runtime remains stale, record the exact missing event/route handoff and revise this plan before changing Runtime; do not add polling, delay, retry, or a synthetic terminal row.

## Implementation Sequence

### Phase 0 — exact workspace and candidate preflight

1. Reverify the retained parent worktree/branch/status and initialized upstream branch/status.
2. Confirm parent `bf37f7ce` records upstream `b3b75ad8`, and classify this uncommitted plan as the only inherited parent change.
3. Preserve the current selected version `1.18.13-avalonia.dev`; do not rebase or merge unrelated upstream work.

### Phase 1 — establish the failing producer proof

1. Add Gate T1 for both Permission and Question rejection classes in the existing processor Effect harness.
2. Run the exact test and record the pre-repair failure showing blocked stop plus persisted `tool-calls`.
3. Keep existing prompt tests for ordinary `tool-calls` continuation and `stop`-with-tool-parts as unchanged controls.

### Phase 2 — direct upstream production repair

1. In `packages/opencode/src/session/processor.ts`, use the existing `ctx.blocked` decision and existing `cleanup()` final update owner.
2. After tool cleanup succeeds and before the final `session.updateMessage(...)`, set the assistant finish to `stop` only for the blocked rejection-stop path.
3. Do not alter `failToolCall` reject detection, tool part errors, `process()` return values, provider step-finish parts, ordinary errors, or the continue-on-deny opt-in.
4. Pass Gate T1, the processor file, prompt continuation tests, and package typecheck; then commit the clean upstream source/tests on the retained upstream branch.

### Phase 3 — parent contract, source selection, and exact proof

1. Add Gate T2 under Runtime tests without changing Runtime production code unless the gate unexpectedly disproves the source-backed terminal contract.
2. Extend the existing `CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests` mechanism or its local script/helper with Gate T3 rather than creating a parallel provider framework.
3. Record the new upstream commit in the parent gitlink, `OpenCodeRuntimeSidecarResolver`, and SidecarEnsure; keep the stamped version unchanged.
4. Create a local parent candidate before SidecarEnsure so forced selected-source build/test consumes committed exact-gitlink provenance.
5. Force-build/stage the current portable artifact RID, record its new source/hash/size/mode/provenance, and pass Gate T3 against those bytes.

### Phase 4 — docs, validation, and local handoff

1. Update current-state, upstream-investigation, control-contract, compatibility, release-readiness, sidecar-lock decision, root README, and plan-routing wording that presently identifies `b3b75ad8` as current selected source. Historical chronology stays historical; update only present-tense current-source notes.
2. Update this ledger with exact upstream/parent SHAs, artifact identity, test outcomes, and any honest operator-owned limitations.
3. Run the required focused, canonical fast, matching RuntimeSidecar/RuntimeLifecycle, and hygiene proof below.
4. Create the final local parent task-branch handoff commit. Do not push or publish without a later explicit request.

## Proof And Validation Route

### Upstream focused

Run from `upstream/opencode/packages/opencode`:

1. `bun test test/session/processor-effect.test.ts` — Gate T1 plus processor lifecycle siblings.
2. `bun test test/session/prompt.test.ts` — ordinary `tool-calls`, `stop`, and successor loop controls.
3. `bun run typecheck` — changed package typecheck.

Run any exact test that fails during implementation again by exact name after repair. Do not infer selected-artifact behavior from these source tests.

### Parent focused and selected artifact

1. Focused Runtime Gate T2 through `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~<exact terminal-rejection Runtime test>"`.
2. SidecarEnsure pin/provenance tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1`.
3. Forced exact-selected-source build through the command in `docs/playbooks/test-selection.md`; record it as source-workspace-cold unless the dependency cache is separately isolated.
4. Exact Gate T3 through `bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~<exact external-Read terminalization test>"`.

### Broad affected validation

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `bash scripts/run-fast-tests.sh`
3. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeLifecycle"`
5. Final parent/upstream status, diff, conflict-marker, secret/private-data, exact gitlink/pin, stale-current-source wording, artifact provenance, and tracked-cleanliness checks.

Windows `Risk=RuntimeWslLifecycle`, interactive UI, and the original private Windows-session confirmation are **not run** from WSL and do not block this no-UI terminalization repair.

## Source, Test, And Documentation Work Areas

- `upstream/opencode/packages/opencode/src/session/processor.ts` — sole production repair owner.
- `upstream/opencode/packages/opencode/test/session/processor-effect.test.ts` — earliest Permission/Question rejection terminalization proof.
- `upstream/opencode/packages/opencode/test/session/prompt.test.ts` — existing continuation controls; change only if a composed successor assertion belongs there.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` — terminal `stop` versus nonterminal `tool-calls` projection/admission proof.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs` — exact selected-sidecar approve/reject/Ready/successor proof using the existing external-Read provider script.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`, `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`, and the parent gitlink — exact selected-source identity.
- Current product/reference/decision/readme routing that claims the selected source or rejection lifecycle — update after the exact commit/artifact exists; do not rewrite unrelated historical evidence.

## Expansion Options

- If fresh post-repair use reproduces immediate child-task aborts, capture parent message/tool-call IDs, child session IDs, event order, and callback-entry abort state, then open a separate plan from that evidence.
- A direct `TaskTool.execute` pre-aborted-signal contract remains unpromoted because supported model dispatch is already guarded by `SessionTools`; promote it only if a current caller or exact post-repair reproducer reaches that boundary.
- No diagnostics UI, persistent rejection memory, generalized processor state machine, or compatibility layer is justified by this follow-up.

## Follow-up Flat Done Ledger

- [x] Admit the fresh reproduction and separate the confirmed stuck-Working defect from the unresolved child-task abort.
- [x] Select direct processor terminalization as the provisional repair and preserve Runtime's generic continuation rule.
- [x] Confirm terminal `stop` and processor cleanup's final `updateMessage` as the existing semantic/publication owner.
- [x] Close the Permission/Question rejection and continue-on-deny sibling inventory.
- [x] Define upstream, Runtime negative-control, and exact selected-sidecar falsification gates.
- [x] Reconcile source, tests, docs, selected-source pins/artifact proof, and local handoff sequence.
- [x] Replace the bootstrap with this implementation-ready unversioned plan.
- [x] Add Gate T1 directly against the inherited committed production repair and prove final behavior without resetting/reverting merely to manufacture a red run.
- [x] Preserve the direct processor terminalization repair and pass upstream focused proof.
- [x] Add Gate T2 and Gate T3 without changing Runtime production classification or adding child-task scope.
- [x] Commit upstream QA proof, record the parent gitlink/pins, and force-prove the exact current-RID selected artifact.
- [x] Update current docs/routing and pass focused and broad affected validation; final hygiene is recorded in the closing commit-state proof.
- [x] Create the validated local parent handoff commits; leave publication deferred.

## Manual Blocker And Bypass Ledger

- **Current manual blockers: none.**
- **Bypasses: none.** Source/fake-server tests cannot replace Gate T3. The unresolved child-task abort is deferred scope, not an accepted substitute for terminalization proof.

## Plan v3 QA Execution Evidence — 2026-08-05

### Candidate and mechanism state

- Stable comparison points remain parent `bf37f7ce268680fd18f7d1381b0e8fb135fc487a` and upstream `b3b75ad85bd72f47922da996184b27e46a02e531`. Inherited production commits are upstream `0fc80989f9bbdb2d1e58a53a27b3ec9d7ce075b0` plus precedence repair `49b1a8cc02c7c09151c4c9b510dace237a24e8b7`, recorded provisionally by parent `dbb2f5d5201223e1a337f8a8a1dfaf17045d415c` plus `749d33d3a05d470e88b9baf7ec3fba62ff914e34`.
- Upstream additive QA commit `5d723a91685af30b276268a955576a9a37f39f99` adds the complete Gate T1 matrix and corrects one stale prompt control to the already-selected exact callback-abort contract. The upstream branch is `avalonia/stuck-read-permission-lifecycle-1-18-13`.
- Parent additive candidate `eef385bc9fc2d6c504c6c0d7ba24446261e19747` records gitlink and both operational pins at `5d723a91685af30b276268a955576a9a37f39f99`, adds Gate T2, and adds Gate T3 before exact-gitlink provisioning. The parent branch is `ai/stuck-read-permission-plan`.
- The selected causal signature remains one direct producer repair: rejection error -> existing `ctx.blocked` -> existing tool cleanup -> existing final assistant update with terminal `stop` -> blocked-over-compaction result -> existing prompt break -> existing Runner event/status path -> unchanged Runtime terminal classification -> Ready/submit gating. No second lifecycle owner, polling, retry, timeout, fallback, protocol, Runtime reducer, UI, public API, or child-task change was added.

### Focused proof and repair chronology

- The first focused command could not start because non-interactive `PATH` omitted Bun; repository-authorized `$HOME/.bun/bin/bun` was then used. Gate T1 passed 31/31 with 162 assertions, then reproved after all upstream test changes.
- Gate T1 covers real `PermissionV1.RejectedError` and `Question.RejectedError` stream events followed by provider `tool-calls`: terminal Error tool state, `process() == "stop"`, handle and stored assistant `finish:"stop"`, and completion timestamp. It also proves blocked rejection beats overflow, ordinary overflow remains `compact`, ordinary failed-tool continuation remains `tool-calls`/`continue`, and `continue_loop_on_deny=true` remains nonblocked.
- The required prompt file initially passed 60 with one expected skip and failed `cancel finalizes interrupted bash tool output through normal truncation` because the selected callback-abort source correctly produced terminal Error rather than the pre-abort-link Completed result. Exact rerun reproduced. A reduced-output fixture experiment and two production experiments did not change the outcome and were fully removed. The final test now proves the selected contract: terminal `Tool execution aborted` Error with interrupted and streamed-output metadata. Exact proof passed 1/1 with 5 assertions; the complete prompt file passed 61 with one expected skip and 249 assertions. This was an admitted stale-control repair, not a counted strategy failure.
- Package `tsgo --noEmit` passed. The production tree at upstream QA commit differs from inherited `49b1a8cc` only by tests.
- Gate T2 `RuntimeMakesTerminalRejectedToolTurnReadyAndAdmitsSuccessorPrompt` passed 1/1 in 369 ms. It preserves `RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt` unchanged as the generic `tool-calls` negative control.
- Focused SidecarEnsure proof passed 350 with one expected Windows-only skip in 17 seconds. Forced exact-source provisioning passed with Bun 1.3.14 and is source-workspace-cold; shared dependency caches were retained, so dependency-cache-cold is not claimed.
- Gate T3 `CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor` passed 1/1 in 3 seconds against exact selected bytes. It observed four Read activities and four authoritative interactions, approved the first once, executed only its sentinel, exposed the next approval, rejected it without Stop, reached zero pending interactions with exactly one Completed and three Error Reads, persisted assistant `finish:"stop"`, reached Runtime Ready, and admitted/completed a distinct ordinary prompt in the same session. PATH was poisoned and source-launch/upstream-root substitution disabled. No Task child was dispatched.

### Current exact selected-artifact identity

- Source/gitlink/resolver/SidecarEnsure: `5d723a91685af30b276268a955576a9a37f39f99`.
- Version: `1.18.13-avalonia.dev`; package source version: `1.18.13`; portable artifact RID: `linux-x64`; executable: `opencode`.
- Executable size/mode/hash: `180783232` bytes, `0755`, SHA-256 `C2153C933E9644081DB1973164D60DAF75E32845B27C52A5F40DD1D1A2FA0CA8`.
- Identity hash: `E828CA25B23E6F566E1BB0159811B4D83201F138686971DD9322C4E3C809A7B6`; normalization schema 2; authoritative workspace `packages/opencode`.
- Cache, cumulative app, and DebugHost executable comparisons succeeded byte-for-byte. Their stamps and detached authorities identify the same source/version/RID/executable digest.

| Current ignored proof path | Kind/mode | Size | SHA-256 | Intended status |
| --- | --- | ---: | --- | --- |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `C2153C933E9644081DB1973164D60DAF75E32845B27C52A5F40DD1D1A2FA0CA8` | ignored selected-source cache proof; retain |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | regular `0600` | `2454` | `46226E138BF52A5BD24A484BA78B5DEAB87875B835AA224DE6B4BAF64568795D` | ignored cache provenance proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `C2153C933E9644081DB1973164D60DAF75E32845B27C52A5F40DD1D1A2FA0CA8` | ignored forced cumulative app proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular `0600` | `2567` | `3614C469F0D50E9D19377153E1F23EC1188FBD3854D742351B649ECD83366FEA` | ignored cumulative app provenance proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | regular `0600` | `231` | `E30A57624C87C9814517AFD42B0B7B67950ECC3F997BC9251632656FE3C954CA` | ignored detached cumulative app authority; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `C2153C933E9644081DB1973164D60DAF75E32845B27C52A5F40DD1D1A2FA0CA8` | ignored supported app-local proof; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular `0600` | `2580` | `AC81B365F255458358C836458D56EE6B89D3057C24F3024B501783E8588BD57A` | ignored app-local provenance proof; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | regular `0600` | `231` | `E30A57624C87C9814517AFD42B0B7B67950ECC3F997BC9251632656FE3C954CA` | ignored detached app-output authority; retain |

These files are generated/ignored validation evidence, not parent commit inputs or release payloads. This committed table is their immutable snapshot anchor after final plan reconciliation.

### Final serialized validation and failure chronology

- Final committed upstream proof: processor file passed 31/31 with 162 assertions in 17.68 seconds; the prompt file first exposed a transient `loop continues when finish is tool-calls` over-call result in complete-file order, then passed exact 1/1 and complete 61 with one expected skip and 249 assertions in 37.60 seconds; package `tsgo --noEmit` passed. No source repair followed that transient result.
- Final parent build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings/errors in 4.43 seconds.
- Canonical fast: the first broad run passed 2,543 with eight expected platform skips but failed one unrelated disposal-timer readiness wait; exact rerun passed 1/1 in 325 ms without mutation. The complete suite then passed, and final-tree reproof after the later smoke-harness edit passed 2,543 with eight expected skips.
- RuntimeSidecar: the first broad run passed 70/72 and transiently failed unrelated reasoning timing plus the preserved Stop proof's immediate private revision-count assertion. Both passed exact 1/1. The preserved Stop assertion reproduced under broad ordering because its private revision dictionary retained an answered request after the public successor was already actionable. The same-mechanism sibling search covered Gate T3. The harness-only repair waits on authoritative public successor/sentinel outcomes, removes the noncontractual intermediate private-count requirement from the old Stop proof, and keeps Gate T3's required four/three/zero interaction-count proof. Preserved Stop passed exact 1/1 in 4 seconds, Gate T3 passed exact 1/1 in 3 seconds, and final complete `Risk=RuntimeSidecar` passed 72/72 in 1 minute 50 seconds.
- RuntimeLifecycle: final complete `Risk=RuntimeLifecycle` passed 12/12 in 33 seconds.
- Focused evidence retained: Gate T2 passed 1/1 in 369 ms; SidecarEnsure passed 350 with one expected Windows-only skip in 17 seconds; forced selected-source provision passed source-workspace-cold; Gate T3 initially and finally passed 1/1 in 3 seconds.
- Windows `Risk=RuntimeWslLifecycle`, interactive UI, and the private original Windows session were not run from WSL and remain operator-owned. They do not block this no-UI local QA candidate. Model-response evaluation is not applicable and was not run.
- Failure accounting remains strategy generation 1, logical attempt 1 open, zero counted canonical QA failures. The implementation review's blocked-plus-compaction finding remains a packet-closure miss repaired by inherited `49b1a8cc`; prompt/fast/slow failures above were stale-control or deterministic harness synchronization repairs/transient proof results, not canonical strategy failures.
- Reduction Check remained not triggered: the failed production experiments during prompt triage were removed rather than extended, the selected producer repair remained unchanged, and the only final production behavior is inherited processor terminalization.

### Local handoff and closure inventory

- Upstream final local branch tip is clean `5d723a91685af30b276268a955576a9a37f39f99`: inherited production `0fc80989f9bbdb2d1e58a53a27b3ec9d7ce075b0` + `49b1a8cc02c7c09151c4c9b510dace237a24e8b7`, then additive QA proof `5d723a91685af30b276268a955576a9a37f39f99`.
- Parent source/test intake candidate is `eef385bc9fc2d6c504c6c0d7ba24446261e19747`; additive final QA test/docs/artifact/validation ledger commit is `5180892ea63facc02cd1d3c66b249219a2f886a9`. The final plan-only closure commit is supplied by the QA receipt because a commit cannot record its own identity.
- Closure inventory is complete: Permission and Question rejection producers; same-session/exact waiter settlement; terminal Error tool persistence; blocked derivation; tool cleanup; assistant `stop`/completion persistence; blocked-over-compaction result; prompt break; Runner idle/status/message events; Runtime parse/reconcile/terminal classification; Ready/submit gating; unchanged Control/host consumption; rejection+overflow; ordinary overflow; ordinary success/error continuation; provider `tool-calls`; provider `stop` with tool parts; continue-on-deny; interrupt/error cleanup; cleanup failure behavior; direct final-message writer; both current `SessionProcessor.process()` callers; selected identity consumers; and same-session successor.
- Same-mechanism sibling search is complete. Final remediation gaps: none. Child-task abort remains explicitly excluded and unpromoted unless reproduced after this repair.
- All Plan v3 requirements, QA starting issues, tests, docs, artifact proof, validation, repairs, and commit-state proof are complete for this local QA candidate before final scout review is requested. This is a canonical owner completion claim, not coordinator acceptance.
- At the review freeze, parent and upstream commits remained local-only/unpublished. The publication outcome below supersedes that state; Windows interop and UI launch remained unperformed.

## Final Review Remediation — 2026-08-06

- Comprehensive final review task `session-id-0002` covered parent `4451f0e5..87e1a036` and upstream `5d9dad8d..5d723a916`. It found one P1: an operator aggregate could load before a permission/question write, apply after refresh preflight, advance the shared operator revision, and cause the fresh response or Stop route results to be discarded.
- Deterministic regressions stage an old `/permission` response behind the existing event-application barrier. Before repair, `InteractionResponseOutranksPermissionAggregateStagedBeforeWrite` and `StopOutranksPermissionAggregateStagedBeforeAbort` both failed by retaining the old approval. After repair, both pass.
- The repair retains the existing refresh coordinator, event-application barrier, state lock, and revision owner. Mutation-owned interaction-only refreshes now acquire the barrier before preflight. Broader Stop refreshes first complete non-operator transcript/status routes, then acquire the same barrier, recapture the operator revision, load permission/question truth, and merge while fenced. This avoids holding the event barrier across transcript acquisition while ensuring pre-write stages cannot invalidate post-write operator truth. No retry, polling, timeout, second reducer, fallback, alternate route, public API, or protocol change was added.
- Focused response/Question/routed/Stop siblings passed 10/10. The solution build passed with 0 warnings/errors. Canonical fast passed 2,545 with eight expected platform skips. The first `Risk=RuntimeSidecar` run passed 71/72 and hit one unrelated fake-provider maximum-steps response in the cancel smoke; exact rerun passed 1/1, then the complete group passed 72/72. `Risk=RuntimeLifecycle` passed 12/12. Commands ran serially.
- Windows `Risk=RuntimeWslLifecycle`, interactive UI, and the private original Windows session remain operator-owned and were not run from WSL. They remain outside this no-UI local publication gate.
- Targeted review task `session-id-0001` verified commit `bf7742ab79a2774eea9a40049e0eab92e91e1f6a`, lock ordering, deterministic direct-response/Stop regressions, reached direct/question/routed siblings, ledger/current-state accuracy, and unchanged gitlink. It reported no remaining P0/P1 and authorized resuming the existing publication route without another repair cycle. Upstream source, selected gitlink/pins/artifact bytes, Controls, and all other previously accepted mechanisms are unchanged.

## Publication Closeout — 2026-08-06

- Upstream commit `5d723a91685af30b276268a955576a9a37f39f99` was pushed to `Simoyd/opencode` branch `avalonia/stuck-read-permission-lifecycle-1-18-13`, fetched back, and verified exact and remotely reachable before parent publication.
- Parent candidate `d75ae4528bf0ee53730563fe6f7bba5bf853d573` was fast-forward pushed to `origin/dev`; the remote ref was fetched back and exact containment was verified. The protected root was clean on local `dev`, the target submodule object was explicitly fetched and verified there, local `dev` was fast-forwarded, and `upstream/opencode` was aligned to the recorded gitlink with `--no-fetch`.
- The first automatic parent push attempted redundant recursive submodule publication and failed without remote mutation because the superproject's `push.recurseSubmodules=true` route expected a named branch match. Fresh remote proof already showed the exact gitlink reachable; the parent was therefore pushed with `--recurse-submodules=no`, disabling only the redundant sub-push after satisfying the repository's upstream-first publication gate.
- No assigned `artifacts/live-smoke/` tree existed after remote containment. Cleanup then cleared `refs/agent-workflow/origin-heads`, fetched every configured `origin` head there without tags, and checked every local upstream branch tip. Current branch `avalonia/stuck-read-permission-lifecycle-1-18-13@5d723a916` and local `dev` are recoverable, but historical local branch `avalonia/stuck-read-permission-lifecycle@8befb640f9a903576f4c9586ed49fc813ade60f1` is not reachable from any freshly fetched configured-fork head.
- Per cleanup policy, the assigned worktree, initialized clean submodule, and parent task branch are retained. The historical branch was not deleted or implicitly published. Cleanup can resume only after that branch is explicitly preserved through an authorized route or otherwise dispositioned by the operator.
- The operator subsequently confirmed that the old 1.16 branch carried no required feature, requirement, or current functionality and explicitly authorized deleting it to finish cleanup. Local branch `avalonia/stuck-read-permission-lifecycle@8befb640f9a903576f4c9586ed49fc813ade60f1` was deleted. The workflow-owned proof namespace was cleared and repopulated from every configured `origin` head; remaining local branches `avalonia/stuck-read-permission-lifecycle-1-18-13@5d723a916` and `dev@69b7f3b8` are both recoverable. The cleanup blocker is resolved, and this final task-worktree ledger commit authorizes normal deinitialization, worktree removal, and local parent task-branch deletion after publication/root synchronization.

## Historical Plan v2 Record — Preserved

All remaining sections preserve completed Plan v2 design, execution, review, artifact, and validation evidence. They remain authoritative for those completed mechanisms, but any statement that Plan v2 fully closed post-rejection readiness is superseded by the follow-up plan above.

## Compaction And Supersession Lock

This file is the sole current implementation plan for this task.

- **The unversioned follow-up plan supersedes Plan v2 only for the newly admitted rejection-stop terminalization gap. Plan v2 continues to preserve completed evidence for callback abort ownership, Permission/Question settlement, Runtime refresh, Controls publication ordering, and exact selected-sidecar proof.** Git history preserves earlier generation-1/2/3 evidence; it is not current implementation authority.
- After compact, compaction, resume, agent replacement, or context loss, reread this file in full before source work.
- The dirty candidate is evidence only. Do not preserve a mechanism merely because it is already edited.
- The latest user decision is reduction-first: keep the three direct repairs below and remove unrelated EventV2, V1/V2 mirroring, Runner, destructive-route, workflow-provider, protocol, and tombstone work unless Gate A, B, C, or the selected-sidecar proof demonstrates that exact need.
- No summary, review receipt, finding, or historical strategy can silently re-expand this plan.

## Historical Plan v2 Decisions for Review

- **None.** The user explicitly selected the simplified implementation.

## Historical Plan v2 Human Decisions

- **None.** If a focused executable gate proves that the three-owner design cannot satisfy the closed acceptance, stop with the evidence and smallest missing decision. Do not add architecture automatically.

## Historical Plan v2 Blockers

- **None for local QA completion.** The original private Windows-session confirmation remains operator-owned, and publication is not requested; neither blocks the validated local handoff.

## Goal

Fix the stuck Read permission lifecycle so that:

1. Stop cancels the real permission-waiting tool Effect, not just its presentation;
2. an accepted/rejected permission or question always settles its exact waiter;
3. response and Stop immediately reload authoritative pending state so the next request or empty state appears without another prompt; and
4. a cancelled tool never executes after a late approval.

This is not a filesystem Read performance change and not a generic session/event-system redesign.

## Simplified Architecture — Exactly Three Owners

| Owner | Owns | Required behavior |
| --- | --- | --- |
| Tool execution owner | The current run's `AbortSignal` and the exact launched tool Effect | Pre-abort starts no work; later abort interrupts that Effect; post-permission execution cannot run afterward. |
| Pending interaction owner | Existing Permission/Question pending map entry plus Deferred | One terminal decision removes/claims the entry and settles the Deferred; reply events are observations, not correctness owners. |
| Runtime projection owner | Authoritative `/permission`, `/question`, transcript, and status reads reduced to existing singular public state | After response, reload permission+question. After Stop, reload transcript+status+permission+question once through the existing refresh coordinator. |

Secondary surfaces do not own correctness:

- SSE/EventV2 is a fast notification path, not the repair authority.
- Existing V1 persisted tool parts remain the selected OCA transcript truth.
- Experimental V2 tool mirroring is outside this repair.
- Control, composer, manager, HostBridge, unread state, and samples keep their current singular contracts.

## Locked Behavior

1. Keep public `PendingApproval` and `PendingQuestion` singular; no queue UI or plural public collection.
2. Keep OCA `Always` as sidecar `once` plus local reuse only for the same session/workspace storage identity, permission, and exact ordinal pattern sequence.
3. Preserve permission same-session reject-all, other-session isolation, and request-specific Question reject.
4. Preserve direct-over-routed precedence and current safe child filtering.
5. Use existing refresh generation, connection ownership, mutation ownership, and refresh coordination. Do not add another queue owner, permanent tombstones, persisted run identity, or modern protocol field.
6. Do not add polling, retry, general tool/approval timeout, watchdog, prompt-triggered refresh, or arbitrary iteration cap.
7. Do not change EventV2 core lifecycle, Runner state semantics, destructive part routes, provider model caching, workflow-provider behavior, or processor V1/V2 mirroring in this task unless a focused gate first proves one is required.
8. No visible UI change.

## Closed Acceptance

| ID | Requirement |
| --- | --- |
| `SIMPLE-PERM-01` | Aborting the exact tool callback while it waits on permission interrupts its Effect, removes the request, settles the callback, and never enters post-permission execution. |
| `SIMPLE-PERM-02` | Permission and Question reply/reject settle the captured Deferred exactly once even if terminal event publication is interrupted; the pending list no longer contains the request. |
| `SIMPLE-PERM-03` | Four concurrent external Reads can create four requests while one approval is shown; Stop leaves zero old requests, four terminal tool states, and no later target execution. |
| `SIMPLE-PERM-04` | After answering the first request, Runtime exposes the next authoritative request without another prompt, polling, reconnect, or unrelated event. |
| `SIMPLE-PERM-05` | After Stop, Runtime performs one authoritative transcript/status/permission/question repair; a later prompt cannot reveal a cancelled-run request, while a genuinely new request remains actionable. |
| `SIMPLE-PERM-06` | A removed request's late/duplicate action is not found or a no-op and cannot affect the current successor. Production-generated request IDs remain the supported assumption. |
| `SIMPLE-PERM-07` | Exact local `Always`, rejection, routed-child, singular API, and existing UI contracts remain unchanged. |
| `SIMPLE-PERM-08` | The exact committed upstream gitlink and aligned Runtime/SidecarEnsure pins pass selected current-RID sidecar proof; source/fake-server proof alone is supplemental. |

## Current Candidate Disposition

Use upstream base `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` and parent production base `29bec18accc96f3e983f6bb239c86f17f3fec2a5` as stable comparison points. Do not reset or discard unrelated work; reduce only this task's dirty changes.

Integration continuation authority: preserve the three-owner Plan v2 mechanism and the sole-slot Controls repair while integrating the current latest architecture from parent `4451f0e54d45803886309921d1d56aa36a5add2d`. The selected source is additive upstream commit `b3b75ad85bd72f47922da996184b27e46a02e531`, directly based on `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`; the old 1.16 comparison points and proof remain chronology only and cannot satisfy current artifact acceptance.

### Keep or reimplement narrowly

- `packages/opencode/src/effect/bridge.ts`
  - one internal abort-aware Effect-to-Promise path;
  - no custom lifecycle service.
- `packages/opencode/src/session/tools.ts`
  - ordinary and MCP callbacks use the abort-aware path;
  - preserve `Tool.Context.abort` and current result/error mapping.
- `packages/opencode/src/tool/registry.ts`
  - keep only the nested plugin `ask` abort linkage if the ordinary plugin-tool path requires it.
- `packages/opencode/src/permission/index.ts`
  - one-winner pending-entry settlement and idempotent cleanup/disposal.
- `packages/opencode/src/question/index.ts`
  - the same narrow settlement shape for the reached sibling.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
  - use the existing refresh coordinator/application ownership to refresh both pending lists after response;
  - after Stop, request one transcript+status+permission+question authoritative refresh;
  - retain only the minimum existing stale-result fences and exact `Always` behavior.

### Remove this task's changes unless an executable gate promotes them

- `packages/core/src/event.ts` — restore baseline EventV2 behavior.
- `packages/opencode/src/provider/provider.ts` — remove task-specific fresh workflow-model behavior.
- `packages/opencode/src/session/llm.ts` — remove task-specific workflow approval/concurrency changes.
- `packages/opencode/src/session/processor.ts` — restore baseline processor terminal/V1/V2 behavior; do not retain the task-specific terminal state machine. Existing processor cleanup remains a regression surface, not a new owner.
- `packages/opencode/src/server/routes/instance/httpapi/handlers/session.ts` — remove task-specific permission/delete-part hardening from this repair.
- Runtime acquisition-token/success-watermark, permanent identity provenance, protocol, or alternate reducer machinery introduced only by the broad candidate — remove unless already required by an independent baseline caller. Prefer the existing refresh coordinator and one current ownership check.

If reduction reveals that a listed file has an independent pre-existing dirty change, preserve it and report the overlap; do not erase unrelated work.

## Earliest Executable Gates

Run these before broad diagnostics or adjacent lifecycle work.

### Gate A — Stop owns the real tool Effect

1. Start a tool Effect that publishes one permission request and waits on its Deferred.
2. Abort the exact callback signal.
3. Prove the callback settles, the request disappears, and a post-permission sentinel remains untouched.
4. Prove pre-abort publishes nothing and a late/repeated abort adds no second outcome.

Failure action: repair only the callback/bridge ownership. Do not add a timeout or change Runner/EventV2.

### Gate B — Reply cannot orphan the waiter

1. Fork Permission/Question ask and wait for request presence.
2. Begin reply/reject, block terminal event observation, and interrupt the reply fiber.
3. Prove the Deferred is terminal and the pending list is empty.
4. Cover permission once, same-session reject-all, safe Always matching, question reply/reject, disposal, and duplicate/unknown IDs.

Failure action: repair only pending-entry claim/settlement ordering. Events remain observational.

### Gate C — Runtime advances from route truth

1. Expose three ordered active-session requests through the existing fake server.
2. Answer the first and emit no unrelated event.
3. Prove Runtime refreshes both lists and publishes the second before the operation finishes.
4. Repeat for Question and for Stop with empty pending lists plus authoritative transcript/status repair.

Failure action: route the operation through the existing refresh coordinator. Do not add polling, another queue, EventV2 redesign, or request tombstones.

## Implementation Sequence

### Phase 0 — preflight and preserve evidence

1. Verify parent worktree/branch and upstream branch/status.
2. Capture parent and upstream task diffs for reduction reference.
3. Confirm no unrelated dirty changes are mixed into the listed files.

### Phase 1 — reduce before adding

1. Remove the explicitly excluded task changes.
2. Reduce Runtime to one existing refresh-coordinator path rather than parallel acquisition/reducer machinery.
3. Reinspect the resulting diff against this file's keep/remove tables before implementing anything new.

Phase 1 exit: the remaining production diff maps only to the three owners.

### Phase 2 — minimal upstream repair

1. Implement the abort-aware bridge and ordinary/MCP callback use.
2. Apply nested plugin ask linkage only if reached by that callback path.
3. Implement the narrow Permission/Question one-winner settlement and finalizer behavior.
4. Add only fixed, sanitized lifecycle evidence at these boundaries when existing logging cannot distinguish wait, abort, reply settlement, and callback exit.

### Phase 3 — minimal Runtime repair

1. After direct/routed approval or question response/reject, invoke one existing targeted refresh that loads both `/permission` and `/question`.
2. After successful Stop, invoke one existing refresh operation that covers transcript, status, permission, and question.
3. Apply through existing generation/connection/mutation fences and publish one coherent state change.
4. Drive exact local `Always` successors only from each fresh authoritative result; stop at the first nonmatching request or no removal progress.

### Phase 4 — QA, exact source intake, and handoff

1. Run Gates A, B, and C in order; repair only demonstrated failures.
2. Commit the clean upstream repair locally.
3. Record that exact gitlink and align Runtime/SidecarEnsure pins.
4. Build/stage the exact current-RID selected sidecar and run the four-Read Stop/new-request/queue proof.
5. Run focused upstream proof, parent build/fast tests, `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, and final hygiene.
6. Update current architecture/control/upstream investigation docs and this ledger.
7. Create the validated parent task-branch handoff commit. Publication remains deferred until explicitly authorized.

## Scope Guard And Expansion Options

Not current scope:

- generic EventV2 post-commit interruption or aggregate-wakeup redesign;
- Runner `Idle`/`Cancelling`, direct-client concurrent-submit, or general cleanup ownership redesign;
- processor V1/V2 dual-write atomicity, mirror state machine, or attachment projection policy;
- GitLab workflow-model caching/concurrency or workflow approval lifecycle;
- destructive `deletePart`/`updatePart` concurrency;
- modern route session/revision fields, request-ID tombstones, or fake forced-ID reuse;
- public plural queues, approval policy editing, broad grants, timeouts, retries, polling, watchdogs, or provider/LLM semantic evaluation.

Promote one item only when Gate A/B/C or the exact selected-sidecar proof fails because of that exact mechanism. Record the proof and obtain a new user decision before expansion.

## Proof Plan

### Upstream focused

- Gate A callback/bridge proof.
- Permission and Question Gate B files.
- Exact owning files after any failure.
- Upstream typecheck/build command exposed by the changed package.

### Parent deterministic

- three-request direct advancement without events;
- Stop empty pending sets plus transcript/status repair;
- stale pre-operation refresh cannot overwrite the operation-owned result;
- exact Always matching and first nonmatch;
- direct-over-routed precedence and one coherent notification.

### Selected current-RID artifact

1. Start four external-directory Reads.
2. Observe four sidecar requests and one singular actionable approval.
3. Invoke normal Runtime Stop.
4. Prove zero old requests, four terminal tools, and no later target execution.
5. Submit a new request and prove no old identity reappears.
6. Separately answer one of multiple requests and observe the next immediately.

### Broad validation

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `bash scripts/run-fast-tests.sh`
3. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeLifecycle"`
5. Final diff, conflict, secret/private-data, exact-pin/gitlink, and workspace-cleanliness review.

Windows original-session confirmation remains operator-owned and is not run from WSL.

## Flat Done Ledger

The first closure block records the earlier 1.16 logical attempt and is historical after the selected-source integration. The continuation items beginning with the latest-parent integration are the current completion ledger.

- [x] Preserve the incident evidence and separate permission lifecycle from filesystem performance.
- [x] Identify the three direct owners: tool Effect, pending entry/Deferred, Runtime authoritative projection.
- [x] Define reduction-first keep/remove boundaries for the existing dirty candidate.
- [x] Lock singular UI, exact local Always, no late execution, no polling/timeouts/protocol expansion.
- [x] Define Gates A, B, C and selected current-RID proof.
- [x] Supersede Plan v1 and generation-1/2/3 realization machinery.
- [x] Reduce the dirty candidate to the three-owner architecture.
- [x] Pass Gate A and retain only the proven abort-linkage source.
- [x] Pass Gate B and retain only the proven pending-settlement source.
- [x] Pass Gate C and retain only the proven Runtime refresh source.
- [x] Commit the clean upstream source and align exact parent gitlink/pins.
- [x] Pass selected current-RID, focused, broad, and hygiene validation.
- [x] Update required current-state, control-contract, upstream-investigation docs and reconcile this ledger with actual evidence.
- [x] Create the first validated upstream and parent local handoff commits.
- [x] Close `QA-PROOF-01` with actual ToolRegistry-to-SessionTools nested-plugin abort proof and additive upstream commit `8befb640f9a903576f4c9586ed49fc813ade60f1`.
- [x] Close the focused `CONTROLS-QA-01` composed publication-order mechanism and all reached coordinator siblings.
- [x] Repair current-state, sidecar decision evidence labeling, and Plan v2 routing for `QA-RUNTIME-DOC-01` provisionally before exact-artifact reproof.
- [x] Commit the refreshed parent gitlink/pins and candidate source/tests/docs needed for SidecarEnsure at parent candidate `faa21556d6d77a1539b1bebebf30c00a4f76bb92`.
- [x] Reprovision and reprove the exact selected current-RID artifact plus affected and broad suites.
- [x] Reconcile final Plan v2 evidence, docs maintenance, hygiene, final additive docs commit, and clean whole-QA handoff.
- [x] Integrate latest parent architecture from `4451f0e54d45803886309921d1d56aa36a5add2d` without restoring rejected 1.16 Runtime machinery.
- [x] Advance upstream source, parent gitlink, Runtime pin, SidecarEnsure pin, and current source docs to additive v1.18.13 commit `b3b75ad85bd72f47922da996184b27e46a02e531`.
- [x] Re-run the integrated focused Runtime route-truth matrix (11/11), stale/response ownership matrix (9/9), and complete Controls coordinator class (15/15).
- [x] Create the two-parent local parent merge/integration candidate from parents `c2c384cc61669ccae9688223096bfde178e609eb` and `4451f0e54d45803886309921d1d56aa36a5add2d`.
- [x] Force-provision and record the committed exact `b3b75ad8` current-RID artifact, detached authority, stamps, and byte agreement.
- [x] Pass the selected-sidecar four-Read Stop/new-turn/successor proof and current atomic Task parity.
- [x] Pass focused identity/provenance, solution build, canonical fast, TranscriptRendering, RuntimeSidecar, and RuntimeLifecycle validation on the final tree.
- [x] Reconcile current docs, exact artifact manifest, final history/diff/hygiene, additive parent handoff commit, and clean parent/upstream status.
- [x] Record the complete post-integration Controls review disproof as counted failure 1 in strategy generation 1, close logical attempt 1, and begin logical attempt 2 on the coordinator's existing-slot direct route.
- [x] Add the exact acceptance-before-delayed-publication regression and repair completed-result/publication cleanup so whichever of acceptance or exact completion occurs second clears the retained publication identity.
- [x] Pass the repaired exact test, complete coordinator class, `Risk=TranscriptRendering`, canonical fast suite, and serialized solution build without touching Runtime, upstream, or selected-sidecar mechanisms.
- [x] Create additive Controls source/test repair commit `a41c34b1` and reconcile the final Plan v2 evidence additively.
- [x] Replace the regression's finite no-start observation with deterministic existing-slot operation proof, repair the two directly reached compaction test-harness synchronization failures, and commit additive test proof `907098ba`.
- [ ] Operator: confirm the private original Windows session no longer freezes or resurfaces old approvals.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- |
| Broad dirty candidate | Simplified scope could be contaminated by historical realization | None; perform explicit reduction against keep/remove tables | resolved | Final source maps only to exact tool Effect abort, Permission/Question map-plus-Deferred settlement, and existing Runtime refresh coordination. |
| Exact final upstream SHA | Selected source/pin equality | No placeholder or old-artifact claim | resolved | Upstream branch, parent gitlink, Runtime pin, SidecarEnsure pin, normalization schema 2 stamps, detached authority, and byte-identical cache/cumulative-app/DebugHost artifacts identify `b3b75ad85bd72f47922da996184b27e46a02e531`. |
| Original Windows session | Exact private-incident confirmation | Deterministic selected-sidecar proof is product evidence but not private-session reproduction | pending; operator-owned, not local blocker | Operator retests after validated build. |
| Upstream publication | Later remote recoverability | Complete local upstream-plus-parent unit without publication | not requested; not a blocker | Publish only during later authorized closeout. |
| Real provider/LLM | None | Provider-free or deterministic test-provider proof | not applicable | Keep model-response evaluation out of scope. |
| Gate falsifies simple route | Closed acceptance cannot be met by three owners | No automatic architecture expansion | clear | Stop, record exact failure, and request the smallest user decision. |
| Required fast suite | Final broad validation and local parent handoff | None; do not skip, quarantine, weaken, or claim the suite | resolved through admitted current-test repair | `CONTROLS-FAST-01` now distinguishes synchronous callback re-entry from post-callback pending publication inside the existing coordinator; exact, sibling-class, matching slow-risk, and final fast proof pass. |
| Consolidated QA review wave | Nested plugin, composed Controls transition, and current documentation authority | None; repair all three in one QA packet | resolved | Plugin exact/focused proof, composed Controls exact/siblings/class proof, current docs/routing/pin agreement, selected-artifact proof, and all required broad suites pass. |
| Post-integration Controls publication-order review | A successor must not begin after completed-result acceptance but before the exact publication callback completes | None; retain identity in the existing slot and clear it when acceptance and exact completion have both occurred | resolved in logical attempt 2 after counted failure 1 | Additive production repair `a41c34b1` and proof/harness repair `907098ba`; exact 1/1, coordinator 16/16, TranscriptRendering 126/126, canonical fast 2,542 passed with 8 expected platform skips, and solution build 0 warnings/errors. |
| Final fast compaction harness failures | Broad proof must await authoritative recalled-model and realized-layout state rather than fixed startup delay | Repository-standard model predicates plus four-layout-pass recalled-visual settle; no product fallback | resolved | The first failure reproduced in exact isolation, passed after repair, and then exposed the adjacent same-mechanism sibling; the consolidated exact pair passed 2/2 and final fast passed 2,542 with 8 expected platform skips. |

## Post-Integration Controls Review Repair — 2026-08-05

- Failure accounting: parent `7bf0e08f0bb0ebf724e638f117c7b129635af9a2` was the first complete post-integration owner claim. One complete three-boundary review wave found no upstream lifecycle/atomic-tool, proof/docs/Git, or Runtime gap, but the Controls boundary directly disproved the locked publication-order invariant. This is counted failure 1 in strategy generation 1; logical attempt 1 is closed. Logical attempt 2 used the coordinator's existing slot and selected direct state-lifecycle correction; no repeated-failure investigation or new mechanism was admitted.
- Root cause: `CompleteRender` established completed-result/publication identity, but successful `TryAcceptCompletion` immediately cleared every completed field before `OpenCodeControl`'s later dispatcher-posted exact `Complete(...)`. Because `HasPendingPublication` derives from those fields, normal and stale-completion successor admission could treat the interval as publication-complete and start expensive Markdown work early.
- Corrected lifecycle: completed-result acceptance and exact publication completion remain independent facts in the sole existing render slot. `TryAcceptCompletion` retains completed publication identity when exact completion is still pending. `Complete(true)` records exact completion. Whichever event occurs second clears the completed publication fields. Existing synchronous same-thread `_renderAvailable` callback re-entry remains the only pre-completion successor route; `Complete(false)` retains rejection, accepted-presentation removal, latest-slot removal, and cleanup behavior. No queue, service, coordinator, timer, timeout, retry, fallback renderer, public API, or lifecycle owner was added.
- Exact regression `AcceptedCompletionWaitsForExactPublicationBeforeStartingLatestSuccessor` follows production order: render completion, successful acceptance, delayed exact completion, successor offer, no successor operation/publication, exact completion, then one successor start and current-only acceptance. It first failed on the inherited candidate 0/1 in 155 ms by observing `# latest` start early. The first repaired-tree route failed at compile time on a local pattern-variable shadow and was immediately corrected without changing the causal strategy. Initial repaired proof passed 1/1 in 185 ms; the final deterministic existing-slot-operation proof passed 1/1 in 84 ms. Existing class coverage supplies completion-before-acceptance proof through callbacks that call `Complete(true)` before later successful acceptance.
- Final focused/affected proof passed on the repaired source and deterministic test: complete coordinator class 16/16 in 376 ms; sidecar-aware `Risk=TranscriptRendering` 126/126 in 21 seconds after verifying the existing app-local sidecar was current; canonical fast 2,542 passed with 8 expected platform skips; serialized solution build succeeded with 0 warnings/errors in 4.92 seconds. Additive production repair is `a41c34b1`; deterministic test/harness repair is `907098ba`.
- Broad-proof repair chronology: the first post-hardening fast run failed `DescriptorArchiveRestoresNestedPromptWorkingFinalAndToolPresentation` because recalled model data had arrived but its visual subtree had not completed layout; exact rerun failed again, then passed after authoritative initial-model readiness plus the adjacent repository-standard four-layout-pass settle. The next full run exposed `RepeatedCompactionRendersPredecessorNestedAndNewestSummaryTopLevelExactlyOnce` reading zero initial rows after a fixed startup delay. Replacing that delay with the exact three-row readiness predicate made the consolidated pair pass 2/2 in 2 seconds; the next canonical fast run passed completely. These were test-harness synchronization repairs only, not production or strategy failures.
- Whole-unit scope check: the repair changes the existing coordinator, its focused regression, and only the two directly reached compaction test synchronization points before this evidence update. Consumer ordering, accepted presentation continuity, stale suppression, coalescing, clear/remove, epoch/lifetime/slot identity, fallback, trim, Runtime, upstream, sidecar pins/artifacts, and exact 1.18.13 proof remain unchanged. RuntimeSidecar and RuntimeLifecycle were not rerun because no edit reached those accepted mechanisms. Windows lifecycle/UI/private-session checks remain operator-owned and were not run from WSL. No push, remote-dev merge, protected-root mutation, upstream mutation, artifact rebuild, or cleanup occurred.

## Current Selected v1.18.13 Integration QA Evidence — 2026-08-05

- Parent integration commit `11c983be71796425c674493d0ac24ead73b48642` has exactly parents `c2c384cc61669ccae9688223096bfde178e609eb` and `4451f0e54d45803886309921d1d56aa36a5add2d`. Its tree preserved latest-dev Runtime/provider/catalog/atomic Task/event/normalization behavior plus the three-owner permission lifecycle and sole-slot Controls repair. Additive commit `856267013e2fc5fbeee40e3603c60141e31802d2` restores the selected-sidecar four-Read proof omitted during file-level integration and replaces two post-Stop `Ready`/delay test races with deterministic event/result fences; production source was unchanged.
- Final focused parent proof passed: Runtime direct/routed response, Stop, SSE fanout, exact Always nonmatch/no-progress, direct-question blocking, stale refresh, cancellation/reuse, and response ownership 19/19 in 1 second; the complete Controls publication coordinator passed 15/15 in 408 ms; SidecarEnsure identity/provenance passed 350 with one expected Windows-only skip in 16 seconds.
- Forced normalized selected-source provisioning passed from committed gitlink `b3b75ad85bd72f47922da996184b27e46a02e531` with Bun 1.3.14. The current artifact is `1.18.13-avalonia.dev`, portable RID `linux-x64`, executable `opencode`, size `180783232`, mode `0755`, SHA-256 `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187`, identity hash `8D28D29C0B5D2116794924B8CAE3AA0D20E91481D06D8BE4902B72B97FB1AB3F`, normalization schema 2, and authoritative workspace `packages/opencode`. Cache, cumulative app, and DebugHost executable bytes agree; their stamps and detached authorities identify the same source/version/RID/hash.
- Exact selected-sidecar four-Read/Stop/new-turn/successor proof passed 1/1 in 4 seconds. It observed four authoritative interaction revisions and four Read activities behind one singular approval, Stop to zero old interactions and four terminal tool states without old sentinel execution, then a fresh two-request turn where the first approval exposed its successor before return and only the approved Read executed. PATH was poisoned and source-launch/upstream-root substitution disabled by the test.
- Exact selected-sidecar atomic Task receipt/resume/isolation/pagination parity passed 1/1 in 6 seconds, supplementing the preserved upstream `ToolCallSlot`/Task-admission source and combined lifecycle/atomic proof.
- Final serialized validation: solution build passed with 0 warnings/errors in 4.68 seconds; the first canonical fast run failed 1 after 1,438 Runtime passes because a latest-dev test used already-true `Ready` as a post-event fence; exact repaired siblings passed 2/2 in 511 ms and the full fast suite reproved 2,541 passed with 8 expected platform skips; `Risk=TranscriptRendering` passed 125/125 in 21 seconds; `Risk=RuntimeSidecar` passed 71/71 in 1 minute 45 seconds; `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds. All commands ran serially through repository routes.
- Final docs maintenance passed `git diff --check`, the Markdown conflict-marker scan, local-link validation, targeted pending-gate/current-identity/old-identity scans, gitlink/Runtime/SidecarEnsure agreement, exact ignored-artifact manifest verification, and high-confidence outgoing secret-pattern scans. The remaining v1.16 matches occur only in the explicitly historical sections below.
- Windows `Risk=RuntimeWslLifecycle`, the private original Windows session, and interactive UI were not run from WSL and remain operator-owned. Real-provider/model-response evaluation is not applicable. No push, remote-dev merge, protected-root mutation, cleanup, compatibility shim, fallback, retry, polling, timeout, protocol, EventV2/Runner/processor redesign, or alternate owner was introduced.

### Current ignored selected-artifact manifest

These generated proof artifacts are retained in the assigned worktree and intentionally ignored, not parent commit inputs or release payloads. Provenance is committed parent gitlink/source `b3b75ad85bd72f47922da996184b27e46a02e531`, exact dev version `1.18.13-avalonia.dev`, portable RID `linux-x64`, forced normalized selected-source provisioning, and the bytes/stamps inspected after DebugHost staging.

| Path | Kind/mode | Size | SHA-256 | Intended status |
| --- | --- | ---: | --- | --- |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187` | ignored selected-source cache proof; retain |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | regular `0600` | `2454` | `0E72A7D1345B5544E0EB1092C6792BAE9E9244E17CA4ED03DBEEC457ED20BEC9` | ignored cache provenance proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187` | ignored forced cumulative app proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular `0600` | `2567` | `ABA98BAF08639D4E67512A4B7FAA07625AA3C07DEBA185DCB2D60C99B01B9E11` | ignored cumulative app provenance proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | regular `0600` | `231` | `87D9ADC4C26587101A22690E69C1068D93396E2E3B8C5BDA15ED8722FA30BA64` | ignored detached cumulative app authority; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187` | ignored supported app-local proof; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular `0600` | `2580` | `2BCE9CA1DD30D34C635D403A901EF72A80165DCB4C849E994662B2A730835D39` | ignored app-local provenance proof; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | regular `0600` | `231` | `87D9ADC4C26587101A22690E69C1068D93396E2E3B8C5BDA15ED8722FA30BA64` | ignored detached app-output authority; retain |

## Historical QA Evidence — Earlier 1.16 Candidate, 2026-08-05

Everything in this section through the earlier local handoff is retained for failure/repair chronology only. Identities `4123ddab...`, `8befb640...`, version `1.16.2-avalonia.dev`, and their executable/stamp hashes are not current selected-source or artifact proof after the v1.18.13 integration.

- Gate A: `bun test test/session/tools-abort.test.ts --timeout 30000` passed 2 tests/13 assertions. Gate B focused upstream matrix passed 103 tests/191 assertions; terminal-publication interruption and accepted disposal/reload proofs passed. Final upstream focused suite passed 103/103 after formatting; current-platform build and binary smoke passed.
- Direct upstream `bun run typecheck` remains **failed** with nine inherited errors in untouched files/tests (ACP/event, stream transport, TUI SDK context, MCP, task tool, two HTTP SDK signal cases, and two compaction processor-shape cases). Owned-file type errors were repaired; current-platform build and focused source tests are the supported candidate proof. No untouched typecheck file was edited.
- Gate C passed 7/7 initially and again after QA repair (final rerun 638 ms). The first `RUNTIME-CURRENT-01` proof returned the resolved first approval; narrow serialization of only exact approval/question response fanout/merge repaired it. An over-broad Stop lock timed out at the unchanged 90-second watchdog and was removed.
- Selected-sidecar attempts retained for failure accounting: attempt 1 let a non-tool title request consume the scripted response; attempt 2 created four tools but the permission diagnostic did not report four; attempt 3 proved that diagnostic count was zero; attempt 4 passed four-request Stop but timed out on the same unsuitable counter during two-request advancement. The transferred revision-count test then failed because its provider matched the historical Stop prompt before the current prompt, and after that repair failed because old and legitimately approved new requests shared sentinel files. Both harness defects were corrected without changing production ownership.
- Final exact selected-sidecar proof passed 1/1 in 2 seconds after the final Runtime repair. The app-local `linux-x64` stamp identifies `1.16.2-avalonia.dev`, parent gitlink/upstream source `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee`, executable `opencode`, and normalized selected-source build provenance. The proof observed four authoritative Permission revisions/four Read activities/one singular approval, Stop to Ready, four terminal old activities, zero old pending interactions, no old sentinel execution, a later two-request turn, immediate successor after one approval, execution of only that approved new Read, and no execution of the still-pending second Read. PATH was poisoned and source-launch/upstream-root substitution disabled, excluding fake, official, ambient, and source-checkout substitution.
- Broad QA first found nine Runtime failures. Two were production closure gaps inside the existing Runtime owner: interaction-only refresh did not reapply cached status, and restored presentation could clear locally despite an attached authoritative request. Seven were stale synchronous-refresh harness expectations. Focused reruns passed 6/9 then 3/3; the original nine are all dispositioned. One prior parallel .NET run's `OpenCodeAvalonia.Controls.dll` lock `IOException` remains classified as an avoided overlapping-command artifact; all continuation commands were serial.
- The pre-Controls solution build passed with 0 warnings/errors in 4.13 seconds. The pre-repair `Risk=RuntimeSidecar` passed 69/69 in 1m04s and `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds. Windows `Risk=RuntimeWslLifecycle` and the private original Windows session were **not run** from WSL and remain operator-owned.
- The first required fast suite **failed** after Runtime passed 1,406 with 8 expected skips: existing Controls test `NotificationCompletionCanDelayTheLatestSuccessorWithoutPublishingStaleText` failed in the broad run and exact rerun (0/1, 47 ms), observing two render starts instead of one. This was the admitted `CONTROLS-FAST-01` starting issue; it did not count as a failed QA completion attempt.
- `CONTROLS-FAST-01` root cause was local lifecycle/order ambiguity in the existing slot owner: `GetOrSchedule` admitted a successor whenever idle without distinguishing synchronous `_renderAvailable` callback re-entry from a later update while the exact publication completion remained pending. The repair retains the coordinator, gate, slot, completion callback, and coalescing; it records callback thread ownership around the synchronous notification in `try/finally`, permits only that callback's synchronous re-entry, and otherwise waits for completion. The original exact test passed 1/1 in 45 ms (29.494-second final supervised route), and the full coordinator class passed 14/14 in 397 ms (10.313-second final route), covering reentrant second-then-third ordering, coalescing, stale results, accepted/pending publication, clear/remove, trim pressure, lifetime/epoch, and slot incarnation.
- Matching `Risk=TranscriptRendering` passed 124/124 in 22 seconds (32.427-second final helper route). Final solution build passed with 0 warnings/errors in 3.998 seconds. Final canonical fast passed 2,501 with 8 expected Windows/platform skips in 2m49.773s. Final `Risk=RuntimeSidecar` passed 69/69 in 1m01s (1m13.440s helper route), and final `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds (44.725-second helper route). Every command ran serially.
- Final artifact inspection reconfirmed app-local and cache stamps plus detached authority for `linux-x64`, exact dev identity `1.16.2-avalonia.dev`, normalized selected source and parent gitlink `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee`, executable `opencode`, and matching selected executable digest. Runtime/SidecarEnsure pins, current contract/reference/decision wording, and upstream checkout remain aligned to that exact commit. Ignored build, test, and sidecar outputs are classified as reproducible validation artifacts and are not handoff files.

## Historical Consolidated QA Review Repair Evidence — Earlier 1.16 Candidate, 2026-08-05

- `QA-PROOF-01`: the new actual ToolRegistry-to-SessionTools plugin test passed 1/1 with 11 assertions after formatting; the complete ordinary/MCP/plugin/Permission/Question focused matrix passed 114/114 with 220 assertions. It proves nested `pluginCtx.ask`, exact callback-signal abort, request removal, callback rejection and single settlement, late reply `Permission.NotFoundError`, no post-permission sentinel, repeated abort, and pre-abort with no registration or plugin execution. The first command could not start because non-interactive `PATH` omitted Bun; the repo-authorized existing `$HOME/.bun/bin/bun` route was used. The first harness shape then hit its own 2-second deadline because the resolved build agent did not force the intended ask rule; the corrected test uses an empty test ruleset and the existing one-second request-observation bound. Production source was unchanged. Current-platform upstream build/binary smoke passed at `1.16.2-avalonia.dev`; direct `bun run typecheck` retained the same nine inherited untouched-file/test errors and no candidate-owned error. Additive upstream commit is `8befb640f9a903576f4c9586ed49fc813ade60f1`.
- `CONTROLS-QA-01`: the composed regression passed 1/1 (40 ms final individual run). It schedules `# second` synchronously from the first callback while retaining first publication, schedules `# third` after callback return while second is active, proves second completion does not start or publish third, completes first publication, then proves third starts exactly once and only third is accepted. The prior delayed-publication and callback-continuation tests each passed 1/1 (48 ms and 47 ms final individual runs); the combined publication trio passed 3/3 in 75 ms; the final coordinator class passed 15/15 in 392 ms. The first direct gate patch exposed the callback sibling (0/1, 5 seconds); eagerly clearing completed results then exposed three accepted-result/class siblings (12/15 passed, 3 failed, 3 seconds). The final same-owner shape keeps completed-result acceptance and exact publication completion as separate fields in the existing slot, applies one eligibility predicate to `GetOrSchedule` and stale/non-notification completion, and adds no queue, service, timeout, retry, fallback, renderer, or coordinator.
- Exact source/artifact intake: parent candidate `faa21556d6d77a1539b1bebebf30c00a4f76bb92` records gitlink and both operational pins at `8befb640f9a903576f4c9586ed49fc813ade60f1`. Focused SidecarEnsure passed 345 with one expected Windows-only skip in 14 seconds. The forced normalized selected-source workspace build passed; its command did not emit wall duration. The selected `linux-x64` app-local artifact is `1.16.2-avalonia.dev`, executable `opencode`, mode `0755`, size `150751360`, normalized-selected-source identity `4B1EF59E320BC46CF9BBFC0076BBA462291173C0762F4A32E7BC3F75ED7270FC`, and executable SHA-256 `B4D4AEDFEDE6B576AB2E5FA71FF621F242B7AC5E699EBF896B870F0ACAA008C3`; cache stamp and detached app-output authority agree.

  | Ignored selected-artifact proof path | Size | Mode | SHA-256 | Provenance and intended status |
  | --- | ---: | ---: | --- | --- |
  | `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | `150751360` | `0755` | `B4D4AEDFEDE6B576AB2E5FA71FF621F242B7AC5E699EBF896B870F0ACAA008C3` | Reproducible normalized-selected-source app-local executable; retained ignored validation output, not a handoff file. |
  | `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | `6805` | `0600` | `DA868F4439F948C13BC95A31C599FED72FBBEBCAD2DC95F0663FD506FD4FF60D` | App-local identity/provenance stamp for the exact executable; retained ignored validation output. |
  | `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | `230` | `0600` | `7271F692C610E8A3E2C65D2947E3F06AAA69DD7522CE4DAA425DE1106FC1A4ED` | Detached app-output authority matching source/RID/executable digest; retained ignored validation output. |
  | `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | `150751360` | `0755` | `B4D4AEDFEDE6B576AB2E5FA71FF621F242B7AC5E699EBF896B870F0ACAA008C3` | Reproducible repo-cache copy of the selected executable; retained ignored validation output. |
  | `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | `6679` | `0600` | `E76D2DEA134C616CA8FDD1090E3D88EDF0A805B61ECDC283A990027D448369D4` | Repo-cache identity/provenance stamp; retained ignored validation output. |
- Final selected-sidecar and parent proof: exact four-Read/Stop/new-request advancement passed 1/1 in 2 seconds; solution build passed with 0 warnings/errors in 4.19 seconds; canonical fast passed 2,502 with 8 expected platform skips (Core 36 in 122 ms, Runtime 1,406 with 8 skips in 43 seconds, Controls 602 in 1 minute, DebugHost 89 in 5 seconds, Zellij 327 in 46 seconds, LSP Broker 13 in 66 ms, LiveSmoke 24 in 872 ms, and Controls shaping 5 in 409 ms; the helper did not emit one aggregate wall duration); `Risk=TranscriptRendering` passed 125/125 in 21 seconds; `Risk=RuntimeSidecar` passed 69/69 in 1 minute 2 seconds; and `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds. Commands ran serially under repository watchdogs.
- `QA-RUNTIME-DOC-01`: `docs/architecture/current-state.md` names the current selected identity and labels the old Candidate B proof historical; the sidecar lock decision labels old candidate proof historical; `plans/README.md` routes this task to Plan v2; current Runtime, SidecarEnsure, contract, compatibility, immutable-launch decision, upstream investigation, gitlink, release identity, artifact stamp, and authority agree. Final reconciliation is docs/plan-only after the validated product candidate, so product test reruns are not applicable to that last wording mutation.
- Windows `Risk=RuntimeWslLifecycle`, the private original Windows session, interactive UI, and real-provider/model-response evaluation were not run. The first two remain operator-owned; interactive UI and model-response evaluation are outside this deterministic QA packet. Publication, merge, protected-root sync, cleanup, and push were not requested or performed.

## Historical Local QA Handoff

The prior local QA candidate at parent `1805cbcdb242a0871c8eb7fef2eae7bf6532e8f6` and upstream `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee` was reopened by the complete review wave. The repaired candidate lives in `/home/operator/source/repos/worktrees/stuck-read-permission-plan` on `ai/stuck-read-permission-plan`; parent candidate `faa21556d6d77a1539b1bebebf30c00a4f76bb92` plus the final additive docs commit record the complete unit, and clean upstream branch `avalonia/stuck-read-permission-lifecycle` is at `8befb640f9a903576f4c9586ed49fc813ade60f1`. The retained worktree is required while that upstream commit remains local-only. Publication, merge, protected-root synchronization, cleanup, Windows interop, and interactive UI launch were not requested or performed.

The implementation remains the reduction-first Plan v2 shape: exact tool Effect abort ownership, Permission/Question map-plus-Deferred settlement, existing Runtime refresh coordination, and the separately admitted local Controls publication-order repair. No EventV2, processor V1/V2, Runner, workflow-provider, destructive-route, protocol, tombstone, timeout, retry, polling, alternate reducer, second render coordinator, or fallback mechanism was added.
