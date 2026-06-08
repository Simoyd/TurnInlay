# Subagent Panel Lingering Two-Cap Investigation And Fix Plan

## Status

- Phase: plan-only investigation complete; implementation intentionally not started.
- Last updated: 2026-06-08.
- Worktree/branch: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-subagent-cap-plan` on `ai/subagent-cap-plan`.
- Current confidence: medium-high that there is no single obvious all-active `Take(2)` UI cap, but there are stale two-count defaults/tests and at least one live child-discovery/synchronization path that can leave the third active child unresolved until later transcript/children reconciliation.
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

## Evidence Snapshot

### Zellij SampleHost UI And Slot Logic

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:42-44` defines fixed-recent bounds with `SubagentPanelsDefaultFixedRecentCount = 2` and max `12`. This is a default/fallback, not a hard maximum, but any failed setting persistence/application silently behaves like two.
- `MainWindow.cs:775-790` normalizes mode/count. Fixed-recent with non-positive count falls back to `2`; non-fixed modes force count to `0`.
- `MainWindow.cs:838-857` creates exactly `count` fixed-recent slots and hydrates assignments from the source pane's last known child sessions.
- `MainWindow.cs:1502-1514` applies fixed-recent assignments with `.Take(sourcePane.SubagentPanelsFixedRecentCount)`. This supports `3+` only if `SubagentPanelsFixedRecentCount` is actually `3+` at assignment time.
- `MainWindow.cs:1277-1308` all-active iterates all supported lifecycle facts and opens/upserts a pane per active lifecycle; no direct numeric cap was found there.
- `MainWindow.cs:1332-1340` and `1478-1485` make all-active dependent on active lifecycle facts with deterministic child reference, source message id, tool call id, parent-child match, and active/grace tracking.

### Runtime And Control Child Discovery

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:511-549` publishes child sessions and child task lifecycles by normalizing/deduping; no two-item cap was found.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:9518-9591` extracts child-session references and child-task lifecycles from transcript/tool facts plus child-session fallback. It intentionally fails closed when multiple distinct child candidates map to the same task call.
- `OpenCodeRuntimeSession.cs:3067-3076` diagnostics distinguish `properties.sessionID` and `properties.sessionId`, but `OpenCodeRuntimeSession.cs:3378-3386` current-session matching only reads `sessionID`. If the sidecar emits camel-case `sessionId` for relevant child/parent events, live child discovery can be delayed until later refresh/reconciliation.
- `src/OpenCodeAvalonia.Runtime/OpenCodeSlowLaneLimiter.cs:3-20` has `DefaultLimit = 2`. This is a route concurrency limiter, not a panel cap, but children refresh is a slow-lane route and may be worth instrumenting if 3+ child discovery is delayed behind other route work.

### Tests And Historical Coverage

- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:6030-6072`, `6080-6118`, and `6160-6203` repeatedly configure count `2` and assert the two newest children are populated.
- `ZellijSampleHostTests.cs:6125-6152` covers count `4` only for empty slot creation from the Session menu; it does not prove three or four child sessions are assigned or started.
- `ZellijSampleHostTests.cs:6540-6794` all-active tests cover one positive child and negative ambiguous/missing-association cases, but not three simultaneous positive active children.
- `plans/2026-06-06-subagent-panels-live-menu-plan.md:133-164` required count-beyond-two behavior and validation, but current regressions still need explicit three-populated-child proof.
- `docs/architecture/current-state.md` already describes fixed-recent `1..12` and all-active lifecycle snapshots; no docs change is needed until behavior is actually repaired or proof limits change.

## Working Hypotheses

1. **Fixed-recent count state is sometimes still `2` when the UI says/requested `3`.** Because assignment uses `SubagentPanelsFixedRecentCount`, a missed numeric-up/down Apply/persistence path would exactly populate two. This should be proven or eliminated with direct count-3 populated tests and runtime diagnostics.
2. **All-active is not capped in the UI, but the third lifecycle is not considered supported while active.** Missing or delayed `SourceToolCallId`, `SourceMessageId`, `ParentSessionId`, or deterministic child mapping would filter the third child until completion-time metadata arrives.
3. **SSE/event matching may ignore relevant live events due to `sessionId` vs `sessionID`.** Diagnostics already detect both spellings, but current session matching uses only `sessionID`. This is a narrow high-value repair candidate if tests or live diagnostics confirm camel-case events are ignored.
4. **Slow-lane concurrency of `2` may amplify the appearance of a two-panel cap.** Treat this as secondary. Do not raise route concurrency speculatively; instrument or test child refresh ordering first.
5. **Existing tests normalize the old two-child behavior.** The suite lacks a regression that fails when only two of three active/populated subagents attach.

## Fix Plan

### Phase 1 - Add Failing 3+ Regression Tests First

- Add fixed-recent tests that configure count `3` through both direct test helper and Session menu Apply paths, publish at least three deterministic child sessions, and assert all three slots are assigned, started, monitor-only, and ordered newest-left.
- Add fixed-recent count `4` populated/start coverage with four or five children, not just empty placeholder creation.
- Add all-active positive coverage with three distinct active task lifecycles/tool calls and assert three monitor-only panels open while active.
- Add all-active fallback coverage where three deterministic child sessions and three active parent `task` tool rows arrive in different orders, including child-sessions-first and active-tasks-first.
- Add runtime/control coverage that three active `task` child lifecycle facts are published before completion and remain a three-item read-only snapshot.

### Phase 2 - Prove Or Fix Count Application State

- Trace the fixed-recent numeric-up/down Apply path and shell-state restore path to ensure requested count `3+` reaches `SubagentPanelsFixedRecentCount` before `ApplyFixedRecentSubagentAssignments` runs.
- If the Session menu path resets/nulls the count, fix only that path and update the null/default test to keep the intentional default of `2` distinct from an explicit `3+` user choice.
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
- If proven, prefer decoupling/prioritizing children refresh over globally raising the slow-lane limit.

### Phase 5 - Docs, Validation, And Handoff In Implementation Lane

- Update `docs/architecture/current-state.md` only if implementation changes current behavior/proof limits.
- Update `docs/reference/control-contract.md` only if public child lifecycle/session semantics change.
- Preserve fail-closed behavior for ambiguous child/task mappings; do not open multiple children for one parent task call unless upstream provides deterministic distinct task-call identities.
- Commit implementation on its own task branch after validation; this plan lane should remain planning-only.

## Acceptance Criteria For Later Implementation

- Fixed-recent count `3` and `4` populate/start the requested number of deterministic child-session panels, not just create placeholders.
- All-active opens three monitor-only panels for three distinct active foreground `task` tool child lifecycles while they are still active.
- A third active subagent no longer waits until all agents complete before its panel attaches when deterministic live metadata is available.
- Explicit count `3+` survives Session menu Apply, direct configuration, and shell-state restore paths.
- `sessionID`/`sessionId` SSE spelling differences do not suppress otherwise valid current-session child discovery events if that hypothesis is confirmed.
- Ambiguous multiple-child claims for one task call continue to fail closed.
- No new sample orchestration layer, broad runtime public API, or host-owned shell policy is introduced.

## Validation Strategy For Later Implementation

- Focused tests first:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "SubagentPanels|AllActive" -m:1`
  - targeted runtime/control child lifecycle tests by exact name or focused filter after adding them.
- Then run the repo fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run `git diff --check` and a changed-file conflict-marker scan.
- Do not run DebugHost/Zellij SampleHost GUI smoke unless explicitly authorized for that exact launch.
- Do not claim live current-RID sidecar proof unless a later task runs the approved live custom-sidecar route.

## Lifecycle Ledger

- [x] Created plan-only task worktree from `origin/dev` on `ai/subagent-cap-plan`.
- [x] Dispatched three read-only investigate subagents with mutation, fetch, build, test, restore, staging, commit, push, merge, cleanup, and docs-editing forbidden.
- [x] Synthesized the three investigation reports into this fix plan.
- [x] Confirmed implementation was not started by design.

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
