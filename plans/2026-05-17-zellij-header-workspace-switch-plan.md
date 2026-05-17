# Zellij Header And Workspace Switch Plan

Date: 2026-05-17

## Scope

Implement the requested Zellij SampleHost chrome change in the assigned task worktree, including the narrow reusable control toolbar slot needed to place sample-owned actions inside the existing control toolbar.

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
- More precisely, show `WS` only after startup reaches a valid working empty state; also keep/show `WS` for startup failure/error with no user prompt so changing workspace can clear/retry the failed empty session.
- Changing workspace in the pane's new/empty transcript state should issue an internal restart/recreate under the selected workspace. The empty-state restriction exists to avoid user transcript loss and confirmation workflow, not because workspace changes must wait for a fully stopped process/control.
- If the composer has unsent draft text while the transcript is still empty, preserve the draft across workspace restart when feasible.
- Hide `WS` only after the first user message is actually recorded, not merely when Send is clicked.
- Validate typed workspace paths before applying them; prefer existing local directories rather than accepting paths that will predictably fail startup.
- If a narrow public `OpenCodeControl` toolbar slot/API is needed to place host actions immediately after `Commands`, implementation may proceed with matching docs/tests instead of stopping for separate approval.
- `X` should close the pane. Users can use `/new` for a new empty session; do not turn `X` into reset/new-session behavior.
- Do not invent a new title format. Follow the existing title contract and sample title/config rules; the control contract already defines `HeaderTitle` as the fixed toolbar title override.
- Automated validation is required; explicit manual visual/operator review is expected before calling the visual layout accepted.

## Proposed Implementation Shape

1. Inspect the Zellij SampleHost view/view-model paths that render the outer header, inner title row, command action, close action, workspace path, off/new-state start affordance, `/new` behavior, and first-message send state.
2. Remove or hide the outer header row from the sample shell, keeping any necessary state/bindings that are still used by the inner row.
3. Bind the inner title through the existing title authority. Current evidence: `docs/reference/control-contract.md` defines `HeaderTitle` as the fixed toolbar title override; current sample code sets `pane.Control.HeaderTitle = $"{ActiveTab.Title} / {pane.Title}"` and also renders sample chrome text from `$"{assignment.DisplayTitle} - {pane.Title}"`. Implementation should remove the duplicate/contradictory title source and use the documented title path rather than introducing a second title field.
4. Keep the workspace path visually under the title.
5. Add a pane-scoped workspace-change affordance beside the path, visible only after the pane has reached a valid working empty state, and hidden only after the first user message is recorded. Also allow the affordance in startup failure/error state when no user prompt has been sent so the user can select a corrected workspace and retry.
6. Implement the workspace-change dialog as sample-host UI with typed path entry plus a browse button. The dialog changes only the current pane workspace, validates the path before applying, preserves any unsent draft when feasible, and triggers an internal restart/recreate of that empty pane/session under the selected workspace.
7. Move the close/host action into the actual control toolbar after `Commands`, using the toolbar extensibility path rather than visually duplicating a host header. If the current `HeaderContent` location cannot support this, a narrow control toolbar slot/API change under `src/OpenCodeAvalonia.Controls` is approved when paired with matching contract docs/tests.
8. Remove the header `Start` and `Reset` affordances from the active chrome path. Do not introduce broad new background-pane lifecycle semantics under the word auto-start; inspect the existing pane runner/start behavior and make only the smallest change needed so panes are ready without the removed header `Start`. If the center off/new affordance remains visible, make it clickable as a fallback/start path.
9. Keep `X` as pane close/remove behavior, with existing safety such as hold-to-close if present. Users should use `/new` for a new empty session; `X` is not reset/new-session behavior.
10. Add or update focused Zellij SampleHost/control tests for title text, absence of the outer header controls, workspace button new/empty-vs-after-first-send visibility, `/new` restoring workspace edit availability, typed/browse workspace path handling where testable, and toolbar action placement/availability.

## Open Questions For Implementation Pass

- Confirm from code/docs the current Zellij title authority and fallback behavior. Do not ask the user to invent a new title format unless no current authority exists.
- Confirm how `/new` is represented in control/runtime state so the `WS` button can be shown only for an empty transcript before the first user send.
- Confirm from code how first user-message recording is observable so `WS` hides after the message is recorded, not merely after Send is clicked.

## Validation Plan

- Focused build for affected sample/test projects after implementation.
- Focused Zellij SampleHost tests covering changed chrome/state behavior.
- Focused control tests/build if the implementation changes `src/OpenCodeAvalonia.Controls` toolbar extensibility.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` if product/shared code or test wiring changes, or if focused validation does not cover the binding/XAML risk.
- Manual screenshot/run smoke remains useful for final visual acceptance, but should be recorded as manual evidence only when the user/operator provides it.
- Explicit manual visual/operator acceptance is required before marking the visual layout accepted; if unavailable at handoff, report visual acceptance as blocked/not run rather than complete.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-header-plan` on branch `ai/zellij-header-plan` was created from `origin/dev`. |
| Capture requested UI behavior | Complete | This plan records the original screenshot-driven request, the follow-up placement change, and the later pivot to `/new`/empty-transcript workspace editing. |
| Capture xhigh review synthesis | Complete | Three read-only review lanes are recorded in `Review Lanes And User Decisions`. |
| Capture user pivot decisions | Complete | This update records auto-start preference, `/new`/empty-transcript workspace editing, pane-scoped `WS`, typed+browse dialog, and real toolbar extensibility cleanup. |
| Capture final confidence questions | Complete | Final user answers record `X` as pane close, valid-working-empty `WS` eligibility, draft preservation preference, hide-after-recording timing, path validation, startup-error retry, approved toolbar API if needed, and manual visual acceptance requirement. |
| Define implementation sequence | Complete | `Proposed Implementation Shape` lists the intended code/test sequence for a later implementation pass. |
| Implement control toolbar slot | Complete | `OpenCodeControl` now exposes `ToolbarContent` immediately after `Commands`, `ToolbarDetailContent` under the title/status row, `StartupRequested` from the center startup affordance, and `GetDraftText()` for draft-preserving host workflows. |
| Implement Zellij header removal and title authority | Complete | The sample no longer renders the duplicate outer pane header; pane titles are set through `HeaderTitle` from the configured Zellij role/name such as `Lead - Operator`. |
| Implement pane toolbar close | Complete | The existing hold-to-close `X` is assigned to `OpenCodeControl.ToolbarContent`, preserving close/remove semantics and hold safety. |
| Implement pane-scoped workspace switch | Complete | The sample toolbar detail row shows the workspace path and a `WS` button only for started empty panes or startup failures before any recorded user prompt; typed/browse path validation and empty-session restart/recreate preserve draft text via `GetDraftText()`/`SetDraftText()`. |
| Fix recorded-message gating | Complete | Follow-up review found `WS` visibility was tied to `ActiveSessionId`; `OpenCodeControl` now exposes transcript-derived `HasRecordedUserMessage`/`RecordedUserMessageStateChanged`, and the sample hides `WS` only after a synchronized user-role message is recorded. |
| Fix workspace retarget rollback | Complete | Follow-up review found reset failures could mark a still-running pane not started; retargeting now preserves the original override/config/lifecycle state when reset fails before applying the new workspace. |
| Remove header Start/Reset path | Complete | The outer header `Start` and `Reset` buttons were removed; the control startup overlay now raises `StartupRequested` so the sample can route the center affordance through its existing pane startup bookkeeping. |
| Update docs | Complete | Updated `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` for the new toolbar slots and sample chrome behavior. |
| Validate product/sample changes | Complete | Focused Zellij tests, focused control tests, and the fast solution suite passed after implementation; details are recorded in `Validation Evidence`. |
| Fix final review lifecycle/input/retarget issues | Complete | `ResetAsync()`/`ShutdownAsync()` now clear `HasRecordedUserMessage`; startup overlay keyboard activation is bound to the focused overlay with a loaded-priority focus retry; pane workspace retargeting snapshots the owning tab workspace across awaited reset/start work. |
| Resolve post-implementation merge conflicts | Complete | Merge closeout commits `66355cf`, `bb121e7`, and `2e40c31` reconciled the origin/dev compact workspace bar, composer/API cleanup, test-stability infrastructure, and task-branch Zellij header/workspace behavior; post-merge validation evidence is recorded below. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Empty auto-started workspace retargeting | Avoid corrupting runtime/session state when changing workspace after auto-start but before first send | User decision on whether restart/recreate is acceptable | The user clarified the intent after review | Issue an internal restart/recreate under the selected workspace while the transcript is empty | Confirmed by user | Closed for planning | Implement restart/recreate with tests that no non-empty transcript is discarded. |
| Final `X` behavior | Avoid accidental reset/session-new semantics | User decision on whether `X` closes pane or resets session | The follow-up review identified ambiguity | Keep `X` as pane close/remove; user can use `/new` for empty session | Confirmed by user | Closed for planning | Preserve/verify pane-close semantics during implementation. |
| Visual acceptance | Ensure the final chrome matches the intended screenshot correction | User/operator screenshot or manual smoke after implementation | Agent can run tests/builds but cannot guarantee subjective visual acceptance without rendered inspection/user review | Require manual visual/operator acceptance for visual layout completion | Confirmed by user | Blocked/not run | Manual visual/operator acceptance was not provided in this implementation turn; report it as blocked/not run. |

## Validation Evidence

- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` after fixing the removed-header reparenting regression.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj` after adding the missing `ContentPresenter` test import; an earlier run failed once with a headless-dispose `NullReferenceException`, and the exact failed test plus the full control suite passed on rerun.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` on rerun; an earlier fast-suite run failed once with the same transient headless-dispose pattern in a control test, and the exact failed test passed before the full rerun passed.
- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan `^(<<<<<<< |=======$|>>>>>>> )` over edited code/docs file types returned no files.
- Passed: follow-up `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` after fixing recorded-message gating and workspace retarget rollback.
- Passed: follow-up `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj` after adding `HasRecordedUserMessage`/`RecordedUserMessageStateChanged`.
- Failed: follow-up `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed in unrelated runtime tests on separate runs: first `MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments` timed out, then exact rerun passed; second full rerun failed `RuntimeMergesSecondLiveCompactionWithPriorBoundaryWhenTurnsAreFirstOnly`, then exact rerun passed.
- Passed: follow-up `git diff --check` returned no whitespace errors.
- Passed: follow-up anchored conflict-marker scan `^(<<<<<<< |=======$|>>>>>>> )` over edited code/docs file types returned no files.
- Failed then passed: first final-review `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj` run failed because `StartupOverlayPowerAffordanceRaisesStartupRequested` proved the overlay was not actually focused; after queuing the loaded-priority focus retry, the same focused control suite passed with 190 tests.
- Failed: first parallel final-review `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` run hit an MSBuild PDB file lock while the control tests were building concurrently; rerun sequentially instead.
- Passed: final-review `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed with 31 tests.
- Failed then passed: final-review `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` first failed in `RawExternalOpenClassificationOnlyTreatsHttpAndHttpsAsUrls` with the known Avalonia headless-dispose `NullReferenceException`; exact rerun of that test passed, then the fast solution suite rerun passed.
- Passed: final-review `git diff --check` returned no whitespace errors.
- Passed: final-review anchored conflict-marker scan `^(<<<<<<< |=======$|>>>>>>> )` over edited code/docs file types returned no files.
- Passed: post-merge conflict closeout after `66355cf` ran `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` with 38 tests passing after reconciling the origin/dev compact workspace bar/header-toggle work with the task branch pane toolbar/workspace implementation.
- Passed: post-merge conflict closeout after `66355cf` ran `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj -m:1` with 190 tests passing, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with the fast suite passing.
- Failed then passed: the first post-merge Zellij test attempt after `66355cf` failed during MSBuild output copying because generated files were held by another build process; rerunning with `-m:1` avoided the file-lock race and passed.
- Passed: post-merge conflict closeout after `66355cf` ran `git diff --check` and the anchored conflict-marker scan `^(<<<<<<< |=======$|>>>>>>> )` with no issues.
- Passed: final pane-browse follow-up `bb121e7` ran `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` with 39 tests passing after adding graceful pane-level `WS` browse failure handling.
- Passed: final pane-browse follow-up `bb121e7` ran `git diff --check` and the anchored conflict-marker scan `^(<<<<<<< |=======$|>>>>>>> )` with no issues.
- Passed: control API merge closeout after `2e40c31` ran `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj -m:1` with 192 tests passing after preserving toolbar/startup/recorded-message APIs while removing public `FooterContent`.
- Passed: control API merge closeout after `2e40c31` ran `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` with 39 tests passing.
- Passed: control API merge closeout after `2e40c31` ran `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with the fast suite passing.
- Passed: control API merge closeout after `2e40c31` ran `git diff --check` and the anchored conflict-marker scan `^(<<<<<<< |=======$|>>>>>>> )` with no issues.
- Blocked/not run: manual visual/operator acceptance for the new Zellij header/workspace layout; no user/operator screenshot or manual smoke acceptance was supplied in this implementation turn.
