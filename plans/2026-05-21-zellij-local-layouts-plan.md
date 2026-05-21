# Zellij Local Layout Import Plan

Date: 2026-05-21

## Scope

Implementation handoff for adding the operator's local Zellij layouts to `samples/OpenCodeAvalonia.ZellijSampleHost` after the initial plan-only/max-confidence pass.

User request summary:

- Add layouts from the local Zellij config to the app.
- Rename the two layouts already embedded in the app to `test1` and `test2`.
- Keep the corner layout drop-down synchronized when the current workspace's selected layout is forced to another compatible layout.
- Grey out layout options that are invalid for the current workspace.
- Implement the refined plan in the assigned task worktree without committing from this lane.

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
- The local `horizontal` layout includes multiple root `pane` siblings in one `ui` variant. Current parser logic keeps only the first top-level pane in a tab variant, so imported variants need an explicit multi-root normalization rule.
- Several local layouts put a `children` placeholder before later fixed pane groups. Current resolver fills a `children` placeholder with all remaining panes, so imported layouts need placeholder reservation logic or normalization to avoid starving later fixed slots.
- Existing parser and sample-host tests live in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijLayoutParserTests.cs`, `ZellijLayoutEngineTests.cs`, and `ZellijSampleHostTests.cs`.

## Max-Confidence Review

Four read-only `investigate`/xhigh lanes reviewed this plan on 2026-05-21:

- Parser/local-layout feasibility: `session-id-0897`.
- Avalonia selector UX/accessibility: `session-id-0896`.
- Layout-engine state/synchronization edge cases: `session-id-0895`.
- Validation, docs, and product-boundary coverage: `session-id-0894`.

Synthesized defaults and refinements:

- No human-needed decisions remain for implementation. Use conservative sample-local defaults: deterministic embedded layout definitions, no runtime `~/.config/zellij` loading, no product/API scope expansion, and unsupported floating layouts shown disabled with reasons.
- Disabled floating layout entries are the default, not an optional branch. They should be catalog-only entries, not `ZellijSwapLayout` entries fed to the tiled layout engine.
- Validity must evaluate the requested layout in isolation. Do not call `ZellijLayoutEngine.Arrange(document, option.Name, panes)` and infer validity unless the result is explicitly the requested layout with zero hidden panes; otherwise compatibility fallback can falsely mark invalid options as valid.
- Forced selector synchronization should update `SelectedLayoutName` only to a real selectable valid layout, never to synthetic `empty`/`fallback` names or to a best-effort layout that still hides panes.
- Parser/import work must cover two local-file hazards before claiming imported layouts work: multiple root pane siblings in one `tab`/`ui` variant, and `children` placeholder reservation before later fixed sibling groups.
- `tab_template` support should stay narrow: recognize template names and parse matching invocations as tab-like variants, with any template chrome/pane-count adjustment handled deliberately rather than accidentally shifting user-pane counts.
- Headless tests can prove disabled state, selected-item synchronization, and accessibility metadata; manual/operator UI evidence remains required before claiming subjective greyed-option readability.
- After implementation, run focused SampleHost tests and the repo fast suite. No slow risk group is expected unless implementation touches shared `src/`, runtime, sidecar, or control seams.

## Proposed Behavior

1. Embedded app layouts:
   - Rename current embedded `columns` to `test1`.
   - Rename current embedded `stacked` to `test2`.
   - Preserve their existing pane geometry unless the implementation finds a direct conflict with imported layout names.
2. Local layout import:
   - Add local tiled layouts from `default.swap.kdl` as app-available sample layouts: `vertical3`, `vertical4`, `vertical`, `horizontal`, and local `stacked`.
   - Keep `test1` and `test2` first in the list unless user/operator preference later asks to mirror Zellij ordering exactly.
   - Include unsupported local floating layouts `staggered`, `enlarged`, and `spread` as visible disabled catalog options with a tooltip/accessibility reason like `Floating layouts are not supported by this sample host yet.` Do not feed floating entries to the tiled layout engine.
3. Valid/invalid options:
   - A layout is valid for the active workspace when that specific layout has a selectable tiled variant for the active pane count and can place every active pane without hidden overflow.
   - A layout is invalid when it has no matching variant, would hide one or more active panes, or is an unsupported floating layout.
   - Invalid options remain visible but disabled/greyed in the corner drop-down with an accessible reason.
4. Forced layout synchronization:
   - When arranging the active workspace forces the effective layout away from `ActiveTab.SelectedLayoutName`, update the workspace's selected layout state to `CurrentArrangement.LayoutName` only if that name is a real selectable valid layout for the active workspace; then update the combo box selection during the same render pass without firing recursive selection changes.
   - Do not sync workspace state to synthetic fallback names such as `empty` or `fallback`, or to a best-effort arrangement that still hides panes.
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
     - treat invocations of known tab-template names inside `swap_tiled_layout` as tab-like variants using the same `min_panes`, `max_panes`, and `exact_panes` properties as `tab`, with deliberate handling for template chrome/pane-count semantics rather than accidental off-by-two matching;
     - continue to parse nested `pane`, `split_direction`, `size`, `name`, and `children` placeholders;
     - normalize multiple top-level `pane` siblings in one variant into one supported root so local `horizontal` variants do not silently drop all but the first sibling;
     - reserve later fixed leaf slots before expanding a `children` placeholder, or normalize imported variants equivalently, so early `children` placeholders do not consume panes intended for later fixed groups;
     - keep unsupported pane properties like `stacked=true` ignored/diagnostic-only unless layout behavior requires a real stack model later.
   - Keep this a documented subset parser; do not attempt a complete KDL/Zellij parser or floating-pane renderer in this slice.

3. **Layout catalog and validity state**
   - Introduce a sample-local layout option model with at least `Name`, availability/validity, and invalid reason. Keep it internal/private to the sample host.
   - Add a pure helper near `ZellijLayoutEngine` or `MainWindow` that evaluates whether each specific layout can display the active workspace's pane count without hidden panes. Reuse existing arrangement/variant selection logic where possible, but avoid the full-document fallback path that can return another layout.
   - A helper that calls the existing arranger must require `arranged.LayoutName == option.Name` and `arranged.HiddenPanes.Count == 0`; a dedicated single-layout evaluation path is safer if the current arranger remains fallback-oriented.
   - Represent floating layouts as disabled catalog entries for every workspace until a real floating layout renderer exists.
   - Avoid exposing this catalog through `src/` contracts.

4. **ComboBox greyed options**
   - Replace the string `ItemsSource` with layout option items.
   - Resolve selection by option identity or selected-value name. Do not continue setting `SelectedItem` to a raw string after `ItemsSource` becomes option objects.
   - Render selected content as the layout name and bind/assign disabled state for invalid options through the `ComboBoxItem` container path or equivalent Avalonia styling.
   - Add accessible names/status text that include the invalid reason for disabled options; do not rely only on tooltips because disabled items may be skipped by keyboard focus.
   - Keep selected display compact and preserve existing top/left selector width constraints; show any longer invalid reason only in the dropdown item or accessibility metadata.
   - In `SelectionChanged`, ignore invalid/disabled items defensively even though the UI should prevent choosing them.

5. **Effective layout synchronization**
   - In `RenderActiveTab()`, compute option validity for the active workspace before/around arrangement.
   - Arrange using the selected layout name, then compare `ActiveTab.SelectedLayoutName` with `CurrentArrangement.LayoutName`.
   - If they differ because the engine selected a compatible valid selectable layout, update `ActiveTab.SelectedLayoutName` to `CurrentArrangement.LayoutName`, refresh the selector's item selection under `_rendering`, and avoid a second unnecessary render unless the first-pass selector data is stale.
   - If the arrangement is synthetic fallback, empty, or hidden-pane best effort, report status/diagnostics without changing the workspace's selected layout to a non-selectable value.
   - Keep the selection stable when switching workspaces: the corner selector should always show the active workspace's effective layout.

6. **Cycle/select behavior**
   - Update `SelectLayout(string layoutName)` to reject invalid layout names for the active workspace with status text instead of mutating selected state.
   - Update `CycleLayout(int delta)` to iterate only valid tiled options for the active workspace, with no-op behavior when there are zero or one valid options and correct modulo handling for negative or large deltas.
   - Preserve workspace-removal pending guards.

7. **Docs**
   - Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` to describe the imported local layout set, disabled floating entries, and selector validity behavior if its current layout bullets become stale.
   - Update `docs/architecture/current-state.md` after implementation because the current Zellij SampleHost summary describes the older sample-local layout subset without local-layout import/disabled selector semantics.
   - Avoid docs claiming full Zellij layout parity, floating layout support, or runtime profile loading.

## Test And Validation Plan

- Parser tests:
  - local `tab_template name="ui"` declarations do not prevent parsing tiled layouts;
  - `ui max_panes`, `ui exact_panes`, and `ui min_panes` variants inside `swap_tiled_layout` parse as layout variants;
  - local template pane-count/chrome handling matches the chosen sample-local semantics;
  - multiple root pane siblings in one local `ui` variant are preserved by normalization rather than silently dropping all but the first pane;
  - early `children` placeholders leave room for later fixed pane groups in imported local layouts;
  - local tiled layout names `vertical3`, `vertical4`, `vertical`, `horizontal`, and `stacked` are loaded;
  - unsupported `swap_floating_layout` names `staggered`, `enlarged`, and `spread` are captured as disabled catalog options with unsupported-floating reasons.
- Layout-engine/catalog tests:
  - `test1` and `test2` replace the old `columns` and built-in `stacked` names, while imported local `stacked` remains available as a distinct local layout;
  - validity helper marks a layout invalid when it would hide panes or has no matching variant;
  - validity helper does not mark an option valid merely because the fallback arranger found another compatible layout;
  - compatibility fallback chooses a valid layout and exposes the effective layout name.
- Sample-host UI tests:
  - corner drop-down contains `test1`, `test2`, and imported local layout names;
  - invalid options are disabled/greyed for a workspace with an incompatible pane count;
  - disabled floating options are visible, disabled, and expose an unsupported-floating reason;
  - selector state updates when arrangement forces the active workspace from an invalid preferred layout to a compatible effective layout;
  - selector state does not sync to synthetic fallback/empty names or hidden-pane best-effort arrangements;
  - switching workspaces refreshes selected item and disabled options based on that workspace's pane count;
  - adding/removing panes can force layout validity changes and selector synchronization without stale selected item state;
  - removing/switching workspaces with different pane counts refreshes selected item and disabled states without rendering reentrancy;
  - selection handler ignores invalid options defensively;
  - layout cycling skips invalid options and preserves removal-pending guards.
- Focused validation after implementation:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
  - `git diff --check` and a conflict-marker scan over edited files.
  - Matching slow risk groups are not expected for sample-local parser/UI work unless implementation touches shared `src/`, runtime, sidecar, or reusable control seams.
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
| Run max-confidence review lanes | Complete | Four read-only `investigate`/xhigh lanes reviewed parser/local import, Avalonia selector UX, state/engine sync, and validation/docs scope; lane ids are recorded in `Max-Confidence Review`. |
| Synthesize max-confidence refinements | Complete | Plan now records disabled floating entries as the default, single-layout validity requirements, synthetic fallback sync guardrails, parser hazards for multi-root variants and early `children` placeholders, docs expectations, and fast-suite validation. |
| Implement app/layout changes | Complete | Added deterministic sample-owned layout source in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs`; renamed built-ins to `test1`/`test2`; imported local tiled layouts `vertical3`, `vertical4`, `vertical`, `horizontal`, and `stacked`; exposed floating layouts as disabled catalog-only options. |
| Extend parser for imported local subset | Complete | `ZellijLayoutParser` now captures `swap_floating_layout` names, records `tab_template name="ui"`, subtracts template chrome pane counts from imported `ui` pane-count constraints, parses matching `ui ... { ... }` invocations as tab-like variants, and normalizes multiple top-level pane roots. |
| Prevent fallback-masked validity | Complete | `ZellijLayoutEngine.ArrangeSpecificLayout(...)` arranges only the requested layout; matching variants inside that layout are evaluated until a no-hidden arrangement is found before reporting hidden panes; `MainWindow` layout-option validity requires the requested tiled layout and zero hidden panes. |
| Preserve later fixed slots before early placeholders | Complete | `ZellijLayoutEngine.ResolveNode(...)` reserves required later fixed leaf slots before expanding a `children` placeholder. |
| Sync selector only to real selectable effective layouts | Complete | `MainWindow.RenderActiveTab()` syncs `SelectedLayoutName` only when the arrangement has zero hidden panes, is not `empty`/`fallback`, and is a valid selectable catalog option. |
| Update selector select/cycle behavior | Complete | `SelectLayout` rejects unknown, invalid, and floating-disabled entries without mutating state; `CycleLayout` iterates only valid selectable options and handles no-op, negative, and large deltas. |
| Update docs/tests | Complete | Updated SampleHost README, current-state docs, parser/engine/headless SampleHost tests for imported names, disabled reasons, forced sync, invalid rejection, layout cycling, multi-root variants, placeholder reservation, template chrome count normalization, and same-layout variant selection. |
| Validate implemented behavior | Complete | Validation lane `session-id-0889` reported focused SampleHost tests passed with 69 passed, 0 failed; repo fast suite passed with 640 passed total, 0 failed; `git diff --check` passed; edited-file conflict-marker scan found no matches; manual GUI validation was not run per policy. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Floating layouts from local Zellij | Whether `staggered`, `enlarged`, and `spread` count as layouts that must appear in the app | User preference would be needed only to hide floating entries or require real floating rendering | Current sample host has only tiled layout rendering; implementing floating layout support would exceed a narrow selector/layout import pass | Max-confidence default is to show floating names as disabled catalog-only entries with an unsupported reason | Defaulted by max-confidence review | Closed for implementation planning | Implement disabled floating entries unless a later user prompt explicitly asks for tiled-only import or full floating support. |
| Manual visual acceptance | Whether greyed options look correct in the actual corner drop-down | Operator screenshot/manual smoke after implementation | WSL agent should not launch GUI sample hosts without explicit authorization | Use headless UI tests for behavior and report manual visual proof as not run unless separately authorized | Not requested for plan-only pass | Deferred | Ask/run manual UI smoke only if visual acceptance is required before merge. |
| Runtime local profile loading | Whether the app should read `~/.config/zellij` dynamically at startup | Explicit product/sample decision | Dynamic profile loading would be machine-specific and outside deterministic sample behavior/tests | Copy/import the current local layout definitions into sample-owned source for this task | Not requested; user asked to add local layouts to app | Closed for this plan | Keep runtime profile loading out of scope unless user explicitly promotes it. |

Current implementation blocker status: no new manual blockers are known; manual visual validation of disabled dropdown readability remains deferred/not run because GUI launch was not authorized for this lane.

## Implementation Validation Evidence

- Passed after review fixes: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` completed with 69 passed, 0 failed.
- Failed before final expectation updates: the same focused command reported 67 passed, 2 failed; failures were stale expectations for unshifted imported variant thresholds and layout-cycle position after template chrome normalization.
- Passed after review fixes: `git diff --check` returned no whitespace errors.
- Passed after review fixes: conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)` over `*.cs`, `*.md`, and `*.axaml` returned no matches.
- Passed in validation lane `session-id-0889`: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` completed with 69 passed, 0 failed, 0 skipped.
- Passed in validation lane `session-id-0889`: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` completed with 640 passed total, 0 failed.
- Passed in validation lane `session-id-0889`: `git diff --check` returned no output.
- Passed in validation lane `session-id-0889`: conflict-marker scan over edited `*.cs`, `*.md`, and `*.axaml` files found no markers.
- Manual UI validation: not run; GUI/app launch commands were out of scope for this implementation lane.

## Plan-Only Validation Evidence

- Passed: `git diff --check` returned no whitespace errors after this plan file and the plans index update were written.
- Passed: anchored conflict-marker scan over `plans/*.md` returned no files.
- Reviewed: `git status --short` and `git diff --stat` showed this new plan plus the related `plans/README.md` index update only.
- Product build/tests: not applicable for this pass because no product/app code, project files, runtime behavior, sidecar expectations, or tests were changed.
- Passed after max-confidence synthesis: `git diff --check` returned no whitespace errors.
- Passed after max-confidence synthesis: anchored conflict-marker scan over `plans/*.md` returned no files.
- Reviewed after max-confidence synthesis: `git status --short` and `git diff --stat` showed only this plan file changed.
