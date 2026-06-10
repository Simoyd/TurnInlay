# Transcript Activity And Todo Parity Plan

## Status

- Phase: focused user-correction implementation applied; focused and risk validation passed in this lane, fast-suite validation still pending
- Last updated: 2026-06-10
- Current confidence: high for targeted transcript projection fixes; runtime/custom-sidecar artifact validation was not in scope and has not been claimed
- Next action: coordinator/review lane should inspect the uncommitted correction and run any remaining fast-suite validation before handoff
- Human decisions: none

## Goal

Implement transcript-only OpenCode CLI/TUI parity for active tool/task/subagent activity and collapsed read-only `todowrite` todo output.

## Scope

Plan and implement transcript-local visibility for active work and todo output.

Hard exclusions:
- Do not change the prompt editor/composer layout, visibility, sizing, Send/Stop behavior, or active-run follow-up UX.
- Do not change the session menu, top pop-down todo list, or host shell chrome.
- Do not add editable todo controls.
- Do not create a sample orchestration layer or move host-owned workflow into samples.

## Authority Inputs

- User constraint: transcript-only lane; leave the prompt editor alone.
- `AGENTS.md`: control-first product boundary, reusable `src/` ownership, accessibility expectations, no UI launches by default.
- `docs/reference/transcript-projection.md`: transcript density and stable item reuse guardrails.
- `docs/reference/control-contract.md`: host-facing task progress/todo contracts and deterministic task lifecycle expectations.
- Upstream OpenCode CLI/TUI precedent: `TodoWrite` renders a transcript block titled `# Todos` with bracket markers for status.
- Runtime/control source facts: `OpenCodeTodoItem`, `IOpenCodeTaskProgressSession`, `todo.updated`, `TodoItems`, `ToolActivities`, and session-bound task projection already exist.

## Max-Confidence Review Record

Four read-only `investigate`/xhigh review lanes completed:

| Lane | Session | Scope |
| --- | --- | --- |
| Runtime/source authority | `session-id-0400` | Upstream/runtime todo source, anchoring, de-duplication, sidecar event shape, task lifecycle fit |
| Control architecture | `session-id-0399` | Transcript projection/MVVM fit, keeping composer/session-menu behavior untouched |
| UX/precedent | `session-id-0398` | Visible transcript affordance precedent, accessibility, density, UI gate |
| Validation/risk | `session-id-0397` | Acceptance criteria, edge cases, failure modes, test evidence |

Synthesis:
- No human decision is required for the conservative default path.
- Parse `todowrite` row payloads first for transcript todo rendering; use normalized live todo data only as the current/latest row fallback when row-local data is missing or unparseable.
- Implement todo/activity as Controls-owned transcript projection/view items; do not broaden Core/runtime public contracts unless implementation proves an explicit reusable gap.
- Active todo/activity rows must refresh on `TaskProgress` and `ToolActivity` changes; current transcript sync is not enough if it only listens to transcript/state changes.
- Visible UI implementation is covered by the `UI Affordance Precedent Brief` below. If later implementation proposes new icons, chrome, focusable controls, rows, or layout changes beyond this brief, refresh the brief first.

## Human Decisions

None.

## Resolved Defaults

- **Todo source:** each `todowrite` source row parses its own tool payload first, especially `OpenCodeToolMessagePart.Input` JSON shaped as `{ "todos": [...] }`, with details/output JSON as secondary row-local sources. Historical rows use only their own payload and never borrow live normalized `TodoItems`. The current/latest deterministic `todowrite` row uses live normalized `TodoItems` only as a fallback/live-update source when its row-local payload is absent or unparseable.
- **Anchoring:** render todo content on the single source-row `todowrite` doodad. Do not create a separate `oca-todos:` message or fallback transcript row when no source row exists.
- **Update policy:** keep the full read-only todo list visible while the `todowrite` doodad is collapsed; the disclosure caret toggles only the old raw tool details and must not duplicate the todo list inside the expanded raw-detail bubble. Freeze historical source-row payload rendering across new turns/session reset. Do not append a new block for every `todo.updated` event.
- **De-duplication:** use deterministic list fingerprints from ordered todo content/status/priority/raw values to avoid duplicate blocks when both tool metadata and `TodoItems` describe the same list. Suppress a same-fingerprint new-turn block only when the new turn has no explicit visible/mapped `todowrite` anchor or equivalent fresh current-turn signal; a fresh anchored `todowrite` turn may render the same list again because it is deliberate current-turn evidence.
- **Status rendering:** `Completed` -> `[✓]`; `InProgress` -> `[•]`; `Pending` -> `[ ]`; `Cancelled`, `Failed`, and `Unknown` -> `[ ]` plus visible or automation/help status text so they do not silently masquerade as ordinary pending.
- **Activity cadence:** show one compact stable current-work row per active tool call or deterministic session-bound task key. Update it in place for pending/running work; do not append rows for SSE/timer/spinner ticks.
- **Task/subagent rows:** use deterministic parent `task` tool parts plus `SessionBoundTasks`/child lifecycle facts. If identity is ambiguous, render a generic active tool row or nothing; do not invent fake subagent lifecycle.
- **Non-todowrite tools:** generic tools remain summary-only, even if their payloads are todo-shaped. Task/subagent doodads stay title/status-only and do not render live subagent progress or todo lists.
- **Feature gates:** reuse existing task-progress capability/display gates such as `SupportsTaskProgress` and `ShowTaskProgress`; do not add a public toggle for this lane.
- **Surface area:** keep Avalonia-specific rendering in `src/OpenCodeAvalonia.Controls`; avoid new Core DTOs or Runtime APIs unless required by an observed contract gap.

## UI Affordance Precedent Brief

### External precedent

- OpenCode CLI/TUI renders todo output inline in the transcript as a `# Todos` block.
- Upstream status semantics use bracket text markers rather than editable controls: `[✓]`, `[•]`, `[ ]`.
- CLI/TUI activity indication is compact and transient; it does not create large persistent chrome for every progress tick.

### Design-system icon candidates

- None selected. This lane should not introduce icon-font assets or new button/icon chrome.
- The supported markers are text transcript content copied from upstream semantics: `[✓]`, `[•]`, `[ ]`.

### Rejected icons, glyphs, and metaphors

- Reject new checkbox controls: they imply editability/completion actions.
- Reject check-circle/icon-font metaphors: unnecessary new visual language and asset dependency for transcript text parity.
- Reject freeform spinner glyphs such as `⠙` as an implementation default; use existing local activity row/dot treatment unless a later brief justifies a new spinner.
- Reject card-heavy activity UI; transcript density requires compact rows.

### Local constraints

- `OpenCodeControl` owns one active session's presentation, transcript rendering, status, and operator affordances.
- Host shell chrome, prompt editor/composer, session menu/top todo pop-down, provider/account UI, storage policy, and surrounding tools are out of scope.
- Transcript density and stable item reuse are current guardrails.
- Todo transcript output must be read-only and non-focusable unless a real action exists.
- Keep theme behavior within existing transcript text/row resources where possible.

### Recommended pattern

- Render a compact read-only transcript block headed `# Todos` with one text-like row per todo item.
- Render compact transient active-work rows using existing transcript row/activity styling, not new host chrome.
- Keep rows selectable/plain-text-like where existing transcript behavior supports it, but do not add checkbox/edit/reorder/complete affordances.
- Prefer in-place updates for the active block/row to prevent transcript noise.

### Rejected alternatives

- Appending every todo update as a new transcript block: too noisy and risks duplicate current-state blocks.
- Reusing the session-menu todo UI in transcript: violates transcript-only scope and introduces editable/control affordance risk.
- Public Core/runtime message-part expansion before needed: broadens contracts and snapshot semantics without proof.

### Accessibility requirements

- Todo block should expose an automation/help label such as `Todos`.
- Active work rows should expose an automation/help label such as `Active work` with the current phase/tool/task name.
- Cancelled/failed/unknown statuses must be discoverable through visible text or automation/help text, not color alone.
- Do not create focusable controls unless an action exists. Preserve existing transcript keyboard/context behavior.

### UI validation plan

- Headless controls tests for structure, text, no editable controls, and stable update behavior.
- Manual visual review is required before claiming visual parity for density, narrow width, theme variants, hover/focus/disabled states where applicable, and transcript scroll behavior.
- Agent-run interactive app/UI launch validation remains blocked unless explicitly authorized for that exact launch.

## Implementation Handoff

1. Add Controls-owned transcript projection/view items for read-only todo blocks and active activity rows.
2. Wire transcript projection refresh to task-progress and tool-activity changes, not just transcript/state/capability changes.
3. Render todo lists on `todowrite` source rows only; do not add fallback todo transcript rows when no source row exists.
4. Maintain in-place active block/row updates keyed by active turn/tool-call/session-bound task identity.
5. Freeze completed active-turn todo blocks on new user turn/session reset; clear transient activity rows on completion/reset/rebind.
6. Keep all prompt editor/composer, session menu/top todo dropdown, and host shell behavior untouched.

## Acceptance Criteria

- Collapsed `todowrite` doodads show the full read-only `# Todos` list without opening or depending on the session menu.
- Todo statuses render read-only with the bracket markers/defaults above.
- No `CheckBox`, edit button, reorder affordance, completion action, or focusable todo control appears in the transcript block.
- Task-progress-only todo updates refresh the transcript block.
- The raw-details expansion does not duplicate the visible todo list.
- Historical `todowrite` rows use their own payloads independently from later live `TodoItems`.
- Todo-shaped generic and task/subagent payloads are not parsed as todo lists.
- Tool-activity-only updates refresh active transcript activity rows.
- Both `todowrite` evidence and live `TodoItems` do not create duplicate todo blocks for the same active list.
- Active tool/task/subagent rows render in transcript and do not affect prompt editor controls.
- Reset, rebind, and new session/turn boundaries clear or freeze transient rows correctly.

## Validation Strategy

- Add/update targeted controls tests for transcript todo rendering, status mapping, no editable controls, in-place update/no duplicates, task-progress-only refresh, tool-activity-only refresh, reset/rebind cleanup, and composer/session-menu non-regression.
- Run exact new/changed tests first.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` for normal code implementation.
- Run matching risk groups after implementation, expected at least `Risk=TranscriptRendering`; include `Risk=TranscriptScroll` if row order, identity, anchoring, or scroll behavior changes.
- Do not claim live custom-sidecar/runtime artifact proof unless the implementation actually runs the repo-required runtime proof path.

## Gaps, Concerns, And Blockers

- No human decision is currently needed.
- No implementation blocker remains for the planned visible affordance pattern because this plan now includes the UI Affordance Precedent Brief.
- If implementation proposes new glyphs/icons/chrome/focusable controls beyond this brief, block and refresh the brief first.
- Runtime/custom-sidecar artifact proof is not established by this planning pass and must not be claimed unless later validation runs it.

## Done Ledger

- [x] Captured user constraint: transcript-only lane; do not touch prompt editor.
- [x] Captured user constraint: do not route this lane through session menu/top pop-down todo work.
- [x] Captured parity target: source-row collapsed transcript `# Todos` list.
- [x] Max-confidence review lanes completed.
- [x] Implementation plan refined after max-confidence synthesis.
- [x] UI Affordance Precedent Brief captured for the supported pattern.
- [x] Transcript rendering implemented in the active task worktree.
- [x] Targeted controls tests added/updated for activity rows, todo transcript blocks, status labels, anchoring, reset/rebind cleanup, empty-assistant suppression, and new-turn stale-list de-duplication.
- [x] Review-requested fixes applied for fingerprint-based stale todo suppression, synthetic-tail empty assistant suppression, and hidden work-boundary todo anchoring.
- [x] Second-review material fixes applied for frozen todo task-progress gates, queued follow-up turn-boundary handling, and same-fingerprint fresh `todowrite` turns.
- [x] Regression tests added for frozen gate suppression, queued follow-up active-turn anchoring, and same-fingerprint fresh `todowrite` rendering.
- [x] User correction implemented so `todowrite` doodads render full collapsed read-only todo lists from source-row payloads before allowed live fallback, while generic/task rows remain summary/title-only and raw expansion does not duplicate the list.
- [x] User-correction focused validation passed on 2026-06-10: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTodoWriteToolRendersCompactTodoDoodadAndUpdatesInPlace|FullyQualifiedName~TranscriptTodoWriteParsesOwnInputPayloadBeforeLiveFallbackAndShowsCollapsedList|FullyQualifiedName~TranscriptHistoricalTodoWriteUsesOwnDetailsPayloadInsteadOfLaterLiveTodoItems|FullyQualifiedName~TranscriptNonTodoToolsDoNotParseTodoShapedPayloads|FullyQualifiedName~TranscriptTodoWriteLiveDetailsDoNotAttachToPriorCompletedRowAfterNewTurnWithoutTodoWrite|FullyQualifiedName~TranscriptMultipleCompletedTodoWritesRenderCompactDoodadsWithoutStandaloneTodoBlock|FullyQualifiedName~TranscriptTaskReplacementRequiresDeterministicChildLifecycle"`.
- [x] User-correction risk validation passed on 2026-06-10: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`.
- [x] User-correction diff hygiene passed on 2026-06-10: `git diff --check`.
- [x] Focused second-review validation passed on 2026-06-10: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTodoBlocksObeyTaskProgressGateAfterFreeze|FullyQualifiedName~TranscriptTodoBlockIgnoresQueuedFollowUpAsActiveTurnBoundary|FullyQualifiedName~TranscriptTodoBlockRendersFreshTodoWriteTurnWithSameFingerprint"`.
- [x] Requested risk validation passed on 2026-06-10: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"` and `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll"`.
- [x] Diff hygiene passed on 2026-06-10: `git diff --check`.
- [x] Focused validation passed on 2026-06-10: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTodoBlockFreezesAcrossNewTurnWithoutDuplicatingStaleList|FullyQualifiedName~TranscriptTodoBlockAnchorsToTodoWriteHiddenInsideWorkingProjection|FullyQualifiedName~TranscriptActivityRowsDoNotExposeLiveEmptyAssistantProtocolNotice|FullyQualifiedName~TranscriptSupplementsClearOnResetAndSessionRebind|FullyQualifiedName~TranscriptTodoBlockRendersFromTaskProgressAndUpdatesInPlace|FullyQualifiedName~TranscriptTodoBlockAnchorsToTodoWriteWithoutDuplicatingLiveTodoItems"`.
- [x] Risk validation passed on 2026-06-10: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`.
- [ ] Validation completed and recorded.

## Manual Blocker And Bypass Ledger

- Agent-run interactive app/UI launch validation is blocked unless explicitly authorized for that exact launch.
- Manual visual review is required before claiming visual parity for the final UI.
- Fast-suite validation remains pending for the validation lane; implementation/fix lanes ran focused controls regression tests plus `Risk=TranscriptRendering` and `Risk=TranscriptScroll`.
- No other manual blocker is known for implementation planning.
