# Zellij Panel Movement, Fork-To-Panel, And Subagent Panel Routing Plan

## Status

- Phase: active brainstorming; implementation has not started.
- Last updated: 2026-06-05.
- Current confidence: high for sample-local fork-to-new-pane routing through existing contracts; medium for drag/drop-first panel movement because UI/input proof is required; exploratory for source-pane-owned subagent panel slots until child/subagent activation/completion facts are proven.
- Next action: continue UX/product discussion for drag/drop semantics and source-pane-owned subagent panel slot behavior before implementation.
- Plan owner/worktree: `ai/panel-fork-subagents-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-panel-fork-subagents-plan`.

## Goal

Enable the Zellij SampleHost to support practical panel movement and to route forked or child/subagent sessions into panels, while preserving OpenCodeAvalonia's control-first product boundary:

- Operators can drag panels around without losing the attached `OpenCodeControl`, active session, draft, or pane identity.
- Fork results open as new session panes, after which the operator can drag the pane into the desired layout location or close other panes.
- A source pane can opt into subagent panel slots so child/subagent sessions spawned from that pane populate reserved panels automatically by policy.

## Scope

- Sample-local behavior under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Reuse the existing `OpenCodeControl.SessionNavigationRequested` event and `OpenCodeRuntimeConfiguration.ExistingSessionId` attach path.
- Treat panel movement as drag/drop movement of existing `ZellijSamplePane` objects, not recreating controls or retargeting runtime sessions.
- Treat fork panel routing as automatic new-pane creation from deterministic `OpenCodeSessionReference` data.
- Explore source-pane-owned subagent panel slots with two candidate policies: fixed count of most-recently activated subagent sessions, and all-active subagent panels that appear while active and close when inactive.
- Add or adjust `src/` contracts/runtime/control only if implementation proves the existing reusable seam is insufficient.

## Out Of Scope

- A canonical ADE shell, sample orchestration layer, or `samples/OpenCodeAvalonia.SampleOrchestration`.
- Embedded editor/browser/file-viewer/terminal panels.
- Runtime session delete/kill/archive/retention behavior when a panel is moved or closed.
- Route-backed orphan recovery beyond exact persisted pane/session bindings.
- Automatic opening of every background or catalog-discovered subagent session outside an explicitly configured source-pane subagent slot policy.
- Command-only "move pane earlier/later" workflows as the primary end-state movement UX.
- GUI/manual smoke launched by agents. Manual UI validation remains operator-owned unless explicitly authorized.

## Authority Inputs

- `AGENTS.md`: sample/product boundaries, active-plan requirements, protected-root/task-worktree flow, manual blocker ledger, and validation reporting.
- `docs/architecture/current-state.md`: current product truth, Zellij SampleHost status, exact persisted pane/session binding limits, and current validation posture.
- `docs/reference/control-contract.md`: `OpenCodeControl` owns one active session; host apps own tabs/panes/navigation; `SessionNavigationRequested` is the existing child/fork session handoff event.
- 2026-06-05 user discussion update: drag/drop should be the primary panel movement UX; fork should open a new pane that the user can later drag/drop; subagent panels should be source-pane-owned slots populated by recent or active subagent sessions, not necessarily direct one-off "open this subagent" commands.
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

### Phase 1 - Drag/Drop Panel Movement Foundation

Implement sample-local drag/drop movement over existing `ZellijSamplePane` instances.

- Add small internal movement helpers near the owning sample host logic, not a shared orchestration layer. These helpers should be shaped around drag/drop placements such as before, after, swap, or drop-into-stack rather than command-only "earlier/later" semantics.
- Start with same-tab drag/drop placement unless discussion promotes cross-tab movement. Preserve object identity, control instance, session state, draft, `RestoredSessionId`, `RestoredSessionBinding`, `SessionRunTarget`, operation state, and pane ID.
- Make the primary visible UX pointer drag/drop. Any keyboard accessibility fallback should model the same destination-picking concept, not become the main workflow.
- Block movement while the shell is shutting down, a workspace removal is pending, or the source pane is in an operation state where the existing add/close/reset guards would make relocation unsafe.
- Preserve stacked-pane selection intentionally: after movement, select/focus the moved pane in any resulting stack.
- Mark shell state dirty and re-render; persistence should naturally follow the new `tab.Panes` order.
- Do not retarget workspaces or mutate runtime session bindings as part of visual movement.

### Phase 2 - Fork-To-Panel Routing

Handle `OpenCodeControl.SessionNavigationRequested` in `WirePaneControl(...)`.

- Use the closure's `ZellijSamplePane` as the source pane for the event.
- If the target session is already bound to a pane, select/focus that pane instead of duplicating the session binding.
- Otherwise create a new sibling pane in the source pane's tab, preferably adjacent to the source pane rather than always appended when the layout/list helper makes that safe. The operator can then drag/drop that fork pane anywhere the sample layout supports.
- Set the new pane's `RestoredSessionId` from `request.Target.SessionId` and carry `Agent`/`Model` into `SessionRunTarget` when available.
- Bind the new pane to the source pane's effective workspace using the existing exact-binding model; do not silently attach a forked session under a different workspace target.
- Start the new pane through the existing host-managed pane startup path so `CreateRuntimeConfiguration(...)` supplies `ExistingSessionId`.
- Fail closed on incompatible workspace/session metadata or startup failure, leaving the source pane unchanged and surfacing the normal sample-host failure status/dialog path.

### Phase 3 - Source-Pane Subagent Panel Slots

Replace the earlier one-off "open this subagent in a panel" assumption with source-pane-owned subagent slots.

- Add a sample-local notion of a source pane that owns one subagent panel policy. This is host-shell state, not a reusable control contract.
- Candidate policy A: `FixedRecent(N)`. The user configures `N` subagent panels for a source pane. The host keeps those panels populated with the N most recently activated deterministic child/subagent sessions for that source. If four subagents have activated and `N = 3`, the panels show the three most recently activated sessions; older sessions are displaced from the reserved slots without deleting/killing the underlying runtime sessions.
- Candidate policy B: `AllActive`. The host opens one subagent panel per currently active child/subagent session for the source pane. When a child/subagent session becomes inactive/done, the shell panel closes/removes itself while leaving the runtime session intact.
- Use deterministic `OpenCodeSessionReference` data only. Potential inputs are fork/child navigation requests, transcript `OpenCodeChildSessionMessagePart` rows, `Capabilities.ChildSessions`, and route-backed child-session refreshes. Catalog invalidation alone is not sufficient.
- Define "activated" and "active" from runtime facts before implementation. Possible facts include creation/discovery order, child-session updated timestamps, session running state, or explicit activity events if the selected custom sidecar exposes them.
- Source-pane-owned subagent panels should preserve exact workspace/session binding and use `ExistingSessionId`, just like fork panes.
- Panels created by this policy are shell panels with a special relationship to the source pane; closing the source pane or disabling the policy should remove only the shell panels, not delete/archive/kill runtime sessions.

### Phase 4 - UX And Accessibility Polish

Add minimal UI affordances after data/routing tests cover the invariants.

- Add obvious drag handles/drop targets for pane movement, with keyboard-accessible destination selection as the accessibility fallback.
- Add source-pane menu/dialog affordances for subagent panel policy: off, fixed recent count, or all active.
- Provide clear labels/tooltips/automation names; avoid global shortcuts that collide with `OpenCodeControl` composer and command-palette behavior.
- Add status text for routing outcomes such as "Fork opened in Pane N" or "Child session already open in Pane N".
- Keep broad cross-workspace placement and drag/drop polish as follow-up unless explicitly promoted.

## Defaults And Decisions Made

- Default owner: Zellij SampleHost, not `OpenCodeControl`, unless a real reusable seam is missing.
- Default movement: drag/drop-first same-tab pane placement, backed by internal list/object movement helpers.
- Default fork target: a new sibling pane in the source pane's tab; focus an existing pane only when the target session is already bound. The user can then drag/drop the fork pane where desired.
- Default subagent target: source-pane-owned reserved panels, not one-off manual opening as the primary concept.
- Default session policy: preserve exact pane/session/workspace binding; fail closed rather than silently rebinding across workspaces.
- Default automation policy: automatic population only inside explicitly configured source-pane subagent slots; no global fan-out from ambiguous background/catalog events.
- Default close/delete policy: moving or closing a panel does not delete, kill, archive, or clean up runtime sessions.

## Human Decisions

The earlier conservative implementation had none, but the revised subagent-panel model needs product/UX decisions before implementation.

Open decisions for discussion:

- Drag/drop destination model: decide whether first pass supports only same-tab reorder/swap, same-tab stack placement, or cross-tab/cross-workspace drag. Recommended default: same-tab reorder/swap first, with stack placement if it matches existing Zellij layout behavior cleanly.
- Subagent slot ownership: decide whether each source pane can own only one subagent slot policy, or whether multiple named subagent groups can be attached to the same source pane. Recommended default: one policy per source pane.
- Fixed recent slot count behavior: decide whether empty reserved slots are visible placeholders before enough subagents exist. Recommended default: yes for layout stability; empty slots show "waiting for subagent".
- All-active close behavior: decide whether completed subagent panels disappear immediately or after a short grace/review period. Recommended default: short grace or "completed until next layout refresh" may be less jarring than instant close.
- Existing-panel reuse: decide whether a fork/child/subagent session may replace an already-started non-subagent pane. Recommended default: no; only create managed subagent slots or focus an existing exact session.
- Cross-workspace/cross-tab movement: decide whether first-pass panel movement should cross workspace tabs. Recommended default: no; preserve source-tab/source-workspace behavior first.
- Pre-fork destination choice: decide whether a target panel must be chosen before executing fork. Recommended default: no; open the fork in a new pane and let drag/drop handle placement.

## Gaps, Concerns, And Blockers

- No implementation blockers for sample-local drag/drop panel movement or fork-to-new-pane routing were found.
- Source-pane-owned subagent panel slots are blocked on defining and proving deterministic child/subagent activation and active/completed facts. Catalog invalidation alone is not enough.
- The read-only review did not initialize `upstream/opencode`; current sidecar/source behavior for any richer background-subagent events remains unverified.
- No live current-RID custom-sidecar validation was run for this planning task. Later implementation must not claim new runtime/sidecar behavior without appropriate proof.
- Manual visual validation is not run and should not be claimed unless an operator explicitly authorizes and accepts a named UI checkpoint.

## Acceptance Criteria

### Drag/Drop Panel Movement

- Dragging a pane changes its layout slot assignment by changing tab pane order or stack membership according to the chosen destination model.
- The moved pane keeps the same `pane.Id`, `OpenCodeControl`, active/restored session identity, run target, draft, and persistence binding.
- The source/session pane remains selected or focused after movement, including in stacked layouts.
- Shell state persists the moved order and restores it without a schema change.
- Unsafe movement attempts during shutdown/removal/operation states fail closed with an honest status.

### Fork-To-Panel

- A fork navigation request from a pane opens a new sibling pane bound to the fork session id through `ExistingSessionId`.
- If the fork target session is already open, the sample host focuses the existing pane instead of creating a duplicate binding.
- Source pane transcript, draft, and session remain unchanged by opening the fork pane.
- Startup or workspace-compatibility failures surface through the existing sample-host failure path and do not silently create a broken pane/session binding.

### Source-Pane Subagent Panel Slots

- A source pane can enable fixed-count recent subagent slots or all-active subagent slots.
- Fixed-count recent slots show the N most recently activated deterministic child/subagent sessions for the source pane, displacing older sessions from the reserved slots without deleting/killing them.
- All-active slots show panels for active child/subagent sessions and remove shell panels after completion according to the chosen close/grace policy.
- Agent/model/title metadata is preserved where the existing contract exposes it.
- No subagent slot is populated from catalog invalidation or ambiguous session-created events alone.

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
  - drag/drop placement model preserving IDs/control/session state;
  - persistence/recovery of reordered panes;
  - stacked selection/focus after movement;
  - movement blocked in unsafe operation states;
  - fork navigation request creates/focuses a pane with `ExistingSessionId`;
  - source-pane fixed-recent subagent slots assign the N most recently activated deterministic child sessions;
  - source-pane all-active subagent slots add/remove shell panels from activity facts without deleting runtime sessions;
  - duplicate target session focuses existing pane or existing slot instead of duplicating binding.
- Run exact/focused Zellij tests first, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` before handoff.
- If `src/OpenCodeAvalonia.Controls` changes, also run exact controls tests covering child-session and fork `SessionNavigationRequested` behavior.
- If `src/OpenCodeAvalonia.Runtime` route parsing or sidecar behavior changes, run exact runtime tests and matching `Risk=RuntimeSidecar` validation where sidecar behavior is claimed.
- Do not run DebugHost/Zellij GUI launch commands unless explicitly authorized for that exact manual/UI smoke.

## Likely Files For Implementation

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`: drag/drop handlers, movement helpers, event subscription, pane creation/focus/routing, subagent slot policy, status text, shell dirty/render calls.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs`: narrow pane insertion/reordering helpers if they improve clarity.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`: only if needed for narrow routing metadata.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`: headless/sample-host tests for pane movement and navigation routing.
- `docs/architecture/current-state.md`: update only after implementation lands and changes current Zellij SampleHost truth.
- `docs/reference/control-contract.md`: update only if public control/runtime behavior changes.

## Implementation Handoff Notes

- Preserve the existing product boundary: the reusable control emits intent; the sample host owns shell routing.
- Keep data-first shape: pane drag/drop should delegate to small list/state operations rather than embedding layout policy in pointer event handlers.
- Do not add a shared sample orchestration project or broaden public contracts for sample-only convenience.
- Do not depend on experimental background-subagent environment behavior; current launch/security policy scrubs `OPENCODE_EXPERIMENTAL_*` state.
- Keep route/event claims honest: source-level tests can prove routing logic, but new runtime/sidecar behavior needs current-RID custom-sidecar proof.

## Lifecycle Ledger

| Date | Actor | Item | Status | Evidence |
| --- | --- | --- | --- | --- |
| 2026-06-05 | `@build` | Loaded required workflow/planning/Avalonia context and created task worktree from `origin/dev`. | Done | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-panel-fork-subagents-plan`, branch `ai/panel-fork-subagents-plan`. |
| 2026-06-05 | `@build` | Dispatched six read-only investigate lanes with distinct lenses. | Done | Task ids listed in `Read-Only Review Lanes`. |
| 2026-06-05 | `@build` | Synthesized review findings into this plan. | Done | This plan file. |
| 2026-06-05 | User + `@build` | Revised direction from command-first movement and one-off child open to drag/drop-first movement, fork-to-new-pane placement, and source-pane-owned subagent slot policies. | In discussion | Updated `Goal`, `Scope`, `Current Plan`, `Human Decisions`, and acceptance criteria. |
| 2026-06-05 | `@build` | Implementation started. | Not started | Planning-only user request; implementation requires a later explicit implementation prompt. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Subagent slot activation semantics | Implementing fixed-recent or all-active subagent panels safely | Decide what counts as activated and active/done if runtime facts are ambiguous | The current discussion has not selected a final semantic source, and source-only review did not prove sidecar child activity events | Proposed fallback is deterministic child-session discovery order for fixed recent; all-active remains blocked without active/done facts | Pending discussion | Open | Decide semantics, then prove available runtime facts before implementation claims all-active behavior |
| Drag/drop movement breadth | Avoiding a too-small or too-broad first drag/drop UX | Decide first-pass destination model: same-tab reorder/swap, stack placement, or cross-tab/cross-workspace | The desired end-state is drag/drop, but first-pass destination breadth is still a UX/product choice | Recommended fallback is same-tab reorder/swap first, with stack placement only if cleanly supported by existing layout state | Pending discussion | Open | Choose first-pass drag/drop breadth before implementation |
