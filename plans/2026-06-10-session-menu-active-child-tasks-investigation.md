# Session Menu Active Child Tasks Investigation

## Status

- Phase: max-confidence planning complete; no product/sample/test implementation authorized in this turn
- Last updated: 2026-06-10
- Current confidence: high for the source-level diagnosis and implementation seam; manual GUI confirmation not run or authorized
- Next action: wait for separate user authorization before implementation; produce a UI Affordance Precedent Brief first if implementation changes visible label, automation text, chrome, or affordance wording
- Implementation: explicitly out of scope until the user authorizes it

## Goal

Investigate why the session menu at the top of a pane continues to show child tasks after their output has already been rendered, and determine how a later implementation should clear completed/outputted child tasks from that menu so the menu shows only active child tasks.

## User Request Interpretation

- "Session menu at the top of the pane" likely refers to the current pane/header session or todo/task menu in the Zellij SampleHost chrome.
- "Like child tasks" is interpreted as OpenCode child task/tool-call entries shown for the parent pane/session.
- Desired behavior: once a child task has produced/rendered its output and is no longer active, it should be removed from the top-pane menu/list; active/running child tasks should remain visible.
- This turn must produce investigation and planning only, not implementation.

## Scope

- Inspect source, tests, docs, and existing plans relevant to the pane-top menu and child task projection.
- Identify the current data source for menu entries, active/completed task status semantics, and where clearing/filtering should happen in a later change.
- Record nuances, risks, and validation recommendations.
- Keep this plan current with findings and ledgers.

## Out Of Scope

- Product/sample/test code changes.
- New visible UI chrome, iconography, layout, or affordance changes.
- Runtime sidecar changes or live sidecar proof.
- GUI/manual app launch.
- Pushing, merging, or task-worktree cleanup.

## Authority Inputs

- User prompt on 2026-06-10.
- `AGENTS.md` workflow/product boundaries.
- Existing source under `src/OpenCodeAvalonia.Controls`, `src/OpenCodeAvalonia.Runtime`, and `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Existing tests under `tests/` that cover SampleHost pane/header/menu child-task behavior.
- Prior related plans, especially subagent panels/task lifecycle and top todo/session menu plans.

## Investigation Questions

1. Which control/view-model owns the pane-top session menu that lists child tasks?
2. Does the menu consume raw child session snapshots, child task lifecycle snapshots, transcript task rows, top todo items, or sample-local pane/session state?
3. What status transition currently marks a child task as active versus completed/outputted?
4. Does "already outputted" correspond to runtime lifecycle terminal status, transcript tool row `Completed`/`Error`, rendered/collapsed task detail, or a sample-local output flag?
5. Is the menu intended to show only active child tasks, or does it currently combine active and recent/history by design?
6. Can a future implementation filter completed tasks locally at the menu projection, or does the upstream task projection need a new active-only edge/snapshot seam?
7. How should errored/canceled/ambiguous/missing-child-session tasks behave?
8. What tests would prove the future behavior without launching the GUI?

## Initial Hypothesis

The menu likely uses a snapshot/read model that includes all known child task lifecycles or child sessions for the parent session. If completed/outputted tasks remain in that snapshot for historical or pane-recovery reasons, the menu should not destructively clear the underlying source; instead, a future implementation should filter the menu projection to deterministic active statuses and let transcript/history state remain intact.

## Investigation Log

- 2026-06-10: Created investigation-only task worktree `ai/session-menu-active-tasks` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-session-menu-active-tasks`.
- 2026-06-10: Created this plan before source inspection.
- 2026-06-10: Traced the menu to `OpenCodeControl.axaml` and `OpenCodeControlViewModel.SyncCapabilities`; the three-dot session flyout has both `Active tools` and `Child sessions` sections.
- 2026-06-10: Verified `Active tools` already filters to `Pending`/`Running` tool activities, while `Child sessions` shows all known child-session references from capabilities.
- 2026-06-10: Verified runtime child-session capabilities are intentionally cumulative/merged and not removed when the parent task completes.
- 2026-06-10: Verified the newer `SessionBoundTasks` read model has active/finished semantics and parent task output/error facts, but the session menu does not currently consume it.
- 2026-06-10: Ran max-confidence review with four read-only `investigate` lanes and synthesized the findings into this plan.

## Max-Confidence Review Round

### Review Lanes

- Product/user outcome and scope boundary: task `session-id-0386`.
- Architecture, contracts, and integration fit: task `session-id-0385`.
- Edge cases, state, lifecycle, and timing: task `session-id-0384`.
- Validation strategy plus UX/accessibility/UI precedent: task `session-id-0383`.

### Synthesized Decisions And Defaults

- Treat the likely implementation as a reusable `OpenCodeControl` change under `src/`, not a Zellij SampleHost workaround.
- Target the `Child sessions` section by default. `Active tools` already filters to `Pending`/`Running`; if the user's observed stale entry is actually an `Active tools` chip, the root cause is likely stale upstream/runtime status convergence instead.
- Preserve cumulative `Capabilities.ChildSessions`, `OpenCodeControl.ChildSessions`, and `ChildSessionsChanged` behavior for public compatibility, navigation, and history.
- Add a menu-specific active child task/session projection rather than reusing raw `VisibleChildSessions` as the active menu source.
- Source active menu entries from normalized `OpenCodeSessionBoundTask` facts filtered to `IsActive` (`Pending`/`Running`). Treat `Completed` and `Error` as terminal/removed.
- Use status as the authority. Do not remove an entry merely because output text exists while status is still `Running`.
- Fail closed for missing child session ids, missing lifecycle facts, lifecycle/tool-row status mismatches, ambiguous joins, and raw child-session references without a deterministic active session-bound task.
- Keep navigation requests targeting the child `OpenCodeSessionReference`; preserve the current source string unless a public contract review explicitly approves changing it.
- Preserve the existing child-session feature/capability gate unless implementation evidence shows a narrower internal gate is required.
- Prefer a separately named view-model/menu projection for active child tasks to avoid silently changing the meaning of `VisibleChildSessions`.
- Update active menu projection on every session-bound-task-relevant change path (`Transcript`, `ToolActivity`, `Capabilities`/`Children`) and avoid one-sync stale reads from the previous `control.SessionBoundTasks` value.
- Preserve session-bound-task ordering for menu display/overflow unless product direction explicitly prefers title sorting.

### Human Decisions

- None required before implementation under the conservative defaults above.
- Only ask product/user if they want a different semantic than status-authoritative active tasks, such as removing a task as soon as any output appears while status remains `Running`, or preserving historical child-session navigation in the same menu section.

### Material Gaps, Blockers, And Ambiguity

- Missing GUI/screenshot confirmation leaves a small residual ambiguity between the `Child sessions` section and stale `Active tools` chips. Source evidence strongly favors `Child sessions` for persistent completed child buttons.
- A UI Affordance Precedent Brief is required before any later implementation changes visible label text, automation text, chrome, iconography, or menu affordance wording. A strictly internal filtering projection can be planned without the brief, but may leave a terminology mismatch if the label remains `Child sessions`.
- Existing docs describe child-session navigation through the session menu. If implementation changes that menu section to active-only task semantics, update `docs/reference/control-contract.md` and `docs/architecture/current-state.md` in the implementation slice.
- Existing tests assert raw child-session menu overflow. The implementation must update those assertions or add parallel active-menu assertions without breaking cumulative public child-session behavior.

## Findings

### Menu Ownership

- The visible three-dot session menu at the top of `OpenCodeControl` is declared in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- The relevant sections are:
  - `Active tools`, bound to `ActiveToolActivityChips`.
  - `Child sessions`, bound to `VisibleChildSessions`.
- The Zellij SampleHost uses the reusable control's normal session menu in each pane; this is not a separate SampleHost-only menu surface.

### Current Child-Session Menu Data Source

- `OpenCodeControlViewModel.SyncCapabilities` builds `childSessions` directly from `session.Capabilities.ChildSessions`, sorts by `DisplayTitle`, stores all of them in `ChildSessions`, and stores the first six in `VisibleChildSessions`.
- `ShowChildSessions` is true when child-session support is enabled and `ChildSessions.Count > 0`.
- The menu therefore displays known child sessions as navigation affordances, not active child tasks.
- Existing tests assert this behavior: `SessionMenuBoundsChildSessionNavigationAndShowsOverflowSummary` expects eight child sessions in the view model, six visible, and an overflow summary.

### Why Completed/Outputted Child Tasks Remain

- Runtime child-session references are merged by session id and retained as discovered child-session/navigation facts.
- Runtime `UpdateCapabilitiesFromMessages` and `ListChildSessionsAsync` merge route-provided child sessions with child-session references discovered from transcript messages and task metadata.
- `MergeChildSessionReferences` richens known references; it does not remove a reference when the corresponding `task` tool becomes `Completed` or `Error`.
- That cumulative behavior is useful for child-session navigation/history and SampleHost fixed-recent recovery, but it is the wrong source if the menu should mean "currently active child tasks." Do not destructively clear `Capabilities.ChildSessions` or `OpenCodeControl.ChildSessions` just to fix menu display.

### Active Tools Versus Child Sessions

- `ActiveToolActivityChips` already filters `session.ToolActivities` to `OpenCodeToolStatus.Pending` or `Running`.
- `ToolActivities` are extracted from transcript tool parts, including all statuses, and the control-level chip filter is what keeps completed tools out of the `Active tools` section.
- If the symptom is specifically completed `task` chips under `Active tools`, the likely problem is stale upstream/transcript status still being `Running`, not the menu projection.
- If the symptom is buttons under `Child sessions`, the current code has no active-only filter and will keep completed/outputted child sessions visible by design.

### Better Future Source For "Active Child Tasks"

- The repo already has `OpenCodeSessionBoundTask`, `OpenCodeControl.SessionBoundTasks`, and `TaskStarted`/`TaskFinished` events.
- `OpenCodeSessionBoundTask.IsActive` is true for `Pending`/`Running`; `IsFinished` is true for `Completed`/`Error`.
- Session-bound tasks join the child session to the parent `task` tool row and include title/input/output/error facts, so they align with the user's "already outputted" wording better than raw child-session references.
- The future menu projection should use active session-bound tasks, not the raw cumulative child-session list, if the intended section is active child tasks.

## Nuances And Risks

- **Terminology/UI label risk:** the current menu label says `Child sessions`. If the behavior changes to active-only task entries, the label likely needs to change to something like `Active child tasks` or `Active child sessions` to avoid implying historical navigation. That is visible UI wording and should be handled deliberately in the implementation slice.
- **Do not clear source state:** clearing or pruning `Capabilities.ChildSessions`, `OpenCodeControl.ChildSessions`, or `ChildSessionsChanged` output would break existing navigation/history semantics and could affect SampleHost fixed-recent/recovery paths. Filter a menu-specific read model instead.
- **Completed but stale lifecycle mismatch:** `ProjectSessionBoundTasks` currently requires the lifecycle status and parent task tool-row status to match. If the parent task row has completed/output while lifecycle still says running, the session-bound task is omitted rather than shown active. For an active-only menu, that omission is probably acceptable and safer than showing stale active state, but it means the menu may briefly disappear during status convergence.
- **Raw child sessions can arrive before session-bound task facts:** child-session references may be known before a deterministic parent task row/lifecycle join exists. An active-only task menu should fail closed until a deterministic active session-bound task exists, matching the existing TaskStarted boundary.
- **Pending tasks without child session id:** a parent `task` row may be pending/running before a child session id is available. It should not produce a child-task navigation button until it can navigate/attach to an actual child session.
- **Finished/error semantics:** `OpenCodeToolStatus.Error` should clear from an active-only menu just like `Completed`. It may still be useful in transcript output/error details, but not in an active-child menu.
- **Existing public API expectations:** `OpenCodeControl.ChildSessions` and `ChildSessionsChanged` should remain cumulative compatibility surfaces unless a separate public contract change is explicitly approved.
- **Ambiguity in user wording:** if the user meant the `Active tools` section rather than `Child sessions`, the implementation target changes from menu child-session projection to upstream status convergence. Manual screenshot/telemetry would help confirm, but the source-level likely culprit for persistent child buttons is the child-session menu.

## Future Implementation Sketch

Any implementation should wait for user authorization.

Recommended smallest coherent implementation:

1. Add a menu-specific active child task/session projection in `OpenCodeControlViewModel` rather than reusing `VisibleChildSessions` directly.
2. Feed that projection from the normalized session-bound task snapshot, filtered to `task.IsActive` (`Pending`/`Running`) and capped to the existing `MaxVisibleChildSessionsInMenu` count.
3. Keep the existing cumulative `ChildSessions`/`ChildSessionsChanged` API behavior intact.
4. Update the projection on the same control paths that can change `SessionBoundTasks` (`Transcript`, `ToolActivity`, `Capabilities`/`Children`) and avoid reading a stale previous `control.SessionBoundTasks` snapshot during view-model sync.
5. Add separately named view-model properties such as `VisibleActiveChildTaskSessions`, `ShowActiveChildTasks`, and `ActiveChildTaskOverflowText` unless a tighter local naming pattern emerges during implementation.
6. Before changing visible labels, automation text, or overflow wording, produce a UI Affordance Precedent Brief; likely wording is `Active child tasks` rather than `Child sessions` if the section becomes active-only.
7. If the menu button still raises `SessionNavigationRequested`, pass the session-bound task's `ChildSession` as the navigation target and preserve source `child-session` unless public contract review accepts a more specific source value.
8. Avoid any SampleHost-only workaround; every pane uses the reusable `OpenCodeControl` menu.

## Validation Plan For Future Implementation

- Add focused control tests proving:
   - active session-bound child task appears in the session menu;
   - completed session-bound child task with output is not visible in the menu;
   - error session-bound child task is not visible in the menu;
   - running task with output remains visible until status is terminal;
   - active clears on `Transcript`/`ToolActivity` changes even when `Capabilities` does not change;
   - lifecycle/tool-row status mismatch fails closed and does not show as active;
   - empty or missing lifecycle snapshot clears the active menu;
   - raw child-session references without active session-bound task facts do not appear if active-only behavior is confirmed;
   - cumulative `control.ChildSessions` still publishes all child-session references for compatibility;
   - feature toggle/capability gating remains respected;
   - overflow still caps the active list to six, reports the active overflow count, and reveals the next active item after a visible item completes;
   - clicking an active child task entry still raises `SessionNavigationRequested` for that child session.
- Run the exact new/changed `OpenCodeAvalonia.Controls.Tests` tests.
- Run focused menu/header tests around session menu layout if label/automation/named controls change.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` for the implementation slice unless scope stays docs-only.
- Manual GUI validation remains operator-owned unless explicitly authorized.

## Flat Done Ledger

- [x] Loaded required repo workflow instructions and Avalonia guidance.
- [x] Created exclusive task worktree from `origin/dev` for the investigation plan write.
- [x] Started a dated Markdown investigation plan under `plans/`.
- [x] Located the pane-top menu/task-list owner and data source.
- [x] Identified active versus completed/outputted status semantics.
- [x] Identified recommended future implementation seam and risks.
- [x] Recorded validation recommendations.
- [x] Committed the investigation plan as durable handoff if safe.
- [x] Ran four read-only max-confidence review lanes.
- [x] Synthesized max-confidence findings into this plan.
- [x] Committed the max-confidence plan update as durable handoff if safe.

## Manual Blocker And Bypass Ledger

- No manual GUI launch authorized; source/test inspection only in this turn.
- No runtime sidecar or provider credentials required for this investigation.
- Product/sample/test implementation is blocked by explicit user instruction to investigate only.
- Visible label, automation text, chrome, or affordance wording changes are blocked on a UI Affordance Precedent Brief before implementation.
