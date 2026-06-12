# Session Menu Active Child Tasks Investigation

## Status

- Phase: Options 1 and 2 from the golden plan are implemented in the local upstream source, the temporary upstream task-metadata trace has been removed during cleanup, and the follow-up source/docs cleanup is committed on this branch; no fallback matching is approved and Option 3 exact pending replay remains unimplemented unless rebuilt-current-RID proof shows an exact-id miss remains
- Last updated: 2026-06-11
- Current confidence: high source/test confidence that register-before-local-execute plus exact child `taskOrigin` persistence fixes the proven silent-drop path; current-RID sidecar rebuild/live provider proof remains pending; OCA continues to fail closed when authoritative task metadata is absent
- Next action: operator branch testing, then normal integration closeout. Before parent integration, publish/fetchability of upstream commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` must be proven; current-RID sidecar and manual/provider proof remain separate blockers before runtime/release success claims. No order/title/agent/count/parent-only/`/children` source-id-first fallback is approved.
- Implementation: commit `599d55c` exists on `ai/session-menu-active-tasks` but should not be merged as-is; corrective commit `530621c` removes the duplicate visible `Active child tasks` section, makes deterministic active `task` chips navigable from `Active tools`, and adds transcript `Open child session` actions for deterministic task details, but live manual validation shows those deterministic targets are not resolving for real running subagent tasks

## Goal

Investigate why the session menu at the top of a pane continues to show child tasks after their output has already been rendered, then correct the UX so active task/tool indicators provide child-session navigation without duplicating a separate active-child list or removing required session navigation.

## User Request Interpretation

- "Session menu at the top of the pane" likely refers to the current pane/header session or todo/task menu in the Zellij SampleHost chrome.
- "Like child tasks" is interpreted as OpenCode child task/tool-call entries shown for the parent pane/session.
- Desired behavior after manual feedback: avoid duplicate active task lists, but keep child-session navigation available from the active task/tool affordance and from expanded transcript task details.
- Initial 2026-06-10 turn was investigation/planning only; the later active-child-task menu implementation was committed as `599d55c` but is now superseded by this corrective plan after manual feedback.

## Scope

- Current implemented scope, after the upstream truth discovery, is the narrow runtime/parser state-metadata slice plus this review-fix cleanup of stale unused `/children` lifecycle inference helpers.
- The original menu/navigation investigation scope below is historical context for this plan's earlier lanes.
- Inspect source, tests, docs, and existing plans relevant to the pane-top menu and child task projection.
- Identify the current data source for menu entries, active/completed task status semantics, and where clearing/filtering should happen.
- Record the corrective plan after manual UI feedback: do not keep a duplicate `Active child tasks` menu section; make task tool affordances navigable when a child session is known and add explicit transcript task navigation.
- Record nuances, risks, validation evidence, and ledgers.
- Keep this plan current with findings and implementation state.

## Out Of Scope

- For this review-fix lane: new product behavior beyond dead-code helper removal, new visible UI/sample/control cleanup, live app launches, and runtime sidecar proof.
- For the future implementation: SampleHost/runtime sidecar/product-shell redesigns beyond the reusable-control/runtime task-binding cleanup.
- New icons, new shell chrome, SampleHost pane redesign, or duplicate active-child task lists.
- Runtime sidecar changes, forwarding/permissions scope, or new Zellij SampleHost product features.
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
- 2026-06-10: Implemented a separately named active child-task menu projection in `OpenCodeControlViewModel`, bound the session flyout to it with the approved `Active child tasks` wording, and preserved cumulative public child-session outputs.
- 2026-06-10: Added focused control tests for active/completed/error/raw child-session semantics, cumulative compatibility, transition clearing without capability changes, active-only overflow, and navigation source preservation.
- 2026-06-10: Updated control-contract/current-state docs for active-only menu semantics.
- 2026-06-10: Focused validation `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SessionMenu"` failed once on a child-session ordering assertion, the assertion was narrowed to ordered set compatibility, and the rerun passed 8/8 tests.
- 2026-06-10: Review follow-up fixed active menu sync to consume the same normalized/fail-closed session-bound task snapshot that backs public `SessionBoundTasks`, so ambiguous multiple-child task keys produce no menu/public entries and duplicate same-child lifecycle rows produce one menu/public entry.
- 2026-06-10: Focused validation after the normalized active-menu fix passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SessionMenu"` (Passed: 10, Failed: 0, Skipped: 0).
- 2026-06-10: Implementation was committed as `599d55c` (`fix: show active child tasks in session menu`), then manual UI feedback showed the design removed/replaced the clickable child-session navigation affordance the user still needs.
- 2026-06-10: Corrective direction agreed in conversation: avoid separate duplicate active task and tool lists; make task tools clickable when they map to child sessions; add an explicit `Open child session` action in expanded transcript task details.
- 2026-06-10: Ran corrective max-confidence review with four read-only `investigate` lanes and reconciled the plan so the superseded `Active child tasks` section cannot be mistaken for the next implementation plan.
- 2026-06-10: Corrective implementation authorized; removed the duplicate visible/named `Active child tasks` flyout section, kept `Active tools` as the single active status surface, and added deterministic session-bound task navigation to active `task` chips only.
- 2026-06-10: Added transcript task-detail `Open child session` action via post-render session-bound target decoration so late target arrival/removal and render-cache reuse update existing rendered tool details without requiring message text changes.
- 2026-06-10: Updated control-contract/current-state docs away from separate active-child menu semantics toward `Active tools` chip navigation plus transcript detail actions.
- 2026-06-10: Focused validation first used an over-narrow class-name filter that matched no tests, then a corrective focused run failed once on session replacement without `ResetAsync`; the test was corrected to use the control reset path before reassignment.
- 2026-06-10: Focused corrective validation passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ActiveTaskChip|FullyQualifiedName~SessionMenuDoesNotRenderDuplicate|FullyQualifiedName~NavigableActiveTaskChip|FullyQualifiedName~TranscriptTaskDetail"` (Passed: 12, Failed: 0, Skipped: 0).
- 2026-06-10: Remaining focused validation passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ActiveToolsRemainSingleSurface|FullyQualifiedName~NonTaskActiveToolChip|FullyQualifiedName~LateChildSessionTargetArrival|FullyQualifiedName~ChildSessionsChangedPublishes"` (Passed: 5, Failed: 0, Skipped: 0) and `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows"` (Passed: 1, Failed: 0, Skipped: 0).
- 2026-06-10: Handoff commit `530621c` (`fix: navigate from active task tools`) created after focused validation and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed.
- 2026-06-10: User manually ran the task worktree branch and reported active `task Running` chips are still not clickable and expanded transcript task details still do not show `Open child session`.
- 2026-06-10: Source-level advice concluded this means live `ToolActivities` / transcript task rows exist, but the deterministic `SessionBoundTasks` navigation target is not being produced or joined for real runtime data.
- 2026-06-10: Deep investigation synthesis recorded below: candidate truth sources, protocol/timing model, failure theory tree, redacted diagnostics schema, drop-reason ladder, capture point map, operator runbook, and proof strategy for a future diagnostics-only implementation.
- 2026-06-10: Explicit max-confidence review of the diagnostics plan ran five read-only `investigate` lanes and added stronger requirements for sidecar provenance, append-only transition logs, orphan/unkeyed join rows, stricter redaction, concrete future endpoint/action names, task-worktree launch freshness, and validation invariants.
- 2026-06-10: Implemented the diagnostics-only task-truth slice in the existing task worktree: purpose-built sanitized task-truth DTOs, pass-scoped opaque token map retained by DebugHost, DebugHost `GET /debug/task-truth/latest` and `/debug/task-truth/export`, and the Debug Log `Copy Task Truth JSON` action. The capture is current-state/passive and does not trigger `/children` refresh or change product navigation/session behavior.
- 2026-06-10: Added source/headless tests for endpoint token/GET/no-store behavior, separation from general diagnostics, redaction canaries, token stability, button placement/accessibility text, and representative accepted/drop/orphan/fallback join rows. Focused validation passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~TaskTruth|FullyQualifiedName~MainWindowUsesSideBySideDebugHostLayoutWithAccessibleControls|FullyQualifiedName~DiagnosticsServerFallsBackFromOccupiedConfiguredPortAndWritesLocator"` (Passed: 6, Failed: 0, Skipped: 0).
- 2026-06-10: Review-fix validation first failed with `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~TaskTruth"` because the enabled-button assertion inspected an unshown window through visual descendants. After correcting the test to use `FindControl`, the focused rerun passed with the same command (Passed: 7, Failed: 0, Skipped: 0). No DebugHost full-project 78/78 validation has been rerun in this corrective lane.
- 2026-06-10: Review-fix hygiene passed: `git diff --check`; conflict scan `git diff --name-only --diff-filter=U` returned no paths.
- 2026-06-10: Updated `docs/playbooks/debug-host-live-diagnostics.md` and `docs/architecture/current-state.md` for the task-truth endpoints/action, no-text defaults, diagnostics-HTTP-gated copy action, bounded row collections, task-worktree freshness check, and T0-T6 operator runbook.
- 2026-06-10: Final required diagnostics review fixes preserved full current-state active-chip/transcript-detail counts in watermarks under small `historyLimit`, added focused coverage for those full watermarks, narrowed plan validation wording to future acceptance/current limitations, and redacted task-truth HTTP/copy exception text to generic failure messages. Focused validation passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~TaskTruth"` (Passed: 8, Failed: 0, Skipped: 0). Hygiene passed: `git diff --check`.
- 2026-06-10: Follow-up implementation lane scoped to SidecarEnsure tooling hardening after the operator-run `debug-windows.cmd` failed in a reused Windows-local Bun workspace because Vite's `dist/client/client.mjs` was missing under `node_modules/.bun`.
- 2026-06-10: Implemented the minimal current-RID repair path: reused Windows-local copied Bun workspaces now retry once only after install/build failure by logging stale/corrupt workspace suspicion, deleting/recreating the copied workspace through the existing copy path, rerunning install/build once, and adding clear failure context if the retry also fails. Fresh workspaces are not retried and global Bun caches are untouched.
- 2026-06-10: Added focused Runtime.Tests coverage for refresh-and-retry success on corrupt/stale reused workspace, one-refresh failure stop with clear message, and no retry for fresh workspace failure. The operator should retry `debug-windows.cmd` after this hardening lands; no GUI/Windows launcher proof is claimed in this lane.
- 2026-06-10: SidecarEnsure hardening validation passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureWindowsBunWorkspace"` (Passed: 3, Failed: 0, Skipped: 0), `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests"` (Passed: 46, Failed: 0, Skipped: 0), and `git diff --check`.
- 2026-06-10: Operator reran DebugHost successfully after SidecarEnsure hardening and captured task-truth snapshots at T0, T2, and T5 under `C:\Users\operator\Documents\diag\`. T4/T6 files were absent, but T2 was effectively the bug-moment capture because task details were already expanded and lacked `Open child session`.
- 2026-06-10: Read-only analysis of T0/T2/T5 showed the exact failure shape: parent `task` tool parts exist with valid message/tool-call ids and child sessions exist with valid parent session id, but no child session row carries `sourceMessageId` or `sourceToolCallId`; therefore no `ChildTaskLifecycles`, no `SessionBoundTasks`, no clickable task chips, and no transcript `Open child session` action are produced.
- 2026-06-10: Read-only query of `GET /debug/diagnostic-windows/latest` through Windows `curl.exe` confirmed the diagnostics-capable custom dev sidecar was active, but retained upstream details overflowed (`eventLossTree` classified as `insufficient/retention-overflow`, `droppedEventCount` about 97266), so the retained window did not prove whether upstream omitted task metadata or OCA failed to parse/merge it.
- 2026-06-10: Upstream OpenCode source investigation determined the authoritative task-to-child binding is carried by the parent `task` tool part's state metadata, specifically `part.state.metadata.sessionId`; `/children` rows are child membership/enrichment/bootstrap data and are not authoritative for source message/tool-call binding.
- 2026-06-10: Ran a compact deep-dive review with four read-only lenses: runtime/parser impact, controls/sample impact, diagnostics/tests/docs impact, and architecture/product-boundary impact. Synthesis is recorded below without raw transcripts or raw diagnostic payloads.
- 2026-06-10: Ran a formal max-confidence planning review with five repo-only read-only lanes and no subagent questions: runtime/parser, controls/sample, diagnostics/tests/docs, contracts/boundary, and sequencing/risk. Synthesis tightened the implementation sequence, fallback policy, parent-metadata rule, stale scope wording, test matrix, and docs requirements.
- 2026-06-10: Began the authorized implementation lane inside the existing task worktree only; no new branch/worktree, staging, commit, push, merge, or cleanup was performed.
- 2026-06-10: Implemented the narrow runtime parser/lifecycle slice: task metadata detail extraction is state-metadata-first for `task` tools, `state.metadata.sessionId`/`sessionID` binds child sessions with active parent context when parent metadata is absent, present parent metadata is validated against the active parent, top-level task metadata remains legacy fallback when state metadata has no child id, and `/children` source ids no longer create lifecycle truth by themselves.
- 2026-06-10: Added/updated focused Runtime.Tests coverage for state metadata before `/children`, `sessionID` compatibility, active parent context, matching/mismatched parent metadata, state-over-top-level conflict precedence, top-level legacy fallback, `/children` no-source-authority behavior, and `/children` child-id enrichment without overwriting source message/tool-call identity.
- 2026-06-10: Updated `docs/architecture/current-state.md` and `docs/reference/control-contract.md` for implemented state-metadata-first runtime behavior while preserving the manual/current-RID proof caveat.
- 2026-06-10: Focused implementation validation passed, including the rerun after child-row lifecycle enrichment assertions: `DOTNET_CLI_HOME="$PWD/artifacts/dotnet-home" DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --no-restore --filter "FullyQualifiedName~RunningTaskToolStateMetadata|FullyQualifiedName~RunningTaskToolTopLevelMetadata|FullyQualifiedName~RunningTaskToolWithoutMetadataDoesNotInfer|FullyQualifiedName~SessionDiffRefreshesMessagesWhenStateMetadata|FullyQualifiedName~ChildRowsEnrichStateMetadata|FullyQualifiedName~RunningTaskToolMetadataWithMismatchedParent|FullyQualifiedName~TaskToolStateMetadataBackgroundAndSelfParent|FullyQualifiedName~BackgroundTaskMetadataBlocksLifecycleInferenceFromChildReference"` (Passed: 11, Failed: 0, Skipped: 0). Hygiene passed: `git diff --check`.
- 2026-06-10: Review-fix removed the now-unused old `/children` lifecycle inference helper block (`TryInferTaskToolChildLifecycle`, `IsDeterministicTaskToolChildReference`, and `IsTaskToolMetadataCompatibleWithChild`) while preserving active metadata extraction/enrichment helpers. Focused runtime validation reran with the same metadata filter and passed (Passed: 11, Failed: 0, Skipped: 0). Hygiene passed: `git diff --check`.
- 2026-06-10: Operator reran the updated worktree and observed mixed live metadata in expanded task rows: one running `task` row had OpenCode task metadata with `parentSessionId` and `sessionId` and showed `Open child session`, while another running `task` row in the same visible area had only provider metadata such as `openai.itemId` and no `sessionId`. Current interpretation: the implemented deterministic binding is not first-task-only; it applies to every task tool part once that part carries `state.metadata.sessionId`/`sessionID`. Rows that only have provider metadata are not safely navigable yet and should fail closed rather than guessing by order, parent, title, agent, or count.
- 2026-06-10: Implemented the narrow route-refresh catch-up fix for the documented timing gap: a pending live provider-only same-message/same-part/same-call `task` tool part no longer shadows a refreshed route `task` part that carries authoritative `state.metadata.sessionId`/`sessionID`; the fix remains metadata-authority-only and does not infer from `/children`, provider ids, row order, title, agent, parent-only membership, or counts.
- 2026-06-10: Added focused Runtime.Tests regression coverage for two provider-only live `task` parts followed by a `session.diff`/`session.messages` route refresh where the same task parts carry lower-case `sessionId` and upper-case `sessionID`; the assertions prove exact parent/message/tool/child source tuples in `ChildTaskLifecycles` and compatible `Capabilities.ChildSessions` output for control `SessionBoundTasks` projection.
- 2026-06-10: Route-refresh focused validation passed: `DOTNET_CLI_HOME="$PWD/artifacts/dotnet-home" DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --no-restore --filter "FullyQualifiedName~RunningTaskToolStateMetadata|FullyQualifiedName~RunningTaskToolTopLevelMetadata|FullyQualifiedName~RunningTaskToolWithoutMetadataDoesNotInfer|FullyQualifiedName~SessionDiffRefreshesMessagesWhenStateMetadata|FullyQualifiedName~RouteRefreshTaskMetadataSupersedesPendingProviderOnlyLiveTaskParts|FullyQualifiedName~ChildRowsEnrichStateMetadata|FullyQualifiedName~RunningTaskToolMetadataWithMismatchedParent|FullyQualifiedName~TaskToolStateMetadataBackgroundAndSelfParent|FullyQualifiedName~BackgroundTaskMetadataBlocksLifecycleInferenceFromChildReference"` (Passed: 12, Failed: 0, Skipped: 0). Hygiene passed: `git diff --check`.
- 2026-06-10: Review correction tightened the route-refresh implementation: route-richer task metadata no longer clears pending live part ids in `ClearCaughtUpPendingLiveState`; instead the merge path adopts only parent/self-consistent authoritative task metadata/details into the pending live `task` tool part while preserving newer live status/title/output/error/input/display facts until the route truly catches up.
- 2026-06-10: Added focused Runtime.Tests regression coverage for stale route metadata racing a newer pending live terminal provider-only task part, and for mismatched-parent/self route metadata not clearing pending live state or creating child lifecycle/source tuples.
- 2026-06-10: Corrected route-refresh focused validation passed: `DOTNET_CLI_HOME="$PWD/artifacts/dotnet-home" DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --no-restore --filter "FullyQualifiedName~RunningTaskToolStateMetadata|FullyQualifiedName~RunningTaskToolTopLevelMetadata|FullyQualifiedName~RunningTaskToolWithoutMetadataDoesNotInfer|FullyQualifiedName~SessionDiffRefreshesMessagesWhenStateMetadata|FullyQualifiedName~RouteRefreshTaskMetadata|FullyQualifiedName~RouteRefreshMismatchedOrSelfTaskMetadata|FullyQualifiedName~ChildRowsEnrichStateMetadata|FullyQualifiedName~RunningTaskToolMetadataWithMismatchedParent|FullyQualifiedName~TaskToolStateMetadataBackgroundAndSelfParent|FullyQualifiedName~BackgroundTaskMetadataBlocksLifecycleInferenceFromChildReference"` (Passed: 14, Failed: 0, Skipped: 0). Hygiene passed: `git diff --check`; conflict scan `git diff --name-only --diff-filter=U` returned no paths.
- 2026-06-10: After renaming the provider-only route-refresh test away from broad "supersedes" wording, reran `DOTNET_CLI_HOME="$PWD/artifacts/dotnet-home" DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --no-restore --filter "FullyQualifiedName~RouteRefreshTaskMetadata|FullyQualifiedName~RouteRefreshMismatchedOrSelfTaskMetadata"` (Passed: 3, Failed: 0, Skipped: 0); hygiene rerun passed.
- 2026-06-11: Added bounded redacted task metadata transition metrics to Task Truth after live proof showed current-state rows could not answer whether missing running-task metadata arrived late, was dropped, or only appeared after completion. The runtime now records task metadata transitions from live `message.part.updated`, route `session.messages`, and route-refresh metadata adoption; Task Truth exposes them as `transitionLog` with opaque tokens, source/action/status, metadata-presence booleans, authoritative-child presence, child/parent tokens, and terminal reasons. The diagnostic export remains passive/no-text/no-raw-payload and does not trigger refresh or repair.
- 2026-06-11: Added the missing live repair trigger for the same deterministic data path: when a running/pending live `task` tool part arrives without authoritative task metadata, the runtime queues the existing child-lifecycle reconcile plan so route `session.messages` and `/children` can supply authoritative metadata while the task is still running if upstream has already persisted it. This repair still does not infer from provider ids, `/children`, order, title, agent, parent-only membership, or counts.
- 2026-06-11: Metrics/fix validation passed: focused runtime transition/repair tests `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ProviderOnlyLiveTaskPartQueues|FullyQualifiedName~RouteRefreshTaskMetadata|FullyQualifiedName~RouteRefreshMismatched" -m:1` (Passed: 4, Failed: 0, Skipped: 0), focused DebugHost task-truth tests `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~TaskTruth" -m:1` (Passed: 8, Failed: 0, Skipped: 0), fast suite `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (Passed: 1345, Failed: 0), `git diff --check`, conflict scan, and stale transition-log wording scan. An earlier fast-suite attempt before the repair trigger timed out at 120 seconds while already through Core/Runtime/Controls/DebugHost; the rerun with a longer timeout passed.
- 2026-06-11: Operator live capture after the repair/transition-log lane showed route repair firing while tasks were still running and two of three concurrent running task rows bound/clickable. The remaining broken row repeatedly had provider/top-level metadata present but no `state.metadata.sessionId`/`sessionID`, no authoritative child id, and an orphan child session under the same parent, proving the remaining gap is not a control render/update problem and not a missed route refresh when upstream route/SSE data still lacks authoritative task metadata for that row.
- 2026-06-11: Online/source review of upstream OpenCode `v1.17.0` through `v1.17.3` found no release-note claim for task child-session metadata timing. `v1.17.3` `packages/opencode/src/tool/task.ts` still creates metadata with `parentSessionId`/`sessionId` and calls `ctx.metadata(...)` before child prompt execution, `packages/opencode/src/session/prompt.ts` still writes that value into the parent task part state and preserves it on cancellation/error/completion, and upstream tests still assert running `task`/subtask rows have `tool.state.metadata.sessionId`. The visible UI/App code still primarily links from `state.metadata.sessionId`, with App-local best-effort fallback outside OCA's approved authority model. Conclusion: upgrading to official 1.17.x alone is not evidence of a fix for rows where upstream omits authoritative metadata while running.
- 2026-06-11: Read-only upstream source trace found a concrete silent-drop candidate in the normal model-generated tool path: `TaskTool.execute` calls `ctx.metadata(...)`, `SessionTools.resolve` implements that by calling `processor.updateToolCall(toolCallId, ...)`, and `SessionProcessor.updateToolCall` returns `undefined` without publishing a part update if `ctx.toolcalls[toolCallId]` has not yet been registered by `ensureToolCall`. This exactly matches the observed provider/top-level-metadata-only shape when the later `tool-call` update records provider metadata but has no preserved task `state.metadata.sessionId`. This is high-confidence source evidence, but exact live-row causality still requires targeted upstream/custom-sidecar diagnostics.
- 2026-06-11: Implemented the targeted upstream/custom-sidecar diagnostic trace in local upstream commit `ca0710c44bcf49fa1562d040c48d03f04d4ccdf1`: stream diagnostics now record bounded redacted task metadata events for `TaskTool.execute` publish attempts/completions, `SessionTools.resolve` `ctx.metadata` update result, `SessionProcessor.updateToolCall` miss/success, `ensureToolCall` created/existing, and provider `tool-call` running updates with state-metadata/provider-metadata booleans. The parent runtime expected fork commit and SidecarEnsure expected source commit now point at that gitlink.
- 2026-06-11: Extended DebugHost Task Truth to fetch the sidecar `/debug/stream-diagnostics` route during capture and include a bounded redacted `upstreamTaskMetadataTrace` section with Task Truth pass-scoped opaque tokens, proof-oriented terminal reasons, overflow limitations, and no prompts, raw ids, metadata values, provider/model/account values, paths, payloads, or tool input/output text.
- 2026-06-11: Focused DebugHost Task Truth validation passed after the upstream trace implementation: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --no-restore --filter "FullyQualifiedName~TaskTruth" -m:1` (Passed: 9, Failed: 0, Skipped: 0). `git diff --check` and submodule `git diff --check` passed before the upstream commit. Upstream TypeScript validation is blocked in this WSL agent environment because `bun` is not installed.
- 2026-06-11: Performed a direct read-only upstream-versus-customization source comparison after the live proof. Official/local OpenCode `v1.16.2` source base `76c631d198f9ff620e15468e45f3457d50481b57`, official `sst/opencode` `v1.17.3`, and current official upstream `dev` all contain the same lossy path: `TaskTool.execute` calls `ctx.metadata(...)`, `SessionTools.resolve` maps that to `SessionProcessor.updateToolCall(...)`, `updateToolCall(...)` returns `undefined` if `ensureToolCall(...)` has not registered the row, and later `tool-call` running updates do not replay missed task metadata. The custom diff from `76c631d19` to `ca0710c44` adds diagnostic trace calls and stream instrumentation around the path; it does not introduce the core ordering/race. Conclusion: this is an OpenCode upstream source bug, not an OCA custom-modification bug. This was source-level proof only; no official upstream binary smoke test was run.
- 2026-06-11: Performed a direct docs-only proper-fix analysis without subagents and without implementing any fix. The recommended near-term upstream shape is to register/ensure the parent tool call before local tool execution can call `ctx.metadata(...)`, because `SessionTools.resolve(...)` has the exact AI SDK `toolCallId` and tool name before `item.execute(...)`. The recommended durable companion is to persist an exact task child-session origin tuple on child-session creation (`parentSessionId`, parent assistant message id, task `toolCallId`, child session id), making `/children` authoritative only when it carries that exact source tuple. Processor-scoped pending update replay remains an acceptable defensive reducer fix, AI SDK `experimental_onToolCallStart` is a possible but weaker lifecycle-hook option, and longer-term options are processor-owned tool execution plus first-class tool metadata/progress events. Rejected non-fixes remain `/children` order/title/agent/count/newest matching, parent-only matching, provider metadata matching, sleeps/retries, completed-only metadata, and UI-only clickable workarounds.
- 2026-06-11: Locked the user-approved golden plan in `docs/architecture/task-metadata-fix-golden-plan.md` without implementing it. The plan chooses Options 1 and 2 first, adds Option 3 only if validation still shows an exact-id out-of-order path, rejects Options 5 and 7 for this fork fix due to likely upstream rebase/maintenance cost, and requires DebugHost `Copy Task Truth JSON` diagnostics proving the expected sequence before claiming success.

## Live Task-Truth Capture Findings Before OpenCode CLI/Desktop Research

### Captures Reviewed

- `T0.txt`: baseline before prompt. No active session, no messages, no tool activities, no child sessions, no lifecycles, no session-bound tasks.
- `T2.txt`: running-task/bug-moment capture. This is equivalent to T4 for this run because task details were already expanded and the missing `Open child session` action was already visible.
- `T5.txt`: terminal-state capture after the parent resumed.
- `T4.txt` and `T6.txt`: not present in the operator's folder.
- `GET /debug/diagnostic-windows/latest`: queried read-only through Windows `curl.exe`; useful for sidecar provenance only, not raw child-task metadata, because retained upstream details overflowed.

### T2 Running-State Facts

- Host session state was `WaitingForTool`, busy/cancellable, with child-session and task-progress support enabled.
- `messageCount = 2`, `toolActivityCount = 3`, `capabilityChildSessionCount = 3`, `childTaskLifecycleCount = 0`, `publishedSessionBoundTaskCount = 0`, `activeChipCount = 3`, `transcriptTaskDetailCount = 3`.
- Three transcript `task` tool parts were `Running`; each had a valid redacted source message token and tool-call token.
- Three child sessions existed; each had a valid child session id and valid parent session id pointing to the active parent session.
- Every child session had `hasSourceMessageId = false` and `hasSourceToolCallId = false`, with terminal reason `capability.reference-missing-source-message`.
- The active chips were transcript-derived, not random status fallback, but each had `canOpenChildSession = false` and terminal reason `chip.task-no-session-bound-task`.
- The expanded transcript task details each had `canOpenChildSession = false` and terminal reason `decoration.no-session-bound-task`.
- The join matrix had task-key rows for the three tool calls and orphan-capability-child rows for the three child sessions; no row could join a tool invocation to a child session.

### T5 Terminal-State Facts

- Host session returned to `Ready`; active chips cleared as expected.
- Six task tool parts were now `Completed`, and six child sessions existed under the same parent session.
- `childTaskLifecycleCount` and `publishedSessionBoundTaskCount` remained `0`.
- All child sessions still lacked source message/tool-call ids and kept `capability.reference-missing-source-message`.
- Completed transcript task details still lacked `Open child session`, with `decoration.no-session-bound-task`.

### Deductions

- The UI layer is not the current root cause: task chips/details are non-clickable because no deterministic target exists in normalized control state.
- The control/runtime knows `child session -> parent session`.
- The control/runtime does not know `child session -> parent task tool invocation`.
- The missing deterministic binding is the source tuple `parentSessionId + sourceMessageId + sourceToolCallId + childSessionId`.
- With multiple simultaneous parent `task` tool calls and multiple child sessions under the same parent, joining by parent session alone would be unsafe and can open the wrong child session.
- The next root-cause split is upstream/raw, not UI: either OpenCode emits task metadata/source ids somewhere that OCA is not parsing/merging, or OpenCode's current child-session/session APIs do not expose that mapping and CLI/Desktop obtain it through a different local state path or inference.
- The retained diagnostic window confirmed the custom diagnostics sidecar was active (`dev-artifact`, `win-x64`, expected fork commit `b790269ffb4f201a38514865ce12a53e16271d56`, diagnostics enabled), but overflow prevented proving the raw metadata path from that window.

### Next Research Handoff: Do Not Reinvent The Mapping

- Investigate upstream OpenCode CLI task/subagent rendering and navigation paths first.
- Determine whether CLI has access to a direct mapping from task tool part to child session id, and if so where it comes from: tool part metadata, message part state, session store/database, in-memory task runner state, event payload, or `/children`/session APIs.
- Investigate OpenCode Desktop for the same mapping, especially whether it opens/navigates child agents from task tool rows and what data source it trusts.
- Compare CLI/Desktop source against OCA runtime parser expectations for metadata field names such as `sessionId`, `sessionID`, `parentSessionId`, `parentSessionID`, `messageId`/`messageID`, `callId`/`callID`, and source tool-call fields.
- Only after CLI/Desktop precedent is understood should OCA choose between parser/merge fix, upstream-side metadata fix, or a conservative deterministic inference rule.
- Do not implement a fallback that pairs N running tasks with N child sessions by order unless CLI/Desktop proves that ordering is a documented/authoritative invariant; parent-only membership is insufficient for safe navigation.

## Upstream Task Metadata Truth And Refactor Planning

This section records planning truth only. It does not implement product code, tests, samples, configs, or live validation.

### Canonical Mapping Truth

- OpenCode maps a parent `task` tool call to the child session it created through the parent task tool part metadata, specifically `part.state.metadata.sessionId`.
- The OCA source tuple should be: active parent session + parent message id + task tool call id + metadata child session id.
- `/children` rows provide child membership, enrichment, and bootstrap data; they are not authoritative for source message/tool-call binding and do not need to carry source message/tool ids.
- Do not use order-based matching, parent-only matching, title matching, or agent heuristics for durable child-session navigation.
- Parent identity can come from the active parent session/context. Parent metadata, when present, should be used for consistency validation rather than as the primary source of active parent identity.
- Planned compatibility read policy: prefer `state.metadata.sessionId` / `state.metadata.sessionID`; use top-level `part.metadata.sessionId` / `part.metadata.sessionID` only as a legacy fallback; if state metadata conflicts with top-level metadata, prefer state metadata.

### Deterministic CLI/Desktop/App Timing Model

This section records the follow-up investigation requested after the post-fix live observation where one running task row had `parentSessionId`/`sessionId` and another had only provider metadata such as `openai.itemId`. It is documentation only; it does not implement product code.

- Producer order in upstream OpenCode is deterministic but not single-payload-only:
  1. The parent assistant message may expose a pending/running `task` tool part before child-session metadata exists.
  2. `packages/opencode/src/tool/task.ts:120-168` creates or reuses the child session, builds metadata containing `parentSessionId` and `sessionId`, then calls `ctx.metadata({ title, metadata })` before starting the child prompt.
  3. `packages/opencode/src/session/tools.ts:53-66` writes that metadata to the parent running/pending tool part state.
  4. `packages/opencode/src/session/session.ts:678-686` publishes `SessionV1.Event.PartUpdated`; `packages/core/src/v1/session.ts:610-618` defines that event as `message.part.updated`.
  5. If a consumer misses the live event or attaches later, persisted `session.messages` can contain the richer part and act as bootstrap/catch-up.
- CLI TUI follows this live update path:
  - `packages/opencode/src/cli/cmd/tui/context/sync.tsx:332-351` reconciles `message.part.updated` into `store.part[messageID]` by part id.
  - `packages/opencode/src/cli/cmd/tui/routes/session/index.tsx:2229-2321` renders `Task`, reads `props.metadata.sessionId`, syncs child messages when a metadata-bound task card mounts, and navigates to that `sessionId` on click.
  - The TUI task component reads lowercase `sessionId` directly; it does not bind child sessions by parent-only membership, order, title, agent, or `/children` source ids.
- CLI `opencode run` interactive footer follows the same event model with a slightly broader compatibility read:
  - `packages/opencode/src/cli/cmd/run/subagent-data.ts:291-316` reads metadata from `part.state.metadata` first, falls back to top-level `part.metadata`, and accepts `sessionId` then `sessionID`.
  - `packages/opencode/src/cli/cmd/run/subagent-data.ts:779-787` creates/updates the subagent tab from parent-session `message.part.updated` events.
  - `packages/opencode/src/cli/cmd/run/stream.transport.ts:1146-1165` buffers events while booting/replaying or before a child is tracked, then drains buffered events once the task metadata creates the tab.
- Desktop delegates to App behavior; `packages/desktop/src/renderer/index.tsx` renders App's `AppInterface`.
- App/Desktop live update path:
  - `packages/app/src/context/server-sdk.tsx:62-94` coalesces and flushes `message.part.updated` events by directory/message/part.
  - `packages/app/src/context/global-sync/event-reducer.ts:226-250` reconciles the updated part into the reactive store.
  - `packages/ui/src/components/message-part.tsx:1372-1383` computes task links from `part().state?.metadata.sessionId`.
  - `packages/ui/src/components/message-part.tsx:1789-1818` renders task-card clickability from `props.metadata.sessionId`, with an App-local best-effort fallback helper only when metadata is absent.
  - `packages/app/src/pages/session/message-timeline.tsx:118-124` also uses parent task part `state.metadata.sessionId` to find the parent task description for a child-session page.
  - `packages/app/src/context/directory-sync.ts:300-346` stores `session.messages` route results as the catch-up/bootstrap path.
- Upstream clients therefore make existing visible task rows deterministic by accepting a later parent `message.part.updated` event or a later persisted message refresh that contains the same `state.metadata.sessionId`. They do not require the child id to be present in the first provider/tool-call update, and the primary path does not use `/children` as source-id authority.

### Proven Upstream Metadata Drop Bug

This section records the now-proven live bug. The short version is: OpenCode creates a child session for a `task` tool, tries to attach that child-session id to the parent task row, but sometimes does that before the parent tool row has been registered. `SessionProcessor.updateToolCall(...)` then returns `undefined`, the metadata update is dropped, and later provider `tool-call` updates leave the task row running with provider/top-level metadata but without authoritative `state.metadata.sessionId`. OCA then correctly fails closed because it has no safe task-row-to-child-session mapping.

The compact durable reference for this bug is `docs/architecture/task-metadata-drop-bug.md`; this plan keeps the historical execution ledger and duplicate evidence for handoff continuity.

#### Source-Level Failure Path

- Normal model-generated task tools use `packages/opencode/src/session/tools.ts:45-66` for `ctx.metadata(...)` rather than the direct subtask helper path in `packages/opencode/src/session/prompt.ts`.
- `ctx.metadata(...)` calls `input.processor.updateToolCall(options.toolCallId, ...)` and expects the processor to update the running/pending parent tool part with `state.metadata.sessionId`.
- `packages/opencode/src/session/processor.ts:177-198` implements `updateToolCall` by first reading `ctx.toolcalls[toolCallID]`. If the tool call has not yet been registered, `readToolCall` returns `undefined`, `updateToolCall` returns `undefined`, and no `Session.updatePart` / `message.part.updated` event is published.
- `packages/opencode/src/session/processor.ts:300-350` registers tool calls in `ensureToolCall(...)`, which is reached from provider stream events such as `tool-input-start`, `tool-input-end`, or `tool-call`.
- Therefore the race is: AI SDK starts executing the `task` tool and `TaskTool.execute` calls `ctx.metadata(...)` before the processor has registered the `toolCallId`; the task child-session metadata update is dropped. A later `tool-call` handler can still write top-level provider metadata (`part.metadata`) while `state.metadata.sessionId` remains absent.
- This source-level behavior is now proven by live DebugHost Task Truth captures `capture:23` and `capture:24`, not merely suspected.

#### Plain-English Bug Explanation

- OCA needs one authoritative fact to make a running task row clickable: "this specific parent task row opens this specific child session."
- OpenCode represents that fact as `state.metadata.sessionId` on the parent `task` tool part.
- In the broken cases, OpenCode creates the child session and has the right child-session id, but loses the attempt to attach that id to the task row.
- The task row later appears and receives provider metadata, but the authoritative child-session id is gone.
- OCA sees a running `task` row and sees orphan child sessions under the same parent, but it refuses to guess because there can be multiple concurrent tasks and multiple child sessions.
- Result: chips/details stay visible but non-clickable for those rows. This is correct fail-closed behavior in OCA, not a UI rendering bug.

#### Captures That Proved The Bug

- Capture `capture:23`, timestamp `2026-06-11T04:40:53.5613974+00:00`, showed three running task rows:
  - `toolCall:3` was bound and clickable through `childSession:4`.
  - `toolCall:5` was running but not clickable.
  - `toolCall:6` was running but not clickable.
  - `childSession:8` and `childSession:9` existed under the same parent but were orphan capability children with no source message/tool-call ids.
- Capture `capture:24`, timestamp `2026-06-11T04:41:18.3358301+00:00`, preserved the same failure shape over time:
  - `toolCall:3` remained bound and clickable.
  - `toolCall:5` and `toolCall:6` remained non-clickable.
  - route refreshes repeatedly observed top-level/provider metadata for those rows but no authoritative state metadata child id.
- Neither capture overflowed the upstream task metadata trace: `upstreamTaskMetadataTrace.droppedEventCount = 0`, `overflow = false`, so the decisive upstream events were retained.

#### Good Row Proof: `toolCall:3`

- OCA row: `toolCall:3` → `childSession:4`.
- Runtime lifecycle:
  - `lifecycle.accepted-explicit` for parent `session:7`, source `message:2`, source tool `toolCall:3`, child `childSession:4`.
- Control projection:
  - `control.published` for the same task key.
- View projection:
  - active chip `chip.target-found`.
  - transcript detail `decoration.target-set`.
- Upstream trace token stream for the matching successful upstream row (`upstreamToolCall:16`):
  1. `processor.ensureToolCall.created` before metadata publication, so the row existed.
  2. `task.metadata.publish.attempted` with `upstreamChildSession:18` present.
  3. `processor.updateToolCall.success` with `stateMetadataChildSessionPresent=true`.
  4. `task.metadata.update.applied`.
  5. `task.metadata.publish.completed`.
  6. later `processor.tool-call.running-update` still had `stateMetadataChildSessionPresent=true` and `topLevelProviderMetadataPresent=true`.
- Conclusion for the good row: when the task row exists before metadata publication, the current OCA parser/projection path works and makes the row clickable.

#### Broken Row Proof: `toolCall:5`

- OCA row: `toolCall:5` was visible/running but non-clickable.
- OCA current state:
  - no lifecycle candidate.
  - no `SessionBoundTask`.
  - active chip terminal reason `chip.task-no-session-bound-task`.
  - transcript detail terminal reason `decoration.no-session-bound-task`.
- OCA transition log repeatedly observed the same fact from both SSE and route refresh:
  - `stateMetadataPresent=false`.
  - `topLevelMetadataPresent=true` after the provider running update.
  - `stateMetadataChildSessionPresent=false`.
  - `authoritativeChildSessionPresent=false`.
  - terminal reason `task-metadata.present-without-authoritative-child`.
- Upstream trace token stream for the matching failed upstream row (`upstreamToolCall:19`):
  1. `task.metadata.publish.attempted` with `upstreamChildSession:20` present.
  2. `processor.updateToolCall.miss` with `updateMatched=false` and only one registered tool call at that moment.
  3. `task.metadata.update.no-registered-toolcall` for the same tool-call token, still with `upstreamChildSession:20` present.
  4. `task.metadata.publish.completed` even though the metadata update was not applied.
  5. later `processor.ensureToolCall.created` for the same token, proving the row was registered after the metadata miss.
  6. later `processor.tool-call.running-update` with `stateMetadataChildSessionPresent=false` and `topLevelProviderMetadataPresent=true`.
- Conclusion for `toolCall:5`: OpenCode had the child-session id, tried to attach it too early, dropped it, then later created/updated the row without the authoritative child id.

#### Broken Row Proof: `toolCall:6`

- OCA row: `toolCall:6` was visible/running but non-clickable.
- OCA current state:
  - no lifecycle candidate.
  - no `SessionBoundTask`.
  - active chip terminal reason `chip.task-no-session-bound-task`.
  - transcript detail terminal reason `decoration.no-session-bound-task`.
- OCA transition log repeatedly observed the same provider-only shape as `toolCall:5`:
  - `stateMetadataPresent=false`.
  - `topLevelMetadataPresent=true` after provider running update.
  - `stateMetadataChildSessionPresent=false`.
  - `authoritativeChildSessionPresent=false`.
  - terminal reason `task-metadata.present-without-authoritative-child`.
- Upstream trace token stream for the matching failed upstream row (`upstreamToolCall:21`):
  1. `task.metadata.publish.attempted` with `upstreamChildSession:22` present.
  2. `processor.updateToolCall.miss` with `updateMatched=false` and two registered tool calls at that moment.
  3. `task.metadata.update.no-registered-toolcall` for the same tool-call token, still with `upstreamChildSession:22` present.
  4. `task.metadata.publish.completed` even though the metadata update was not applied.
  5. later `processor.ensureToolCall.created` for the same token, proving the row was registered after the metadata miss.
  6. later `processor.tool-call.running-update` with `stateMetadataChildSessionPresent=false` and `topLevelProviderMetadataPresent=true`.
- Conclusion for `toolCall:6`: it independently reproduces the same upstream race, so this is not a one-off row/projection anomaly.

#### Why This Rules Out OCA UI/Projection As The Primary Bug

- The good row proves OCA can parse, publish, and render a navigable active task row from authoritative metadata in the same run, same parent message, same UI, and same capture.
- The bad rows never present authoritative `state.metadata.sessionId` in OCA's repeated SSE or route observations.
- OCA cannot safely map `toolCall:5` or `toolCall:6` to `childSession:8` or `childSession:9` without guessing, because both child sessions only say "I belong to parent `session:7`" and do not identify a source task row.
- Parent-only matching would be unsafe because there are multiple running task rows and multiple orphan child sessions under the same parent.
- The bug occurs before OCA receives data: upstream dropped the authoritative task metadata update.

#### What Is Proven Versus Not Proven

- Proven: the live non-clickable task rows are caused by upstream/custom-sidecar task metadata publication racing before tool-call registration and being dropped.
- Proven: OCA correctly fails closed when authoritative task metadata is absent.
- Proven: route refresh/repair is not enough when the upstream route state itself has no `state.metadata.sessionId`.
- Proven: this capture did not lose the decisive upstream diagnostic evidence to trace overflow.
- Proven by follow-up source comparison: official upstream OpenCode source already contains this lossy ordering; the OCA custom sidecar diff adds diagnostics around the path and does not introduce the core metadata-drop race.
- Not proven by this investigation: runtime frequency or provider-specific reproduction rate in an unmodified official OpenCode binary. The upstream classification is source-level proof, not an official-binary smoke test.
- Not proven until a future fix is tested: whether buffering/replaying missed metadata updates fully resolves all remaining live clickability cases, though it directly addresses the proven failure path.

#### Upstream Versus OCA Customization Source Comparison

- Official/local `v1.16.2` source base `76c631d198f9ff620e15468e45f3457d50481b57` already has the lossy path:
  - `packages/opencode/src/tool/task.ts:158-168` builds task metadata with `parentSessionId` and `sessionId`, then calls `ctx.metadata(...)` before child prompt execution.
  - `packages/opencode/src/session/tools.ts:53-66` maps `ctx.metadata(...)` directly to `processor.updateToolCall(options.toolCallId, ...)`.
  - `packages/opencode/src/session/processor.ts:176-196` returns `undefined` from `updateToolCall(...)` when the call is not registered in `ctx.toolcalls`.
  - `packages/opencode/src/session/processor.ts:299-349` registers rows later through `ensureToolCall(...)` when tool stream events arrive.
  - `packages/opencode/src/session/processor.ts:472-521` processes the later `tool-call` event and provider metadata without replaying any missed task state metadata.
- Official `sst/opencode` `v1.17.3` and current upstream `dev` raw source reviewed on 2026-06-11 retain the same semantics: no pending metadata buffer, no replay on `ensureToolCall(...)`, and no source-level guarantee that a tool row exists before tool execution can call `ctx.metadata(...)`.
- OCA custom diff from `76c631d19` to `ca0710c44` does not introduce that ordering:
  - `task.ts` records publish attempted/completed around the existing `ctx.metadata(...)` call.
  - `tools.ts` records whether the existing `updateToolCall(...)` call matched.
  - `processor.ts` records update miss/success, ensure create/existing, and running-update booleans.
  - `llm.ts` wraps the event stream for diagnostics.
  - `llm/ai-sdk.ts` was unchanged in the inspected diff.
- Classification: OpenCode upstream source bug; OCA customization role is additive diagnostics/custom sidecar plumbing; OCA UI/runtime role is fail-closed consumer of absent authoritative metadata.

#### Proper Fix Options, Not Implemented

- Keep OCA fail-closed behavior unchanged.
- Do not add `/children`, order, title, agent, count, provider-id, newest-child, or parent-only fallback matching.
- Recommended near-term upstream fix: register/ensure the parent tool call before local tool execution can call `ctx.metadata(...)`. `SessionTools.resolve(...)` has the exact AI SDK `options.toolCallId` and the exact tool name before it invokes `item.execute(args, ctx)`, so a narrow idempotent processor registration API can remove the race at the local tool-execution entry point.
- Recommended durable companion fix: when `TaskTool.execute(...)` creates or reuses the child session, persist an exact child-session origin tuple that includes parent session id, parent assistant message id, parent task `toolCallId`, and child session id. `/children` becomes authoritative only for rows carrying that exact source tuple; parent-only child membership remains enrichment/bootstrap data, not binding truth.
- Acceptable defensive processor fix: if `updateToolCall(toolCallID, update)` misses, store a bounded processor/run-scoped pending update keyed by exact `toolCallID` and replay it when `ensureToolCall(...)` creates/registers the same row, then delete it on apply/settle/error/cancel/cleanup/run end. This fixes the proven lost-update path but is ranked below registration-before-execution because it tolerates the race rather than removing it at the source.
- Weaker lifecycle-hook option: AI SDK v6 documents `experimental_onToolCallStart` as firing before tool `execute`, but it is experimental, callback failures are not supposed to break generation, and it covers only the AI SDK path unless equivalent contracts are maintained for other runtimes.
- Long-term architecture option: make the processor/event runtime the single owner of tool execution, metadata/progress, result, and error events. This aligns with the native runtime shape where a provider `tool-call` event is observed before local tool settlement, but it is a larger refactor than the minimal bug fix.
- Durable contract option: promote tool metadata/progress to first-class exact-id events such as `Tool.MetadataUpdated` / richer `Tool.Progress`, with reducers that either enforce registration-before-metadata or tolerate exact-id out-of-order delivery without dropping metadata.
- Detailed option analysis lives in `docs/architecture/task-metadata-drop-bug.md`.

#### Why CLI/App Can Appear Fine Without Proving Metadata Was Received

- TUI and run-mode clients do consume `state.metadata.sessionId` when it is present.
- App/Desktop also has a best-effort task-session fallback in `packages/ui/src/components/message-part.tsx:486-500` / `1789-1818` that can infer from parent session, description/title, agent, and newest matching child. That fallback is outside OCA's approved authoritative model.
- TUI session commands also navigate among child sessions by child-session list membership (`packages/opencode/src/cli/cmd/tui/routes/session/index.tsx:194-199` and `440-454`), independent of a specific task-row-to-child binding.
- Therefore "CLI works" is not by itself proof that the parent task row received authoritative `state.metadata.sessionId`; it may be using a child-list navigation path or UI-local fallback.

#### Implemented Targeted Upstream/Custom-Sidecar Diagnostic Points

The diagnostics were implemented in local upstream commit `ca0710c44bcf49fa1562d040c48d03f04d4ccdf1` and surfaced through DebugHost Task Truth. They are bounded, redacted, development-only, and record these points:

1. `TaskTool.execute` before and after `ctx.metadata(...)`: record `task.metadata.publish.attempted` / `task.metadata.publish.completed`, tool-call token, parent-session token, child-session token, and whether task metadata contains a child id.
2. `SessionTools.resolve` `ctx.metadata` callback: record whether `processor.updateToolCall(...)` returned an updated part or `undefined`; if `undefined`, record `task.metadata.update.no-registered-toolcall`.
3. `SessionProcessor.updateToolCall`: record `processor.updateToolCall.miss` when `readToolCall(toolCallID)` returns missing, and `processor.updateToolCall.success` when it updates a part. Include only tokenized ids and small counts, not raw known key lists unless tokenized and bounded.
4. `SessionProcessor.ensureToolCall`: record `processor.ensureToolCall.created` / `processor.ensureToolCall.existing` and the event source that reached it (`tool-input-start`, `tool-input-end`, or `tool-call`) if practical.
5. `SessionProcessor` `tool-call` handler before/after the running-state update: record `processor.tool-call.running-update`, whether existing `state.metadata.sessionId` was present, and whether provider/top-level metadata was written.
6. Existing OCA runtime/Task Truth receive points: keep recording `sse.message.part.updated`, `route.session.messages`, route metadata adoption, and published `SessionBoundTasks` outcomes so the same capture distinguishes upstream miss from OCA parse/merge loss.

#### Expected Proof Patterns Used By The Captures

- Upstream race proven if one failed row shows this sequence in one capture-local token stream:
  1. `task.metadata.publish.attempted` with child token present.
  2. `processor.updateToolCall.miss` for the same tool-call token.
  3. `task.metadata.update.no-registered-toolcall` for the same tool-call token.
  4. `processor.ensureToolCall.created` later for the same tool-call token.
  5. `processor.tool-call.running-update` later with `stateMetadataChildSessionPresent=false` and `topLevelProviderMetadataPresent=true`.
  6. OCA `sse.message.part.updated` / `route.session.messages` observations for that row continue to report no authoritative child id.
- Upstream race disproven if `ctx.metadata` succeeds for the failed row and the resulting part contains `state.metadata.sessionId`; then the drop is later, likely projection, route serialization, SSE filtering, OCA parsing, or OCA merge.
- OCA parse/merge bug proven if route/SSE observations include authoritative `state.metadata.sessionId` for the row while `ChildTaskLifecycles` / `SessionBoundTasks` remain absent.

#### DebugHost Operator Workflow Requirement

- The implemented diagnostics are readable from the already implemented DebugHost Task Truth path so the operator does not dig through Bun logs, SQLite, hidden caches, temp files, or sidecar stdout.
- Preferred operator workflow:
  1. Run DebugHost from the task worktree/current diagnostics build.
  2. Reproduce the multi-running-task scenario.
  3. Click `Copy Task Truth JSON`.
  4. Paste the copied JSON into the agent conversation.
- During the diagnostic proof lane, the upstream trace was surfaced in Task Truth as the bounded redacted `upstreamTaskMetadataTrace` section; cleanup later removed that temporary upstream trace from the current schema after the race was proven.
- The capture must use pass-scoped opaque tokens and default redaction: no prompts, full outputs, tool inputs, headers, credentials, env vars, raw ids, provider/model/account values, raw payloads, file paths, or raw metadata values.
- Keep row counts bounded, preserve first/last decisive transitions per task key where possible, and include watermarks/dropped-count summaries when high-volume streams would otherwise evict the decisive miss.

#### Upstream Fix Shape For The Proven Bug

- Preferred near-term fix: create/register the exact parent tool call before invoking local tool execution, so `ctx.metadata(...)` cannot run before a target part exists.
- Preferred durable companion: persist exact task child-session origin at child-session creation so recovery/bootstrap routes can bind by parent session, parent message, and task tool-call id rather than by child-list heuristics.
- Acceptable defensive fix: make task metadata publication monotonic by buffering exact missed updates keyed by `toolCallId` when `updateToolCall` misses, then applying the pending metadata inside `ensureToolCall` when the part is created/registered.
- Longer-term fix: move local tool execution and tool metadata/progress into a single processor/event-owned lifecycle.
- Do not fix this by OCA guessing from `/children`, order, title, agent, count, newest child, parent-only membership, or provider ids unless a separate product decision explicitly accepts a provenance-tagged provisional fallback.

### OCA Timing Gap Found By Source Investigation

- The OCA direct live path matches the upstream model in principle: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:3687-3793` handles `message.part.updated`, parses the whole part, updates/replaces the live message part, marks transcript/tool/capability scope changed, and notifies with `Transcript | ToolActivity | Capabilities`. Because `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs:928-965` now records task metadata details state-first and `OpenCodeRuntimeSession.cs:9769-9847` extracts `sessionId`/`sessionID` into child task lifecycles, a later same-part SSE update carrying task metadata should reproject into `ChildTaskLifecycles` and then `SessionBoundTasks`.
- The OCA control projection also matches the required late-update shape once runtime exposes the lifecycle: `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:295-315` recomputes `ChildTaskLifecycles` and normalized `SessionBoundTasks` whenever sync scope includes `Transcript`, `ToolActivity`, or `Capabilities`.
- The likely remaining bug is route-refresh catch-up when live SSE and route snapshots race:
  1. An early provider-only `message.part.updated` creates a visible running `task` part and `MarkPendingLivePart(...)` records the part as pending (`OpenCodeRuntimeSession.cs:3770`, `4180-4189`).
  2. If a later same-part SSE with `state.metadata.sessionId` arrives, the direct event path should update the part.
  3. If the authoritative child id instead appears only in a route refresh triggered by `session.diff`/message refresh, `OpenCodeRuntimeSession.cs:6998-7095` merges refreshed route state with pending live state.
  4. `ClearCaughtUpPendingLiveState(...)` only clears pending tool parts when `IsPartCaughtUp(...)` is true; for tool parts that calls exact `ToolPartEquals(...)`, including details/metadata equality (`OpenCodeRuntimeSession.cs:7812-7864`, `7924-7967`). A route-richer tool part with new `state.metadata.sessionId` is therefore not considered caught up against the stale provider-only live part.
  5. `MergePendingLivePart(...)` preserves text/reasoning growth but returns the live part for tool parts (`OpenCodeRuntimeSession.cs:7939-7948`), so the richer route part can be shadowed by the stale pending live tool part.
- Future implementation acceptance criteria should include a provider-only live `task` part followed by route-only `state.metadata.sessionId`/`sessionID`, proving that route-richer metadata updates `ChildTaskLifecycles`, `SessionBoundTasks`, active task chips, and transcript task details without any order/title/agent/provider fallback.
- Future implementation should preserve stale-refresh protections for streaming text and optimistic submitted prompts while adding a narrow task-tool merge/catch-up rule that treats a route-richer same message/part/call `task` tool part carrying authoritative `state.metadata.sessionId`/`sessionID` as a superseding update over a pending provider-only live part. It must not infer from `openai.itemId`, `/children`, parent session alone, row order, title, agent, or count.

### Deep-Dive Review Lanes

- Initial review lane count: four read-only lanes.
- Formal max-confidence lane count: five additional repo-only read-only lanes with no subagent questions or outside-repo access.
- Lenses: runtime/parser impact; controls/sample impact; diagnostics/tests/docs impact; architecture/product-boundary impact; implementation sequencing/risk.
- Synthesis only is recorded here; raw subagent transcripts and raw diagnostic payloads are intentionally not copied into the repo.

### Runtime And Parser Refactor Findings

- The parser currently flattens metadata with top-level-first behavior through `TryReadToolDetail(part,state,"metadata")`; the task metadata path should become state-first to align with upstream truth.
- Runtime lifecycle extraction has a mostly canonical public shape, but `/children` source-id inference is over-promoted. Plan to demote it or remove it as source-binding authority; if retained initially, it should be a harmless internal legacy fallback only.
- Task metadata should provide the child session id; active parent session/context plus parent message id and tool call id provide the rest of the durable source tuple.
- Start implementation with characterization/focused tests for `state.metadata` shape, `sessionId`/`sessionID` compatibility, state-over-top-level conflict precedence, and `state.metadata.sessionId` without parent metadata using active parent context.
- Do not broadly flip all tool-detail precedence unless required. Prefer an internal task-metadata extractor or narrowly scoped metadata-source helper so unrelated tool detail display behavior does not change unnecessarily.

### Controls And Sample Impact

- Controls already use `SessionBoundTasks` as fail-closed navigation truth for active task chips and transcript `Open child session` actions; most visible UI can remain unchanged.
- Preserve public APIs/events: `ChildTaskLifecycles`, `SessionBoundTasks`, `TaskStarted`, `TaskFinished`, and existing navigation events/source behavior.
- Internal sample-host child-session inference helpers, stale menu child-session projections, and child-session-only activation paths are cleanup candidates. Route sample behavior through runtime/control `SessionBoundTasks` and task events instead, but do not delete broad sample paths until the runtime parser/control proof is green.
- Do not add sample orchestration, host-owned task matching heuristics, or SampleHost-only runtime workarounds.

### Diagnostics, Tests, And Docs Impact

- Later diagnostics should add sanitized metadata-shape fields only: state/top-level metadata presence, source used, child id present/tokenized, parent present/matched, and terminal reason. Do not record raw metadata.
- Tests should move from top-level metadata and `/children` source-id positives to state-metadata canonical tests. Keep old paths only if consciously retained as compatibility.
- Later validation should include focused runtime task metadata tests, controls session-bound task/chip/detail tests, DebugHost task-truth tests, the fast solution suite, and manual DebugHost live proof by the operator.
- If implementation changes diagnostics or contract wording, update `docs/reference/control-contract.md` and `docs/playbooks/debug-host-live-diagnostics.md` in that implementation slice.

### Max-Confidence Defaults And Fallback Policy

- Parent metadata on the task part is optional. When it is absent, the active runtime session/context supplies the parent session id. When it is present and mismatches the active parent, fail closed.
- State metadata is identity authority. Top-level metadata is legacy fallback only when state metadata has no child session id; conflicting top-level metadata must not override or invalidate a valid state metadata child id unless state metadata itself carries a parent mismatch.
- `/children` source message/tool-call ids are not authoritative. If a legacy fallback is retained, it must be explicitly scoped, deterministic, and never override state metadata. Parent-only, order-based, title, agent, and count matching remain rejected.
- `/children` rows without source ids may still enrich a metadata-bound child reference by child id with title/agent/model/parent facts while preserving the parent message/tool-call source tuple from task metadata.
- Keep current UI fail-closed behavior: absent/malformed/conflicting/ambiguous metadata yields visible status-only task facts, no clickable chip, and no transcript `Open child session` action.

### Max-Confidence Implementation Sequence

1. Add focused characterization tests before product edits for canonical `part.state.metadata.sessionId` and `sessionID` with no top-level metadata and no `/children` source ids.
2. Add tests for `state.metadata.sessionId` without parent metadata, matching parent metadata, mismatched parent metadata fail-closed, state-over-top-level conflict precedence, top-level-only legacy fallback if retained, background/malformed/no-child-id drops, and multiple concurrent tasks under one parent.
3. Implement the narrow runtime task-metadata extraction/lifecycle fix: state metadata first, active parent context for parent id, parent metadata as validation, top-level metadata as legacy fallback only.
4. Prove route/event races: metadata-before-children, children-before-metadata, `message.part.updated`, `session.diff`, and parent-child lifecycle refresh paths all converge through state metadata without `/children` source ids.
5. Prove control projection without visible UI redesign: `ChildTaskLifecycles` and `SessionBoundTasks` publish, active `task` chips become navigable, transcript details show `Open child session`, and missing/ambiguous facts remain status-only.
6. Only after focused runtime/control proof, narrow or remove stale `/children` source-id inference and stale SampleHost child-session-only activation/inference helpers. Keep any legacy fallback explicit and tested as compatibility, not primary behavior.
7. Add redaction-safe diagnostics shape facts if needed to prove live behavior: metadata source used, state/top-level presence, child id token present, parent present/matched/mismatched, conflict state-wins, accepted/drop reason. Do not emit raw metadata, raw keys/values, titles, providers, models, paths, prompts, outputs, exception text, or raw ids.
8. Update `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `docs/playbooks/debug-host-live-diagnostics.md` in the implementation slice when code/diagnostics semantics change.
9. Run focused tests, then the fast suite, then operator-owned DebugHost live proof before claiming the live navigation bug fixed.

### Cleanup Candidates And Sequencing

1. Add characterization tests for parent task part `state.metadata.sessionId` / `sessionID`, top-level legacy fallback, and state-vs-top-level conflict precedence.
2. Refactor task metadata parsing to read state metadata first and treat top-level metadata only as legacy fallback.
3. Refactor runtime lifecycle extraction so `/children` rows are membership/enrichment/bootstrap data, not source message/tool-call binding authority; keep only a harmless legacy fallback if required for compatibility.
4. Ensure parent metadata is a consistency check when present, while active parent session/context supplies source parent identity.
5. Keep controls bound to `SessionBoundTasks`; verify active task chips and transcript details remain fail-closed when no deterministic metadata child id exists.
6. Remove or narrow sample-host child-session inference helpers and child-session-only activation paths so sample behavior routes through runtime/control task events and snapshots.
7. Update tests and docs to state state-metadata-first semantics and reject order/parent/title/agent heuristics.

Do not run broad cleanup before the state-metadata parser path and control projection are green. The cleanup order is intentionally conservative so a rollback can preserve current fail-closed UI behavior and public contracts.

### Human Decisions And Current Limits

- No human product decision is required if the default is accepted: make state metadata canonical and keep public contracts stable.
- Optional implementation choice is defaulted for implementation: keep only harmless legacy fallback if needed during the first parser slice, but make state metadata canonical in tests/docs and remove/demote old inference after proof. No user answer is needed before implementation.
- Runtime parser/lifecycle implementation is present in the task worktree with focused source validation passing, but the live bug is not fixed by this record until broader validation and operator current-RID proof complete.
- Live proof remains manual/operator-owned after implementation; source-only/fake-server tests will not prove current-RID provider behavior by themselves.

## Live Manual Validation Failure And Next Diagnostics Task

### Current Live Symptom

- The app was manually run from the task worktree branch path, not from protected-root `dev`.
- The pane menu shows `Active tools` with `task Running` chips.
- Those chips are not clickable/navigable.
- Expanded transcript task details do not show the `Open child session` action.
- Therefore the UI is rendering active tool/task facts, but the child-session navigation target is not reaching either the chip projection or transcript detail decoration.

### Current Likely Root Cause

- Corrective commit `530621c` deliberately uses normalized/fail-closed `SessionBoundTasks` as the only navigation authority.
- In live data, `SessionBoundTasks` is likely empty or losing the running task during normalization/join.
- The tests were too idealized: they proved the UI behaves when deterministic session-bound task data exists, but did not prove that real sidecar/runtime snapshots produce that data.
- Suspect mismatch points:
  - child session metadata may exist only in `Capabilities.ChildSessions`, not in `ChildTaskLifecycles` with the exact source message/tool call fields expected by `ProjectSessionBoundTasks`;
  - live `ToolActivities` may update independently from transcript task parts, so active chips appear while the transcript/lifecycle join cannot resolve;
  - lifecycle status and transcript tool status may diverge while running, causing the strict status-equality check to drop the task;
  - source message id or tool call id may differ between live child-session references, lifecycle records, transcript tool parts, and tool activities;
  - late child-session facts may arrive on a path that updates active chips but not normalized session-bound task targets.

### Diagnostics Goal For Next Task

Determine what data is present in a real running subagent/task scenario and where the normalized child-session navigation target disappears, without converting Zellij SampleHost into a diagnostic product surface.

### Preferred Diagnostic Surface To Investigate

- Prefer DebugHost if it can reproduce an OpenCode task/subagent tool call with the same reusable `OpenCodeControl` and runtime path.
- Reason: the bug appears inside the reusable control/runtime/session projection seam, not in Zellij-specific pane orchestration.
- If DebugHost cannot trigger/observe foreground subagent `task` tools with child sessions, the fallback should be a temporary repo-local diagnostic path that can be operator-run manually, but the plan should still avoid making Zellij SampleHost the canonical diagnostic UI.
- Any diagnostic UI/logging should be development-only, off by default, and should not expose provider credentials, auth headers, full prompts, or full outputs by default.

### Data Needed From One Live Running Task

Capture a redacted snapshot at the moment the menu shows `task Running` but navigation is absent:

1. `OpenCodeControl.ActiveToolActivityChips`: tool name, status, source message id if any, tool call id, `CanOpenChildSession`, child session id if any.
2. `OpenCodeControl.SessionBoundTasks`: parent session id, source message id, tool call id, status, child session id, child parent id, child source message id, child source tool call id.
3. `IOpenCodeSession.ToolActivities`: tool name, status, call id.
4. Transcript task tool parts from `IOpenCodeSession.Messages`: message id, tool name, call id, status, title, and whether the part is active.
5. Child task lifecycle facts, if exposed at the control/runtime seam: parent session id, source message id, tool call id, status, child session id, child source message/tool fields.
6. `IOpenCodeSession.Capabilities.ChildSessions`: session id, parent session id, source message id, source tool call id, title/display title.
7. Transcript rendered task details: message id, call id, status, `CanOpenChildSession`, child session target id if any.

### Diagnostic Design Constraints

- Redact by default: no full prompt text, no full tool input/output, no environment variables, no auth tokens, no headers, no provider account details.
- Prefer IDs, statuses, counts, and boolean join results.
- Include enough join diagnostics to explain failure, for example: `toolActivity matched transcript part`, `matched lifecycle`, `matched child session`, `dropped because status mismatch`, `dropped because source id mismatch`, `dropped because ambiguous`, `dropped because missing child session id`.
- Diagnostic capture should be operator-triggered, not continuously noisy.
- Output should be copyable text or a local ignored artifact path under the assigned worktree/artifacts route if implemented later.
- Manual GUI launch remains operator-owned; agents should not run DebugHost/Zellij GUI unless explicitly authorized for that exact launch.

### Questions For The Next Investigation

1. Can DebugHost initiate a real task/subagent call path that creates child sessions, or is this only reproducible in the Zellij SampleHost/operator workflow?
2. Is the navigation target missing because `ChildTaskLifecycles` is absent, because `SessionBoundTasks` normalization drops it, or because view-model decoration does not receive it?
3. Does real runtime data have enough stable metadata to join by source message id + tool call id, or do we need a conservative fallback from `Capabilities.ChildSessions`?
4. Is strict status equality between lifecycle and transcript tool part too strict for live running tasks?
5. What is the minimal diagnostic hook that can answer these questions without becoming product UI?

### Handoff Recommendation

- Do not attempt another navigation fix until live diagnostic data is captured.
- Start the next task with read-only/design investigation of DebugHost capability and existing diagnostics/logging seams.
- Then plan a small diagnostics-only implementation if needed, likely under DebugHost or a dev-only control diagnostic export surface, with clear redaction and manual-run instructions.

## Deep Investigation Synthesis For Future Diagnostics

This section is a planning record only. It does not implement diagnostics, product fixes, forwarding, permissions, navigation changes, tests, or SampleHost features.

### Candidate Truth Sources And Roles

- Transcript `task` tool parts are the visible source for task/tool activity. When parsed, they can expose message id, part id, call id, tool name, status, title, and details/metadata shape.
- `IOpenCodeSession.ToolActivities` is derived from transcript tool parts and can drive active chips even when child-session navigation truth is missing.
- `Capabilities.ChildSessions` is cumulative child-session reference truth merged from `/children`, transcript/subtask references, and task metadata. It may prove that a child session exists, but it may not include source message id or source tool call id.
- `ChildTaskLifecycles` is runtime-computed truth from explicit task metadata or deterministic inference from child-session references.
- Control `SessionBoundTasks` is the strict navigation/event truth used by active task chips and transcript `Open child session` actions.
- View-model active chips and task details only become navigable when the view model can match them to a deterministic `SessionBoundTask` target.

### Current Failure Interpretation

- A live `task Running` chip that is visible but not clickable means transcript/tool-activity truth is present while deterministic `SessionBoundTasks` target truth is absent, dropped, or not projected.
- The live failure is therefore not primarily a click-handler or XAML binding problem.
- Existing source tests passed because they supplied idealized `SessionBoundTasks` or fake-server metadata. They did not prove the real current-RID custom sidecar/provider event shape, order, or metadata names produce deterministic child navigation targets.

### Protocol And Timing Model To Prove

1. The upstream `task` tool can create a child session and publish `session.created` first.
2. `/session/{parent}/children` can later list child sessions with parent id, but may omit source message id and source tool call id.
3. A later parent `message.part.updated` should carry task metadata such as `sessionId`, `parentSessionId`, source message/tool ids, or equivalent supported fields.
4. The runtime must merge metadata and route facts into child references/lifecycles.
5. The control must project those facts into `SessionBoundTasks`.
6. A race or metadata-shape mismatch can leave active task chips visible while no deterministic child target exists.

### Theory Tree

#### A. Runtime never produces deterministic child lifecycle truth

- A1: task metadata is missing, unparseable, or under unsupported field names.
- A2: `/children` child references lack source message/tool ids.
- A3: child session arrives before task metadata and no later repair/merge happens.
- A4: multiple children for the same task key fail closed.
- A5: background, self-parent, or parent-mismatch metadata is filtered out.

#### B. Runtime has lifecycle truth but control drops it

- B1: source message id or tool call id does not match the transcript task part used by the control.
- B2: lifecycle parent id does not match the active control session id.
- B3: lifecycle status and transcript tool status diverge while the task is running.
- B4: normalization sees ambiguity and fails closed.

#### C. Control has tasks but the view loses the target

- C1: active chip comes from `ToolActivities` fallback without a source message id.
- C2: task is treated as terminal or non-active before navigation target is attached.
- C3: transcript/task detail decoration is not rerun after the target arrives.
- C4: render/cache state leaves stale non-navigable view models in place.

## Future Task-Truth Diagnostic Plan

### Diagnostic Scope And Surface

- Add a future development-only, off-by-default, redacted task-truth/join-matrix diagnostic. This is a diagnostic/proof tool, not the product fix.
- Prefer DebugHost diagnostics HTTP and Copy JSON because DebugHost embeds the same reusable control/runtime path and already has loopback/token/redaction diagnostics patterns.
- Avoid making Zellij SampleHost the canonical diagnostics UI. Use Zellij only if DebugHost cannot reproduce foreground `task` tools, and record that as a limitation before choosing an alternate host-neutral export.
- Recommended artifact route for a later implementation: copyable JSON and/or ignored `artifacts/debug-host-diagnostics/<timestamp>-task-truth.json`.
- Existing DebugHost Copy Diagnostics currently uses bounded `IncludeText=true` behavior for its general diagnostics surface. A future task-truth export must use the no-text defaults in this plan and must not inherit that text-inclusive Copy Diagnostics behavior.

### Capture Sections

Each capture should include these sections, with all identifiers represented by stable capture-local tokens/hashes by default. Identifier tokenization must be stable across the full T0-T6 diagnostic window/operator pass, not remapped independently within each snapshot:

1. Envelope.
2. Host/session context.
3. Runtime raw task sources.
4. Runtime lifecycle extraction.
5. Control projection and normalization.
6. View projection.
7. Join matrix.

Every candidate row in runtime/control/view diagnostics must end in exactly one accepted state or terminal drop reason.

### Redaction And Data Minimization

- Capture only ids/statuses/counts/booleans/drop reasons/field presence and capture-local tokenized identifiers.
- Do not capture prompts, full raw outputs, tool inputs, auth tokens, headers, environment variables, filesystem paths, filenames, full raw payloads, provider account details, provider/model/agent/account values, exception messages, raw metadata key names, raw ids, task titles, child-session display titles, summaries, input/output/error text, or diagnostics key/value text.
- Use settings equivalent to `includeText=false`, `includeToolInputs=false`, `includePaths=false`, and `includeRawPayload=false` by default.
- Use one pass-scoped token map for the T0-T6 diagnostic window so the same underlying identifier receives the same redacted token throughout the operator pass, while still avoiding raw ids in default output.
- Prefer pass-scoped opaque in-memory tokens over deterministic hashes for shareable output. The token map itself must not be serialized; tokens are stable only within one operator diagnostic pass.
- Keep task-truth export redaction independent from existing DebugHost Copy Diagnostics defaults; do not copy the general bounded `IncludeText=true` diagnostics behavior into this task-truth surface.
- Do not embed or wrap existing general `DebugHostDiagnosticSnapshot` / `OpenCodeControlDiagnosticSnapshot` objects in the task-truth export. Build a purpose-specific sanitized DTO so general diagnostics cannot leak text/raw ids through this route.
- No text/path/raw-payload override belongs in v1 unless separately reviewed and explicitly approved.
- Keep history/debug limits bounded, around 300 rows unless a future implementation proves a smaller or larger bound is needed.
- Artifact export should be operator-triggered only. Default to no auto-export, show clear status that prompts/paths/raw payloads were excluded, and warn the operator not to paste locator/token/log-token lines or attach/share artifacts without review.

### Timeline Capture Points

- T0: baseline capture before sending the prompt.
- T1: prompt submitted; record only that a short non-secret foreground-task trigger was submitted, not the prompt text.
- T2: first visible `task` chip/task detail capture.
- T3: child evidence capture, or timeout after about 10 seconds if no child evidence appears.
- T4: bug-moment capture after expanding task detail when the chip is visible but not navigable or `Open child session` is absent.
- T5: terminal output/status capture.
- T6: final settle/latest/export capture.

### Diagnostic DTO Sections And Fields

#### Envelope

- `schemaVersion`.
- `captureId`.
- `capturedAtUtc`.
- `trigger`.
- `redaction`.
- `historyLimit`.
- `sequenceWatermarks`.
- Sidecar/runtime provenance: selected sidecar artifact identity, version/fork/source label when available, current-RID marker, dev-source/override state, and runtime adapter version/build information. This is shape/provenance proof only, not raw provider/account data.
- Diagnostic surface identity: endpoint/action name, DebugHost process/session token, checkout/worktree token, and whether the capture came from task-truth export versus general diagnostics.

#### Host/session context

- DebugHost/control/runtime session id tokens.
- Session state/status.
- Counts for messages, tool activities, child sessions, lifecycles, session-bound tasks, active chips, and task details.

#### Runtime raw task sources

- `taskToolParts`.
- `childSessionParts` / subtask refs.
- `capabilityChildSessions`.
- `toolActivities`.
- Include message/part/call id tokens, tool/status, metadata-shape booleans/key presence, origin route/source, and timestamps/watermarks where available.
- Treat this section as normalized source facts, not raw payload capture. Do not include raw JSON/event bodies, arbitrary metadata key names, headers, request bodies, exception text, status text, provider/model/account values, titles, summaries, inputs, outputs, or raw ids.
- Capture child-session merge provenance per field: route `/children`, transcript/subtask reference, task metadata, session event/catalog, previous value token, next value token, overwrite/conflict decision, early-child-refresh application, and final-refresh merge application.

#### Runtime lifecycle extraction

- `lifecycleCandidates`.
- `candidateGroups`.
- Source classification such as `explicit-metadata` or `inferred-child-session`.
- Task key token, child token, accepted bool, and one terminal drop reason.

#### Control projection

- `projectSessionBoundTaskDecisions`.
- `normalizationGroups`.
- `publishedSessionBoundTasks`.

#### View projection

- `activeTranscriptToolCandidates`.
- `toolActivityFallbackCandidates`.
- `activeChips`.
- `transcriptTaskDetails`.

#### Join matrix

- One row per `(parentSessionId, sourceMessageId, toolCallId)` plus child id token if known.
- Include unmatched/orphan candidate rows that cannot form the full key: child-only references, parent-only child references, task tool rows missing message/call ids, lifecycle candidates dropped before a task key exists, and `ToolActivities` fallback rows that have only call id/tool/status.
- Columns: raw tool present, metadata child present, capability child present, lifecycle accepted, session-bound task projected, normalized/published, chip present/navigable, transcript detail/action visible, `firstDropLayer`, and `dropReasons`.

#### Append-only transition log

- Snapshots alone are not enough for short-lived races. The future diagnostic should retain an append-only transition log for relevant task keys and orphan/unkeyed candidates across the full T0-T6 pass.
- Log transitions at SSE/event receive, parse/apply, route refresh queued/start/early-child-merge/final-merge, runtime `Changed`/notify, control sync receive/flush/apply, `SessionBoundTasks` publish, chip creation/update, transcript decoration, and after-render/action-realization checkpoints.
- Do not rely on a simple FIFO history limit alone. Preserve first/last transition per task key, every state change that changes accepted/drop reason, and aggregate dropped-row counts when high-volume streaming would otherwise evict the decisive first event.

#### Required sequence/watermark fields

- Runtime diagnostic event sequence.
- Raw event receive sequence and timestamp.
- Refresh sequence plus refresh queued/start/complete timestamps.
- Live transcript revision, refresh start/complete live revisions, and pending live message/part counts where available.
- Child-session capability revision/generation.
- Lifecycle extraction generation.
- Runtime notify/change kind and counts at notify time.
- Control sync sequence, scope/change kind, active session token, and counts at sync apply time.
- Published `SessionBoundTasks` generation.
- Active chip projection generation.
- Transcript decoration generation.
- Render/apply fingerprint and after-render realization marker.

### Drop Reason Ladder

Use a controlled vocabulary so captures can be compared across runs.

#### Raw parse/source reasons

- `raw.no-event-type`.
- `raw.unsupported-event-type`.
- `raw.session-mismatch`.
- `raw.part-unknown-type`.
- `raw.tool-missing-call-id`.
- `raw.tool-not-task`.
- `raw.metadata-missing`.
- `raw.metadata-json-invalid`.
- `raw.metadata-background`.
- `raw.metadata-missing-child-id`.
- `raw.metadata-missing-parent-id`.
- `raw.metadata-parent-mismatch`.
- `raw.child-reference-missing-id`.

#### Capability/merge reasons

- `capability.route-not-run`.
- `capability.route-unsupported`.
- `capability.route-failed`.
- `capability.workspace-filtered`.
- `capability.reference-missing-source-message`.
- `capability.reference-missing-source-tool`.
- `capability.merge-dedup`.
- `capability.conflicting-source`.
- `capability.no-deterministic-child-reference`.

#### Lifecycle reasons

- `lifecycle.no-task-tool`.
- `lifecycle.explicit-metadata-invalid`.
- `lifecycle.metadata-background`.
- `lifecycle.self-parent`.
- `lifecycle.expected-parent-mismatch`.
- `lifecycle.infer-no-child-sessions`.
- `lifecycle.metadata-incompatible`.
- `lifecycle.nondeterministic-child`.
- `lifecycle.ambiguous-multiple-children`.
- `lifecycle.accepted-explicit`.
- `lifecycle.accepted-inferred`.

#### Control reasons

- `control.no-active-session-id`.
- `control.no-lifecycles`.
- `control.lifecycle-parent-not-active`.
- `control.child-parent-source-mismatch`.
- `control.transcript-tool-not-found`.
- `control.status-mismatch`.
- `control.invalid-session-bound-task`.
- `control.normalized-ambiguous-child`.
- `control.published`.

#### Chip reasons

- `chip.transcript-tool-not-active`.
- `chip.non-task-status-only`.
- `chip.task-no-session-bound-task`.
- `chip.target-found`.
- `chip.fallback-suppressed-by-call-id`.
- `chip.fallback-no-source-message`.
- `chip.fallback-status-only`.

#### Decoration reasons

- `decoration.no-rendered-tool-detail`.
- `decoration.tool-not-task`.
- `decoration.message-or-call-id-missing`.
- `decoration.no-session-bound-task`.
- `decoration.target-set`.
- `decoration.target-cleared`.
- `decoration.detail-collapsed`.
- `decoration.action-not-realized`.
- `decoration.action-visible`.

### Capture Point Map

- DebugHost diagnostics endpoint/export/copy surface, with a concrete future route/action name such as `GET /debug/task-truth/latest` and `Copy Task Truth JSON` rather than an ambiguous reuse of existing Copy Diagnostics.
- Runtime parse path for messages, tool parts, and subtask/child-session references.
- Runtime SSE/refresh path and `/children` route application.
- Runtime capability merge and child lifecycle extraction.
- Control `ProjectSessionBoundTasks`, `TryCreateSessionBoundTask`, normalization, and publish paths.
- View-model `CreateActiveToolActivityChips` and `SyncToolChildSessionNavigationTargets` paths.
- Rendered view-model state for chips and task details, plus a post-dispatch/render realization checkpoint that distinguishes "data model has target" from "visual/binding/action is realized."
- Capture chip origin explicitly: transcript-tool projection versus `ToolActivities` fallback.
- Capture should be passive against current state. Do not trigger new runtime route refreshes during capture because that can mask the race being diagnosed.

### Operator Runbook Summary

- Operator manually launches DebugHost with diagnostics enabled. Agents do not launch GUI apps without explicit authorization for that exact launch.
- The operator must launch DebugHost from the assigned task worktree/check-out under diagnosis, not the protected root `dev`, and the future runbook should include a concrete task-worktree launch path plus a `/debug/health` freshness check before capture.
- The future diagnostic implementation should define the exact endpoint/button/artifact name, preferably `GET /debug/task-truth/latest`, `GET /debug/task-truth/export`, and `Copy Task Truth JSON`, so the operator does not guess which diagnostic surface to use.
- Enable no-text diagnostic settings: `includeText=false`, `includeToolInputs=false`, `includePaths=false`, `includeRawPayload=false`, with history/debug limits around 300.
- Confirm the task-truth export is using the plan's no-text defaults rather than the existing DebugHost Copy Diagnostics bounded `IncludeText=true` behavior.
- Use a single pass-scoped identifier tokenization map for T0 through T6 so repeated message/session/tool/call identifiers can be compared across captures without exposing raw identifiers.
- Prefer one aggregated pass export after T6, with transition-log evidence retained across the pass. Intermediate T0-T6 captures should feed the same pass when possible rather than producing unrelated token maps.
- T0 baseline capture.
- T1 send one short non-secret foreground-task trigger prompt; do not store prompt text. The operator should match the known failing provider/model/agent/workspace class as closely as possible without sharing secrets or exact prompt text.
- T2 capture when the first task becomes visible.
- T3 capture when child evidence appears, or after a 10 second timeout.
- T4 expand task detail and capture the bug moment.
- T5 capture terminal task output/status.
- T6 capture final settle/latest/export state.
- Hard stop after one primary prompt plus at most one explicit retry. Do not repeat prompt/capture loops.
- If approval/question handling blocks the task path, the operator should answer through the existing DebugHost host-dialog route when available and record only that an approval/question occurred, not the content.
- If DebugHost cannot produce foreground `task` behavior by the retry ceiling, record that blocker and plan a concrete attach-existing-session or host-neutral structural export instead of making Zellij canonical. Do not continue prompting blindly.

### Future Validation And Proof Strategy

- Future complete diagnostics acceptance should require schema tests, redaction tests, drop-reason coverage tests, and proof that every candidate is either accepted or dropped with exactly one terminal reason.
- Future complete diagnostics acceptance should also prove no raw sensitive data is emitted and that any endpoint is off by default, token-protected, and loopback-only.
- Future hardening should add redaction canary tests for prompt text, assistant output, tool input/output, filesystem paths and URL-encoded paths, env/header/token/provider/account/model/agent values, raw ids, titles/display titles, summaries, exception/status text, diagnostics key/value text, raw metadata keys, and raw payload markers beyond the current focused canary coverage.
- Future hardening should add stable pass-scoped token-map tests across a full T0-T6 capture window.
- Future hardening should add join-matrix/drop-reason tests for accepted explicit metadata, accepted inferred child reference, missing lifecycle, missing source message/tool id, status mismatch, ambiguous multiple children, child-only/orphan reference, parent-only child reference, task tool missing message/call id, and `ToolActivities` fallback with no source message id beyond the current representative coverage.
- Future hardening should add DebugHost endpoint tests for disabled-by-default behavior, loopback-only binding, bearer-token requirement, GET-only access, `no-store` response headers, bounded retained history, raw-payload hard-disablement, and separation from general Copy Diagnostics text behavior beyond the current focused endpoint coverage.
- Future hardening should include at least one runtime-fake-server-to-control diagnostic integration test so diagnostic capture exercises runtime projection through control projection instead of bypassing the runtime seam. This was not completed in the current narrowed implementation and still remains supplemental rather than a replacement for live sidecar proof.
- Future hardening should prove the diagnostic surface records detailed sidecar/runtime provenance and chip origin. The current narrowed implementation records chip origin and explicitly limits sidecar provenance to runtime-session presence.
- Future diagnostics docs/runbook should stay updated in the same diagnostics-only slice.
- Future truth-fix acceptance must start with diagnostic reproduction of the live failure, then add deterministic tests for the captured real shape/race, focused runtime/control tests, the fast suite, and live current-RID custom sidecar/provider proof or an explicit blocker.
- Fake-server/source tests cannot prove live sidecar metadata/order/provider task behavior. They are useful only after the live shape is captured or as supplemental regression tests.
- Current narrowed implementation validation is limited to focused DebugHost/headless task-truth tests and diff hygiene; runtime-to-control integration proof, full DebugHost project validation, fast solution validation, GUI validation, and live sidecar/provider proof remain future or blocked as recorded in the ledger.

### Current Diagnostic Decisions And Blockers

- No human product decision is currently needed; the default is DebugHost-first diagnostics.
- Runtime/live proof remains blocked until the operator runs a DebugHost/provider T0-T6 scenario with the implemented task-truth diagnostics and provides the no-text capture JSON.
- No forwarding, permissions, arbitrary sidecar negotiation, or Zellij SampleHost product feature should be added as part of this diagnostics plan.

## Explicit Max-Confidence Review Round For Task-Truth Diagnostics

### Review Lanes

- Architecture/contracts/integration fit: task `session-id-0378`.
- Timing/race/concurrency/state-machine failure modes: task `session-id-0377`.
- Validation strategy/proof quality/fake-vs-live boundary: task `session-id-0376`.
- Security/privacy/redaction/operator safety: task `session-id-0375`.
- DebugHost/operator runbook feasibility and one-pass usability: task `session-id-0374`.

### Synthesized Max-Confidence Findings

- Human decisions: none. DebugHost-first, dev-only, off-by-default task-truth diagnostics remain the conservative default.
- The diagnostics plan is directionally correct but needed stronger one-pass requirements before implementation: append-only transition logs, explicit watermarks/generations, orphan/unkeyed join rows, child-session merge provenance, sidecar/runtime provenance, chip-origin capture, and after-render realization proof.
- The task-truth surface must be purpose-built and sanitized. It must not embed existing general diagnostics DTOs or inherit existing Copy Diagnostics bounded-text behavior.
- The runbook must make task-worktree launch/freshness and concrete endpoint/action names explicit so the operator does not accidentally test protected-root `dev` or export the wrong diagnostic surface.
- A future complete validation plan should prove redaction and drop-reason completeness with canaries, pass-scoped token stability, endpoint safety, and a runtime-to-control diagnostic integration test before treating the diagnostics as fully hardened. The current narrowed implementation did not complete the runtime-to-control integration test before the planned live operator proof; that limitation is explicitly accepted for this diagnostic slice and recorded below.
- Live provider/current-RID sidecar proof remains the only way to prove the real metadata/order shape; fake-server/source tests remain supplemental.

## Corrective Plan After Manual UX Feedback

### Problem With Commit `599d55c`

- The implementation replaced the visible cumulative `Child sessions` navigation section with a separate `Active child tasks` section.
- In the manual UI screenshot, active `task` tool details are visible in the transcript and the menu still shows `Active tools` chips, but there is no obvious clickable child-session navigation from those chips.
- The result removes the user's practical way to click into active child sessions from the pane menu/status area.
- Do not merge `599d55c` as-is without a corrective follow-up.

### Corrected UX Direction

- Keep a single active status surface: `Active tools`.
- Make active `task` tool chips clickable when they have a deterministic `OpenCodeSessionBoundTask.ChildSession` navigation target.
- Do not add or keep a separate `Active child tasks` section; subagent/child tasks are already represented as `task` tools, so the duplicate list adds confusion.
- Non-`task` tools remain status-only/non-navigation unless they later gain a real navigation target.
- If a running task does not yet have a child session id/reference, show it as a normal status chip but not as a navigation affordance.
- Preserve cumulative child-session data and public outputs for compatibility/recovery/history. Corrective max-confidence default is no separate pane-top historical `Child sessions` section unless product explicitly asks for a distinct history surface later.
- Add an explicit `Open child session` action in expanded transcript task details near the call id/title/status metadata when the task has a child session reference.
- Prefer an explicit action over making only the call id clickable, because it is more discoverable, has a larger target, and can carry clear automation/help text.

### Corrective Implementation Handoff

1. Rework or revert the `Active child tasks` flyout section from `599d55c` so the menu does not show duplicate active task and tool lists.
2. Join active tool chips to the normalized session-bound task snapshot by stable task key/tool call id.
3. Add navigation command/metadata to task tool chips only when the joined task has a child session reference.
4. Keep current visual density: no new icons, no new rows, no shell-pane redesign.
5. Add transcript task-detail action `Open child session` for any task detail with a deterministic child session target, including completed historical tasks where available.
6. Preserve navigation event behavior and source compatibility unless max-confidence review identifies a stronger source-name requirement.
7. Preserve cumulative `ChildSessions`, `VisibleChildSessions`, and `ChildSessionsChanged` unless explicitly changed by a reviewed public-contract decision.
8. Update docs/tests to state that task tool chips and transcript task details are child-session navigation entry points.

### Corrective Tests To Plan

- Active `task` chip with known child session is clickable and raises `SessionNavigationRequested` for that child session.
- Active `task` chip without known child session remains visible but does not navigate and has non-misleading automation/tooltip state.
- Non-`task` active tool chip remains status-only.
- Completed transcript task detail with known child session shows `Open child session` and raises navigation.
- Transcript task detail without known child session does not show the action.
- No duplicate active-child list is present when `Active tools` already contains the task.
- Cumulative `ChildSessions` / `ChildSessionsChanged` remain intact.
- Ambiguous/mismatched task/session facts fail closed for navigation.

### Human Decisions

- None required before implementation under the conservative defaults below.
- Only ask again if product explicitly wants a separate pane-top historical child-session list. Default is no separate historical list in this flyout because it recreates the original completed-child-session menu confusion.

## Corrective Max-Confidence Review Round

### Review Lanes

- Product/user outcome and scope boundary: task `session-id-0382`.
- Architecture, contracts, and integration fit: task `session-id-0381`.
- Lifecycle, state, and timing: task `session-id-0380`.
- UX/accessibility/UI precedent and validation: task `session-id-0379`.

### Synthesized Corrective Defaults

- Implement the correction in reusable `src/OpenCodeAvalonia.Controls`, not in Zellij SampleHost or runtime.
- Rework/remove the separate `Active child tasks` section from `599d55c`; do not keep or recreate a duplicate active child-task list.
- Default to no pane-top historical `Child sessions` list in this corrective slice. Preserve cumulative `ChildSessions` / `ChildSessionsChanged` public outputs, but use active task chips and transcript task details as the visible navigation entry points.
- Make `task` active-tool chips navigable only when they have a deterministic child-session target from normalized/fail-closed `SessionBoundTasks`.
- Do not join by `CallId` alone. Stable navigation identity must include the parent/source message id and tool call id from the session-bound task projection.
- Non-`task` tools, missing child-session targets, ambiguous task/session mappings, status mismatches, and incomplete lifecycle facts fail closed and remain status-only/non-navigation.
- Clickable task chips should be real keyboard-focusable buttons or an equivalent accessible button affordance, not pointer-only borders.
- Keep visible chip text dense and familiar, such as existing `task Running`; add navigation-specific tooltip/help/automation only when the chip is navigable.
- Add explicit `Open child session` action in expanded task transcript details for any deterministic task target, including completed/error historical tasks.
- Prefer the explicit transcript action over making only the call id clickable because it is discoverable, larger, and can carry clear automation/help text.
- Preserve existing `SessionNavigationRequested` behavior and source string `child-session` unless a separate public-contract review approves changing it.
- Ensure late-arriving child-session facts update chip navigation and transcript detail actions on `Transcript`, `ToolActivity`, `Capabilities`/`Children`, reset, and session-switch paths.
- Account for transcript render caching: the child-session action target must either participate in render cache invalidation/fingerprint or be applied by a post-render decoration path with property notifications.
- Update docs away from current `Active child tasks` menu semantics to say active task chips and transcript task details are child-session navigation entry points.

### UI Affordance Precedent Brief Addendum

- This corrective work changes visible action semantics for active tool chips and transcript task details, so this addendum supersedes the earlier `Active child tasks` section brief.
- Recommended pattern: no new icons, no new flyout section, no new shell chrome, no extra pane rows.
- Active chip pattern: existing compact task chip text remains; navigable task chips expose button semantics, focus, and action-oriented automation/help such as `Open child session` or `Open child session for task`.
- Transcript pattern: add an explicit text action `Open child session` near existing task metadata/action rows for deterministic task targets.
- Rejected patterns: separate `Active child tasks` section, restored completed-child history list in the pane-top menu, icon-only navigation, call-id-only click target, hover-only affordance, SampleHost-specific pane chrome.
- Accessibility requirements: keyboard activation, visible focus, stable non-empty automation name, tooltip/help as supplementary only, no hover-only required action, and non-navigable chips must not advertise navigation.
- Manual GUI/accessibility validation remains not run unless explicitly authorized.

### Material Risks To Handle In Implementation

- Current branch state from `599d55c` still contains the wrong separate `Active child tasks` section and docs claiming that behavior; the implementation must rework those changes, not build on them as-is.
- Current active tool chip view items lack stable message identity and navigation target; implementation likely needs an internal view item/projection that carries the deterministic session-bound target.
- Current transcript render/cache flow does not include session-bound-task target facts, so adding a transcript action can be stale unless cache invalidation or post-render decoration is handled deliberately.
- Plan sections below named as superseded are historical only and must not drive implementation.

## Superseded Max-Confidence Review Round From Active-Child Menu Attempt

### Review Lanes

- Product/user outcome and scope boundary: task `session-id-0386`.
- Architecture, contracts, and integration fit: task `session-id-0385`.
- Edge cases, state, lifecycle, and timing: task `session-id-0384`.
- Validation strategy plus UX/accessibility/UI precedent: task `session-id-0383`.

### Superseded Decisions And Defaults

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

### Superseded Human Decisions

- None required before implementation under the conservative defaults above.
- Only ask product/user if they want a different semantic than status-authoritative active tasks, such as removing a task as soon as any output appears while status remains `Running`, or preserving historical child-session navigation in the same menu section.

### Superseded Material Gaps, Blockers, And Ambiguity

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

## Superseded Implementation Sketch From `599d55c`

Implementation was later authorized for the bounded active-child-task menu slice, but manual UI feedback superseded this direction because it created duplicate active surfaces and removed the navigation affordance the user expected.

Recommended smallest coherent implementation:

1. Add a menu-specific active child task/session projection in `OpenCodeControlViewModel` rather than reusing `VisibleChildSessions` directly.
2. Feed that projection from the normalized session-bound task snapshot, filtered to `task.IsActive` (`Pending`/`Running`) and capped to the existing `MaxVisibleChildSessionsInMenu` count.
3. Keep the existing cumulative `ChildSessions`/`ChildSessionsChanged` API behavior intact.
4. Update the projection on the same control paths that can change `SessionBoundTasks` (`Transcript`, `ToolActivity`, `Capabilities`/`Children`) and avoid reading a stale previous `control.SessionBoundTasks` snapshot during view-model sync.
5. Add separately named view-model properties such as `VisibleActiveChildTaskSessions`, `ShowActiveChildTasks`, and `ActiveChildTaskOverflowText` unless a tighter local naming pattern emerges during implementation.
6. Before changing visible labels, automation text, or overflow wording, produce a UI Affordance Precedent Brief; likely wording is `Active child tasks` rather than `Child sessions` if the section becomes active-only.
7. If the menu button still raises `SessionNavigationRequested`, pass the session-bound task's `ChildSession` as the navigation target and preserve source `child-session` unless public contract review accepts a more specific source value.
8. Avoid any SampleHost-only workaround; every pane uses the reusable `OpenCodeControl` menu.

Do not use this section as the next implementation plan except as historical context for what needs to be reworked or reverted.

## Validation Plan For Future Implementation

- The bullets below are historical validation requirements for corrective UI work and remain useful for control projection, but the current next implementation is the state-metadata runtime/parser cleanup.
- Current state-metadata implementation validation must add focused runtime tests proving:
   - `part.state.metadata.sessionId` and `sessionID` publish child references and `ChildTaskLifecycles` before `/children` has source ids;
   - `state.metadata.sessionId` without parent metadata uses active parent context;
   - matching parent metadata is accepted and mismatched parent metadata fails closed;
   - state metadata wins over conflicting top-level metadata;
   - top-level metadata is accepted only as legacy fallback if retained;
   - `/children` rows without canonical metadata do not create lifecycle/navigation truth;
   - `/children` rows can enrich a state-metadata-bound child by child id without overwriting source message/tool-call identity;
   - metadata-before-children, children-before-metadata, `message.part.updated`, `session.diff`, and parent-child lifecycle refresh paths converge.
- Add focused control/runtime-to-control tests proving metadata-derived `SessionBoundTasks` drive active task chip navigation, transcript `Open child session`, `TaskStarted`, and `TaskFinished`, while missing/ambiguous/conflicting facts remain status-only/fail-closed.
- Add focused Zellij SampleHost tests before removing sample paths: All Active and Fixed Recent must not open/assign panes from child-session-only facts unless an explicitly retained legacy recovery path is tested and documented.
- Add DebugHost task-truth tests if metadata-shape diagnostics are added, including redaction canaries for raw metadata keys/values and conflicting raw ids.
- Add focused control tests proving:
   - no visible/named duplicate `Active child tasks` section remains;
   - active `task` chip with deterministic child-session target is keyboard/click navigable and raises `SessionNavigationRequested` for that child session;
   - active `task` chip without a deterministic child-session target remains visible but does not navigate or advertise navigation;
   - non-`task` active tool chip remains status-only;
   - ambiguous/mismatched/missing task-session facts fail closed for chip navigation;
   - late child-session target arrival updates existing chip navigation without requiring message text changes;
   - completed/error transcript task detail with deterministic child-session target shows `Open child session` and raises navigation;
   - transcript task detail without deterministic child-session target omits the action;
   - transcript action remains correct after render-cache reuse, reset, and session switch;
   - cumulative `control.ChildSessions` / `ChildSessionsChanged` still publish child-session references for compatibility.
- Run the exact new/changed `OpenCodeAvalonia.Controls.Tests` tests.
- Run the exact new/changed `OpenCodeAvalonia.Runtime.Tests` task metadata tests.
- Run the exact new/changed DebugHost task-truth diagnostics tests if diagnostics change.
- Run the exact new/changed Zellij SampleHost tests if sample cleanup changes.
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
- [x] Superseded lane: implemented separately named `ActiveChildTasks` / `VisibleActiveChildTasks` menu projection while leaving cumulative `ChildSessions` / `ChildSessionsChanged` behavior intact.
- [x] Superseded lane: ensured active projection sync received the current normalized/fail-closed session-bound task snapshot on `Transcript`, `ToolActivity`, and `Capabilities`/`Children` paths instead of reading a stale previous control property or raw projected list.
- [x] Superseded lane: bound the session flyout to the active-only projection and kept navigation targeting the child session with source `child-session`.
- [x] Superseded lane: added focused implementation tests for active shown, completed/error hidden, raw child-session hidden, ambiguous different-child task key hiding, duplicate same-child de-duplication, cumulative compatibility, overflow wording/count, transition clearing, and navigation source preservation.
- [x] Superseded lane: updated durable docs for visible menu semantics.
- [x] Superseded lane: ran focused validation and recorded exact results in that implementation lane.
- [x] Later lane: performed final validation/handoff commit for `599d55c`.
- [x] Recorded manual UX feedback that `599d55c` removed/replaced required child-session navigation.
- [x] Recorded corrective plan: clickable task tools plus explicit transcript `Open child session`, no duplicate active-child list.
- [x] Ran four read-only max-confidence review lanes on the corrective plan.
- [x] Synthesized corrective max-confidence findings and UI precedent addendum into this plan.
- [x] Committed the corrective max-confidence plan update as durable handoff if safe.
- [x] Confirmed corrective UI Affordance Precedent Brief Addendum and implemented without new icons, new flyout sections, new shell chrome, extra pane rows, or SampleHost-only workarounds.
- [x] Removed the visible/named duplicate `Active child tasks` flyout section from the corrective implementation path.
- [x] Made deterministic active `task` chips in `Active tools` keyboard-focusable navigation buttons using normalized `SessionBoundTasks`; non-task/missing/ambiguous/mismatched facts fail closed as status-only chips.
- [x] Added transcript `Open child session` action for deterministic session-bound task targets, including completed/error task details, with post-render target updates for late arrival/removal and render-cache reuse.
- [x] Preserved cumulative `ChildSessions`, `VisibleChildSessions`, `ChildSessionsChanged`, and `SessionNavigationRequested` source `child-session` behavior.
- [x] Added focused corrective tests for duplicate-section removal, chip navigation/non-navigation, non-task status-only chips, ambiguous/mismatched fail-closed behavior, late target arrival, completed/error transcript navigation, no-target transcript omission, render-cache/session-switch behavior, and cumulative outputs.
- [x] Updated durable docs for corrected child-session navigation behavior.
- [x] Ran focused corrective validation and recorded exact results.
- [x] Committed corrective implementation as `530621c` after focused and fast-suite validation.
- [x] Recorded manual live validation failure on the task branch: active task chips are visible but not clickable, and transcript task details do not show `Open child session`.
- [x] Recorded next-task diagnostics goal: determine what DebugHost/control/runtime data capture is needed to inspect real task/tool/session joins without turning Zellij SampleHost into a diagnostics surface.
- [x] Recorded deep investigation findings for candidate truth sources, live failure interpretation, protocol/timing model, and runtime/control/view theory tree.
- [x] Recorded future diagnostics plan with redacted schema sections, join matrix, capture timeline, drop reason ladder, capture point map, and operator runbook.
- [x] Recorded validation/proof strategy distinguishing diagnostics-only acceptance from future truth-fix acceptance.
- [x] Recorded that no product fix is claimed by the diagnostics plan update and that product tests are not run for this docs-only update.
- [x] Ran explicit max-confidence review with five read-only `investigate` lanes for architecture, race/concurrency, validation/proof, security/redaction, and DebugHost runbook feasibility.
- [x] Synthesized max-confidence findings into stronger diagnostics requirements: sidecar provenance, append-only transition logs, sequence/generation watermarks, orphan/unkeyed join rows, child-session merge provenance, purpose-built sanitized DTOs, concrete endpoint/action names, task-worktree launch freshness, redaction canaries, and runtime-to-control diagnostic integration tests.
- [x] Implemented purpose-built no-text task-truth diagnostics DTOs in Controls with pass-scoped opaque tokens, current-state runtime source/lifecycle/control/view/join sections, candidate terminal reasons, chip origin, task-detail action state, watermarks, and explicit limitations.
- [x] Added DebugHost task-truth capture state, `GET /debug/task-truth/latest`, `GET /debug/task-truth/export`, locator URLs, startup examples, and the Debug Log `Copy Task Truth JSON` action per the supplied UI brief.
- [x] Preserved product behavior: task-truth capture is passive/current-state only, does not trigger `/children` refresh, does not change navigation/session semantics, and does not expose new public Core contracts.
- [x] Updated task-truth runbook/current-state docs and this active plan with implementation status, limitations, and manual live-proof blocker.
- [x] Added focused DebugHost/headless tests for endpoint safety, redaction canaries, token stability, button placement/accessibility/tooltip, and accepted/drop/orphan/fallback join rows.
- [x] Ran focused diagnostics validation and recorded exact result.
- [x] Applied review-required diagnostics corrections: diagnostics-HTTP-gated copy action, locked token map, status-mismatch/ambiguous/no-false-chip join reasons, history-limit row bounding, fixed validation wording, fixed non-runtime taxonomy, and no-store error responses.
- [x] Applied final required diagnostics review fixes: full current-state view counts in watermarks despite bounded row collections, focused watermark coverage, future/current validation wording reconciliation, and generic task-truth exception failure text.
- [x] Verified the assigned task worktree root/branch/status before the SidecarEnsure tooling-hardening lane.
- [x] Added minimal internal SidecarEnsure test seams for current RID, Windows-host detection reuse, and temp-root isolation so Linux tests can exercise Windows-local Bun workspace logic without real Bun or Windows.
- [x] Refactored current-RID Bun install/build into a helper and tracked whether the Windows-local copied workspace was reused versus refreshed/fresh.
- [x] Implemented one refresh/retry for reused Windows-local Bun workspace install/build failures only, with clear stale/corrupt and retry-failure messages and no global Bun cache deletion.
- [x] Added focused fast Runtime.Tests for corrupt reused workspace refresh/retry success, repeated failure stopping after one refresh, and fresh workspace failure not retrying.
- [x] Updated current-state, workflow launcher playbook, and this active plan for the hardening and operator retry expectation.
- [x] Recorded live task-truth capture evidence from T0/T2/T5 and retained diagnostic-window query.
- [x] Recorded the core deduction: OCA sees parent-child session membership but lacks the specific parent task tool invocation to child session mapping.
- [x] Recorded next research handoff to inspect upstream OpenCode CLI and OpenCode Desktop before designing any OCA fallback.
- [x] Recorded upstream task metadata truth: parent `task` tool part `state.metadata.sessionId` is canonical for child session binding, while `/children` rows are membership/enrichment/bootstrap data only.
- [x] Recorded four-lane cleanup/refactor planning synthesis across runtime/parser, controls/sample, diagnostics/tests/docs, and architecture/product-boundary lenses.
- [x] Ran formal max-confidence planning review with five repo-only read-only lanes and no subagent questions.
- [x] Recorded max-confidence refinements: stale scope clarification, parent metadata optional/default rule, state/top-level conflict policy, exact runtime/control/sample/diagnostics test matrix, conservative sequencing, and no-human-decision status.
- [x] Implementation lane: added/updated focused runtime tests for state-metadata-first task binding, top-level fallback compatibility, `/children` non-authority, and child-row enrichment of metadata-bound references.
- [x] Implementation lane: changed runtime task metadata extraction/lifecycle publication to use state metadata first, active parent context when metadata parent is absent, parent metadata mismatch fail-closed behavior, and no `/children` source-id-first lifecycle creation.
- [x] Implementation lane: updated current-state and control-contract docs for implemented source behavior without claiming current-RID/manual proof.
- [x] Implementation lane: ran focused runtime metadata validation and `git diff --check`; both passed.
- [x] Review-fix lane: removed unused old `/children` lifecycle inference helpers, reconciled stale plan wording, and reran focused runtime metadata validation plus `git diff --check`; both passed.
- [x] Follow-up docs-only lane: investigated upstream CLI, upstream Desktop/App, and OCA runtime/control timing with three read-only agents constrained to this task worktree.
- [x] Follow-up docs-only lane: verified upstream source paths directly and recorded the deterministic timing model: parent task part may start provider-only, `ctx.metadata(...)` publishes `message.part.updated` with `state.metadata.sessionId`, and persisted `session.messages` is catch-up/bootstrap.
- [x] Follow-up docs-only lane: identified the likely OCA source-level gap as pending-live provider-only tool parts shadowing route-richer task metadata during refresh merge, not a need for non-deterministic `/children`/order/title/agent matching.
- [x] Follow-up docs-only validation passed: `git diff --check`, Markdown conflict-marker scan, and targeted stale top-status wording scan.
- [x] Route-refresh implementation lane: added the pending-live catch-up helper for route-richer same task parts with authoritative task metadata, plus focused regression coverage for provider-only live rows followed by `session.messages` route metadata catch-up.
- [x] Route-refresh implementation lane: updated current-state and this plan, ran focused runtime metadata validation, and reran `git diff --check`; both passed.
- [x] Route-refresh review-correction lane: removed route-richer metadata from caught-up pending-part clearing and moved safe authoritative metadata adoption into the pending live merge path so newer live terminal task state remains preserved until a true route catch-up.
- [x] Route-refresh review-correction lane: added stale-route-versus-terminal-live and mismatched/self route metadata regressions, reran focused runtime metadata validation (Passed: 14, Failed: 0, Skipped: 0), `git diff --check`, and unresolved-conflict scan.
- [x] Metrics/fix lane: added provider-only active task metadata repair by queueing the existing child-lifecycle route reconcile, added runtime task metadata transition recording for live SSE, route message load, and route metadata adoption, exposed the redacted bounded `transitionLog` in Task Truth, and added focused runtime/debug-host assertions for the new metrics surface.
- [x] Metrics/fix lane: ran focused runtime and DebugHost task-truth tests, reran the fast solution suite with a longer timeout after the first timeout, and recorded validation results.
- [x] Recorded operator live proof after the repair/transition-log lane showing route repair runs while tasks are active, two of three running tasks bind, and the remaining provider-only row lacks authoritative `state.metadata.sessionId`/`sessionID` in repeated route/SSE observations.
- [x] Completed online/source review of OpenCode `v1.17.0` through `v1.17.3` release notes and relevant `task.ts`/`prompt.ts`/UI source paths; no evidence found that official 1.17.x alone fixes authoritative running-task child-session metadata omission.
- [x] Read-only upstream source trace identified the concrete silent-drop candidate where `TaskTool.execute` metadata publication can call `processor.updateToolCall` before `ensureToolCall` registers the tool call, causing the metadata update to return `undefined` without publishing `message.part.updated`.
- [x] Documented the future upstream/custom-sidecar diagnostic proof plan, required DebugHost Task Truth copy/export workflow, expected proof/disproof patterns, and likely upstream fix shape without implementing diagnostics or changing product behavior.
- [x] Upstream diagnostics implementation lane: added the bounded redacted sidecar task metadata trace at `TaskTool.execute`, `ctx.metadata`, `updateToolCall`, `ensureToolCall`, and provider `tool-call` running-update points.
- [x] Upstream diagnostics implementation lane: added Task Truth `upstreamTaskMetadataTrace` export, token remapping, proof-oriented terminal reasons, focused redaction/bounding test coverage, and docs/current-state updates.
- [x] Upstream diagnostics implementation lane: created local upstream submodule commit `ca0710c44bcf49fa1562d040c48d03f04d4ccdf1` and updated the parent expected fork commit constants to match.
- [x] Upstream diagnostics implementation lane: focused DebugHost Task Truth tests passed (9/9); `git diff --check` passed for parent/submodule before upstream commit; upstream TypeScript validation was blocked because `bun` is unavailable.
- [x] Live proof documentation lane: recorded captures `capture:23` and `capture:24` as decisive proof that failed rows publish child-session metadata before tool-call registration, hit `processor.updateToolCall.miss`, record `task.metadata.update.no-registered-toolcall`, later create the tool row, and then receive provider running updates with no `state.metadata.sessionId`.
- [x] Live proof documentation lane: recorded the good-row control case showing `ensureToolCall` existed before metadata publication, `processor.updateToolCall.success` set `stateMetadataChildSessionPresent=true`, and OCA published/navigated the task row, ruling out OCA UI/projection as the primary failure.
- [x] Live proof documentation lane: added `docs/architecture/task-metadata-drop-bug.md` as a compact durable reference and linked it from current-state and repo-map.
- [x] Upstream-versus-customization investigation lane: compared official/local `v1.16.2` source base, official upstream `v1.17.3`, current upstream `dev`, and the OCA custom diff to `ca0710c44`; documented that the bug exists in official upstream source and OCA custom changes only add diagnostics/instrumentation around it.
- [x] Docs-only proper-fix analysis lane: documented real synchronization options without implementing them, including register-before-local-tool-execution, exact child-session origin persistence, exact pending update replay, AI SDK lifecycle-hook caveats, processor-owned tool execution, native runtime coverage, first-class metadata/progress events, and rejected non-fixes.
- [x] Golden-plan docs-only lane: added `docs/architecture/task-metadata-fix-golden-plan.md` as the locked implementation route: Options 1 and 2 first, Option 3 only if exact-id validation still fails, Options 5/7 rejected for this fork fix, and DebugHost Task Truth copy-JSON proof required before success claims.
- [x] Option 1 implementation lane: added upstream `SessionProcessor.Handle.registerToolCall(...)` and invoked it from `SessionTools.resolve(...)` before local tool execution so `ctx.metadata(...)` can update an existing exact tool row.
- [x] Option 2 implementation lane: persisted exact child-session `metadata.taskOrigin` from `TaskTool.execute(...)` on create/reuse and updated OCA runtime parsing so `/children` rows bind tasks only when that exact tuple is present, while legacy top-level `/children` source ids and parent-only child rows remain non-authoritative.
- [x] Diagnostics implementation lane: extended upstream redacted task metadata trace and DebugHost Task Truth copy JSON with register-before-execute, child-origin persistence/reuse, source-message tokens, and origin tuple presence booleans.
- [x] Focused validation lane: runtime exact-origin/legacy-source/ambiguity/background task tests passed (4/4), DebugHost Task Truth diagnostic test class passed (9/9), upstream `git diff --check` passed, and upstream `bun typecheck` was attempted from `packages/opencode` but blocked because `bun` is not installed.
- [x] Pre-cleanup parent validation lane after committing gitlink `7e9b8598822094a95313fbb4bd2c5f1f808daa79`: sidecar expected-commit filter passed in Runtime.Tests (50/50) and fast solution suite `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed (1347/1347). This evidence is superseded for final handoff by the later cleanup gitlink `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f`; final post-cleanup parent validation passed in `plans/2026-06-11-session-menu-active-tasks-cleanup-plan.md`.
- [x] Cleanup planning lane: user approved follow-up commits rather than history rewriting and recorded the cleanup scope in `plans/2026-06-11-session-menu-active-tasks-cleanup-plan.md`.
- [x] Cleanup implementation lane: removed dead old child-session menu VM projection state, made `ShowChildSessions` gate existing task child-session navigation affordances, removed the temporary upstream task-specific `taskMetadataTrace` schema/call sites, simplified Task Truth to OCA-side join/transition facts, removed speculative exact-origin parser aliases not produced by the upstream fix, and documented DebugHost one-control navigation debt plus live metadata catch-up boundaries.
- [x] Cleanup upstream lane: created local upstream submodule commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` (`fix: minimize task metadata diagnostics`) after upstream `git diff --check`; upstream `bun typecheck` remains blocked because `bun` is not installed.
- [x] Cleanup validation/docs lane: parent cleanup commit `8e9dd662be96014f382a707e395f5cf05af7d029` records gitlink `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f`, fast solution validation passed after that gitlink commit, and follow-up docs reconciliation is tracked in `plans/2026-06-11-session-menu-active-tasks-cleanup-plan.md`.

## Manual Blocker And Bypass Ledger

- No manual GUI launch authorized; implementation uses source/headless tests only and manual visual review remains not run.
- No runtime sidecar or provider credentials required for this investigation.
- Product/control/test implementation was authorized for the corrective clickable child-session navigation scope only.
- Visible label, automation text, chrome, or affordance wording changes were unblocked by the UI Affordance Precedent Brief supplied in the implementation prompt; no new icons/chrome/control slots were added.
- Commit `599d55c` is a local handoff commit but is not approved for merge as-is after manual feedback.
- Corrective visible UI implementation is unblocked by the UI Affordance Precedent Brief Addendum above, but manual GUI/accessibility validation remains not run unless explicitly authorized.
- Commit `530621c` is a local handoff commit with passing source tests but live manual behavior is still incomplete; do not treat it as user-accepted until diagnostics explain the missing real navigation targets.
- Next task may require operator-run DebugHost or app capture; agent-run GUI launch remains blocked unless explicitly authorized for that exact launch.
- Runtime/live proof remains blocked until an operator runs the DebugHost/provider T0-T6 task-truth scenario from this task worktree and provides the no-text task-truth JSON.
- No human product decision is currently needed for the diagnostic direction; the default is DebugHost-first diagnostics.
- This diagnostics-only implementation intentionally does not implement product fixes, forwarding/permissions behavior, sidecar negotiation, provider/account UI, Zellij SampleHost diagnostics/product UI, or live sidecar/provider proof.
- Explicit max-confidence review found no human decision needed before the diagnostics-only slice; live provider/current-RID proof remains blocked until an operator runs the DebugHost/provider scenario with the implemented task-truth capture.
- Task-truth now records a bounded redacted transition log for task metadata timing, but it remains memory-only and bounded to the current DebugHost/runtime process; manual/current-RID proof still requires a fresh operator capture from the exact task worktree build under diagnosis.
- A full runtime fake-server-to-control task-truth integration test was not added in this slice; current tests exercise DebugHost endpoint safety plus a headless control-backed fake session with representative control/view join/drop rows. Add a runtime fake-server path after the live shape or a narrowed runtime fixture is available.
- This final diagnostics review lane reran only the focused `FullyQualifiedName~TaskTruth` DebugHost test filter (Passed: 8, Failed: 0, Skipped: 0) and `git diff --check`; it did not rerun the full DebugHost test project or fast solution suite by user scope.
- SidecarEnsure Windows-local Bun workspace hardening is source/test proved only in Linux-hosted fake-process tests. Live `debug-windows.cmd` and GUI proof remain not run because launchers are operator-owned unless explicitly authorized; the operator should rerun `debug-windows.cmd` after this lane lands.
- The hardening intentionally does not implement task-truth/product navigation fixes, forwarding, permissions, sidecar negotiation, provider/account UI, Zellij UI, or launcher redesigns.
- Live DebugHost task-truth proof has now narrowed the failure to missing child-session source message/tool-call binding; exact raw/upstream cause remains unresolved because retained diagnostic-window raw details overflowed.
- Next implementation lane should use the upstream task metadata truth recorded above and must not implement order-based, parent-only, title, or agent guessing.
- Runtime parser/lifecycle source implementation is present in this worktree with focused validation passing, and post-cleanup fast-suite validation passed after the final gitlink commit. Live DebugHost/provider proof remains operator-owned; do not claim the live navigation bug is fixed from source tests alone.
- Post-fix live observation shows metadata-bound task rows can become navigable, but rows with only provider metadata (`openai.itemId`) remain non-deterministic. The remaining live gap is likely timing/metadata propagation for visible running task rows before OpenCode task metadata arrives, or a missing later merge when it arrives; capture metadata-source transitions before considering any non-deterministic fallback.
- The follow-up route-refresh implementation fixes the suspected pending-live route-shadowing path in source/fake-server coverage, but manual/current-RID provider proof remains required before claiming the operator-observed live navigation bug fixed.
- Manual/operator live proof remains required after implementation; this lane does not run GUI/app launches.
- Formal max-confidence planning found no human decision required before implementation. Subagents were repo-only/read-only and did not ask user questions.
- This review-fix lane did not stage, commit, push, merge, create branches/worktrees, run the fast suite, run live sidecar proof, or launch GUI/app validation.
- OpenCode 1.17.x online/source review is evidence only, not an implemented sidecar update or runtime proof. It found no approved replacement for OCA's fail-closed rule when a running `task` row lacks authoritative `state.metadata.sessionId`/`sessionID`.
- A human/product decision is now required before adding any provisional fallback. The only candidate discussed so far is a tightly scoped, provenance-tagged 1:1 fallback for exactly one unbound active task plus exactly one orphan child under the same parent, replaced by authoritative metadata if it later arrives; this fallback is not approved by the current plan.
- Upstream/custom-sidecar diagnostics were implemented and used for proof in local commit `ca0710c44bcf49fa1562d040c48d03f04d4ccdf1`; cleanup commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` removed the temporary upstream task-specific trace while keeping the functional metadata fix.
- Upstream TypeScript validation is blocked in this WSL agent environment because `bun` is not installed; no upstream `bun run typecheck`, `bun test`, or sidecar rebuild proof is claimed yet.
- The new upstream submodule commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` is local in this worktree and must be published/fetchable from the approved upstream remote/ref before parent integration closeout.
- Task Truth remains redacted and easy for the operator to provide through `Copy Task Truth JSON`; it must not require manual log-file, SQLite, cache, or sidecar stdout spelunking. The upstream task-specific trace section is no longer part of the current diagnostic schema.
- The exact live bug is proven and an upstream/source monotonic-metadata fix is now implemented in local source, but no rebuilt current-RID sidecar artifact, live provider proof, or manual DebugHost copy-JSON success capture is claimed yet.
- Source-level comparison proves the race is inherited from official upstream OpenCode source semantics rather than introduced by this repo's custom sidecar changes. Runtime frequency in an unmodified official upstream binary remains not run/not proven.
- The proper-fix hierarchy has source implementation for Options 1 and 2 only. No sidecar rebuild, upstream publish, official-binary smoke test, GUI launch, or runtime provider validation is claimed by this lane; source validation passed after the parent gitlink commit.
- The golden plan now records source implementation status and still requires DebugHost copy-JSON proof before product success claims; Option 3 remains unimplemented unless exact-id validation after Options 1 and 2 fails.
