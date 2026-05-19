# Zellij Compact Workspace Chrome Plan

## Status

- Phase: planning-only-options-complete
- Last updated: 2026-05-19
- Current confidence: high for sample-local implementation shape; medium for final subjective visual acceptance until a screenshot/manual pass confirms it.
- Next action: choose the preferred option below, then implement sample-local compact workspace chrome in a separate implementation pass.

## Goal

The Zellij SampleHost workspace and pane chrome is arranged correctly, but the controls currently read as large, uneven Fluent buttons. Replace the visual treatment with professional, lean tabs or text-line rows that consume the least practical space and leave maximum room for the main `OpenCodeControl` panes.

This plan is intentionally non-implementation. It captures options, tradeoffs, and a recommended future route.

## User Request

- Do not implement.
- Create an `.md` plan.
- Treat the current arrangement as correct.
- Take over the styling of these UI elements because they should be tabs or compact text lines, not giant non-uniform buttons.
- Use three xhigh agents to investigate different cleanup approaches.
- Provide the best options for a professional, lean result that uses as little space as possible.

## Scope

- Sample-local Zellij SampleHost visual chrome around:
  - workspace placement toggle,
  - `+ Pane`,
  - layout selector,
  - workspace selectors,
  - workspace menu/hold-remove actions,
  - `+ Workspace`,
  - adjacent pane toolbar `WS` affordance if needed for visual consistency.
- Likely future files: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, possibly a sample-local style resource file or `App.axaml`, and matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.

## Out Of Scope

- No implementation in this planning task.
- No product/control/runtime changes under `src/` unless a later implementation uncovers a real reusable gap.
- No sample orchestration layer.
- No archive/reopen, destructive retention, recovery, provider/account UI, host tool mediation, fork/select-turn parity, WU11 validation, or final Zellij parity claim.
- No manual Windows screenshot acceptance in this planning task.

## Current Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` currently builds the shell in code.
- The shared workspace card is created by `CreateWorkspaceHeaderHost` with `Padding = 8`, `CornerRadius = 12`, and a bordered elevated surface.
- `_workspaceHeaderContent` and `_tabButtons` use `Spacing = 6`.
- `BuildWorkspaceControls` creates default Fluent `Button` controls for placement and `+ Pane`, plus a default `ComboBox` for layout selection.
- `BuildWorkspaceHeaderItem` renders each workspace as three separate controls: a default select `Button`, a default menu `Button`, and `HoldToCloseButton`.
- `CreateAddWorkspaceButton` creates another default Fluent `Button`.
- `UpdatePaneToolbarDetail` is already closer to the desired density: path text plus a `WS` button using `ghost` and `headerAction` classes.
- `samples/OpenCodeAvalonia.ZellijSampleHost/App.axaml` only loads `FluentTheme`, so sample shell controls outside `OpenCodeControl` do not inherit the reusable control's compact style resources.
- `OpenCodeControl.Styles.axaml` already demonstrates the density target: `Button.ghost`, `Button.headerAction`, and `ComboBox.inlineSelector` around 22-26px minimum height.

## Three Xhigh Investigation Lanes

| Lane | Task/session | Scope | Key output |
| --- | --- | --- | --- |
| Compact navigation options | `session-id-1021` | Layout alternatives: tab strip, left rail, terminal text line, built-in controls | Recommended compact text-line/top strip plus compact left list, preserving current spatial arrangement. |
| Visual style options | `session-id-1020` | Tokens, sizing, typography, hover/focus/selected states | Recommended sample-local styles/resources with 24-28px chrome, readable small text, explicit focus, and narrow icon buttons. |
| Implementation risk review | `session-id-1019` | Future implementation route, tests, sample-vs-product boundary | Recommended sample-local `MainWindow.cs` plus tests; keep semantics/buttons/automation, avoid broad global styles and `src/` promotion. |

## Options

### Option 1: Compact Text-Line Workspace Strip (Recommended)

Render the top mode as a slim command/status-like line and the left mode as the same elements stacked into compact rows. Keep real `Button` and `ComboBox` semantics, but style them to look like text tabs/chips instead of desktop command buttons.

Target shape:

```text
⇄  + Pane  columns ▾  Workspace A  ⋮  ×  Workspace B  ⋮  ×  + Workspace
```

Top mode target dimensions:

- Header/card padding: 4px vertical, 6px horizontal.
- Internal gap: 3-4px.
- Row height: 26-28px.
- Workspace title hit target: min height 24-26px, horizontal padding 8-10px, max width 160-180px.
- Menu/close icon targets: 22-24px square.
- Layout selector: 26-28px high, 130-150px wide unless content requires more.

Left mode target dimensions:

- Rail width: approximately 180-220px, with the same controls above a vertical workspace list.
- Workspace row height: 26-28px.
- Active workspace: subtle fill plus accent edge/border, not a large pill.

Pros:

- Smallest footprint while still looking intentional.
- Closest to Zellij/terminal density.
- Keeps the arrangement the user already approved.
- Avoids fighting the existing code-owned pane layout.
- Can preserve automation names, tooltips, keyboard use, context menus, and hold-to-close behavior.

Cons:

- Requires disciplined hover/focus/selected states to avoid looking like plain unclickable text.
- Very dense icon targets are less forgiving; 24px is safer than 22px where space allows.
- Subjective acceptance still needs a screenshot/manual check after implementation.

Best when: the priority is maximum pane area and a professional lean tool-chrome feel.

### Option 2: Slim Tab Strip With Integrated Actions

Treat each workspace as a conventional compact tab: selected tab has slightly stronger fill/border, inactive tabs are transparent or faint. Keep menu and hold-remove as tiny inline trailing actions.

Pros:

- Immediately understandable as tabs.
- Easier to make active/inactive state obvious.
- Still much smaller than current default Fluent buttons.

Cons:

- Slightly more visual weight than Option 1.
- Many workspaces may require horizontal scrolling or clipping policy.
- Left rail still needs a different list treatment.

Best when: discoverability of workspace selection matters more than absolute minimum chrome height.

### Option 3: Compact Left Rail List As The Primary Presentation

Lean into the left placement: show a narrow workspace list with one row per workspace, active marker, title, menu, and close action. The top header remains available but visually secondary.

Pros:

- Handles many workspaces better than a top row.
- Uniform text rows can look polished and professional.
- Keeps actions discoverable without giant buttons.

Cons:

- Consumes horizontal space from pane columns.
- Less ideal when the user wants maximum main-control width.
- Does not solve top mode by itself unless paired with Option 1 or 2.

Best when: workspace count grows and vertical scanability beats horizontal pane width.

### Option 4: Avalonia `TabControl` / `ListBox` Rebuild

Replace the hand-built workspace buttons with richer built-in selection controls and item templates.

Pros:

- Built-in selection semantics and potential keyboard navigation benefits.
- Familiar UI patterns.

Cons:

- Too much architecture churn for a visual polish problem.
- `TabControl` would compete with the existing `_paneGrid` rendering ownership.
- Likely needs heavy restyling to avoid another generic desktop look.
- Higher test churn and implementation risk.

Best when: future requirements demand richer selection behavior beyond current sample needs. Not recommended for this cleanup.

## Recommended Direction

Choose **Option 1: Compact Text-Line Workspace Strip**, with Option 2's clear active-tab styling.

The future implementation should keep the existing layout ownership and behavior but restyle the controls so they read as one compact workspace chrome system:

1. Keep `BuildShell`, `_paneGrid`, `ApplyWorkspaceHeaderPlacement`, and the current top/left arrangement.
2. Reduce the workspace card's visual bulk: smaller padding, smaller radius, flatter surface, and tighter internal spacing.
3. Replace default Fluent button appearance for sample shell chrome with explicit compact classes or tightly scoped sample-local styles.
4. Make each workspace item one coherent row with three inline parts: title hit target, menu icon, hold-close icon.
5. Use the same density vocabulary for placement, `+ Pane`, layout selector, and `+ Workspace`.
6. Preserve real `Button`/`ComboBox` controls instead of replacing interactive controls with inert text.
7. Keep styling sample-local; do not promote this host chrome into `src/` product controls.

## Recommended Visual Tokens

| Element | Target |
| --- | --- |
| Header surface | `#0D131C` or current `#111925`, flatter than current card |
| Header border | `#26303D` or `#2B3646` |
| Header radius | 6-8px, not 12px |
| Header padding | 4px vertical, 6px horizontal |
| Font | `Segoe UI Variable, Segoe UI, Inter, Arial` |
| Chrome font size | 12-13px |
| Muted text | `#9AA6B4`; avoid faint gray for actionable labels |
| Primary text | `#E8ECF2` |
| Accent | `#7AA2F7` / `#93C5FD` |
| Selected workspace | `#16233A` fill, `#3B5F9C` border/accent edge, `SemiBold` text |
| Hover | `#182231` fill, `#334256` border |
| Workspace title | 24-26px min height, 8-10px horizontal padding, ellipsis trimming |
| Icon actions | 22-24px square, centered glyph, transparent idle |
| Layout selector | 26-28px min height, compact border/radius, 130-150px width |
| Focus | visible focus ring/accent border on every custom chrome control |

## Accessibility And Interaction Requirements

- Preserve automation names used by existing tests, or update tests intentionally if names become more accurate.
- Keep tooltips for icon-only actions.
- Active workspace must be visible through fill/border/accent, not font weight alone.
- Do not remove keyboard interaction by replacing buttons with `TextBlock`/`Border` click handlers.
- Keep `HoldToCloseButton` behavior and help text; consider 24px square if the future visual pass can afford it.
- Maintain readable contrast for 12-13px text.
- Avoid fixed heights that clip under font scaling; prefer `MinHeight` plus compact padding for text controls.

## Future Implementation Sequence

1. Add sample-local chrome style helpers/resources in the narrowest place. Preferred route is explicit classes or sample-local styles for workspace chrome rather than broad global `Button` styles.
2. Apply compact classes/properties to the placement toggle, `+ Pane`, `_layoutSelector`, workspace select/menu/remove controls, and `+ Workspace`.
3. Rework `BuildWorkspaceHeaderItem` so the visual row is uniform in top and left modes while preserving the same child control automation and event behavior.
4. Tune `_workspaceHeaderContent`, `_tabButtons`, and `CreateWorkspaceHeaderHost` spacing/padding/radius.
5. Only touch `UpdatePaneToolbarDetail` if the `WS` button visually clashes after the header chrome is compacted.
6. Update headless tests to prove the compact structure, active-state class or properties, orientation behavior, and preserved command behavior.
7. Request or run a manual screenshot pass for final subjective polish if available.

## Validation Strategy For Future Implementation

- Focused first:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"`
- Then full sample-host tests:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
- Then normal fast suite for code handoff:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- Slow `Risk=` tests are not expected if changes remain sample-local and do not touch `src/`.
- Manual visual proof is recommended for top and left modes because the user's concern is subjective visual quality.

## Acceptance Criteria For Future Implementation

- The top workspace chrome looks like a compact tab/text line, not large default buttons.
- Left placement looks like a compact text list, not stacked bulky buttons.
- Workspace entries have uniform height, padding, and action sizing.
- Active workspace state is visually clear but subtle.
- The header consumes no more than roughly 26-28px of vertical control height in top mode, plus minimal card padding.
- Main pane/control area gains or preserves usable space compared with the current screenshots.
- Existing workspace selection, menu, add, remove, layout selection, pane add, and pane workspace behavior remain intact.
- Accessibility names, tooltips, focus visibility, and keyboard behavior remain intact.

## Pitfalls To Avoid

- Do not add broad global `Button` styles that restyle dialogs or embedded `OpenCodeControl` internals unintentionally.
- Do not move sample-host chrome into product `src/` assemblies.
- Do not replace interactive controls with non-semantic text elements.
- Do not hide behavioral changes inside a visual cleanup.
- Do not claim final visual acceptance from automated tests alone.
- Do not create screenshot/snapshot infrastructure unless separately justified; current tests are structural/headless.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-compact-tabs-plan` on `ai/zellij-compact-tabs-plan`. |
| Run three read-only xhigh lanes | Complete | Sessions `session-id-1021`, `session-id-1020`, and `session-id-1019`. |
| Inspect current sample-host chrome and tests | Complete | Reviewed `MainWindow.cs`, `App.axaml`, `HoldToCloseButton.cs`, existing control styles/resources, and Zellij SampleHost tests. |
| Create plan-only Markdown artifact | Complete | This file. |
| Implement UI changes | Not done | Explicitly out of scope per user request. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final subjective visual acceptance | The user's concern is visual quality, which automated structural tests cannot fully prove | User/operator screenshot review after implementation | This task is planning-only and cannot run the Windows visual smoke here | Provide concrete dimensions/options now; request screenshot acceptance after implementation | Not yet requested for implementation | Open, non-blocking for planning | Use Option 1 as default, then validate with screenshots/manual review after code changes. |
| Exact 22px vs 24px icon target preference | Maximum density conflicts slightly with easier pointer targets | Product/user density preference after seeing the result | Static inspection cannot prove perceived usability | Default to 24px when possible, allow 22px only for hold-close if space is critical | Not yet decided | Open, non-blocking | Decide during implementation visual tuning. |

## Planning Validation Evidence

- not applicable: product build/tests, because this task changed only planning docs and did not touch product code, sample code, tests, build files, runtime behavior, or public contracts.
- passed: `git diff --check` returned no whitespace errors.
- passed: anchored Markdown conflict-marker scan returned no matches.
- reviewed: targeted Zellij/sample-boundary wording scan found this plan's exclusions plus existing rejection/deferred-scope routing; no new final-Zellij, WU11, or `SampleOrchestration` implementation claim was added.
