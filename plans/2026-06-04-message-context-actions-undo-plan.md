# Message Context Actions And Undo Visual Parity Plan

Date: 2026-06-04

## Status

- Phase: implementation source-tested in assigned task worktree; live sidecar proof blocked.
- Last updated: 2026-06-04.
- Current confidence: high for runnable non-GUI/source-tested behavior; no supported custom-sidecar route parity claim for `/revert` or `/unrevert` until live current-RID sidecar validation passes.
- Next action: provide `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` or an app-local/artifact current-RID `opencode` sidecar, then run `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"`.
- Human decisions: none for the recommended first implementation slice. Prompt restoration is deferred by default unless the user explicitly promotes full upstream-like prompt restoration into scope.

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
| Max-confidence runtime/contracts review | `session-id-0470` | Read-only runtime/session semantics and contract review | Identified order-based revert filtering, cursor-change rebuild, new-prompt-after-revert handling, derived-surface filtering, and source-aware runtime-action gating as required refinements. |
| Max-confidence control/Avalonia UX review | `session-id-0469` | Read-only control, context-menu, link-menu, copy, and accessibility review | Confirmed link menus must keep ownership, `Copy all` must follow side-copy visibility even for display-only rows, runtime actions must stay top-level/live/source-aware, and keyboard/accessibility acceptance criteria are needed. |
| Max-confidence validation/proof review | `session-id-0468` | Read-only validation strategy and proof-quality review | Added non-lexical id, fake-server revert/unrevert, context-menu parity, nested-row, docs, and live-sidecar-proof classification requirements. |
| Max-confidence product/API boundary review | `session-id-0467` | Read-only product boundary, public API, and docs review | Confirmed reusable `src/` boundary, host-owned fork routing, no new `Revert` enum by default, source-aware capability need, and docs updates required if public contracts change. |
| Implementation validation | `session-id-0466` | Non-GUI validation and blocker classification | Runnable non-GUI validation passed; live current-RID sidecar proof is blocked by missing sidecar artifact/environment. |

## Current Behavior Summary

- `OpenCodeControl` recognizes `/undo` as a control-local runtime action only when the active session advertises an enabled `OpenCodeRuntimeActionKind.Undo`; otherwise slash text can continue through the ordinary prompt fallback path.
- User observation for this task: typing `/undo` clears from the composer and does not appear as a new user message, which strongly indicates the runtime action path is being used rather than prompt fallback.
- Built-in runtime maps Undo to `POST /session/{SessionId}/revert` with `messageID = GetLastVisibleUserMessageId()`.
- The runtime parses `session.revert.messageID` into `_revertMessageId` and uses it for runtime-action availability/targeting.
- Current revert-boundary helper logic compares message ids lexically. Future visual filtering and selected-action eligibility must instead locate the cursor in transcript/live-message order, because backend message ids are not guaranteed to sort in display order.
- The runtime rebuilds public transcript state from restored plus live messages without applying `_revertMessageId` as a visual filter, so `/session/{id}/message` still returns all backend messages and the control keeps rendering them.
- Upstream OpenCode revert does not delete messages immediately. It stores a revert cursor; UI layers hide messages at/after the cursor and may show a restore/reverted boundary affordance.
- The existing side-bubble copy affordance is `Copy message`, shown only when `OpenCodeMessageViewItem.CanCopy` is true and a transcript block hosts the message action cluster.
- Display-only rows, including synthetic original-prompt or nested/detail rows, may legitimately expose the side copy affordance. Copy eligibility must stay separate from runtime-action eligibility.
- There is no whole-message right-click menu today. The only custom transcript context menu is link-specific inside rich selectable prose.
- Transcript templates are reused inside working/compaction/detail surfaces, so any root-attached message context menu needs explicit top-level/current-live guards for executable runtime actions.
- The existing message copy handler is button-shaped; a future context-menu item should share extracted copy-by-message-id logic rather than call the button handler directly.
- Current selected-message `Fork` is feasible through `OpenCodeRuntimeActionInvocation.SourceMessageId` and existing runtime validation.
- Host-provided runtime action sessions can ignore `OpenCodeRuntimeActionInvocation.SourceMessageId` through the default interface path, so selected-message `Fork` and `Revert` must be hidden unless the active session/runtime action advertises source-message invocation support.
- Current selected-message `Revert` is not equivalent to current `Undo`; current Undo always targets the last visible live user message, not an arbitrary selected message.

## Product Guardrails

- Do not implement sample-only runtime workarounds in Zellij SampleHost.
- Do not make hidden/reverted/imported/synthetic transcript rows executable action targets.
- Do not show `Copy all` unless the exact side-bubble copy affordance would be present for that message.
- `Copy all` may be available on display-only rows when the side copy button is available there; do not infer runtime-action eligibility from copy eligibility.
- Do not label current session-level Undo as per-message `Revert` unless the selected message is exactly the current last visible live user-message target.
- Prefer `OpenCodeRuntimeActionKind.Undo` plus `OpenCodeRuntimeActionInvocation.SourceMessageId` for selected-message `Revert`, but only after adding or detecting explicit source-message support; add a new public `Revert` concept only if `Undo` cannot express the behavior safely.
- Use transcript/live-message order for revert boundaries. Do not use lexical message-id ordering for hiding rows, computing action targets, or determining whether a row is before the revert boundary.
- Keep full live-message storage separate from visible-live projection so redo/unrevert, child-session references, tool/activity state, and compaction/work-boundary logic can remain honest while the public transcript hides reverted rows.
- Rebuild public transcript and action availability whenever the revert cursor changes, including session-info-only updates, revert/unrevert responses, refreshes, and a new prompt after a revert.
- Do not show selected-message `Revert` or `Fork` merely because session-level `Undo` or `Fork` is enabled. The active action capability must prove selected source-message context is honored, or the menu item must stay hidden/fail closed.
- Fork may create a child/fork session, but navigation remains host-owned through `SessionNavigationRequested`.
- Keep prompt restoration explicitly scoped. If not implemented with selected-message revert, document the narrowed behavior; do not claim full upstream parity.
- Avoid stealing link-specific context menus from `SelectableRichProseText`; link context actions should continue to work where applicable.
- Do not make right-click the only accessible path without an equivalent focusable/menu affordance or verified keyboard context-menu behavior.

## Proposed Implementation Sequence

### 1. Fix Undo Visual Projection First

Goal: make accepted `/undo` visibly roll back the conversation before adding new per-message action chrome.

Shape:
- Apply the current revert cursor to displayed live transcript messages by finding `_revertMessageId` in the ordered live-message list and hiding messages at/after that index in the runtime/control projection path.
- Do not use lexical message-id comparison for boundary checks. If the cursor cannot be found in the current live list, fail closed for action targeting and avoid guessing a visual boundary.
- Keep `_liveMessages` as the full authoritative live route state, and introduce or reuse a visible-live projection for public `Messages` and control rendering.
- Preserve imported/restored message safety: imported snapshot messages must remain historical and must not become executable runtime-action targets.
- Rebuild public transcript state and runtime action availability when `_revertMessageId` changes from any source, including session-info-only updates, revert/unrevert responses, refreshes, and new prompt submission after a reverted state.
- Apply the visible-live projection consistently to derived public surfaces that currently reason over live rows, including runtime action options, child-session references, tool/activity summaries, work-boundary data, and compaction projection.
- Add a visible restore/reverted boundary only if the design is clear and testable; otherwise a first slice may simply hide reverted rows and update action availability honestly.
- Recheck work-boundary/compaction projection assumptions after hiding rows so represented archived ranges do not expose hidden reverted content as active history.

Validation targets:
- Runtime tests proving `POST /revert` updates cursor and published `Messages` hide rows at/after the cursor by transcript order, including non-lexically sorted message ids.
- Runtime tests proving cursor changes discovered through session info without a fresh message list rebuild still update public projection/action availability.
- Runtime tests proving `/unrevert` clears the cursor and re-shows rows.
- Runtime tests proving a new prompt after revert does not remain hidden behind a stale local cursor.
- Control transcript tests proving `/undo` removes or hides the expected rows after refresh.
- Regression tests proving imported snapshot messages still do not enable compact/undo/fork targets.
- Regression tests proving child-session, tool/activity, work-boundary, and compaction surfaces do not expose hidden/reverted live rows as active targets.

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
- Allow `Copy all` on nested/detail or display-only rows only when the side copy button is actually rendered there; do not let that copy permission imply `Revert` or `Fork` eligibility.
- Keep link context menus intact. If right-clicking directly on an accepted rich link must keep link actions, message-level menu should either not override that surface or should be attached only outside link-owned text controls.
- Add an accessible invocation path: either the message context target is focusable and supports keyboard context-menu invocation, or an equivalent accessible overflow/menu affordance is exposed with automation text.

Validation targets:
- User and assistant messages with side copy show `Copy all` in the message context menu.
- Messages without side copy do not show `Copy all`.
- Link context menu behavior remains unchanged.
- Nested transcript/detail messages are either intentionally covered or intentionally excluded with tests.
- Keyboard/context-menu accessibility is covered by control tests where feasible, with manual UI acceptance recorded separately if needed.

### 4. Add User-Message Fork Context Action

Goal: expose selected-message fork for eligible user messages through existing runtime invocation context.

Shape:
- Show `Fork` only for real current top-level live user messages that are before the active revert boundary, whose session exposes an enabled Fork runtime action, and whose action capability proves `SourceMessageId` is honored.
- Dispatch `ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork) { SourceMessageId = message.Id })`.
- Preserve fail-closed runtime validation for unknown, assistant, imported, synthetic, nested/detail, or reverted/hidden source ids.
- Let the existing `SessionNavigationRequested` event carry the returned fork session reference.
- Host-provided sessions that do not advertise selected-source support must not show the per-message `Fork` item, even if a session-level Fork action is enabled.

Validation targets:
- Context-menu `Fork` on a live user message posts the selected `messageID` and raises navigation when the runtime returns a fork reference.
- No `Fork` item on assistant messages, imported snapshot messages, synthetic original-prompt rows, or reverted/hidden rows.
- No `Fork` item on nested/detail transcript rows unless a future slice proves they are current live top-level rows.
- Host-provided sessions that ignore invocation context remain safely gated by source-support capability and never fork the wrong/default message from the context menu.

### 5. Add Selected-Message Revert As A First-Class Runtime Action

Goal: make user-message `Revert` mean the selected message, not whichever message current session-level Undo would choose.

Shape:
- Use the existing `OpenCodeRuntimeActionKind.Undo` with `OpenCodeRuntimeActionInvocation.SourceMessageId` as the default selected-message revert shape, and add/detect explicit source-message support so host-provided sessions that ignore invocation context do not expose the menu item.
- Introduce a new public `Revert` action kind only if implementation proves that selected-message revert cannot be expressed safely through source-aware `Undo` without compatibility ambiguity.
- Built-in runtime should post `/session/{id}/revert` with the selected current live user `messageID` when provided.
- Runtime must reject assistant, imported, synthetic, nested/detail, unknown, and currently reverted/hidden message ids before posting.
- Decide whether the menu label is `Revert` while slash command remains `/undo`, or whether Core naming needs a separate `Revert` concept. Prefer not to break existing `OpenCodeRuntimeActionKind.Undo` public contracts unless the behavior cannot be expressed safely.
- Treat prompt restoration as a separate explicit slice unless implemented here with normalized prompt parts. If omitted, document that Revert hides/rolls back transcript state but does not restore the selected prompt into the composer.

Validation targets:
- Selected older live user message reverts to that message id, not the last visible user message.
- Latest live user message still matches `/undo` behavior.
- Reverted/hidden messages cannot be selected or posted.
- Host-provided sessions without source-aware Undo support do not show selected-message `Revert` and cannot silently revert the wrong turn.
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
| Selected-source contract shape | Use source-aware `Undo`/`Fork` capability plus `SourceMessageId`; add a new `Revert` enum only if needed | Preserves public API compatibility while preventing host sessions that ignore invocation context from exposing unsafe per-message actions. |
| Revert boundary ordering | Transcript order, not message-id sort order | Current ids are not guaranteed to be lexically sortable by conversation order. |
| Copy eligibility vs runtime-action eligibility | Keep separate | Copy may be safe for display-only/synthetic/nested rows when side copy is visible; `Revert`/`Fork` must stay live/top-level/source-aware only. |

## Max-Confidence Synthesis

Four additional read-only `investigate` review lanes stress-tested the plan after the initial investigation. The synthesis updates are:

- The revert cursor must be applied by ordered live-message position. Lexical message-id comparison is a known unsafe shortcut and should not be reused for visual hiding or action eligibility.
- `_liveMessages` should remain the complete live route state; public transcript rendering and action targeting should use a visible-live projection that respects the revert cursor.
- Revert cursor changes must trigger projection/action rebuilds even when they arrive through session info rather than a full `/message` refresh.
- New prompt submission after a revert needs explicit handling so optimistic/new live rows are not hidden behind a stale local cursor.
- Selected-message `Fork` and `Revert` need explicit source-message support gating because host-provided action sessions can ignore `SourceMessageId` through the default interface path.
- `Copy all` should follow side-copy visibility exactly, including display-only rows where side copy already appears, but that must not grant executable runtime-action eligibility.
- Nested/detail transcript rows need explicit classification: copy may follow side copy, while `Revert`/`Fork` default to top-level current live user rows only.
- Link-owned context menus should win on link text; message context menus should attach outside link-owned surfaces or otherwise preserve link actions.
- The implementation slice should include keyboard/accessibility acceptance criteria for the new menu surface.
- Validation needs non-lexical id tests, session-info-only cursor tests, fake-server `/revert` and `/unrevert` route-effect tests, context-menu copy parity tests, link-menu regression tests, nested-row eligibility tests, and explicit live-sidecar-proof classification before claiming sidecar route parity.

## Human Decisions

None for the recommended first implementation slice.

The default is to implement transcript rollback and selected-message action eligibility without restoring the selected prompt into the composer. Prompt restoration becomes a human-needed product decision only if the implementation is asked to claim full upstream-like `Revert` parity in the first slice.

## Known Risks And Blockers

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Current undo visual gap | New `Revert` menu would appear broken or act on confusing visible rows | Fix revert-cursor visual projection before or with message-level revert. |
| Selected-message revert not in current contract | UI could revert the wrong turn if it calls session-level Undo | Add first-class selected-message invocation or restrict menu to exact current undo target. |
| Imported/synthetic messages | Could expose unsafe executable actions on historical/display-only rows | Gate actions on current live runtime facts, not rendered role alone. |
| Link context menu conflict | Message-level menu could hide link open/copy actions | Keep link surfaces owning their context menu or scope message menu outside link controls. |
| `Copy all` wording | Could imply copying tool details or whole session transcript | Document/test that it is identical to current message plain-text copy. |
| Host navigation expectations for fork | User may expect Zellij panes/tabs to open automatically | Keep control event behavior and record SampleHost fork routing as separate host-owned work. |
| Lexical revert-boundary ordering | Could hide or target the wrong rows for non-sortable backend ids | Locate the revert cursor by live transcript order and add non-lexical id regression tests. |
| Host sessions ignoring `SourceMessageId` | Per-message `Fork`/`Revert` could act on the last/default message instead of the selected row | Add or detect source-aware action capability and hide per-message runtime actions unless it is present. |
| New prompt after revert | Optimistic/new prompt rows could remain hidden by a stale local cursor | Explicitly clear or refresh cursor state on accepted new prompt after revert, with regression tests. |
| Accessibility gap | Right-click-only actions would be hard to discover/use by keyboard or assistive tech | Add a focusable context-menu target or equivalent accessible menu affordance with automation text and tests/manual acceptance. |
| Proof-level mismatch | Fake-server/source tests alone could be overstated as current sidecar parity | Record fake-server/source-only scope unless live current-RID custom-sidecar proof is run for runtime route claims. |
| Missing current-RID sidecar proof | `/revert` and `/unrevert` custom-sidecar route parity remains unproven against the supported runtime artifact | Do not claim supported route parity until `Risk=RuntimeSidecar` passes with a valid current-RID sidecar artifact/environment. |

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
| Run max-confidence runtime/contracts review | Complete | Read-only lane `session-id-0470`. |
| Run max-confidence control/Avalonia UX review | Complete | Read-only lane `session-id-0469`. |
| Run max-confidence validation/proof review | Complete | Read-only lane `session-id-0468`. |
| Run max-confidence product/API boundary review | Complete | Read-only lane `session-id-0467`. |
| Synthesize max-confidence findings | Complete | Added order-based revert filtering, source-aware action gating, derived-surface filtering, accessibility, and validation proof requirements to this plan. |
| Create this plan | Complete | `plans/2026-06-04-message-context-actions-undo-plan.md`. |
| Validate plan-only changes | Complete | `git diff --check` passed; conflict-marker scan over `plans/*.md` passed; diff/status reviewed as docs-only. |
| Validate max-confidence plan update | Complete | `git diff --check` passed; conflict-marker scan over Markdown passed; diff/status reviewed as docs-only. |
| Add source-aware runtime action option contract | Complete | `OpenCodeRuntimeActionOption.SupportedSourceMessageIds` added and documented; Core contract test updated. |
| Implement order-based revert projection | Complete | Runtime keeps full `_liveMessages`, projects visible live rows by locating `_revertMessageId` in live-message order, applies accepted Undo/Redo cursor immediately, and clears stale cursor on new prompt submission. |
| Implement selected-source Undo/Revert routing | Complete | Built-in runtime uses `OpenCodeRuntimeActionKind.Undo` plus `OpenCodeRuntimeActionInvocation.SourceMessageId` for selected-source revert and rejects sources not in current visible live user messages. |
| Implement message context menu actions | Complete | Row context menu exposes `Copy all`, `Fork`, and `Revert` with copy parity and explicit source-id gating; link-owned rich prose menus remain intact. |
| Add focused runtime tests | Complete | Added non-lexical live-order projection, selected-source undo/redo projection refresh, and new-prompt-after-revert tests. |
| Add focused control tests | Complete | Added context-menu copy/source-action gating and link-menu preservation tests. |
| Update current reference docs | Complete | Updated `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, and `docs/architecture/current-state.md`; prompt restoration documented as not implemented. |
| Record implementation validation lane results | Complete | Validation lane `session-id-0466` recorded runnable non-GUI pass results and current-RID sidecar blocker in this plan. |
| Fix selectable text context-menu routing | Complete | Normal right-click/context requests on visible selectable transcript text now open the ancestor message action menu; pointer-down no longer opens row menus; actual rich-prose link hits still use link-owned context menus. |
| Add focused text-routing control tests | Complete | Added headless right-click coverage for plain selectable text, non-link rich prose, actual rich-prose link menu preservation, and single-open row menu lifecycle. |
| Fix transcript context-menu lifecycle | Complete | ContextRequested is now the only control path that opens row message menus; opening row menus closes other transcript row/link menus, and link menu open closes stale row menus while preserving link ownership. |
| Update text-routing docs | Complete | Updated `docs/reference/transcript-projection.md` and `docs/architecture/current-state.md` so message actions are no longer described as row-chrome-only behavior. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Prompt restoration on Revert | Full upstream-like message revert UX | Decide whether Revert should also restore the selected prompt into composer for the first implementation slice | This is a product UX decision, not just a code fact | Implemented bypass: selected-message Revert performs transcript rollback only through source-aware Undo; docs/tests do not claim prompt restoration | Not needed for requested implementation slice | Deferred by default | Ask only before claiming full upstream Revert parity. |
| Zellij fork destination | Host shell behavior after selected-message fork | Decide later how Zellij should route forked sessions into panes/tabs | Host routing is outside reusable control behavior | Proposed bypass: keep control event only and leave SampleHost wiring for later | User already suggested worrying about Zellij fork later | Deferred | Do not implement SampleHost fork routing in the control slice. |
| Manual UI acceptance | Right-click/context-menu feel and discoverability | Operator visual/manual acceptance after implementation | Automated tests cannot fully validate subjective menu feel, and agents must not launch UI/Windows smoke without explicit authorization | Bypass used: deterministic non-GUI tests; manual UI/Windows smoke remains not run by policy | Not requested for this validation lane | Not run | Run only through an explicitly authorized manual/operator UI smoke route. |
| Live current-RID custom sidecar proof | Supported custom-sidecar route parity for `/revert` and `/unrevert` | Provide `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/*/native/opencode*`, or `artifacts/opencode-sidecars/**/opencode*` | Validation lane found none of the accepted sidecar artifact/environment paths present | Bypass used: source-tested/fake-server-tested and capability-gated behavior only; no route-parity claim | Not provided | Blocked | Provide a current-RID sidecar artifact/environment, then run `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"`. |

## Validation

Plan-only validation completed for this task:

- `git diff --check` passed with no output.
- Conflict-marker scan over `plans/*.md` passed with no matches.
- Diff/status reviewed: only `plans/README.md` and `plans/2026-06-04-message-context-actions-undo-plan.md` changed.

Max-confidence update validation completed after this review:

- `git diff --check` passed with no output.
- Conflict-marker scan over Markdown passed with no matches.
- Diff/status reviewed: only `plans/2026-06-04-message-context-actions-undo-plan.md` changed in the max-confidence follow-up.

Product build, tests, sidecar proof, and UI smoke were not applicable to the earlier plan-only records. Implementation validation is recorded below.

Implementation validation in this task worktree:

Validation lane `session-id-0466` recorded these results:

- `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --filter "FullyQualifiedName~OpenCodeContracts"` passed: 16 passed, 0 failed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimeProjectionHidesRevertedMessagesByLiveOrderNotLexicalIdOrder|FullyQualifiedName~RuntimeSelectedSourceUndoAndRedoRefreshVisibleProjection|FullyQualifiedName~RuntimeNewPromptAfterRevertClearsLocalProjectionCursor|FullyQualifiedName~SnapshotImportRejectsUnsafeSerializedOwnedMetadataFields"` passed: 17 passed, 0 failed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptMessageContextMenuCopiesAndInvokesSourceAwareActionsOnlyWhenAdvertised|FullyQualifiedName~TranscriptMessageContextMenuHidesRuntimeActionsWithoutSourceSupportAndPreservesLinkMenu"` passed: 2 passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: all listed test projects passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed: Controls tests matched with 13 passed, 0 failed; other projects had no matching tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptSelectableTextRightClickOpensMessageContextActions|FullyQualifiedName~TranscriptMessageContextMenuHidesRuntimeActionsWithoutSourceSupportAndPreservesLinkMenu"` passed: 2 passed, 0 failed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface|FullyQualifiedName~TranscriptSelectableTextRightClickOpensMessageContextActions|FullyQualifiedName~TranscriptMessageContextMenuCopiesAndInvokesSourceAwareActionsOnlyWhenAdvertised|FullyQualifiedName~TranscriptMessageContextMenuHidesRuntimeActionsWithoutSourceSupportAndPreservesLinkMenu"` passed: 16 passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 16, LspBroker 13, Runtime 514, DebugHost 72, ZellijSampleHost 197, Controls 325; 0 failed.
- `git diff --check` passed.
- Conflict-marker scan over `src`, `tests`, `docs`, and `plans` found only the known CommonMark Setext heading fixture in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeMarkdownRendererTests.cs`; no unresolved conflict files were found.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` blocked/not run: no `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, no app-local `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/*/native/opencode*`, and no `artifacts/opencode-sidecars/**/opencode*` artifact were present.
- `git diff --check` passed.
- Conflict-marker scan passed after classifying a CommonMark Setext heading fixture as a false positive.
- `git diff --name-only --diff-filter=U` passed with no unresolved conflict files.
- `git status --short` passed for scope review: tracked modifications only in expected files; no non-ignored untracked files.
- Manual UI/Windows smoke: not run by policy.

Context-menu lifecycle follow-up validation in this implementation lane:

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptSelectableTextRightClickOpensMessageContextActions|FullyQualifiedName~TranscriptSelectableTextRightClickClosesPreviousMessageContextMenu|FullyQualifiedName~TranscriptMessageContextMenuHidesRuntimeActionsWithoutSourceSupportAndPreservesLinkMenu"` passed: 3 passed, 0 failed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface"` passed: 15 passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 16, LspBroker 13, Controls 326, Runtime 514, DebugHost 72, ZellijSampleHost 197; 0 failed.
- GUI/Windows smoke: not run by policy.

Runnable non-GUI validation passed. Product implementation remains source-tested/fake-server-tested and capability-gated, but final completion is blocked on live current-RID sidecar proof if supported `/revert` and `/unrevert` route parity is required.
