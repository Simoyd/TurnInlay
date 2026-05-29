# Zellij Chrome-Inspired Workspace Tab And Icon Plan

Date: 2026-05-29
Status: Implementation, review, fix, and validation evidence recorded for local task-branch handoff.

## Requested Outcome

Clean up the Zellij SampleHost top/left workspace pane chrome so it reads as a professional browser-like tab strip rather than a rounded outer bubble/card:

- Remove the outer bubble around the top/side workspace pane area.
- Make workspace tabs visually closer to a modern browser tab strip without copying Google Chrome branding, colors, or assets.
- Give the selected tab merged-down corners/shoulders so it feels connected to the content area.
- On tab hover, highlight the tab words and the `X` close affordance together.
- Show subtle dividers only between inactive tabs and between the last inactive tab and the `+` add-workspace button.
- Add a simple way to choose a workspace icon from the right-click workspace menu.
- Keep the icon set free, standard, small, useful, and low-complexity; avoid a giant icon browser or arbitrary custom asset picker.

## Scope Boundaries

- Target scope is sample-local Zellij SampleHost visual/UX polish under `samples/OpenCodeAvalonia.ZellijSampleHost` plus matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Do not change reusable contracts/runtime/control code under `src/` unless implementation exposes a real reusable gap.
- Do not introduce `samples/OpenCodeAvalonia.SampleOrchestration`, shared sample orchestration, or host-owned shell workflow abstractions.
- Do not implement archive/reopen, destructive retention, provider/account UI, final fork/select-turn parity, or WU11/manual validation work in this slice.
- Do not launch the SampleHost UI from an agent unless explicitly authorized for that exact UI launch; subjective visual acceptance remains manual/operator-owned.
- This plan intentionally records a Chrome-inspired shape language, not a Chrome theme clone.

## Current Code Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` builds the workspace strip manually in `RenderActiveTab()` and `BuildWorkspaceHeaderItem(...)`; it is not using Avalonia `TabControl`.
- `BuildWorkspaceHeaderItem(...)` currently creates a `Border` tab container with classes including `zellijWorkspaceRow`, `zellijWorkspaceTabBubble`, `zellijWorkspaceHorizontalTab`/`zellijWorkspaceVerticalTab`, and optional `zellijWorkspaceHorizontalSeparated`.
- The outer workspace header host is `CreateWorkspaceHeaderHost(...)`, which currently sets a dark background, full border, `CornerRadius = 7`, padding, and `ClipToBounds = true`. This is the main “outer bubble” candidate.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml` currently gives `Border.zellijWorkspaceTabBubble` a filled background, full border, and all-corner radius; active state only changes background/border color.
- `HoldToCloseButton` is already a separate focusable button inside the tab grid, so implementation should not nest the close button inside the select button.
- `CreateWorkspaceContextMenu(...)` already owns the right-click workspace menu and is the natural place for a workspace icon submenu.
- Shell persistence is in `ZellijSampleShellState`, `ZellijSampleShellStateStore`, and `ExportShellState()`; adding an optional workspace icon id can be sample-local and backwards-compatible.

## Research Lanes

Three read-only `investigate` subagents were used, all instructed not to mutate files, git state, packages, worktrees, builds, tests, or docs:

| Lane | Task id | Scope | Synthesis |
| --- | --- | --- | --- |
| Chrome tab styling | `session-id-0684` | Browser-like selected tabs, hover, dividers, and current repo target files | Recommended a style/class-first pass on the current manual tab strip; remove the header host bubble; compute dividers explicitly; only use custom paths if rounded-rectangle tabs are not polished enough. |
| Avalonia tab mechanics | `session-id-0683` | Avalonia implementation techniques, pseudo-classes, templates, geometry, accessibility, validation | Recommended preserving current buttons and wrapper layout; avoid `TabControl`; use decorative paths/templates only if needed; keep hit targets rectangular and accessible. |
| Workspace icon options | `session-id-0682` | Free standard icon/emoji options, licensing, persistence, context-menu UX | Recommended a curated bundled vector subset, preferably Bootstrap Icons under MIT, with stable ids persisted in shell state; reject full icon browsers, icon fonts, arbitrary emoji input, and SVG-renderer package complexity. |

## Online Source Notes

- Avalonia styling uses style classes, selectors, pseudo-classes such as `:pointerover`, and descendant/template selectors: <https://docs.avaloniaui.net/docs/styling/style-classes> and <https://docs.avaloniaui.net/docs/styling/style-selectors>.
- Avalonia value precedence means local values beat style setters; implementation should avoid local `Background`, `BorderBrush`, and `CornerRadius` values on elements that styles need to control: <https://docs.avaloniaui.net/docs/properties/value-precedence>.
- Avalonia supports `Path`, geometries, clipping, and control templates for a more exact tab silhouette if a pure `Border` pass is not good enough: <https://docs.avaloniaui.net/docs/graphics-animation/shapes-and-geometries> and <https://docs.avaloniaui.net/docs/styling/control-template-walkthrough>.
- Avalonia accessibility guidance should apply to any decorative paths/icons and menu items: <https://docs.avaloniaui.net/docs/app-development/accessibility>.
- Chromium implements browser tabs with custom paths, selected/hover/focus states, foreground/close-button color changes, z-ordering, and separator logic rather than full per-tab borders: <https://raw.githubusercontent.com/chromium/chromium/main/chrome/browser/ui/views/tabs/tab_style_views.cc> and <https://raw.githubusercontent.com/chromium/chromium/main/chrome/browser/ui/views/tabs/tab.cc>.
- Bootstrap Icons is MIT-licensed and has common workspace/development metaphors suitable for a tiny curated set: <https://icons.getbootstrap.com/> and <https://github.com/twbs/icons/blob/main/LICENSE>.
- Other acceptable icon sources if Bootstrap is rejected: Heroicons MIT, Fluent UI System Icons MIT, Tabler MIT, Lucide ISC/MIT-derived. Font Awesome Free has more complicated mixed licensing and attribution; Material Symbols/large packages are broader than needed.
- Emoji is simple to type but not recommended as the primary shipped UX because rendering, width, color, fallback, and screen-reader names vary by platform. Bundling Noto Emoji is possible under SIL OFL but adds font and asset complexity that does not fit a tiny workspace icon picker.

## Recommended Visual Approach

1. Keep the current manual tab strip instead of replacing it with `TabControl`.
   - Existing code already owns workspace lifecycle, active workspace switching, context menus, hold-to-close, left/top placement, focus restore, and persistence.
   - Replacing this with `TabControl` would create behavior churn for little visual benefit.

2. Remove the outer workspace header bubble.
   - Change `CreateWorkspaceHeaderHost(...)` so it no longer draws a rounded filled card around the whole strip.
   - Top mode should use a flat strip surface with only a bottom divider to separate it from pane content.
   - Left mode should use a flat rail surface with only a right divider to separate it from pane content.
   - Remove or narrow `ClipToBounds` if active-tab overlap/merge is needed; clipping will cut off selected-tab shoulders.

3. Restyle tab containers as tab surfaces, not individual bubbles.
   - Replace or repurpose `zellijWorkspaceTabBubble` semantics so inactive tabs are transparent by default.
   - Selected top tabs should have rounded top corners and content-facing bottom corners that visually merge into the content area; selected left-rail tabs should use the analogous left/right orientation.
   - Prefer style/classes and normal `Border` geometry for the first implementation pass: it is testable, low-risk, and close to the requested look.
   - If the first pass still looks too square, add a decorative, non-hit-testable `Path` layer behind the existing controls for true browser-like shoulders/concave joins.

4. Use z-order and border overlap for the selected tab merge.
   - Put selected tabs above strip dividers with `Panel.ZIndex` or child ordering.
   - Avoid a selected-tab bottom/right border where the tab should merge into the pane body.
   - If needed, use a small negative content-facing margin to cover the strip divider, but only after confirming the parent is not clipping.

5. Implement hover as a parent tab state.
   - Add styles such as `Border.zellijWorkspaceTab:pointerover Button.zellijWorkspaceSelect` and `Border.zellijWorkspaceTab:pointerover Button.zellijWorkspaceHoldClose` so hovering any part of the tab brightens both the title and `X`.
   - Keep direct close-button hover slightly stronger than tab hover, for example neutral/bright on tab hover and warm/red only on direct close-button hover.
   - Preserve `:focus`/`:focus-visible` treatment on the select and close buttons so keyboard users still see focus.

6. Make dividers explicit and stateful.
   - Do not rely on a full tab border as the divider.
   - Add a class such as `zellijWorkspaceDividerAfter` only when a divider is desired.
   - For horizontal top tabs, show a right-edge divider when the current tab is inactive and the next workspace tab is inactive.
   - Also show a right-edge divider when the current tab is inactive and is the final workspace tab before the `+` button.
   - Do not show dividers adjacent to the selected tab; the selected tab should merge into the strip/content instead.
   - For left rail, apply the same logic vertically only if it looks useful; default recommendation is to keep vertical rail separators minimal and avoid clutter unless the user asks for parity.

## Recommended Workspace Icon Approach

Use a small curated vector icon catalog, not emoji as the primary implementation.

Recommended first catalog, sourced from Bootstrap Icons path data and stored as Avalonia geometries/resources:

| Id | Label | Intended use |
| --- | --- | --- |
| `default` | Default | Existing workspace/default symbol; no special icon. |
| `folder` | Folder | General project/workspace. |
| `terminal` | Terminal | CLI-heavy work. |
| `code` | Code | Development/code workspace. |
| `branch` | Branch | Git/parallel branch work. |
| `database` | Database | Data/backend work. |
| `server` | Server | Infrastructure/runtime work. |
| `bug` | Bug | Debug/fix workspace. |
| `book` | Docs | Documentation/research. |
| `beaker` | Lab | Experiment/prototype. |
| `rocket` | Release | Launch/release work. |
| `shield` | Security | Security/hardening. |
| `sparkles` | Polish | UI/polish/cleanup. |

Implementation shape:

- Add a small sample-local `ZellijWorkspaceIconCatalog` with stable ids, display labels, accessibility labels, and geometry/path data.
- Add `WorkspaceIconId` to `ZellijSampleTab` and an optional `WorkspaceIconId` init property to `ZellijSampleShellTabState`.
- Treat missing, null, empty, or unknown icon ids as `default`; do not reject otherwise valid shell state because of a bad optional icon.
- Render the icon before the workspace title in `BuildWorkspaceHeaderItem(...)` using `PathIcon` or an equivalent small non-focusable path, inheriting the tab foreground where practical.
- Add a `Workspace icon` submenu to `CreateWorkspaceContextMenu(...)` with the curated choices and a `Default` choice.
- Changing an icon should target the clicked workspace, mark shell state dirty, and re-render without selecting that workspace as a side effect.
- Add/update third-party notice text for copied Bootstrap Icons path data if implementation copies icon geometry into the repo.

Rejected alternatives:

- Arbitrary emoji picker: inconsistent cross-platform rendering and too much UX surface.
- Curated emoji-only set: acceptable as a prototype, but still less professional and less controllable than vector icons.
- Bundled emoji font: consistent but too much asset/font complexity for a dozen icons.
- Icon font: adds private-use codepoints, font registration, subsetting, and accessibility complexity.
- Full icon library/package/browser: encourages excessive choices and adds dependency/API surface that the user explicitly does not want.
- SVG renderer package: unnecessary for a tiny set of simple vector paths.

## Implementation Sequence

1. Reshape the outer strip host.
   - Flatten `CreateWorkspaceHeaderHost(...)`.
   - Update `ApplyWorkspaceHeaderPlacement()` only as needed for top bottom-divider and left right-divider behavior.
   - Update tests that assert old header host padding, border, and corner radius.

2. Rename/rework tab classes.
   - Introduce clearer classes such as `zellijWorkspaceTab`, `zellijWorkspaceTabActive`, `zellijWorkspaceTabInactive`, `zellijWorkspaceTabHorizontal`, `zellijWorkspaceTabVertical`, and `zellijWorkspaceDividerAfter`.
   - Keep old class names only if test churn or staged compatibility makes that safer; do not preserve misleading `Bubble` semantics long-term.

3. Implement selected, inactive, hover, focus, and close styles.
   - Keep local code from setting style-owned visual values.
   - Use Avalonia pseudo-class selectors and class selectors in `ZellijSampleChrome.Styles.axaml`.
   - Add decorative paths only if plain borders cannot produce an acceptable selected-tab merge.

4. Implement divider placement.
   - Compute divider classes while rendering workspace tabs, with awareness of active/inactive neighbors and the trailing `+` button.
   - Prefer per-tab edge border/divider classes over inserting additional visual children unless spacing demands a separate element.

5. Add the icon catalog and context-menu UX.
   - Add the small catalog and render icon glyphs before title text.
   - Extend the context menu with a `Workspace icon` submenu.
   - Persist `WorkspaceIconId` through export/import and autosave.

6. Update tests and docs evidence.
   - Update headless tests for the new structural/classes contract.
   - Add persistence tests for known, missing, and unknown icon ids.
   - Add context-menu tests proving icon changes target the clicked workspace and do not select inactive workspaces.
   - Update this plan with implementation evidence and validation results if the implementation occurs in this branch.

## Acceptance Criteria

- The top workspace strip no longer appears inside a rounded outer bubble/card.
- The left workspace rail no longer appears as a rounded outer bubble/card; it has only the necessary separation from pane content.
- Selected workspace tabs visually connect to the content area and do not look like isolated pills.
- Inactive workspace tabs are low-noise and transparent/flat by default.
- Hovering a workspace tab brightens the title and close `X` together.
- Close-button direct hover remains visually distinct but does not create a large button bubble.
- Dividers appear only between inactive tabs and between the final inactive workspace tab and the `+` button.
- Dividers are absent next to the selected tab.
- `+` add-workspace behavior and accessibility remain intact.
- Workspace right-click menu includes a small curated icon selector.
- Workspace icon selection persists and restores; malformed/unknown optional icon ids fall back safely.
- Existing workspace rename/path/default-model/remove behaviors are preserved.

## Validation Plan For Implementation

- Focused Zellij SampleHost tests around existing tab/header coverage, especially tests currently asserting `zellijWorkspaceTabBubble`, header host padding/corner radius, workspace context menus, and left/top placement.
- Add/adjust tests for:
  - flattened outer host top and left modes,
  - active/inactive tab classes,
  - divider class placement,
  - context menu icon choices,
  - icon persistence/export/import,
  - unknown optional icon id tolerance,
  - clicked-workspace targeting without selecting inactive workspaces.
- Run the full Zellij SampleHost test project after code changes:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj`
- Run the repo fast suite before implementation handoff:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Run docs checks for plan/docs edits:
  - `git diff --check`
  - conflict-marker scan over edited Markdown.
- Manual UI validation remains required for final subjective polish: top strip, left rail, long titles, high DPI, hover, focus, close hold, context menu, and icon choice appearance.

## Implementation Evidence To Date

- Flattened `CreateWorkspaceHeaderHost(...)` so the workspace header uses a flat strip/rail with only content-facing border thickness and no rounded outer card/bubble.
- Reworked workspace tab classes from the old `zellijWorkspaceTabBubble` semantics to `zellijWorkspaceTab`, orientation, active/inactive, and explicit `zellijWorkspaceDividerAfter` classes while leaving stacked pane tab bubble styling intact.
- Added parent tab hover styles so the workspace title and hold-close `X` brighten together, with direct close hover remaining stronger/red.
- Added a sample-local `ZellijWorkspaceIconCatalog` backed by a small Bootstrap Icons MIT path-data subset, context-menu icon submenu, rendered workspace tab icons, safe default fallback, and `WorkspaceIconId` persistence.
- Added Bootstrap Icons attribution to `NOTICE`.
- Updated headless Zellij SampleHost tests for flattened top/left host structure, tab classes/divider logic, icon submenu choices, icon targeting without selection, persistence, and unknown persisted icon fallback.

## Review And Fix Evidence

- Review lane found the direct close-hover selector was not specific enough to reliably beat parent tab hover for `Button.zellijWorkspaceHoldClose:pointerover`.
- Fix lane narrowed the close-hover style to `Border.zellijWorkspaceTab:pointerover Button.zellijWorkspaceHoldClose:pointerover`, preserving the stronger/red direct close hover without broad style churn.
- Review lane found the copied Bootstrap Icons path data needed the full MIT notice, not only a short attribution.
- Fix lane expanded `NOTICE` with the Bootstrap Icons repository, MIT license name, copyright, permission grant, and warranty disclaimer.

## Final Validation Evidence

- Preflight/status checks ran in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-tab-pane-polish-plan` on branch `ai/tab-pane-polish-plan`.

- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed: 137 passed, 0 failed, 0 skipped.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 16, LspBroker 13, DebugHost 25, Zellij SampleHost 137, Runtime 399, Controls 250; 840 total passed, 0 failed, 0 skipped.
- Final `git diff --check` after the handoff evidence edit passed with no output.
- Final conflict-marker scan over intended task files, including the new `ZellijWorkspaceIconCatalog.cs`, passed with no output.
- Manual UI validation was not run because this lane was not authorized to launch the interactive Zellij SampleHost UI; subjective visual acceptance remains operator-owned.

## Human Decisions And Defaults

- Default recommendation: use Bootstrap Icons curated vector paths, not emoji, unless the user specifically prefers emoji after seeing this tradeoff.
- Default recommendation: style-first with `Border`/classes, then add a decorative path only if the selected tab shape still does not look professional.
- Default recommendation: keep the work sample-local and avoid reusable product APIs.
- Human visual taste decision still remains for exact final corner radius, spacing, and color values; implementation can choose conservative professional defaults and rely on manual screenshot review for final tuning.

## Flat Done Ledger

- [x] Read repo instructions and loaded `worktree-flow`.
- [x] Loaded Avalonia guidance for the planning task.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-tab-pane-polish-plan` on branch `ai/tab-pane-polish-plan`.
- [x] Dispatched three read-only online investigation subagents for Chrome-like tab styling, Avalonia tab mechanics, and workspace icon options.
- [x] Inspected current Zellij SampleHost tab/header/menu/persistence code and prior related plans.
- [x] Recorded this implementation plan and recommendation synthesis in the repo.
- [x] Implemented sample-local flattened workspace header chrome, browser-like tab classes/styles, divider logic, and icon picker/persistence.
- [x] Updated matching Zellij SampleHost structural and persistence tests.
- [x] Addressed review findings for direct close-hover specificity and Bootstrap Icons MIT notice text.
- [x] Ran focused Zellij SampleHost test project successfully for implementation evidence.
- [x] Ran repo fast suite successfully.
- [x] Recorded final handoff validation evidence and manual UI not-run status honestly.
- [ ] Manual UI validation has not been run and remains operator-owned unless explicitly delegated.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Manual visual acceptance | Final subjective Chrome-inspired polish, exact spacing/radius/color feel | Operator screenshot/manual UI review | Agents are not authorized to launch the SampleHost UI for this task | Used headless structural tests for implementation; request/await operator visual review for final taste | Not yet requested for implementation | Pending/not run | Coordinator should route manual UI review if desired. |
| Exact icon preference | Whether to use Bootstrap vectors or emoji despite tradeoffs | User may prefer emoji aesthetics over consistency | This is taste/product preference, not a technical blocker | Defaulted to Bootstrap Icons curated vector subset | Default applied in implementation | Resolved for this lane unless user redirects | Coordinator can request visual/taste review of the curated set. |
| Runtime/sidecar proof | None for this planning slice | None | Not applicable | No bypass | Not needed | Not applicable | No action. |
| Bypasses used | None | None | None | None | Not needed | Clear | Continue with normal implementation workflow when authorized. |
