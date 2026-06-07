# Subagent Panels Session Menu, Ordering, And All-Active Plan

## Status

- Phase: fixed-recent replay/start follow-up validated and locally committed as `d9439f8`.
- Last updated: 2026-06-06.
- Worktree/branch: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-subagent-panels-live-menu` on `ai/subagent-panels-live-menu`.
- Current confidence: high for the corrected UX direction, fixed-recent ordering model including replay of already-known child-session snapshots on apply, stale all-active fail-closed repair, deterministic child-session plus active-task all-active fallback, and the narrow ambiguity guard design; live current-RID sidecar proof remains outside this lane.
- Next action: coordinator review/closeout decision after local handoff; no push/merge/cleanup is authorized in this lane.

## Goal

Replace the rejected Subagent Panels follow-up with a professional, menu-centered design that:

- keeps pane chrome dense by removing the wide pane-header `Subagents...` button;
- puts Subagent Panels configuration in the normal `OpenCodeControl` Session menu;
- cleans up the Session menu so it does not look like raw debug output or grow without bound;
- keeps fixed-recent panels ordered newest-left and stable when the same subagent finishes or richens metadata;
- implements all-active panels from parent `task` tool running/finished state with a 10-second post-finish grace period where feasible.

## Scope

- Zellij SampleHost menu composition and pane/subagent policy under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Reusable `OpenCodeControl` Session menu polish only when generic: bounded/clean child-session display, host menu/detail slot behavior, and generic child-task lifecycle output if needed.
- Runtime/control normalization of deterministic task-tool metadata and task status only as generic child-session facts, not Zellij-specific APIs.
- Focused tests under runtime, controls, and Zellij sample-host test projects.
- Durable docs/plan updates for changed current truth and public contracts.

## Out Of Scope

- No broad ADE shell, sample orchestration layer, embedded editor/browser/viewer/terminal panes, provider/account UI, archive/reopen, or destructive delete/kill/retention behavior.
- No global fan-out from ambiguous catalog invalidation or `UpdatedAt` ordering.
- No all-active behavior for background subagents whose parent `task` tool can complete while child work continues, unless a separate reliable lifecycle fact is proven.
- No claim of live current-RID sidecar behavior without current-RID custom sidecar proof.
- No agent-run GUI/app launch unless explicitly authorized for that exact smoke.

## Authority Inputs

- `AGENTS.md`: product boundary, worktree flow, validation, no agent GUI launch by default, and live sidecar proof requirements.
- `docs/architecture/current-state.md`: current product truth; must be corrected after implementation because the local branch currently records the rejected header-button direction.
- `docs/reference/control-contract.md`: reusable control slots and public child/session seams.
- `plans/2026-06-05-panel-fork-subagent-panels-plan.md`: predecessor fixed-recent/monitor-slot implementation record.
- User decisions in this conversation:
  - the wide pane-header `Subagents...` button is rejected;
  - Subagent Panels belongs in the normal Session menu;
  - fixed-recent order must be newest-left, second-newest second, third-newest third;
  - same-session finish/richer metadata must not trigger another slot reload/reorder;
  - parent `task` tool running/finished status is acceptable as the active signal for foreground all-active subagents.

## Max-Confidence Review Lanes

| Lane | Task id | Lens | Material finding |
| --- | --- | --- | --- |
| UX/accessibility precedent | `session-id-0453` | Session-menu redesign and visible affordance precedent | Remove header button; put Subagent Panels inline in Session menu; bound/clean child-session display; no human decision needed. |
| Runtime all-active facts | `session-id-0452` | Parent task status, child mapping, 10-second grace | All-active is feasible for foreground task-tool subagents if a narrow runtime/control lifecycle seam maps child ref to parent task status; fail closed for background/ambiguous cases. |
| Fixed-recent ordering/flicker | `session-id-0451` | Ordering registry, slot identity, same-session finish/rich metadata | Current slot-only activation memory can reclassify older displaced children as newest; keep source-owned activation history outside visible slots. |
| Menu integration/product boundary | `session-id-0450` | Architecture fit for normal Session menu | Use existing generic `ToolbarDetailContent` Session-menu host slot; do not add Zellij-specific reusable-control API; no architecture blocker. |
| Validation and proof | `session-id-0449` | Acceptance criteria, sidecar/manual proof | Need focused menu/order/no-flicker/all-active tests, fast suite, and live current-RID sidecar proof before live artifact claims. |

## Corrected Plan

### Phase 1 - Remove Rejected Pane Chrome

- Remove the sample-host `Subagents...` / `Subagents: N` button from `OpenCodeControl.ToolbarContent`.
- Keep the always-visible pane header action slot compact: close button and existing essential pane actions only.
- Preserve pane title/session chrome density; no extra rows, no new glyph/icon, no broad button in parent pane chrome.

### Phase 2 - Professional Session Menu Redesign

- Use the normal Session menu as the single entry point for session/pane settings.
- Keep Subagent Panels sample-local by rendering the Zellij UI through the existing generic host detail/menu slot (`ToolbarDetailContent`) or an equally generic host menu slot if implementation proves the current detail slot too constrained.
- The menu content should be compact and text-first:
  - `Workspace` section: current workspace, `Change workspace...`, reset-to-tab-default if applicable, concise disabled reason.
  - `Subagent Panels` section: current mode summary, `Off`, `Fixed recent`, numeric count `1..12`, `All active`, concise status/help.
  - `Child sessions` section: bounded/collapsed professional list or summary, not an unbounded raw button list. Prefer showing a small recent count/list with overflow text, and avoid raw session ids unless no title exists.
- Avoid right-click-only interactions. Every action must be left-click and keyboard reachable.
- Avoid modal dialogs unless implementation proves inline menu controls are impractical. The default is inline Session menu controls with Apply for count/mode changes.

### Phase 3 - Fixed-Recent Ordering And No-Flicker State Machine

- Maintain a source-pane-owned activation registry keyed by child session id, separate from currently visible slot panes.
- Assign activation ordinal exactly once when a deterministic child/task reference is first observed for that source pane.
- Sort fixed-recent slots by descending activation ordinal, so slot 1/leftmost is newest.
- Do not assign a new ordinal when the same session later appears from `/children`, a completed transcript row, richer task metadata, or restored state.
- If an older child was displaced from visible slots, seeing it again must not re-promote it as newest.
- Same-session metadata/status updates may update title/agent/model/status in place, but must not clear the slot, restart the pane, show a placeholder/loading spinner, or move the pane.
- When a genuinely new child appears and the fixed count is full, shifting panes is expected once: newest left, previous entries shift right, oldest visible falls out.

### Phase 4 - All-Active Foreground Task Panels

- Add or reuse a narrow generic runtime/control read model for child task lifecycle facts. The sample must not scrape visual controls or Zellij-specific internals.
- The lifecycle fact should identify:
  - child `OpenCodeSessionReference` / child session id;
  - parent source session id;
  - source message id and tool call id where available;
  - task status (`Pending`/`Running` active; `Completed`/`Error` finished);
  - enough ordering identity to avoid duplicate panels.
- All-active semantics for foreground task-tool subagents:
  - open/show panel when mapped parent `task` tool is pending/running;
  - when task completes/errors, start a 10-second grace timer;
  - cancel the timer if the same child/tool becomes active again during grace;
  - when grace expires, remove only the shell panel/reservation; do not delete, kill, archive, or clean runtime sessions.
- Fail closed when mapping is missing, parent id mismatches, task tool id is absent, tool is not `task`, metadata is malformed, or background-task semantics do not match parent task lifecycle.

### Phase 5 - Docs, Tests, And Handoff

- Update docs/current-state and control contract if public generic child-task lifecycle output changes.
- Update this plan ledger during implementation, but do not preserve the rejected header-button design as current truth.
- Commit locally on the task branch after validation in the later implementation turn.

## Defaults And Decisions Made

- Use parent `task` tool status as the active signal for foreground all-active panels.
- Keep all-active fail-closed for background/ambiguous child work.
- Keep Subagent Panels policy sample-local; reusable control changes must be generic menu/lifecycle seams only.
- Use text-first menu controls; no robot/bot/emoji/panel glyphs and no broad header chrome.
- Use count bounds `1..12` unless implementation exposes a concrete density/performance reason to lower the maximum.
- Use source-owned first-observed activation ordinal as the only fixed-recent ordering source.

## Human Decisions

None.

No product choice remains blocked on you for the conservative implementation path. Optional later authorizations are validation-only: manual GUI smoke/visual acceptance and live current-RID sidecar proof if you want those claims proven before merge.

## Gaps, Concerns, And Blockers

- Existing local commit `3a0e467d432a961cbc479f67272b91ce3e96173e` does not match this corrected plan; it should be revised, not pushed as-is.
- Live sidecar proof remains blocked unless a current-RID custom sidecar artifact is available and the operator authorizes the proof route.
- If implementation of all-active requires a broad public contract rather than a narrow generic lifecycle fact, stop and reassess before widening API.
- Manual visual validation remains operator-owned and is not run by default.

## Acceptance Criteria

- No visible pane-header `Subagents...` / `Subagents: N` button remains.
- The normal Session menu contains a compact, professional Subagent Panels section with left-click and keyboard operation.
- The Session menu no longer grows unbounded with raw child-session/debug rows; child sessions are summarized, bounded, or otherwise professionally presented.
- Fixed-recent supports a numeric count beyond hard-coded 2/3, with `4` covered by tests.
- Fixed-recent newest child is always leftmost; second newest is second; third newest is third.
- Same-session finish/completed metadata does not reorder slots, restart child panes, clear to placeholders, or cause additional loading flicker.
- Previously displaced older children do not reappear as newest when later seen in `/children` or completed transcript refreshes.
- All-active foreground task panels open while mapped parent `task` tools are pending/running, remain for 10 seconds after completed/error, cancel grace on renewed activity, and remove only shell panels after grace.
- Ambiguous/malformed task metadata and background/unsupported lifecycle cases fail closed.
- Changes stay inside sample UI/policy plus generic reusable runtime/control seams where needed; no sample orchestration layer is introduced.

## Validation Strategy

- Focused Zellij headless tests:
  - Session menu contains Subagent Panels controls and no header `Subagents` chrome.
  - Keyboard/left-click path works; no right-click requirement.
  - Count `4` and boundary counts behave correctly.
  - Child-session list is bounded/professional.
  - Newest-left ordering for live arrivals.
  - Same-session completion/rich metadata causes no pane restart/reorder/placeholder frame.
  - Displaced older child refresh does not regain newest ordinal.
  - Persist/restore keeps activation registry and slot assignments stable.
  - All-active open, 10-second grace, cancellation, and shell-only removal using fake/injected timer.
- Focused runtime/control tests:
  - Running task metadata publishes child reference and task lifecycle fact.
  - Completed/error task updates lifecycle without duplicating/reordering child refs.
  - Missing/mismatched parent/tool/session metadata fails closed.
  - Public generic lifecycle event/property updates correctly if a new seam is added.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after focused tests pass.
- Run matching `Risk=RuntimeSidecar`/live current-RID custom sidecar proof before claiming live artifact behavior; otherwise report sidecar proof as blocked/not run.
- Do not run DebugHost/Zellij SampleHost GUI smoke unless explicitly authorized; report manual visual validation as not run if skipped.
- Use `git diff --check` and conflict-marker scan before handoff.

## Implementation Handoff

When implementation is explicitly requested:

1. Start from this existing task worktree/branch unless the coordinator deliberately creates a replacement branch.
2. Revise the existing local branch rather than pushing the current rejected UX commit as-is.
3. Remove the header Subagents button first to restore chrome density.
4. Move Subagent Panels controls into the Session menu via generic host detail/menu content.
5. Fix fixed-recent activation registry/order/no-flicker before adding all-active.
6. Add all-active from parent task lifecycle with a fake/injected timer for deterministic tests.
7. Update docs and tests with the final behavior and proof limits.

## Lifecycle Ledger

- [x] Created task worktree and initial plan for subagent panels menu/live update follow-up.
- [x] Implemented first attempt on branch `ai/subagent-panels-live-menu` and committed `3a0e467d432a961cbc479f67272b91ce3e96173e`.
- [x] User rejected the first-attempt UX because it added a wide pane-header Subagents button and did not redesign the Session menu.
- [x] User clarified fixed-recent ordering/no-flicker and parent-task-status all-active expectations.
- [x] Ran max-confidence read-only review with five investigate/xhigh lenses.
- [x] Synthesized corrected plan and recorded that no human decisions remain for conservative implementation.
- [x] Implemented corrected Session menu placement by removing pane-header `Subagents...` chrome/dialog path and rendering compact Workspace/Subagent Panels controls through `ToolbarDetailContent`.
- [x] Implemented source-owned fixed-recent activation registry with newest-left ordering, displaced-child no-repromotion, and same-session metadata update stability.
- [x] Implemented generic child task lifecycle facts plus sample-local all-active foreground task panels with injected/testable 10-second grace and fail-closed metadata rules.
- [x] Updated current-state/control-contract docs for the corrected menu, activation registry, all-active lifecycle seam, and proof limits.
- [x] Ran focused validation for changed Zellij/control behavior; initial solution build attempt failed on an output-file lock rather than a compile error.
- [x] Reran serial solution build and serial fast suite successfully after the transient output-file lock cleared; `git diff --check` passed.
- [x] Committed corrected implementation locally as `15d1091533b2a0b4ec83ebc46f73ad01c4c88690` (`Fix subagent panels session menu`).
- [x] Independent review marked that commit needs-fix for all-active idempotence/replay, lifecycle timestamp churn, repeated finished grace reset, and missing focused tests/docs.
- [x] Implemented and validated the all-active/lifecycle stability follow-up with focused Zellij/control/runtime tests, serial fast-suite attempt plus exact rerun for the one transient runtime failure, and `git diff --check`.
- [x] Committed the all-active/lifecycle stability follow-up locally as `7d62bfe13e184c010861cfc9aecd5dfee70c0681` (`Fix all-active subagent lifecycle stability`).
- [x] Implemented the review-found stale all-active active-key reconciliation against the full current supported lifecycle snapshot, added explicit empty/unsupported snapshot and `Error` grace tests, and made `ChildTaskLifecycles` snapshots defensively read-only.
- [x] Ran focused stale all-active/control lifecycle validation and `git diff --check`; initial non-serial focused Zellij test attempt hit the known transient Controls `.pdb` output-file lock, and the serial focused reruns passed.
- [x] Pre-commit review found the changed-file scope safe for a local follow-up handoff commit; the final response records the resulting commit hash.
- [x] User reported the remaining live all-active symptom: all-active mode was applied, child sessions were visible, Active tools showed `task Running`, but `ChildTaskLifecycles` was empty/missing/too strict and no monitor panes opened.
- [x] Implemented a targeted fail-closed repair: runtime child task lifecycle facts now infer from deterministic child-session references plus matching foreground parent `task` tool evidence when task metadata is absent/delayed, and Zellij all-active also observes deterministic child sessions plus current active task evidence without opening from child sessions alone.
- [x] Added focused runtime and Zellij tests for the user symptom and negative background/missing-association cases; focused runtime/Zellij validation, all Zellij all-active tests, runtime task-tool tests, `git diff --check`, and changed-file conflict-marker scan passed.
- [x] Ran the serial fast suite; non-Zellij projects passed, Zellij suite had four render-hydration timeouts that passed on exact serial rerun and are recorded as transient validation noise rather than accepted failures.
- [x] Committed the targeted all-active live child-session fallback repair locally as `06569ce521dfb5dbadfed14813a1b6de1f545f93` (`Fix all-active subagent panels without lifecycle metadata`).
- [x] Independent review after `06569ce`/`d7a0605` marked the branch needs-fix because runtime lifecycle inference and Zellij sample fallback could map one parent `task` call to multiple distinct child refs and open all of them.
- [x] Implemented a fail-closed ambiguity guard so each parent/source-message/tool-call mapping may yield exactly one distinct child session; duplicate claims for the same child are deduped, while multiple distinct child ids produce no inferred lifecycle/open panel for that task call.
- [x] Added runtime and Zellij focused coverage for ambiguous child refs and child-refs-first ordering before later active task evidence.
- [x] Validated the repair with focused runtime inference tests, focused Zellij all-active tests, serial fast suite, `git diff --check`, and changed-file conflict-marker scan. The first non-serial focused Zellij attempt hit the known transient Controls `.pdb` output-file lock and passed on serial rerun.
- [x] Implemented the fixed-recent replay/start repair: source panes cache the last control-published child-session snapshot regardless of current subagent panel mode, fixed-recent apply hydrates the activation registry from that snapshot before assignment, and assigned unstarted monitor slots reuse the same guarded startup path as later child events.
- [x] Added focused fixed-recent direct-configure and Session-menu Apply regressions for already-known child sessions, using child titles that would expose display-sorted menu ordering as the wrong recency source.
- [x] Validated the fixed-recent replay/start repair with the new focused tests, broader focused fixed-recent/all-active Zellij tests, the full fast suite, `git diff --check`, and changed-file conflict-marker scan.
- [x] Committed the fixed-recent replay/start repair locally as `d9439f8ccff3422d61de47fc8c6467394da22e29` (`Fix fixed-recent subagent replay startup`).

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Bypass/Decision | Owner/Next Action |
| --- | --- | --- | --- | --- |
| Manual GUI validation | Not run | Human visual acceptance of the redesigned Session menu cannot be claimed | Headless structure tests can prove layout contracts; operator can authorize GUI smoke later | Operator/coordinator |
| Live current-RID sidecar proof | Blocked/not run | Source/fake-server tests cannot prove real artifact event timing | Implementation may proceed with source/headless proof but must report live proof as blocked until artifact is available | Operator/coordinator |
| First-attempt local commit | Revised in working tree | Existing branch commit contains rejected header-button UX | Corrected implementation removes the rejected UX; do not treat `3a0e467...` alone as accepted behavior | Implementation coordinator |
| Initial solution build | Resolved | First full build attempt hit an output-file lock | Serial solution build and serial fast suite subsequently passed | Implementation coordinator |
| Review-found all-active/lifecycle issues | Repaired and committed | Commit `15d1091533b2a0b4ec83ebc46f73ad01c4c88690` passed automated validation but was not accepted by review | Follow-up fix narrows to replay/idempotence, stable lifecycle change detection, grace idempotence, docs, and focused tests | This implementation lane |
| Review-found stale all-active active keys | Repaired/validated | Commit `7d62bfe13e184c010861cfc9aecd5dfee70c0681` left active all-active keys stale after empty/unsupported snapshots | This follow-up reconciles active keys against the current supported lifecycle snapshot and fails closed for missing/unsupported running facts | This implementation lane |
| Initial focused Zellij validation attempt | Resolved | First focused non-serial test attempt hit the existing transient Controls `.pdb` output-file lock | Serial focused reruns passed after the lock cleared | This implementation lane |
| Live all-active child-session/task fallback proof | Source/headless only in this lane | User's screenshot path needs live artifact/manual proof for final UI acceptance, but agent GUI launch and current-RID sidecar proof are out of scope | Runtime/control/sample tests cover deterministic source facts; manual GUI/live sidecar proof remains not run unless separately authorized | Operator/coordinator |
| Serial fast-suite Zellij hydration timeouts | Resolved by exact rerun | Four unrelated Zellij headless tests timed out in `WaitForRenderHydrationAsync` during the aggregate fast-suite run | Exact serial rerun of the four timed-out tests passed; report aggregate fast suite as failed with successful exact rerun evidence | This implementation lane |
| Independent-review ambiguity issue | Repaired/validated | One parent `task` call could previously infer/open more than one distinct child ref | Fail closed for multiple distinct child claims and cover runtime/sample fallback with focused tests | This implementation lane |
| Fixed-recent already-visible child replay | Repaired/validated | Applying fixed-recent after child sessions were already visible created placeholders but waited for another child event to assign/start slots | Replays the last child-session event snapshot through the activation registry and guarded start path during fixed-recent apply | This implementation lane |
