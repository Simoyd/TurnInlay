# Zellij Header And Workspace Switch Plan

Date: 2026-05-17

## Scope

Plan the requested Zellij SampleHost chrome change without implementing product/sample code in this turn.

User request summary:

- Remove the outer circled header from the Zellij sample UI.
- Use the configured Zellij role/name, for example `Lead - Operator`, as the visible session title instead of `Workspace A / Operator`.
- Move the close `X` into the inner session title/action row after `Commands`.
- Remove redundant header `Start`; after follow-up review, the implementation should make the existing centered off/new-session affordance actually clickable if it is not clickable today.
- Remove redundant `Reset`; after follow-up review, pivot away from a distinct reset state and prefer automatically started panes with workspace changes allowed only in a new/empty transcript state.
- Keep the workspace path under the title for now.
- Add workspace switching only for the pane's new/empty transcript state: place a workspace button beside the path on the left side, hide it after the first user message is sent, and show it again after `/new` returns the pane to an empty transcript state.
- Later, if other tools occupy the path line, collapse the path to a `workspace` bubble with a hover tooltip containing the full path.

## Product Boundary

- Treat this as `samples/OpenCodeAvalonia.ZellijSampleHost` shell/chrome work unless inspection finds a genuine reusable control/runtime gap.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or a shared sample orchestration layer.
- Do not change runtime sidecar policy, provider/account behavior, archive/reopen, retention, recovery, or final Zellij parity claims.
- Preserve the reusable `OpenCodeControl` public contract unless implementation inspection proves a narrow contract gap that must be separately planned.
- The toolbar extensibility cleanup may require `src/OpenCodeAvalonia.Controls` changes because the built-in `Commands` button lives in the control toolbar. Keep any control changes narrow: expose/position host chrome in the existing toolbar rather than adding a second header or broad new shell contract.

## Review Lanes And User Decisions

Read-only xhigh review lanes were run before this update:

- UX/product lane: `session-id-1077`
- Technical implementation lane: `session-id-1076`
- Boundary/testability lane: `session-id-1075`

User decisions captured after those reviews:

- Make the middle/off-state start affordance clickable if implementation finds it is currently only informational.
- Pivot away from a separate `Reset` state; prefer panes that auto-start, with workspace changes only when the pane/session is in a `/new`-style empty transcript state.
- Put the `X`/host toolbar affordance into the actual extensible control toolbar after `Commands`; clean up the earlier duplicate header path.
- The pane `WS` button changes that pane's workspace, not the whole tab or other panes.
- The workspace dialog should support typing a path and include a browse button.
- After `/new`, show the `WS` button again; after the first user message is sent, hide the `WS` button.
- Treat startup failure/error as eligible for workspace changes unless code inspection proves doing so would corrupt active runtime/session state.
- Changing workspace in the pane's new/empty transcript state should issue an internal restart/recreate under the selected workspace. The empty-state restriction exists to avoid user transcript loss and confirmation workflow, not because workspace changes must wait for a fully stopped process/control.
- Do not invent a new title format. Follow the existing title contract and sample title/config rules; the control contract already defines `HeaderTitle` as the fixed toolbar title override.
- Automated validation is required; final visual acceptance is expected to include user/operator review when available.

## Proposed Implementation Shape

1. Inspect the Zellij SampleHost view/view-model paths that render the outer header, inner title row, command action, close action, workspace path, off/new-state start affordance, `/new` behavior, and first-message send state.
2. Remove or hide the outer header row from the sample shell, keeping any necessary state/bindings that are still used by the inner row.
3. Bind the inner title through the existing title authority. Current evidence: `docs/reference/control-contract.md` defines `HeaderTitle` as the fixed toolbar title override; current sample code sets `pane.Control.HeaderTitle = $"{ActiveTab.Title} / {pane.Title}"` and also renders sample chrome text from `$"{assignment.DisplayTitle} - {pane.Title}"`. Implementation should remove the duplicate/contradictory title source and use the documented title path rather than introducing a second title field.
4. Keep the workspace path visually under the title.
5. Add a pane-scoped workspace-change affordance beside the path, visible only in the pane's new/empty transcript state and hidden after first user send.
6. Implement the workspace-change dialog as sample-host UI with typed path entry plus a browse button. The dialog changes only the current pane workspace and should trigger an internal restart/recreate of that empty pane/session under the selected workspace.
7. Move the close/host action into the actual control toolbar after `Commands`, using the toolbar extensibility path rather than visually duplicating a host header. If the current `HeaderContent` location cannot support this, plan a narrow control toolbar slot change under `src/OpenCodeAvalonia.Controls` and matching contract docs/tests.
8. Remove the header `Start` and `Reset` affordances from the active chrome path. If panes auto-start, ensure newly created panes start without requiring the removed header button. If the center off/new affordance remains visible, make it clickable as a fallback/start path.
9. Reconcile `X` semantics with the new no-reset pivot: default implementation should avoid destructive retention/delete semantics and should not become archive/reopen work. If `X` remains pane close/remove, that must be visually clear and tests should preserve existing hold-to-close safety. If it becomes session stop/new-state, that needs explicit state tests.
10. Add or update focused Zellij SampleHost/control tests for title text, absence of the outer header controls, workspace button new/empty-vs-after-first-send visibility, `/new` restoring workspace edit availability, typed/browse workspace path handling where testable, and toolbar action placement/availability.

## Open Questions For Implementation Pass

- Confirm from code/docs the current Zellij title authority and fallback behavior. Do not ask the user to invent a new title format unless no current authority exists.
- Confirm how `/new` is represented in control/runtime state so the `WS` button can be shown only for an empty transcript before the first user send.
- Confirm final `X` semantics during implementation after inspecting the existing hold-to-close behavior: keep pane close/remove if that is current safe behavior, or convert to session-new/off only if it is clearly requested and tested.

## Validation Plan

- Focused build for affected sample/test projects after implementation.
- Focused Zellij SampleHost tests covering changed chrome/state behavior.
- Focused control tests/build if the implementation changes `src/OpenCodeAvalonia.Controls` toolbar extensibility.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` if product/shared code or test wiring changes, or if focused validation does not cover the binding/XAML risk.
- Manual screenshot/run smoke remains useful for final visual acceptance, but should be recorded as manual evidence only when the user/operator provides it.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-header-plan` on branch `ai/zellij-header-plan` was created from `origin/dev`. |
| Capture requested UI behavior | Complete | This plan records the original screenshot-driven request, the follow-up placement change, and the later pivot to `/new`/empty-transcript workspace editing. |
| Capture xhigh review synthesis | Complete | Three read-only review lanes are recorded in `Review Lanes And User Decisions`. |
| Capture user pivot decisions | Complete | This update records auto-start preference, `/new`/empty-transcript workspace editing, pane-scoped `WS`, typed+browse dialog, and real toolbar extensibility cleanup. |
| Define implementation sequence | Complete | `Proposed Implementation Shape` lists the intended code/test sequence for a later implementation pass. |
| Implement UI changes | Not started | User explicitly said not to implement in this turn. |
| Validate product/sample changes | Not applicable | No product/sample code was changed in this planning-only turn. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Empty auto-started workspace retargeting | Avoid corrupting runtime/session state when changing workspace after auto-start but before first send | User decision on whether restart/recreate is acceptable | The user clarified the intent after review | Issue an internal restart/recreate under the selected workspace while the transcript is empty | Confirmed by user | Closed for planning | Implement restart/recreate with tests that no non-empty transcript is discarded. |
| Final `X` behavior | Avoid accidental destructive close/delete/retention semantics | Confirm whether current hold-to-close pane removal remains the intended `X` meaning after the reset pivot | The user pivot deprioritizes reset but does not fully redefine close/remove behavior | Preserve existing hold-to-close safety unless implementation confirms a better non-destructive session-new path | Partially confirmed | Open | Inspect current close tests/behavior and keep semantics explicit in implementation notes. |
| Visual acceptance | Ensure the final chrome matches the intended screenshot correction | User/operator screenshot or manual smoke after implementation | Agent can run tests/builds but cannot guarantee subjective visual acceptance without rendered inspection/user review | Use focused UI tests plus request/record screenshot acceptance if needed | Not requested for planning-only turn | Deferred | Perform after implementation, not during this plan-only task. |

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors for tracked docs changes.
- Passed: anchored conflict-marker scan over Markdown returned no files.
- Reviewed: new plan content was read back after creation.
- Reviewed: title/toolbar references show documented `HeaderTitle` behavior in `docs/reference/control-contract.md`, built-in `Commands` placement in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, and current duplicate sample title/header paths in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- Product/sample build and tests: not applicable because the user requested only worktree and plan creation, with no product/sample implementation changes.
