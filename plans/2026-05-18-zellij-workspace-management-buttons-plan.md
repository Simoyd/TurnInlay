# Zellij Workspace Management Buttons Plan

Date: 2026-05-18

## Scope

Plan only; do not implement in this pass.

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

## Proposed Implementation Shape

1. **Header item composition**
   - Extract a small sample-local helper that builds one workspace header item from a tab index.
   - Keep the item order as: select workspace button, vertical three-dots menu button, hold-`X` remove button.
   - Append a `+ Workspace` button after all rendered workspace items in `_tabButtons` so it appears after the listed workspaces in both horizontal top headers and vertical left-rail headers.
   - Preserve the existing top/left placement toggle by continuing to drive only `_tabButtons.Orientation` and host visibility from `ApplyWorkspaceHeaderPlacement()`.

2. **Vertical three-dots context menu**
   - Replace each tab-level `WS` button with a compact `⋮` button.
   - Opening the button should show a `ContextMenu` with exactly these first actions: `Rename workspace` and `Change workspace path`.
   - Route `Change workspace path` to the existing workspace path dialog behavior for that tab, including typed path, browse, validation/status, and the current rule that already-started panes keep their applied workspace until empty-pane switching or restart.
   - Add a rename dialog or small inline modal using the same sample-local style as the path editor; validate non-empty names and avoid duplicate visible titles.
   - Convert the fixed-bar active-workspace `WS` affordance to the same active-tab vertical-ellipsis menu or remove it if it becomes redundant; do not leave a stale `WS` button that conflicts with the new header menu language.

3. **Add workspace**
   - `+ Workspace` should create a new `ZellijSampleTab` with a stable generated id and unique default title, select it, and render it immediately.
   - Prefer an add-workspace dialog that captures both title and path before creation, reusing the path browse/validation pieces from `CreateWorkspaceEditorDialog()` so the new workspace is usable immediately.
   - Seed the new workspace with the same minimal sample pane pattern used for dynamic testing, not a new reusable orchestration layer. A safe default is one initial pane plus support for `+ Pane`; if implementation chooses to clone the active workspace pane template instead, tests must lock that behavior.
   - New panes created for the added workspace should follow the existing startup behavior for constructor-seeded/added panes without introducing background runtime semantics beyond the current sample host rules.

4. **Remove workspace**
   - Add a hold-`X` button after every listed workspace using `HoldToCloseButton` or a narrow sample-local derivative with workspace-specific automation and status text.
   - On completed hold, remove the workspace only after shutting down started or pending panes in that workspace through the existing sample shutdown delegate path.
   - Do not remove the final remaining workspace. Disable or hide the final workspace's hold-`X`, and report status explaining that at least one workspace is required.
   - If the active workspace is removed, select a deterministic neighbor: next workspace at the same index when available, otherwise the previous workspace.
   - Avoid destructive retention/archive claims; this is sample-shell removal from the live UI, not persisted deletion of repositories, files, or OpenCode history.

5. **State and model cleanup**
   - Make `ZellijSampleTab.Title` mutable only as much as rename requires.
   - Add sample-local id/title generation helpers near the existing tab creation code; avoid global utilities.
   - Update any status text that assumes only `Workspace A`/`Workspace B` or fixed tab counts.
   - Ensure pane ownership lookup and active index handling remain valid after tab insertion/removal.

6. **Docs**
   - Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` after implementation to describe dynamic workspace add/remove, context-menu rename/path actions, and the non-persistent sample-shell boundary.
   - Update `docs/architecture/current-state.md` only if the sample-host current truth summary mentions fixed workspace tabs or otherwise becomes stale.

## Test And Validation Plan

- Add/update focused `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` coverage for:
  - top header shows workspace item controls in order and appends `+ Workspace` after existing workspaces;
  - toggling to the left rail preserves the same controls with vertical orientation;
  - vertical three-dots menu exposes `Rename workspace` and `Change workspace path`;
  - `Change workspace path` still routes through the existing path editor behavior;
  - rename updates the header title, active tab title, pane header title source on render, and rejects blank/duplicate names;
  - `+ Workspace` creates/selects a workspace with expected title/path/pane defaults;
  - hold-`X` removes a non-final workspace, selects the deterministic neighbor, and invokes pane shutdown for started/pending panes;
  - final workspace removal is blocked or disabled without crashing.
- Run focused sample-host tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` if implementation touches shared wiring, model assumptions used outside the sample tests, or if focused tests do not cover binding/control state risk.
- Run docs-only checks when docs are changed: `git diff --check` and an anchored conflict-marker scan over edited Markdown/code files.
- Manual visual/operator acceptance is recommended for final spacing and menu placement in both top and left views; if unavailable during implementation, report it as blocked/not run rather than accepted.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-workspace-management-plan` on branch `ai/workspace-management-plan` was created from `origin/dev`. |
| Inspect current workspace header/path code | Complete | Reviewed `MainWindow.cs`, `ZellijSampleTab.cs`, `HoldToCloseButton.cs`, current Zellij README, and prior header/workspace plan evidence. |
| Capture user-requested plan without implementation | Complete | This plan records the requested `+ Workspace`, hold-`X`, and vertical-ellipsis context-menu behavior while explicitly leaving implementation for a later pass. |
| Implement workspace add/remove/context-menu behavior | Not started | Out of scope for this planning-only request. |
| Validate implemented UI behavior | Not started | Out of scope until a later implementation pass. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation | Requested UI behavior exists in the app | A later implementation request | User explicitly said `do not implement` | Plan only | Confirmed by user request | Blocked by scope | Implement only after a follow-up implementation request. |
| Visual/operator acceptance | Final spacing, menu placement, and hold affordance feel correct in both views | User/operator visual smoke or screenshot review after implementation | Automated tests cannot prove subjective visual acceptance | Record as blocked/not run if unavailable | Not requested for this plan-only pass | Not run | Run/sample visually in the implementation pass if the user wants acceptance evidence. |
