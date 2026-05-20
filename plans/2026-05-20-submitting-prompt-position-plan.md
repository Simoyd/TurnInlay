# Submitting Prompt Inline Status Placement Plan

Date: 2026-05-20

Status: Planned; implementation intentionally not started.

## User-Visible Goal

After a prompt is submitted, the transient `Submitting prompt...` inline activity row must never appear above the submitted user prompt bubble. During the pending-submit window, the prompt bubble should appear first and the submitting/activity indicator should be below it until real assistant output or another terminal state takes over.

## Scope

- Product control/runtime planning only; no implementation in this work unit.
- Fix target is the reusable `OpenCodeControl` transcript presentation path unless implementation proof reveals a runtime notification-order regression.
- Preserve the landed submitted-prompt de-duplication behavior and optimistic prompt display.
- Preserve assistant/tool activity display, compaction projection, working rows, scroll follow, retry/copy affordances, rollback, cancellation, and host-owned session support.
- Do not add sample-host-only runtime workarounds.

## Three xhigh Investigation Lanes

The task tool does not expose explicit model/reasoning selectors; per `docs/architecture/current-state.md`, each lane used a read-only `investigate` subagent prompt carrying the requested `gpt-5.5`/`xhigh` intent.

| Lane | Task/session id | Scope | Key finding |
| --- | --- | --- | --- |
| Runtime timeline | `session-id-0924` | Runtime `SubmitAsync`, optimistic message, events, refresh/snapshot paths | Runtime applies the optimistic user message and then notifies `Transcript | State | Capabilities`; the observed wrong order is not caused by runtime inserting the prompt after the status. |
| Control projection/rendering | `session-id-0923` | View-model host selection, XAML placement, transcript projection, scroll implications | `SyncInlineThinkingIndicator()` selects the last assistant-only host, so after a new user prompt is appended the indicator can remain attached to the previous assistant row and render before the new prompt. |
| Test/proof matrix | `session-id-0922` | Existing controls/runtime tests and timing scenarios | Add control tests that simulate pending submit and both event orderings, plus a runtime notification-order guard; existing test helpers can support this with small test-only extensions. |

## Current Evidence

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:495-519` calls `ApplyOptimisticSubmittedMessageAsync(...)` before the first submit notification and sends a combined `Transcript | State | Capabilities` change.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:858-915` sets state to `Running` / `Submitting prompt...`, appends/upserts the optimistic user message, and reapplies transcript mutation under the state lock.
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:819-832` picks `Messages.LastOrDefault(message => message.CanHostInlineThinkingIndicator)` whenever `IsThinking` is true.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageViewItem.cs:81` currently makes only assistant rows eligible for the inline thinking indicator.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:557-563` renders `InlineThinkingIndicatorCard` inside the selected message template after that message content. If the selected host is the previous assistant row, the card appears before the newer submitted user prompt row.

## Root-Cause Synthesis

The remaining visual glitch is an inline-indicator host-selection bug, not a transcript ordering or duplicate-prompt bug.

The normal pending-submit transcript shape is:

1. previous conversation rows,
2. newly appended optimistic user prompt row,
3. no current-turn assistant row yet.

Because only assistant rows can host the inline indicator, the pending `Submitting prompt...` card attaches to the previous assistant row and is rendered inside that older row. That produces the screenshot-visible frame where `Submitting prompt...` is above the new user prompt.

## Implementation Plan

1. Keep runtime production behavior unchanged initially.
   - Add a runtime test guard for notification ordering, but do not rewrite runtime event flow unless the guard fails.
   - Preserve same-ID optimistic prompt adoption, rollback tombstones, cancellation, and refresh behavior from the landed duplication fix.

2. Replace the broad assistant-only inline indicator host selection with a small control-local host resolver.
   - Target: `OpenCodeControlViewModel.SyncInlineThinkingIndicator()`.
   - Add a narrow private/static helper such as `ResolveInlineThinkingIndicatorHost(...)` in `OpenCodeControlViewModel` or keep the logic inline if it remains small.
   - Preferred selection rule:
     1. if not thinking, no host;
     2. if the resolved activity text is `Submitting prompt...` and the latest realized transcript row is not a real user prompt row, hide the inline indicator instead of attaching it to a previous assistant row;
     3. if the latest realized transcript row is a real user prompt row, host the indicator on that row so it renders below the prompt;
     4. otherwise host the latest assistant row as today.

3. Define "real user prompt row" narrowly to avoid synthetic rows stealing activity.
   - A user row is eligible only when it has real prompt content blocks such as `IsText` or `IsFile`.
   - Exclude synthetic projection rows such as `oca-original-prompt:*`, compaction summaries, working rows, protocol notices, generated context, and display-only original prompt blocks.
   - Do not simply make every `OpenCodeMessageRole.User` row eligible.

4. Keep `OpenCodeMessageViewItem` surface narrow.
   - Either replace `CanHostInlineThinkingIndicator` with two focused internal predicates (`CanHostAssistantActivityIndicator`, `CanHostPendingPromptActivityIndicator`) or keep the broader host decision in `OpenCodeControlViewModel` using existing `Blocks`/`Role` data.
   - Avoid widening public control contracts or adding runtime DTO flags.

5. Leave XAML structure alone unless tests show alignment is wrong.
   - The current card location inside a row is useful: when hosted by the submitted user prompt row, it naturally renders below that prompt.
   - Do not reorder the `ItemsRepeater`, create a global footer row, or move working/compaction detail regions for this fix.

6. Make host-provided sessions robust to timing inversions.
   - If an external `IOpenCodeSession` raises `State`/`Submitting prompt...` before it raises the matching prompt transcript, the control should not show `Submitting prompt...` above the previous assistant row for that interim frame.
   - Once the prompt arrives, the indicator should appear below it.

## Test Plan

### Must Add

| Test | Project/file | Purpose |
| --- | --- | --- |
| `SubmittingPromptStatusRendersBelowSubmittedUserPromptWhileSubmitIsPending` | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` | Simulate pending submit with prior assistant + new user prompt + `Running` / `Submitting prompt...`; assert the submitted prompt row hosts the indicator, previous assistant does not, and the card's Y position is below the prompt bubble. |
| `SubmittingPromptStatusWaitsForPromptWhenStateChangeArrivesFirst` | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` | Simulate state/status before transcript for host-provided sessions; assert no frame shows `Submitting prompt...` on the previous assistant row, then assert it appears below the prompt after transcript arrives. |
| `SubmittingPromptStatusStaysBelowPromptWhenTranscriptChangeArrivesFirst` | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` | Simulate transcript before state; assert later status activation does not move the card above the prompt. |
| `SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification` | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` | Guard that built-in runtime still notifies the submitted prompt no later than the submitting state, ideally in the same combined change. |

### Should Add If Cheap

| Test | Project/file | Purpose |
| --- | --- | --- |
| `SubmittingPromptStatusStaysBelowWrappedPromptAtNarrowWidth` | Controls rendering/composer tests | Guard wrapping/narrow layout geometry for the first-frame user-visible case. |
| Synthetic original prompt/compaction regression | Controls projection tests | Ensure display-only `oca-original-prompt:*` user-shaped rows do not become pending-submit indicator hosts. |
| Long transcript bottom-follow smoke | `OpenCodeControlTests.TranscriptScroll.cs`, likely `Speed=Slow` / `Risk=TranscriptScroll` if added | Ensure the tail prompt + indicator remains bottom-followed without scroll jumps. |

### Test Helper Notes

- Extend `FakeSession` only with test-only methods for controlled pending-submit state:
  - append a user prompt message,
  - set state/status and raise selected `OpenCodeSessionChangeKind` values,
  - optionally gate `SubmitAsync` so the UI can be inspected while pending.
- Scope visual text lookup to the transcript inline indicator to avoid accidentally matching toolbar/header status text.
- Use existing helpers where possible: `ReadViewModelMessages`, `FindTranscriptTextBubble`, `GetBoundsRelativeTo`, `VisibleText`, dispatcher/layout waits, and named `InlineThinkingIndicatorCard` / `InlineThinkingIndicatorTextBlock` descendants.

## Validation Plan For Implementation

Run after code changes, not during this planning-only task:

1. Focused controls tests:
   ```bash
   dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"
   ```
2. Focused runtime prompt tests:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"
   ```
3. Controls transcript projection/rendering neighbors touched by the helper:
   ```bash
   dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptRendering|FullyQualifiedName~TranscriptProjection"
   ```
4. Standard fast suite:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"
   ```
5. If a slow scroll/bottom-follow test is added:
   ```bash
   dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"
   ```
6. Manual smoke after implementation:
   - DebugHost or Zellij SampleHost live submit.
   - Acceptance checkpoint: no observable frame where `Submitting prompt...` appears above the submitted user prompt; indicator remains below until assistant output/status transition.

## Risks And Guardrails

- Do not fix the glitch with broad same-text de-duplication, transcript row sorting, delayed prompt rendering, or a sample-only workaround.
- Do not make synthetic user-shaped rows activity hosts; compaction/original-prompt display-only rows are not current pending prompts.
- If the inline card looks visually left-biased below a right-aligned user prompt, handle that as a small XAML alignment follow-up only after the ordering fix is proven.
- Headless geometry tests are proxies for compositor timing; manual DebugHost/Zellij smoke remains the final visual confidence step.
- Host-provided sessions may emit state and transcript changes in either order, so the control fix should be robust even if the built-in runtime already emits the combined event safely.

## Flat Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Created protected-root task worktree for planning-only write | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-submitting-prompt-position-plan` on branch `ai/submitting-prompt-position-plan` |
| Ran three requested read-only xhigh investigation lanes | Done | `session-id-0924`, `session-id-0923`, `session-id-0922` |
| Inspected relevant runtime/control/test files | Done | Files and line ranges recorded in Current Evidence |
| Created implementation plan without changing product code | Done | This file |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Visual no-frame acceptance | Proving there is no user-visible frame with `Submitting prompt...` above the submitted prompt | Manual DebugHost/Zellij visual smoke after implementation | Headless tests can check controlled dispatcher/layout states but cannot prove every compositor frame in the live app | Use headless ordering tests plus later manual smoke; do not claim live no-flicker proof until manual validation occurs | Not yet requested for this planning-only task | Open for implementation phase | Add tests and implementation first, then ask for/record manual acceptance checkpoint if needed |
