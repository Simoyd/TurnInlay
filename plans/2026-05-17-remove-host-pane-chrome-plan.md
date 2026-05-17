# Remove Host-Owned OpenCodeControl Pane Chrome Plan

Date: 2026-05-17

## Scope

Remove the extra host-owned rounded card/border around each embedded `OpenCodeControl` so panes rely on existing shell/pane spacing instead of adding a second visual bubble around the reusable control.

The change is intentionally sample-host-only. The reusable control-owned header card and prompt composer card stay unchanged.

## User Intent

- Target the per-pane/per-control host chrome around the whole `OpenCodeControl`, not the control-owned top header card or bottom prompt composer card.
- Remove the extra margin/bubble effect because pane spacing already separates panes.
- Apply the cleanup to both samples where host-owned wrappers create the outer card around the control.

## Current Evidence

- Zellij SampleHost wraps each visible pane control in a host `Border` from `BuildPaneChrome` with `BorderBrush`, `BorderThickness`, `CornerRadius`, `Background`, and `ClipToBounds` before setting `Child = pane.Control` (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:544-568`).
- Zellij split children already have spacing via `CreateChildGrid` returning `RowSpacing = 8` and `ColumnSpacing = 8` (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1247-1250`), so pane separation does not need the extra per-control bubble.
- DebugHost wraps its single embedded `OpenCodeControl` in a host `Border` with `Background`, `CornerRadius`, and `ClipToBounds` (`samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml:48-53`).
- `OpenCodeControl` itself owns the header card and composer card; this plan does not remove or restyle those control-internal surfaces.

## Implementation Plan

1. In `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, replace the host card wrapper returned by `BuildPaneChrome` with the pane `OpenCodeControl` itself, or with a borderless/minimal host container only if needed for layout/automation.
   - Preserve close-button injection through `pane.Control.ToolbarContent`.
   - Preserve toolbar detail updates and runtime configuration behavior.
   - Preserve automation naming by moving the pane-level automation name to the returned control/container if the `Border` is removed.
2. In `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml`, remove the left-side host `Border` around `OpenCodeSurface` or convert it to a non-card layout container only if XAML layout requires a single child wrapper.
   - Keep the existing two-column debug layout and right-side debug setup panel unchanged.
   - Do not change `OpenCodeControl` resources/styles for this request.
3. Review affected Zellij tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` for assertions tied to `Pane chrome ...` automation names or wrapper types.
   - Update tests only to reflect the removed host-owned wrapper, not to loosen layout behavior broadly.
4. Run sample-host-focused validation.

## Non-Goals

- No changes to `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` header or composer cards.
- No reusable-control API or styling contract changes.
- No Zellij archive/reopen, recovery, provider/account, final composer/fork/tool parity, or WU11 validation claims.
- No broad visual redesign beyond removing the extra host-owned control bubble.

## Validation Plan

- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ZellijSampleHost"` if that risk group exists for the touched sample-host behavior.
- Otherwise run the Zellij SampleHost test project or exact affected tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` when the implementation touches shared code, project wiring, or test behavior beyond the sample-host wrapper assertions.
- For docs-only plan updates, run `git diff --check` and a conflict-marker scan; product tests are not applicable until code is changed.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Identify requested surface | Complete | User clarified the target is the per-pane/per-control host chrome, not the top and bottom control cards. |
| Capture current owners | Complete | This plan records Zellij and DebugHost host-owned wrapper locations and confirms control-internal cards are out of scope. |
| Define implementation route | Complete | Implementation plan removes sample-owned wrappers while preserving control internals and toolbar behavior. |
| Validate docs-only plan update | Complete | `git diff --check` passed; anchored conflict-marker scan over Markdown found no markers. |
| Commit task branch | Complete | This task-branch commit records the docs-only planning update; final response reports the commit hash. |

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over `plans/*.md` found no conflict markers.
- Reviewed: `git status --short` showed only `plans/README.md` and this new plan file changed.
- Product tests: not applicable; this task created/updated Markdown planning only and did not change product code, sample code, build/test files, public contracts, runtime behavior, or sidecar expectations.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final visual acceptance | Ensure the removed chrome matches desired density in live Windows sample host | User/operator screenshot or manual smoke after implementation | Headless tests cannot prove the exact visual density preference | Implement the narrow wrapper removal and report manual smoke as recommended if not run | User explicitly requested removing the extra bubble/margin | Open, non-blocking | After implementation, run available automated sample tests and request/record manual visual acceptance if a screenshot-level claim is needed. |
| DebugHost wrapper interpretation | Whether DebugHost's single-control wrapper should be treated exactly like Zellij per-pane chrome | User asked “from both samples I guess” because both wrappers are host-owned | The request is directional but slightly qualified | Plan includes DebugHost wrapper removal because it is host-owned around the whole control; implementation can stop if inspection finds it is needed only for layout | User gave qualified inclusion | Open, non-blocking | Remove or neutralize the DebugHost control wrapper unless a concrete layout blocker appears. |
