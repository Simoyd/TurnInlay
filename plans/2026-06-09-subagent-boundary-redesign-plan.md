# Subagent Pane Boundary Redesign Plan

## Status

- Phase: follow-up All Active durability fix implemented / deferred manual diagnostics recorded / merge-to-`origin/dev` closeout authorized
- Last updated: 2026-06-09
- Current confidence: high for focused SampleHost All Active/Subagent coverage and final broad fast/risk reruns; manual All Active live proof is still unresolved and deferred by user request; GUI smoke is not agent-run unless explicitly authorized
- Next action: commit diagnostic-tracking docs, push task branch to `origin/dev`, then fast-forward the protected root `dev`; no task-worktree cleanup unless separately requested
- Implementation: authorized by follow-up prompt; user explicitly deferred further diagnosis and authorized pushing this branch to `dev` and syncing the protected root

## Goal

Reframe Subagent Panels around the simplest durable boundaries before any new implementation:

1. `OpenCodeControl` observes a foreground `task` creation in the parent conversation, knows the task input because it renders it, and raises a host-consumable task-started event.
2. `OpenCodeControl` observes that same task complete, knows the task output because it renders and collapses/populates it, and raises a host-consumable task-completed event.
3. The host shell uses those events to add/update/remove sample-owned panes.
4. Fixed Recent mode keeps stable logical pane slots (`subagent #1`, `subagent #2`, etc.) and shifts assignments on each new task.
5. All Active mode creates one monitor pane per task-started event and closes that pane after the corresponding task-completed event plus a short delay.

## Scope

- Investigate existing runtime/control/sample seams around child sessions, child task lifecycle facts, transcript task rows, monitor panes, pane start/close sequencing, and fixed/all-active mapping.
- Identify every boundary required to connect the user-described simple model safely.
- Explain why current code became complex and where it still couples to the wrong seam.
- Produce an implementation handoff plan only; do not edit product/sample/test code in this turn.

## Out Of Scope

- Product, sample, or test implementation.
- New visible UI chrome, icons, rows, dialogs, pane controls, or layout changes.
- GUI/manual launches or live sidecar proof.
- Changing public contract docs beyond this planning record unless separately promoted.
- Pushing, merging, or cleanup.

## Implementation Lane Addendum

The follow-up 2026-06-09 implementation prompt supersedes the planning-only scope above for this lane only. Authorized writes are limited to the approved control/runtime/sample boundary implementation, focused tests, docs, and this active ledger. GUI/app launch, push/merge/cleanup, new visible chrome, sample orchestration layers, fake capability behavior, and official/ambient sidecar support remain out of scope.

## Merge Closeout Addendum

The later 2026-06-09 user instruction supersedes the prior no-push/no-merge scope for closeout only. The branch may be pushed by fast-forwarding `origin/dev` from this task branch, and the protected WSL root may be fast-forwarded to the resulting `dev` tip. Manual GUI diagnostics remain deferred and must not be agent-run as part of this closeout.

## Authority Inputs

- User boundary statement in the 2026-06-09 prompt.
- `AGENTS.md` product/workflow boundaries.
- `docs/architecture/product-boundary.md` host-vs-control split.
- `docs/reference/control-contract.md` current public control/runtime contracts.
- `docs/architecture/current-state.md` current subagent/child-session implementation truth.
- Existing source under `src/OpenCodeAvalonia.Controls`, `src/OpenCodeAvalonia.Runtime`, and `samples/OpenCodeAvalonia.ZellijSampleHost`.

## User-Proposed Boundary Model

### Input Boundary

- Parent control renders a task start with known input.
- Parent control raises a host event for task start.
- Parent control renders task completion with known output.
- Parent control raises a host event for task completion.

### Output Boundary

- Host owns pane layout and pane lifecycle.
- Fixed Recent mode keeps logical slot mapping independent of physical pane movement.
- On new task in Fixed Recent mode: slot 1 becomes new task/session, slot 2 becomes prior slot 1, slot 3 becomes prior slot 2, and so on.
- All Active mode adds one pane for each task-started event, placed after the parent agent pane, one at a time if layout/startup needs serialization.
- All Active mode closes the corresponding pane five seconds after task-completed event, with synchronization if close/layout/startup operations can race.

## Boundary Questions To Answer

1. What exact rendered control fact corresponds to “task started with input,” and does it already carry a stable task identity, child session id, parent session id, source message id, tool call id, status, title/input, and enough routing metadata?
2. What exact rendered control fact corresponds to “task completed with output,” and does it already carry the same stable identity plus completion/error status and output summary/content?
3. Can the control raise task-start/task-complete events directly from transcript projection state, or must those events come from normalized runtime facts before rendering?
4. Is the child session id available at task-start time early enough to start a monitor pane without route refresh races? If not, what should the event semantics be: task-started-with-session, task-started-pending-session, or session-bound-task-started?
5. What should happen if the task has no deterministic child session, multiple child sessions, background/foreground ambiguity, or mismatched parent/source metadata?
6. What is the minimal state the sample host needs per task/pane to avoid scraping `ChildSessions`, `ChildTaskLifecycles`, transcript rows, and catalog refresh facts independently?
7. Which current synchronization hazards are real: `OpenCodeControl.StartAsync` lifecycle serialization, pane add/remove layout mutation, runtime runner attach/detach, monitor pane startup, or close after shutdown?
8. What state must persist or restore for Fixed Recent and All Active, if any, and what should fail closed on invalid restore?
9. Are there public-contract implications for adding task start/completion events to `OpenCodeControl` or should this remain sample-only/internal until proven?
10. Which current code paths can be deleted or bypassed in a redesign because they solve the wrong problem?

## Initial Hypothesis

The user-described model is directionally correct: pane orchestration should subscribe to two edge events and mutate host-owned pane state. The likely missing boundary is not “more refreshes” but a single normalized task lifecycle event seam with stable identity and child-session attachment semantics. Current code appears to compensate for not having that seam by combining child-session lists, lifecycle snapshots, route refresh ordering, transcript inference, and sample-local pane heuristics.

## Investigation Lanes

| Lane | Scope | Agent/session | Status |
| --- | --- | --- | --- |
| Control/render boundary | Locate transcript task row state, collapse/completion knowledge, and control event points | `session-id-0410` | complete |
| Runtime/lifecycle boundary | Locate sidecar/runtime facts and identity semantics for task started/completed and child session attachment | `session-id-0409` | complete |
| Sample pane orchestration boundary | Locate fixed/all-active mapping, pane add/remove/start/close serialization, and current complexity sources | `session-id-0408` | complete |
| Concurrency/state boundary | Identify races around task bursts, pane lifecycle, event ordering, persistence/restore, and fail-closed cases | `session-id-0406` | complete |
| Contract/product boundary | Decide whether the seam belongs in reusable control/core or sample-only; list public contract/docs implications | `session-id-0407` | complete |

## Synthesized Findings

### The User Boundary Is Correct, With One Critical Refinement

The model should be as simple as the user described at the host boundary: task-start edge in, task-finished edge in, pane add/update/remove out. The critical refinement is that pane-opening events must be **session-bound task events**, not raw “a task tool row appeared” events.

Reason: the parent transcript can show the task input before a monitorable child session id is available. A monitor pane cannot attach until the event carries a deterministic child `OpenCodeSessionReference` because the monitor pane starts through an existing child session id (`RuntimeConfiguration.ExistingSessionId`). The clean boundary is therefore:

- raw parent task row may appear internally before child session binding;
- host-facing `TaskStarted` fires only when the foreground task row and exactly one deterministic child session are joined;
- host-facing `TaskFinished` fires when that same task key reaches terminal status with the parent task-row output/error facts currently known by the control.

No placeholder panes are required by default.

### The Current Code Knows The Required Data, But It Is Split Across Three Seams

The data needed for the user boundary already exists, but it is not exposed as one event-ready projection:

1. Parent transcript task row: `OpenCodeToolMessagePart` carries `CallId`, `ToolName`, `Status`, `Title`, `Summary`/output, `ErrorText`, and `Input` (`src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:740-753`; parsed in `OpenCodeRuntimeSession.ProtocolParsing.cs:879-916`).
2. Render/collapse UI: `OpenCodeToolDetailViewItem` renders the same message/tool id, input, output, error, and defaults pending/running tools expanded while completed/error tools collapse by default (`src/OpenCodeAvalonia.Controls/OpenCodeTranscriptDetailViewItems.cs:479-616`).
3. Child task lifecycle: `OpenCodeChildTaskLifecycle` carries child session, parent session id, source message id, tool call id, status, timestamp, and active/finished helpers (`src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:285-296`). It does **not** carry input or output.

The sample host currently has to combine child-session snapshots, lifecycle snapshots, transcript task rows, and pane activity state because the control does not publish a single host-ready task edge.

### Current Runtime Inference Is A Repair Source, Not The Host Event Boundary

The runtime already performs useful fail-closed inference:

- direct task metadata path extracts child session id, parent id, source message id, tool call id, and task status from foreground `task` tool metadata (`OpenCodeRuntimeSession.cs:9758-9826`);
- deterministic `/children`/child reference inference can join child refs to parent task tool rows when metadata is delayed (`OpenCodeRuntimeSession.cs:9652-9702`, `9829-9901`);
- background, malformed, mismatched, and multiple-child-per-task mappings fail closed (`OpenCodeRuntimeSession.cs:9903-9957`).

However, refreshes are coalesced and snapshot-oriented (`QueueRefresh`/`RefreshLoopAsync` at `OpenCodeRuntimeSession.cs:5405-5483`), and `/children` is a route repair source, not a reliable edge stream. The later implementation should derive stable edges by diffing a normalized control/runtime task projection, not by letting the sample host observe route refresh ordering.

### Why The Current Sample Became Complex

The Zellij SampleHost is doing boundary work that should be below the host pane boundary:

- `ObserveSourcePaneAllActiveChildSessions` merges `ChildTaskLifecycles` with sample-local inference from `ChildSessions` plus transcript messages (`MainWindow.cs:1141-1157`, `1187-1304`).
- All Active opens/closes panes from snapshot reconciliation, missing-snapshot grace, child monitor busy state, close-intent dictionaries, and stale-close restart paths (`MainWindow.cs:1427-1684`, `1755-1798`).
- All Active keys currently omit the source message id (`MainWindow.cs:1979-1987`), which is weaker than the runtime's `{parentSessionId, sourceMessageId, toolCallId}` task key.
- Fixed Recent uses a child-session activation registry (`ZellijSamplePane.cs:112-126`; `MainWindow.cs:1109-1128`, `2000-2027`) rather than a direct task-start activation stream.

This complexity accumulated because `ChildSessionsChanged` and `ChildTaskLifecyclesChanged` are snapshots, not edge events; the sample had to invent edge semantics itself.

### Completion Output Semantics

For this boundary, “output” should mean the **parent task tool row output/error that the control renders and collapses**, not the entire child session transcript. That output is `OpenCodeToolMessagePart.Summary` for completed tools and `ErrorText` for errored tools. Promising the child session's final answer as event output would be a larger product contract and is not needed for pane close/update orchestration.

## Missing Boundaries

1. **Session-bound task projection boundary.** A single normalized projection must join lifecycle identity/status with parent task-row display facts:
   - parent session id;
   - source message id;
   - tool call id;
   - child session reference/session id;
   - task status (`Pending`, `Running`, `Completed`, `Error`);
   - title/input/output/error display fields from the parent task row;
   - timestamp/ordering metadata.
2. **Stable task identity boundary.** Host and control should key task records by source pane/control plus `{parentSessionId, sourceMessageId, toolCallId}`. `childSessionId` attaches the pane, but should not be the only task identity.
3. **Edge-versus-snapshot boundary.** The control should expose task-start/task-finished edge events and a current deterministic task snapshot/read model. Edge-only is insufficient for enabling All Active after tasks are already running, recovering from missed/coalesced route updates, or restoring sample state.
4. **Session-bound start boundary.** Host-facing start events should wait until a deterministic child session exists. Raw task-row appearance without child session id remains internal transcript state and should not open a monitor pane.
5. **Terminal event boundary.** Finished means the same task key first transitions to `Completed` or `Error`. The event carries current parent-row output/error; output may be nullable if upstream terminal data is unavailable, but pane logic must not depend on non-null text.
6. **Fail-closed ambiguity boundary.** No event/pane action for missing ids, non-`task` tools, background or foreground-false metadata, parent mismatch, source message/tool mismatch, child equals parent, malformed metadata, or more than one child claiming one task key.
7. **Source-pane generation boundary.** The host must bind events to the source pane/control/session generation that produced them. Source pane close, reset, workspace change, or mode switch invalidates stale task events/timers.
8. **Host orchestration serialization boundary.** Pane add/start/reassign/close/timer operations should flow through a source-pane-scoped queue/actor. Timers enqueue intents back into that queue. This is needed because `StartPaneAsync`, `ClosePaneAsync`, `OpenCodeControl.StartAsync`, `ResetAsync`, and `ShutdownAsync` are async lifecycle operations and current code already has per-pane generations to avoid stale operations.
9. **Mode mapping boundary.** Fixed Recent and All Active should consume the same task edge/snapshot stream but maintain different host-owned mapping state:
   - Fixed Recent: stable logical slots with shift-on-start assignments;
   - All Active: one transient pane record per task key, closed after terminal event plus delay.
10. **Persistence/restore boundary.** The host persists pane layout, subagent mode/count, logical fixed slot assignments, child session references, and activation/order metadata. The control/runtime persists or restores session/conversation data only through existing session persistence and `ExistingSessionId` attach; it does not persist host pane policy or slot identity. Fixed Recent slot configuration and valid exact child session bindings may restore. All Active panes are transient: on host restart they should be dropped/closed by default because formerly active tasks are expected to be dead/canceled/inactive; if the reattached parent control later reports current deterministic active task facts, the host may reconstruct All Active panes from that snapshot. Invalid restored subagent state continues to fail closed.
11. **Product contract boundary.** Task lifecycle events belong on `OpenCodeControl` as narrow shell-navigation/lifecycle signals, not as a task-management API. The host still owns panes, routing, storage policy, assignment policy, and layout.

## Redesign Direction

### Control/Runtime Direction

- Keep runtime's fail-closed extraction/inference as the data source.
- Add or derive a control-level task projection that joins `OpenCodeChildTaskLifecycle` identity/status with the matching parent `OpenCodeToolMessagePart` display data.
- Publish public `OpenCodeControl` events such as task started and task finished from control sync/projection, alongside or near current `ChildTaskLifecyclesChanged` handling. Do not scrape Avalonia visual items or status strings.
- Also expose a current deterministic task snapshot so hosts can seed All Active/Fixed Recent when the mode is enabled after tasks are already active.
- Event args should be control-specific and carry existing Core facts rather than creating a broad task-management DTO. A likely shape is: task key, lifecycle/child session reference, parent session id, source message id, tool call id, status, title, input, output, error.
- Preserve existing `ChildSessions`/`ChildTaskLifecycles` snapshot events for compatibility unless later implementation proves they can be narrowed; the new edge seam should prevent the sample host from recombining those snapshots.

### Fixed Recent Host Direction

- Source pane owns mode/count and stable logical slot records.
- On each task-start event for the source pane:
  1. assign slot `1` to the new child session/task;
  2. shift prior slot `1` to slot `2`, prior slot `2` to slot `3`, etc.;
  3. clear/displace anything beyond the fixed count;
  4. start or reconfigure monitor controls using the assigned child `ExistingSessionId`.
- Physical pane movement should not change logical slot identity.
- Duplicate task-start events for the same task key update metadata only and must not shift slots again.

### All Active Host Direction

- Source pane owns transient task records keyed by source pane plus task key.
- On task-start event:
  1. enqueue the event on the source-pane orchestration queue;
  2. create or update one monitor pane for that task key;
  3. configure it as `InteractionMode=Monitor` and attach to the child session;
  4. insert it immediately after the parent/source pane. Visual order is latest task first/closest to the parent, pushing older active task panes rightward/downward to mirror Fixed Recent slot ordering.
- On task-finished event:
  1. mark the task terminal;
  2. cancel any active/start renewal state;
  3. enqueue a close intent after **five seconds**;
  4. when the delayed intent reaches the queue, close the matching pane only if the source/mode/task generation still matches and no newer start/update superseded it.
- Pane startup/close/reassignment should be serialized per source pane, not protected by many independent timers/dictionaries.

### Restore Direction

- The host persists subagent pane policy and shell state; the control/runtime persists session state only.
- Fixed Recent restore:
  - restore source pane mode/count;
  - restore stable logical slot assignments from persisted exact child session references and activation/order metadata;
  - start monitor controls with `ExistingSessionId` for those child sessions;
  - fail closed for invalid, unavailable, wrong-workspace, or ambiguous child session bindings without guessing replacements.
- All Active restore:
  - do not persist/reopen transient active-only panes as durable panes after host restart;
  - close/drop prior All Active monitor panes during restore;
  - after the parent control reattaches and publishes a current deterministic active-task snapshot, recreate panes only for tasks still reported active.
- Source-pane generation guard:
  - every delayed close, queued pane operation, or task event captures the source pane identity plus current parent session/mode/workspace generation;
  - when it executes, it must no-op if the source pane was closed, reset, retargeted, switched modes, or bound to a different parent session;
  - this is the concrete race-safety mechanism behind the user-described synchronization requirement, not a new visible feature.

### Likely Current-Code Reduction Targets In A Later Implementation

These are not implementation instructions for this turn, only likely areas the later redesign can replace after the new seam exists:

- sample-local `InferAllActiveChildTaskLifecyclesFromChildSessions` and duplicated task metadata parsing;
- All Active snapshot/missing-snapshot grace paths that compensate for absent edge events;
- child monitor busy-state as a source of truth for parent task liveness, retaining it only as an operation-safety guard while a close/start is settling;
- All Active keying that omits `SourceMessageId`;
- Fixed Recent activation from raw child-session rediscovery instead of task-start activations;
- scattered close-intent dictionaries in favor of a source-pane orchestration queue and task records.

## Human Decisions

None required for this planning pass. Conservative defaults selected:

- task-start event is session-bound; no placeholder pane before child session id exists;
- completion output means parent task tool-row output/error, not full child-session transcript;
- task events are narrow `OpenCodeControl` host signals, not a task-management API;
- All Active panes are transient and reconstruct from current deterministic task snapshot on enable/restore;
- five-second close delay follows the user prompt, superseding the current sample's ten-second grace for the redesign.
- All Active insertion order is latest-first, immediately after the parent/source pane, pushing older active panes rightward/downward like Fixed Recent.

## Gaps, Concerns, And Blockers

- Manual GUI proof is not authorized in this planning turn.
- Live current-RID sidecar proof is not authorized in this planning turn.
- No implementation will be performed without a separate explicit implementation prompt.
- Later implementation must still prove the selected custom sidecar artifact emits enough live task metadata/output for the claimed behavior; source/tests alone are not sidecar proof.

## Acceptance Criteria For A Later Implementation

- Parent control raises one deterministic task-started signal per supported session-bound foreground task.
- Parent control raises one deterministic terminal task-finished signal per supported foreground task key.
- Control exposes a current deterministic task snapshot/read model so mode enablement and repair do not depend only on future edges.
- Event payload includes stable task key, parent id, source message id, tool call id, child session reference, status, and parent-row title/input/output/error facts.
- Fixed Recent shifts logical slot assignments only from first task-start events and preserves slot identity through pane moves.
- Fixed Recent duplicate starts/metadata updates do not re-promote, duplicate, or restart unless the assigned task/session actually changes.
- All Active creates one pane per first task-start event and closes the matching pane five seconds after terminal event if the source/mode/task generation still matches.
- All Active handles bursts by serializing source-pane pane operations; adding or closing two panes close together does not drop either operation.
- Ambiguous/missing/mismatched/background task mappings fail closed without guessing.
- Source pane close/reset/workspace change/mode switch invalidates stale delayed closes and task events.
- Restore preserves Fixed Recent logical slots and exact child session bindings when valid; restore drops transient All Active panes unless a fresh/current parent snapshot reports active tasks after reattach.
- All Active latest-started tasks render closest to the parent/source pane and older active panes shift rightward/downward.
- No new visible UI chrome is required.

## Validation Strategy For A Later Implementation

This planning turn will not run product build/test validation beyond docs-only checks for the plan artifact. Later implementation should validate with:

- Core/control API tests for task event payload immutability, UI-thread event delivery, dedupe, edge ordering, and snapshot seeding.
- Runtime tests for session-bound task projection from direct metadata, delayed `/children` convergence, terminal output/error, duplicate/malformed/background/mismatched/ambiguous fail-closed cases, and no guessing.
- SampleHost headless tests for Fixed Recent slot shifting, duplicate task no-repromotion, pane movement preserving logical slots, All Active burst adds, terminal close after five seconds, stale delayed close cancellation, source pane reset/close/mode switch invalidation, and restore behavior.
- Focused fast suite after implementation.
- Live current-RID custom sidecar proof before claiming live sidecar behavior.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| GUI/manual validation | not run | User did not authorize GUI/app launch/manual UI smoke. |
| Live current-RID sidecar proof / `Risk=RuntimeSidecar` | not applicable | This follow-up is limited to SampleHost All Active state, docs, and tests; it does not change runtime sidecar behavior, and live sidecar setup remains out of scope. |
| Implementation | committed | Follow-up implementation/review/validation lanes completed and task-branch commits exist for the task-event boundary and All Active durability follow-up. |
| Manual All Active live symptom | deferred | After the follow-up fix, the user still reported the same manual symptom before the task branch was pushed to `dev`; read-only investigation found the fixes were only on local `ai/subagent-cap-plan` and not on protected root/origin `dev`, so the first diagnostic is to rerun from the pushed/root-synced `dev` build. If the symptom persists on the pushed build, capture source pane id/session id, Subagent Panels mode, `ChildSessions.Count`, `SessionBoundTasks.Count`, each task key/status/child id, each All Active pane insert/slot id, and `ActiveTab.Panes` versus rendered visible/hidden panes for one manual run. |
| Public API decision | defaulted | Use narrow public `OpenCodeControl` events/read model unless user overrides. |
| Focused sample subagent suite | passed | 2026-06-09 follow-up triaged the 11 failures as stale raw-child-session replay expectations, latest-first All Active ordering expectations, lifecycle-helper ambiguity masking, and one real source-generation reapply gap. After correction, `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-build --filter "FullyQualifiedName~SubagentPanels\|FullyQualifiedName~Subagent" -m:1` passed with 52/52. |
| Review-gap focused validation | passed | 2026-06-09 review-gap lane reran `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SessionBoundTask" -m:1` (4/4), `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~SubagentPanels\|FullyQualifiedName~Subagent" -m:1` (53/53), and prior-lane runtime focus `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch\|FullyQualifiedName~GlobalEventFanoutDoesNotUseLowercaseSessionIdForDirectoryMismatchFallback\|FullyQualifiedName~GlobalHubDiagnosticsKeepReceiveMetadataWithoutCrossSessionAttribution" -m:1` (3/3) after repairing the three independent-review findings. |
| Remaining Fixed Recent restore hydration blocker | passed | 2026-06-09 remaining-blocker lane reran `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~RestoredFixedRecentSubagentChildSessionsChangedForSameChildDoesNotDuplicateOrPromoteActivation" -m:1` (1/1) and `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~SubagentPanels\|FullyQualifiedName~Subagent" -m:1` (54/54) after wiring production child-session hydration through stable-key-aware upsert. |
| Final diff whitespace check | passed | 2026-06-09 handoff evidence: `git diff --check` passed. |
| Final conflict-marker scan | passed | 2026-06-09 handoff evidence: strict scan `git grep -n -E '^(<<<<<<< .+|=======$|>>>>>>> .+)$' -- ':!upstream/opencode'` passed. |
| Fast non-slow suite | passed | 2026-06-09 broad validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` initially had intermittent failures; exact reruns of `SessionMenuConstrainsToolbarDetailContentToFlyoutWidth` and two Runtime tests passed, and the final full fast rerun passed all fast projects. |
| Control rich surface risk suite | passed | 2026-06-09 risk validation: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1` passed; Controls 15/15. |
| All Active durability focused validation | passed | 2026-06-09 follow-up fix first hit compile/test failures while stale tests still referenced missing-snapshot closes, then passed `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~AllActiveSubagentPanels|FullyQualifiedName~SubagentPanels|FullyQualifiedName~Subagent" -m:1` (55/55). |

## Flat Done Ledger

- 2026-06-09: Created fresh boundary-redesign plan artifact.
- 2026-06-09: Ran five read-only investigate/xhigh boundary lanes: control/render, runtime/lifecycle, sample orchestration, concurrency/state, and contract/product.
- 2026-06-09: Synthesized missing boundaries and conservative redesign direction without product/sample/test implementation.
- 2026-06-09: Locked in restore ownership and source-pane generation/stale-event guard clarification from follow-up discussion.
- 2026-06-09: Locked in All Active latest-first pane ordering after user confirmation.
- 2026-06-09: Added Core `OpenCodeSessionBoundTask`/key contracts plus `OpenCodeControl.SessionBoundTasks`, `TaskStarted`, and `TaskFinished` first implementation slice.
- 2026-06-09: Updated Runtime/Control focused tests for terminal task output/error and session-bound task event/snapshot behavior; focused control/runtime task tests passed.
- 2026-06-09: Updated Zellij SampleHost production pane path to consume task events/snapshot, latest-first All Active insertion, five-second All Active close grace, transient All Active export/restore, and initial source-generation stale-close guard.
- 2026-06-09: Validation found serialized build passed after an initial parallel file-lock failure; first focused sample subagent suite run found 11 failures requiring stale-test and edge-behavior triage.
- 2026-06-09: Corrected SampleHost focused tests for session-bound task facts, All Active latest-first ordering, invalid raw child fact fail-closed behavior, and fixed source-generation reapply handling; focused SampleHost subagent suite passed 52/52 with both build and exact no-build reruns.
- 2026-06-09: Applied independent-review gap repairs: `TaskStarted` dedupe now survives transient missing/ambiguous snapshots for a stable task key, Fixed Recent restore normalizes activations to stable task keys when parent/source/tool metadata exists and dedupes same-child legacy fallbacks, and same-timestamp session-bound task ordering now preserves transcript/tool-part order instead of lexicographic stable-key fallback.
- 2026-06-09: Added review-gap regressions for transient disappearance/reappearance without duplicate `TaskStarted`, non-lexical same-timestamp transcript ordering, restored Fixed Recent duplicate task start without duplicate/promotion, and All Active transient export/restore dropping slots; focused control and SampleHost validation passed in this lane.
- 2026-06-09: Repaired the remaining Fixed Recent restore/hydration blocker by routing production `ChildSessionsChanged` fallback hydration through stable-key-aware upsert, preserving restored activation ordinal/key and preventing same-child legacy duplicate/promotion; added the production-event regression and reran focused SampleHost subagent validation.
- 2026-06-09: Final validation evidence recorded for `git diff --check`, strict conflict-marker scan, fast non-slow suite, `Risk=ControlRichSurface`, prior focused Controls SessionBoundTask 4/4, Runtime focused 3/3, and SampleHost SubagentPanels/Subagent 54/54; GUI/manual smoke remains not run and live current-RID sidecar proof / `Risk=RuntimeSidecar` is not applicable for this SampleHost state/docs/test follow-up.
- 2026-06-09: Implemented the follow-up diagnosis-backed All Active durability fix: All Active now keeps started session-bound tasks desired across missing/partial snapshots, treats snapshot omissions as non-terminal, retries close only for explicit terminal task facts after busy protection, updates stale missing-snapshot close tests to terminal-only close semantics, and adds a delayed-monitor-start regression proving three started panes survive partial/empty snapshots. Focused All Active/Subagent validation passed; this handoff lane is authorized to create the local task-branch commit and leave push/merge/cleanup out of scope.
- 2026-06-09: Merged latest `origin/dev` into `ai/subagent-cap-plan` at `fb39745`; aligned `upstream/opencode` to merged gitlink `b790269ffb4f201a38514865ce12a53e16271d56`; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed after the merge.
- 2026-06-09: Investigated unchanged manual All Active symptom with three read-only lanes. Highest-confidence finding: the fixes were present only on local `ai/subagent-cap-plan` and not on protected root/origin `dev`, so the app may have been launched from stale protected-root or packaged bits. If the pushed/root-synced build still reproduces, use the manual instrumentation checklist in the blocker ledger to locate whether the issue is missing `SessionBoundTasks`, wrong source pane, pane creation, or layout visibility.
