# UI Input Starvation During Hidden Subagent Activity Investigation

Date: 2026-06-18
Status: Targeted implementation in progress; max-confidence reviewed; no GUI smoke authorized
Branch: `ai/ui-input-starvation-theories`
Worktree: `/home/operator/source/repos/worktrees/ui-input-starvation-theories`

## Scope

Preserve the investigation state for a reported UI responsiveness issue and track the approved targeted first implementation slice.

The current implementation slice is deliberately limited to the four user-approved fixes: row/key-scoped replacement-context invalidation, narrow task-activity-only presentation sync, visible-no-op task activity de-dupe, and pure `SessionCatalog` no-op presentation mapping. Broad instrumentation, SampleHost render/save/chrome coalescing, GUI smoke, global event-hub redesign, public diagnostics API expansion, hidden-session shutdown/reset, and persistence disablement remain out of scope.

User update for this implementation lane: skip the earlier instrumentation-first default for now and implement the targeted fixes first.

## Max-Confidence Planning Result

Status: ready for a separate implementation/instrumentation prompt.
Human decisions: none for the first implementation slice.

Four read-only investigate review lanes stress-tested this plan after it was written. The reviewers agreed the plan is directionally sound and found no human-needed product decision before a conservative first implementation pass.

The implementation default is:

1. instrument the suspected paths first, with low-overhead timing/counts,
2. in the same slice, apply the smallest targeted fixes that are source-supported and reversible,
3. avoid broad off-thread rewrites, global event-hub redesign, public diagnostics API expansion, hidden-session shutdown, or disabling default SampleHost persistence as first moves.

The current top concrete target is the control-side render invalidation path: task activity summary changes should not cause every transcript row to miss its render fingerprint/cache. Runtime `SessionCatalog` fall-through and Zellij render/save churn remain important candidates and should be instrumented/fixed narrowly, but the max-confidence review downgraded pure `SessionCatalog -> All` as the most likely primary parent-control stall relative to the global replacement-context fingerprint and `ToolActivity` foreground sync path.

## Human Decisions

None for the first implementation/instrumentation slice.

Escalate back to the user only if a proposed implementation would:

- disable default SampleHost shell-state persistence,
- stop, reset, or shut down hidden pane/subagent sessions as a performance policy,
- add or stabilize new public host-facing diagnostics APIs,
- launch the Windows/Zellij UI without explicit operator authorization.

## Corrected User Premise

- The subagent panes are not visible during the observed symptom.
- The screen appears mostly static.
- The only obvious visible changes are a few parent task subheading/subtitle rows updating occasionally, roughly once every 15 seconds.
- Those visible updates continue to appear while the problem is happening.
- The actual symptom is input starvation, not a fully frozen render loop:
  - typing and scrolling are not accepted,
  - Windows marks/grays the window as not responding,
  - window chrome may revert to default/non-client not-responding behavior,
  - UI text can still update in the background.

This implies the UI dispatcher is not permanently dead. The stronger hypothesis is that dispatcher/input processing is being starved by foreground UI-thread work, long UI-thread chunks, or back-to-back high-priority work that still allows some paint/property updates through.

## Synthesis

The visible task subtitle changes themselves should not cause 3-5 second input stalls. The likely issue is hidden broad work triggered by those small visible updates.

The strongest combined failure mode is:

1. hidden subagent runtime event arrives through shared global event plumbing,
2. parent receives child task activity/session/catalog signal,
3. parent control routes it through foreground sync,
4. a task activity summary changes a global replacement-context fingerprint,
5. every parent transcript message render fingerprint changes,
6. non-virtualized realized parent transcript rows raise broad property notifications/layout work,
7. Zellij SampleHost render/shell-state/diagnostic work can amplify dispatcher occupancy,
8. input messages are starved even though some UI updates/paints still occur.

## Ranked Theories

### 1. One task subtitle update may invalidate every parent transcript row

Confidence: high.

Theory: child task activity summary is folded into `OpenCodeTranscriptToolReplacementContext.Fingerprint`, and every message render fingerprint includes that global replacement-context fingerprint. A single task subheading/subtitle change can therefore make every parent transcript row look changed, even though only one visible task line should change.

Evidence:

- `ToolActivity` sync calls `SyncMessages(...)`: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:705-712`.
- `SyncMessages` creates `ReplacementContext` from the session/projected transcript: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:1391-1396`.
- Replacement context contains mapped task activity summaries: `src/OpenCodeAvalonia.Controls/OpenCodeTranscriptToolReplacementContext.cs:102-127`.
- Replacement context fingerprint includes activity summary facts: `src/OpenCodeAvalonia.Controls/OpenCodeTranscriptToolReplacementContext.cs:255-263`, `268-283`.
- Every message render fingerprint includes `options.ReplacementContext.Fingerprint`: `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs:643-672`.
- Render cache only hits when the per-message fingerprint matches: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Rendering.cs:25-47`.
- Applying a changed `OpenCodeMessageViewItem` raises many bound property notifications: `src/OpenCodeAvalonia.Controls/OpenCodeMessageViewItem.cs:94-163`.

Why it fits the corrected symptom:

- The visible text update is tiny.
- The UI-thread work behind it can be proportional to the whole parent transcript, not the tiny row.
- If this repeats across parent panes, input can starve while labels still update.

Proof path:

- Capture a control diagnostic snapshot during/after a stall.
- Inspect latest `PresentationEvents` / render apply diagnostics.
- If a `ToolActivity` sync reports `RowsChanged` close to total `ProjectedRowCount` for one subtitle update, this theory is primary.
- Add timing/count instrumentation around render-cache miss count by message id if existing diagnostics are insufficient.

### 2. `ToolActivity` uses foreground full-transcript sync

Confidence: high.

Theory: tiny child activity changes are not treated as low-priority/background label updates. They route through foreground control sync and still run transcript projection/message sync on the UI thread.

Evidence:

- Runtime child activity can notify `ToolActivity`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:3929-3933`.
- `message.part.updated` can notify `Transcript | ToolActivity | Capabilities`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:5046-5054`.
- `ToolActivity` maps to control sync scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:609-612`.
- Any scope other than transcript-only requires foreground sync: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:330-337`.
- Foreground sync may flush inline on UI thread or post without background priority: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:108-163`, `225-235`.
- Flush calls `SyncFromSession(scope)` on UI thread: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:238-281`.
- For `ToolActivity`, control recomputes child task/session-bound tasks by scanning messages: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:398-408`, `789-838`.
- View model syncs messages, tool activities, chips, and task navigation on `ToolActivity`: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:705-726`.

Why it fits:

- Input starvation is consistent with repeated foreground UI-thread work.
- UI can still paint/update between chunks, but input loses priority or waits too long.

Proof path:

- Inspect control sync diagnostics for `Scope=ToolActivity` or `Scope=ToolActivity, Capabilities` around stalls.
- Add phase timers around `ProjectSessionBoundTasks`, `SyncMessages`, `SyncToolChildSessionNavigationTargets`, and `SyncCollection(ActiveToolActivityChips, ...)`.

### 3. `SessionCatalog` events likely fall through to `All` sync

Confidence: high as a concrete cleanup/instrumentation candidate; medium as the primary parent-control stall cause until live evidence confirms it.

Theory: runtime raises `NotifyChanged(SessionCatalog)` for session/catalog invalidation events. Control `MapSyncScope` does not explicitly handle `SessionCatalog`, so it returns `All`, causing full foreground UI sync for catalog-only child/session metadata events.

Evidence:

- `SessionCatalog` is a change flag and part of `All`: `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:119-133`.
- Runtime catalog invalidation invokes `SessionCatalogInvalidated` and `NotifyChanged(OpenCodeSessionChangeKind.SessionCatalog)`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:4157-4185`.
- The event types include `server.connected`, `session.created`, `session.updated`, and `session.deleted`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:4169-4174`.
- `MapSyncScope` does not branch on `SessionCatalog` and falls back to `All` when no known bits matched: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:581-639`.
- `All` includes state, transcript, tool activity, approval/question, capabilities, title, and task progress: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:652-748`.

Why it fits:

- Hidden subagent session created/updated/deleted activity can create catalog events with almost no visible change.
- Full parent control sync can starve input even when screen looks static.

Max-confidence adjustment:

- Pure catalog invalidation remains source-supported and should not fall through to `All` by default.
- However, active child/session event paths may also include `Children` or `Capabilities`, which already map to narrower known sync scopes. That makes pure `SessionCatalog -> All` less likely to be the single dominant parent-control cause than the global replacement-context fingerprint and foreground `ToolActivity` sync paths.
- Default fix direction: preserve runtime catalog invalidation for host/catalog consumers, but map pure `SessionCatalog` to no presentation sync or a narrow non-transcript path in `OpenCodeControl`.

Proof path:

- Check control sync diagnostics for `changeKind=SessionCatalog` and `scope=All` during a stall.
- Check runtime/global event diagnostics for `session.created`, `session.updated`, `session.deleted`, or `server.connected` near the same time.
- Targeted experiment: map `SessionCatalog` to no UI sync or a narrow catalog-only path; if stalls vanish, this is proven.

### 4. Shared global event hub serial fanout can backlog hidden subagent traffic

Confidence: medium-high as an upstream amplifier, not necessarily the direct UI-thread blocker.

Theory: hidden subagent streaming still flows through the shared `/global/event` stream. The hub dispatches events sequentially and may fan out child candidate events to same-directory subscribers, including parent sessions. This can create a burst/backlog of runtime notifications that eventually becomes UI-thread sync work.

Evidence:

- Shared global event hub is created per sidecar lease: `src/OpenCodeAvalonia.Runtime/OpenCodeSharedSidecarLeaseManager.cs:258-267`, `766-772`.
- Hub reads one envelope and awaits `DispatchAsync(...)` before continuing: `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs:291-334`.
- Dispatch awaits each subscriber handler sequentially: `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs:526-535`.
- Same-directory child fanout adds subscribers across session groups: `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs:512-517`, `564-590`.
- Child fanout event types include `message.updated`, `message.part.updated`, `message.part.delta`, `session.status`, and permission/question events: `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs:659-670`.

Why it fits:

- Subagents can be invisible but still active runtime sessions.
- The visible parent task labels can update occasionally while hidden runtime traffic is continuous.
- This is more likely to feed a dispatcher backlog than directly block the UI by itself.

Proof path:

- Inspect global-hub diagnostic summary for `MaxSubscriberCount`, `MaxDispatchDurationMs`, and event-type counts during stalls.
- Compare active runtime subscription count to visible controls count.

### 5. Hidden/non-visible panes can still have live controls and sessions

Confidence: medium-high.

Theory: "not visible" does not necessarily mean stopped, disposed, or unsubscribed. Zellij SampleHost can keep model/control/session state for hidden panes, and controls may still be wired to runtime events even when detached from visual slots.

Evidence:

- Every pane control is wired: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8210-8269`.
- `VisibleControls` is only a subset derived from current arrangement visible panes: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:305-307`.
- Rendering detaches/prunes visual hosts but does not imply session disposal/reset: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3194-3199`, `4771-4801`.
- Subagent slots are monitor controls and can still own sessions: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:2206-2218`.

Why it fits:

- Hidden subagents can keep producing runtime/control work.
- The visible symptom is only parent task status projection.

Proof path:

- During a stall, count total panes with `Control.ActiveSessionId`, total runtime subscriptions, visible controls, hidden panes, and subagent slots.
- If active session/subscriber count is much larger than visible controls, hidden sessions contribute.

### 6. Zellij SampleHost shell-state save can block before file I/O

Confidence: medium; important because it directly affects UI thread and input.

Theory: many subagent/session events mark shell state dirty with `Immediate` urgency. Even if file write is backgrounded, SampleHost exports shell state on the UI thread before background save work, including iterating tabs/panes and reading control draft/session state.

Evidence:

- Immediate dirty can start the save loop promptly: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:9405-9430`.
- Save path exports state before `Task.Run`: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:9518-9542`.
- Export snapshots all tabs/panes and session ids/run targets, including fixed-recent subagent slots: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8990-9042`.
- Export force-captures prompt drafts by iterating panes and calling `pane.Control.GetDraftText()`: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8990-8993`, `9253-9273`.
- Store serializes/fingerprints JSON and uses write-through in the store path: `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellStateStore.cs:93-110`, `131-134`.

Why it fits:

- This is UI-thread work with little or no visible change.
- Windows can mark the app not responding if this blocks input long enough or recurs.

Proof path:

- Time `ExportShellState()`, JSON fingerprinting, and file save separately.
- Temporarily compare with shell-state persistence disabled.
- Log pane/subagent count and JSON size.

Max-confidence adjustment:

- The UI-thread risk is primarily `ExportShellState()` and draft capture before background save work.
- JSON fingerprinting and file writes appear more likely to run inside the background save path and should not be assumed to be the UI-thread blocker until timed.
- Disabling persistence is only an experiment, not a default fix, because it changes SampleHost behavior.

### 7. Hidden subagent lifecycle can trigger full SampleHost render/layout/chrome refresh

Confidence: medium.

Theory: hidden subagent task/session changes can call `RequestRender`, which synchronously commits placeholders/layout/chrome on the UI thread before async hydration. Visible layout may barely change, but dispatcher still does shell work.

Evidence:

- Fixed-recent child sessions changed calls `RequestRender` and immediate save: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1299-1315`.
- Fixed-recent task start calls `RequestRender`: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1369-1395`.
- All-active subagent open/restart/grace paths call `RequestRender`: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1456-1486`, `1649-1748`.
- `RequestRender` synchronously commits placeholder/layout work: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3073-3128`, `3154-3230`.
- Render evaluates layout/options and arranges panes from all active-tab pane descriptors: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3172-3178`.

Why it fits:

- User sees no major visible change because subagents are hidden.
- UI thread can still rebuild shell chrome/layout and starve input.

Proof path:

- Log every `RequestRender` reason, generation, elapsed `CommitRenderPlaceholders`, visible/hidden pane count, subagent-slot count, and whether layout fingerprint changed.
- If stalls align with `fixed-recent...` or `all-active...` render reasons with stable visible layout, this is proven.

### 8. SampleHost activity chrome refresh scans visual tree on render

Confidence: medium-low to medium; likely an amplifier.

Theory: render calls activity chrome refresh, which scans visual descendants in the pane grid. If visible parent transcripts are large, even hidden-subagent-triggered renders may traverse large visual trees.

Evidence:

- Render calls `RefreshRenderedPaneActivityChrome()`: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3215`.
- Activity badge registration scans `_paneGrid.GetVisualDescendants().OfType<Border>()`: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:4565-4586`.
- It refreshes active-tab panes: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:4568-4571`.

Proof path:

- Instrument descendant count and elapsed time in `RefreshRenderedPaneActivityChrome` / badge registration.

### 9. Diagnostics can add repeated UI-thread traversal/posts

Confidence: medium-low as root cause, medium as amplifier.

Theory: diagnostics are enabled by default and add work after every sync, including render-priority posts and visual descendant scans.

Evidence:

- Diagnostics default true: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:134-139`, backing field around `231`.
- After sync, presentation diagnostics are recorded and a render-priority diagnostic is queued: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:267-281`.
- Queued diagnostic uses render priority except transcript-only streaming: `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs:108-119`.
- Tail bounds capture scans visual descendants: `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs:169-187`.

Proof path:

- Compare with `DiagnosticsEnabled=false`.
- Time `RecordControlPresentationDiagnosticEvent` and descendant scan count.

## Threading / Refactor Assessment

This is not likely to be solved solely by moving one accidental method to the background. The current shape appears to bundle pure data work and UI mutation together in UI-thread foreground sync.

Work that can likely move off UI thread if represented as immutable data/snapshots:

- transcript projection,
- replacement-context construction,
- render fingerprint computation,
- deciding changed rows,
- projection diagnostics assembly,
- most shell-state snapshot/export/fingerprint work,
- Zellij logical layout option evaluation over plain pane descriptors.

Work that must remain on UI thread:

- mutating bound `ObservableCollection`s,
- raising `PropertyChanged` on bound view models,
- setting Avalonia control properties/content,
- visual tree changes,
- scroll/focus/layout interactions,
- visual descendant scans.

Likely architectural direction for a later implementation:

- split pure snapshot/diff computation from UI apply,
- compute transcript/task replacement diffs off-thread,
- keep UI-thread apply small and row-targeted,
- prevent one task activity summary from invalidating every message fingerprint,
- map catalog/session metadata changes to a narrow path rather than `All`,
- coalesce/deprioritize task activity updates so input can preempt them,
- avoid synchronous shell-state export and render/chrome work on child activity churn,
- remove or gate expensive diagnostics/visual scans during high-frequency updates.

The first implementation should not start with broad off-thread refactoring. It should split only the minimum pure computation needed to keep UI-thread apply small and measurable. Avalonia-bound collection, property, visual-tree, scroll, and focus changes must remain on the UI thread.

## Recommended Implementation Sequence

This is the current max-confidence default for a later implementation prompt:

1. Add low-overhead instrumentation that can prove or disprove the leading theories without launching the GUI from the agent:
   - whole `SyncFromSession` and `SyncMessages` duration,
   - projection and replacement-context construction duration,
   - render-cache hit/miss count and reason, not only rows changed,
   - `RowsChanged`, `RowsNoOp`, projected row count, and total realized transcript item count,
   - `ToolActivity`, `Capabilities`, `Children`, `SessionCatalog`, and `All` sync-scope counters,
   - global-hub subscriber count and dispatch duration windows,
   - Zellij `RequestRender` reason/generation, layout-fingerprint changed/not changed, visible/hidden pane counts, subagent-slot count,
   - `CommitRenderPlaceholders`, `ArrangeTab`, `RefreshRenderedPaneActivityChrome`, visual-descendant count,
   - `ExportShellState`, draft-capture pane count, queued/saved/no-op save-loop counts,
   - a UI-thread heartbeat/tick-delay metric and, where feasible, root pointer/key input delay timestamps.
2. Apply the smallest control-side fix for global replacement-context invalidation:
   - avoid including a global task-activity replacement-context fingerprint in every message fingerprint,
   - make task/activity replacement fingerprints row/key-scoped where practical,
   - prove a one-task subtitle/summary change does not re-render unrelated transcript rows.
3. Add a narrow `ToolActivity` path or coalescing path:
   - update affected task rows/chips/session-bound task facts without full foreground transcript apply when transcript/capability data did not change,
   - compare stable visible task-summary fields so timestamp-only churn does not cause visible no-op `ToolActivity` syncs.
4. Fix pure `SessionCatalog` fall-through:
   - map it to no presentation sync or a narrow non-transcript path in `OpenCodeControl`,
   - preserve runtime catalog notifications for callers that actually consume catalog state.
5. Add SampleHost coalescing only where instrumentation shows churn:
   - skip full render when visible layout/chrome fingerprints do not change,
   - coalesce/deprioritize hidden subagent lifecycle render/save work,
   - replace repeated visual-tree badge scans with maintained registrations if scans are measured expensive,
   - do not shut down hidden sessions or disable persistence as default performance fixes.
6. Keep global event-hub parallelization/redesign out of the first slice:
   - treat it as an amplifier,
   - reduce needless notifications/UI sync first,
   - add per-subscriber/handler-duration diagnostics only if aggregate hub dispatch time is high.

## Fastest Confirmation Checklist

During a live reproduction, capture or add low-overhead timing for:

1. Control sync diagnostics:
   - `changeKind`, `scope`, foreground/background,
   - `flush-start` to `sync-applied` gaps,
   - specifically `ToolActivity`, `Capabilities`, and `All`.
2. Render apply diagnostics:
   - projected row count,
   - rows applied/changed/no-op,
   - tail render cache hit,
   - apply duration.
3. Total `SyncMessages` duration versus recorded `ApplyDurationMs`:
   - existing apply stopwatch excludes later projection diagnostics.
4. Runtime/global event diagnostics:
   - global hub subscriber count and dispatch duration,
   - event type counts,
   - `SessionCatalog` events.
5. Runtime refresh diagnostics:
   - selected routes,
   - refresh duration,
   - state-lock wait/duration,
   - slow-lane queued count.
6. Zellij SampleHost timings:
   - `RequestRender` reason and `CommitRenderPlaceholders` duration,
   - `ExportShellState` duration,
   - `EvaluateLayoutOptions` / `ArrangeTab` duration,
   - visible vs hidden pane count,
   - subagent slot count,
   - visual descendant count in activity chrome refresh.

Do not rely on `RowsChanged` alone. Long transcript stalls can still come from full-pass render-state recomputation, cache churn, replacement-context construction, or diagnostics even when final row mutation counts look small. The render-state cache size and cache hit/miss behavior must be measured directly.

Current capture gap: DebugHost has diagnostic capture routes, but Zellij SampleHost does not currently appear to expose an equivalent diagnostic capture surface. Prefer internal/sample-local instrumentation for Zellij capture rather than making diagnostics a new public stable API by default.

## Subagent Review Evidence

Three read-only investigate agents were dispatched after the corrected premise was clarified. They did not mutate files, build, test, restore, fetch, or create worktrees.

| Lane | Task id | Scope | Key conclusions |
| --- | --- | --- | --- |
| Runtime/event pipeline | `session-id-0336` | Runtime/global events, refresh, locks, diagnostics | `SessionCatalog` likely falls through to `All`; global event hub serial fanout can backlog; hidden sessions may still be active; `ToolActivity` and refresh/slow-lane/state-lock paths can burst UI notifications. |
| Control/view-model sync | `session-id-0335` | `OpenCodeControl`, view-model sync, render fingerprints, diagnostics | Strongest theory: task activity summary changes global replacement-context fingerprint included in every message fingerprint, so tiny subtitle update can invalidate all rows; `ToolActivity` is foreground full-transcript work. |
| Zellij SampleHost | `session-id-0334` | Hidden panes, render/layout/hydration, shell state | Hidden subagent state can still trigger source-pane reconciliation, immediate shell-state export, `RequestRender`, layout/chrome rebuilds, and visual-tree scans. |

## Max-Confidence Review Evidence

Four additional read-only investigate lanes reviewed this plan after it was persisted. They did not mutate files, build, test, restore, fetch, create worktrees, or launch the UI.

| Lane | Task id | Scope | Key conclusions |
| --- | --- | --- | --- |
| Control/render review | `session-id-0333` | Control/view-model/rendering correctness and feasibility | Confirmed global replacement-context fingerprint invalidation as the highest-value control-side target; recommended row/key-scoped fingerprints, render-cache hit/miss diagnostics, narrow `SessionCatalog`, and a `ToolActivity` fast/coalesced path. |
| Runtime/event review | `session-id-0332` | Runtime events, catalog mapping, hidden subagent fanout, backpressure | Confirmed pure `SessionCatalog -> All` is source-supported and should be narrowed; treat global-hub fanout as amplifier rather than first redesign target; de-dupe visible-stable child `ToolActivity` summary changes. |
| SampleHost review | `session-id-0331` | Hidden panes, render/layout/chrome, shell-state persistence | Confirmed hidden panes can remain live; instrument render/save/chrome work; do not shut down hidden sessions or disable persistence by default; distinguish `ExportShellState` UI-thread risk from background JSON/file work. |
| Validation/workflow review | `session-id-0330` | Plan quality, proof strategy, repo workflow, validation route | Recommended instrumentation first plus targeted fixes in one slice; noted `RowsChanged` alone can mislead; downgraded pure `SessionCatalog` as primary cause; identified Zellij diagnostic capture gap; no human decisions needed. |

## Flat Done Ledger

- [x] Loaded `worktree-flow` before write work.
- [x] Created exclusive task worktree from fetched `origin/dev`.
- [x] Preserved corrected user premise and symptom distinction: input starvation while UI updates continue.
- [x] Recorded ranked runtime/control/SampleHost theories with source evidence.
- [x] Recorded threading/refactor assessment for what can move off UI thread versus what must stay on UI thread.
- [x] Recorded fastest confirmation checklist for the next implementation/instrumentation pass.
- [x] Recorded subagent task ids and conclusions.
- [x] Ran max-confidence read-only review with four investigate lanes.
- [x] Recorded max-confidence defaults, no-human-decision status, implementation sequence, and residual proof gaps.
- [x] Implemented row/key-scoped replacement-context fingerprints so task/todo replacement invalidation is scoped to messages with matching tool keys instead of every transcript row.
- [x] Implemented task-activity-only narrow transcript-row refresh for existing task tool rows, with fallback to full message sync only when the projected message order is no longer safe for narrow apply.
- [x] Moved pure `ToolActivity` sync to the background dispatcher pump so UI input can preempt task subtitle updates while all bound collection/property mutation remains on the UI thread.
- [x] Implemented visible-stable task activity de-dupe in runtime child activity summary storage and in control-side pure `ToolActivity` queueing, ignoring timestamp-only churn.
- [x] Mapped pure `SessionCatalog` changes to `None` presentation sync while preserving runtime catalog invalidation/notifications for host/catalog consumers.
- [x] Added focused Controls tests for row-local task activity invalidation, nested working-row task activity refresh, input-yield/background task activity sync, timestamp-only no-op de-dupe, and pure `SessionCatalog` no-op presentation mapping.
- [x] Ran focused `Risk=TranscriptRendering` validation and the repo fast suite successfully after the nested-row review fix.
- [ ] Validate live UI/input behavior. Not run; requires manual/operator or explicitly authorized app launch.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows/Zellij reproduction | Blocked / not run | Agents must not launch SampleHost GUI without explicit authorization. |
| Runtime/control diagnostic snapshot from actual stall | Not available | Need operator capture or explicit follow-up instrumentation/run. |
| Zellij SampleHost diagnostic capture route | Gap identified | DebugHost has diagnostic routes; Zellij capture likely needs sample-local/internal instrumentation unless operator provides a snapshot route. |
| Product fix | Implemented in task-branch worktree for local handoff | Four targeted fixes only; no instrumentation, SampleHost coalescing, GUI smoke, event-hub redesign, public diagnostics API, hidden-session shutdown/reset, or persistence changes. |
| Bypasses | None used | No fake validation or narrowed runtime proof claimed. |

## Later Validation Strategy For Implementation

When a separate implementation prompt begins, likely validation should include:

- focused Controls tests proving task activity changes are row/key-local and do not invalidate unrelated transcript rows,
- focused Controls tests for render-cache hit/miss diagnostics or cache-local behavior,
- focused sync-scope tests for pure `SessionCatalog`,
- Zellij headless tests for hidden-subagent render/save coalescing if SampleHost code changes,
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`,
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`,
- add `Risk=TranscriptScroll` if layout/scroll behavior changes,
- add `Risk=RuntimeSidecar` only if runtime route/event/global-hub behavior changes.

Manual Windows/Zellij proof remains blocked/not run unless the operator provides a capture or explicitly authorizes that exact GUI launch.

## Validation

Current implementation validation:

- passed: targeted Controls regression command `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TaskActivitySummaryChangeUpdatesOnlyOwningTranscriptTaskRowAfterInputYield|FullyQualifiedName~ToolActivityNarrowSyncUpdatesTaskReplacementNestedInWorkingRow|FullyQualifiedName~ToolActivityTimestampOnlyChangeDoesNotResyncTranscriptRows|FullyQualifiedName~PureSessionCatalogChangeDoesNotSyncPresentation"`; selected two tests because the timestamp-only and catalog names were not exact.
- passed: corrected behavior coverage through `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`; actual additional test names are `TimestampOnlyTaskActivityChangeDoesNotQueuePresentationSync` and `PureSessionCatalogChangeDoesNotRefreshControlPresentation`; result was 99 passed.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; final state passed across all projects: Core 16, Runtime 604, Controls 469, DebugHost 84, ZellijSampleHost 318, LspBroker 13.
- passed: `git diff --check`.
- passed: `git diff --name-only --diff-filter=U` found no unresolved files.
- not run: GUI/app smoke; blocked unless explicitly authorized by the operator.

Earlier docs-only validation for the investigation handoff:

- passed: `git diff --check` before staging tracked docs changes.
- passed: `git diff --cached --check` after staging the new plan and index update.
- passed: conflict-marker scan for edited Markdown under `plans/`.
- passed: changed-file/diff review.

Product build/tests are applicable for the current implementation slice; targeted Controls coverage, `Risk=TranscriptRendering`, and the repo fast suite passed after the review fix.
