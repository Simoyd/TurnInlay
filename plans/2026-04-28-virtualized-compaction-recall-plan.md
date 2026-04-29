# Virtualized Compaction Recall Plan

Date: 2026-04-28

Status: implemented for the current 95% UI pass; local validation passed, including plain Debug dev-sidecar refresh after Windows long paths were enabled.

Branch: `ai/virtualized-compaction-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-virtualized-compaction-recall`

Analysis branch: `ai/compaction-ui-analysis`

Analysis worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-ui-analysis`

## Implementation Goal

Make compaction expansion dense, local-topology-preserving, and performant:

- `Compacted - <summary preview>` is the primary archive disclosure.
- Local projected compacted detail is required and primary.
- Backend `compacted_range` recall is a secondary row-local source only when no safe local archived messages exist for that row.
- `Show compacted range` disappears from normal UI.
- Only one `Compacted` row may be expanded at a time.
- Expanded compacted internals always start collapsed.
- Reasoning trace uses the same dense disclosure grammar as tool rows.

## Non-Negotiable Decisions

- Do not remove the local compacted-detail projection. `/turns` cannot be relied on to expose older compactions as separate top-level facts, so local nested detail is required to preserve older compaction topology.
- Do not call backend recall when safe local archived detail exists.
- Do not synthesize older top-level `Compacted` rows from recall data.
- Do not append recalled messages to the transcript. Runtime recall hydrates only the expanded row or returns data to a direct host caller.
- Do not persist `Compacted` internals or `Compaction` event expansion through snapshot/import.
- Do not add runtime-side special handling for prompt replay. Prompt display is control projection over normalized facts.
- Do not implement full Avalonia item virtualization in this work unit; `virtualized` means lazy hydration/realization of compacted archive contents.

## Current Source Facts

- Current control embeds local archive detail in `OpenCodeCompactionSummaryMessagePart.Messages` and recursively renders it. Keep that source of truth conceptually, but lazy-realize it only for the active expanded `Compacted` row.
- Historical `OpenCodeControl.RecallCompactedRangeAsync(...)` behavior appended recalled messages. The current public method is read-only and returns the recalled range without mutating the transcript.
- Upstream `GET /session/{sessionID}/compacted_range` returns `{ reference, messages, complete, notice }` and does not mutate session state.
- Upstream `/turns` exposes one `compaction` object per turn. Repeated compaction can prefer the latest boundary, so older compaction topology must not depend on top-level `/turns` rows.
- Upstream compaction creates replay prompts only when a replay source exists. Normal compaction creates synthetic `compaction_continue`, so the control may need a display-only `Original prompt` row for orientation.

## Parallel Pre-Implementation Analysis

Completed on 2026-04-28 with three read-only high-reasoning tracks. No implementation code changed during this pass.

### Control Projection And Expansion Track

- `OpenCodeControl.axaml.cs` receives session changes and calls `_viewModel.SyncFromSession(...)`; transcript projection begins through `OpenCodeControlViewModel.SyncFromSession(...)`, `SyncMessages(...)`, and `ProjectMessagesForWorkBoundaries(...)`.
- Compaction collapse is route-backed only. `GetWorkBoundaries(...)`, `CanProjectWorkBoundary(...)`, and `HasConsistentCompactionCollapseFacts(...)` guard projection; static transcript shape must stay insufficient.
- `AddCompactionProjection(...)` creates the top-level synthetic `oca-compacted:{workId}` message and optional post-compaction `Working` row.
- `CreateCompactedTranscriptMessages(...)` builds required local archived detail, and `CreateCompactionSummaryMessage(...)` embeds it in `OpenCodeCompactionSummaryMessagePart.Messages`.
- `OpenCodeMessageRenderState.Create(...)` currently eagerly materializes `summaryPart.Messages` into nested `OpenCodeMessageViewItem`s. Lazy realization must address both the nested view-item creation and the render-state fingerprint cost for nested messages.
- Current expansion state is shared through `_detailExpansionOverrides`; `OpenCodeCompactionSummaryViewItem` currently stores `_isExpanded`, `_hasOperatorExpansionState`, `ExpansionKey`, `Messages`, and `Reference`.
- Snapshot export currently includes `Working`, `CompactionSummary`, and `GeneratedContext` detail expansion. The implementation must stop persisting `CompactionSummary` expansion and avoid persisting the new collapsed `Compaction` event expansion.
- Historical public `OpenCodeControl.RecallCompactedRangeAsync(...)` behavior appended a synthetic notice plus recalled messages as top-level transcript messages. The append path has been removed; direct public recall now returns the range without transcript mutation, and normal UI recall remains row-local.
- Existing tests currently assert a visible `Show compacted range` button in expanded compaction details; those assertions must flip to negative UI assertions.

### Runtime And Upstream Track

- Upstream `/session/{sessionID}/turns` returns turn facts with `startMessageID`, `messageIDs`, `intermediateMessageIDs`, `compactionBoundaryMessageIDs`, optional `finalOutputMessageID`, `status`, and optional `compaction`.
- `/turns.compaction` includes `compactionMessageID`, `summaryMessageID`, `summaryPreview`, `fullSummary`, `preCompactionMessageIDs`, `postCompactionMessageIDs`, `syntheticPromptMessageIDs`, `replayPromptMessageIDs`, optional `recallMarkerID`, and optional `recallTailStartMessageID`.
- Upstream `GET /session/{sessionID}/compacted_range?marker=<id>&tail_start_id=<id>` returns `{ reference, messages, complete, notice }`; it is read-only and does not mutate session state.
- Runtime normalized types already cover the needed facts: `OpenCodeTranscriptWorkBoundary`, `OpenCodeTranscriptCompactionCollapse`, `OpenCodeCompactionRangeReference`, and `OpenCodeCompactedTranscriptRange`.
- Runtime `/turns` parsing is fail-closed for malformed or inconsistent compaction facts. Runtime `compacted_range` parsing already accepts object or array message payloads, preserves `complete` and `notice`, and parses returned messages into normalized `OpenCodeMessage` values.
- Upstream emits one compaction object only when exactly one compaction marker and one summary exist in the turn segment with at least one synthetic continue or replay prompt. Multiple compaction markers in one segment produce no reliable top-level compaction object, so older topology must come from local archived detail.
- No runtime source change appears required for the planned control UI. The implementation can use existing local detail first and existing `IOpenCodeCompactionRecallSession` as a row-local secondary source.
- Capability caveat: `SupportsCompactionRecall` may be set only after a successful route probe/recall in current runtime behavior. Runtime recall UI should use `IOpenCodeCompactionRecallSession` plus a valid reference and fail closed on unsupported route, or deliberately adjust route probing if strict capability gating is chosen.
- No new sidecar artifact intake is needed if implementation only consumes already-recorded `/turns` and `compacted_range` routes. Missing routes must leave local projection available and show row-local runtime recall unavailable/error state rather than accepting official or stale sidecars.

### UI Density And Test Track

- Reasoning currently renders as a stock `Expander` labeled `Reasoning trace` with a muted wrapped `TextBlock`; it has no copy affordance and no dense disclosure state model.
- Reasoning order is already correct: render-state creation flushes pending text before adding a reasoning block, so reasoning appears before assistant output.
- Dense tool rows use `Button.toolDetailToggle`, `OpenCodeControlToolDetailTogglePadding`, `OpenCodeControlToolDetailToggleMinHeight`, `OpenCodeControlTranscriptToggleContentGap`, `OpenCodeControlTranscriptDisclosureSpacing`, and `OpenCodeControlTranscriptDetailBubblePadding`.
- `Working`, `Compacted`, generated-context, and tool disclosure rows already share the desired dense one-line grammar. Reasoning should reuse that grammar rather than stock `Expander` chrome.
- Minimal reasoning path: add a small reasoning view item with stable `ExpansionKey`, `MessageId`, `Text`, `IsExpanded`, `ToggleGlyph`, and copy target/action; replace the reasoning `Expander` with `ReasoningDetailToggleButton` plus a muted assistant-output-style detail bubble.
- Use accessible names such as `Reasoning trace details` and `Copy reasoning trace`; keep copy visible, not hover-only.
- Existing tests to update or extend include `ReasoningTraceRendersBeforeAssistantOutput`, `ReasoningTraceExpansionPausesTranscriptAutoFollow`, mixed transcript rendering tests, and tool-detail helper patterns.

## Implementation Notes From Analysis

- Prefer keeping row-local runtime recall state inside control view-model/view-item types. Do not add public core contract types unless implementation proves a normalized host-facing addition is necessary.
- The single-open rule applies only to `Compacted` archive rows. Do not change `Working`, generated context, or tool detail multi-open behavior.
- Use a per-row or per-open generation token for runtime recall so late results after close/switch are ignored.
- Opening a `Compacted` row with safe local archived messages must not call backend recall.
- Opening a `Compacted` row without safe local archived messages may call runtime recall if the active session implements `IOpenCodeCompactionRecallSession` and the row has a valid reference; unsupported or failed recall must produce inline row-local unavailable/error/retry UI.
- Runtime recall results must hydrate only the expanded row for normal UI and must not mutate the top-level transcript message collection.
- The public `OpenCodeControl.RecallCompactedRangeAsync(...)` method is read-only and returns the recalled range without appending transcript messages.
- `Compaction` event rows should be collapsed by default, reveal the original compaction marker/user message and assistant summary as intact nested messages, and stay out of snapshot-persisted expansion state.
- `Original prompt` projection should be display-only, user-style, copyable, and should not expose retry, resubmit, or prompt-history affordances.
- Lazy realization must cover both local archived detail and runtime-recalled detail. If cached render state otherwise hides row-state changes, invalidate or keep the mutable row-local state outside the cached fingerprint path.

## Target Presentation

First automatic compaction:

```text
Compacted - <summary preview>
Compaction
Original prompt  (display-only, only if OpenCode did not replay it)
Working
<final assistant output>
```

Repeated compaction:

```text
Compacted - <summary preview>
Compaction
Original prompt  (display-only, only if OpenCode did not replay it)
Working
<final assistant output>
```

Older compaction topology appears inside expanded local compacted detail when present. Do not invent a top-level chain like `Compacted`, `Compacted`, `Compaction` unless safe route/projection facts already produce it.

## Row Semantics

- `Compacted`: owns archived pre-compaction context. Expands from local projected detail first; runtime recall is used only when no safe local archived messages exist.
- `Compaction`: owns the compaction marker/user message plus assistant summary response. It is one collapsed event row that expands to intact original messages.
- `Original prompt`: display-only user-style bubble with clear `Original prompt` label, copy allowed, no retry/resubmit/history semantics.
- `Working`: owns post-compaction non-final operational messages.
- Final output: remains a normal visible assistant message.
- Empty successful runtime recall: show `No earlier messages were archived for this compaction.` or equivalent concise empty state.

## Implementation Phases

| Phase | Scope | Done when | Tests |
| --- | --- | --- | --- |
| 1 | Reasoning trace density | Reasoning trace is a one-line disclosure using the existing dense toggle grammar, expands to muted assistant-output-style text bubble, and has visible copy affordance | Focused controls test/snapshot assertion; update reasoning scroll-anchor test away from stock `Expander` lookup |
| 2 | Compaction model cleanup | View-model distinguishes raw local detail, lazy realized detail, runtime recall state, loading/error/empty, stable row keys, and non-persisted compaction expansion state | Focused view-model/control tests |
| 3 | Remove explicit recall buttons | No normal compaction UI contains `Show compacted range` | Existing assertions updated; negative UI assertion |
| 4 | Local-first expansion | Safe local detail expands without backend recall; only active row realizes nested detail and render-state cache does not eagerly hash/render all archived messages | Controls tests prove no recall call and single active realization |
| 5 | Runtime recall | No-local-detail row calls `compacted_range` when a valid session/reference exists; result hydrates row-local detail only; no transcript append | Fake session/fake server tests including unsupported/failure/empty/notice states |
| 6 | Single-open/reset behavior | Opening row B closes row A, discards runtime-recalled data, ignores late row A recall results, and resets nested expansion state | Async/race and snapshot tests |
| 7 | Compaction event row | Compaction marker and assistant summary render as intact messages inside collapsed `Compaction` row | Controls tests |
| 8 | Original prompt projection | Display-only `Original prompt` user-style bubble appears only when facts identify a hidden prompt and no replay prompt is present | Controls tests |
| 9 | Docs | `docs/reference/control-contract.md` and current-state docs match implemented behavior | Docs review |

## Key File Areas

- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`: compaction projection, local detail realization, expansion state, runtime recall row state.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`: remove recall buttons, add row states, reason trace disclosure styling.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`: replace append-based recall UI path with row-local runtime recall actions.
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`: only if row-state/contracts require a small normalized addition.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`: primary proof surface.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`: runtime recall route shape if existing coverage is insufficient.

## Analysis-Informed Test Targets

- `Show compacted range` negative assertion for both raw compaction markers and expanded compacted summary details.
- Local-detail expansion does not call fake session recall and does not append top-level transcript messages.
- Runtime recall with no local detail hydrates only the active row, preserves `complete`/`notice` display state, and leaves top-level transcript collection unchanged.
- Runtime recall failure and unsupported route show inline row-local error/unavailable state with retry where applicable.
- Late runtime recall result is ignored after close or after opening another `Compacted` row.
- Snapshot export/import does not preserve `Compacted` row expansion, runtime-recalled internals, or nested `Compaction` event expansion.
- Multiple compaction markers in one upstream turn segment remain fail-closed in runtime tests; UI must not synthesize topology from recall.
- Reasoning disclosure keeps reasoning before assistant output, uses dense toggle styling, pauses bottom-follow on operator expansion, and exposes a visible `Copy reasoning trace` affordance.

## Validation Plan

- Run focused controls tests covering reasoning trace, local-first compaction expansion, runtime recall, single-open behavior, stale recall result handling, snapshot reset, compaction event row, and `Original prompt` projection.
- Run focused runtime tests for `compacted_range` complete/incomplete/notice behavior if touched or insufficient.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless a narrower validation scope is explicitly accepted.
- After implementation, ask a manual QA acceptance checkpoint for real provider auto-compaction recall, repeated compaction visual behavior, restore/resume recall, and overall visual acceptance.

## Acceptance Checklist

- No `Show compacted range` button remains in normal compaction UI.
- Expanding a row with local archived detail does not call backend recall.
- Expanding a row with no local archived messages attempts backend recall.
- Runtime-recalled messages render inside the expanded row and are not appended to transcript.
- Failed runtime recall shows inline retry/error.
- Late runtime recall results are ignored after close/switch.
- Only one `Compacted` row is expanded at a time.
- Nested compacted details start collapsed on every open.
- `Compaction` event row starts collapsed and is not snapshot-persisted.
- `Original prompt` row is user-style, labeled, copyable, and display-only.
- Reasoning trace matches dense tool disclosure style with muted output-style expanded text and copy.
- Docs match implementation.

## Implementation Done Ledger

| Item | Status | Evidence | Remaining risk |
| --- | --- | --- | --- |
| Reasoning trace dense disclosure and copy affordance | Implemented | `Reasoning trace` now uses dense one-line transcript toggle grammar with visible `Copy reasoning`; focused scroll-anchor test updated and passing. | Visual polish beyond automated structure remains manual/post-RC review. |
| Compaction model cleanup and lazy local detail | Implemented | `OpenCodeCompactionSummaryViewItem` keeps raw local messages and realizes nested view items only while expanded; compacted summary fingerprints no longer recursively hash all archived messages. | Full Avalonia item virtualization remains explicitly out of scope. |
| Removal of normal `Show compacted range` UI | Implemented | Normal compaction marker and expanded summary UI no longer render `Show compacted range`; focused test asserts no visible button. | Direct public `RecallCompactedRangeAsync(...)` is now read-only and returns data without appending to the transcript. |
| Local-detail-first compacted expansion | Implemented | Expanding a row with local archived messages realizes local nested detail and does not call fake session recall. | No live-provider repeated-compaction manual proof in this pass. |
| Row-local `compacted_range` recall without transcript append | Implemented | Expanded no-local compaction rows can call `IOpenCodeCompactionRecallSession`, hydrate only row-local messages, and show loading/notice/empty/error/retry state. | Focused no-local fake-session test coverage is thinner than local-detail coverage; live sidecar/provider proof remains future/manual. |
| Direct public compaction recall read-only behavior | Implemented | `OpenCodeControl.RecallCompactedRangeAsync(...)` now returns the recalled range without appending to the transcript; `PublicCompactionRecallReturnsReadOnlyRangeWithoutAppending` passed. | Direct host callers receive data only and own any host-side display choice. |
| Single-open, reset, stale-result behavior | Implemented | Opening a `Compacted` row closes other expanded `Compacted` rows, clears volatile runtime-recall/nested state, and recall generation checks ignore late closed/switched results. | Race behavior is implemented with generation guards but not exhaustively stress-tested. |
| Collapsed `Compaction` event row | Implemented | Projection emits a collapsed `Compaction` event row that expands to original compaction marker/user message plus assistant summary and is not snapshot-persisted. | Only focused controls coverage. |
| Display-only `Original prompt` projection | Implemented | Projection emits a user-style `Original prompt` row when no replay prompt exists, with copy target and no retry. | Exact prompt formatting follows text-part join behavior. |
| Docs | Implemented | This plan, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md` updated. | None known. |
| Validation | Passed | `dotnet build OpenCodeAvalonia.sln`, `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`, focused controls tests, exact reruns for earlier failures, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed. | Plain Debug dev-sidecar refresh now passed after Windows long paths were enabled; no remaining validation blocker is known. |

## Validation Record

- `reg query "HKLM\SYSTEM\CurrentControlSet\Control\FileSystem" /v LongPathsEnabled` returned `0x1`, confirming Windows long paths are enabled.
- `dotnet build OpenCodeAvalonia.sln` passed after reboot with plain Debug dev-sidecar refresh enabled. The build initialized/refreshed the OpenCode dev sidecar, built `opencode-windows-x64` and `opencode-windows-x64-baseline`, passed both `opencode --version` smoke tests with `1.14.24-avalonia.dev`, wrote the dev sidecar stamp, and refreshed the app-local `samples/OpenCodeAvalonia.SampleHost` sidecar.
- Earlier `dotnet build OpenCodeAvalonia.sln` failed after product/test compile because `samples/OpenCodeAvalonia.SampleHost` Debug sidecar refresh invoked Bun under initialized `upstream/opencode` and hit `ENAMETOOLONG` while symlinking `@babel/helper-create-class-features-plugin@7.28.6` dependencies. This is now resolved by the enabled Windows long-path setting.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed.
- Earlier focused controls validation covered direct compaction recall, `ReasoningTraceExpansionPausesTranscriptAutoFollow`, and `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows`; after direct public recall became read-only, the direct recall test was renamed to `PublicCompactionRecallReturnsReadOnlyRangeWithoutAppending` and rerun separately.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed on exact rerun after an earlier fast-suite parallel failure.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsSummaryRow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed after expected projection-count test update.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: Core 10, Runtime 85, SampleHost 11, Controls 129.
- Follow-up after direct recall append removal: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~PublicCompactionRecallReturnsReadOnlyRangeWithoutAppending" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed.
- Follow-up after direct recall append removal: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
