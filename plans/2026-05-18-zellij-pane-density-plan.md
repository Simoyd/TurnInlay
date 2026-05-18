# Zellij Pane Density Plan

Date: 2026-05-18

## User Request

Reduce the visible margin around the pane cards and the padding/gap between panes to near zero so the Zellij sample host uses as much screen space as possible. Keep only thin separating lines. Planning only for this pass; do not implement UI changes yet.

## Current Evidence

- Screenshot shows the Zellij sample host wasting visible space around pane/control cards and between tiled panes.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` currently sets the top-level shell `Grid` margin to `12`, shell row/column spacing to `10`, the pane layout host `_paneGrid` row/column spacing to `8`, and nested child grids from `CreateChildGrid()` to row/column spacing `8`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` currently sets reusable control chrome padding to `OpenCodeControlChromePadding=12`, which creates the visible inset inside each `OpenCodeControl` card.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` asserts the current `8` pane grid spacing, so implementation must update layout regression coverage.

## Scope

In scope:

- Zellij SampleHost pane-grid spacing and outer shell spacing that directly affect the screenshot layout.
- Reusable `OpenCodeControl` chrome padding only if the remaining visible card inset is from the control resource, not sample-host framing.
- Tests that assert the exact old spacing or should guard the new dense layout.
- A short visual/manual smoke note for the screenshot-equivalent layout after implementation.

Out of scope:

- Archive/reopen, pane retention, provider/account UI, recovery, final Zellij parity, and WU11 validation.
- New host configuration APIs or theme/density modes.
- Reintroducing sample-only pane chrome wrappers; current no-wrapper behavior should remain.
- Broad styling cleanup unrelated to pane density.

## Implementation Plan

1. Add local density constants in `MainWindow.cs` for the Zellij sample shell, for example `ThinPaneGap = 1` or `2`, so root pane-grid and child-grid spacing use one value instead of repeated literals.
2. Reduce `_paneGrid.RowSpacing` and `_paneGrid.ColumnSpacing`, and `CreateChildGrid()` spacing, from `8` to the chosen thin-line value.
3. Reduce only the shell margin/spacing that directly surrounds the pane layout. Prefer a small nonzero margin (`1` to `2`) if it preserves visible window-edge separation; avoid changing workspace editor dialogs.
4. Inspect the result for remaining pane-card inset. If the dominant waste is `OpenCodeControlChromePadding=12`, lower that resource to a thin value (`2` to `4`) rather than adding sample-host overrides or new public API.
5. Preserve existing 1px borders/strokes as the primary separators between panes. Do not set gaps to true zero unless thin separators remain visually clear.
6. Update Zellij SampleHost tests that assert old spacing (`8`) to assert the new thin spacing, and add or adjust a regression assertion that pane controls are still direct children without `Sample pane layout frame`/`Pane chrome` wrappers.
7. If `OpenCodeControl.Resources.axaml` changes, update the relevant control baseline/resource tests under `tests/OpenCodeAvalonia.Controls.Tests` so the reusable control padding change is intentional and guarded.

## Proposed Acceptance Criteria

- Pane-to-pane gaps in the Zellij sample host are `<= 2px` unless a concrete Avalonia rendering issue requires `3` or `4px`.
- The outer pane layout inset is similarly thin and no longer visually reads as a card margin.
- Pane boundaries remain visible through existing strokes/background contrast.
- The existing sample behavior, startup flow, workspace controls, and no-host-wrapper contract remain unchanged.
- No new public control/runtime contract is added for this visual density change.

## Validation Plan

- Run focused Zellij SampleHost headless tests:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests"`
- If reusable `OpenCodeControl` resources change, also run focused controls tests that cover baseline/resource layout:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~BaselineLayout"`
- Run fast repo validation after the focused tests pass:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- For screenshot-level confidence, perform a manual Zellij SampleHost smoke on the target desktop runtime and compare the same layout: thin inter-pane lines, no large card margins, no clipped header/composer controls.

## Risks And Notes

- Reducing `OpenCodeControlChromePadding` affects every host that uses the reusable control, including DebugHost. If that is too broad during implementation, keep the first pass sample-local by changing only the Zellij shell/grid spacing and record the remaining reusable-control padding as a follow-up decision.
- Very small spacing can make resize boundaries or focus areas visually ambiguous. Preserve at least the existing border/stroke contrast.
- This is polish for the sample host layout. It must not promote the Zellij sample shell into the canonical product shell.

## Flat Done Ledger

- [x] Read repo workflow authority and loaded `worktree-flow` before write work.
- [x] Created the planning-only task worktree from `origin/dev` on branch `ai/pane-spacing-plan`.
- [x] Inspected Zellij SampleHost layout code, reusable control resource padding, and current tests that assert pane spacing.
- [x] Wrote this planning-only Markdown record.
- [ ] Implement dense pane spacing.
- [ ] Update tests for dense spacing.
- [ ] Run implementation validation.
- [ ] Capture manual screenshot-level smoke evidence if requested/available.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Implementation | Not started | User explicitly requested a plan only and no implementation. |
| Manual screenshot smoke | Blocked for this planning pass | Requires a later implementation build/run on the target desktop runtime. No bypass used. |
| Product/API decision | Clear | Plan avoids new public API unless a future user request promotes a density setting. |
| External credentials/tools | Not applicable | No provider credentials or sidecar proof needed for planning. |
