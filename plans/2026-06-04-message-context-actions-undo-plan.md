# Message Context Actions And Undo Visual Parity Plan

Date: 2026-06-04

## Scope

Plan, but do not implement, a control/runtime follow-up for two related operator-parity issues discussed with the user:

1. `/undo` is accepted as a runtime action but does not visibly roll back the transcript.
2. Transcript message right-click context menus should add:
   - `Copy all` when the existing side-bubble `Copy message` affordance is present, using identical copy behavior.
   - `Revert` and `Fork` only for eligible user messages.

This is reusable control/runtime behavior under `src/`, not Zellij SampleHost shell behavior. Host-owned routing still applies to fork results: the control raises navigation requests, while host apps decide whether to open a new tab, pane, or existing-session route.

## Investigation Input

| Lane | Task id | Scope | Result used |
| --- | --- | --- | --- |
| Runtime undo path | `session-id-0476` | Read-only runtime route/refresh/revert-cursor investigation | Confirmed `/undo` likely posts successfully but the runtime publishes all messages instead of hiding rows at/after the revert cursor. |
| Control undo dispatch | `session-id-0475` | Read-only `/undo` slash dispatch and operator visibility investigation | Confirmed `/undo` with no arguments executes as a runtime action when enabled; if disabled/hidden it can fall through as a prompt, but the user's observation that it disappeared from the composer and did not appear as a user message points to accepted action execution. |
| Upstream revert semantics | `session-id-0474` | Read-only upstream route/UI behavior investigation | Confirmed upstream revert is cursor-based rather than deletion-based; UI hides messages at/after `session.revert.messageID`, and prompt restoration is UI-owned. |
| Context menu feasibility | `session-id-0473` | Read-only transcript context menu and copy affordance investigation | Found no whole-message context menu today, identified existing side `Copy message` button and handler, and recommended extracting shared copy-by-message-id behavior for `Copy all`. |
| Revert/fork action feasibility | `session-id-0472` | Read-only selected-message revert/fork contract investigation | Confirmed selected-message `Fork` fits existing `SourceMessageId` runtime invocation, while selected-message `Revert` is not supported by the current `Undo` contract and needs a first-class selected-message route/action shape. |
| UX parity review | `session-id-0471` | Read-only upstream/current docs parity review | Confirmed request fits reusable control/runtime boundaries; upstream TUI has message-level Copy/Revert/Fork, but OpenCodeAvalonia currently only exposes message-level Copy and session-level Undo. |

## Current Behavior Summary

- `OpenCodeControl` recognizes `/undo` as a control-local runtime action only when the active session advertises an enabled `OpenCodeRuntimeActionKind.Undo`; otherwise slash text can continue through the ordinary prompt fallback path.
- User observation for this task: typing `/undo` clears from the composer and does not appear as a new user message, which strongly indicates the runtime action path is being used rather than prompt fallback.
- Built-in runtime maps Undo to `POST /session/{SessionId}/revert` with `messageID = GetLastVisibleUserMessageId()`.
- The runtime parses `session.revert.messageID` into `_revertMessageId` and uses it for runtime-action availability/targeting.
- The runtime rebuilds public transcript state from restored plus live messages without applying `_revertMessageId` as a visual filter, so `/session/{id}/message` still returns all backend messages and the control keeps rendering them.
- Upstream OpenCode revert does not delete messages immediately. It stores a revert cursor; UI layers hide messages at/after the cursor and may show a restore/reverted boundary affordance.
- The existing side-bubble copy affordance is `Copy message`, shown only when `OpenCodeMessageViewItem.CanCopy` is true and a transcript block hosts the message action cluster.
- There is no whole-message right-click menu today. The only custom transcript context menu is link-specific inside rich selectable prose.
- The existing message copy handler is button-shaped; a future context-menu item should share extracted copy-by-message-id logic rather than call the button handler directly.
- Current selected-message `Fork` is feasible through `OpenCodeRuntimeActionInvocation.SourceMessageId` and existing runtime validation.
- Current selected-message `Revert` is not equivalent to current `Undo`; current Undo always targets the last visible live user message, not an arbitrary selected message.

## Product Guardrails

- Do not implement sample-only runtime workarounds in Zellij SampleHost.
- Do not make hidden/reverted/imported/synthetic transcript rows executable action targets.
- Do not show `Copy all` unless the exact side-bubble copy affordance would be present for that message.
- Do not label current session-level Undo as per-message `Revert` unless the selected message is exactly the current last visible live user-message target.
- Prefer a first-class selected-message revert invocation over UI code that guesses or reuses the wrong session-level action.
- Fork may create a child/fork session, but navigation remains host-owned through `SessionNavigationRequested`.
- Keep prompt restoration explicitly scoped. If not implemented with selected-message revert, document the narrowed behavior; do not claim full upstream parity.
- Avoid stealing link-specific context menus from `SelectableRichProseText`; link context actions should continue to work where applicable.

## Proposed Implementation Sequence

### 1. Fix Undo Visual Projection First

Goal: make accepted `/undo` visibly roll back the conversation before adding new per-message action chrome.

Shape:
- Apply the current revert cursor to displayed live transcript messages, hiding messages at/after `_revertMessageId` in the runtime/control projection path.
- Preserve imported/restored message safety: imported snapshot messages must remain historical and must not become executable runtime-action targets.
- Add a visible restore/reverted boundary only if the design is clear and testable; otherwise a first slice may simply hide reverted rows and update action availability honestly.
- Recheck work-boundary/compaction projection assumptions after hiding rows so represented archived ranges do not expose hidden reverted content as active history.

Validation targets:
- Runtime tests proving `POST /revert` updates cursor and published `Messages` hide rows at/after the cursor.
- Control transcript tests proving `/undo` removes or hides the expected rows after refresh.
- Regression tests proving imported snapshot messages still do not enable compact/undo/fork targets.

### 2. Add Shared Message Copy Helper

Goal: make `Copy all` context-menu behavior identical to the existing side-bubble `Copy message` behavior.

Shape:
- Extract the current `OnCopyMessageClick` body into a private helper that takes a message id and uses the same `message.PlainText`, same clipboard route, and same `MessageInvoked(..., "copy")` notification.
- Keep the existing side button as a wrapper around that helper.
- Use the same helper for future `Copy all` context-menu item.

Validation targets:
- Existing copy-button tests remain green.
- New context-menu copy test proves `Copy all` copies the same plain text and raises the same message action as the side button.

### 3. Add Whole-Message Context Menu Surface

Goal: add message context actions without changing bubble layout or link-specific context menus.

Shape:
- Attach a context menu at the message row or action-host block level with explicit message-id command parameters.
- Show `Copy all` only when the current side-bubble copy button would be visible. If attached at the whole-message root, compute/gate on both message `CanCopy` and an action-host block equivalent to `HostsMessageActionCluster`.
- Keep link context menus intact. If right-clicking directly on an accepted rich link must keep link actions, message-level menu should either not override that surface or should be attached only outside link-owned text controls.

Validation targets:
- User and assistant messages with side copy show `Copy all` in the message context menu.
- Messages without side copy do not show `Copy all`.
- Link context menu behavior remains unchanged.
- Nested transcript/detail messages are either intentionally covered or intentionally excluded with tests.

### 4. Add User-Message Fork Context Action

Goal: expose selected-message fork for eligible user messages through existing runtime invocation context.

Shape:
- Show `Fork` only for real current live user messages that are before the active revert boundary and whose session exposes an enabled Fork runtime action.
- Dispatch `ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork) { SourceMessageId = message.Id })`.
- Preserve existing fail-closed runtime validation for unknown, imported, synthetic, or reverted source ids.
- Let the existing `SessionNavigationRequested` event carry the returned fork session reference.

Validation targets:
- Context-menu `Fork` on a live user message posts the selected `messageID` and raises navigation when the runtime returns a fork reference.
- No `Fork` item on assistant messages, imported snapshot messages, synthetic original-prompt rows, or reverted/hidden rows.
- Host-provided sessions that ignore invocation context remain safely gated or documented through capability expectations.

### 5. Add Selected-Message Revert As A First-Class Runtime Action

Goal: make user-message `Revert` mean the selected message, not whichever message current session-level Undo would choose.

Shape:
- Extend the runtime action invocation contract so Undo/Revert can carry an optional selected source message id, or introduce a clearer selected-message revert path if that avoids overloading session-level Undo semantics.
- Built-in runtime should post `/session/{id}/revert` with the selected current live user `messageID` when provided.
- Runtime must reject assistant, imported, synthetic, unknown, and currently reverted/hidden message ids before posting.
- Decide whether the menu label is `Revert` while slash command remains `/undo`, or whether Core naming needs a separate `Revert` concept. Prefer not to break existing `OpenCodeRuntimeActionKind.Undo` public contracts unless the behavior cannot be expressed safely.
- Treat prompt restoration as a separate explicit slice unless implemented here with normalized prompt parts. If omitted, document that Revert hides/rolls back transcript state but does not restore the selected prompt into the composer.

Validation targets:
- Selected older live user message reverts to that message id, not the last visible user message.
- Latest live user message still matches `/undo` behavior.
- Reverted/hidden messages cannot be selected or posted.
- Runtime action availability refreshes after selected-message revert.
- Redo behavior is classified: current direct `/unrevert` remains coarse unless a separate stepwise redo fix is promoted.

## UX Decisions To Confirm Before Implementation

| Decision | Recommended default | Rationale |
| --- | --- | --- |
| Context menu item text for copy | `Copy all` | Matches user request while reusing current full-message plain-text copy behavior. |
| Existing side-button tooltip/name | Leave as `Copy message` | Avoid unrelated visible copy churn; `Copy all` can be context-menu wording only. |
| User-message item text | `Revert` and `Fork` | Matches user request and upstream message-action language. |
| Revert prompt restoration | Defer unless normalized prompt-part restoration is implemented and tested | Upstream restores prompt parts, but current OCA revert support is cursor/action based; avoid claiming richer behavior silently. |
| Revert visual marker | Optional first slice | Hiding rows is the correctness fix; marker design can be added if simple and accessible. |
| Right-click on links | Preserve link menu first | Existing link menu has specific Open/Copy link target/Copy link text behavior and should not regress. |

## Known Risks And Blockers

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Current undo visual gap | New `Revert` menu would appear broken or act on confusing visible rows | Fix revert-cursor visual projection before or with message-level revert. |
| Selected-message revert not in current contract | UI could revert the wrong turn if it calls session-level Undo | Add first-class selected-message invocation or restrict menu to exact current undo target. |
| Imported/synthetic messages | Could expose unsafe executable actions on historical/display-only rows | Gate actions on current live runtime facts, not rendered role alone. |
| Link context menu conflict | Message-level menu could hide link open/copy actions | Keep link surfaces owning their context menu or scope message menu outside link controls. |
| `Copy all` wording | Could imply copying tool details or whole session transcript | Document/test that it is identical to current message plain-text copy. |
| Host navigation expectations for fork | User may expect Zellij panes/tabs to open automatically | Keep control event behavior and record SampleHost fork routing as separate host-owned work. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Record user observation about `/undo` | Complete | User reported `/undo` disappeared from composer, did not become a user message, and did not visibly roll back transcript. |
| Investigate runtime undo behavior | Complete | Read-only lane `session-id-0476`. |
| Investigate control `/undo` dispatch behavior | Complete | Read-only lane `session-id-0475`. |
| Investigate upstream revert semantics | Complete | Read-only lane `session-id-0474`. |
| Investigate context menu/copy feasibility | Complete | Read-only lane `session-id-0473`. |
| Investigate selected revert/fork feasibility | Complete | Read-only lane `session-id-0472`. |
| Investigate upstream/current UX parity | Complete | Read-only lane `session-id-0471`. |
| Create this plan | Complete | `plans/2026-06-04-message-context-actions-undo-plan.md`. |
| Validate plan-only changes | Complete | `git diff --check` passed; conflict-marker scan over `plans/*.md` passed; diff/status reviewed as docs-only. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Prompt restoration on Revert | Full upstream-like message revert UX | Decide whether Revert should also restore the selected prompt into composer for the first implementation slice | This is a product UX decision, not just a code fact | Proposed bypass: implement transcript revert first and record prompt restoration as deferred/narrowed behavior | Not yet confirmed | Open | Ask before claiming full upstream Revert parity. |
| Zellij fork destination | Host shell behavior after selected-message fork | Decide later how Zellij should route forked sessions into panes/tabs | Host routing is outside reusable control behavior | Proposed bypass: keep control event only and leave SampleHost wiring for later | User already suggested worrying about Zellij fork later | Deferred | Do not implement SampleHost fork routing in the control slice. |
| Manual UI acceptance | Right-click/context-menu feel and discoverability | Operator visual/manual acceptance after implementation | Automated tests cannot fully validate subjective menu feel | Proposed bypass: deterministic tests plus optional manual smoke when implementation exists | Not requested for this plan | Deferred | Record as manual validation if implementation proceeds. |

## Validation

Plan-only validation completed for this task:

- `git diff --check` passed with no output.
- Conflict-marker scan over `plans/*.md` passed with no matches.
- Diff/status reviewed: only `plans/README.md` and `plans/2026-06-04-message-context-actions-undo-plan.md` changed.

Product build, tests, sidecar proof, and UI smoke are not applicable to this plan-only record. They are required before implementation claims for undo visual projection or message context actions.
