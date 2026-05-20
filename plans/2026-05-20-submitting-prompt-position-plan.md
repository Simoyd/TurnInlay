# Submitting Prompt Inline Status Placement Plan

Date: 2026-05-20

Status: Implemented in task worktree; focused validation passed after brittle runtime guard refinement; manual GUI/no-frame proof not claimed.

## User-Visible Goal

After a prompt is submitted, the transient `Submitting prompt...` inline activity row must never appear above the submitted user prompt bubble. During the pending-submit window, the prompt bubble should appear first and the submitting/activity indicator should be below it until real assistant output or another terminal state takes over.

## Scope

- Product control/runtime implementation in the existing task worktree.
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

## Max-Confidence Review Lanes

The follow-up max-confidence pass ran five additional read-only `investigate` lanes against this plan.

| Lane | Task/session id | Scope | Material refinement |
| --- | --- | --- | --- |
| Host resolver/state machine | `session-id-0921` | Indicator host selection and pre-assistant statuses | Do not special-case only exact `Submitting prompt...`; a real tail user prompt should host pre-assistant activity until a later assistant/activity row exists. Hide exact `Submitting prompt...` when no prompt row exists. |
| Avalonia layout/UX | `session-id-0920` | Layout, geometry, scroll, accessibility | First implementation can keep XAML structure; add one geometry proof and avoid broad alignment changes. Consider dynamic automation text for the indicator while touching it. |
| Runtime ordering | `session-id-0919` | Runtime notification order, rollback, cancellation | Keep runtime production code unchanged unless a broad guard fails; control must handle host sessions that emit state/transcript in either order. |
| Projection edges | `session-id-0918` | Compaction, generated context, synthetic rows, file prompts | A blocks-only `IsText || IsFile` predicate is too broad; eligibility should be computed from source message semantics, including file-only prompts and excluding generated context/synthetic/compaction rows. |
| Validation/proof | `session-id-0917` | Test sufficiency and flake risk | Promote synthetic-row and file-only prompt cases to must-add; use broad runtime guard, exact focused test filters, build, fast suite, and manual smoke for final no-frame confidence. |

Synthesis: no human-needed product decision or true blocker remains. The main plan correction is to compute a narrow internal pending-prompt eligibility flag from raw message parts/projection source, not from rendered blocks alone, and to cover post-submit pre-assistant statuses beyond the exact `Submitting prompt...` string.

## Current Evidence

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:495-519` calls `ApplyOptimisticSubmittedMessageAsync(...)` before the first submit notification and sends a combined `Transcript | State | Capabilities` change.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:858-915` sets state to `Running` / `Submitting prompt...`, appends/upserts the optimistic user message, and reapplies transcript mutation under the state lock.
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:819-832` picks `Messages.LastOrDefault(message => message.CanHostInlineThinkingIndicator)` whenever `IsThinking` is true.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageViewItem.cs:81` currently makes only assistant rows eligible for the inline thinking indicator.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:557-563` renders `InlineThinkingIndicatorCard` inside the selected message template after that message content. If the selected host is the previous assistant row, the card appears before the newer submitted user prompt row.
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:608-619` exposes text-part metadata needed to exclude synthetic, compaction replay/continue, and generated context prompt-shaped rows.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs:208-232` renders synthetic original-prompt rows as user-role display rows, so role and rendered blocks alone are not safe eligibility proof.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs:281-287` and `:437-441` show generated context can render as normal text when small, so generated-context metadata must stay visible to the eligibility decision.

## Implementation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs` now computes an internal `CanHostPendingPromptActivityIndicator` flag from source message semantics: real user text/file prompt content is eligible; synthetic text, compaction continue/replay, `source=host_visible_context`, and projection-only rows are not.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageViewItem.cs` now carries separate internal assistant-host and pending-prompt-host predicates without widening public control/runtime contracts.
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs` now resolves inline indicator hosts by preferring a real tail prompt row, hiding exact `Submitting prompt...` when no real prompt row exists, and otherwise preserving assistant activity hosting.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs` adds focused headless tests for the reported below-prompt placement, state-first and transcript-first event orderings, file-only prompts, synthetic original-prompt exclusion, and generated-context exclusion.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` adds a guard that runtime `Submitting prompt...` notification is not observed before the submitted prompt row is visible.

## Validation Evidence

- passed: `git diff --check`
- failed then fixed: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"` initially failed to compile on a render-state helper/property name collision.
- passed: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"`
- passed: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ThinkingIndicatorShowsInsideActiveAssistantMessageWithSideCopyAction"`
- passed: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification"`
- passed: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln -m:1`
- failed after handoff: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` failed `SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification` at `OpenCodeRuntimeSessionTests.cs:973` because the test required observing transient exact `StatusText == "Submitting prompt..."`.
- triaged: a queued startup `server.connected` refresh can legitimately overwrite the exact transient status before the submit notification is observed; the runtime ordering guard should require prompt visibility and fail only if exact `Submitting prompt...` is observed before that prompt is visible.
- fixed: `SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification` now requires the optimistic prompt transcript and a generic state notification after prompt visibility, while preserving the invariant that exact `Submitting prompt...`, if observed, is never observed before the prompt row is visible.
- passed after fix: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification"`
- failed then passed on exact rerun: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` first failed independent `SubmittedPromptProvisionalAliasClearsWhenStartingNewConversation`; exact rerun of that test passed.
- passed after rerun: `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"`
- passed after fix: `git diff --check`
- not run: full `Speed!=Slow` suite; a separate validation lane is expected.
- not run: manual DebugHost/Zellij GUI smoke; no manual no-frame proof is claimed.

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
     3. if no current-turn assistant/activity row exists after the submitted prompt and the latest realized transcript row is a real user prompt row, host pre-assistant activity on that user row so it renders below the prompt; this includes `Submitting prompt...` and later pre-assistant status text such as `Starting response`;
     4. otherwise host the latest currently eligible assistant/activity row as today.

3. Define "real user prompt row" narrowly to avoid synthetic rows stealing activity.
   - Compute eligibility from the source/projection semantics rather than only from rendered blocks.
   - A user row is eligible only when it represents actual prompt content: at least one non-empty, non-synthetic text part that is not compaction continue/replay and not `source=host_visible_context`, or at least one `OpenCodeFileMessagePart` for attachment-only/file prompts.
   - Exclude synthetic projection rows such as `oca-original-prompt:*`, compaction summaries, working rows, protocol notices, generated context, raw synthetic compaction replay/continue rows, and display-only original prompt blocks.
   - Do not simply make every `OpenCodeMessageRole.User` row eligible, and do not rely on `Blocks.Any(IsText || IsFile)` alone because small generated context can render as ordinary text.

4. Keep `OpenCodeMessageViewItem` surface narrow.
   - Preferred shape: add/propagate a narrow internal render/view-item flag such as `CanHostPendingPromptActivityIndicator` from `OpenCodeMessageRenderState.Create(...)`, computed from the original `OpenCodeMessage` and projection identity.
   - Keep or rename the existing assistant predicate for non-submit activity, for example `CanHostAssistantActivityIndicator`; do not widen public API.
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
| `SubmittingPromptStatusRendersBelowSubmittedUserPromptWhileSubmitIsPending` | Controls transcript rendering/focused partial, or composer tests if submit UI is exercised | Simulate pending submit with prior assistant + new user prompt + `Running` / `Submitting prompt...`; assert the submitted prompt row hosts the indicator, previous assistant does not, and the card's Y position is below the prompt bubble. |
| `SubmittingPromptStatusWaitsForPromptWhenStateChangeArrivesFirst` | Controls transcript rendering/focused partial | Simulate state/status before transcript for host-provided sessions; assert no frame shows `Submitting prompt...` on the previous assistant row, then assert it appears below the prompt after transcript arrives. |
| `SubmittingPromptStatusStaysBelowPromptWhenTranscriptChangeArrivesFirst` | Controls transcript rendering/focused partial | Simulate transcript before state; assert later status activation does not move the card above the prompt. |
| `SubmittingPromptStatusStaysBelowFileOnlySubmittedPrompt` | Controls transcript/composer tests | Attachment-only/file prompt submissions should count as real prompt rows and host pending-submit activity below the file row. |
| `SubmittingPromptStatusIgnoresSyntheticOriginalPromptTail` | Controls projection/rendering tests | A display-only `oca-original-prompt:*` user-shaped row must not host `Submitting prompt...`; after a real prompt arrives, that real prompt should host it. |
| Generated-context exclusion regression | Controls projection/rendering tests | Small `host_visible_context` generated-context text that renders as ordinary text must not become a pending-prompt activity host. |
| `SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification` | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` | Guard that built-in runtime still notifies the submitted prompt no later than the submitting state, ideally in the same combined change. |

### Should Add If Cheap

| Test | Project/file | Purpose |
| --- | --- | --- |
| `SubmittingPromptStatusStaysBelowWrappedPromptAtNarrowWidth` | Controls rendering/composer tests | Guard wrapping/narrow layout geometry for the first-frame user-visible case. |
| Raw compaction replay/continue fallback regression | Controls projection tests | If raw projection fallback leaves prompt-shaped synthetic compaction text visible, it must not host pending-submit activity. |
| Long transcript bottom-follow smoke | `OpenCodeControlTests.TranscriptScroll.cs`, likely `Speed=Slow` / `Risk=TranscriptScroll` if added | Ensure the tail prompt + indicator remains bottom-followed without scroll jumps. |
| Dynamic automation text check | Controls accessibility-adjacent test if XAML is touched | If the indicator automation name/help text is made dynamic, assert `Submitting prompt...` is discoverable without formal accessibility validation. |

### Test Helper Notes

- Extend `FakeSession` only with test-only methods for controlled pending-submit state:
  - append a user prompt message,
  - set state/status and raise selected `OpenCodeSessionChangeKind` values,
  - optionally gate `SubmitAsync` so the UI can be inspected while pending.
- Scope visual text lookup to the transcript inline indicator to avoid accidentally matching toolbar/header status text.
- Use existing helpers where possible: `ReadViewModelMessages`, `FindTranscriptTextBubble`, `GetBoundsRelativeTo`, `VisibleText`, dispatcher/layout waits, and named `InlineThinkingIndicatorCard` / `InlineThinkingIndicatorTextBlock` descendants.

## Validation Plan For Implementation

For broader/coordinator validation after this focused implementation lane:

1. Focused controls tests:
   ```bash
   dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SubmittingPromptStatus"
   ```
2. Focused runtime prompt tests:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"
   ```
3. Controls transcript projection/rendering neighbors touched by the helper. Prefer exact new test names plus known nearby test names over a file/partial-name filter; if an area trait is added, use that trait. Do not rely on `FullyQualifiedName~TranscriptRendering|FullyQualifiedName~TranscriptProjection` as a broad file selector.
4. Build after product code/XAML changes:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln -m:1
   ```
5. Standard fast suite:
   ```bash
   OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"
   ```
6. If a slow scroll/bottom-follow test is added or XAML geometry/alignment changes:
   ```bash
   dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"
   ```
7. Manual smoke after implementation:
   - DebugHost or Zellij SampleHost live submit.
   - Acceptance checkpoint: no observable frame where `Submitting prompt...` appears above the submitted user prompt; indicator remains below until assistant output/status transition.

## Risks And Guardrails

- Do not fix the glitch with broad same-text de-duplication, transcript row sorting, delayed prompt rendering, or a sample-only workaround.
- Do not make synthetic user-shaped rows activity hosts; compaction/original-prompt display-only rows are not current pending prompts.
- If the inline card looks visually left-biased below a right-aligned user prompt, handle that as a small XAML alignment follow-up only after the ordering fix is proven.
- Headless geometry tests are proxies for compositor timing; manual DebugHost/Zellij smoke remains the final visual confidence step.
- Host-provided sessions may emit state and transcript changes in either order, so the control fix should be robust even if the built-in runtime already emits the combined event safely.
- Avoid exact-string-only fixes. `Submitting prompt...` needs a no-previous-assistant fail-safe before the prompt row exists, but later pre-assistant statuses should still stay below a real tail prompt.

## Flat Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Created protected-root task worktree for planning-only write | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-submitting-prompt-position-plan` on branch `ai/submitting-prompt-position-plan` |
| Ran three requested read-only xhigh investigation lanes | Done | `session-id-0924`, `session-id-0923`, `session-id-0922` |
| Ran max-confidence review lanes | Done | `session-id-0921`, `session-id-0920`, `session-id-0919`, `session-id-0918`, `session-id-0917` |
| Inspected relevant runtime/control/test files | Done | Files and line ranges recorded in Current Evidence |
| Created and max-confidence-refined implementation plan without changing product code | Done | This file |
| Implemented control-local inline indicator host resolver | Done | `OpenCodeControlViewModel.SyncInlineThinkingIndicator()` delegates to the new resolver; runtime production code unchanged |
| Added internal pending-prompt host eligibility | Done | `OpenCodeMessageRenderState` computes `CanHostPendingPromptActivityIndicator`; `OpenCodeMessageViewItem` exposes it internally to the view model/tests |
| Added focused controls placement and exclusion tests | Done | `SubmittingPromptStatus*` tests cover below-prompt geometry, state-first and transcript-first races, file-only prompts, synthetic original prompts, and generated context |
| Added runtime submitted-prompt notification ordering guard | Done | `SubmittedPromptTranscriptNotificationPrecedesSubmittingStateNotification` |
| Ran focused validation and build | Done | Commands and exact outcomes recorded in Validation Evidence |
| Refined brittle runtime guard after broader validation failure | Done | Removed the requirement to observe exact transient `Submitting prompt...`; kept ordering failure if that exact status is observed before prompt visibility and reran focused runtime validation |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Visual no-frame acceptance | Proving there is no user-visible frame with `Submitting prompt...` above the submitted prompt | Manual DebugHost/Zellij visual smoke after implementation | Headless tests can check controlled dispatcher/layout states but cannot prove every compositor frame in the live app | Use headless ordering tests plus later manual smoke; do not claim live no-flicker proof until manual validation occurs | Not requested for this implementation lane | Open for coordinator/manual validation | Run manual DebugHost/Zellij visual smoke if/when manual proof is in scope |
