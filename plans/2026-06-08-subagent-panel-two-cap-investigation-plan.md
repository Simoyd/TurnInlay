# Subagent Panel Lingering Two-Cap Investigation And Fix Plan

## Status

- Phase: targeted final-blocker repair lane complete pending coordinator review/handoff.
- Last updated: 2026-06-08 by targeted final-blocker repair lane.
- Worktree/branch: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-subagent-cap-plan` on `ai/subagent-cap-plan`.
- Current confidence: high that hidden fallback-to-two behavior existed in fixed-recent configure/apply paths, invalid/count-only restored source state now drops stale owned slot panes, explicit valid restored Fixed recent source state can still preserve owned placeholder slots after incompatible child-session bindings are cleared, the confirmed `properties.sessionId` runtime/global-event matching gap is repaired for directory-matching delivery, and the focused slow-lane regression proved child refs could be delayed by both queue position and the all-route refresh barrier before the narrow child-priority/early-merge repair.
- Next action: coordinator review/handoff for the accumulated implementation changes and any desired broader validation; live current-RID sidecar proof remains not run.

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
- Keep live current-RID sidecar proof future-scoped unless separately authorized.

## Out Of Scope

- No global slow-lane limit increase/removal or unrelated route-throttle redesign.
- No GUI/app launch or manual desktop smoke unless a later task explicitly authorizes that exact launch.
- No broad shell/product redesign, sample orchestration layer, destructive child-session management, provider/account UI, archive/reopen, or embedded editor/browser/terminal work.
- No live current-RID sidecar behavior claim without live custom-sidecar proof.

## Read-Only Investigation Lanes

| Lane | Task id | Scope | Material findings |
| --- | --- | --- | --- |
| Panel cap audit | `session-id-0421` | UI/control/sample rendering path and panel slot logic | Fixed-recent default remains `2`; fixed-recent assignment supports `N` only when count is correctly applied; all-active has no numeric cap but depends on supported lifecycle facts; test coverage mostly proves two populated children. |
| Session state cap audit | `session-id-0420` | Runtime/session/view-model/state synchronization | Historical pre-fix finding: runtime/control did not obviously cap at two; likely race/sync issue where third child lacked deterministic metadata while active; SSE diagnostics saw both `sessionID` and `sessionId`, but event matching only accepted `sessionID`; slow-lane route limit of `2` could delay children refresh. |
| Tests/docs cap audit | `session-id-0419` | Tests, docs, sample config, historical assumptions | Docs claim `1..12` and no two-panel cap; tests heavily exercise count `2`; count `4` coverage creates empty slots only and does not prove populated/startable 3+ panels. |
| Fixed fallback audit | `session-id-0418` | Every path where fixed-recent count can become `2` | Confirmed acceptable UI display seed at menu initialization, disallowed backend fallback in configure/apply, restore/import hidden inference/clamping, and tests that currently lock null-to-two/clamp behavior. |
| Slow lane audit | `session-id-0417` | Runtime `OpenCodeSlowLaneLimiter.DefaultLimit = 2` and child discovery | Confirmed it is a shared concurrency throttle for ancillary slow routes, not a child/panel cap or data fallback; `/children` refresh shares it and can be delayed behind two other slow routes. |
| Clarification review | `session-id-0416` | Plan wording against no-hidden-fallback requirement | Identified plan wording that treated fallback neutrally and recommended narrowing `2` to display-only selector default plus explicit no-fallback tests. |
| Max-confidence fixed fallback review | `session-id-0415` | Fixed-recent count state, apply/configure/restore, UI seed | Default Apply should block and preserve prior explicit state; restore/import should fail closed to Off/count `0`; `GetEffectiveSubagentPanelsMode` count-only promotion is in scope. |
| Max-confidence runtime discovery review | `session-id-0414` | Runtime/control child discovery and event matching | Treat `sessionId` as a confirmed gap, not just speculative, and cover managed global hub plus direct/session SSE paths while preserving ambiguity fail-closed. |
| Max-confidence slow-lane review | `session-id-0413` | Slow-lane architecture and route fan-out | Keep `DefaultLimit = 2` until causality is proven; distinguish queue delay from the refresh barrier that waits for all selected routes before merging children. |
| Max-confidence validation/UX review | `session-id-0412` | Validation, user-facing behavior, UI/accessibility risk | No new UI Affordance Precedent Brief is needed if implementation only reuses existing Session-menu controls/status; require one before adding new chrome/dialog/icon/control surface. |

## Max-Confidence Synthesis

- Human decisions: none. The safe default is to remove hidden fallback-to-two behavior without preserving legacy count-only shell-state migration.
- Fixed-recent Apply default: block invalid/null/non-integral/non-positive/out-of-range Fixed recent values, preserve prior explicit panel state/slots, keep the Session menu available, and show clear inline/status guidance. Do not clamp, round, disable silently, dismiss the menu, or create two slots.
- Restore/import default: preserve only explicit valid `FixedRecent` mode with count `1..12`; missing mode, missing count, invalid count, or count-only stale state fails closed to Off/count `0` unless a later human explicitly asks for legacy migration.
- Count `0` remains valid only as an explicit Off/disable route, not as `FixedRecent(0)` or a fallback to two.
- `GetEffectiveSubagentPanelsMode` promotion of `Off + positive count => FixedRecent` is part of the hidden-state problem and must be reviewed/removed or constrained to an explicit, tested migration path.
- `sessionId`/`sessionID` repair must cover both direct/session event matching and managed global hub extraction/dispatch. Changing only `IsCurrentSessionEvent` would have been insufficient because lower-case-only global events were previously dropped earlier; current implementation now has focused tests for the repaired directory-matching delivery path and the documented uppercase-only directory-mismatch fallback limit.
- Slow-lane `DefaultLimit = 2` should stay initially. If the third panel is delayed by `/children`, the issue may be either queueing behind two slow routes or a later refresh barrier that waits for all selected routes before merging child refs. Tests/diagnostics must distinguish those before changing throttling.

## Evidence Snapshot

### Zellij SampleHost UI And Slot Logic

- Historical pre-fix evidence: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:42-44` defined fixed-recent bounds with an operational default count of `2` and max `12`. Current implementation keeps `2` only as `SubagentPanelsInitialFixedRecentSelectorValue`, the inactive/unconfigured selector display seed.
- Current implementation uses the selector-only `2` value as the visible `NumericUpDown.Value` when the pane has no prior fixed-recent count. This is the only accepted default-to-two path.
- Historical pre-fix evidence: Fixed-recent configure/apply paths normalized invalid or missing counts by falling back/clamping. Current implementation validates Fixed recent counts explicitly, blocks invalid Apply values while preserving prior explicit state, and fails invalid restored state closed to Off/count `0`.
- Historical pre-fix evidence: `Off + positive count` could promote to FixedRecent. Current restore/export behavior preserves only explicit valid `FixedRecent` mode with valid count; count-only stale state does not re-enable FixedRecent by default.
- `MainWindow.cs:838-857` creates exactly `count` fixed-recent slots and hydrates assignments from the source pane's last known child sessions.
- `MainWindow.cs:1502-1514` applies fixed-recent assignments with `.Take(sourcePane.SubagentPanelsFixedRecentCount)`. This supports `3+` only if `SubagentPanelsFixedRecentCount` is actually `3+` at assignment time.
- `MainWindow.cs:1277-1308` all-active iterates all supported lifecycle facts and opens/upserts a pane per active lifecycle; no direct numeric cap was found there.
- `MainWindow.cs:1332-1340` and `1478-1485` make all-active dependent on active lifecycle facts with deterministic child reference, source message id, tool call id, parent-child match, and active/grace tracking.
- Current restore/import behavior reads fixed-recent mode and count but preserves only explicit valid Fixed recent state; missing mode, invalid count, or count-only stale state fails closed and drops restored owned slot panes unless the source explicitly owns them with valid mode/count.

### Runtime And Control Child Discovery

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:511-549` publishes child sessions and child task lifecycles by normalizing/deduping; no two-item cap was found.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:9518-9591` extracts child-session references and child-task lifecycles from transcript/tool facts plus child-session fallback. It intentionally fails closed when multiple distinct child candidates map to the same task call.
- Historical pre-fix evidence: `OpenCodeRuntimeSession.cs:3067-3076` diagnostics distinguished `properties.sessionID` and `properties.sessionId`, but current-session matching only read `sessionID`. Current implementation accepts lower-case `sessionId` for directory-matching direct/session delivery while preserving uppercase `sessionID` as the only authoritative field for same-session directory-mismatch tolerance.
- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs:423-448` and `620-635` now accept lower-case-only `sessionId` for managed global event dispatch when the envelope directory matches, while uppercase `sessionID` remains the only authoritative source for same-session directory-mismatch tolerance. The independent-review follow-up added an explicit lower-case mismatch fallback regression so this limitation is documented by tests rather than stale wording.
- `src/OpenCodeAvalonia.Runtime/OpenCodeSlowLaneLimiter.cs:3-25` has `DefaultLimit = 2`. This is a semaphore-based concurrency throttle, not a panel-count cap and not a data fallback.
- `OpenCodeRuntimeSession.cs:6468-6478` applies the slow-lane limiter around slow ancillary routes. `OpenCodeRuntimeSession.cs:5849-5882` includes `session.info`, `todo`, `children`, and `work-boundary` in that slow route fan-out; transcript/messages and live SSE transcript/tool updates are not slow-lane limited.
- `/session/{id}/children` refresh is slow-lane limited (`OpenCodeRuntimeSession.cs:5874-5877`, `7947-7991`), so a full reconcile can queue child discovery behind two other ancillary requests. That can visually resemble a two-panel cap if the third child is available only from `/children`, but it should not truncate a `/children` response once fetched.
- Historical pre-fix evidence: `OpenCodeRuntimeSession.cs` waited for all selected refresh route tasks before merging child refs after that barrier. Current implementation starts `/children` ahead of other slow ancillary routes and merges/notifies completed child refs before the all-route refresh barrier, without changing `OpenCodeSlowLaneLimiter.DefaultLimit = 2`.
- Managed built-in sessions share one limiter per sidecar lease; direct endpoint sessions use endpoint-keyed limiters with a fallback limiter only when no endpoint key exists. The word fallback here means fallback limiter instance, not fallback to two child sessions.

### Tests And Historical Coverage

- Historical pre-fix coverage: earlier Zellij SampleHost tests repeatedly configured count `2` and asserted the two newest children were populated.
- Historical pre-fix coverage: earlier count `4` Session-menu coverage created empty slots only; current implementation proves four known children are assigned and started.
- Historical pre-fix evidence: earlier Zellij SampleHost tests asserted null count fell back to `2`, invalid `99` clamped to `12`, and restored count `99` clamped to `12`. Current implementation replaced those expectations with no-hidden-fallback/fail-closed coverage except for the visible selector seed.
- Historical pre-fix coverage: earlier all-active tests covered one positive child and negative ambiguous/missing-association cases, but not three simultaneous positive active children.
- `plans/2026-06-06-subagent-panels-live-menu-plan.md:133-164` required count-beyond-two behavior and validation; the current implementation adds focused three/four populated fixed-recent coverage and three active all-active coverage.
- `docs/architecture/current-state.md` was updated by this implementation lane for the runtime event spelling proof/limit; no additional docs change was needed for this final blocker repair.

## Original Working Hypotheses (Historical Pre-Implementation)

The hypotheses below are retained as historical investigation context; current behavior is summarized in the status, evidence snapshot, lifecycle ledger, and blocker ledger.

1. **Hidden fixed-recent fallback-to-two is real and should be removed.** The visible selector may initially display `2` for an unconfigured pane, but configure/apply/restore/runtime must never silently convert missing/null/non-positive/invalid state into two panels. Current backend configure and apply paths violate that clarified rule.
2. **All-active is not capped in the UI, but the third lifecycle is not considered supported while active.** Missing or delayed `SourceToolCallId`, `SourceMessageId`, `ParentSessionId`, or deterministic child mapping would filter the third child until completion-time metadata arrives.
3. **Historical pre-fix: SSE/event matching could ignore relevant live events due to `sessionId` vs `sessionID`.** Diagnostics already detected both spellings, but matching used only `sessionID`. Current implementation repairs lower-case directory-matching delivery while preserving uppercase-only directory-mismatch fallback.
4. **Slow-lane concurrency of `2` may amplify the appearance of a two-panel cap but is not itself a fallback.** Treat this as secondary. Do not raise route concurrency speculatively; instrument or test child refresh ordering first.
5. **Existing tests normalize the old two-child behavior.** The suite lacks a regression that fails when only two of three active/populated subagents attach.

## Original Fix Plan (Historical Pre-Implementation)

The section below records the plan that guided the implementation. Items phrased as future work in this section are historical unless the lifecycle ledger or blocker ledger still names them as open.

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
- Replace menu apply null fallback/clamp behavior with explicit validation. Null, non-integral, non-positive, and out-of-range values block Apply, preserve prior explicit state/slots, keep the menu usable, and surface clear inline/status guidance.
- Trace the fixed-recent numeric-up/down Apply path and shell-state restore path to ensure requested count `3+` reaches `SubagentPanelsFixedRecentCount` before `ApplyFixedRecentSubagentAssignments` runs.
- If shell-state restore sees `FixedRecent` without a valid explicit `1..12` count, fail closed to Off/count `0` rather than inferring/clamping. Do not preserve count-only legacy migration unless the user explicitly asks for it in a later task.
- Review and remove or constrain `GetEffectiveSubagentPanelsMode` count-only promotion so stale positive counts cannot silently re-enable FixedRecent.
- Keep `SubagentPanelsMaxFixedRecentCount = 12` unless tests expose a real layout/performance reason to change it.

### Phase 3 - Repair Live All-Active Child Discovery

- Inspect actual child lifecycle snapshots at the point all-active opens only two panels: `ChildSessions.Count`, `ChildTaskLifecycles.Count`, session ids, parent ids, source message ids, tool call ids, status, and all-active key values.
- If the third child is missing from `ChildTaskLifecycles`, repair runtime/control extraction or event refresh timing rather than sample layout.
- If `ChildTaskLifecycles` has three valid facts but only two slots render, repair Zellij sample mapping/rendering.
- Update event matching/extraction to accept both `sessionID` and `sessionId` if focused tests demonstrate camel-case events are currently ignored. This must include direct/session SSE matching, catalog/session invalidation IDs, and managed global event hub extraction/dispatch; changing only `IsCurrentSessionEvent` is insufficient.
- Consider parent/child-aware handling for `session.created` only if the event is currently ignored despite carrying deterministic parent-child fields; preserve fail-closed ambiguity rules.

### Phase 4 - Investigate Slow-Lane Only If Still Reproduced

- Add diagnostics or targeted tests around children refresh queuing before changing `OpenCodeSlowLaneLimiter.DefaultLimit`.
- Do not treat `DefaultLimit = 2` as a panel cap unless evidence shows the third child refresh is blocked/delayed by that limiter during live active sessions.
- If proven, prefer prioritizing or partitioning child discovery, or debouncing/scoping `/children` refresh, over globally raising/removing the shared slow-lane limit.
- Prove whether the delay is slow-lane queue wait, the refresh barrier waiting for unrelated slow routes before merge, or both. A limiter partition alone may not fix a merge barrier delay.
- Preserve operator-safety intent: the limiter was added to keep broad ancillary refresh fan-out from starving live transcript/operator routes. Any change must retain tests for slow-route saturation and operator refresh bypass behavior.

### Phase 5 - Docs, Validation, And Handoff In Implementation Lane

- Update `docs/architecture/current-state.md` only if implementation changes current behavior/proof limits.
- Update `docs/reference/control-contract.md` only if public child lifecycle/session semantics change.
- Preserve fail-closed behavior for ambiguous child/task mappings; do not open multiple children for one parent task call unless upstream provides deterministic distinct task-call identities.
- No UI Affordance Precedent Brief is required for implementation that only reuses the existing Session-menu controls/status/validation surface. If implementation adds new chrome, icons/glyphs, dialogs, entry points, or layout-affecting controls, stop and run the UI precedent gate first.
- Commit implementation on its own task branch after validation; this plan lane should remain planning-only.

## Acceptance Criteria For Later Implementation

- Fixed-recent count `3` and `4` populate/start the requested number of deterministic child-session panels, not just create placeholders.
- `2` exists only as the inactive/unconfigured Fixed recent selector's visible initial value. Configure, Apply, shell-state restore, runtime/control child discovery, and all-active population do not silently coerce missing/null/non-positive/unconfigured/delayed/invalid state to two panels.
- Null/missing/non-integral/non-positive/out-of-range fixed-recent Apply blocks, preserves prior explicit state/slots, and reports clear guidance; it does not create two slots, clamp, or round silently.
- Missing/invalid restored fixed-recent state fails closed to Off/count `0`; count-only stale state does not re-enable FixedRecent by default.
- All-active opens three monitor-only panels for three distinct active foreground `task` tool child lifecycles while they are still active.
- A third active subagent no longer waits until all agents complete before its panel attaches when deterministic live metadata is available.
- Explicit count `3+` survives Session menu Apply, direct configuration, and shell-state restore paths.
- `sessionID`/`sessionId` spelling differences do not suppress otherwise valid current-session child discovery events across direct/session SSE and managed global-event paths.
- Slow-lane behavior is proven not to truncate child discovery to two. If it delays `/children` in a way that causes the live symptom, the fix prioritizes/partitions child discovery without reintroducing unbounded ancillary fan-out.
- Ambiguous multiple-child claims for one task call continue to fail closed.
- No new sample orchestration layer, broad runtime public API, or host-owned shell policy is introduced.

## Validation Strategy For Later Implementation

- Focused tests first:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "SubagentPanels|AllActive" -m:1`
  - targeted runtime/control child lifecycle tests by exact name or focused filter after adding them.
- Add no-hidden-fallback focused tests for selector display-only `2`, null/missing/non-positive Apply/configure, invalid restored count, and explicit `3+` restore/apply.
- Event spelling tests for direct/session SSE, managed global-event hub paths, and the documented lower-case directory-mismatch limitation were added with the `sessionId` repair.
- Add a targeted slow-lane diagnostic/regression test that saturates two slow ancillary routes, then proves whether `/children` with three refs is queued, whether child refs are held behind the all-route refresh barrier, and whether any proposed child-discovery priority/partition/early-merge repair fixes the delay.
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
- [x] Ran max-confidence read-only review with four investigate/xhigh lenses: fixed fallback, runtime discovery, slow-lane architecture, and validation/UX.
- [x] Synthesized max-confidence defaults: no human decisions, no legacy count-only migration by default, Apply blocks/preserves, restore fails closed, `sessionId` repair covers global hub, and slow-lane changes require queue/barrier causality proof.
- [x] Implemented fixed-recent no-hidden-fallback changes in the implementation lane: split the selector-only `2`, removed operational fixed-recent fallback-to-two, validated Apply counts explicitly, failed invalid restore/count-only state closed to Off/count `0`, and preserved explicit valid `3+` restore/apply.
- [x] Added focused Zellij SampleHost tests for `3+` populated fixed-recent slots, selector-only initial `2`, invalid Apply preserve/no-two behavior, invalid restore fail-closed behavior, count-only stale restore behavior, and explicit count `3` restore.
- [x] Validation passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "SubagentPanels" -m:1`; `git diff --check`; changed-file conflict-marker scan.
- [x] Implemented runtime/control child-discovery event-spelling changes: direct/session SSE matching, catalog invalidation session-id extraction, and managed global event hub dispatch now prefer `properties.sessionID` when present and accept lower-case `properties.sessionId` only when the upper-case field is absent.
- [x] Added focused runtime/control tests for lower-case direct/session SSE delivery, lower-case managed global-event delivery, lower-case catalog invalidation IDs, three active child task lifecycle publication, and no two-item lifecycle cap in the control snapshot/event path.
- [x] Validation passed for runtime/control event-spelling lane: focused runtime event tests; focused control lifecycle test; `git diff --check`; changed-file conflict-marker scan.
- [x] Added a targeted slow-lane regression that publishes three `/children` refs while two ancillary slow routes (`session.info` and `todo`) are saturated.
- [x] Confirmed pre-fix causality in source/test shape: old route fan-out started `/children` after two slow ancillary routes and merged child refs only after `Task.WhenAll`, so child discovery could wait behind both slow-lane queueing and the all-route barrier without truncating the response.
- [x] Implemented the narrow child-discovery repair: start `/children` ahead of other slow ancillary routes and merge/notify completed child refs before the all-route refresh barrier, while keeping `OpenCodeSlowLaneLimiter.DefaultLimit = 2` and existing operator-safety fast routes intact.
- [x] Validation passed for slow-lane lane: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ChildrenRefreshPublishesThreeRefsBeforeSaturatedAncillarySlowRoutesRelease|SharedSlowLaneLimitsAncillaryRouteConcurrencyAcrossManagedSessions|OperatorSafetyRefreshBypassesSharedSlowLaneWhenAncillaryRoutesAreSaturated" -m:1`.
- [x] Validation passed after the slow-lane lane: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; `git diff --check`; changed-file conflict-marker scan.
- [x] Applied independent-review must-fix repairs from `session-id-0411`: invalid/count-only restored source state now clears stale source activation metadata and drops restored owned subagent slot panes instead of reopening stale monitor panes.
- [x] Added focused Zellij SampleHost regressions proving invalid restored fixed-recent and count-only stale source+slot state fail closed to one source pane/no owned slots, plus all-active opens three distinct active foreground task monitor slots.
- [x] Added a runtime regression documenting the current lower-case-only `properties.sessionId` limitation for same-session directory-mismatch fallback: lower-case delivery works with a matching directory, but only uppercase `properties.sessionID` is authoritative for mismatch tolerance.
- [x] Updated `docs/architecture/current-state.md` to describe lower-case `sessionId` acceptance and the remaining uppercase-only directory-mismatch fallback limitation.
- [x] Validation passed for independent-review must-fix lane: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "SubagentPanels|AllActive" -m:1`; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch|FullyQualifiedName~GlobalEventFanoutDoesNotUseLowercaseSessionIdForDirectoryMismatchFallback|FullyQualifiedName~GlobalHubDiagnosticsKeepReceiveMetadataWithoutCrossSessionAttribution" -m:1`; `git diff --check`; changed-file conflict-marker scan.
- [x] Applied final handoff blocker repair: corrected stale pre-fix plan wording and changed `IncompatibleRestoredSubagentSlotClearsAssignmentMetadataAndRemainsPlaceholder` to make the restored source explicitly own slots with valid `SubagentPanelsMode = FixedRecent` plus count `1`, preserving no count-only hidden Fixed recent restoration while proving incompatible slot bindings clear assignment metadata and remain placeholders.
- [x] Validation passed for final handoff blocker repair: exact failed test `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~IncompatibleRestoredSubagentSlotClearsAssignmentMetadataAndRemainsPlaceholder" -m:1`; focused restored-state tests `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~IncompatibleRestoredSubagentSlotClearsAssignmentMetadataAndRemainsPlaceholder|FullyQualifiedName~RestoredInvalidFixedRecentSubagentPanelsStateFailsClosed|FullyQualifiedName~RestoredCountOnlySubagentPanelsStateDoesNotReenableFixedRecent|FullyQualifiedName~RestoredExplicitFixedRecentCountThreeRemainsConfigured" -m:1`; focused group `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "SubagentPanels|AllActive" -m:1`; `git diff --check`; strict conflict-marker scan.

## Future Implementation Handoff

- Later implementation, if needed, runs live current-RID custom-sidecar proof for the full all-active symptom after coordinator review.
- Coordinator validates any desired broader suite and commits code/docs changes from this implementation branch.

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Bypass/Decision | Owner/Next Action |
| --- | --- | --- | --- | --- |
| Product implementation | Review fixes applied | Fixed-recent no-hidden-fallback, stale restore-slot fail-closed repair, runtime/control event-spelling, and focused slow-lane child-discovery source changes are implemented | Stop short of live current-RID sidecar claims until separately authorized/proven | Coordinator/later implementation agent if symptoms remain |
| Manual GUI validation | Not run | Cannot claim visual/manual behavior in the desktop sample | Headless tests are the default proof path; operator may authorize GUI smoke later | Operator/coordinator |
| Live current-RID sidecar proof | Not run | Source/headless tests cannot prove real artifact event timing | Report live proof as not run until custom-sidecar route is authorized and available | Operator/coordinator |
| Current live repro telemetry | Missing | Exact live sidecar reason the third active child appears only after completion remains unproven | Focused source/fake-server test covers the route-timing failure mode; live telemetry still requires authorized manual/current-RID proof | Implementation agent/operator |
| Slow-lane causality proof | Source/fake-server proof run | Focused test/source evidence proved `/children` could be held behind two slow ancillary routes and the all-route merge barrier; it does not prove live artifact timing | Keep the narrow child-priority/early-merge fix; do not claim live sidecar proof until authorized | Coordinator/operator |
| Live event payload proof | Not run | Pre-fix source review indicated lower-case `sessionId` was dropped; focused fake/global-event tests now cover the repaired directory-matching path, but exact live child-creation payload timing remains unproven | Run live current-RID proof only if later authorized | Implementation agent/operator |
| Local task-branch commit | Blocked by lane scope | User explicitly instructed this implementation lane not to commit/push/merge/cleanup | Leave changes uncommitted in the assigned worktree for coordinator review/handoff | Coordinator |
