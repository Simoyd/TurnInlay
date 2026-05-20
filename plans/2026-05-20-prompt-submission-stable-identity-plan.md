# Prompt Submission Stable Identity Plan

Date: 2026-05-20

## Status

- Phase: plan-only root-cause reassessment after the third observed failure; no product implementation has been made in this pass.
- Last updated: 2026-05-20.
- Current confidence: High that the previous implementation addressed only part of the identity problem. The screenshots strongly match a same logical prompt being represented by unstable message/part identities while the control faithfully renders the exposed state.
- Current routing: this plan supersedes `plans/2026-05-19-submitted-prompt-duplication-fix-plan.md` and `plans/2026-05-20-prompt-boundary-stability-plan.md` for current prompt-duplication work. Those earlier plans remain historical evidence only.

## User Request

The user reported that the submitted-prompt duplication is still happening after two prior fixes and provided screenshots showing:

- a submitted user prompt bubble still visible while the status row says `Submitting prompt...` or `Working`; and
- in one frame, the same prompt text appears twice inside the same user bubble (`test` on one line and `test` on the next).

The user explicitly requested four `xhigh` investigation agents, a step-back root-cause analysis, a robust solution plan, and a new Markdown plan in the repo. The user explicitly said not to implement yet.

## Scope

- Root-cause the remaining prompt duplication and working/status visual instability across runtime state, sidecar event semantics, control projection, and validation gaps.
- Plan a robust implementation under reusable `src/` runtime/control layers and matching tests.
- Write a durable Markdown plan only; do not change product code, tests, or runtime behavior in this pass.

## Non-Goals

- No product-code implementation in this plan-only pass.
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

Replace ad hoc submitted-prompt tracking with an internal `SubmittedPromptTurnState` concept scoped to the active submit operation. It should track at minimum:

- stable local submission generation ID;
- stable public prompt row ID used from optimistic submit through settle;
- raw sidecar message ID aliases, including same-ID and different-ID candidates;
- raw part ID to logical part-slot aliases;
- prompt part slots built from the submitted text/files/structured parts;
- preexisting message IDs so old same-text history cannot be captured;
- rollback state, accepted state, cancelled/superseded state, and terminal/settled state;
- raw-to-public ID rewrite map for events, refresh snapshots, `/turns`, parent IDs, and follow-up actions.

The state should persist until the active turn is terminal/settled or the submit is explicitly rolled back/cancelled/replaced. Do not end the alias window merely because the optimistic message ID appears in a same-ID event.

### 3. Keep one stable public prompt identity

The public transcript should not swap from optimistic ID to authoritative sidecar ID during the active submit window if that churn can rebuild control rows or briefly expose both identities. Prefer:

- keep the stable public ID created for the submitted prompt;
- map all raw sidecar IDs to that stable public ID internally;
- rewrite parent IDs and `/turns` boundary IDs through the alias map before publishing; and
- translate public IDs back to raw sidecar IDs only at runtime/action boundaries that require raw IDs.

If implementation proves stable public IDs are impossible without contract changes, pause and document the narrow public-contract decision before changing DTO/API behavior.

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
- keep the pending activity/status row keyed by the active submit/turn so it does not attach to an unstable previous assistant row;
- verify `OpenCodeMessageRenderState` still renders legitimate repeated text, while runtime tests ensure submitted-prompt parts are not duplicated accidentally.

Do not add a generic `test`-equals-`test` visual dedupe.

## Implementation Phases For The Later Fix

### Phase A: classification and regression harness

- Add focused diagnostic capture around submit generation, alias decisions, raw/public IDs, part-slot aliases, projection rows, and visible prompt block counts.
- Add a failing fake-server regression for same-ID real part adoption that currently produces one message with two equivalent text parts.
- Add an end-to-end control/headless proof that detects one visible prompt bubble and forbids a block plain text of `test\ntest` unless the submitted prompt literally contained that newline.

### Phase B: runtime stable submit state

- Add `SubmittedPromptTurnState` or equivalent narrow internal data structure.
- Route submit, `message.updated`, `message.part.updated`, deltas, removals, refresh, and `/turns` normalization through the state.
- Keep one stable public prompt row through optimistic, provisional, authoritative, refresh, cancel, rollback, and terminal transitions.
- Add same-ID part-slot adoption before generic insertion.

### Phase C: repeated-submit and cancellation hardening

- Track submit generations so stale same-text rows from prior attempts cannot attach to the current submit.
- Ensure cancel/rollback/supersede transitions expire only the intended generation and aliases.
- Preserve legitimate repeated same-text user turns as separate turns once each submit becomes accepted/settled.

### Phase D: control projection proof and minimal hardening

- Add projection diagnostics/invariants for represented prompt source identity.
- Hide synthetic original-prompt rows only when an alias/source ID is already visible.
- If runtime public state is proven stable but the UI still flickers, add a stable active-turn status projection key; otherwise avoid production control masking.

### Phase E: live/manual validation closeout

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
| Runtime | Different authoritative message ID arrives after same-ID catch-up | Still maps to the active submit generation or is rejected as stale; never exposes two active prompt rows. |
| Runtime | `message.updated` with no parts, then delayed `message.part.updated` | Public transcript remains one stable prompt row across every `Changed` snapshot. |
| Runtime | Refresh snapshot contains no-part, partial-part, then full authoritative prompt | No duplicate row or duplicate part; raw IDs map to stable public ID. |
| Runtime | `/turns` references raw authoritative prompt ID | Boundary validation/projection uses rewritten public IDs and does not uncollapse prior completed `Working` spans. |
| Runtime | Cancel then same-text resubmit while stale first-submit SSE arrives | Two legitimate attempts remain distinct; stale first-submit row cannot attach to the second generation. |
| Runtime | Failed POST before acceptance vs failed POST after authoritative acceptance | Before acceptance rolls back; after acceptance keeps one accepted prompt. |
| Runtime | Structured text/file/agent parts with non-lexical sidecar IDs | Part-slot aliases preserve order and replace correct slots. |
| Controls | Runtime emits same-index alias transition | `OpenCodeControlViewModel.Messages` and visible blocks show one user prompt before/after dispatcher/layout turns. |
| Controls | One message has duplicate text parts | Test reproduces `test\ntest`, proving why runtime part uniqueness matters. |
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
| Write robust plan | Complete | This file is the requested Markdown plan and explicitly forbids product implementation in this pass. |
| Route current plan from index | Complete | `plans/README.md` routes current prompt-submission stable identity work to this plan and leaves earlier prompt-duplication plans as historical. |
| Implement product fix | Not started | Explicitly out of scope for this user request. |
| Run docs-only validation | Complete | `git diff --check` passed and Markdown conflict-marker scan under `plans/` found no matches. Product tests are not applicable for this plan/index-only change. |
| Prepare local handoff scope | Complete | The only intended changes are this plan and the `plans/README.md` routing update; local commit evidence is reported by the coordinating agent final response. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Product implementation | Behavior change to fix the bug | Explicit follow-up implementation request after plan review | User explicitly said not to implement in this pass | Plan-only handoff | User requested plan-only | Blocked for this pass by user instruction | Wait for user approval before editing product code/tests. |
| Live failing-frame evidence | Proving exact first duplicate source | Current-RID sidecar assets and an operator/runtime environment that reproduces the screenshot | This environment has not supplied live sidecar/manual GUI proof during this plan pass | Four-agent source analysis plus planned diagnostics | Not provided yet | Blocking visual no-flicker completion claim | Capture DebugHost/Zellij diagnostic window and screen recording during implementation validation. |
| Current-RID sidecar smoke | Runtime route/event proof against selected custom sidecar | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` or app-local current-RID sidecar assets | Previously unavailable in this environment | Use fake-server tests only as supplemental proof | Not bypassed | Blocking sidecar-backed completion claim | Provide/build sidecar assets before final validation. |
| Public ID contract decision | Whether stable public local IDs can remain exposed while raw IDs are internally mapped | Evidence from implementation about action/route compatibility | Cannot decide safely until raw-action seams are inspected during implementation | Prefer internal alias map; pause if public contract change becomes necessary | Not yet needed | Open risk, not a blocker to planning | Record decision in docs/reference if implementation changes public contract. |
