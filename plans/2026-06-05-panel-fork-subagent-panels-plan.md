# Zellij Panel Movement, Fork-To-Panel, And Subagent Panel Routing Plan

## Status

- Phase: ready-for-implementation planning handoff; implementation has not started.
- Last updated: 2026-06-05.
- Current confidence: high for sample-local panel movement and fork/child-session routing through existing contracts; medium/blocked for automatic background-subagent fan-out until current sidecar event identity is proven.
- Next action: implement the conservative sample-local slice, or explicitly promote one of the optional broader behaviors in `Human Decisions`.
- Plan owner/worktree: `ai/panel-fork-subagents-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-panel-fork-subagents-plan`.

## Goal

Enable the Zellij SampleHost to support practical panel movement and to route forked or child/subagent sessions into panels, while preserving OpenCodeAvalonia's control-first product boundary:

- Operators can move panels around without losing the attached `OpenCodeControl`, active session, draft, or pane identity.
- Fork results can be attached to a panel instead of being dropped by the host.
- Child/subagent session references can open in separate panels through the same host-owned routing path.

## Scope

- Sample-local behavior under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Reuse the existing `OpenCodeControl.SessionNavigationRequested` event and `OpenCodeRuntimeConfiguration.ExistingSessionId` attach path.
- Treat panel movement as moving/reordering existing `ZellijSamplePane` objects, not recreating controls or retargeting runtime sessions.
- Treat subagent panel opening as child-session navigation from deterministic `OpenCodeSessionReference` data.
- Add or adjust `src/` contracts/runtime/control only if implementation proves the existing reusable seam is insufficient.

## Out Of Scope

- A canonical ADE shell, sample orchestration layer, or `samples/OpenCodeAvalonia.SampleOrchestration`.
- Embedded editor/browser/file-viewer/terminal panels.
- Runtime session delete/kill/archive/retention behavior when a panel is moved or closed.
- Route-backed orphan recovery beyond exact persisted pane/session bindings.
- Automatic opening of every background or catalog-discovered subagent session without deterministic parent/source identity and explicit product promotion.
- Drag/drop-first panel movement. A command/menu-first slice is the default; drag/drop can follow once data and routing invariants are proven.
- GUI/manual smoke launched by agents. Manual UI validation remains operator-owned unless explicitly authorized.

## Authority Inputs

- `AGENTS.md`: sample/product boundaries, active-plan requirements, protected-root/task-worktree flow, manual blocker ledger, and validation reporting.
- `docs/architecture/current-state.md`: current product truth, Zellij SampleHost status, exact persisted pane/session binding limits, and current validation posture.
- `docs/reference/control-contract.md`: `OpenCodeControl` owns one active session; host apps own tabs/panes/navigation; `SessionNavigationRequested` is the existing child/fork session handoff event.
- `plans/README.md`: dated plan conventions, flat ledger requirement, and `Manual Blocker And Bypass Ledger` requirement.
- `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md`: required ledger shape.
- `docs/playbooks/docs-maintenance.md` and `docs/playbooks/test-selection.md`: docs-only and implementation validation routes.

## Read-Only Review Lanes

Six read-only `investigate` review lanes were dispatched on 2026-06-05. They were instructed not to mutate files, run builds/tests, fetch, initialize submodules, or update this plan.

| Lane | Task/session id | Lens | Synthesis |
| --- | --- | --- | --- |
| Panel layout review | `session-id-0465` | Current pane/layout model and panel-moving feasibility | Pane order already drives layout assignment. Reorder/move `ZellijSamplePane` objects; keep sample-local; avoid drag/drop first. |
| Fork integration review | `session-id-0464` | Fork/session runtime and control integration | Existing fork results raise `SessionNavigationRequested`; Zellij currently does not subscribe. Route into new/source-tab pane by `ExistingSessionId`. |
| Subagent capability review | `session-id-0463` | Subagent/child-session capability and event mapping | Treat subagents as child sessions only when a deterministic `OpenCodeSessionReference` exists. Catalog invalidation alone is not enough for auto-open. |
| State persistence review | `session-id-0462` | Persistence, recovery, identity, and failure modes | `pane.Id` is durable panel identity. Persist ordered pane records; do not duplicate session bindings; exact binding recovery remains the limit. |
| UX/accessibility review | `session-id-0461` | UX, accessibility, and input model | Command/menu movement first, keyboard-accessible labels/tooltips, fork/subagent placement through host-owned pane UI. |
| Validation plan review | `session-id-0460` | Acceptance criteria, docs alignment, test sequencing | Add focused Zellij headless tests first, then fast suite. `src/` tests only if reusable seams change; runtime sidecar risk only if new runtime claims are made. |

## Current Evidence Snapshot

- `ZellijSampleTab.Panes` is the ordered list of pane records (`samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs:39`), and `CreateNextPane()` currently appends generated panes (`ZellijSampleTab.cs:57-64`).
- `ZellijLayoutEngine.ResolveLeaf(...)` assigns layout slots by `panes[assigned.Count]`, so reordering the pane list changes visible slot assignment without a new slot map (`samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutEngine.cs:202-221`).
- `MainWindow.AddPaneToActiveTab()` wires the pane control, appends it to `tab.Panes`, selects it in stacks, renders, marks shell state dirty, and starts the added pane (`MainWindow.cs:488-511`).
- `MainWindow.WirePaneControl(...)` wires startup, prompt, session-state, approval, and error events but has no `SessionNavigationRequested` subscription (`MainWindow.cs:5535-5620`).
- Existing session attach is already modeled by `OpenCodeRuntimeConfiguration.ExistingSessionId = pane.RestoredSessionId` (`MainWindow.cs:2811-2832`).
- Pane session identity and exact binding are tracked through `RestoredSessionId`, `SessionRunTarget`, and `RestoredSessionBinding` (`MainWindow.cs:5644-5670`, `MainWindow.cs:5852-5944`).
- `OpenCodeSessionReference` carries `SessionId`, parent/source identifiers, title, agent, and model (`src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:272-288`).
- The control contract already says child sessions and fork action results raise `SessionNavigationRequested`, while hosts own tabs/panes/routing (`docs/reference/control-contract.md:115`, `docs/reference/control-contract.md:149`).
- Runtime fork posts `/session/{id}/fork` and returns an `OpenCodeSessionReference` through normalized runtime-action results (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:1765-1800`; parser at `OpenCodeRuntimeSession.ProtocolParsing.cs:417-437`).
- Transcript `subtask` parts and child-session rows already become child-session references (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs:746-789`; child list/merge routes under `OpenCodeRuntimeSession.cs:1895-1912` and `OpenCodeRuntimeSession.cs:9414-9433`).
- Global `session.created/updated/deleted` events are currently catalog invalidation facts, not sufficient parent/source identity for safe automatic panel creation.

## Current Plan

### Phase 1 - Panel Movement Data Slice

Implement sample-local pane movement as list operations over existing `ZellijSamplePane` instances.

- Add small internal movement helpers near the owning sample host logic, not a shared orchestration layer.
- Start with active-tab movement: move pane earlier/later within the current tab; preserve object identity, control instance, session state, draft, `RestoredSessionId`, `RestoredSessionBinding`, `SessionRunTarget`, operation state, and pane ID.
- Block movement while the shell is shutting down, a workspace removal is pending, or the source pane is in an operation state where the existing add/close/reset guards would make relocation unsafe.
- Preserve stacked-pane selection intentionally: after movement, select/focus the moved pane in any resulting stack.
- Mark shell state dirty and re-render; persistence should naturally follow the new `tab.Panes` order.
- Do not retarget workspaces or mutate runtime session bindings as part of visual movement.

### Phase 2 - Fork-To-Panel Routing

Handle `OpenCodeControl.SessionNavigationRequested` in `WirePaneControl(...)`.

- Use the closure's `ZellijSamplePane` as the source pane for the event.
- If the target session is already bound to a pane, select/focus that pane instead of duplicating the session binding.
- Otherwise create a new sibling pane in the source pane's tab, preferably adjacent to the source pane rather than always appended when the layout/list helper makes that safe.
- Set the new pane's `RestoredSessionId` from `request.Target.SessionId` and carry `Agent`/`Model` into `SessionRunTarget` when available.
- Bind the new pane to the source pane's effective workspace using the existing exact-binding model; do not silently attach a forked session under a different workspace target.
- Start the new pane through the existing host-managed pane startup path so `CreateRuntimeConfiguration(...)` supplies `ExistingSessionId`.
- Fail closed on incompatible workspace/session metadata or startup failure, leaving the source pane unchanged and surfacing the normal sample-host failure status/dialog path.

### Phase 3 - Child/Subagent-To-Panel Routing

Route child and subagent sessions through the same `SessionNavigationRequested` handler.

- Treat `OpenCodeChildSessionMessagePart`, `Capabilities.ChildSessions`, and explicit child-session clicks as deterministic navigation requests only when they provide an `OpenCodeSessionReference`.
- Use the same duplicate-session detection, new-pane creation, exact workspace binding, and startup flow as fork results.
- Label the pane from `Target.Title`/`DisplayTitle` and optionally surface `Agent`/`Model` in sample-local pane chrome when available.
- Keep opening operator-triggered for the first implementation. Automatic background-subagent fan-out remains out of scope unless explicitly promoted and proven against the selected custom sidecar.

### Phase 4 - UX And Accessibility Polish

Add minimal UI affordances after data/routing tests cover the invariants.

- Add keyboard-accessible command/menu entries for move earlier/later and any open-in-pane action.
- Provide clear labels/tooltips/automation names; avoid global shortcuts that collide with `OpenCodeControl` composer and command-palette behavior.
- Add status text for routing outcomes such as "Fork opened in Pane N" or "Child session already open in Pane N".
- Keep drag/drop and broad destination pickers as follow-up polish after the command path is correct.

## Defaults And Decisions Made

- Default owner: Zellij SampleHost, not `OpenCodeControl`, unless a real reusable seam is missing.
- Default movement: command/menu-driven list reordering in the active tab.
- Default fork target: a new sibling pane in the source pane's tab; focus an existing pane only when the target session is already bound.
- Default child/subagent target: same handler and same pane policy as fork.
- Default session policy: preserve exact pane/session/workspace binding; fail closed rather than silently rebinding across workspaces.
- Default automation policy: no automatic panel fan-out from background/catalog events in the first slice.
- Default close/delete policy: moving or closing a panel does not delete, kill, archive, or clean up runtime sessions.

## Human Decisions

None required for the conservative first implementation.

Optional promotion choices before or during implementation:

- Automatic subagent fan-out: decide whether every deterministically discovered child/subagent should auto-open a panel. Recommended default: no; keep operator-triggered until sidecar identity and UX sprawl are proven.
- Existing-panel reuse: decide whether a fork/child session may replace an already-started pane. Recommended default: no; only create a new pane or focus an existing exact session.
- Cross-workspace/cross-tab movement: decide whether first-pass panel movement should cross workspace tabs. Recommended default: no; preserve source-tab/source-workspace behavior first.
- Pre-fork destination choice: decide whether a target panel must be chosen before executing fork. Recommended default: no; use the existing post-fork navigation event path.

## Gaps, Concerns, And Blockers

- No implementation blockers for sample-local panel movement or fork/child-session routing were found.
- Automatic background-subagent panel creation is blocked unless the selected custom sidecar exposes deterministic child session identity with parent/source/agent metadata. Catalog invalidation alone is not enough.
- The read-only review did not initialize `upstream/opencode`; current sidecar/source behavior for any richer background-subagent events remains unverified.
- No live current-RID custom-sidecar validation was run for this planning task. Later implementation must not claim new runtime/sidecar behavior without appropriate proof.
- Manual visual validation is not run and should not be claimed unless an operator explicitly authorizes and accepts a named UI checkpoint.

## Acceptance Criteria

### Panel Movement

- Moving a pane changes its layout slot assignment by changing tab pane order.
- The moved pane keeps the same `pane.Id`, `OpenCodeControl`, active/restored session identity, run target, draft, and persistence binding.
- The source/session pane remains selected or focused after movement, including in stacked layouts.
- Shell state persists the moved order and restores it without a schema change.
- Unsafe movement attempts during shutdown/removal/operation states fail closed with an honest status.

### Fork-To-Panel

- A fork navigation request from a pane opens a new sibling pane bound to the fork session id through `ExistingSessionId`.
- If the fork target session is already open, the sample host focuses the existing pane instead of creating a duplicate binding.
- Source pane transcript, draft, and session remain unchanged by opening the fork pane.
- Startup or workspace-compatibility failures surface through the existing sample-host failure path and do not silently create a broken pane/session binding.

### Child/Subagent-To-Panel

- A child/subagent navigation request with a deterministic `OpenCodeSessionReference` opens or focuses a pane using the same policy as fork.
- Agent/model/title metadata is preserved where the existing contract exposes it.
- No panel is opened from catalog invalidation or ambiguous session-created events alone.

### UX/Accessibility

- Movement and open-in-pane actions are reachable without pointer-only gestures.
- New affordances have clear labels/tooltips/automation names.
- Status feedback distinguishes "opened new pane", "focused existing pane", and "failed/blocked" outcomes.

## Validation Strategy

### Current Plan-Only Validation

- `git diff --check`.
- Conflict-marker scan over edited Markdown.
- Targeted stale-wording scan for rejected sample-orchestration wording and unintended sidecar claims.
- Product build/tests: not applicable for this plan-only docs change.

### Later Implementation Validation

- Add focused `OpenCodeAvalonia.ZellijSampleHost.Tests` coverage for:
  - same-tab pane reorder preserving IDs/control/session state;
  - persistence/recovery of reordered panes;
  - stacked selection/focus after movement;
  - movement blocked in unsafe operation states;
  - fork navigation request creates/focuses a pane with `ExistingSessionId`;
  - child/subagent navigation request uses the same path;
  - duplicate target session focuses existing pane instead of duplicating binding.
- Run exact/focused Zellij tests first, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` before handoff.
- If `src/OpenCodeAvalonia.Controls` changes, also run exact controls tests covering child-session and fork `SessionNavigationRequested` behavior.
- If `src/OpenCodeAvalonia.Runtime` route parsing or sidecar behavior changes, run exact runtime tests and matching `Risk=RuntimeSidecar` validation where sidecar behavior is claimed.
- Do not run DebugHost/Zellij GUI launch commands unless explicitly authorized for that exact manual/UI smoke.

## Likely Files For Implementation

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`: movement commands, event subscription, pane creation/focus/routing, status text, shell dirty/render calls.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs`: narrow pane insertion/reordering helpers if they improve clarity.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`: only if needed for narrow routing metadata.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`: headless/sample-host tests for pane movement and navigation routing.
- `docs/architecture/current-state.md`: update only after implementation lands and changes current Zellij SampleHost truth.
- `docs/reference/control-contract.md`: update only if public control/runtime behavior changes.

## Implementation Handoff Notes

- Preserve the existing product boundary: the reusable control emits intent; the sample host owns shell routing.
- Keep data-first shape: pane movement should be small list/state operations with UI commands delegating to those operations.
- Do not add a shared sample orchestration project or broaden public contracts for sample-only convenience.
- Do not depend on experimental background-subagent environment behavior; current launch/security policy scrubs `OPENCODE_EXPERIMENTAL_*` state.
- Keep route/event claims honest: source-level tests can prove routing logic, but new runtime/sidecar behavior needs current-RID custom-sidecar proof.

## Lifecycle Ledger

| Date | Actor | Item | Status | Evidence |
| --- | --- | --- | --- | --- |
| 2026-06-05 | `@build` | Loaded required workflow/planning/Avalonia context and created task worktree from `origin/dev`. | Done | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-panel-fork-subagents-plan`, branch `ai/panel-fork-subagents-plan`. |
| 2026-06-05 | `@build` | Dispatched six read-only investigate lanes with distinct lenses. | Done | Task ids listed in `Read-Only Review Lanes`. |
| 2026-06-05 | `@build` | Synthesized review findings into this plan. | Done | This plan file. |
| 2026-06-05 | `@build` | Implementation started. | Not started | Planning-only user request; implementation requires a later explicit implementation prompt. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None for the conservative planning handoff | None | None | None | Not needed | Clear | Continue with implementation when explicitly requested |
