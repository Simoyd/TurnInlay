# Zellij Pane Density Plan

Date: 2026-05-18

## Status

- Phase: implementation lane applied; awaiting coordinator review/handoff.
- Current confidence: high for a conservative sample-local density pass.
- Review lanes: 4 read-only `investigate` lanes covering UX/accessibility scope, architecture/product boundary, implementation coupling, and validation/handoff.
- Human-needed decisions: none for the default sample-local route. Ask only if implementation needs to promote dense padding to the global reusable `OpenCodeControl` default.

## User Request

Reduce the visible margin around the pane cards and the padding/gap between panes to near zero so the Zellij sample host uses as much screen space as possible. Keep only thin separating lines. Planning only for this pass; do not implement UI changes yet.

## Current Evidence

- Screenshot shows the Zellij sample host wasting visible space around pane/control cards and between tiled panes.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` currently sets the top-level shell `Grid` margin to `12`, shell row/column spacing to `10`, the pane layout host `_paneGrid` row/column spacing to `8`, and nested child grids from `CreateChildGrid()` to row/column spacing `8`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` currently sets reusable control chrome padding to `OpenCodeControlChromePadding=12`, which creates the visible inset inside each `OpenCodeControl` card.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` asserts the current `8` pane grid spacing, so implementation must update layout regression coverage.
- Max-confidence review found that pane separation currently appears to rely on grid gaps/background contrast more than an explicit outer pane border, so the default should be a `1` DIP thin separator rather than true zero.

## Scope

In scope:

- Zellij SampleHost pane-grid spacing and outer shell spacing that directly affect the screenshot layout.
- A Zellij SampleHost-local resource override for `OpenCodeControl` chrome padding only if the remaining visible card inset is from the control resource, not sample-host framing.
- Tests that assert the exact old spacing or should guard the new dense layout.
- A short visual/manual smoke note for the screenshot-equivalent layout after implementation.

Out of scope:

- Archive/reopen, pane retention, provider/account UI, recovery, final Zellij parity, and WU11 validation.
- New host configuration APIs or theme/density modes.
- A global reusable-control density/default-padding change unless the user explicitly promotes that broader behavior.
- Reintroducing sample-only pane chrome wrappers; current no-wrapper behavior should remain.
- Broad styling cleanup unrelated to pane density.

## Implementation Plan

1. Add local density constants in `MainWindow.cs` for the Zellij sample shell. Default to `ThinPaneGap = 1`, with `2` acceptable only if `1` makes separators ambiguous.
2. Reduce `_paneGrid.RowSpacing` and `_paneGrid.ColumnSpacing`, and `CreateChildGrid()` spacing, from `8` to the chosen thin-line value.
3. Reduce only the shell margin/spacing that directly surrounds the pane layout. Prefer a small nonzero margin (`1` to `2`) if it preserves visible window-edge separation; avoid changing workspace editor dialogs and unrelated toolbar internals.
4. Inspect the result for remaining pane-card inset. If the dominant waste is `OpenCodeControlChromePadding=12`, first try a Zellij SampleHost-local resource override for pane controls. Do not change `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` unless the user explicitly accepts a broader default-density change for every host.
5. Preserve existing 1px borders/strokes as the primary separators between panes. Do not set gaps to true zero unless thin separators remain visually clear.
6. Update Zellij SampleHost tests that assert old spacing (`8`) to assert the new thin spacing. Add or adjust assertions for root shell margin/spacing, named `Sample pane layout host` spacing, nested child-grid spacing, and direct pane controls without `Sample pane layout frame`/`Pane chrome` wrappers.
7. If a global `OpenCodeControl.Resources.axaml` change is explicitly promoted, update the relevant control baseline/resource tests under `tests/OpenCodeAvalonia.Controls.Tests` so the reusable control padding change is intentional and guarded.

## Proposed Acceptance Criteria

- Pane-to-pane gaps in the Zellij sample host are `1px` by default and `<= 2px` unless a concrete Avalonia rendering issue requires more.
- The outer pane layout inset is similarly thin and no longer visually reads as a card margin.
- Pane boundaries remain visible through existing strokes/background contrast.
- The existing sample behavior, startup flow, workspace controls, and no-host-wrapper contract remain unchanged.
- No new public control/runtime contract is added for this visual density change.

## Validation Plan

- Run focused Zellij SampleHost headless tests:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests"`
- If reusable `OpenCodeControl` resources change, also run focused controls tests that cover baseline/resource layout. Do not use `FullyQualifiedName~BaselineLayout`; that appears to match a file name rather than test fully-qualified names. Use exact impacted method filters or run the controls test project, including representative methods such as `VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces` and `ControlLayoutKeepsFooterAndComposerContainedAtDesktopAndNarrowWidths`.
- If `src/OpenCodeAvalonia.Controls` resources change, run matching slow risk validation in addition to fast validation:
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Run fast repo validation after the focused tests pass:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- For screenshot-level confidence, perform a manual Zellij SampleHost smoke on the target desktop runtime and compare the same layout: thin inter-pane lines, no large card margins, no clipped header/composer controls.

## Risks And Notes

- Reducing global `OpenCodeControlChromePadding` affects every host that uses the reusable control, including DebugHost. Keep the first pass sample-local by changing only the Zellij shell/grid spacing and, if needed, a Zellij-local resource override. Escalate before changing global reusable-control defaults.
- Very small spacing can make resize boundaries or focus areas visually ambiguous. Preserve at least the existing border/stroke contrast.
- True zero gaps may erase pane boundaries because the current control root has no explicit outer pane border; use a thin gap unless visual proof shows zero remains clear.
- This is polish for the sample host layout. It must not promote the Zellij sample shell into the canonical product shell.

## Synthesized Review Findings

- All four review lanes agreed there is no human-needed decision for a sample-local density implementation.
- Default sequence should be sample-local spacing first, then sample-local control resource override if the visible inset remains dominated by reusable control chrome padding.
- The only non-defaultable decision is whether to make dense `OpenCodeControl` chrome a product-wide default; that should not happen implicitly from a sample screenshot request.
- The validation plan needed correction because `FullyQualifiedName~BaselineLayout` is likely a false-proof filter; use exact method names or run the controls test project if reusable-control resources change.

## Flat Done Ledger

- [x] Read repo workflow authority and loaded `worktree-flow` before write work.
- [x] Created the planning-only task worktree from `origin/dev` on branch `ai/pane-spacing-plan`.
- [x] Inspected Zellij SampleHost layout code, reusable control resource padding, and current tests that assert pane spacing.
- [x] Wrote this planning-only Markdown record.
- [x] Ran 4 read-only max-confidence review lanes and synthesized findings into this plan.
- [x] Implement dense pane spacing.
- [x] Update tests for dense spacing.
- [x] Run implementation validation.
- [ ] Capture manual screenshot-level smoke evidence if requested/available.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Implementation | Applied in implementation lane | Sample-local spacing and per-pane control chrome override applied; no global reusable control defaults changed. |
| Manual screenshot smoke | Blocked for this implementation lane | Requires a later run on the target desktop runtime. No bypass used. |
| Product/API decision | Clear for sample-local route | Plan avoids new public API and avoids global reusable-control density changes unless a future user request explicitly promotes that broader behavior. |
| External credentials/tools | Not applicable | No provider credentials or sidecar proof needed for planning. |
