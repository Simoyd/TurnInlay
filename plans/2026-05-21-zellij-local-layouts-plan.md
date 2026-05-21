# Zellij Local Layout Import Plan

Date: 2026-05-21

## Scope

Plan-only handoff for adding the operator's local Zellij layouts to `samples/OpenCodeAvalonia.ZellijSampleHost` without implementing the change in this pass.

User request summary:

- Add layouts from the local Zellij config to the app.
- Rename the two layouts already embedded in the app to `test1` and `test2`.
- Keep the corner layout drop-down synchronized when the current workspace's selected layout is forced to another compatible layout.
- Grey out layout options that are invalid for the current workspace.
- Create a Markdown plan only; do not implement.

## Product Boundary

- Treat this as sample-host behavior under `samples/OpenCodeAvalonia.ZellijSampleHost` plus matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Do not change `OpenCodeControl`, runtime contracts, sidecar behavior, provider/account UI, archive/recovery, or final Zellij parity claims.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, a shared sample orchestration layer, or a reusable product layout service unless implementation inspection finds a real reusable product gap.
- Keep the imported local layouts as sample-owned demonstration data, not a promise that host apps will automatically load operator profile layouts.

## Current Evidence

- `MainWindow.cs` currently embeds two layouts in `BuiltInLayoutText`: `columns` and `stacked`.
- `MainWindow` initializes every `ZellijSampleTab.SelectedLayoutName` to the first parsed layout, and `BuildWorkspaceControls()` binds the corner `ComboBox` to string layout names.
- `RenderActiveTab()` sets `_layoutSelector.SelectedItem = ActiveTab.SelectedLayoutName` before calling `ZellijLayoutEngine.Arrange(...)`, so a forced fallback/compatible arrangement can leave the drop-down showing a stale preferred layout.
- `ZellijLayoutEngine.Arrange(...)` may return a different `ZellijArrangedLayout.LayoutName` when the preferred layout would hide panes and another candidate can show all panes.
- `CycleLayout(int delta)` cycles all parsed layout names without considering whether the layout is valid for the active workspace.
- `ZellijLayoutParser` currently supports a narrow `swap_tiled_layout` subset with `tab` variants and `pane` nodes. It does not parse local Zellij `tab_template` declarations or template-style variant calls such as `ui max_panes=5 { ... }`.
- Local layout files found for planning:
  - `/home/operator/.config/zellij/layouts/default.swap.kdl`
  - `/home/operator/.config/zellij/layouts/default.kdl`
- The local `default.swap.kdl` contains tiled layout names `vertical3`, `vertical4`, `vertical`, `horizontal`, and `stacked`, plus floating layout names `staggered`, `enlarged`, and `spread`.
- The local `default.swap.kdl` tiled variants use a `tab_template name="ui"` pattern and invoke variants as `ui max_panes=...`, `ui exact_panes=...`, and `ui min_panes=...`; the implementation must handle that pattern or normalize it before parsing.
- Existing parser and sample-host tests live in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijLayoutParserTests.cs`, `ZellijLayoutEngineTests.cs`, and `ZellijSampleHostTests.cs`.

## Proposed Behavior

1. Embedded app layouts:
   - Rename current embedded `columns` to `test1`.
   - Rename current embedded `stacked` to `test2`.
   - Preserve their existing pane geometry unless the implementation finds a direct conflict with imported layout names.
2. Local layout import:
   - Add local tiled layouts from `default.swap.kdl` as app-available sample layouts: `vertical3`, `vertical4`, `vertical`, `horizontal`, and local `stacked`.
   - Keep `test1` and `test2` first in the list unless user/operator preference later asks to mirror Zellij ordering exactly.
   - Include unsupported local floating layouts in the catalog only as disabled options, or omit them with explicit status/docs wording if the implementation chooses a tiled-only selector. The safer default for satisfying the visible drop-down requirement is to show `staggered`, `enlarged`, and `spread` disabled with a tooltip/status reason like `Floating layouts are not supported by this sample host yet.`
3. Valid/invalid options:
   - A layout is valid for the active workspace when it has a selectable tiled variant for the active pane count and can place every active pane without hidden overflow.
   - A layout is invalid when it has no matching variant, would hide one or more active panes, or is an unsupported floating layout.
   - Invalid options remain visible but disabled/greyed in the corner drop-down with an accessible reason.
4. Forced layout synchronization:
   - When arranging the active workspace forces the effective layout away from `ActiveTab.SelectedLayoutName`, update the workspace's selected layout state to `CurrentArrangement.LayoutName` and update the combo box selection during the same render pass without firing recursive selection changes.
   - Status text should continue to report the effective layout and may mention the forced change if it helps explain why the user's previous preference changed.
5. Layout cycling:
   - `CycleLayout(int delta)` should skip invalid options for the active workspace.
   - If all layouts are invalid for a workspace, leave the current behavior's fallback path fail-closed and report a clear status/diagnostic instead of selecting a disabled option.

## Proposed Implementation Shape

1. **Layout source organization**
   - Move `BuiltInLayoutText` out of the middle of `MainWindow.cs` into the narrowest sample-local home that keeps the source readable, such as a private/static `ZellijSampleLayouts` class or a sample-local resource loaded by `MainWindow`.
   - Encode the two existing sample layouts as `test1` and `test2`.
   - Add the imported local layout text from `default.swap.kdl` in the same sample-local source, preserving names and pane structures for tiled layouts.
   - Do not read from `/home/operator/.config/zellij` at runtime; the implementation should copy/import the relevant layout definitions into the sample app so the app is deterministic for tests and other machines.

2. **Parser support for local Zellij patterns**
   - Extend `ZellijLayoutParser` only as far as needed for the imported local layout file:
     - recognize and skip/store `tab_template name="ui"` declarations without treating them as noisy unsupported root nodes;
     - treat invocations of known tab-template names inside `swap_tiled_layout` as tab-like variants using the same `min_panes`, `max_panes`, and `exact_panes` properties as `tab`;
     - continue to parse nested `pane`, `split_direction`, `size`, `name`, and `children` placeholders;
     - keep unsupported pane properties like `stacked=true` ignored/diagnostic-only unless layout behavior requires a real stack model later.
   - Keep this a documented subset parser; do not attempt a complete KDL/Zellij parser or floating-pane renderer in this slice.

3. **Layout catalog and validity state**
   - Introduce a sample-local layout option model with at least `Name`, availability/validity, and invalid reason. Keep it internal/private to the sample host.
   - Add a pure helper near `ZellijLayoutEngine` or `MainWindow` that evaluates whether each layout can display the active workspace's pane count without hidden panes. Reuse existing arrangement/variant selection logic rather than duplicating divergent rules.
   - If floating layouts are represented, mark them invalid/unsupported for every workspace until a real floating layout renderer exists.
   - Avoid exposing this catalog through `src/` contracts.

4. **ComboBox greyed options**
   - Replace the string `ItemsSource` with layout option items.
   - Render item text as the layout name and bind/assign disabled state for invalid options through the `ComboBoxItem` container path or equivalent Avalonia styling.
   - Add tooltips or accessible names that include the invalid reason for disabled options.
   - In `SelectionChanged`, ignore invalid/disabled items defensively even though the UI should prevent choosing them.

5. **Effective layout synchronization**
   - In `RenderActiveTab()`, compute option validity for the active workspace before/around arrangement.
   - Arrange using the selected layout name, then compare `ActiveTab.SelectedLayoutName` with `CurrentArrangement.LayoutName`.
   - If they differ because the engine selected a compatible layout, update `ActiveTab.SelectedLayoutName` to `CurrentArrangement.LayoutName`, refresh the selector's item selection under `_rendering`, and avoid a second unnecessary render unless the first-pass selector data is stale.
   - Keep the selection stable when switching workspaces: the corner selector should always show the active workspace's effective layout.

6. **Cycle/select behavior**
   - Update `SelectLayout(string layoutName)` to reject invalid layout names for the active workspace with status text instead of mutating selected state.
   - Update `CycleLayout(int delta)` to iterate only valid tiled options for the active workspace.
   - Preserve workspace-removal pending guards.

7. **Docs**
   - Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` if it documents the available layouts or selector behavior.
   - Update `docs/architecture/current-state.md` if its sample-host summary becomes stale after implementation.
   - Avoid docs claiming full Zellij layout parity, floating layout support, or runtime profile loading.

## Test And Validation Plan

- Parser tests:
  - local `tab_template name="ui"` declarations do not prevent parsing tiled layouts;
  - `ui max_panes`, `ui exact_panes`, and `ui min_panes` variants inside `swap_tiled_layout` parse as layout variants;
  - local tiled layout names `vertical3`, `vertical4`, `vertical`, `horizontal`, and `stacked` are loaded;
  - unsupported `swap_floating_layout` blocks are either captured as disabled catalog options or deliberately ignored with a diagnostic, matching the chosen implementation behavior.
- Layout-engine/catalog tests:
  - `test1` and `test2` replace the old `columns` and built-in `stacked` names;
  - validity helper marks a layout invalid when it would hide panes or has no matching variant;
  - compatibility fallback chooses a valid layout and exposes the effective layout name.
- Sample-host UI tests:
  - corner drop-down contains `test1`, `test2`, and imported local layout names;
  - invalid options are disabled/greyed for a workspace with an incompatible pane count;
  - selector state updates when arrangement forces the active workspace from an invalid preferred layout to a compatible effective layout;
  - switching workspaces refreshes selected item and disabled options based on that workspace's pane count;
  - selection handler ignores invalid options defensively;
  - layout cycling skips invalid options and preserves removal-pending guards.
- Focused validation after implementation:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` if code changes are broader than sample-host-only parser/UI tests or if docs/validation policy requires final fast-suite proof.
  - `git diff --check` and a conflict-marker scan over edited files.
- Manual visual validation:
  - Recommended after implementation to confirm disabled drop-down options are visibly greyed and readable in both top and left workspace-header placements.
  - Do not agent-run GUI launch commands unless explicitly authorized for that exact launch; report manual UI validation as not run/blocked if unavailable.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-layouts-plan` on branch `ai/zellij-layouts-plan` was created from `origin/dev`. |
| Inspect current sample layout path | Complete | Reviewed `MainWindow.cs`, `ZellijLayoutParser.cs`, `ZellijLayoutEngine.cs`, `ZellijLayoutModel.cs`, `ZellijSampleTab.cs`, and existing SampleHost/parser tests. |
| Inspect local Zellij layout inputs | Complete | Reviewed `/home/operator/.config/zellij/layouts/default.swap.kdl` and `/home/operator/.config/zellij/layouts/default.kdl`; captured tiled and floating layout names in this plan. |
| Capture requested plan without implementation | Complete | This plan records import, rename, forced-selection sync, invalid-option greying, tests, validation, and scope boundaries. |
| Implement app/layout changes | Not started | User explicitly requested plan only. |
| Validate implemented behavior | Not applicable | No product/app code changed in this plan-only pass. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Floating layouts from local Zellij | Whether `staggered`, `enlarged`, and `spread` count as layouts that must appear in the app | User preference on showing unsupported floating layouts as disabled vs omitting them until floating support exists | Current sample host has only tiled layout rendering; implementing floating layout support would exceed a narrow selector/layout import pass | Default plan proposes showing floating names disabled with an unsupported reason, or explicitly documenting a tiled-only import if implementation chooses that route | Not yet confirmed | Open, non-blocking for initial implementation if default is accepted | During implementation, choose disabled floating entries unless user says tiled-only or full floating support is required. |
| Manual visual acceptance | Whether greyed options look correct in the actual corner drop-down | Operator screenshot/manual smoke after implementation | WSL agent should not launch GUI sample hosts without explicit authorization | Use headless UI tests for behavior and report manual visual proof as not run unless separately authorized | Not requested for plan-only pass | Deferred | Ask/run manual UI smoke only if visual acceptance is required before merge. |
| Runtime local profile loading | Whether the app should read `~/.config/zellij` dynamically at startup | Explicit product/sample decision | Dynamic profile loading would be machine-specific and outside deterministic sample behavior/tests | Copy/import the current local layout definitions into sample-owned source for this task | Not requested; user asked to add local layouts to app | Closed for this plan | Keep runtime profile loading out of scope unless user explicitly promotes it. |

## Plan-Only Validation Evidence

- Passed: `git diff --check` returned no whitespace errors after this plan file and the plans index update were written.
- Passed: anchored conflict-marker scan over `plans/*.md` returned no files.
- Reviewed: `git status --short` and `git diff --stat` showed this new plan plus the related `plans/README.md` index update only.
- Product build/tests: not applicable for this pass because no product/app code, project files, runtime behavior, sidecar expectations, or tests were changed.
