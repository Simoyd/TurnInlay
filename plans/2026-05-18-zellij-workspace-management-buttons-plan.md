# Zellij Workspace Management Buttons Plan

Date: 2026-05-18

## Scope

Implementation pass for the existing plan handoff. The original plan-only pass is preserved in this file's evidence and ledger history.

User request summary:

- Add a `+ Workspace` button after the listed workspaces in both workspace-header placements.
- Add a hold-`X` button after every workspace so workspaces can be removed deliberately.
- Replace the tab-level `WS` workspace button with a vertical three-dots button that opens a context menu.
- The context menu must include `Rename workspace` and `Change workspace path`.

## Product Boundary

- Treat this as `samples/OpenCodeAvalonia.ZellijSampleHost` shell behavior unless implementation inspection proves a narrow reusable control/runtime gap.
- Do not change `OpenCodeControl` contracts, runtime sidecar policy, provider/account behavior, pane archive/reopen, destructive runtime kill/retention, recovery, or final Zellij parity claims.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, a matching test project, or an equivalent shared sample orchestration layer.
- Keep add/remove/rename/path edits sample-local and host-owned; reusable product code should remain focused on one active session control/runtime contracts.

## Current Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` builds the fixed workspace bar in `BuildWorkspaceControls()` with `⇄`, `+ Pane`, layout selector, and an active-workspace `WS` button.
- `RenderActiveTab()` renders workspace headers into `_tabButtons`, switches `_tabButtons.Orientation` between horizontal and vertical for top and left placements, and currently creates one `selectButton` plus one per-workspace `WS` button for each `ZellijSampleTab`.
- The same `_tabButtons` host is displayed in either `Top workspace tabs` or `Left workspace list`, so one header-item rendering path can satisfy both views, but tests must toggle placement to prove both orientations keep the new controls.
- `HoldToCloseButton` already provides the sample-local hold-confirm `X` behavior used for pane removal and can be reused directly or narrowly generalized if implementation needs different automation names/status text.
- `ShowWorkspaceEditorAsync()` and `CreateWorkspaceEditorDialog()` already implement workspace path editing with typed path, browse button, and test seams.
- `ZellijSampleTab.Title` is currently get-only, so renaming requires a narrow sample model change.
- Initial workspaces are seeded by `CreateTabs()` as fixed `Workspace A` and `Workspace B`; adding/removing workspaces requires moving from fixed-only assumptions to a mutable `_tabs` list while preserving pane lifecycle cleanup.

## Max-Confidence Review

Four read-only `investigate` review lanes were run after the initial plan:

- Product/UX/accessibility and sample-boundary lane: `session-id-1041`.
- Implementation feasibility, state/lifecycle, and hidden coupling lane: `session-id-1040`.
- Validation strategy and headless-testability lane: `session-id-1039`.
- Destructive behavior, data-safety, and docs/handoff lane: `session-id-1038`.

Synthesized defaults and refinements:

- Keep the change sample-local; no `src/` control/runtime contract changes are indicated by current evidence.
- Replace only tab/workspace-level `WS` affordances. Preserve pane-level `WS` controls because they are separate pane workspace override UI.
- Remove the fixed-bar active-workspace `WS` button once every workspace header has the ellipsis menu; do not leave duplicate/stale `WS` language.
- Workspace menu actions target the clicked workspace without implicitly selecting it. Only the select-workspace button changes the active workspace.
- Use tab object/id resolution for menu/remove actions, not captured list indices; recompute indices at action time.
- Keep the final workspace's hold-`X` visible but disabled, with tooltip/automation text explaining that at least one workspace is required.
- Add a keyboard-accessible deliberate removal path or keyboard-compatible hold behavior; do not make workspace removal pointer-only.
- Block workspace removal while any pane in that workspace has `IsOperationInProgress` unless implementation adds a real per-workspace cancellation/awaiting model. For this slice, prefer blocking in-flight operations.
- Shut down only started idle panes during workspace removal. If any shutdown fails, keep the workspace and report failure; do not partially remove the workspace.
- Guard queued startup paths so panes from removed workspaces cannot start after removal; check current tab membership before continuing delayed or async startup work.
- Validate and normalize add/change workspace paths with `TryNormalizeExistingWorkspacePath` before mutating tab state. Do not create directories.
- Allow duplicate workspace paths because the current seeded workspaces can share the same path; reject blank or duplicate visible workspace titles after trimming, preferably case-insensitively.
- Generate workspace ids/titles from a monotonic sample-local counter, not from mutable titles or current list count after removals.
- Rename updates only sample-shell workspace chrome/status. Do not change pane titles, pane `HeaderTitle`, runtime session identity, or persisted state.
- Add a lightweight overflow/long-title strategy for dynamic workspace counts and renamed titles, such as trimming with tooltip/full automation name, because current header hosts clip.
- Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` and `docs/architecture/current-state.md` after implementation if their current `WS`/fixed-workspace wording becomes stale. `docs/architecture/repo-map.md` is not expected to change unless paths/projects change.

Human-needed decisions after review: none.

True blockers after review: none for a later implementation pass. Manual visual/operator acceptance remains a post-implementation evidence item, not a planning blocker.

## Proposed Implementation Shape

1. **Header item composition**
   - Extract a small sample-local helper that builds one workspace header item from a tab index.
   - Keep the item order as: select workspace button, vertical three-dots menu button, hold-`X` remove button.
   - Append a `+ Workspace` button after all rendered workspace items in `_tabButtons` so it appears after the listed workspaces in both horizontal top headers and vertical left-rail headers.
   - Preserve the existing top/left placement toggle by continuing to drive only `_tabButtons.Orientation` and host visibility from `ApplyWorkspaceHeaderPlacement()`.
   - Add stable automation names and tooltips for the select, ellipsis menu, hold-`X`, and `+ Workspace` controls.
   - Add a simple long-title/overflow treatment, for example constrained width plus tooltip/full automation name, so dynamic names do not break top or left header placement.

2. **Vertical three-dots context menu**
   - Replace each tab-level `WS` button with a compact `⋮` button.
   - Opening the button should show a `ContextMenu` with exactly these first actions: `Rename workspace` and `Change workspace path`.
   - Menu actions should target the clicked workspace without selecting it. Select only when the workspace select button is invoked.
   - Route `Change workspace path` to the existing workspace path dialog shape for that tab, but add tab-level typed-path validation before applying. Use the existing browse/status pattern and the current rule that already-started panes keep their applied workspace until empty-pane switching or restart.
   - Add a rename dialog or small inline modal using the same sample-local style as the path editor; trim input, validate non-empty names, and reject case-insensitive duplicate visible titles.
   - Remove the fixed-bar active-workspace `WS` affordance after header menus exist. Do not add a second active-workspace ellipsis menu in the fixed bar unless implementation finds a strong usability need and tests lock the non-duplication behavior.
   - Keep pane-level `WS` controls unchanged; they are pane workspace override UI, not tab/workspace management UI.

3. **Add workspace**
   - `+ Workspace` should create a new `ZellijSampleTab` with a stable generated id and unique default title, select it, and render it immediately.
   - Use a monotonic sample-local workspace ordinal for generated ids and default titles. Do not derive ids from mutable titles or from `_tabs.Count` after removals.
   - Prefer an add-workspace dialog that captures both title and path before creation, reusing the path browse/validation pieces from `CreateWorkspaceEditorDialog()` so the new workspace is usable immediately. Validate path existence before mutating `_tabs`; do not create directories.
   - Seed the new workspace with the same minimal sample pane pattern used for dynamic testing, not a new reusable orchestration layer. A safe default is one initial pane plus support for `+ Pane`; if implementation chooses to clone the active workspace pane template instead, tests must lock that behavior.
   - New panes created for the added workspace should follow the existing startup behavior for constructor-seeded/added panes without introducing background runtime semantics beyond the current sample host rules.

4. **Remove workspace**
   - Add a hold-`X` button after every listed workspace using `HoldToCloseButton` or a narrow sample-local derivative with workspace-specific automation and status text.
   - Make removal keyboard-accessible through keyboard-compatible hold behavior or an equivalent deliberate confirm path; do not rely on pointer-only hold.
   - On completed hold, first fail closed if any pane in the workspace has `IsOperationInProgress`. For this slice, do not attempt to remove workspaces with startup/reset/switch work in flight.
   - Shut down started idle panes in that workspace through the sample pane shutdown delegate path. If any shutdown fails, keep the workspace and report failure.
   - Do not remove the final remaining workspace. Keep the final workspace's hold-`X` visible but disabled, and report/describe that at least one workspace is required.
   - If the active workspace is removed, select a deterministic neighbor: next workspace at the same index when available, otherwise the previous workspace.
   - If a non-active workspace before the active index is removed, decrement `_activeTabIndex` so the same active workspace remains active.
   - Guard delayed or queued startup code by checking that the owning tab is still present in `_tabs` before continuing startup/status updates for that workspace.
   - Avoid destructive retention/archive claims; this is sample-shell removal from the live UI, not persisted deletion of repositories, files, or OpenCode history.

5. **State and model cleanup**
   - Make `ZellijSampleTab.Title` mutable only as much as rename requires; do not use mutable titles as ids.
   - Add sample-local id/title generation helpers near the existing tab creation code; avoid global utilities.
   - Update any status text that assumes only `Workspace A`/`Workspace B` or fixed tab counts.
   - Ensure pane ownership lookup and active index handling remain valid after tab insertion/removal.
   - Ensure rename does not update pane title text, `OpenCodeControl.HeaderTitle`, runtime session title, or persisted identity. Workspace names are sample-shell chrome only.

6. **Docs**
   - Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` after implementation to describe dynamic workspace add/remove, context-menu rename/path actions, and the non-persistent sample-shell boundary.
   - Update `docs/architecture/current-state.md` only if the sample-host current truth summary mentions fixed workspace tabs or otherwise becomes stale.

## Test And Validation Plan

- Add/update focused `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` coverage for:
  - top header shows workspace item controls in order and appends `+ Workspace` after existing workspaces;
  - toggling to the left rail preserves the same controls with vertical orientation;
  - vertical three-dots menu exposes `Rename workspace` and `Change workspace path`, using direct menu inspection/invocation if Avalonia popup descendants are not visible under the window in headless tests;
  - menu actions target the clicked workspace without selecting it;
  - `Change workspace path` still routes through the existing path editor shape and now rejects invalid typed paths before mutating tab state;
  - rename updates workspace header/active title/status text, does not alter pane `HeaderTitle`, and rejects blank/duplicate names;
  - `+ Workspace` creates/selects a workspace with expected title/path/pane defaults;
  - generated workspace ids/titles remain unique after add/remove/add cycles;
  - hold-`X` removes a non-final workspace, selects the deterministic neighbor, and invokes pane shutdown for started idle panes;
  - removing an inactive workspace before the active one preserves the same active workspace by adjusting `_activeTabIndex`;
  - removal is blocked while any target pane is in progress;
  - shutdown failure keeps the workspace and reports status;
  - final workspace removal is visibly disabled or blocked without crashing;
  - queued startup for a removed workspace is skipped rather than starting or reporting status for removed panes;
  - keyboard-accessible deliberate removal behavior exists.
- Run focused sample-host tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`.
- Run final fast-suite proof after implementation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run docs-only checks when docs are changed: `git diff --check` and an anchored conflict-marker scan over edited Markdown/code files.
- Manual visual/operator acceptance is recommended for final spacing and menu placement in both top and left views; if unavailable during implementation, report it as blocked/not run rather than accepted.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-workspace-management-plan` on branch `ai/workspace-management-plan` was created from `origin/dev`. |
| Inspect current workspace header/path code | Complete | Reviewed `MainWindow.cs`, `ZellijSampleTab.cs`, `HoldToCloseButton.cs`, current Zellij README, and prior header/workspace plan evidence. |
| Capture user-requested plan without implementation | Complete | This plan records the requested `+ Workspace`, hold-`X`, and vertical-ellipsis context-menu behavior while explicitly leaving implementation for a later pass. |
| Run max-confidence review lanes | Complete | Four read-only `investigate` lanes reviewed UX/scope, lifecycle/state, validation/testability, and destructive/data-safety concerns; lane ids are recorded in `Max-Confidence Review`. |
| Synthesize max-confidence refinements | Complete | The plan now records conservative defaults for pane-level `WS`, fixed-bar `WS`, path validation, removal fail-closed behavior, keyboard accessibility, id generation, rename scope, and final validation. |
| Implement workspace add/remove/context-menu behavior | Complete | Sample-local implementation in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, `ZellijSampleTab.cs`, and `HoldToCloseButton.cs`; no reusable `src/` contracts changed. |
| Validate implemented UI behavior | Needs follow-up | Focused SampleHost tests passed with 53 tests before review; fast suite failed twice in different Controls tests with Avalonia headless dispose `NullReferenceException`, and exact rerun of the first failed test passed. |
| Fix review findings | Complete | Removal now serializes overlapping workspace removals, marks the target workspace pending during awaited shutdown, blocks target workspace/pane mutations while pending, and rechecks the workspace snapshot before mutating `_tabs`; docs date/wording were refreshed; focused tests were added for overlap/final guard, pending-removal mutation blocking, keyboard hold removal, and add/remove/add generated id/title uniqueness. |
| Validate review-fix pass | Complete | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` passed with 57 tests after the pending-removal mutation fix; previous fix-pass evidence: focused SampleHost tests passed with 56 tests, `git diff --check` passed, and conflict-marker scan passed via built-in content search after shell `rg` was unavailable. Fast suite was not rerun in this lane because the prior failure was recorded as unrelated Controls headless disposal instability and a later validation lane must rerun after this fix. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation | Requested UI behavior exists in the app | Follow-up implementation request | User originally asked for plan-only; follow-up request said `implement` | Implemented in assigned task worktree only | Confirmed by user follow-up | Closed | Coordinator handoff lane should review, validate as needed, and commit. |
| Visual/operator acceptance | Final spacing, menu placement, and hold affordance feel correct in both views | User/operator visual smoke or screenshot review after implementation | Automated tests cannot prove subjective visual acceptance | Report as not run unless a human performs it | Not requested for this implementation lane | Not run | Run the sample visually if operator acceptance is required before merge. |
