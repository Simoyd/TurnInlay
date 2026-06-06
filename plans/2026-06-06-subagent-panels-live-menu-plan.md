# Subagent Panels Menu And Live Child Discovery Follow-Up Plan

## Status

- Phase: focused needs-fix repair implemented after review/validation; subagent slot persistence, direct slot workspace-retarget guard, failing slot guard test, and stale plan wording are repaired in this lane, with validation evidence updated below.
- Last updated: 2026-06-06.
- Worktree/branch: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-subagent-panels-live-menu` on `ai/subagent-panels-live-menu`.
- Current confidence: high for the UI direction because the visible header-button/settings-dialog path is implemented with headless tests; medium-high for the live-update runtime fix because focused fake-server/source tests prove deterministic `task` metadata publication and richer same-session updates, while live current-RID sidecar proof remains blocked/not run.
- Next action: coordinator-owned review, broader/final validation, and local task-branch commit/handoff if this repair is accepted; this focused lane intentionally did not run live sidecar proof, GUI smoke, commit, push, merge, or cleanup.

## Goal

Fix the current Zellij SampleHost `Subagent Panels` experience so operators can discover/configure it from a visible per-pane affordance and watch spawned subagent panels attach/live-update as soon as upstream exposes deterministic task child-session metadata.

## Scope

- Sample-local Zellij SampleHost UX under `samples/OpenCodeAvalonia.ZellijSampleHost` and focused tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Runtime/control child-session normalization only where needed to expose deterministic upstream `task` tool metadata as existing `OpenCodeSessionReference`/`ChildSessions` facts.
- Preserve the already-landed fixed-recent source-pane slot concept and monitor-only child pane attach path.
- Keep changes within the control-first boundary: reusable runtime/control seams belong under `src/`; sample pane/menu composition stays under the Zellij sample.

## Out Of Scope

- No broadening beyond the reported review/validation repairs and directly necessary tests/docs.
- No all-active mode implementation or implication; all-active remains unavailable pending reliable active-turn start/finish facts for child sessions.
- No provider/account UI, archive/reopen, destructive delete/kill/retention, embedded editor/browser/viewer/terminal panes, or sample orchestration layer.
- No GUI/app launch, sidecar setup, push, merge, cleanup, or protected-root feature edits.

## Authority And Inputs

- `AGENTS.md`: WSL task-worktree flow, product/sample boundary, plan/ledger requirements, validation reporting, and no agent-run GUI smoke by default.
- `plans/README.md`: plan routing and plan-file conventions.
- `docs/architecture/current-state.md`: current Zellij SampleHost state and explicit note that source-owned fixed-recent Subagent Panels are landed while all-active remains unavailable.
- `plans/2026-06-05-panel-fork-subagent-panels-plan.md`: predecessor implementation record for pane movement, fork-to-panel, monitor-only child panes, and fixed-recent source-owned slots.
- User-provided read-only UX precedent verdict for this task.
- User-provided read-only technical verdict for task-tool metadata/live child discovery.

## Investigation Findings

### Current UX Problem

- Current Subagent Panels configuration is hidden behind right-click on a combined `Workspace and Subagent Panels` pane button.
- Existing tests confirm the current menu shape exposes hard-coded `Fixed recent 2` and `Fixed recent 3` options plus a confusing disabled all-active option.
- Combining workspace editing and Subagent Panels in one button/context path makes the feature hard to discover and hard to operate by keyboard.

### UI Affordance Precedent Brief

- Use a separate visible per-pane `Subagents...` button in the existing pane header action slot, near the close button.
- Add no extra row and preserve current pane/header density.
- Left-click and keyboard activation open a small settings flyout/dialog; remove the right-click-only path and stop combining Subagent Panels with Workspace.
- Flyout/dialog contents: header `Subagent Panels`, short explanation, `Off` / `Fixed recent`, bounded Avalonia `NumericUpDown` count, Apply/Cancel, and a static note that all-active is unavailable pending reliable active-turn facts.
- Suggested fixed-recent count bounds: `1..12`.
- Do not guess new iconography, Unicode glyphs, emoji, or new chrome outside the existing header action slot.

### Current Live-Update Problem

- Subagent panels currently attach late because fixed-recent slots receive deterministic child references only after child sessions are represented by existing child-session rows or refreshed `/children` facts.
- The user goal is to watch subagents working live, so the source pane must surface child-session references while upstream still emits the running task tool part.

### Technical Root-Cause Hypothesis

- Upstream `task` tool execution creates a child session early and emits `sessionId`/`parentSessionId` metadata on the running `task` tool part through `message.part.updated`.
- OpenCodeAvalonia currently treats generic tool metadata mainly as display/detail data and extracts child references from normalized child-session message parts or `/children` refresh.
- Therefore the sample's existing `ChildSessionsChanged`/slot-attach path likely receives child references only after the subagent has progressed far enough to become a child row or route refresh result.

### Minimal Honest Runtime Direction

- Normalize `tool == "task"` part metadata containing deterministic `sessionId` and compatible `parentSessionId` into `OpenCodeSessionCapabilities.ChildSessions` as soon as the metadata appears.
- Preserve existing child-session reference semantics: `OpenCodeSessionReference.SessionId` is required; parent/session/source message/tool identifiers should be populated when known; ambiguous/missing metadata must fail closed.
- Raise the existing child-session change path so the sample can attach fixed-recent slots by `ExistingSessionId` immediately.
- Once attached, rely on existing runtime/control streaming for that child session; still validate instead of claiming live sidecar proof from source reasoning alone.

## Implementation Phases

### Phase 1 - UX Revamp

- Add a distinct visible `Subagents...` pane-header button in the existing action slot, near close, without adding rows or loosening density.
- Keep Workspace target/path editing on its own existing path; remove Subagent Panels from Workspace/help/tooltips/context behavior.
- Implement a small settings flyout/dialog with `Off`, `Fixed recent`, bounded count `1..12`, Apply, Cancel, and an explanatory all-active-unavailable note.
- Preserve current fixed-recent state when opening the settings surface; Cancel must leave state unchanged.

### Phase 2 - Live Child Discovery

- Locate the protocol path that applies `message.part.updated` and parses tool parts.
- Add focused parsing/normalization for upstream `task` tool metadata with `sessionId`/`parentSessionId`.
- Merge discovered task child references into current capabilities/child-session references without duplicating existing `/children` or child-row references.
- Trigger existing `ChildSessionsChanged`/sample observation so fixed-recent slots attach immediately by `ExistingSessionId`.

### Phase 3 - Focused Tests

- Update/add Zellij SampleHost tests for the visible `Subagents...` button and settings behavior.
- Add runtime/control tests proving `task` metadata from a running part becomes a child-session capability and raises the existing child-session notification path.
- Add sample tests proving a fixed count such as `4` is selectable and produces four fixed-recent slots/placeholders.

### Phase 4 - Validation And Handoff

- Run docs-only checks for this plan/index if only docs changed.
- For implementation, run focused tests first, then the fast suite or risk-targeted tests required by touched runtime/control/sample areas.
- Do not launch GUI/app smoke unless explicitly authorized; record manual UI validation as not run or blocked when applicable.
- Commit completed implementation work locally on the task branch after validation in the implementation lane.

## Acceptance Criteria

- A visible per-pane `Subagents...` button exists in the pane header action slot and can be activated without opening the Workspace menu.
- Subagent Panels configuration no longer requires right-click and no longer hides under `Workspace / Panels...`.
- The settings surface supports `Off` and `Fixed recent` with a bounded numeric count, including a tested value of at least `4`.
- Invalid/out-of-range counts fail closed or clamp according to an explicit tested rule; they must not create unstable pane counts.
- All-active is shown only as explanatory unavailable text, not as a selectable action or promised capability.
- The UI remains dense at narrow widths: no extra header row, no new broad chrome, and no layout-affordance drift outside the existing pane header slot.
- Runtime/control normalize deterministic running `task` tool metadata into child-session facts early enough for the sample's existing fixed-recent slot path to attach by `ExistingSessionId` before the subagent finishes.
- Duplicate child references from task metadata, child rows, and `/children` refresh are de-duplicated by session identity.
- Later valid task metadata for the same child session can richen title/agent/model instead of being blocked by first-writer-wins dedupe.
- Ambiguous task metadata does not populate a subagent slot.
- Source-owned monitor-only subagent slots do not expose workspace retargeting and cannot be configured as Subagent Panels sources.
- Changes remain sample-local except for the reusable runtime/control child-session fact seam; no sample orchestration layer is added.

## Validation Plan

### Setup-Lane Validation

- `git diff --check`.
- Conflict-marker scan over edited Markdown in `plans/`.
- Targeted stale-wording scan for accidental sample-orchestration or sidecar claims.
- Product build/tests: not applicable for this setup lane because product code/tests are untouched.

### Implementation-Lane Validation Expectations

- Focused `OpenCodeAvalonia.ZellijSampleHost.Tests` for visible button, no right-click requirement, settings count `4`, out-of-range behavior, all-active explanatory non-action, density/narrow-width behavior, and sample-local boundary.
- Focused runtime/control tests for task metadata child-session normalization and `ChildSessionsChanged` propagation.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after implementation unless a narrower repo-approved validation route is explicitly justified and recorded.
- Run matching `Risk=<area>` tests if runtime sidecar/event behavior or live sidecar claims are changed.
- Manual GUI validation remains operator-owned and must be reported as `not run` unless explicitly authorized and checkpointed.

## Flat Done Ledger

- [x] Read `AGENTS.md`, `plans/README.md`, and `docs/architecture/current-state.md` before setup work.
- [x] Loaded and followed the `worktree-flow` skill for task-worktree creation.
- [x] Created exclusive WSL task worktree from fetched `origin/dev`.
- [x] Created this repo-conventional active plan with findings, scope, acceptance criteria, validation expectations, flat done ledger, and manual blocker ledger.
- [x] Updated `plans/README.md` routing for this active follow-up plan.
- [x] Implement UX revamp.
- [x] Implement live task-metadata child discovery.
- [x] Add focused product/sample/runtime tests.
- [x] Run focused implementation validation.
- [x] Repair review issues for subagent-slot source/workspace guards, richer runtime child metadata merging, dialog coverage, and header close-button test expectations.
- [x] Repair needs-fix review issues for persisted subagent slot JSON reader support, direct slot workspace-retarget fail-closed guard, slot guard test null handling, and stale plan status.
- [ ] Run broader final validation/fast suite after repair.
- [ ] Commit implementation work locally on the task branch.

## Implementation Validation Evidence

- [x] `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RunningTaskToolMetadata"` — passed, 2 tests.
- [x] Initial parallel Zellij focused test attempt hit a transient `OpenCodeAvalonia.Core.pdb` file-write conflict while the runtime test build was still using the same obj output; rerun sequentially.
- [x] `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~SubagentPanels|FullyQualifiedName~PaneToolbarDetail"` — passed, 7 tests.
- [x] `git diff --check` — passed.
- [x] Repair runtime rerun: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~RunningTaskToolMetadata|FullyQualifiedName~MalformedPayload"` — passed, 4 tests.
- [x] Repair Zellij first rerun: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~SubagentPanels|FullyQualifiedName~PaneToolbarDetail|FullyQualifiedName~HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose" -m:1` — failed, 4/12 failed from new test assumptions around transient dialog/button lookup and shell-state safe-reader coverage.
- [x] Repair Zellij final rerun: same command — passed, 12 tests.
- [x] Repair `git diff --check` — passed.
- [x] Needs-fix exact rerun: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~SubagentSlotsHideWorkspaceAffordanceAndCannotBecomeSources" -m:1` — passed, 1 test.
- [x] Needs-fix persistence rerun: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~PersistedSubagentSlotMetadataRestoresMonitorSlotAssignment" -m:1` — passed, 1 test.
- [x] Needs-fix focused Zellij rerun: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~SubagentPanels|FullyQualifiedName~PaneToolbarDetail|FullyQualifiedName~HoldToClose" -m:1` — passed, 15 tests.
- [x] Needs-fix `git diff --check` — passed.
- [ ] `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` — not run after repair in this focused lane; final validation remains coordinator-owned if not rerun here.

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Bypass/Decision | Owner/Next Action |
| --- | --- | --- | --- | --- |
| Manual GUI validation | Not run for setup lane | Visual affordance/density acceptance cannot be claimed from this plan-only work | Automated/headless tests may cover structure; manual smoke remains operator-owned unless explicitly authorized | Implementation coordinator records checkpoint or reports not run |
| All-active subagent panels | Blocked/deferred | Cannot implement/select all-active without reliable active-turn facts for child sessions | Show explanatory unavailable text only; do not create degraded all-active behavior | Future runtime/control proof task if promoted |
| Live sidecar proof | Blocked/not run | Source/fake-server tests do not prove live current-RID sidecar behavior; reported environment has no `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, no app-local/dev sidecar artifact, and uninitialized `upstream/opencode` | Claim is limited to normalized source-tested runtime behavior; live artifact proof remains a later/manual lane | Final validation/operator if promoted |
| Upstream task metadata exact shape | Source-tested deterministic shape implemented | Parser accepts `sessionId`/`sessionID` plus matching `parentSessionId`/`parentSessionID`/parent id forms; actual upstream variation could still require adjustment | Fail closed on missing/ambiguous/mismatched metadata; focused tests pin supported shape | Final validation/review lane |

## Risks

- The exact upstream `task` metadata shape may vary by event/part schema; tests must pin the supported shape and reject ambiguous variants.
- Early child-session discovery can create duplicate references unless task metadata, child rows, and `/children` refresh are merged by stable session id.
- A visible `Subagents...` button can crowd the pane header; implementation must preserve the existing action-slot density and narrow-width behavior.
- Live child panels may attach quickly but still need runtime/control streaming proof for the attached child session before making live-user-facing claims.
