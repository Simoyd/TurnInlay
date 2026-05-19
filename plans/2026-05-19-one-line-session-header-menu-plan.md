# One-Line Session Header Menu Plan

Date: 2026-05-19

## Status

- Phase: plan-only handoff; no product, sample, or test implementation changes in this task.
- User request: reduce the visible session header to one line: status dot, session name, vertical three-dot menu immediately after the name, and the close `X` at the top right. Move the current extra header content into the vertical three-dot menu in some form.
- Requested review lane: one read-only investigate/xhigh lane reviewed the current implementation and menu approach. Agent session: `session-id-1023`.

## Target Visual Contract

For the normal Zellij SampleHost pane state, the visible built-in `OpenCodeControl` header should be exactly one compact row:

1. Left-aligned status dot.
2. Session title/name, trimmed when space is tight.
3. Vertical ellipsis button (`⋮`) immediately after the title, still part of the left identity cluster rather than pushed to the right.
4. Existing top-right host action slot, which the Zellij SampleHost fills with the hold-to-close `X` button.

Everything currently adding extra inline/header rows should move into the ellipsis menu/flyout. The normal row should no longer show the runtime status chip, `Commands` button, workspace path/`WS` row, active tool chips, child-session buttons, or task-progress card inline.

## Current Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` currently renders the header in `ToolbarPanel` with:
  - `HeaderStatusDot` and `HeaderTitleTextBlock` in `HeaderIdentityCluster`.
  - `StatusChip` / `StatusTextBlock` inline after the title.
  - `CommandPaletteButton` inline in the title row.
  - `ToolbarPresenter` as the host action slot; Zellij fills it with the close button.
  - `ToolbarDetailPresenter` as a second row; Zellij fills it with workspace path plus `WS` button.
  - `ToolActivityItems`, `ChildSessionItems`, and `TaskProgressPanel` as optional rows below the title/detail rows.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` sets:
  - `pane.Control.ToolbarContent = closeButton` in `BuildPaneControl(...)`.
  - `pane.Control.ToolbarDetailContent = toolbarDetail` in `UpdatePaneToolbarDetail(...)`, containing workspace path text and the sample-owned `WS` workspace switch action.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` already has a small vertical-ellipsis plus `ContextMenu` pattern for workspace header items in `BuildWorkspaceHeaderItem(...)` and `CreateWorkspaceContextMenu(...)`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.CommandPalette.cs` already owns command palette item construction and execution for focus composer, stop, retry, and runtime actions. The menu should reuse this behavior rather than duplicate action logic.
- `docs/reference/control-contract.md` currently describes `ToolbarContent` as rendered immediately after `Commands` and `ToolbarDetailContent` as rendered under the title/status row. Any implementation that moves those visible placements into a menu must update this contract doc in the same implementation task.

## Product Boundary

In scope for the future implementation:

- Reusable `OpenCodeControl` header layout and overflow/menu behavior under `src/OpenCodeAvalonia.Controls`.
- Zellij SampleHost wiring only where it supplies content to the reusable control slots, such as workspace detail and close action.
- Focused control and sample tests for the new header/menu shape.
- Contract docs describing the changed placement of header actions/details.

Out of scope:

- Runtime, sidecar, provider/account, archive/reopen, recovery, retention, destructive close/delete, final Zellij parity, or sidecar validation changes.
- Creating `samples/OpenCodeAvalonia.SampleOrchestration` or any shared sample orchestration layer.
- Replacing the command palette feature. The ellipsis menu may open or project the command palette actions, but `Ctrl+P` and command-palette behavior should remain intact.
- Changing the public meaning of `HeaderContent` in the first slice. `HeaderContent` is a host-owned optional top content slot; the normal built-in header should be one line when no host explicitly supplies extra top content.

## Recommended Menu Shape

Use a vertical-ellipsis button in the title identity cluster and attach a menu/flyout that can host both simple actions and rich existing content. Prefer an Avalonia `Flyout` or menu-flyout-style surface over a plain `ContextMenu` if rich controls need to be preserved, because the moved content includes existing `ContentPresenter` output, chip lists, and task-progress UI rather than only flat `MenuItem`s.

Recommended visible row structure:

- `ToolbarTitleRow`: two columns, left identity/menu cluster and right host action slot.
- `HeaderIdentityCluster`: status dot, title text, and ellipsis button in that order.
- `ToolbarPresenter`: remains right-aligned for the host primary action; in Zellij this is the hold-to-close `X`.
- Title text should trim before it pushes the ellipsis away from the name or overlaps the close action.

Recommended flyout groups:

1. **Session**
   - Status text currently shown by `StatusChip`.
   - Optional title/session metadata if useful.
   - Status should also remain available via status-dot tooltip/automation text so state is not color-only.
2. **Actions**
   - `Command palette...` as the smallest safe first step, opening the existing command palette.
   - Optionally include direct rows for the same currently available command palette actions: `Focus composer`, `Stop current run`, `Retry last turn`, and capability-backed runtime actions. If direct rows are added, refactor command-palette item building/execution so menu and palette share one source of truth.
3. **Workspace**
   - Move Zellij `ToolbarDetailContent` into this area: effective workspace path plus a clearer `Change workspace...` action instead of relying only on the `WS` abbreviation.
   - Keep this host/sample-owned content as content, not reusable runtime policy.
4. **Active tools**
   - Move `ToolActivityItems` chips here when active.
5. **Child sessions**
   - Move current child-session navigation buttons here. Clicking them should still raise `SessionNavigationRequested` through the existing handler path.
6. **Task progress**
   - Move `TaskProgressPanel` / todo chips here when the session exposes read-only task progress.

Empty groups should not render. The menu should remain compact enough for narrow panes but can scroll if all optional groups are visible.

## Proposed Implementation Sequence

1. Inspect current `OpenCodeControl.axaml`, `OpenCodeControl.axaml.cs`, command palette code, control tests, and Zellij tests immediately before editing to account for any newer header changes.
2. Add a header ellipsis button beside `HeaderTitleTextBlock` with automation name `Open session menu` and tooltip `Session details and actions`.
3. Restructure only the header rows needed for the one-line normal state:
   - Remove `StatusChip`, `CommandPaletteButton`, `ToolbarDetailPresenter`, `ToolActivityItems`, `ChildSessionItems`, and `TaskProgressPanel` from the visible inline toolbar rows.
   - Keep status dot, title, ellipsis, and `ToolbarPresenter` visible.
   - Preserve `HeaderContent` as a separate optional host-supplied top row unless a later explicit product decision changes that contract.
4. Create a session overflow flyout/menu surface owned by `OpenCodeControl`:
   - Reuse existing controls/templates where practical, but avoid assigning the same control instance to two visual parents.
   - If `ToolbarDetailContent` moves from `ToolbarDetailPresenter` into the flyout, ensure the content has exactly one presenter/parent and update property state accordingly.
5. Preserve command palette behavior:
   - Keep `Ctrl+P` opening the palette.
   - Add a menu action that opens the palette.
   - If direct menu command rows are added, extract the command item projection/execution into one narrow shared helper in the control partial rather than duplicating enablement rules.
6. Update the Zellij SampleHost only where required:
   - Continue supplying close `X` through `ToolbarContent`.
   - Supply workspace path/change action through the content route that now appears in the session menu.
   - Consider changing the visible workspace action label in-menu from `WS` to `Change workspace...` while preserving existing automation names expected by tests where reasonable.
7. Update `docs/reference/control-contract.md` to state the new placement:
   - `ToolbarContent` remains the visible right-edge host primary action slot.
   - `ToolbarDetailContent` is presented in the session menu/details surface instead of an inline second row.
   - Built-in status/actions/tool/child/task details are reachable from the session menu rather than always inline.
8. Update or add focused tests before broad validation.

## Acceptance Criteria

- Normal Zellij pane header is one visible row: status dot, session title, ellipsis immediately after title, and close `X` at top right.
- Runtime status chip, `Commands`, workspace path/`WS`, active tool chips, child-session buttons, and task progress are no longer visible inline in the normal header.
- Opening the ellipsis menu exposes the moved details/actions in usable form.
- `Ctrl+P` still opens the command palette.
- Zellij close `X` remains visible, top-right aligned, and hold-to-close behavior is unchanged.
- Workspace path and workspace-switch affordance remain available from the menu.
- Child-session navigation and task-progress display remain available when their capabilities/data exist.
- The one-line header trims safely in narrow panes without pushing the ellipsis away from the title or hiding the close `X`.
- Public docs match the new host-facing placement contract.

## Validation Plan For Future Implementation

- Focused control headless tests:
  - Header normal state shows status dot, title, session menu button, and host toolbar content only.
  - Header hidden/optional groups do not reserve visible rows when menu is closed.
  - Opening the menu/flyout shows status/details, command entry, toolbar detail content, tool activity, child sessions, and task progress when available.
  - `Ctrl+P` still opens the command palette and the menu command opens the same palette or equivalent shared command actions.
  - Child-session menu action still raises `SessionNavigationRequested`.
- Focused Zellij tests:
  - Pane header keeps close `X` visible and right-aligned.
  - Pane menu contains workspace path and `Change workspace...` / workspace switch affordance.
  - Narrow layout trims the title while keeping ellipsis adjacent and close visible.
- Because the implementation will touch product control XAML/resources/code-behind and public placement docs, run:
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`
- Run docs/code hygiene checks:
  - `git diff --check`
  - conflict-marker scan over edited files.
- Manual screenshot/operator acceptance remains required before claiming the screenshot-driven visual outcome is accepted.

## Read-Only Review Synthesis

The requested xhigh investigate lane agreed that this is primarily reusable `OpenCodeControl` header work with Zellij sample proof, not a sample-only workaround. It recommended:

- Keep the visible right slot for Zellij's `HoldToCloseButton`.
- Move current status, commands, toolbar detail, active tools, child sessions, and task progress into an overflow flyout/menu.
- Prefer a rich `Flyout` when preserving existing content, because a plain `ContextMenu` is better for flat `MenuItem`s than mixed content.
- Reuse command-palette behavior rather than duplicating direct action logic.
- Update docs/tests because existing tests and public docs currently assume inline header placement.

## Flat Done Ledger

- [x] Read repo workflow authority from `AGENTS.md` in the active instruction stack.
- [x] Loaded `worktree-flow` before write work.
- [x] Loaded `avalonia` guidance for UI planning.
- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-header-menu-plan` on branch `ai/header-menu-plan` from `origin/dev`.
- [x] Ran one read-only investigate lane for the header/menu approach: `session-id-1023`.
- [x] Inspected current header XAML, header content wiring, command palette code, Zellij workspace-menu pattern, and Zellij toolbar detail/close wiring.
- [x] Wrote this plan without implementing UI/code/test behavior.
- [x] Validated the docs-only plan update.
- [x] Commit the plan-only task branch.

## Planning Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over Markdown under `plans/` returned no files.
- Reviewed: `git status --short` showed only `plans/README.md` and this new plan file; `git diff --stat` and `git diff -- plans/README.md` showed only the plan index routing update before staging; this new plan file was separately read and reviewed before commit.
- Product build/tests: not applicable for this plan-only Markdown update because no product code, public contract text, build/test file, runtime behavior, sidecar expectation, or CI workflow is changed in this task.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Avoid implementing when user requested plan only | Later explicit implementation request | User explicitly said `do not implement` for this task | Plan-only artifact; no UI/code/test implementation | User requested plan only | Clear for this task | Wait for a later implementation request before editing UI/code/tests. |
| Visual screenshot acceptance | Avoid claiming the new one-line header satisfies the screenshot feel from plan text alone | User/operator screenshot or manual smoke after future implementation | This task does not implement or run the app | Future implementation must include manual screenshot/operator acceptance if visual feel is completion evidence | Not supplied | Open, non-blocking for plan-only task | Record as not run until a future implemented build is visually checked. |
| Menu richness choice | Balance plain context menu vs rich flyout content | Product decision only if future implementation cannot satisfy moved content with the recommended flyout/menu shape | Planning can recommend but not prove exact UX fit without implementation | Default to rich flyout/menu owned by `OpenCodeControl`; use flat `MenuItem`s only for pure actions | Not separately requested | Clear default | Escalate only if future implementation must choose between losing rich content and adding a broader custom menu surface. |
