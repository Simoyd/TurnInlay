# Remove Host-Owned OpenCodeControl Pane Chrome Plan

Date: 2026-05-17

## Status

- Phase: implementation, review, and validation complete; local handoff commit pending.
- Last updated: 2026-05-18.
- Current confidence: high for a narrow sample-host-only removal with matching test updates.
- Next action: create the local task-branch handoff commit; do not expand into reusable-control styling or public contracts.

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
- DebugHost tests currently assert that the control's visual parent is a `Border`, so implementation must update DebugHost tests along with the XAML (`tests/OpenCodeAvalonia.DebugHost.Tests/DebugHostTests.cs:65-70`).
- `OpenCodeControl` itself owns the header card and composer card; this plan does not remove or restyle those control-internal surfaces.
- Current slow-test risk traits do not include a Zellij or DebugHost sample-host risk group; use targeted sample-host test projects plus the normal fast suite after code changes (`docs/playbooks/test-selection.md:11-19`, `docs/playbooks/test-selection.md:115-127`).

## Implementation Plan

1. In `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, replace the host card wrapper returned by `BuildPaneChrome` with the pane `OpenCodeControl` itself.
   - Rename the helper to a non-stale name such as `BuildPaneControl` if the `Border` is removed.
   - Preserve close-button injection through `pane.Control.ToolbarContent`.
   - Preserve toolbar detail updates and runtime configuration behavior.
   - Move pane-level automation naming onto `pane.Control` and avoid stale `Pane chrome ...` wording; prefer a semantic name such as `Sample pane {pane.Title}` if a pane-level name is still useful.
2. In `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml`, remove the left-side host `Border` around `OpenCodeSurface` and put the control directly in `Grid.Column="0"`.
   - Keep the existing two-column debug layout and right-side debug setup panel unchanged.
   - Keep `x:Name="OpenCodeSurface"` and `AutomationProperties.Name="Embedded OpenCode control"` unchanged.
   - Do not change `OpenCodeControl` resources/styles for this request.
3. Review affected tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` and `tests/OpenCodeAvalonia.DebugHost.Tests` for assertions tied to host wrapper types or stale automation names.
   - Update tests only to reflect the removed host-owned wrapper, not to loosen layout behavior broadly.
   - Prefer structural assertions that prove the immediate host-owned wrapper is gone, the control remains in the expected pane/grid position, pane spacing remains unchanged, and toolbar close-button injection still works.
4. Run sample-host-focused validation.

## Max-Confidence Review Synthesis

- Review lanes used on 2026-05-18:
  - Product/scope boundary: `session-id-1053`.
  - Avalonia implementation feasibility: `session-id-1052`.
  - Validation/test strategy: `session-id-1051`.
  - Workflow/handoff durability: `session-id-1050`.
- Human-needed decisions before implementation: none.
- True blockers or dangerous ambiguity before implementation: none.
- Safe defaults chosen:
  - Treat DebugHost wrapper removal as in scope because it is the same host-owned wrapper pattern around the whole control.
  - Keep the change sample-local unless implementation exposes a concrete reusable-control gap.
  - Remove the Zellij wrapper directly rather than replacing it with another host container.
  - Use semantic automation naming on the returned control if pane-level automation remains useful; do not preserve stale chrome terminology.
  - Treat manual visual acceptance as recommended but non-blocking unless screenshot-level/density acceptance is explicitly requested.

## Non-Goals

- No changes to `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` header or composer cards.
- No reusable-control API or styling contract changes.
- No Zellij archive/reopen, recovery, provider/account, final composer/fork/tool parity, or WU11 validation claims.
- No broad visual redesign beyond removing the extra host-owned control bubble.

## Validation Plan

- Run the Zellij SampleHost test project or exact affected tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Run the DebugHost test project or exact affected tests under `tests/OpenCodeAvalonia.DebugHost.Tests`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` before the code-change handoff commit.
- No sample-host-specific `Risk=...` slow group is currently documented; run matching slow risk groups only if implementation unexpectedly touches a documented slow-risk area.
- For docs-only plan updates, run `git diff --check` and a conflict-marker scan; product tests are not applicable until code is changed.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Identify requested surface | Complete | User clarified the target is the per-pane/per-control host chrome, not the top and bottom control cards. |
| Capture current owners | Complete | This plan records Zellij and DebugHost host-owned wrapper locations and confirms control-internal cards are out of scope. |
| Define implementation route | Complete | Implementation plan removes sample-owned wrappers while preserving control internals and toolbar behavior. |
| Validate docs-only plan update | Complete | `git diff --check` passed; anchored conflict-marker scan over Markdown found no markers. |
| Commit task branch | Complete | This task-branch commit records the docs-only planning update; final response reports the commit hash. |
| Run max-confidence review | Complete | Four read-only investigate lanes reviewed product scope, Avalonia implementation, validation, and workflow/handoff concerns on 2026-05-18. |
| Resolve max-confidence findings | Complete | No human-needed decisions or true blockers remained; plan now defaults DebugHost inclusion, targeted DebugHost tests, semantic automation naming, and fast-suite validation. |
| Remove Zellij host pane chrome | Complete | `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` now returns each `pane.Control` directly from pane rendering, with semantic `Sample pane ...` automation naming on the control. |
| Remove DebugHost host control chrome | Complete | `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml` now places `OpenCodeSurface` directly in the left grid column. |
| Update structural tests | Complete | Zellij and DebugHost tests now assert the removed immediate host wrappers, retained grid spacing/layout, and preserved toolbar close-button injection. |
| Run targeted sample-host validation | Complete | Zellij SampleHost tests passed with 44 tests; DebugHost tests passed with 20 tests. |
| Complete implementation review | Complete | Review lane approved the sample-local diff with no critical, major, or minor findings; no `src/` files changed. |
| Run fast-suite validation | Complete | First fast-suite run failed once on `WindowCloseShutsDownStartedAndPendingPanesIncludingHiddenPanes`; exact rerun passed; second full fast-suite run passed with 470 tests. |
| Check slow-risk applicability | Complete | No documented Zellij or DebugHost sample-host-specific slow `Risk=...` group matched this sample-host-only wrapper removal. |
| Prepare local handoff | Complete | Handoff lane verified the task worktree/branch, expected five-file dirty scope, no staged changes before staging, and no unresolved conflict paths before commit. |
| Merge latest `origin/dev` for closeout | Complete | `origin/dev` was merged into the task branch; the `plans/README.md` conflict preserved both the pane-chrome Zellij routing reference and the incoming composer pre-prompt routing row. |
| Validate after merge resolution | Complete | Post-merge Zellij and DebugHost targeted tests passed; the first post-merge fast-suite run failed once on `TranscriptDiagnosticsUseRailHoverPopup`, exact rerun passed, and the second full fast-suite run passed. |

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over `plans/*.md` found no conflict markers.
- Reviewed: `git status --short` showed only `plans/README.md` and this new plan file changed.
- Product tests: not applicable; this task created/updated Markdown planning only and did not change product code, sample code, build/test files, public contracts, runtime behavior, or sidecar expectations.
- Passed after max-confidence update: `git diff --check` returned no whitespace errors.
- Passed after max-confidence update: anchored conflict-marker scan over `plans/*.md` found no conflict markers.
- Passed after implementation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed with 44 passed, 0 failed, 0 skipped.
- Passed after implementation: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj` passed with 20 passed, 0 failed, 0 skipped.
- Passed after implementation: `git diff --check` returned no whitespace errors.
- Passed after implementation: anchored conflict-marker scan over `*.cs`, `*.axaml`, and `*.md` found no conflict markers.
- Failed, then passed after implementation: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run failed with 1 failed and 469 passed.
- Passed after implementation: exact rerun of `WindowCloseShutsDownStartedAndPendingPanesIncludingHiddenPanes` passed with 1 passed, 0 failed, 0 skipped.
- Passed after implementation: second `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run passed with 470 passed, 0 failed, 0 skipped.
- Not applicable after implementation: no documented sample-host-specific slow risk group matched this change, so no slow `Risk=...` group was run.
- Approved after implementation: review lane reported no critical, major, or minor findings and confirmed scope stayed limited to expected plan, sample, and test files.
- Passed before local handoff commit: `git status --short --branch` showed branch `ai/remove-pane-chrome` ahead of `origin/dev` with only the five expected modified files and no untracked files.
- Passed before local handoff commit: `git diff --check` returned no whitespace errors after the final plan evidence update.
- Passed before local handoff commit: anchored `git grep` conflict-marker scan over tracked files returned no conflict markers.
- Passed before local handoff commit: `git diff --staged` returned no staged changes before this handoff lane staged files.
- Passed before local handoff commit: `git diff --name-only --diff-filter=U` returned no unresolved conflict paths.
- Reviewed before local handoff commit: secret-indicator scan over changed files returned pre-existing DebugHost test fixture strings containing token/secret terms outside this task's modified hunks; changed file names and current diff added no secret or credential material.
- Resolved during merge closeout: `plans/README.md` conflicted between the task branch's pane-chrome Zellij routing addition and `origin/dev`'s composer empty pre-prompt routing row; final resolution preserved both entries.
- Passed after merge resolution: `git diff --check` returned no whitespace errors.
- Passed after merge resolution: anchored conflict-marker scan over `plans/*.md` found no conflict markers.
- Passed after merge resolution: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed with 44 passed, 0 failed, 0 skipped.
- Passed after merge resolution: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj` passed with 20 passed, 0 failed, 0 skipped.
- Failed, then passed after merge resolution: first post-merge `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed once on `TranscriptDiagnosticsUseRailHoverPopup`; exact rerun passed with 1 passed, 0 failed, 0 skipped.
- Passed after merge resolution: second post-merge `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed across the fast suite.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final visual acceptance | Ensure the removed chrome matches desired density in live Windows sample host | User/operator screenshot or manual smoke after implementation, only if screenshot-level acceptance is required | Headless tests cannot prove the exact visual density preference | Implemented the narrow wrapper removal and reported manual smoke as recommended if not run | User explicitly requested removing the extra bubble/margin | Open, non-blocking and out of scope for automated completion unless explicitly requested | Dedicated validation/handoff lane can recommend manual visual acceptance only for screenshot-level claims. |
| DebugHost wrapper interpretation | Whether DebugHost's single-control wrapper should be treated exactly like Zellij per-pane chrome | None remaining | Four max-confidence lanes agreed the wrapper is host-owned around the whole control and safely in scope | Removed the DebugHost wrapper directly and updated its wrapper-specific test | User gave qualified inclusion; repo/code evidence supplies the safe default | Closed/defaulted | No further action. |
