# Zellij Panel Movement, Fork-To-Panel, And Subagent Panel Routing Plan

## Status

- Phase: final handoff drag-affordance repair implemented in the task worktree; same-tab swap/fork/fixed-recent subagent slice remains implemented, with all-active deferred on reliable active-turn facts.
- Last updated: 2026-06-06.
- Current confidence: high for sample-local fork-to-new-pane routing, same-tab swap drag/drop through the existing header/title surface, and fixed-recent subagent slots; medium/proof-gated for all-active subagent slots now that active-turn semantics are defined but reliable active-turn facts are still unavailable.
- Next action: coordinator review/handoff and any broader validation lane; all-active remains deferred until reliable active-turn facts are available.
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
- Plan source-pane-owned subagent panel slots with fixed count of most-recently discovered deterministic child/subagent sessions for the first implementation.
- Add a small reusable control output seam if needed so hosts can observe current child-session references without scraping internal view models.
- Add a small reusable monitor-only/no-composer interaction mode if needed so attached subagent panes can display transcript/status without a valid prompt box or mutating operator controls.
- Define all-active subagent panels as proof-gated active-turn panels: a subagent panel is active while the child/subagent session has an observed turn in progress, then remains visible for a 10-second post-finish grace period before the shell panel is removed.

## Out Of Scope

- A canonical ADE shell, sample orchestration layer, or `samples/OpenCodeAvalonia.SampleOrchestration`.
- Embedded editor/browser/file-viewer/terminal panels.
- Runtime session delete/kill/archive/retention behavior when a panel is moved or closed.
- Route-backed orphan recovery beyond exact persisted pane/session bindings.
- Automatic opening of every background or catalog-discovered subagent session outside an explicitly configured source-pane subagent slot policy.
- Command-only "move pane earlier/later" workflows as the primary end-state movement UX.
- All-active subagent panel add/remove behavior without active-turn state proof against current contracts/runtime.
- GUI/manual smoke launched by agents. Manual UI validation remains operator-owned unless explicitly authorized.

## Authority Inputs

- `AGENTS.md`: sample/product boundaries, active-plan requirements, protected-root/task-worktree flow, manual blocker ledger, and validation reporting.
- `docs/architecture/current-state.md`: current product truth, Zellij SampleHost status, exact persisted pane/session binding limits, and current validation posture.
- `docs/reference/control-contract.md`: `OpenCodeControl` owns one active session; host apps own tabs/panes/navigation; `SessionNavigationRequested` is the existing child/fork session handoff event.
- 2026-06-05 user discussion update: drag/drop should be the primary panel movement UX; fork should open a new pane that the user can later drag/drop; subagent panels should be source-pane-owned slots populated by recent or active subagent sessions, not necessarily direct one-off "open this subagent" commands.
- 2026-06-05 follow-up user decision: first-pass drag/drop should be same-tab pane swap, not before/after insertion, because insertion would reflow panes away from the exact visible target the operator dropped on.
- 2026-06-05 follow-up user decision: `AllActive` means child/subagent sessions with an active turn in progress, plus a 10-second post-finish grace timer before the shell panel stops being considered active and is removed.
- 2026-06-06 follow-up user decision for drag affordance UI: use the existing pane header/title area as the draggable surface, excluding actual buttons, menus, and other interactive controls. Show a subtle standard dotted grip only on hover/focus if a visible hint is added inside the existing header chrome. Keep margins/padding tight, add no extra row, do not use `HeaderContent`, and do not use up/down, sort, four-way, menu, or ellipsis icons.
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

## Max-Confidence Follow-Up Review Lanes

Six additional read-only `investigate` review lanes were dispatched after the user clarified swap drag/drop, fixed subagent placeholders, no valid prompt box in subagent panes, and uncertainty around lifecycle/all-active semantics.

| Lane | Task/session id | Lens | Synthesis |
| --- | --- | --- | --- |
| Child/subagent facts | `session-id-0459` | Runtime/control child activation and active/done facts | Deterministic child references exist, but unopened child sessions expose no active/done state. Fixed-recent can use host-observed deterministic discovery order; all-active is blocked. |
| Read-only slot UX | `session-id-0458` | Placeholders and no-prompt subagent panes | Empty slots should be host placeholders. Populated slots need more than `AllowUserInput=false` for strict no-prompt/no-mutation; plan a monitor-only control mode. |
| Pane lifecycle | `session-id-0457` | Close/reset/shutdown/source ownership | Follow existing pane close/reset semantics. Source-owned slots are shell reservations, not runtime delete/archive/kill behavior. Rename policy concept to `Subagent Panels` setting. |
| Drag/drop swap | `session-id-0456` | Same-tab pane swap feasibility | Same-tab visible-pane swap is feasible by swapping existing `ZellijSamplePane` objects in `tab.Panes`; fail closed for hidden/cross-tab/stack ambiguity in first pass. |
| Slot state/persistence | `session-id-0455` | Placeholder/source relationship persistence | Persist slots as real panes with explicit source/slot metadata. Use stable slot pane ids and shell-owned activation ordinals. Restore placeholders first; attach only after source/child facts are verified. |
| Implementation sequence | `session-id-0454` | Phasing and validation | Split all-active out. Implement swap, fork-to-pane, fixed-recent placeholders, and monitor-only/input-disabled child panes first; update control contract docs if new public seams are added. |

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
- `OpenCodeSessionReference` rows do not carry active/running/done state, and session catalog `UpdatedAt` is not a child lifecycle signal. Attached sessions expose `OpenCodeSessionState`, but unopened child sessions do not.
- `AllowUserInput=false` blocks prompt submission and several input affordances, but the existing control does not expose a public no-composer/monitor-only display mode and may still show Stop, approval/question, or action affordances.

## Current Plan

### Phase 1 - Drag/Drop Panel Movement Foundation

Implement sample-local same-tab swap drag/drop over existing `ZellijSamplePane` instances.

- Add small internal movement helpers near the owning sample host logic, not a shared orchestration layer. First-pass helpers should swap two pane positions in `tab.Panes` rather than insert before/after the target.
- Start with same-tab drag/drop swap only. Preserve object identity, control instance, session state, draft, `RestoredSessionId`, `RestoredSessionBinding`, `SessionRunTarget`, operation state, and pane ID.
- Make the primary visible UX pointer drag/drop. Any keyboard accessibility fallback should model the same destination-picking concept, not become the main workflow.
- Visible drag affordance uses the existing pane header/title area as the drag surface, excluding actual buttons, menus, and other interactive controls. No visible grip is currently added; if one is added later, it should be a subtle standard dotted grip on hover/focus inside the existing header chrome, with tight margins/padding, no extra row, no `HeaderContent`, and no up/down, sort, four-way, menu, or ellipsis icon metaphor.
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

### Phase 3A - Fixed-Recent Source-Pane Subagent Slots

Replace the earlier one-off "open this subagent in a panel" assumption with source-pane-owned subagent slots.

- Add a sample-local `Subagent Panels` setting on a source pane. Plain meaning: the source pane has one mode selector such as `Off` or `Fixed recent N`; it is not multiple named policy objects or multiple independent subagent groups.
- Implement `FixedRecent(N)` first. The host creates N stable source-owned slot panes. Empty slots render visible placeholders such as "Waiting for subagent" and do not start an `OpenCodeControl`.
- Use deterministic `OpenCodeSessionReference` data only. Potential inputs are fork/child navigation requests, transcript `OpenCodeChildSessionMessagePart` rows, `Capabilities.ChildSessions`, and route-backed child-session refreshes. Catalog invalidation alone is not sufficient.
- If the source `OpenCodeControl` cannot currently surface child-session reference changes to the host, add a small generic child-session output event/property on the reusable control rather than scraping internals.
- Define fixed-recent "activation" as a shell-owned monotonic ordinal assigned when the host first observes a deterministic child/subagent session reference for that source pane/session. Do not use catalog `UpdatedAt`, global event ordering, title sort order, or inferred activity as recency.
- Slot pane identity is the slot identity, not the child-session identity. Stable slot pane ids remain in layout; child assignments rotate through them as newer child sessions arrive.
- Populated slot panes attach by `ExistingSessionId` with the source pane's effective workspace/session binding and agent/model metadata where available.
- Subagent slot panes should use a monitor-only/no-composer control mode. If existing public APIs are insufficient, implement a small reusable mode that hides/disables prompt entry, model/agent changes, runtime actions, cancellation, and approval/question mutation while preserving transcript/status display.
- Closing the source pane, resetting it, or disabling `Subagent Panels` follows normal pane close/reset semantics for the source and owned slot panes. This removes shell panes/reservations but does not add delete/archive/runtime-kill behavior beyond what normal pane close already does.

### Phase 3B - All-Active Subagent Panels Proof-Gated

Implement or defer `AllActive` based on runtime/control proof during implementation.

- Target semantics: a child/subagent panel is active while the attached child/subagent session has an observed turn in progress.
- The active window ends when the child/subagent turn reaches an observed finished/idle state and no pending operator state remains, then a 10-second grace timer starts.
- If the child/subagent becomes active again during the grace period, cancel the timer and keep the panel visible.
- When the 10-second grace expires, remove the shell panel/reservation for `AllActive` mode without deleting, archiving, or runtime-killing the child session.
- Current normalized child references do not expose active/done state for unopened children, so the implementation must prove active-turn state through the attached child session or add a normalized runtime/control seam.
- A degraded behavior like "open on discovery, close after 10 seconds if no active turn is observed" must not be called true all-active unless explicitly accepted later.

### Phase 4 - UX And Accessibility Polish

Add minimal UI affordances after data/routing tests cover the invariants.

- Add pane movement drag/drop affordance on the existing header/title surface, with keyboard-accessible destination selection as the accessibility fallback.
- The drag affordance uses the existing header/title surface rather than a separate handle row. No dotted grip is currently rendered; any later grip remains only a subtle hover/focus hint inside current chrome and must not increase row count or loosen pane density.
- Add source-pane menu/dialog affordances for `Subagent Panels`: off or fixed recent count in the first implementation; all-active can be shown only as disabled/future if not implemented. The current path uses the existing pane toolbar detail button labeled `Workspace / Panels...`, with tooltip/help text and a context menu for `Subagent Panels` options.
- Provide clear labels/tooltips/automation names; avoid global shortcuts that collide with `OpenCodeControl` composer and command-palette behavior.
- Add status text for routing outcomes such as "Fork opened in Pane N" or "Child session already open in Pane N".
- Keep before/after insertion, stack mutation, cross-tab movement, cross-workspace movement, and broader drag/drop polish as follow-up unless explicitly promoted.

## Defaults And Decisions Made

- Default owner: Zellij SampleHost, not `OpenCodeControl`, unless a real reusable seam is missing.
- Default movement: drag/drop-first same-tab pane swap, backed by internal list/object movement helpers.
- Default drag affordance: existing pane header/title area is draggable, actual buttons/menus/interactive controls are excluded, and no separate handle row, `HeaderContent`, or move glyph is used. A future visible grip, if added, must be only a subtle standard dotted hover/focus hint inside existing chrome.
- Default fork target: a new sibling pane in the source pane's tab; focus an existing pane only when the target session is already bound. The user can then drag/drop the fork pane where desired.
- Default subagent target: source-pane-owned fixed-recent reserved panels, not one-off manual opening as the primary concept.
- Default subagent placeholders: visible, stable empty slots for the configured count.
- Default subagent recency: shell-observed deterministic discovery order with a monotonic activation ordinal.
- Default all-active semantics: active child/subagent turn plus 10-second post-finish grace, subject to runtime/control proof.
- Default subagent control mode: monitor-only/no-composer; implement a reusable control seam if existing toggles cannot satisfy this.
- Default source-pane lifecycle: follow normal pane close/reset/shutdown semantics and do not invent delete/archive/runtime-kill behavior.
- Default session policy: preserve exact pane/session/workspace binding; fail closed rather than silently rebinding across workspaces.
- Default automation policy: automatic population only inside explicitly configured source-pane subagent slots; no global fan-out from ambiguous background/catalog events.
- Default close/delete policy: moving or closing a panel does not delete, kill, archive, or clean up runtime sessions.

## Human Decisions

Resolved/defaulted:

- First-pass drag/drop destination model: same-tab pane swap only. Before/after insertion, stack mutation, and cross-tab/cross-workspace drag are follow-ups.
- Fork placement: open a new pane for the fork, then let the operator drag/drop it where desired.
- First-pass subagent concept: source-pane-owned subagent panel slots, with fixed-recent and all-active policies as the target model.
- All-active semantics: active turn in progress plus a 10-second post-finish grace timer; implementation remains proof-gated on reliable active-turn observation.
- `Subagent Panels` setting meaning: one source pane setting with mode/count, not multiple named groups.
- Placeholder behavior: fixed-recent slots are visible placeholders before enough child/subagent sessions exist.
- Source close/reset behavior: follow normal pane close/reset semantics for the source and owned slot panes; no new runtime delete/archive/kill policy.
- No-prompt behavior: subagent panes should be monitor-only/no-composer; this is an implementation requirement, not a user decision to leave vague.
- Drag affordance UI: accepted Option 3 and implemented for the current slice. The existing pane header/title area is draggable; actual buttons, menus, and interactive controls are excluded; no grip is currently rendered; tight margins/padding and row count are preserved; `HeaderContent` is not used; and no up/down, sort, four-way, menu, or ellipsis icon is used.

Remaining human decisions:

- None for the first implementation as long as all-active is implemented only when active-turn proof exists, or skipped/deferred when proof is missing.
- A human decision is needed only if a degraded approximation should be accepted and named as such when active-turn proof is missing.

## Gaps, Concerns, And Blockers

- No implementation blockers for sample-local same-tab swap drag/drop or fork-to-new-pane routing were found.
- Fixed-recent source-pane-owned subagent panel slots need an engineering seam for child-session reference changes if current control outputs are insufficient; this is not a human blocker.
- Strict no-prompt subagent panes need an engineering seam for monitor-only/no-composer control behavior if current `AllowUserInput`/feature toggles are insufficient; this is not a human blocker.
- All-active source-pane-owned subagent panel slots are proof-gated on observing active-turn start/finish facts for attached child/subagent sessions. Catalog invalidation alone is not enough.
- The read-only review did not initialize `upstream/opencode`; current sidecar/source behavior for any richer background-subagent events remains unverified.
- No live current-RID custom-sidecar validation was run for this planning task. Later implementation must not claim new runtime/sidecar behavior without appropriate proof.
- Manual visual validation is not run and should not be claimed unless an operator explicitly authorizes and accepts a named UI checkpoint.

## Acceptance Criteria

### Drag/Drop Panel Movement

- Dragging one pane onto another same-tab pane swaps their positions in `tab.Panes`, changing their resolved layout slots without inserting/pushing intermediate panes.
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

- A source pane can enable fixed-count recent subagent slots for the first implementation.
- Fixed-count recent slots show stable placeholders before enough child/subagent sessions exist.
- Fixed-count recent slots show the N most recently discovered deterministic child/subagent sessions for the source pane by shell-owned activation ordinal, displacing older sessions from the reserved slots without deleting/killing them.
- Populated subagent slots display attached child-session transcript/status in monitor-only/no-composer mode so the operator cannot prompt, retarget, cancel, approve, or run actions through the child panel.
- Agent/model/title metadata is preserved where the existing contract exposes it.
- No subagent slot is populated from catalog invalidation or ambiguous session-created events alone.
- All-active slots show panels while child/subagent turns are active, keep them visible for a 10-second post-finish grace period, and remove only the shell panel after the timer expires.
- All-active slots are not claimed unless reliable active-turn start/finish facts are proven.

### UX/Accessibility

- Movement and open-in-pane actions are reachable without pointer-only gestures.
- New affordances have clear labels/tooltips/automation names.
- Drag affordance uses the existing header/title surface without adding row height, padding, `HeaderContent`, or misleading move/sort/menu iconography. No visible grip is currently rendered.
- Status feedback distinguishes "opened new pane", "focused existing pane", and "failed/blocked" outcomes.

## Validation Strategy

### Current Plan-Only Validation

- `git diff --check`.
- Conflict-marker scan over edited Markdown.
- Targeted stale-wording scan for rejected sample-orchestration wording and unintended sidecar claims.
- Product build/tests: applicable after implementation changes; see the implementation validation ledger below.

### Later Implementation Validation

- Add focused `OpenCodeAvalonia.ZellijSampleHost.Tests` coverage for:
  - same-tab drag/drop swap preserving IDs/control/session state;
  - persistence/recovery of reordered panes;
  - stacked selection/focus after movement;
  - movement blocked in unsafe operation states;
  - fork navigation request creates/focuses a pane with `ExistingSessionId`;
  - source-pane fixed-recent subagent slots show placeholders before child sessions exist;
  - source-pane fixed-recent subagent slots assign the N most recently discovered deterministic child sessions by shell activation ordinal;
  - subagent slot controls are monitor-only/no-composer and do not expose prompt, cancel, approval/question, model/agent, or runtime-action mutation paths;
  - all-active subagent slots, if implemented, remain visible while a child turn is active, cancel the grace timer on renewed activity, and remove the shell panel only after the 10-second post-finish grace expires;
  - duplicate target session focuses existing pane or existing slot instead of duplicating binding.
- If adding a public child-session output seam or monitor-only control mode, add focused `OpenCodeAvalonia.Controls.Tests` coverage and update `docs/reference/control-contract.md`.
- Run exact/focused Zellij tests first, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` before handoff.
- If `src/OpenCodeAvalonia.Controls` changes, also run exact controls tests covering child-session output, monitor-only mode, child-session navigation, and fork `SessionNavigationRequested` behavior.
- If `src/OpenCodeAvalonia.Runtime` route parsing or sidecar behavior changes, run exact runtime tests and matching `Risk=RuntimeSidecar` validation where sidecar behavior is claimed.
- Do not run DebugHost/Zellij GUI launch commands unless explicitly authorized for that exact manual/UI smoke.

## Likely Files For Implementation

- `src/OpenCodeAvalonia.Controls/OpenCodeControl*.cs` and `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`: only if needed for a generic child-session output seam or monitor-only/no-composer mode.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`: drag/drop handlers, movement helpers, event subscription, pane creation/focus/routing, subagent slot policy, status text, shell dirty/render calls.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs`: narrow pane insertion/reordering helpers if they improve clarity.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`: only if needed for narrow routing metadata.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState*.cs`: explicit subagent slot/source metadata, validation, export, and restore if slot policy persists.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`: headless/sample-host tests for pane movement and navigation routing.
- `docs/architecture/current-state.md`: update only after implementation lands and changes current Zellij SampleHost truth.
- `docs/reference/control-contract.md`: update if public child-session output or monitor-only control behavior changes.

## Implementation Handoff Notes

- Preserve the existing product boundary: the reusable control emits intent; the sample host owns shell routing.
- Keep data-first shape: pane drag/drop should delegate to small list/state operations rather than embedding layout policy in pointer event handlers.
- Do not add a shared sample orchestration project or broaden public contracts for sample-only convenience.
- If public control seams are needed, keep them generic: child-session reference output and monitor-only interaction/display mode, not Zellij-specific subagent panel APIs.
- Do not depend on experimental background-subagent environment behavior; current launch/security policy scrubs `OPENCODE_EXPERIMENTAL_*` state.
- Keep route/event claims honest: source-level tests can prove routing logic, but new runtime/sidecar behavior needs current-RID custom-sidecar proof.

## Lifecycle Ledger

| Date | Actor | Item | Status | Evidence |
| --- | --- | --- | --- | --- |
| 2026-06-05 | `@build` | Loaded required workflow/planning/Avalonia context and created task worktree from `origin/dev`. | Done | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-panel-fork-subagents-plan`, branch `ai/panel-fork-subagents-plan`. |
| 2026-06-05 | `@build` | Dispatched six read-only investigate lanes with distinct lenses. | Done | Task ids listed in `Read-Only Review Lanes`. |
| 2026-06-05 | `@build` | Synthesized review findings into this plan. | Done | This plan file. |
| 2026-06-05 | User + `@build` | Revised direction from command-first movement and one-off child open to drag/drop-first movement, fork-to-new-pane placement, and source-pane-owned subagent slot policies. | Done | Updated `Goal`, `Scope`, `Current Plan`, `Human Decisions`, and acceptance criteria. |
| 2026-06-05 | User + `@build` | Locked first-pass drag/drop destination model to same-tab pane swap. | Done | Before/after insertion, stack mutation, and cross-tab/cross-workspace movement remain follow-ups. |
| 2026-06-05 | `@build` | Ran six max-confidence read-only follow-up lanes to resolve subagent active/done, placeholders/read-only mode, source lifecycle, swap feasibility, state persistence, and implementation sequencing. | Done | Task ids listed in `Max-Confidence Follow-Up Review Lanes`. |
| 2026-06-05 | `@build` | Resolved first-pass plan to same-tab pane swap, fork-to-new-pane, fixed-recent subagent slots with placeholders, child-session output seam if needed, and monitor-only/no-composer mode if needed; deferred all-active. | Done | Updated scope, phases, human decisions, blockers, acceptance criteria, validation, and likely files. |
| 2026-06-05 | User + `@build` | Defined all-active subagent panel semantics as active turn in progress plus 10-second post-finish grace. | Done | Updated scope, phase 3B, human decisions, blockers, acceptance criteria, and validation. |
| 2026-06-05 | `@build` | Implementation started. | Done | User requested first implementation slice in assigned task worktree/branch. |
| 2026-06-05 | `@build` | Added generic reusable control seams for child-session output and monitor-only interaction mode. | Done | `OpenCodeControl.ChildSessionsChanged`, `OpenCodeControl.ChildSessions`, and `OpenCodeControl.InteractionMode=Monitor`; focused controls tests added. |
| 2026-06-05 | `@build` | Implemented same-tab pane swap movement preserving pane/control/session identity. | Done | `MainWindow.TrySwapPanesInActiveTab(...)` swaps existing `ZellijSamplePane` objects and marks shell state dirty; focused Zellij test added. |
| 2026-06-05 | `@build` | Implemented fork/child navigation routing to existing or new sibling panes through `ExistingSessionId`. | Done | `WirePaneControl(...)` handles `SessionNavigationRequested`; focused Zellij test added. |
| 2026-06-05 | `@build` | Implemented source-pane fixed-recent Subagent Panels with stable placeholder slots and monitor-only attachments. | Done | `ZellijSamplePane`/shell-state subagent metadata, placeholder rendering, deterministic child observation, and focused Zellij test added. |
| 2026-06-05 | `@build` | Evaluated all-active implementation proof. | Deferred | Current facts do not prove active-turn start/finish for unopened children without fake catalog/update timing; all-active remains disabled/deferred. |
| 2026-06-05 | `@build` | Ran focused and fast validation. | Done | Focused controls seam tests passed; focused Zellij routing tests passed; failed Zellij toolbar regressions were fixed and exact rerun passed; one unrelated runtime fast-suite failure passed on exact rerun; final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed; `git diff --check` passed; unresolved-conflict scan passed. |
| 2026-06-05 | `@build` | Corrected independent-review needs-fix gaps while keeping the original plan scope. | Done | Added real Avalonia `DragDrop.DoDragDropAsync` initiation from pane handles, snapshot-based fixed-recent reassignment, normal close/reset semantics for source-owned slots, monitor-mode pending-affordance and host-bridge mutation blocking, fork-vs-child routing discrimination, child-session metadata equality/update handling, restore/unsafe-movement proof, and a keyboard/context-menu same-tab swap fallback. Focused Zellij and controls reruns passed; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed; `git diff --check` passed. |
| 2026-06-05 | `@build` | Corrected second independent-review remaining blockers only. | Done | Monitor mode now hides composer/attach/submit surfaces through operator-input-aware bindings, queues approval/question sync on mode changes, cancels HostBridge awaits, and blocks stale auto-responses; focused monitor tests passed. Started fixed-recent slot reassignment now marks changed started slots for reset/restart through the existing pane-start path while preserving pane/control identity; focused slot reassignment test passed. Incompatible restored subagent slot assignment metadata now clears when exact session binding is rejected; focused restore-path test passed. Initial fast-suite run timed out after two failures; both exact failures passed on rerun, and final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with a longer timeout. `git diff --check` and anchored changed-file conflict-marker scan passed. |
| 2026-06-05 | `gpt-5.5 final repair` | Corrected final-review monitor command-palette blocker and classified/fixed the source workspace-retarget risk. | Done | Monitor mode now fail-closes command-palette keyboard/menu/stale-item routes and hides the session-menu palette entry; focused controls tests passed. Source pane workspace retarget/switch now closes owned subagent slots through normal pane close semantics before source binding is replaced/cleared; focused Zellij test passed. Final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed; `git diff --check` passed; conflict-marker scan had one false positive from a markdown underline fixture. |
| 2026-06-06 | User + `gpt-5.5 docs lane` | Recorded accepted future drag affordance UI decision without implementing or marking it implemented. | Done | Existing pane header/title area must be draggable in a future UI pass, excluding buttons/menus/interactive controls, with a subtle standard dotted grip on hover/focus inside existing header chrome, tight density, no extra row, no `HeaderContent`, and no up/down/sort/four-way/menu/ellipsis icons. |
| 2026-06-06 | `@general` | Repaired drag-affordance handoff gaps and unrelated-file scope. | Done | Removed the visible `⇅` button and `HeaderContent` usage; drag starts from the existing `OpenCodeControl` header/title row with button/menu/text-input controls excluded; Shift+F10/context-menu swap fallback remains on that surface; the existing pane toolbar detail button is labeled `Workspace / Panels...` and tests its Subagent Panels context-menu path. Removed unrelated future opencode agent/skill precedent research plan and its index route from this task branch. Initial focused test command hit an output-file lock/build error; serial rerun exposed a header hit-test failure; after repair, focused Zellij tests for the header drag surface and pane toolbar detail passed. `git diff --check` passed; repo-wide conflict-marker scan reported only the known markdown Setext-heading fixture underline in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeMarkdownRendererTests.cs`. |
| 2026-06-06 | `@general` | Repaired pane-header keyboard context-menu timing for Shift+F10/App-key without changing right-click/context-request behavior. | Done | Pane header no longer opens its move menu during `KeyDown`; it marks the context-menu key pending and raises Avalonia `ContextRequested` from the matching `KeyUp`, so the attached `ContextMenu` path opens after key release. Focused headless coverage now asserts `KeyDown` is handled without opening, Shift+F10 and Apps `KeyUp` open the menu, direct `ContextRequested` still opens the attached menu, and same-tab swap item behavior still works. Initial focused test command hit an output-file lock/build error; serial exact rerun passed. Final `dotnet test OpenCodeAvalonia.sln --no-restore -m:1 --filter "Speed!=Slow"` passed; `git diff --check` passed. Manual GUI smoke remains not run by agent policy. |
| 2026-06-06 | `@general` | Hardened pane-header keyboard context-menu pending state against stale key-up delivery. | Done | Pending Shift+F10/App-key state now clears on header focus loss, non-context-menu `KeyDown`, and mismatched `KeyUp`, while matching `KeyUp` still raises `ContextRequested`. Focused headless coverage asserts stale key-up after focus loss and after a mismatched new key sequence does not open the move menu; Shift+F10, Apps, direct `ContextRequested`, and same-tab swap assertions remain in the same test. Exact focused Zellij test passed; `git diff --check` passed. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| All-active subagent panels | Claiming panels open only while child/subagent turns are active, plus 10-second post-finish grace | Reliable child/subagent active-turn start/finish facts, or explicit acceptance of a degraded approximation | Current normalized child references do not expose active/done state for unopened children; attached child panes can report their own state only after the shell already opened them, which is not enough to decide discovery-time active membership without faking from catalog/update timing | No degraded fallback used; `All active (deferred)` is disabled in the Subagent Panels menu and fixed-recent remains the implemented policy | User defined target semantics; no degraded approximation accepted | Deferred/blocked | Prove or add normalized active-turn facts before claiming all-active |
| Manual visual validation for drag/header affordance | Claiming operator-accepted visual appearance, hover/focus grip appearance, or desktop GUI smoke | Explicit operator-run visual/manual UI checkpoint | Agents are not authorized to launch DebugHost/Zellij SampleHost GUI smoke in this task; no human visual checkpoint was performed in this lane | Deterministic headless tests assert no extra `HeaderContent` row, no `⇅` button, existing header/title drag surface, excluded interactive controls, keyboard/context-menu swap fallback, and labeled Subagent Panels path | Not requested/authorized for this implementation lane | Not run | Coordinator/operator can run a manual visual checkpoint later if visual acceptance is required |
