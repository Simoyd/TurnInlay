# Control Header Top Gap Removal Plan

Date: 2026-05-18

## Status

- Phase: planning only.
- User request: do not implement yet; create a Markdown plan for removing the empty space in the control above the header shown in the screenshot.
- Current confidence: high that the visible gap is caused by reusable `OpenCodeControl` chrome row spacing, with Zellij SampleHost proof needed because the screenshot is from the sample shell.

## User Request

Remove the blank vertical space inside each `OpenCodeControl` above the compact header/title row. In the provided screenshot, the pane/header content starts lower than the pane's top edge even after prior header and pane-density work.

This plan intentionally does not implement the change.

## Current Evidence

- The screenshot shows empty space above the header row containing the status dot, title (`Planner - Planner`), runtime status chip, `Commands`, close `X`, and workspace detail row.
- Current Zellij sample pane construction already overrides `OpenCodeControlChromePadding` to `1` in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`, so the remaining top gap is unlikely to be ordinary sample pane padding.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` renders the main control chrome as a five-row `Grid` named `ChromeRoot` with `RowDefinitions="Auto,Auto,*,Auto,Auto"` and `RowSpacing="{DynamicResource OpenCodeControlChromeRowSpacing}"`.
- `HeaderPresenter` is in `ChromeRoot` row `0` and is normally hidden when `HeaderContent` is null.
- `ToolbarPanel` is in row `1`; with `OpenCodeControlChromeRowSpacing=8`, Avalonia grid spacing can still reserve space between the hidden row `0` and visible row `1`, which matches the screenshot's blank strip above the toolbar/header.
- Existing compact-header tests assert that hidden optional toolbar rows are not visible, but they do not currently prove that the hidden `HeaderPresenter` row creates no top chrome gap before the toolbar.

## Scope

In scope:

- Remove the normal-state reserved space above `ToolbarPanel` when `OpenCodeControl.HeaderContent` is null.
- Preserve the existing public `HeaderContent`, `ToolbarContent`, `ToolbarDetailContent`, and `HeaderTitle` contracts.
- Keep Zellij SampleHost's per-pane `OpenCodeControlChromePadding=1` behavior and verify the screenshot path no longer has a top blank strip.
- Add or adjust focused tests for reusable control layout and, if useful, Zellij sample layout proof.

Out of scope:

- Do not implement this plan in the planning-only task.
- Do not remove `HeaderContent` support or change what hosts can put above the toolbar.
- Do not redesign transcript, composer, pane archive/reopen, retention, provider/account UI, recovery, final Zellij parity, or runtime/sidecar behavior.
- Do not globally change dense pane spacing or reusable control chrome padding unless implementation evidence shows that is a separate remaining defect and the user promotes it.

## Proposed Implementation Shape

1. Inspect `OpenCodeControl.axaml`, `OpenCodeControl.Resources.axaml`, and compact-header tests immediately before editing to confirm no newer branch already fixed the top-gap behavior.
2. Prefer a structural fix over simply setting `OpenCodeControlChromeRowSpacing` to `0`, because that resource also controls spacing between toolbar, transcript, error area, and composer rows.
3. Make `ChromeRoot` stop applying row spacing between a hidden optional header row and the visible toolbar. Safe candidate approaches, in preferred order:
   - Replace the top-level `Grid.RowSpacing` with explicit margins/spacers on the visible lower sections that actually need separation, leaving no margin before `ToolbarPanel` unless `HeaderContent` is visible.
   - Move the optional `HeaderPresenter` into a vertical stack above `ToolbarPanel` where spacing is applied only when the presenter is visible.
   - Introduce a header-specific spacing resource or style that is applied only to `HeaderPresenter` when it has content, instead of using whole-grid row spacing before the toolbar.
4. Preserve the existing visual separation between toolbar, transcript, error card area, and composer after removing only the top blank gap.
5. Keep Zellij-specific layout changes out of the implementation unless visual proof shows the remaining gap is sample-owned rather than reusable-control-owned.
6. Update or add focused control tests that prove:
   - `HeaderPresenter` remains hidden and contentless by default.
   - `ToolbarPanel` is the first visible chrome row when `HeaderContent` is null.
   - No 8 DIP spacing resource or row gap is applied above `ToolbarPanel` in the default control state.
   - Supplying `HeaderContent` still displays it above the toolbar with intentional spacing.
7. If the test surface can measure stable layout positions under Avalonia headless, assert the toolbar's top position relative to the root chrome/padding. If stable position assertions are brittle, assert visual tree structure plus row-spacing/resource placement so the hidden row cannot reserve the old gap.
8. Update Zellij SampleHost tests only if they can cheaply guard the screenshot path: sample panes should keep `OpenCodeControlChromePadding=1`, contain no sample pane wrapper, and show the toolbar as the first visible content inside the pane control.

## Acceptance Criteria

- In the normal Zellij pane state, there is no blank strip above the `OpenCodeControl` toolbar/header beyond the intentional `1` DIP pane chrome padding and border stroke.
- `ToolbarPanel` visually starts at the top of the control chrome when `HeaderContent` is null.
- Hosts that set `HeaderContent` still see that content above the toolbar; only the hidden/default case loses the reserved gap.
- Existing compact header rows, workspace detail row, `Commands`, close `X`, status chip, and title behavior remain unchanged.
- No runtime, sidecar, provider/account, archive/recovery, or final-Zellij-parity claims change.

## Validation Plan For Future Implementation

- Focused reusable control tests around compact header/top-gap behavior, for example the existing `HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows` test plus new assertions or a new targeted test.
- If Zellij sample test coverage is touched, run focused `OpenCodeAvalonia.ZellijSampleHost.Tests` tests for pane density/header placement.
- Because the likely implementation touches product control XAML/resources, run:
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`
- Run docs/code hygiene checks:
  - `git diff --check`
  - conflict-marker scan over edited files.
- Manual screenshot/operator acceptance should confirm the visible blank top strip is gone on the target Windows run path.

## Flat Done Ledger

- [x] Read repo workflow authority and loaded `worktree-flow` before write work.
- [x] Created planning-only task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-control-header-gap-plan` on branch `ai/control-header-gap-plan` from `origin/dev`.
- [x] Inspected current Zellij pane chrome override, reusable control chrome/top rows, and compact-header test coverage.
- [x] Wrote this Markdown plan without implementation changes.
- [ ] Implement the top-gap removal.
- [ ] Add/update focused tests for the hidden-header top-gap behavior.
- [ ] Run implementation validation.
- [ ] Capture manual screenshot-level acceptance if requested/available.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation | User explicitly requested planning only | User approval or later implementation request | This task must not edit product/sample code | Write a precise implementation plan and stop before code changes | User said `do not implement` | Blocked by scope | Wait for a future implementation request before editing code. |
| Screenshot-level visual acceptance | Avoid claiming the visible top strip is gone from structural code/tests alone | Windows/sample-host screenshot or operator visual acceptance after implementation | Headless tests can prove structure, not final screenshot feel | Plan requires manual screenshot/operator confirmation for visual acceptance | Not yet supplied for this specific gap | Open, non-blocking for planning | Future implementer should report manual acceptance as not run/blocked unless supplied. |
| Product-wide spacing tradeoff | Avoid accidentally collapsing toolbar/transcript/composer separation while removing only the top gap | Product decision only if the minimal structural fix cannot preserve lower chrome spacing | Current evidence points to a narrow hidden-header spacing bug | Prefer structural/top-only fix; do not set all chrome row spacing to zero as the first move | Not requested | Clear for default route | Escalate only if implementation cannot isolate the top gap. |
