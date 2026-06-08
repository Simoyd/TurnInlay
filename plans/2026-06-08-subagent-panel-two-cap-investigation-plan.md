# Subagent Panel Lingering Two-Cap Investigation And Fix Plan

## Status

- Phase: plan-only investigation complete; implementation intentionally not started.
- Last updated: 2026-06-08.
- Worktree/branch: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-subagent-cap-plan` on `ai/subagent-cap-plan`.
- Current confidence: high that hidden fallback-to-two behavior exists in fixed-recent configure/apply paths and tests, and medium-high that all-active's remaining live symptom is child-discovery/synchronization rather than a direct panel-count cap.
- Next action: implementation agent should add failing 3+ regressions first, then repair the narrow source that those tests prove. No product implementation is part of this plan-only lane.

## User-Reported Problem

- The earlier subagent panel implementation had an artificial one-or-two interpretation that was later replaced by a numeric up/down count so three or more subagent panels could be requested.
- Lingering symptoms still look like a cap of two:
  - `All active` shows only two panels when three subagents exist.
  - Starting with three subagents only shows two panels.
  - Explicitly setting the new-session panel count to three and asking the parent to start three subagents only populates two subagent panels while work is active.
  - The third panel appears only after all agents complete.

## Scope

- Investigate and plan a fix for remaining two-agent assumptions affecting Zellij SampleHost subagent panel population.
- Cover fixed-recent numeric count, all-active active lifecycle population, control/runtime child-session publication, event/session matching, and tests that still encode two-child examples.
- Record the clarified product rule: `2` may be used only as the inactive/unconfigured Fixed recent selector's visible initial value; configure, apply, restore, runtime/control, and all-active paths must not silently coerce missing/null/non-positive/invalid state to two panels.
- Keep implementation future-scoped. This file records the intended fix route and validation requirements only.

## Out Of Scope

- No code implementation in this lane.
- No GUI/app launch or manual desktop smoke unless a later task explicitly authorizes that exact launch.
- No broad shell/product redesign, sample orchestration layer, destructive child-session management, provider/account UI, archive/reopen, or embedded editor/browser/terminal work.
- No live current-RID sidecar behavior claim without live custom-sidecar proof.

## Read-Only Investigation Lanes

| Lane | Task id | Scope | Material findings |
| --- | --- | --- | --- |
| Panel cap audit | `session-id-0421` | UI/control/sample rendering path and panel slot logic | Fixed-recent default remains `2`; fixed-recent assignment supports `N` only when count is correctly applied; all-active has no numeric cap but depends on supported lifecycle facts; test coverage mostly proves two populated children. |
| Session state cap audit | `session-id-0420` | Runtime/session/view-model/state synchronization | Runtime/control do not obviously cap at two; likely race/sync issue where third child lacks deterministic metadata while active; SSE diagnostics see both `sessionID` and `sessionId`, but event matching only accepts `sessionID`; slow-lane route limit of `2` may delay children refresh. |
| Tests/docs cap audit | `session-id-0419` | Tests, docs, sample config, historical assumptions | Docs claim `1..12` and no two-panel cap; tests heavily exercise count `2`; count `4` coverage creates empty slots only and does not prove populated/startable 3+ panels. |
| Fixed fallback audit | `session-id-0418` | Every path where fixed-recent count can become `2` | Confirmed acceptable UI display seed at menu initialization, disallowed backend fallback in configure/apply, restore/import hidden inference/clamping, and tests that currently lock null-to-two/clamp behavior. |
| Slow lane audit | `session-id-0417` | Runtime `OpenCodeSlowLaneLimiter.DefaultLimit = 2` and child discovery | Confirmed it is a shared concurrency throttle for ancillary slow routes, not a child/panel cap or data fallback; `/children` refresh shares it and can be delayed behind two other slow routes. |
| Clarification review | `session-id-0416` | Plan wording against no-hidden-fallback requirement | Identified plan wording that treated fallback neutrally and recommended narrowing `2` to display-only selector default plus explicit no-fallback tests. |

## Evidence Snapshot

### Zellij SampleHost UI And Slot Logic

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:42-44` defines fixed-recent bounds with `SubagentPanelsDefaultFixedRecentCount = 2` and max `12`. The clarified desired behavior is that this `2` must be display-only for an inactive/unconfigured selector, not an operational fallback.
- `MainWindow.cs:5473-5512` uses the `2` value as the visible `NumericUpDown.Value` when the pane has no prior fixed-recent count. This is the only accepted default-to-two path.
- `MainWindow.cs:775-790` normalizes mode/count. Fixed-recent with non-positive count currently falls back to `2`; this is now classified as a defect to remove or fail closed.
- `MainWindow.cs:5531-5542` and `5699-5702` apply the menu value through clamp/fallback behavior where a null value can reuse the selected/default count; this is also a hidden fallback risk.
- `MainWindow.cs:838-857` creates exactly `count` fixed-recent slots and hydrates assignments from the source pane's last known child sessions.
- `MainWindow.cs:1502-1514` applies fixed-recent assignments with `.Take(sourcePane.SubagentPanelsFixedRecentCount)`. This supports `3+` only if `SubagentPanelsFixedRecentCount` is actually `3+` at assignment time.
- `MainWindow.cs:1277-1308` all-active iterates all supported lifecycle facts and opens/upserts a pane per active lifecycle; no direct numeric cap was found there.
- `MainWindow.cs:1332-1340` and `1478-1485` make all-active dependent on active lifecycle facts with deterministic child reference, source message id, tool call id, parent-child match, and active/grace tracking.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellStateStore.cs:331-373`, `MainWindow.cs:7609-7618`, and `MainWindow.cs:7717-7729` read/restore/persist fixed-recent mode and count. Missing or invalid count does not directly become `2`, but restore/import currently has hidden inference/clamping behavior that can later seed/apply `2` through the menu. Later implementation should make invalid/missing fixed-recent state fail closed or preserve explicit valid state only.

### Runtime And Control Child Discovery

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:511-549` publishes child sessions and child task lifecycles by normalizing/deduping; no two-item cap was found.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:9518-9591` extracts child-session references and child-task lifecycles from transcript/tool facts plus child-session fallback. It intentionally fails closed when multiple distinct child candidates map to the same task call.
- `OpenCodeRuntimeSession.cs:3067-3076` diagnostics distinguish `properties.sessionID` and `properties.sessionId`, but `OpenCodeRuntimeSession.cs:3378-3386` current-session matching only reads `sessionID`. If the sidecar emits camel-case `sessionId` for relevant child/parent events, live child discovery can be delayed until later refresh/reconciliation.
- `src/OpenCodeAvalonia.Runtime/OpenCodeSlowLaneLimiter.cs:3-25` has `DefaultLimit = 2`. This is a semaphore-based concurrency throttle, not a panel-count cap and not a data fallback.
- `OpenCodeRuntimeSession.cs:6468-6478` applies the slow-lane limiter around slow ancillary routes. `OpenCodeRuntimeSession.cs:5849-5882` includes `session.info`, `todo`, `children`, and `work-boundary` in that slow route fan-out; transcript/messages and live SSE transcript/tool updates are not slow-lane limited.
- `/session/{id}/children` refresh is slow-lane limited (`OpenCodeRuntimeSession.cs:5874-5877`, `7947-7991`), so a full reconcile can queue child discovery behind two other ancillary requests. That can visually resemble a two-panel cap if the third child is available only from `/children`, but it should not truncate a `/children` response once fetched.
- Managed built-in sessions share one limiter per sidecar lease; direct endpoint sessions use endpoint-keyed limiters with a fallback limiter only when no endpoint key exists. The word fallback here means fallback limiter instance, not fallback to two child sessions.

### Tests And Historical Coverage

- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:6030-6072`, `6080-6118`, and `6160-6203` repeatedly configure count `2` and assert the two newest children are populated.
- `ZellijSampleHostTests.cs:6125-6152` covers count `4` only for empty slot creation from the Session menu; it does not prove three or four child sessions are assigned or started.
- `ZellijSampleHostTests.cs:6261-6284` currently asserts null count falls back to `2` and invalid `99` clamps to `12`; these tests should be replaced with no-hidden-fallback/fail-closed expectations except for the visible selector seed.
- `ZellijSampleHostTests.cs:6394-6425` asserts restored count `99` clamps to `12`; later implementation should decide whether invalid restored state fails closed to Off, is quarantined, or is treated as an explicit legacy migration instead of silently coercing.
- `ZellijSampleHostTests.cs:6540-6794` all-active tests cover one positive child and negative ambiguous/missing-association cases, but not three simultaneous positive active children.
- `plans/2026-06-06-subagent-panels-live-menu-plan.md:133-164` required count-beyond-two behavior and validation, but current regressions still need explicit three-populated-child proof.
- `docs/architecture/current-state.md` already describes fixed-recent `1..12` and all-active lifecycle snapshots; no docs change is needed until behavior is actually repaired or proof limits change.

## Working Hypotheses

1. **Hidden fixed-recent fallback-to-two is real and should be removed.** The visible selector may initially display `2` for an unconfigured pane, but configure/apply/restore/runtime must never silently convert missing/null/non-positive/invalid state into two panels. Current backend configure and apply paths violate that clarified rule.
2. **All-active is not capped in the UI, but the third lifecycle is not considered supported while active.** Missing or delayed `SourceToolCallId`, `SourceMessageId`, `ParentSessionId`, or deterministic child mapping would filter the third child until completion-time metadata arrives.
3. **SSE/event matching may ignore relevant live events due to `sessionId` vs `sessionID`.** Diagnostics already detect both spellings, but current session matching uses only `sessionID`. This is a narrow high-value repair candidate if tests or live diagnostics confirm camel-case events are ignored.
4. **Slow-lane concurrency of `2` may amplify the appearance of a two-panel cap but is not itself a fallback.** Treat this as secondary. Do not raise route concurrency speculatively; instrument or test child refresh ordering first.
5. **Existing tests normalize the old two-child behavior.** The suite lacks a regression that fails when only two of three active/populated subagents attach.

## Fix Plan

### Phase 1 - Add Failing 3+ Regression Tests First

- Add fixed-recent tests that configure count `3` through both direct test helper and Session menu Apply paths, publish at least three deterministic child sessions, and assert all three slots are assigned, started, monitor-only, and ordered newest-left.
- Add fixed-recent count `4` populated/start coverage with four or five children, not just empty placeholder creation.
- Add tests proving an unconfigured/inactive menu selector initially displays `2` without configuring panels or persisting hidden fixed-recent state.
- Add tests proving null/missing/non-positive fixed-recent configure/apply does not create two slots and instead preserves prior explicit state, disables/fails closed, or reports a clear blocked status.
- Add restore/import tests proving missing/malformed fixed-recent count does not become two panels.
- Add all-active positive coverage with three distinct active task lifecycles/tool calls and assert three monitor-only panels open while active.
- Add child-session-derived all-active coverage where three deterministic child sessions and three active parent `task` tool rows arrive in different orders, including child-sessions-first and active-tasks-first.
- Add runtime/control coverage that three active `task` child lifecycle facts are published before completion and remain a three-item read-only snapshot.

### Phase 2 - Prove Or Fix Count Application State

- Rename or split the fixed-recent count constant so the value `2` is clearly UI-selector-only, for example `SubagentPanelsInitialFixedRecentSelectorValue`, and is not reused by configure/restore/runtime code.
- Remove `ConfigureSubagentPanelsAsync` fixed-recent `count <= 0 => 2`; reject/preserve/fail closed with status instead of creating two slots.
- Replace menu apply null fallback/clamp behavior with explicit validation. Null, non-integral, and out-of-range values should not silently become `2`; later implementation should choose preserve-prior-state vs blocked status based on the smallest safe UI flow.
- Trace the fixed-recent numeric-up/down Apply path and shell-state restore path to ensure requested count `3+` reaches `SubagentPanelsFixedRecentCount` before `ApplyFixedRecentSubagentAssignments` runs.
- If shell-state restore sees `FixedRecent` without a valid explicit `1..12` count, prefer fail-closed/off/quarantine over hidden inference. Any legacy migration behavior must be explicit and tested.
- Keep `SubagentPanelsMaxFixedRecentCount = 12` unless tests expose a real layout/performance reason to change it.

### Phase 3 - Repair Live All-Active Child Discovery

- Inspect actual child lifecycle snapshots at the point all-active opens only two panels: `ChildSessions.Count`, `ChildTaskLifecycles.Count`, session ids, parent ids, source message ids, tool call ids, status, and all-active key values.
- If the third child is missing from `ChildTaskLifecycles`, repair runtime/control extraction or event refresh timing rather than sample layout.
- If `ChildTaskLifecycles` has three valid facts but only two slots render, repair Zellij sample mapping/rendering.
- Update `IsCurrentSessionEvent` to accept both `sessionID` and `sessionId` if focused tests can demonstrate camel-case events are currently ignored.
- Consider parent/child-aware handling for `session.created` only if the event is currently ignored despite carrying deterministic parent-child fields; preserve fail-closed ambiguity rules.

### Phase 4 - Investigate Slow-Lane Only If Still Reproduced

- Add diagnostics or targeted tests around children refresh queuing before changing `OpenCodeSlowLaneLimiter.DefaultLimit`.
- Do not treat `DefaultLimit = 2` as a panel cap unless evidence shows the third child refresh is blocked/delayed by that limiter during live active sessions.
- If proven, prefer prioritizing or partitioning child discovery, or debouncing/scoping `/children` refresh, over globally raising/removing the shared slow-lane limit.
- Preserve operator-safety intent: the limiter was added to keep broad ancillary refresh fan-out from starving live transcript/operator routes. Any change must retain tests for slow-route saturation and operator refresh bypass behavior.

### Phase 5 - Docs, Validation, And Handoff In Implementation Lane

- Update `docs/architecture/current-state.md` only if implementation changes current behavior/proof limits.
- Update `docs/reference/control-contract.md` only if public child lifecycle/session semantics change.
- Preserve fail-closed behavior for ambiguous child/task mappings; do not open multiple children for one parent task call unless upstream provides deterministic distinct task-call identities.
- Commit implementation on its own task branch after validation; this plan lane should remain planning-only.

## Acceptance Criteria For Later Implementation

- Fixed-recent count `3` and `4` populate/start the requested number of deterministic child-session panels, not just create placeholders.
- `2` exists only as the inactive/unconfigured Fixed recent selector's visible initial value. Configure, Apply, shell-state restore, runtime/control child discovery, and all-active population do not silently coerce missing/null/non-positive/unconfigured/delayed/invalid state to two panels.
- Null/missing/non-positive/invalid fixed-recent input preserves prior explicit state, disables/fails closed, or reports a blocked status; it does not create two slots.
- All-active opens three monitor-only panels for three distinct active foreground `task` tool child lifecycles while they are still active.
- A third active subagent no longer waits until all agents complete before its panel attaches when deterministic live metadata is available.
- Explicit count `3+` survives Session menu Apply, direct configuration, and shell-state restore paths.
- `sessionID`/`sessionId` SSE spelling differences do not suppress otherwise valid current-session child discovery events if that hypothesis is confirmed.
- Slow-lane behavior is proven not to truncate child discovery to two. If it delays `/children` in a way that causes the live symptom, the fix prioritizes/partitions child discovery without reintroducing unbounded ancillary fan-out.
- Ambiguous multiple-child claims for one task call continue to fail closed.
- No new sample orchestration layer, broad runtime public API, or host-owned shell policy is introduced.

## Validation Strategy For Later Implementation

- Focused tests first:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "SubagentPanels|AllActive" -m:1`
  - targeted runtime/control child lifecycle tests by exact name or focused filter after adding them.
- Add no-hidden-fallback focused tests for selector display-only `2`, null/missing/non-positive Apply/configure, invalid restored count, and explicit `3+` restore/apply.
- Add a targeted slow-lane diagnostic/regression test that saturates two slow ancillary routes, then proves whether `/children` with three refs is delayed and whether any proposed child-discovery priority/partition repair fixes the delay.
- Preserve or update existing slow-lane safety tests such as shared ancillary route concurrency and operator-safety refresh bypass coverage.
- Then run the repo fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run `git diff --check` and a changed-file conflict-marker scan.
- Do not run DebugHost/Zellij SampleHost GUI smoke unless explicitly authorized for that exact launch.
- Do not claim live current-RID sidecar proof unless a later task runs the approved live custom-sidecar route.

## Lifecycle Ledger

- [x] Created plan-only task worktree from `origin/dev` on `ai/subagent-cap-plan`.
- [x] Dispatched three read-only investigate subagents with mutation, fetch, build, test, restore, staging, commit, push, merge, cleanup, and docs-editing forbidden.
- [x] Synthesized the three investigation reports into this fix plan.
- [x] Confirmed implementation was not started by design.
- [x] Recorded clarified user requirement that `2` is display-only for the inactive/unconfigured selector and must not be an operational fallback.
- [x] Dispatched three additional read-only investigate subagents for fixed-recent fallback paths, slow-lane `DefaultLimit = 2`, and plan wording updates.
- [x] Updated this plan with fallback-to-two findings, slow-lane findings, and no-hidden-fallback acceptance criteria.

## Future Implementation Handoff

- Later implementation adds failing 3+ regressions before product fixes.
- Later implementation validates and commits code/docs changes on an implementation branch.

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Bypass/Decision | Owner/Next Action |
| --- | --- | --- | --- | --- |
| Product implementation | Intentionally not run | User asked for deep dive and plan only | This lane stops at Markdown planning | Later implementation agent after explicit request |
| Manual GUI validation | Not run | Cannot claim visual/manual behavior in the desktop sample | Headless tests are the default proof path; operator may authorize GUI smoke later | Operator/coordinator |
| Live current-RID sidecar proof | Not run | Source/headless tests cannot prove real artifact event timing | Report live proof as not run until custom-sidecar route is authorized and available | Operator/coordinator |
| Current live repro telemetry | Missing | Exact reason the third active child appears only after completion remains unproven | Add targeted diagnostics/tests first; capture child/session/lifecycle counts in later implementation or manual repro | Implementation agent/operator |
| Slow-lane causality proof | Not run | Source review shows possible delay but not proof that slow-lane `2` causes the observed third-panel delay | Add targeted saturation diagnostics/tests before changing route concurrency | Implementation agent |
