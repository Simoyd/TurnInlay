# Zellij SampleHost Responsive Refresh Plan

Date: 2026-05-29

## Status

- Phase: local task-branch handoff commit `75e297044d9b44e929777ee776d983bb97761cab` exists for the resolved `origin/dev` merge and final review-fix on `ai/responsive-refresh-plan`; subsequent closeout integration resolved the later `origin/dev` workspace-tab interaction overlap while preserving the responsive render pipeline; sample-local render, persistence, lifecycle, hidden-badge, retained-host, focus, close-blocking, stacked retained-slot, close stack-selection race, close-save hydration restart, shutdown mutation blocking, and hydration-CTS cleanup slices are implemented; Phase 4 lazy control ownership remains deferred.
- Current confidence: high for the sample-local responsive framework after focused regression validation, full Zellij SampleHost validation, and the full fast suite passed after closeout integration; medium for whether a later `OpenCodeControl` transcript virtualization slice is needed before the last visible-control jank is gone.
- Next action: merge/push closeout is authorized; do not continue feature implementation or claim visual snappiness until manual/profiling evidence exists.
- Human decisions: none for the conservative default route.

## Goal

Make Zellij SampleHost pane/workspace/layout interactions feel immediate even when many panes have active sessions or long transcripts.

The desired operator experience is:

- workspace/layout/pane chrome reacts immediately;
- pane areas can show greyed placeholders, skeletons, or spinners while heavier controls hydrate;
- slow pane/session/persistence work does not freeze unrelated shell interaction;
- rapid switch-switch-back, layout cycling, add/close churn, and stale async completions are safe;
- active sessions continue unless the user explicitly starts a lifecycle operation such as pane close, workspace removal, reset, or shutdown.

## Scope

- Sample-local responsive operation framework under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Workspace selection, layout selection/cycling, stacked-pane selection, add/close pane, add/remove workspace, workspace rename/path/default-model changes, pane workspace retarget, startup/catalog loading, shell-state persistence, close/shutdown, hidden active-session events, and rapid repeated operations.
- Tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` and control/runtime tests only where a later measured `src/` change is made.
- Possible reusable-control follow-up only when the bottleneck is intrinsic to one visible `OpenCodeControl` and cannot be solved by sample-local scheduling/diffing/lazy ownership.

## Out Of Scope For This Resumed Lane

- Further implementation beyond the resumed final integration/fix scope unless explicitly requested.
- New `samples/OpenCodeAvalonia.SampleOrchestration` or an equivalent shared sample orchestration layer.
- Public reusable shell/workspace/layout APIs for host apps.
- Provider/account UI, destructive retention/archive/delete semantics, official/ambient sidecars, arbitrary sidecar negotiation, or broader RC release claims.
- Agent-run GUI smoke. Windows/Zellij visual validation remains manual/operator-owned unless explicitly delegated later.

## Resume Checkpoint 2026-05-29

This checkpoint was added so work can be resumed after restarting OpenCode.

### Git State To Resume

- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-responsive-refresh-plan`
- Branch: `ai/responsive-refresh-plan`
- Base planning commit already on branch: `d729fe0 docs: plan responsive Zellij refresh`
- Earlier pre-integration state before the current `origin/dev` merge: uncommitted implementation changes in:
  - `plans/2026-05-29-zellij-responsive-refresh-plan.md`
  - `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs`
  - `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`

### Implemented In The Task Worktree

- Render transaction framework:
  - render generation and hydration cancellation;
  - immediate workspace/layout/pane placeholder commit;
  - latest-generation pane hydration after dispatcher yield;
  - stale hydration drop accounting/test hooks;
  - hot render call-site replacement for workspace selection, layout selection/cycling, add pane, stack selection, close/removal, and related shell rerenders.
- Retained-host/scoped-detach fix:
  - unchanged pane-grid topology refreshes existing slot hosts instead of clearing the pane grid;
  - already-mounted visible `OpenCodeControl` instances are not detached/reattached by chrome-only renders;
  - pane-control focus capture/restore is separate from sample-chrome focus and is covered by headless tests.
- Placeholder/chrome support:
  - lightweight pane placeholder visuals with accessible status/automation text;
  - placeholder and activity badge styles in `ZellijSampleChrome.Styles.axaml`.
- Async/coalesced shell-state persistence:
  - UI-thread immutable shell-state snapshot capture;
  - background fingerprint/JSON/write-through save work;
  - save generation and follow-up coalescing;
  - close-time durable save barrier;
  - save-in-progress no longer surfaces as an ordinary interaction failure;
  - active-session event dirty reduction for non-persisted status churn.
- Lifecycle responsiveness:
  - pane operation kind/generation state;
  - workspace removal generation state;
  - close-started-pane pending placeholder while durable model membership remains until shutdown success;
  - workspace-removal pending state that allows unrelated navigation;
  - bounded concurrent shutdown for workspace/global shutdown paths;
  - captured-id and operation-generation guards for start/reset/close/workspace-switch completions;
  - close-time shutdown/mutation-blocking starts before the durable save barrier.
- Hidden/placeholder activity read model:
  - sample-local pane activity fields for submitted prompts, session status text, pending approval/question, and raised errors;
  - workspace, stacked-tab, and placeholder badges update from existing eager `OpenCodeControl` events;
  - hidden activity chrome updates do not force transcript UI hydration.

### Resume Integration Result 2026-05-29

- Merged current `origin/dev` into the task branch with `--no-commit` and resolved conflicts in `plans/README.md` and `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- Preserved upstream Zellij workspace icon/tab polish, tab-to-pane no-gap polish, control workspace/type-first startup changes, and related docs/tests while keeping the responsive-refresh behavior.
- Replaced a stale upstream `RenderActiveTab()` call in workspace icon changes with `RequestRender("workspace icon changed")` so the merged SampleHost keeps the responsive render scheduler.
- Fixed stacked retained-host refresh by deriving the actual pane slot assignments from the resolved layout tree; stacked layouts now retain and hydrate only the selected stack child slot instead of requiring hosts for every logical `VisiblePanes` entry.
- Fixed started stacked-pane close selection by computing the fallback from the pre-removal arrangement immediately before removal and skipping fallback overwrite when the user selected another stack member while shutdown awaited.
- Fixed old hydration cancellation-source cleanup by disposing canceled render hydration CTS instances after their render task completes, with internal test-only accounting.
- Confirmed eager hidden `OpenCodeControl` construction remains deliberately deferred/out of scope for this lane.
- Kept changes sample-local except for upstream work already present in `origin/dev`; no public `src` APIs, runtime/sidecar behavior, provider/account UI, SampleOrchestration, lazy control ownership, runner-backed hidden ownership, transcript virtualization, or GUI smoke were added by this resumed responsive-refresh lane.

### Abort Restart Checkpoint 2026-05-29 After First Implementation Pass

- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-responsive-refresh-plan`.
- Branch: `ai/responsive-refresh-plan`.
- Merge state: current `origin/dev` was merged with `--no-commit`; conflicts were resolved; `git status` reports `All conflicts fixed but you are still merging` and the merge commit has not been created.
- User instruction at this checkpoint: abort after documentation so a restarted agent can resume; do not continue implementation, broad validation, handoff commit, push, merge-to-dev, or cleanup in this lane.
- Direct responsive-resume changed files to review first: `docs/architecture/current-state.md`, `plans/2026-05-29-zellij-responsive-refresh-plan.md`, `plans/README.md`, `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- The staged merge result also includes current `origin/dev` changes in the full staged file set below; do not treat every staged file as authored by the responsive-resume lane.
- Full staged changed-file set at checkpoint: `NOTICE`, `README.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/reference/compatibility-versioning.md`, `docs/reference/control-contract.md`, `plans/2026-05-29-align-composer-bottom-baseline-plan.md`, `plans/2026-05-29-control-workspace-type-first-startup-plan.md`, `plans/2026-05-29-match-composer-button-widths-plan.md`, `plans/2026-05-29-tighten-composer-buttons-plan.md`, `plans/2026-05-29-transcript-selectable-hit-target-plan.md`, `plans/2026-05-29-zellij-chrome-like-tabs-icon-plan.md`, `plans/2026-05-29-zellij-responsive-refresh-plan.md`, `plans/2026-05-29-zellij-tab-pane-no-gap-plan.md`, `plans/README.md`, `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml`, `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState.cs`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellStateStore.cs`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijWorkspaceIconCatalog.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.AutomaticStartup.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.Composer.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.StartupOverlay.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.WorkspaceMenu.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControlStartupMode.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeWorkspaceSelector.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeWorkspaceSelector.axaml.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Api.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Lifecycle.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`, `tests/OpenCodeAvalonia.DebugHost.Tests/DebugHostTests.cs`, and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- Validation already reported for the resumed implementation lane: passed `git diff --check`; passed anchored conflict-marker scan over C#/Markdown/AXAML files; passed focused responsive regression filter with 3 tests; passed focused stacked/close regression filter with 3 tests; passed full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project with 154 tests.
- Validation not run for the resumed implementation lane: full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, GUI/manual smoke, and profiling/timing proof.
- Known deferrals remain lazy hidden `OpenCodeControl` ownership, runner-backed hidden session ownership, and transcript virtualization.
- Next action after restart: verify the assigned worktree/branch/status, inspect this checkpoint and staged merge result, decide whether to run final validation, then either commit the resolved merge result for local handoff or fix only a failing in-scope issue and update this plan before committing.

### Validation Evidence So Far

Recorded from implementation lanes before this checkpoint:

- Passed: full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project after render/hydration slice.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after the first render/hydration slice.
- Passed: focused async-persistence filters and full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project after persistence slice.
- Later full fast-suite run after persistence slice failed once on `DiagnosticTraceWindowsRetainCompletedSubmitStreamAndRefreshWithoutRawText`; exact rerun of that runtime test passed. The full fast suite has not been rerun after the lifecycle, hidden-badge, and retained-host/focus/close-blocking fixes.
- Passed: focused lifecycle filters and full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project after lifecycle slice.
- Passed: focused hidden-badge filters and full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project after hidden-badge slice.
- Passed: focused retained-host/focus/close-blocking filters and full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project after review-fix slice.
- Passed in each implementation lane: `git diff --check` after that lane.

Validation from resumed integration lane:

- Passed: `git diff --check` after conflict resolution.
- Passed: anchored conflict-marker scan over C#/Markdown/AXAML files after conflict resolution.
- Failed before tests, then fixed: focused responsive regression test build initially failed because merged upstream workspace-icon code called removed `RenderActiveTab()`; replaced with `RequestRender("workspace icon changed")`.
- Failed, then fixed: full Zellij SampleHost test project initially failed `StackedSelectionFallsBackAfterCloseAndPrunesWhenLayoutChanges` because the first close-race fix computed fallback after removal; recomputed from the pre-removal arrangement before removal.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes|FullyQualifiedName~StackedSelectedPaneChromeRenderKeepsRetainedSlotAndMountedControl|FullyQualifiedName~StartedStackedPaneCloseDoesNotOverwriteNewerStackSelectionAfterShutdownAwait"`.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~StackedSelectionFallsBackAfterCloseAndPrunesWhenLayoutChanges|FullyQualifiedName~StartedStackedPaneCloseDoesNotOverwriteNewerStackSelectionAfterShutdownAwait|FullyQualifiedName~StackedSelectedPaneChromeRenderKeepsRetainedSlotAndMountedControl"`.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` with 154 passed.

Final review-fix and validation evidence reported before handoff:

- Fixed final review bug: close-time save failure no longer cancels render hydration too early; close cleanup failure restarts render hydration after cancellation instead of leaving the shell visually stale.
- Fixed final review bug: stacked sub-tab mutation is blocked during `_shutdownStarted`, preserving shutdown mutation blocking while close/save cleanup is in progress.
- Clarified plan wording so local handoff is the next action and manual/profiling proof is not claimed.
- Fix review reported no blockers after these scoped fixes.
- Passed: `git diff --check`.
- Passed: anchored conflict-marker scan over `*.cs`, `*.md`, and `*.axaml`.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~CloseSaveFailureDoesNotCancelInFlightRenderHydration|FullyQualifiedName~CloseCleanupFailureRestartsRenderHydrationAfterCancel|FullyQualifiedName~NewRenderCancelsAndDisposesPriorHydrationTokenAfterBlockedGateCompletes"` with 3 passed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; reported project totals were LspBroker 13, Core 16, Runtime 399, Controls 259, ZellijSampleHost 157, and DebugHost 25.

Closeout integration evidence after `origin/dev` advanced to `eac2677214b6bd81a3c752ba6f98458e6f0a0ede`:

- Resolved the `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` overlap by preserving the responsive `RequestRender(...)`/generation/hydration pipeline and adapting the newer workspace-tab interaction focus target through it.
- Preserved the close-save hydration restart and shutdown mutation-blocking fixes while integrating the newer tab shell click, close-target exclusion, context-menu, focus-cue, and duplicate-automation-name focus behavior.
- Initial focused Zellij test run failed before tests on a generated Controls PDB file lock; serial rerun passed and classified the first result as a build file-lock issue.
- Passed: focused Zellij conflict regression filter with 15 passed using `-m:1`.
- Passed: full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project with 161 passed using `-m:1`.
- Passed: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"`; reported project totals were Core 16, Runtime 399, Controls 261, DebugHost 25, ZellijSampleHost 161, and LspBroker 13.

Validation still required before stronger claims:

- Manual Windows/Zellij UI smoke is still not run and is required before claiming visual snappiness.
- Profiling/timing proof is still not run and is required before claiming quantified latency improvements.

### Known Gaps And Explicit Deferrals

- Phase 4 lazy `OpenCodeControl` creation and runner-backed hidden session ownership are deliberately deferred. A read-only architecture review concluded they are feasible mostly sample-locally through existing runner seams, but too broad/risky for this checkpoint because they cut through session identity, drafts, persistence, active events, and many tests.
- Transcript virtualization/deferred transcript realization remains deferred until measurement proves one visible `OpenCodeControl` with a large transcript still exceeds the frame budget after sample-local scheduling/diffing.
- No public `src` APIs were added by the responsive-refresh lane.
- No sidecar policy/runtime behavior changes were made.
- No GUI/manual smoke or profiling proof has been run.

### Resume Instructions

Superseded/completed: these restart instructions are historical and no longer active. The resolved merge and final review-fix handoff already exists at local task-branch commit `75e297044d9b44e929777ee776d983bb97761cab`; follow-up docs corrections exist at local task-branch commits `5e01168aa860001b5b7f34259c4e08c361513fd0` and `498ff2e04cb453651af7ba189d3ec03d90bd88b8`.

Current next action is optional merge/push closeout only if explicitly authorized. Do not rerun final validation or create another local handoff commit solely from this stale checkpoint. Manual Windows/Zellij UI smoke and profiling/timing proof remain not run and not claimed; do not claim visual snappiness or quantified latency improvements without that evidence.

## Authority Inputs

- `AGENTS.md` product/workflow boundary, especially Zellij SampleHost sample-owned shell behavior and no `SampleOrchestration`.
- `docs/architecture/current-state.md` current Zellij SampleHost status.
- `docs/architecture/product-boundary.md` host-owned shell/workspace/persistence boundary.
- `docs/reference/control-contract.md` for `OpenCodeControl`, `OpenCodeRuntime`, and `OpenCodeRuntimeSessionRunner` seams.
- Existing startup-slice plan: `plans/2026-05-29-parallel-catalog-pane-startup-plan.md`.
- Five read-only `investigate` review lanes:
  - `session-id-0677`: product/UX scenario matrix.
  - `session-id-0676`: Avalonia scheduling and lazy hydration.
  - `session-id-0675`: control lifecycle, transcript, and runner boundaries.
  - `session-id-0674`: persistence, runtime lifecycle, races, and failure handling.
  - `session-id-0673`: architecture, sequencing, tests, and acceptance.

## Current Hot Zones

1. Synchronous full shell rebuild.
   - `SelectTab(...)`, `SelectLayout(...)`, `CycleLayout(...)`, and `AddPaneToActiveTab()` call `RenderActiveTab()` synchronously in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
   - `RenderActiveTab()` rebuilds workspace headers, refreshes layout selector items, arranges layout, detaches controls, clears the pane grid, and rebuilds layout nodes in one UI-thread pass.
   - `DetachPaneControls()` scans every pane in every tab and removes any parented `OpenCodeControl`, even when only the active layout changed.

2. Heavy control attach/reattach amplification.
   - `ZellijSamplePane` eagerly creates an `OpenCodeControl` in its constructor.
   - `OpenCodeControl` construction loads XAML, resolves many named controls, attaches handlers/timers, and binds the transcript view model.
   - `OpenCodeControl.OnAttachedToVisualTree(...)` queues transcript follow work, delayed dispatcher work, thinking animation updates, and startup backdrop refresh.
   - Transcript rendering currently uses `ItemsRepeater` with `NonVirtualizingStackLayout`; one visible large transcript can still be a single-control jank source after shell scheduling is fixed.

3. UI-thread persistence stalls.
   - Active-session events mark shell state dirty with immediate urgency.
   - The current save path exports state, fingerprints it, serializes JSON, writes with `FileOptions.WriteThrough`, and flushes to disk from the UI-thread path.

4. Lifecycle waits that block shell perception.
   - Started-pane close and workspace removal wait for graceful shutdown before final removal.
   - Workspace removal currently serializes shutdown work for target panes.
   - Startup/catalog loading has a separate plan, but this broader plan must integrate it so panes can show useful wait states immediately.

## Responsive Framework

### Core Terms

- **Arranged pane**: a pane selected by the current workspace/layout/stack arrangement.
- **Mounted pane**: an arranged pane whose real `OpenCodeControl` is currently attached to the visual tree.
- **Pane placeholder**: a lightweight sample-owned visual slot showing title, workspace/model/status, spinner or disabled state, and badges for approval/question/error/session activity.
- **Render generation**: a monotonically increasing token representing the latest workspace/layout/stack visual intent.
- **Operation generation**: a pane/workspace-specific token for lifecycle actions such as start, close, reset, workspace retarget, save, or removal.

### Render Transaction Model

Replace direct hot-path calls to `RenderActiveTab()` with a coalescing `RequestRender(...)`-style model.

1. Mutate cheap sample model state synchronously for the user action.
2. Increment the render generation and cancel the prior visual-hydration token.
3. Commit immediate chrome state in the same UI turn: active workspace header, layout selector selection, status text, disabled actions, and pane placeholders.
4. Yield/post so Avalonia can render the immediate placeholders before heavy pane hydration starts.
5. Hydrate real controls progressively under the latest generation.
6. Check the generation before and after every awaited step. Stale render completions must be silent no-ops.

Important default: visual-tree mutation remains UI-thread-only. “Parallel” means parallel non-visual work plus chunked/sequential UI-thread attachment.

### Incremental Layout And Retained Hosts

- Keep lightweight pane slot hosts keyed by pane id plus layout/stack role where needed.
- Diff the previous and next arrangement.
- Reuse still-mounted controls when the same pane remains visible and does not need reparenting.
- Detach only controls that are no longer mounted in the latest generation; do not scan and detach every pane in every tab.
- Build placeholders for all arranged panes immediately.
- Hydrate one heavy control per dispatcher slice at first; tune later only with measurement.
- For stacked layouts, hydrate only the selected stack member plus always-visible siblings. Unselected stack members remain tabs/status badges, not hidden mounted controls.
- Background hydration must not steal keyboard focus from the currently focused control or placeholder.

### Lazy Pane Control Ownership

Default future implementation path:

1. Stop treating `ZellijSamplePane` as “always has an `OpenCodeControl`”. Make pane model state independent from control instance state.
2. Create `OpenCodeControl` lazily for panes that become mounted.
3. Preserve host-owned pane metadata on the pane model: id, title, workspace override, preferred model, started/operation/failure flags, observed/restored session identity, run target, toolbar/action state, pending-removal state, and lightweight event badges.
4. Keep offscreen active sessions alive through `OpenCodeRuntimeSessionRunner` where possible, then attach a visible `OpenCodeControl` to the runner-owned session when mounted.
5. If runner conversion is too large for the first slice, first ship the render-generation/placeholders/diff framework while retaining current controls, then convert hidden active sessions to runner ownership as the next slice.

Do not use full session snapshots as visual freeze placeholders. A placeholder should use a cheap sample-owned read model, not persistence/recovery DTOs.

### Pane Hydration Ordering

Hydrate in this priority order:

1. The focused/current/source-candidate pane in the active workspace.
2. The selected stacked pane.
3. Other visible/arranged panes in visual order.
4. Optional hidden prehydration only if later measurement proves it helps and does not reintroduce jank; default is no hidden-tab hydration.

Each hydration step must verify:

- the render generation is still current;
- the workspace still exists and is still the active intended workspace;
- the pane still exists and is still arranged for mounting;
- the pane is not pending removal/shutdown unless the placeholder is intentionally showing shutdown state;
- no newer operation generation owns the pane.

### Persistence Scheduler

Replace UI-thread write-through autosave with a coalescing save scheduler.

- Capture an immutable `ZellijSampleShellState` snapshot on the UI thread.
- Serialize, fingerprint, write, flush, and replace/move on a background task.
- Preserve temp-file, write-through, lock, replace/move, retry, and fail-closed behavior.
- Structural “immediate” saves should mean “schedule as soon as the UI turn yields,” not “write synchronously on the interaction path.”
- Use a shell-state generation. A save completion may clear dirty state only if its captured generation is still latest.
- If a save is already running, mark a follow-up save pending instead of surfacing “save already in progress” as an interaction error.
- Dirty only when the persisted projection changes. Session-state event storms should not write shell state for status churn that is not persisted.
- App close remains a durable barrier: cancel visual hydration, block new shell mutations, flush the latest save generation, then perform pane shutdown. Close-time save failure keeps the existing fail-closed modal behavior.

### Runtime Lifecycle And Destructive-Intent Handling

- Add pane: update model and placeholder immediately; select the pane if the layout stacks it; start/hydrate only if the pane still exists in the latest operation/render generation.
- Close not-started pane: remove immediately and cancel pending hydration/start for that pane.
- Close started pane: replace with a “Shutting down...” placeholder immediately, disable pane actions, and keep durable shell-state membership until graceful shutdown succeeds. If shutdown fails, restore a visible pane/error placeholder and re-enable safe actions.
- Workspace removal: mark the workspace pending removal and disable target-workspace mutations; allow navigation and unrelated actions elsewhere. Shutdown target panes with bounded concurrency. Commit durable removal only after all target shutdowns succeed.
- Startup/catalog: integrate `plans/2026-05-29-parallel-catalog-pane-startup-plan.md`; start what is startable while catalog/default work proceeds, show configuration-blocked placeholders for panes waiting on catalog/default repair, and keep runtime sidecar coordination runtime-owned.
- Pane workspace retarget/reset: capture workspace id and pane id before async work; do not use ambient `ActiveTab` after awaits. If the pane is hidden during retarget, show badge/placeholder state and apply completion only to the captured target if it still exists.

### Hidden Active Session Events

- Hidden active sessions should update lightweight pane/workspace badges for approval, question, error, running/thinking, or completed state.
- Hidden events should not force transcript UI hydration.
- Selecting a pane with a badge should prioritize that pane’s hydration.
- Persist only stable binding metadata, session id, run target, and pane/workspace model state; do not persist transient status churn unless already part of the shell-state contract.

### Control-Level Follow-Ups If Measurement Requires Them

After sample-local scheduling/diffing/lazy ownership is in place, measure one visible `OpenCodeControl` hydrate with a large transcript.

If one control still blocks beyond the acceptance budget, promote narrow `src/OpenCodeAvalonia.Controls` work:

- transcript virtualization or tail-first/deferred transcript realization;
- per-frame/session-sync batching for transcript projection and property changes;
- startup backdrop snapshot throttling or skipping during hydration;
- title/toolbar update coalescing;
- public suspend/resume visual hydration API only if existing runner/session attachment cannot satisfy host needs.

Transcript virtualization is high risk because it can affect scroll anchoring, selection, expansion state, and transcript rendering expectations; it should be its own measured slice, not bundled with the sample shell scheduler.

## Scenario Matrix

| Scenario | Immediate shell response | Deferred work | Race/failure rule |
| --- | --- | --- | --- |
| Initial open/recovered state | Show workspace chrome and placeholder grid. | Start catalog and startable visible panes; hydrate active arranged panes first. | Catalog/default failures produce configuration-blocked placeholders, not fake defaults. |
| Select workspace | Active header and placeholder layout update immediately. | Cancel previous hydration; hydrate latest active workspace only. | Stale previous-workspace completions are ignored. |
| Rapid workspace switching | Every click updates selected chrome quickly. | Only latest render generation mounts controls. | No modal/status overwrite for stale cancellation. |
| Select/cycle layout | Selector/status reflect latest valid choice. | Coalesce intermediate render requests; hydrate latest arrangement only. | Invalid layouts keep prior arrangement and show blocked status. |
| Rapid layout cycling | Layout chrome keeps up with latest user intent. | Do not attach controls for intermediate layouts that lose the generation race. | Last valid selection wins. |
| Stacked pane switch | Stack tab/badge changes immediately. | Hydrate selected stack member; unselected members stay lightweight. | Removed selected pane falls to deterministic neighbor. |
| Add pane | New pane placeholder appears immediately. | Start/hydrate if pane still exists and latest generation wants it. | Startup failure marks pane off/error without host-level reset. |
| Close not-started pane | Pane disappears immediately. | Cancel pending visual/start work. | No runtime shutdown claim. |
| Close started pane | Pane becomes shutting-down placeholder. | Graceful shutdown runs off interaction path. | Durable removal only after success; failure restores/error-shows pane. |
| Remove workspace | Workspace marked pending/removing; other workspaces remain usable. | Bounded concurrent shutdown for target panes. | Workspace remains durable until shutdown succeeds. |
| Add workspace | Header and first placeholder appear immediately. | Catalog/default validation then start/hydrate new pane. | Invalid path/title keeps current dialog/status behavior. |
| Rename workspace | Header text changes immediately. | No pane hydration required. | Dialog applies to captured workspace id only. |
| Change workspace path | Workspace metadata/status updates; eligible panes show pending retarget. | Empty/eligible panes may reset/start under operation generation. | Started panes keep applied workspace until explicit eligible switch/restart. |
| Change default model | Metadata/status updates. | Future fresh panes use default; existing panes are not silently retargeted. | Catalog invalid keeps retry/status path. |
| Pane workspace switch | Pane shows switching/disabled placeholder or detail state. | Reset/start work applies to captured pane id. | Failure restores prior config/draft where current behavior requires it. |
| Startup overlay request | Pane enters starting spinner/off state. | Runtime start continues even if pane becomes hidden, unless pane is removed. | Runtime fail-stop remains app/host-level reset only. |
| Hidden approval/question/error | Workspace/pane badge updates. | Transcript UI waits until pane is selected/hydrated. | No hidden control hydration solely for badge. |
| Prompt/cancel during shell refresh | Visible pane command remains responsive. | Background hydration yields to active control input. | Control error path remains existing `ErrorRaised`/status flow. |
| Dialog open then selection changes | Dialog remains tied to captured id. | Apply rejects if target disappeared/pending removal. | Cancel is no-op. |
| Header placement toggle/window resize | Chrome reflows immediately. | Avoid pane hydration unless arrangement truly changes. | Focus restored by stable id, not label text. |
| Shell-state autosave burst | UI stays responsive; status may show save pending/failed. | Saves coalesce and write off UI thread. | Dirty state retries; close-time failure blocks close. |
| App close with pending work | Cancel view hydration and block new shell mutations. | Flush latest save, then shutdown started/pending panes. | Failure keeps window open; no force-kill/delete claim. |

## Implementation Sequence

### Phase 0: Baseline And Instrumentation

- Add sample-local diagnostics for render request count, coalesced render count, render generation, placeholder commit latency, per-pane hydration duration, stale completion drops, save queue latency, save write duration, and UI-thread warning durations.
- Add a debug-visible status/diagnostic route only if existing test hooks are insufficient; avoid public product APIs.
- Do not claim performance improvement until manual/profiling evidence exists.

### Phase 1: Render Generation And Placeholder Commit

- Introduce render generation/cancellation and replace direct `RenderActiveTab()` hot-path calls with a request/coalescing model.
- Commit workspace/layout chrome and pane placeholders synchronously.
- Yield before heavy hydration.
- Add tests with gated hydration proving rapid workspace/layout changes are last-writer-wins.

### Phase 2: Incremental Diff And Scoped Detach

- Split arrangement calculation from control mounting.
- Keep retained pane slot hosts and update only changed slots.
- Replace all-tab `DetachPaneControls()` with scoped detach/unmount for panes not mounted by the latest arrangement.
- Hydrate mounted panes one per dispatcher slice, prioritized by current/source/stack selection.

### Phase 3: Async Shell-State Save Scheduler

- Capture immutable shell state on UI thread, then fingerprint/serialize/write on background work.
- Add save generation and follow-up pending-save behavior.
- Preserve close-time durable save barrier and failure modal.
- Add tests with gated save tasks proving UI operations remain possible while save is blocked.

### Phase 4: Lazy Control Creation And Hidden Session Ownership

- Decouple `ZellijSamplePane` model state from eager `OpenCodeControl` construction.
- Lazily create controls for mounted panes.
- Move hidden active sessions toward `OpenCodeRuntimeSessionRunner` ownership where needed.
- Add lightweight hidden badges/read models for session activity without transcript hydration.

### Phase 5: Lifecycle Concurrency And Optimistic Pending States

- Optimistically show pending placeholders for started-pane close and workspace removal.
- Keep durable model membership until graceful shutdown succeeds.
- Bound concurrent shutdown for workspace/global shutdown paths.
- Guard every async start/shutdown/reset/status completion by captured id plus operation generation.

### Phase 6: Measured Control-Level Work Only If Needed

- Measure single visible-control hydrate with large transcripts after Phases 1-5.
- If still janky, split separate `src/OpenCodeAvalonia.Controls` work for deferred transcript realization/virtualization, sync batching, or overlay throttling.

### Phase 7: UX Polish, Accessibility, And Manual Proof

- Ensure placeholders/spinners have clear automation names, status text, disabled reasons, and keyboard/focus behavior.
- Request/operator-run Windows Zellij SampleHost manual smoke when implementation is ready.
- Record manual evidence in the active implementation plan before claiming visual snappiness.

## Defaults And Decisions Made

- Keep the main framework sample-local first.
- Keep active runtime sessions alive when panes are hidden; do not cancel real sessions just because visual hydration was canceled.
- Do not prehydrate hidden tabs by default.
- Do not make visual removal durable before graceful shutdown succeeds.
- Keep shell-state write-through safety; move work off the UI path rather than weakening persistence semantics.
- Treat `OpenCodeRuntimeSessionRunner` as the preferred existing seam for hidden session continuity.
- Defer public reusable control API decisions until after measurement proves existing seams are insufficient.

## Human Decisions

None for the conservative default route.

Future decisions only if later implementation evidence shows the default route is insufficient:

- Whether to expose a public reusable control suspend/resume hydration API under `src/`.
- Whether to accept a destructive semantic change where close/remove is durable before graceful shutdown succeeds. Current default rejects this.
- Whether to authorize agent-run GUI smoke. Current default keeps UI smoke manual/operator-owned.

## Gaps, Concerns, And Blockers

- No planning blocker found.
- The unmeasured risk is one visible `OpenCodeControl` with a large non-virtualized transcript still exceeding the frame budget after shell-level chunking.
- “Parallel hydration” must not be interpreted as background-thread visual-tree mutation. Avalonia control mutation stays on the UI thread.
- Runner-backed hidden panes must preserve session identity, run target, draft/focus/scroll expectations, and exact shell-state recovery semantics.
- Persistence refactor must not lose fail-closed close behavior or exact persisted pane/session bindings.

## Acceptance Criteria For Future Implementation

- Workspace/layout/pane chrome visibly responds within one dispatcher turn; target budget is approximately 100 ms for visible feedback, not for runtime/provider completion.
- Rapid workspace switching, rapid layout cycling, and stack selection churn are last-writer-wins with no stale visual resurrection.
- Adding a pane displays a placeholder immediately and does not block existing visible pane input.
- Closing/removing started panes shows pending state immediately while preserving durable recovery until shutdown success.
- Shell-state saves do not block unrelated workspace/layout/pane interaction while disk write is gated or slow.
- Hidden active-session events update badges/status without hydrating hidden transcript UI.
- Long-transcript visible pane hydration is measured; if it still janks, a separate control-level plan/slice is opened.
- Existing persistence/recovery, workspace-removal, pane-start, and shutdown correctness tests continue to pass.

## Validation Strategy For Future Implementation

- Unit/headless tests with gated render/hydration operations proving latest-generation wins and stale completions are ignored.
- Tests for rapid tab/layout/stack selection while catalog/start/save tasks are intentionally blocked.
- Tests for add/close pane during pending hydration/start and for workspace removal during active navigation.
- Tests for async shell-state save coalescing, retry, dirty-generation handling, and close-time barrier behavior.
- Tests for hidden badge updates without hidden transcript control hydration once runner-backed hidden sessions are introduced.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after implementation. Final validation before the current handoff reported this passed; rerun only if the staged work changes or the coordinator requires fresher proof.
- Run matching slow risk groups only for touched areas, such as `Risk=TranscriptScroll` / `Risk=TranscriptRendering` for transcript virtualization or `Risk=RuntimeSidecar` for runtime/shared-sidecar behavior changes.
- Manual Windows Zellij SampleHost smoke remains required before claiming visual snappiness: cold start, slow catalog, multiple active panes, long transcript pane, rapid workspace/layout switches, add/close pane, remove workspace, close during startup/save, and persistence enabled.

## Implementation Handoff Notes

- Start with Phases 0-2 before touching runtime/session ownership. That isolates the render scheduler/diff benefit and reduces risk.
- Keep code shape data-first: pane/workspace state records plus narrow procedural services/helpers; avoid a generic sample orchestration layer.
- Prefer internal sample-local types such as render requests, render generation, pane placeholder state, hydration queue item, save scheduler state, and operation generation.
- Every awaited operation must capture ids and generation tokens; never mutate current UI state after an await by reading ambient `ActiveTab` alone.
- Keep docs current if public control contracts, persistence semantics, or current repo truth change during implementation.

## Done Ledger

- Created a dedicated responsive-refresh planning artifact.
- Recorded the current hot zones from source investigation.
- Recorded five read-only subagent review lane ids, lenses, and synthesized findings.
- Defined the sample-local responsive render/hydration/persistence/lifecycle framework.
- Covered workspace, layout, stack, pane, workspace-management, startup, persistence, hidden-event, dialog, resize, and close scenarios.
- Recorded implementation sequencing, acceptance criteria, validation strategy, defaults, human-decision status, and known risks.
- Implemented the first sample-local render-transaction slice in `samples/OpenCodeAvalonia.ZellijSampleHost`: render generation/cancellation, immediate pane placeholders, latest-generation hydration, focused render call-site replacement, and scoped mounted-control detach.
- Added placeholder styling and deterministic Zellij SampleHost tests for placeholder-before-hydration and stale hydration drop under rapid render-generation churn.
- Implemented Phase 3 async shell-state persistence in `samples/OpenCodeAvalonia.ZellijSampleHost`: UI-thread immutable snapshot capture, background fingerprint/write-through store work, save generation/follow-up coalescing, close-time save barrier, and active-session event dirty reduction for non-persisted status churn.
- Added gated slow-save tests covering navigation during a blocked write, follow-up coalescing to the latest persisted projection, and close waiting for a pending background save before shutdown.
- Implemented Phase 5 lifecycle pending-state and generation guards in `samples/OpenCodeAvalonia.ZellijSampleHost`: pane operation kinds/generations, close/removal shutdown placeholders that do not hydrate real controls, durable membership until successful shutdown, captured-id stale completion checks for start/reset/close/workspace switch paths, and bounded concurrent shutdown for workspace/global shutdown paths.
- Added Phase 5 tests covering immediate close pending placeholders and durable state, stale close/start completion drops, workspace-removal target pending state with unrelated navigation, and bounded workspace shutdown concurrency.
- Implemented the smaller safe hidden-session read-model slice recommended by review lane `session-id-0672`: sample-local pane/workspace activity badges for hidden or placeholder panes derived from existing eager `OpenCodeControl` events, with direct lightweight chrome/status refresh and no lazy ownership or runner-backed hidden-session changes.
- Added Zellij SampleHost tests proving hidden workspace activity and gated placeholder approval badges update without hydrating hidden transcript controls.
- Implemented required review fixes from `session-id-0660`: unchanged pane-grid topology now refreshes existing retained slot hosts instead of clearing the entire pane grid, already-mounted visible `OpenCodeControl` instances are not detached/reattached by chrome-only renders, pane-control focus is captured/restored separately from sample chrome focus, and close-time shutdown state is set before the durable save barrier so shell mutations are blocked while save is pending.
- Added deterministic headless coverage for retained visible-control attachment across chrome-only renders, focused pane-control preservation across background chrome render, and close-time mutation blocking while a gated shell-state save is pending.
- Integrated current `origin/dev` into the task branch without creating the later handoff commit, resolved merge conflicts, and preserved both upstream Zellij/control startup polish and responsive-refresh behavior.
- Fixed resumed-review risks: stacked retained-slot refresh now checks actual rendered slot assignments, started stacked-pane close no longer overwrites a newer stack selection after shutdown awaits, old render hydration cancellation sources are disposed after their render tasks complete, and workspace icon changes use the responsive render scheduler.
- Added regression coverage for hydration CTS cleanup, stacked selected-pane retained-host refresh, and started stacked-pane close selection race.
- Added an abort/restart checkpoint after the first resumed implementation pass so a restarted agent can resume from the exact staged mid-merge state without continuing implementation in this lane.
- Fixed final review issues after the restart checkpoint: close save failure no longer cancels in-flight render hydration too early, close cleanup failure restarts render hydration after cancellation, and stacked sub-tab mutation remains blocked during `_shutdownStarted`.
- Recorded final fix-review and final validation evidence: fix review found no blockers; `git diff --check`, anchored conflict-marker scan, focused close/render regression filter, and full `Speed!=Slow` solution fast-suite were reported passing.

## Manual Blocker And Bypass Ledger

- Implementation: render-transaction and Phase 3 persistence-scheduler slices performed in the assigned task worktree only; transcript virtualization, lazy `OpenCodeControl` creation, public APIs, and runtime/sidecar behavior remain out of scope for this lane.
- Phase 4 deferral: lazy `OpenCodeControl` creation and runner-backed hidden session ownership remain deliberately deferred/out of scope for this implementation lane.
- Automated build/test validation: Zellij SampleHost test project passed after the Phase 3 implementation; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` completed with one unrelated runtime diagnostic failure that passed on exact rerun.
- Automated build/test validation for Phase 5 lane: focused lifecycle filter and the full Zellij SampleHost test project passed in the assigned task worktree; the full solution fast-suite recheck was still pending at that point and is superseded by the final review-fix validation entry below.
- Automated build/test validation for hidden badge lane: focused hidden-badge filter passed, then full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project passed in the assigned task worktree.
- Automated validation for resumed integration lane: `git diff --check` passed; anchored conflict-marker scan over C#/Markdown/AXAML files passed; focused responsive/stacked regression filters passed after fixes; full Zellij SampleHost test project passed with 154 tests.
- Automated validation for final review-fix lane: `git diff --check` passed; anchored conflict-marker scan over `*.cs`, `*.md`, and `*.axaml` passed; focused close/render regression filter passed with 3 tests; full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with reported project totals LspBroker 13, Core 16, Runtime 399, Controls 259, ZellijSampleHost 157, and DebugHost 25.
- Handoff/merge state: local task-branch handoff commit `75e297044d9b44e929777ee776d983bb97761cab` exists for the current resumed integration and final review-fix result; optional merge/push closeout remains the next action only if explicitly authorized.
- Documentation checkpoint lanes: only this active plan was updated to record the paused restart state and later final review-fix/final validation evidence before the handoff; no push, merge-to-dev, cleanup, product-code edit, test run, build run, or GUI launch was performed by this documentation-only correction lane.
- Profiler/timing proof: not run; future implementation must measure before claiming quantified latency improvements.
- Manual Windows/Zellij UI smoke: not run; future implementation should request/operator-run it before claiming visual snappiness.
- Live current-RID sidecar proof: not run; required only if future implementation changes runtime/shared-sidecar behavior or makes stronger runtime claims.
- Public API decision: not promoted; default route avoids new public reusable control APIs until measurement proves necessity.
