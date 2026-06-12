# Session Menu Active Tasks Branch Cleanup Plan - 2026-06-11

## Status

- Phase: cleanup implementation committed; focused and fast solution validation passed, with manual/provider/upstream-publish blockers recorded.
- Branch: `ai/session-menu-active-tasks`.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-session-menu-active-tasks`.
- Parent cleanup will be follow-up commits only; do not rewrite branch history.
- Upstream cleanup must minimize `upstream/opencode` changes before parent integration.
- Manual/live proof remains separate from this cleanup plan unless explicitly added later.

## Scope

Clean up the existing branch after the sub-agent/task truth fix without taking over separate live task-progress parity work and without rewriting prior branch commits.

Keep these branch outcomes:

1. Sub-agent/task truth binding fix as one coherent item.
2. Active child task visibility.
3. Child-session navigation surfaces from task UI through reusable control contracts.
4. Stale Bun sidecar workspace repair.
5. Expanded test coverage.
6. Updated docs/plans, after stale wording is corrected.

Do not implement broad product redesign, Zellij parity work, provider/account UX, dynamic sidecar negotiation, or order/title/agent/count/parent-only child matching.

## User Decisions Recorded

- Approved cleanup of failed-attempt leftovers and unnecessary code knots from the sub-agent truth work.
- Approved keeping active task visibility, task UI navigation surfaces, stale Bun sidecar repair, tests, and docs as branch outcomes.
- Approved documenting DebugHost child-session navigation as a known janky/unsafe proof path that needs later higher-level work.
- Approved minimizing upstream OpenCode changes as a product requirement.
- Approved follow-up commits instead of history rewriting.
- Approved analyzing speculative task-origin parser aliases during cleanup implementation and removing them if they are not needed.

## Cleanup Work Items

### 1. Remove failed-attempt leftovers from old child-session menu work

Intent:

- Remove dead or misleading remnants from the superseded `Active child tasks` / child-session-menu attempt.
- Preserve public compatibility where needed.

Known candidates:

- `OpenCodeControlViewModel` still has menu-era state such as `VisibleChildSessions`, `ShowChildSessions`, child-session overflow text, and `MaxVisibleChildSessionsInMenu`, while current XAML no longer binds the old child-session menu section.
- `OpenCodeFeatureToggles.ShowChildSessions` remains public. Cleanup must decide and implement one coherent semantic:
  - preferred: preserve the public toggle and make it gate child-session navigation affordances from active task chips and transcript task details;
  - remove only dead internal visible-child-session menu projection.

Validation expectations:

- Focused control tests for toggle behavior, task-chip navigation, transcript `Open child session`, and fail-closed non-navigation.

### 2. Minimize upstream OpenCode changes

Intent:

- Keep upstream changes as small as possible while preserving exact running task child metadata.

Required upstream behavior to keep:

- Register or ensure the parent tool row before local tool execution can call `ctx.metadata(...)`.
- Call that registration before `item.execute(args, ctx)`.
- Persist exact child-session `metadata.taskOrigin` on task child-session create/reuse.
- Preserve the existing task metadata publish path used by running parent task rows.

Diagnostic upstream behavior to remove or sharply reduce:

- Task-specific `taskMetadataTrace` schema and most `StreamDiagnostics.recordTaskMetadata(...)` call sites are diagnostic-only and should not become durable upstream maintenance burden unless a final proof need remains.
- Prefer retaining only the existing generic stream diagnostics pipeline, not a long-lived task-specific OpenCode diagnostic schema.
- If a temporary proof trace is still needed, keep only the narrowest redacted events for one proof cycle: register-before-execute, child-origin persisted, metadata update applied/missed.

Validation expectations:

- Upstream typecheck/tests if available.
- OCA focused runtime exact-origin tests after the submodule gitlink changes.
- Current-RID custom sidecar proof remains required before runtime release claims.

### 3. Simplify parent Task Truth diagnostics after upstream minimization

Intent:

- Keep DebugHost Task Truth as a repo-local diagnostic for joins/drop reasons.
- Remove parent-side parser/DTO/test surface that exists only to expose upstream task trace fields if upstream trace is removed.

Keep:

- Current-state task source rows, capability child rows, lifecycle candidates, projection decisions, view projection, join matrix, drop reasons, and OCA transition log if still useful.
- Redaction defaults: no prompts, outputs, paths, raw ids, provider/model/account values, tool inputs, secrets, headers, raw payloads, or token-map serialization.

Clean:

- Unused `PassToken` in `OpenCodeTaskTruthDiagnosticCaptureContext`, unless implementation finds a real consumer.
- `PublishedSessionBoundTaskGeneration` if it remains a duplicate of `controlSyncSequence` rather than a real independent generation.
- Task Truth HTTP `historyLimit` mismatch: endpoint request parses `historyLimit`, but capture currently uses fixed `300`; either thread the request value through or document/fix fixed behavior.
- Tests that assert now-removed upstream task trace events.

Validation expectations:

- DebugHost Task Truth focused tests.
- Redaction tests after DTO changes.

### 4. Track DebugHost child-session navigation as known debt

Intent:

- Do not change DebugHost navigation behavior in this cleanup unless needed for documentation or tests.
- Ensure the issue is not lost.

Current finding:

- DebugHost one-control navigation is a reset/restart proof path. Navigating to a child session calls reset/start on the same control, which can dispose the active runtime/sidecar lease and interrupt live parent/child work. Back repeats the same destructive attach path and has fragile stack behavior around failures.

Document later-work requirement:

- Reusable `OpenCodeControl.SessionNavigationRequested` remains correct and should be kept.
- DebugHost Back/current one-control navigation is not product-quality live subagent navigation.
- Later fix should choose explicitly between gating while busy, relabeling as destructive attach/switch, or using host-owned panes/controls like Zellij rather than switching the only live control.

Docs likely needing updates:

- `docs/architecture/current-state.md` DebugHost wording.
- `docs/architecture/product-boundary.md` DebugHost proof wording.
- Active plan ledger wording if it implies this path is complete live navigation.

### 5. Keep live metadata catch-up, but document its boundary

Intent:

- Do not remove runtime catch-up that adopts authoritative state metadata from route refresh into a pending live task row.
- Clarify that this is child-session identity repair, not the full live task-progress parity feature.

Relationship to separate live task-progress work:

- This catch-up helps task rows become deterministically bound/navigable when metadata arrives late or via route refresh.
- It does not by itself implement CLI-parity visual live subagent progress lines. A separate agent may still consume task progress/todo/activity snapshots to update visuals.

Validation expectations:

- Runtime tests for late metadata adoption and fail-closed mismatches.

### 6. Analyze speculative parser aliases and remove unneeded ones

Intent:

- During implementation, inspect task-origin parser aliases and tests to determine whether they are needed for current upstream output or only speculative compatibility.

Current question:

- Runtime parser accepts multiple task-origin shapes beyond the upstream fix's produced `metadata.taskOrigin` fields, such as alternate casing and nested `task.origin` / `task.source` shapes.
- If no current upstream route, test, or documented compatibility requirement needs these aliases, remove the speculative shapes and keep only produced/required names.

Decision rule:

- Keep compatibility only when there is concrete current upstream/source/test evidence or a durable contract reason.
- Remove speculative aliases that were added only for maybe-future shapes.
- Preserve required `sessionId` / `sessionID` compatibility for parent task part state metadata unless implementation proof shows one can safely go.

Validation expectations:

- Runtime parser tests should prove exact produced `taskOrigin` shape, child id match, parent match, background fail-closed, malformed/missing fields fail-closed, and legacy `/children` source fields remain non-authoritative.

### 7. Tighten stale docs/current-state wording

Intent:

- Make docs reflect current branch truth without preserving stale “next action” or “no fix implemented” language.

Known candidates:

- `plans/2026-06-10-session-menu-active-child-tasks-investigation.md` header still says no upstream fix has been implemented, while later ledger entries and current code say Options 1 and 2 are implemented.
- `docs/architecture/current-state.md` includes too much historical bug narrative for a current-state file; compress to current truth plus remaining blockers.
- `docs/playbooks/debug-host-live-diagnostics.md` may need adjustment if upstream task trace is removed or narrowed.
- `docs/architecture/task-metadata-fix-golden-plan.md` should remain as a plan/proof record but should not imply removed diagnostics are still present after cleanup.

Validation expectations:

- Docs-only checks: `git diff --check`, conflict-marker scan, and targeted stale wording scans.

## Major Clarifications Needed Before Implementation

None currently.

Parser-alias decision after implementation analysis: keep only the produced exact `metadata.taskOrigin` container with `parentSessionId`, `sourceMessageId`, `toolCallId`, `childSessionId`, and `background`; remove speculative `task_origin`, nested `task.origin` / `task.source`, alternate exact-origin field aliases, and `isBackground`. Retain unrelated existing route/session compatibility and parent task part `sessionId`/`sessionID` state-metadata compatibility.

## UI Affordance Precedent Note

- Trigger: Work Item 1 affects visibility of existing child-session navigation affordances.
- Decision: no new chrome, icons, rows, glyphs, control slots, or interaction model were added.
- Local precedent: keep the existing `Active tools` chip button and transcript-detail `Open child session` text button, with existing automation/help text and `child-session` navigation source.
- Rejected: reintroducing the separate `Active child tasks` menu section or inventing new navigation chrome.
- Validation: source/headless control tests cover toggle-off hidden affordances and existing navigable/fail-closed behavior; manual visual validation remains not run unless explicitly authorized.

## Validation Plan

Use the narrowest meaningful validation per cleanup slice, then broader validation before final handoff:

1. Control-focused tests for task navigation/toggle cleanup.
2. Runtime-focused tests for exact task-origin parsing and metadata catch-up.
3. DebugHost Task Truth tests after diagnostics simplification.
4. SidecarEnsure focused tests if stale Bun workspace code is touched; otherwise not applicable.
5. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` before final source handoff.
6. Upstream typecheck/tests if upstream cleanup touches TypeScript and tools are available; otherwise record exact blocker.
7. Current-RID custom sidecar rebuild/live provider proof remains a separate blocker unless explicitly included later.

## Manual Blocker And Bypass Ledger

- Upstream TypeScript validation may be blocked in this WSL agent environment if `bun` remains unavailable.
- Upstream submodule commit must be published/fetchable before parent integration closeout if the parent gitlink points at a new upstream commit.
- Current-RID custom sidecar artifact proof is not included in this plan unless explicitly added.
- Manual DebugHost GUI/provider proof is operator-owned unless explicitly authorized for an exact launch route.

## Done Ledger

- [x] Read-only cleanup investigation completed.
- [x] User approved the numbered cleanup items and follow-up-commit approach.
- [x] User approved creating this cleanup plan artifact before implementation.
- [x] Implement cleanup Work Item 1.
- [x] Implement cleanup Work Item 2.
- [x] Implement cleanup Work Item 3.
- [x] Document DebugHost navigation debt from Work Item 4.
- [x] Preserve and document live metadata catch-up boundary from Work Item 5.
- [x] Analyze and resolve parser aliases from Work Item 6.
- [x] Tighten stale docs/current-state wording from Work Item 7.
- [x] Run focused validation.
- [x] Run final source validation or record blockers.
- [x] Commit cleanup implementation handoff.
- [x] Reconcile stale docs/plan contradictions found by post-cleanup read-only review.

## Validation Ledger

- [passed] Parent `git diff --check`.
- [passed] Upstream `git diff --check HEAD~1..HEAD` in `upstream/opencode`.
- [passed] Parent changed-file conflict-marker scan excluding `upstream/opencode`: `git diff --name-only --diff-filter=ACM -z -- ':!upstream/opencode' | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"`.
- [passed] Upstream changed-file conflict-marker scan: `git diff --name-only --diff-filter=ACM -z HEAD~1..HEAD | xargs -0 -r rg -n "^(<<<<<<< .+|=======$|>>>>>>> .+)$"`.
- [passed] Control focused tests: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~NavigableActiveTaskChipRaisesChildSessionNavigation|FullyQualifiedName~FinishedTranscriptTaskDetailShowsOpenChildSessionAction|FullyQualifiedName~TranscriptTaskDetailWithoutDeterministicTargetOmitsOpenChildSessionAction|FullyQualifiedName~ShowChildSessionsToggleHidesTaskNavigationAffordancesWithoutDroppingBoundFacts" -m:1` (5/5). First run exposed a transcript navigation regression; rerun passed after gating deterministic bound-task targets only on `ShowChildSessions`.
- [passed] Runtime focused tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RunningTaskToolStateMetadata|FullyQualifiedName~RunningTaskToolWithoutMetadata|FullyQualifiedName~RouteRefreshTaskMetadata|FullyQualifiedName~ProviderOnlyLiveTaskPart|FullyQualifiedName~BackgroundTaskMetadata|FullyQualifiedName~TaskToolStateMetadata" -m:1` (13/13).
- [passed] DebugHost Task Truth tests: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DebugHostTaskTruthDiagnosticsTests" -m:1` (8/8).
- [passed] Zellij touched background-task gate test: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~AllActiveSubagentPanelsDoNotOpenFromBackgroundTaskMetadataFallback" -m:1` (1/1).
- [blocked] Upstream TypeScript validation: `bun typecheck` failed before running because `/bin/bash: line 1: bun: command not found`.
- [passed] Parent cleanup implementation commit `8e9dd662be96014f382a707e395f5cf05af7d029` records gitlink `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f`; `git rev-parse HEAD:upstream/opencode` and `git -C upstream/opencode rev-parse HEAD` both returned that SHA.
- [passed] Fast solution suite after the parent gitlink commit: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (1347/1347), including `SidecarGitlinkMatchesResolverExpectedCommit`.
- [passed] Docs-only hygiene for the final stale-doc reconciliation update: `git diff --check`, Markdown conflict-marker scan, and targeted stale-wording scan.
