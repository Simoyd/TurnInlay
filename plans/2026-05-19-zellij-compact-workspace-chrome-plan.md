# Zellij Compact Workspace Chrome Plan And Implementation Record

## Status

- Phase: local-handoff-commit-prepared
- Last updated: 2026-05-19
- Current confidence: high for sample-local implementation shape and defaults; medium for final subjective visual acceptance until a screenshot/manual pass confirms it.
- Next action: coordinator may review the local task-branch handoff commit; manual visual acceptance remains separate.

## Goal

The Zellij SampleHost workspace and pane chrome keeps the approved top/left arrangement while replacing large, uneven Fluent-style controls with professional, lean tabs or text-line rows that consume the least practical space and leave maximum room for the main `OpenCodeControl` panes.

This record began as a plan-only artifact and now also records the compact chrome implementation pass, focused validation, and review-finding cleanup.

## Original Planning Request

- Do not implement in the initial planning pass.
- Create an `.md` plan.
- Treat the current arrangement as correct.
- Take over the styling of these UI elements because they should be tabs or compact text lines, not giant non-uniform buttons.
- Use three xhigh agents to investigate different cleanup approaches.
- Provide the best options for a professional, lean result that uses as little space as possible.

## Implementation Request

- Implement the max-confidence plan in the existing task worktree and branch.
- Use Option 1: compact text-line workspace chrome with a clear tab-like active state.
- Keep the work sample-local unless a real reusable `src/` gap blocks the fix.
- Preserve real `Button`/`ComboBox` controls, automation names, tooltips, command behavior, keyboard behavior, and non-focusable wrappers.
- Fix review finding `session-id-1002`: left-rail rows must preserve menu/remove action columns for long workspace names.

## Implemented Scope

- Sample-local Zellij SampleHost visual chrome around:
  - workspace placement toggle,
  - `+ Pane`,
  - layout selector,
  - workspace selectors,
  - workspace menu/hold-remove actions,
  - `+ Workspace`,
  - adjacent pane toolbar `WS` affordance if needed for visual consistency.
- Changed files: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`, `samples/OpenCodeAvalonia.ZellijSampleHost/App.axaml`, `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/HeadlessZellijSampleHostTestApp.cs`, and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- Implementation record updates are in this file.

## Out Of Scope

- No additional product/control/runtime changes under `src/`; none were needed for the sample-local chrome fix.
- No product/control/runtime changes under `src/` unless a later implementation uncovers a real reusable gap.
- No sample orchestration layer.
- No archive/reopen, destructive retention, recovery, provider/account UI, host tool mediation, fork/select-turn parity, WU11 validation, or final Zellij parity claim.
- No manual Windows screenshot acceptance in this implementation pass; subjective visual acceptance remains separate.

## Pre-Implementation Evidence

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

## Max-Confidence Review Lanes

| Lane | Task/session | Scope | Material result |
| --- | --- | --- | --- |
| UX outcome review | `session-id-1006` | Product/user outcome, density, and visual hierarchy | Confirmed Option 1 with Option 2 active styling; clarified that 26-28px is row/control height, not necessarily total card height including padding/border. |
| Avalonia feasibility review | `session-id-1005` | Styling architecture and code-change risk | Recommended a sample-local style resource with unique classes if XAML styles are used; load it in both app and headless test app. |
| Validation/accessibility review | `session-id-1004` | Proof quality, keyboard/focus, accessibility | Added focus/style-class proof expectations and kept manual visual acceptance separate from automated validation. |
| Scope/workflow review | `session-id-1003` | Repo scope, handoff, future-work promotion risk | Found no scope blockers; requested explicit commit/handoff ledger evidence and defaulting 24px icon targets where practical. |

## Max-Confidence Synthesis

- Human-needed decisions: none before implementation.
- True blockers or dangerous ambiguity: none found.
- Defaulted density decision: use 24px icon/action targets for workspace chrome where practical; keep existing 22px `HoldToCloseButton` behavior only where preserving density or avoiding churn is clearly better.
- Defaulted height language: target 26-28px for each chrome row/control. Total top-card height may be slightly larger once border and minimal card padding are included.
- Defaulted styling route: prefer sample-local classes/resources with unique Zellij chrome class names. Do not import `OpenCodeControl.Styles.axaml` globally because its broad selectors would restyle unrelated sample dialogs and shell controls.
- Defaulted proof route: automated tests should prove compact structure, classes/properties, focusability, tooltip/automation preservation, top/left behavior, and command behavior; manual screenshot/keyboard review remains required only before claiming subjective visual acceptance.

## Implementation Summary

- Implemented compact sample-local chrome styles in `ZellijSampleChrome.Styles.axaml`, loaded by both the real app and headless test app.
- Applied unique sample-local classes and compact dimensions to the placement toggle, `+ Pane`, layout selector, workspace select/menu/remove controls, and `+ Workspace`.
- Flattened the workspace header host to 6x4 padding, 7px radius, tighter 4px spacing, and a fixed 206px left rail.
- Preserved existing top/left layout ownership, real controls, automation names, tooltips, context-menu behavior, add/select commands, and hold-to-close behavior.
- Retained 22px `HoldToCloseButton` targets for deliberate ultra-dense hold-close cases; used 24px action targets for menu/toggle controls.
- Fixed the review finding by constraining left-mode title/select width so a long workspace title cannot consume the menu/remove action columns inside the 206px rail.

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
- Very dense icon targets are less forgiving; default to 24px where space allows.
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

## Implemented Direction

The implementation chose **Option 1: Compact Text-Line Workspace Strip**, with Option 2's clear active-tab styling.

The implementation keeps the existing layout ownership and behavior but restyles the controls so they read as one compact workspace chrome system:

1. Keep `BuildShell`, `_paneGrid`, `ApplyWorkspaceHeaderPlacement`, and the current top/left arrangement.
2. Reduce the workspace card's visual bulk: smaller padding, smaller radius, flatter surface, and tighter internal spacing.
3. Replace default Fluent button appearance for sample shell chrome with explicit compact classes or tightly scoped sample-local styles.
4. Make each workspace item one coherent row with three inline parts: title hit target, menu icon, hold-close icon.
5. Use the same density vocabulary for placement, `+ Pane`, layout selector, and `+ Workspace`.
6. Preserve real `Button`/`ComboBox` controls instead of replacing interactive controls with inert text.
7. Keep styling sample-local; do not promote this host chrome into `src/` product controls.
8. If a sample-local XAML style resource is added, load the same resource in the headless test app so tests prove the styled path, not just default Fluent controls.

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
| Icon actions | 24px square by default, centered glyph, transparent idle; retain 22px only for deliberate ultra-dense hold-close cases |
| Layout selector | 26-28px min height, compact border/radius, 130-150px width |
| Focus | visible focus ring/accent border on every custom chrome control |

## Accessibility And Interaction Requirements

- Preserve automation names used by existing tests, or update tests intentionally if names become more accurate.
- Keep tooltips for icon-only actions.
- Active workspace must be visible through fill/border/accent, not font weight alone.
- Wrapper rows/cards should not become extra focus stops; the real `Button`/`ComboBox` controls should remain the interactive elements.
- Do not remove keyboard interaction by replacing buttons with `TextBlock`/`Border` click handlers.
- Keep `HoldToCloseButton` behavior and help text; consider 24px square if the future visual pass can afford it.
- Maintain readable contrast for 12-13px text.
- Avoid fixed heights that clip under font scaling; prefer `MinHeight` plus compact padding for text controls.

## Implementation Sequence Used

1. Added sample-local chrome style resources in the narrowest place, using explicit classes rather than broad global `Button` styles or globally importing `OpenCodeControl` styles.
2. Applied compact classes/properties to the placement toggle, `+ Pane`, `_layoutSelector`, workspace select/menu/remove controls, and `+ Workspace`.
3. Kept `BuildWorkspaceHeaderItem` as one uniform top/left row of real controls while preserving child automation and event behavior.
4. Tuned `_workspaceHeaderContent`, `_tabButtons`, and `CreateWorkspaceHeaderHost` spacing/padding/radius.
5. Left `UpdatePaneToolbarDetail` unchanged because its existing `WS` affordance is already compact and did not block this scope.
6. Loaded the sample-local XAML styles from both `samples/OpenCodeAvalonia.ZellijSampleHost/App.axaml` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/HeadlessZellijSampleHostTestApp.cs`.
7. Updated headless tests to prove compact structure, style classes/properties, active-state class/properties, focusability, tooltip/automation preservation, orientation behavior, preserved command behavior, and long-title left-rail action-column preservation.
8. Manual screenshot pass remains a separate visual-acceptance step.

## Validation Strategy

- Focused first:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"`
- Then full sample-host tests:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
- Then normal fast suite for code handoff:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- Slow `Risk=` tests are not expected if changes remain sample-local and do not touch `src/`.
- Add focused assertions that custom chrome controls remain real `Button`/`ComboBox` controls, wrapper rows are not extra focus stops, icon controls retain tooltips/automation names, and active workspace state is not font weight alone.
- Manual visual proof is recommended for top and left modes because the user's concern is subjective visual quality. Do not count manual QA as validation evidence unless the repo's explicit manual checkpoint wording is used.

## Implementation Acceptance Criteria

- The top workspace chrome looks like a compact tab/text line, not large default buttons.
- Left placement looks like a compact text list, not stacked bulky buttons.
- Workspace entries have uniform height, padding, and action sizing.
- Active workspace state is visually clear but subtle.
- Each top chrome row/control targets roughly 26-28px height; total header/card height remains only minimally larger due to border and compact padding.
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
| Commit initial planning handoff | Complete | Commit `5ed7fcb8cde84abf9ab8e9a62f1d0cf667005458` on `ai/zellij-compact-tabs-plan`. |
| Run max-confidence review | Complete | Sessions `session-id-1006`, `session-id-1005`, `session-id-1004`, and `session-id-1003`. |
| Implement UI changes | Complete | Added sample-local compact chrome styles and code-built class/property application in `samples/OpenCodeAvalonia.ZellijSampleHost`; updated focused headless tests. |
| Record implementation decisions | Complete | Used Option 1 compact text-line workspace chrome, kept real `Button`/`ComboBox` controls, retained 22px `HoldToCloseButton`, used 24px menu/toggle targets, and kept all chrome sample-local. |
| Fix review findings | Complete | Addressed review lane `session-id-1002` by reducing left-mode title/select maximum widths and adding focused long-title left-rail action-column assertions. |
| Complete validation lane | Complete | Validation lane verdict: validated. `git diff --check`, focused Zellij tests, full Zellij SampleHost tests, fast suite, and alternate conflict-marker scan passed; manual Windows smoke remained not run. |
| Create local task-branch handoff commit | Complete | This local handoff commit on `ai/zellij-compact-tabs-plan`; final hash reported in the handoff response. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final subjective visual acceptance | The user's concern is visual quality, which automated structural tests cannot fully prove | User/operator screenshot review after implementation | This implementation pass did not run Windows visual smoke or screenshot review | Provide concrete dimensions/options now; request screenshot acceptance after implementation | Not yet requested for implementation | Open, non-blocking for implementation | Validate top and left modes with screenshots/manual review before final subjective acceptance. |
| Exact 22px vs 24px icon target preference | Maximum density conflicts slightly with easier pointer targets | None before implementation | Static inspection cannot prove perceived usability | Default to 24px for workspace chrome where practical; retain 22px only for deliberate ultra-dense hold-close cases | Defaulted by max-confidence review | Clear for implementation | Tune only if screenshots show the 24px target is too heavy. |

## Initial Planning Validation Evidence

- not applicable: product build/tests, because this task changed only planning docs and did not touch product code, sample code, tests, build files, runtime behavior, or public contracts.
- passed: `git diff --check` returned no whitespace errors.
- passed: anchored Markdown conflict-marker scan returned no matches.
- reviewed: targeted Zellij/sample-boundary wording scan found this plan's exclusions plus existing rejection/deferred-scope routing; no new final-Zellij, WU11, or `SampleOrchestration` implementation claim was added.
- passed after max-confidence update: `git diff --check` returned no whitespace errors.
- passed after max-confidence update: anchored Markdown conflict-marker scan returned no matches.
- reviewed after max-confidence update: targeted plan scan confirmed the synthesized human-decision/default/style-loading guidance is present.

## Implementation Validation Evidence

- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"` passed 3/3 focused tests.
- passed after review fix: the same focused `dotnet test` command passed 3/3 tests after the long-title left-rail clipping fix.
- passed after review fix: `git diff --check` returned no whitespace errors.
- passed after review fix: trailing-whitespace scan over `samples/OpenCodeAvalonia.ZellijSampleHost/*.axaml` returned no matches, covering the new untracked style file.
- passed in validation lane: `git diff --check` returned no output.
- passed in validation lane: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"` passed 3 tests, 0 failed.
- passed in validation lane: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -m:1` passed 57 tests, 0 failed.
- passed in validation lane: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1` passed 494 tests, 0 failed across Core, Runtime, Controls, DebugHost, and ZellijSampleHost.
- blocked then replaced in validation lane: `rg` conflict-marker command was blocked because `rg` was not installed; alternate content-search conflict marker scan for changed `*.md`, `*.axaml`, and `*.cs` files passed with no conflict markers.
- not run in validation lane: manual Windows smoke/manual subjective visual acceptance; still tracked as the open non-blocking manual acceptance item above.
- not applicable in validation lane: slow `Risk=` tests, because changes remained sample-local and did not touch `src/` product/runtime/shared infrastructure.
