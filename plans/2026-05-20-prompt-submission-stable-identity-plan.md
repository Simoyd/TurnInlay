# Prompt Submission Stable Identity Plan

Date: 2026-05-20

## Status

- Phase: first mandatory implementation slice plus review must-fix refresh rollback correction applied locally and independently validated; broader stable public/raw ID rewrite remains deferred.
- Last updated: 2026-05-20.
- Current confidence: First mandatory same-ID runtime slice is implemented with focused regression coverage for SSE and refresh acceptance/rollback paths. Post-must-fix review approved with no remaining must-fix findings, automated validation passed, and implementation did not reach the broader stable public/raw ID compatibility gate. Current-RID sidecar smoke and manual visual no-flicker proof remain blocked/not run, so no live visual closeout is claimed.
- Current routing: this plan supersedes `plans/2026-05-19-submitted-prompt-duplication-fix-plan.md` and `plans/2026-05-20-prompt-boundary-stability-plan.md` for current prompt-duplication work. Those earlier plans remain historical evidence only.

## User Request

The user reported that the submitted-prompt duplication is still happening after two prior fixes and provided screenshots showing:

- a submitted user prompt bubble still visible while the status row says `Submitting prompt...` or `Working`; and
- in one frame, the same prompt text appears twice inside the same user bubble (`test` on one line and `test` on the next).

The user explicitly requested four `xhigh` investigation agents, a step-back root-cause analysis, a robust solution plan, and a new Markdown plan in the repo. The user explicitly said not to implement yet.

Follow-up implementation authorization was later given for the first mandatory slice only: reproduce and fix the same-message-ID real-part adoption gap that can render one submitted prompt bubble as `test` plus newline plus `test`, preserve rollback/cancel/repeated same-text semantics, add focused proof, and update this plan ledger without committing, pushing, merging, or cleaning up.

## Scope

- Root-cause the remaining prompt duplication and working/status visual instability across runtime state, sidecar event semantics, control projection, and validation gaps.
- Plan a robust implementation under reusable `src/` runtime/control layers and matching tests.
- Implement the authorized first mandatory slice only: same-message-ID submitted-prompt slot adoption for SSE and refresh paths, failed-POST rollback preservation until real-part acceptance, focused runtime/control proof, and plan ledger updates.
- Leave the broader stable public/raw ID rewrite, live/manual sidecar proof, and UI visual closeout claims deferred until explicitly authorized and validated.

## Non-Goals

- No broad stable public/raw ID rewrite in this first implementation slice.
- No broad same-text transcript deduplication.
- No sample-host-only workaround.
- No visual masking that hides legitimate repeated prompts or historical same-text turns.
- No claim that fake-server tests alone prove the user-visible flicker is fixed.
- No public API expansion unless implementation evidence proves the control cannot be made stable through internal normalized IDs and alias maps.

## Four-Agent Investigation Record

| Lane | Task/session id | Scope | Key finding |
| --- | --- | --- | --- |
| Runtime prompt timeline | `session-id-0941` | Optimistic submit, pending IDs, provisional aliases, message/part updates, work-boundary interaction | Highest-confidence concrete defect: same-message-ID authoritative `message.part.updated` can insert a real sidecar text part next to the optimistic fake-ID text part, producing one bubble with `test\ntest`. |
| Control transcript projection | `session-id-0940` | `OpenCodeControlViewModel` projection, render state, synthetic rows, status/activity rows | Control faithfully joins adjacent text parts with newlines and can also synthesize original-prompt rows; runtime must guarantee one logical prompt and control must avoid two top-level representations of the same represented prompt source. |
| Sidecar event semantics | `session-id-0939` | Repo-known event/refresh semantics, diagnostic plans, fake-test blind spots | Fake tests modeled idealized ordering. Live sidecar may emit same-ID catch-up first, then different-ID or partial/no-part rows later, outside the narrow rollback/provisional window. |
| End-to-end architecture | `session-id-0938` | Runtime/control contracts, stable keys, status projection, validation strategy | Treat submit as an operation-level state machine with a stable presentation identity until terminal/settled; stop letting raw sidecar ID churn leak into public transcript/projection keys. |

## Max-Confidence Review Record

After the initial four-agent root-cause pass, the user requested max confidence. Six additional read-only `investigate` lanes reviewed the entire plan:

| Lane | Task/session id | Scope | Material finding |
| --- | --- | --- | --- |
| Runtime state model | `session-id-0930` | Submitted-prompt state feasibility, invariants, raw/public IDs | Use the existing generated `msg_...` submitted prompt ID as the stable public row where possible; keep a minimal public-to-raw alias map for actions if raw sidecar IDs diverge. |
| Diagnostics/proof | `session-id-0929` | Live sidecar diagnostics and manual proof | Current diagnostics can partially classify persistent duplicates but not the first duplicate frame or visual-only recycling; add retained per-frame runtime/control/visual snapshots before claiming visual completion. |
| Control projection | `session-id-0928` | Avalonia projection, status anchoring, row identity | Active status/inline activity anchoring must be a required control invariant: `Submitting`/`Working` must not attach to an assistant before the latest user prompt. |
| Test matrix | `session-id-0927` | Automated regression quality | Add part-level and stable-ID sequence assertions; row-count tests alone missed the `test\ntest` case. |
| Contracts/compatibility | `session-id-0926` | Public IDs, actions, host-facing DTOs | Default to no public API shape change, but explicitly define public message IDs as normalized OpenCodeAvalonia IDs and translate raw sidecar IDs internally for runtime-owned actions. |
| Sequencing/risk | `session-id-0925` | Smallest coherent implementation slice and overbuild risk | Do not implement the full stable-public-ID rewrite as one broad slice. First fix same-ID part adoption with an active-submit identity nucleus; gate broader raw/public rewriting separately. |

### Synthesized max-confidence defaults

- No human-needed product decision is required before implementation starts.
- First code slice must be narrow and fail-first: reproduce same-message-ID real-part adoption producing duplicate logical text parts, then fix that path.
- Add an internal active-submit identity nucleus immediately, but do not rewrite every runtime/public ID path until the same-ID part defect is covered and the required translation points are enumerated.
- If/when public IDs remain stable while raw sidecar IDs differ, treat public IDs as normalized OpenCodeAvalonia IDs, not host-supported raw sidecar route tokens; translate internally at runtime action/route boundaries.
- Required raw/public translation points include revert/undo, fork/child source IDs, parent IDs, approval/question message IDs, work boundaries, compaction/replay source IDs, snapshots/checkpoints, and external-open context fields when those paths cross raw sidecar IDs.
- Diagnostics must avoid raw prompt text by default; use IDs, kinds, lengths, hashes/previews, slot decisions, and retained frame samples. `includeText=true` / raw payload capture are escalation tools for manual repro evidence, not default logging.
- Control validation must include status-host identity and row/view identity stability, not just visible text counts.
- Fake-server tests are necessary but remain supplemental; live/manual current-RID proof blocks any claim that the visual flicker is fixed.

## Evidence From Current Code

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` seeds optimistic prompt part IDs as ordinal strings (`"0"`, `"1"`, ...) in `ApplyOptimisticSubmittedMessageAsync` while setting the session state to `Submitting prompt...`.
- `TryApplyPartUpdatedAsync` looks up incoming `part.id` in the live part ID list. If the sidecar sends a real ID for the same submitted message ID, the real ID does not match the optimistic fake ID, so the generic path can insert a second text part instead of replacing/adopting the optimistic part.
- `IsActivePendingSubmittedPrompt` rejects candidates whose ID equals `_latestSubmittedPromptMessageId`, so same-ID sidecar catch-up does not use the different-ID provisional alias path.
- `OpenCodeMessageRenderState` joins adjacent text parts with `Environment.NewLine`; therefore one runtime message containing two equivalent text parts renders exactly like the user's `test` / `test` bubble.
- Existing prior tests mostly proved one prompt row, not one logical prompt part. A runtime message can pass row-count assertions while still rendering duplicated text inside the row.
- The separate `Submitting prompt...` / `Working` row is a status/activity projection, not itself proof of a duplicate message; it is useful timing evidence that the duplicate appears during the active submit/turn transition.

## Root-Cause Synthesis

The remaining bug should be treated as an unstable identity model, not as a single missing text comparison.

### Primary hypothesis: same-ID part adoption gap

The screenshot with `test` twice in one bubble is best explained by a single public user message that contains two text parts with the same logical prompt text:

1. The runtime creates an optimistic user message with local part IDs `0`, `1`, ... .
2. The sidecar catches up using the same `messageID` but real sidecar `part.id` values.
3. Because same-ID catch-up is excluded from provisional aliasing, `message.part.updated` follows the generic path.
4. The generic path does not find the real part ID in the optimistic fake-ID list and inserts the real part.
5. The control renders both text parts as `test\ntest`.

This explains why prior row-level duplicate fixes could pass while the user still sees a duplicate.

### Secondary hypothesis: operation window too narrow

The previous implementation still centers identity around `_latestSubmittedPromptMessageId`, rollback membership, and text/part equivalence during a narrow active-pending window. Live sidecar ordering may produce:

- same-ID catch-up first, clearing or bypassing alias state;
- different-ID authoritative rows after the optimistic ID is no longer rollback-pending;
- no-part or partial-part refresh rows before full prompt parts arrive;
- delayed stale rows from a previous same-text submit;
- `/turns` facts that reference raw authoritative IDs while the public transcript still contains optimistic/local IDs.

Those shapes can expose two rows, churn projection keys, or destabilize prior `Working` boundaries even after the same-ID part issue is fixed.

### Tertiary hypothesis: control-level represented-source duplication

The control can create `oca-original-prompt:*` synthetic prompt rows for compaction/archive projection and renders every exposed text part by design. It should not broadly dedupe same text, but it should have identity-based invariants so one represented prompt source is not shown both as a raw user message and as a synthetic original-prompt row during active submit/current-turn instability.

## Robust Fix Architecture

### 1. Add mandatory live/failing-frame diagnostics before claiming completion

Before or alongside implementation, capture one failing submit with diagnostics sufficient to classify the first duplicate frame as one of:

- one runtime message with duplicate prompt parts;
- two runtime messages representing the same active submit;
- one runtime row plus one control synthetic row; or
- visual-only recycling/rendering state.

The diagnostic window should record submission generation, local prompt ID, raw sidecar message IDs, raw part IDs, alias decisions, public `session.Messages` IDs/roles/part summaries, `WorkBoundaries`, projected control row IDs, visible prompt block counts, status text, and raw SSE/refresh payload previews. Use the existing DebugHost diagnostic window endpoint where sufficient; add focused instrumentation in the later implementation pass if current diagnostics cannot prove the classification.

### 2. Introduce an internal submitted-prompt operation state machine

Replace ad hoc submitted-prompt tracking with an internal active-submit identity nucleus, eventually represented as a `SubmittedPromptTurnState` concept scoped to the active submit operation. The first implementation slice should keep this nucleus deliberately small while still tracking the pieces needed to adopt same-ID real parts safely. It should track at minimum:

- stable local submission generation ID;
- stable public prompt row ID used from optimistic submit through settle;
- raw sidecar message ID aliases, including same-ID and different-ID candidates;
- raw part ID to logical part-slot aliases;
- prompt part slots built from the submitted text/files/structured parts;
- preexisting message IDs so old same-text history cannot be captured;
- rollback state, accepted state, cancelled/superseded state, and terminal/settled state;
- raw-to-public ID rewrite map for events, refresh snapshots, `/turns`, parent IDs, and follow-up actions when implementation reaches the stable-public-ID rewrite gate.

The state should persist until the active turn is terminal/settled or the submit is explicitly rolled back/cancelled/replaced. Do not end the alias window merely because the optimistic message ID appears in a same-ID event.

### 3. Keep one stable public prompt identity

The public transcript should not swap from optimistic ID to authoritative sidecar ID during the active submit window if that churn can rebuild control rows or briefly expose both identities. The conservative compatibility default is:

- keep the stable public ID created for the submitted prompt;
- map all raw sidecar IDs to that stable public ID internally;
- rewrite parent IDs and `/turns` boundary IDs through the alias map before publishing; and
- translate public IDs back to raw sidecar IDs only at runtime/action boundaries that require raw IDs.

Public message IDs are normalized OpenCodeAvalonia IDs, not a supported raw-sidecar route contract for hosts. Keep raw sidecar IDs internal. If implementation proves this cannot be preserved without changing public DTO/API shape, pause and document the narrow public-contract decision before changing the contract.

Implementation must not half-apply this rule. If public IDs are kept stable after raw sidecar IDs diverge, the same slice must translate runtime-owned actions and host-facing message ID DTOs that cross raw sidecar boundaries.

### 4. Adopt same-ID real parts by logical slot, not by string ID order

For active submitted prompts, `message.part.updated` for the stable prompt ID or an aliased raw prompt ID must map the incoming real part ID to a logical prompt part slot before generic insertion:

- match by active submit generation and raw/public message alias;
- prefer exact known raw part alias;
- otherwise match the first compatible unaliased submitted part slot by structured type and normalized content/file target;
- replace/merge the optimistic part at that slot and record the real part ID;
- reject incompatible extra parts into normal transcript handling only after proving they are not the submitted prompt part;
- never insert a second equivalent submitted text part just because the real sidecar part ID differs from the optimistic placeholder.

This directly targets the `test\ntest` screenshot.

### 5. Normalize every event and refresh snapshot before publishing

All runtime inputs that can mutate transcript state should flow through the active submit state before `_liveMessages`, public `Messages`, or `WorkBoundaries` are published:

- `message.updated` with no parts or partial parts should remain hidden/provisional if it represents the active submit.
- `message.part.updated` and `message.part.delta` should resolve raw message/part aliases first.
- Refresh snapshots should coalesce active-submit candidates even if same-ID catch-up already happened.
- `/turns` facts should rewrite raw prompt/assistant parent IDs through the alias map before validation/projection.
- Stale prior-submit candidates should be tombstoned or scoped to their original generation so same-text resubmits remain distinct.

The invariant is: during every `Changed` notification, public state exposes at most one representation of the active submitted prompt.

### 6. Stabilize control projection with identity invariants, not text masking

Control changes should be secondary and evidence-driven. Add or keep control-side safeguards that are based on IDs/source representation rather than text equality:

- diagnostic assertion/logging for duplicate projected IDs and duplicate represented prompt source IDs;
- suppress an `oca-original-prompt:*` row only when its source/alias is already represented top-level;
- keep the pending activity/status row keyed by the active submit/turn so it does not attach to an unstable previous assistant row or any assistant before the latest user prompt;
- verify row/view identity stability across submit alias transitions by projected IDs, row object reuse, collection-change shape, and prompt block counts;
- verify `OpenCodeMessageRenderState` still renders legitimate repeated text, while runtime tests ensure submitted-prompt parts are not duplicated accidentally.

Do not add a generic `test`-equals-`test` visual dedupe.

## Implementation Phases For The Later Fix

### Phase A: classification and fail-first regression harness

- Add a failing fake-server regression for same-ID real part adoption that currently produces one message with two equivalent text parts. This is the first mandatory gate because it directly matches the `test` / `test` bubble.
- Assert one public user message, exactly one logical submitted text part, no joined duplicate plain-text source, and the invariant on every `Changed` snapshot.
- Add focused diagnostic capture around submit generation, alias decisions, raw/public IDs, part-slot aliases, projection rows, represented-source IDs, status-host row ID, and visible prompt block counts.
- Add an end-to-end control/headless proof that detects one visible prompt bubble and forbids duplicate logical submitted-prompt rendering unless the submitted prompt literally contained that newline or intentional repeated structured parts.

### Phase B: active-submit identity nucleus and same-ID adoption

- Add `SubmittedPromptTurnState` or equivalent narrow internal data structure with generation, public submitted message ID, submitted part slots, preexisting message IDs, raw message aliases, raw part ID by slot, and accepted/cancelled/superseded state.
- Route submit, same-ID `message.updated`, and `message.part.updated` through the state first.
- Add same-ID part-slot adoption before generic insertion.
- Define same-ID acceptance and rollback transitions explicitly: failed POST before proven sidecar acceptance rolls back; failed POST after equivalent authoritative parts or another accepted-success condition keeps one accepted prompt.
- Preserve existing different-ID provisional alias behavior unless it can safely reuse the slot map without widening scope.

### Phase C: generation, repeated-submit, and cancellation hardening

- Track submit generations so stale same-text rows from prior attempts cannot attach to the current submit.
- Ensure cancel/rollback/supersede transitions expire only the intended generation and aliases.
- Preserve legitimate repeated same-text user turns as separate turns once each submit becomes accepted/settled.
- Add same-ID `message.part.delta` handling only if diagnostics or implementation routing shows deltas can touch active submitted prompt parts; otherwise keep it explicitly deferred.

### Phase D: stable public/raw ID rewrite gate

- Only after the active-submit nucleus is passing, decide whether the implementation must keep stable public IDs after raw sidecar IDs diverge.
- If yes, implement the raw-to-public/public-to-raw map end to end for refresh snapshots, parent IDs, `/turns`, revert/undo, fork/child source IDs, approval/question message IDs, compaction/replay source IDs, snapshots/checkpoints, and external-open context fields.
- Update `docs/reference/control-contract.md` to state that message IDs exposed by the built-in runtime are normalized OpenCodeAvalonia IDs and are not guaranteed raw sidecar route tokens.
- If no raw/public divergence remains after same-ID adoption, record why this gate was unnecessary for the current fix and leave broader stable-ID normalization deferred.

### Phase E: control projection proof and minimal hardening

- Add projection diagnostics/invariants for represented prompt source identity.
- Hide synthetic original-prompt rows only when an alias/source ID is already visible.
- Add a required status-host invariant: active submit/status UI must not attach to a previous assistant before the latest user prompt.
- If runtime public state is proven stable but the UI still flickers, add a stable active-turn status projection key; otherwise avoid production control masking.

### Phase F: live/manual validation closeout

- Run focused fake-server regressions and control headless tests.
- Run the fast non-slow suite.
- Run current-RID sidecar-backed smoke with the repo-selected custom sidecar.
- Run manual DebugHost or Zellij SampleHost visual smoke with diagnostic capture and screen observation.
- Do not claim the user-visible issue fixed until the live/manual visual proof is recorded or the user explicitly accepts a narrowed automated-only scope.

## Regression Test Matrix

| Layer | Scenario | Expected proof |
| --- | --- | --- |
| Runtime | Same message ID, optimistic fake part ID, incoming real text part ID with identical text | One public message, one logical text part, no `test\ntest` render source. |
| Runtime | Same message ID, incoming real part differs only by normalization/format metadata | Optimistic slot is replaced/merged, not appended. |
| Runtime | Same-ID `message.updated` without parts followed by POST failure, then equivalent real parts followed by POST failure | Rollback remains possible before proven acceptance; after proven sidecar acceptance the prompt remains once. |
| Runtime | Different authoritative message ID arrives after same-ID catch-up | Still maps to the active submit generation or is rejected as stale; never exposes two active prompt rows. |
| Runtime | `message.updated` with no parts, then delayed `message.part.updated` | Public transcript remains one stable prompt row across every `Changed` snapshot. |
| Runtime | Refresh snapshot contains no-part, partial-part, then full authoritative prompt | No duplicate row or duplicate part; raw IDs map to stable public ID. |
| Runtime | `/turns` references raw authoritative prompt ID | Boundary validation/projection uses rewritten public IDs and does not uncollapse prior completed `Working` spans. |
| Runtime | Stable public ID sequence during active submit | Every `Changed` snapshot exposes the same public prompt ID/key until a documented settle/translation point. |
| Runtime | Cancel then same-text resubmit while stale first-submit SSE arrives | Two legitimate attempts remain distinct; stale first-submit row cannot attach to the second generation. |
| Runtime | Failed POST before acceptance vs failed POST after authoritative acceptance | Before acceptance rolls back; after acceptance keeps one accepted prompt. |
| Runtime | Structured text/file/agent parts with non-lexical sidecar IDs | Part-slot aliases preserve order and replace correct slots. |
| Controls | Runtime emits same-index alias transition | `OpenCodeControlViewModel.Messages` and visible blocks show one user prompt before/after dispatcher/layout turns. |
| Controls | One message has duplicate text parts | Test reproduces `test\ntest`, proving why runtime part uniqueness matters. |
| Controls | Active submit/status after latest user prompt | Status/inline activity is keyed to the active submit/turn and is not hosted by a previous assistant before the latest user prompt. |
| Controls | Alias transition row identity | Projected IDs, row object references, collection-change shape, and prompt block counts remain stable enough to avoid visible duplicate/flicker. |
| Controls | Synthetic `oca-original-prompt:*` source already visible via raw/alias prompt | One represented prompt source appears top-level; same-text unrelated history remains visible. |
| Diagnostics | Submit trace across failure window | Trace records raw/public IDs, alias decisions, part-slot aliases, duplicate prompt counts/hashes, status key, projection row IDs. |
| Live/manual | DebugHost/Zellij current-RID sidecar submit | Screen and diagnostics prove no duplicate prompt bubble and no prior `Working` flash during submit-to-working transition. |

## Validation Plan For Implementation Pass

- Focused runtime tests by exact new names from the matrix above.
- Existing submitted-prompt suite: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"`.
- Runtime turn/boundary suite: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Turns|FullyQualifiedName~WorkBoundary"`.
- Focused control projection/headless tests for duplicate visible prompt and synthetic original-prompt suppression.
- `OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln` for normal code changes when sidecar prerequisites are unavailable.
- `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Current-RID sidecar-backed runtime smoke when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` or app-local sidecar assets are available.
- Manual DebugHost/Zellij visual smoke with diagnostic window capture before claiming the visual flicker is fixed.

## Acceptance Criteria For The Later Fix

- During every runtime `Changed` notification from submit through settle, the active submitted prompt has exactly one public representation.
- The submitted prompt message does not contain duplicated logical prompt parts after same-ID real sidecar part adoption.
- The control renders exactly one user prompt bubble for the active submit and does not render `test\ntest` unless the user submitted that exact newline content.
- Prior completed `Working` spans remain collapsed/projected during active submit/current-turn instability.
- Same-text separate turns, cancellation, rollback, stale SSE, refresh races, reset/deletion, and session replacement semantics remain correct.
- Diagnostics can prove whether a future duplicate originates in runtime rows, runtime parts, control projection, or visual rendering.
- Live/manual sidecar proof is recorded, or any missing manual proof is explicitly marked as blocking the visual no-flicker claim.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create plan-only task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-duplication-root-cause-plan` on branch `ai/prompt-duplication-root-cause-plan`. |
| Run four xhigh investigation lanes | Complete | Read-only investigate sessions `session-id-0941`, `session-id-0940`, `session-id-0939`, and `session-id-0938`. |
| Synthesize root cause | Complete | This plan records same-ID part adoption gap, operation-window alias instability, and control represented-source risks. |
| Write robust plan | Complete | This file is the requested Markdown plan and records that implementation was initially out of scope until the later first-slice authorization. |
| Route current plan from index | Complete | `plans/README.md` routes current prompt-submission stable identity work to this plan and leaves earlier prompt-duplication plans as historical. |
| Run max-confidence review | Complete | Six additional read-only investigate lanes reviewed runtime state, diagnostics/proof, control projection, test matrix, contract compatibility, and sequencing risk. |
| Synthesize max-confidence findings | Complete | Plan now prioritizes same-ID part-slot adoption as the first mandatory slice, makes active status anchoring a required control invariant, and records normalized public ID/raw sidecar translation defaults. |
| Implement first mandatory same-ID runtime slice | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` now creates a narrow active submitted-prompt turn state with generation, public submitted message ID, submitted part slots, raw part IDs by slot, accepted state, and same-ID slot adoption before generic part insertion. The review must-fix additionally routes same-ID refresh snapshots through the same slot/acceptance rule before clearing rollback. |
| Add fail-first same-ID runtime regressions | Complete | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` includes same-ID SSE part adoption, failed-POST rollback after no-part SSE catch-up, failed-POST rollback after no-part same-ID refresh, equivalent SSE real-part acceptance after failed POST, and equivalent refresh real-part acceptance after failed POST. |
| Preserve rollback and repeated same-text scope | Complete | Same-ID `message.updated` or refresh snapshots without a compatible real part no longer prove acceptance or clear rollback; equivalent same-ID real-part adoption clears rollback and keeps one accepted prompt. Rollback tombstones the unaccepted optimistic message so a stale no-part refresh cannot re-add it during failure recovery. Existing `FullyQualifiedName~SubmittedPrompt` tests, including same-text history/cancel cases, passed. |
| Add focused control rendering proof | Complete | `TranscriptRenderingShowsDuplicateSubmittedPromptPartsAsJoinedLines` proves duplicate text parts render as `test` + `Environment.NewLine` + `test`; no control-side masking or public API change was added. |
| Stable public/raw ID rewrite gate | Deferred | This slice fixed same-ID adoption without public/raw message ID divergence. `docs/reference/control-contract.md` was not updated because public message ID semantics and host-facing DTO/API shape were unchanged. |
| Changed-file scope | Complete | Product/test/docs changes are limited to `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`, `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`, and this plan. |
| Record post-must-fix review | Complete | Independent review after the must-fix refresh rollback correction approved the slice with no remaining must-fix findings. |
| Run focused implementation validation | Complete | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPromptSameId"` passed 5/5. `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` passed 28/28. `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptRenderingShowsDuplicateSubmittedPromptPartsAsJoinedLines"` passed 1/1. |
| Run broader implementation validation | Complete | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings/0 errors. The first `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` run had one Avalonia headless teardown NRE in `RawExternalOpenClassificationOnlyTreatsHttpAndHttpsAsUrls`; exact failed-filter rerun passed 3/3, and the subsequent full fast-suite rerun passed Core 15, Runtime 269, Controls 204, DebugHost 21, and ZellijSampleHost 60. |
| Run docs/product validation | Complete | `git diff --check` passed and conflict-marker scan for edited `.cs`/`.md` files passed. Product validation passed focused same-ID, submitted-prompt, control rendering, solution build, failed-filter rerun, and full non-slow solution test routes listed above. |
| Prepare local handoff scope | Complete | This implementation lane is intentionally uncommitted per user instruction; coordinator/review lane owns any later commit, push, merge, cleanup, or closeout decision. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Product implementation | Behavior change to fix the bug | Explicit follow-up implementation request after plan review | User originally requested plan-only, then explicitly authorized first-slice implementation | Narrow same-ID slice only; no broad stable-ID rewrite | User authorized implementation for this slice | Resolved for first mandatory slice; broader phases remain out of scope | Coordinator/review lane should decide whether to continue later phases after reviewing evidence. |
| Live failing-frame evidence | Proving exact first duplicate source and visual no-flicker outcome | Current-RID sidecar assets and an operator/runtime environment that reproduces the screenshot | Manual DebugHost/Zellij visual proof was not run in this implementation lane | Fail-first fake-server runtime tests plus focused control render proof | Not provided yet | Blocking any claim that the live/manual visual flicker is fully fixed | Capture DebugHost/Zellij diagnostic window and screen recording with current-RID custom sidecar before claiming visual closeout. |
| Current-RID sidecar smoke | Runtime route/event proof against selected custom sidecar | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` or app-local current-RID sidecar assets | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset and no usable asset root was found | Use fake-server tests only as supplemental proof | Not bypassed | Blocked; no current-RID sidecar proof is claimed | Provide/build sidecar assets before final validation. |
| Public ID contract decision | Whether stable public local IDs can remain exposed while raw IDs are internally mapped | None for this same-ID slice | Same-ID adoption did not create public/raw message ID divergence or change host-facing DTO/API shape | Leave stable public/raw rewrite deferred; do not update `docs/reference/control-contract.md` until semantics change | Default accepted by plan synthesis | Deferred, not reached by this slice | Inspect and translate all runtime-owned action/DTO paths only if a later slice intentionally preserves public IDs across raw sidecar ID divergence. |
