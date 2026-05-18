# Zellij Pane Frame Removal Plan

Date: 2026-05-17

## Request

Remove the extra dark card/bubble around the Zellij-style panes in `samples/OpenCodeAvalonia.ZellijSampleHost` so the panes fill the available sample area and align with the workspace controls/header edge instead of being inset by an additional wrapper margin/padding.

The screenshot annotation points at the current left-edge mismatch: the compact workspace controls start at the root shell edge, while the visible pane content starts farther right because the pane layout is wrapped in a dark framed `Border` with padding.

## Scope

- Sample-host-only visual/layout polish in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- Matching headless shell/layout assertions in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- No runtime, contracts, sidecar, provider/account, persistence/recovery, archive/delete/kill, or reusable control API changes.
- No new shared sample orchestration layer.

## Current Code Observations

- `MainWindow.BuildShell()` creates `_paneFrame` as a `Border` named `Sample pane layout frame` with:
  - background `#05080D`
  - border brush `#283241`
  - corner radius `14`
  - padding `10`
  - child `_paneGrid`
- `_paneGrid` is the actual Zellij resolved layout host. Its child panes are then wrapped individually by `BuildPaneChrome()`.
- `ApplyWorkspaceHeaderPlacement()` positions `_paneFrame` differently for top-header and left-rail modes.
- Existing tests assert the presence and grid placement of `Sample pane layout frame`, so they should be updated to assert the pane grid/layout host placement instead.

## Max Confidence Review Synthesis

Review phase: complete on 2026-05-17. Four read-only `investigate` lanes reviewed the full plan through UX/scope, implementation fit, validation strategy, and repo workflow/product-boundary lenses.

| Lane | Task/session id | Material outcome |
| --- | --- | --- |
| UX/scope/accessibility | `session-id-1061` | No human-needed decision; remove only the outer frame, preserve pane chrome, add a stable automation name for the direct layout host. |
| Implementation feasibility | `session-id-1060` | No blocker; `_paneFrame` is isolated and can be deleted while retargeting placement to `_paneGrid`. |
| Validation/proof quality | `session-id-1059` | Strengthen tests with structural parent and bounds/alignment assertions; manual visual smoke remains useful but non-blocking. |
| Workflow/boundaries | `session-id-1058` | Keep the change sample-local; no current-authority docs update is needed unless implementation scope expands. |

Fresh drift review: complete on 2026-05-18 after `origin/dev` advanced by `6c3c5d8` (`Start added Zellij sample panes automatically`). Four read-only `investigate` lanes re-reviewed the plan through UX/scope, implementation fit, validation, and workflow/handoff lenses.

| Lane | Task/session id | Material outcome |
| --- | --- | --- |
| UX/scope/accessibility | `session-id-1049` | No human-needed decision; keep outer-frame-only removal and preserve the new add-pane auto-start behavior from `origin/dev`. |
| Implementation feasibility | `session-id-1048` | No blocker; integrate latest `origin/dev` before implementation because the newer commit touches `MainWindow.cs` and Zellij SampleHost tests. |
| Validation/proof quality | `session-id-1047` | Normalize bounds/alignment assertions into one coordinate space via `TranslatePoint` or equivalent root-relative transforms; include updated auto-start tests in focused validation. |
| Workflow/handoff | `session-id-1046` | Keep using this assigned worktree/branch; record the drift review and default open ledger items before implementation. |

Closeout integration update: before pushing, the branch was reconciled with the newer `origin/dev` tip `c895fd0`, which already removed host pane chrome in a separate task. This implementation preserves that newer current truth and keeps the pane layout host direct while aligning the first visible `OpenCodeControl` pane, not a removed pane-chrome wrapper.

### Defaults And Decisions Made

- Remove only the outer `_paneFrame` wrapper and all of its dark background, border, corner radius, and padding.
- Do not add a replacement wrapper, background, padding, or border around the full pane layout.
- Keep the app-wide root `Margin = 12`, root grid spacing, `_paneGrid.RowSpacing`/`ColumnSpacing`, and `CreateChildGrid()` gutters; after reconciling the newer `origin/dev`, preserve its direct `OpenCodeControl` pane rendering without reintroducing host pane chrome.
- Add `AutomationProperties.SetName(_paneGrid, "Sample pane layout host")` for stable accessibility/test lookup without creating a new focus target.
- Assert structure directly in tests instead of relying only on absent automation names.
- Integrate or otherwise reconcile the current `origin/dev` tip before implementation, preserving the `+ Pane` auto-start behavior introduced by `6c3c5d8`.
- In bounds/alignment tests, compare visuals in one coordinate space, not raw `Bounds` from different parents.

### Human-Needed Decisions

None before implementation. If the user later wants borderless individual panes too, treat that as a separate visual choice after the outer-frame fix.

### Remaining Material Uncertainty

Headless tests can prove structure, placement, and bounds alignment, but not perceived Windows/DPI/theme polish. Manual Windows screenshot smoke is recommended after implementation and should be reported as `not run` if skipped.

## Implementation Plan

Before step 1, bring the implementation branch up to the current `origin/dev` state or start from a branch that already contains it. The current local tracking ref includes `6c3c5d8`, which updates the same sample host and test files for add-pane auto-start behavior.

1. Replace the outer `_paneFrame` wrapper with direct placement of `_paneGrid` in the root shell grid.
   - Delete the dedicated dark `Border` allocation around `_paneGrid`.
   - Keep `_paneGrid.RowSpacing` and `_paneGrid.ColumnSpacing` for split gutters between panes unless visual review proves those gutters are part of the reported extra wrapper.
   - Preserve the current `origin/dev` pane rendering. If `origin/dev` has already removed host pane chrome, do not reintroduce it.
2. Rename the backing field from `_paneFrame` to a more accurate layout host if needed, or eliminate the field entirely if `_paneGrid` can be positioned directly.
3. Update `ApplyWorkspaceHeaderPlacement()` to set `Grid.Row`, `Grid.RowSpan`, `Grid.Column`, and `Grid.ColumnSpan` on `_paneGrid` instead of `_paneFrame`.
4. Add an automation name to `_paneGrid` such as `Sample pane layout host` if tests need a stable accessible lookup after removing the frame border.
5. Update headless tests:
   - Assert `Sample pane layout frame` no longer exists.
   - Assert the pane layout host occupies the same grid cells previously occupied by the frame in top-header mode and left-rail mode.
   - Assert the pane layout host is parented directly by the root shell `Grid`, not by a `Border` or padding wrapper.
   - Assert the first visible pane/control bounds align with the pane layout host and, in top-header mode, with the fixed workspace bar controls within a small tolerance after translating both visuals into a shared coordinate space.
   - Add or use a non-throwing visual query helper for absent-frame assertions if the existing exact-name helper throws on missing controls.
   - Preserve and run the updated add-pane auto-start assertions from `origin/dev` after reconciling the branch.
6. Run focused Zellij SampleHost tests first, then the repo's standard code-write validation if implementation proceeds.

## Acceptance Criteria

- The extra dark framed card around all panes is gone.
- The first visible pane edge aligns with the compact workspace controls/header shell edge in top-header mode.
- Left-rail mode still positions panes to the right of the workspace list and preserves pane state across toggles.
- Zellij split spacing between panes remains intentional and limited to inter-pane gutters, not outer wrapper padding.
- Tests cover the removed frame and updated layout host placement.

## Risks And Notes

- The root shell still has its existing outer `Margin = 12`; this plan does not remove the app-wide window inset because the screenshot complaint is about the extra pane wrapper inside that shell.
- At original planning time, individual pane chrome was out of scope. The later `origin/dev` closeout state already removed host pane chrome in a separate task; this branch preserves that integrated state and does not reintroduce it.
- Manual Windows visual acceptance is still useful because Avalonia rendering, DPI, and theme resources can make small spacing differences easier to judge from a screenshot than from headless tests.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-plan-zellij-pane-card` on branch `ai/plan-zellij-pane-card` from `origin/dev`. |
| Inspect current Zellij pane layout structure | Complete | Reviewed `MainWindow.BuildShell()`, `BuildPaneChrome()`, `ApplyWorkspaceHeaderPlacement()`, and related Zellij SampleHost tests. |
| Create structured implementation plan | Complete | This file records scope, implementation steps, acceptance criteria, risks, validation, and ledgers. |
| Run max-confidence review lanes | Complete | Four initial read-only `investigate` lanes and four fresh drift-review lanes reviewed UX/scope, implementation fit, validation, and workflow/boundary risks; synthesis is recorded above. |
| Reconcile local `origin/dev` | Complete | Merged local `origin/dev` into `ai/plan-zellij-pane-card` before implementation and again during push closeout; merges completed without conflicts and preserved the add-pane auto-start behavior from `6c3c5d8` plus the host-pane-chrome removal already present by `c895fd0`. |
| Implement pane-frame removal | Complete | `_paneGrid` is now named `Sample pane layout host`, parented directly by the shell root grid, and positioned by `ApplyWorkspaceHeaderPlacement()` without the outer `Sample pane layout frame` border. |
| Validate implementation | Complete | Validation after latest `origin/dev` integration passed: focused layout tests, full Zellij SampleHost tests, solution build, and serial fast-suite rerun passed; initial parallel fast suite hit the known Avalonia headless disposal failure and is recorded below. Manual Windows visual smoke was not run and remains optional/non-blocking. |
| Validate docs-only plan | Complete | `git diff --check`, conflict-marker scan, and status/diff review completed; see Validation Evidence. |
| Commit task branch handoff | Complete | Local task-branch commits record the plan, implementation, and push-closeout integration fix; final response reports the pushed tip. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact boundary between outer frame and per-pane chrome | Avoid removing more visual structure than requested | User screenshot review only if individual pane borders should also disappear | The request names the dark extra card around panes, not necessarily each pane's own chrome | Remove only the outer layout frame first; preserve whatever pane-level rendering is current in `origin/dev` | Defaulted by max-confidence review; later `origin/dev` already removed host pane chrome separately | Integrated, non-blocking | Do not reintroduce removed host pane chrome during closeout; treat any further pane visual changes as separate later requests. |
| Manual visual proof | Pixel alignment and perceived margin in Windows-rendered sample | User/operator Windows smoke screenshot after implementation | This plan-only task does not launch the Windows UI | Use headless layout tests and report manual smoke as not run until a visual run occurs | Not required for plan or automated correctness | Not run; optional, non-blocking | Run `run-windows.cmd`/screenshot review during or after implementation only if requested or available. |

## Validation Plan

For this plan-only docs task:

- `git diff --check`
- conflict-marker scan over edited Markdown
- `git status --short` and diff/stat review before commit
- Product tests: not applicable because this task changes only a plan document.

For the later implementation:

- Focused Zellij SampleHost tests covering compact workspace/pane host layout.
- Updated Zellij SampleHost add-pane auto-start assertions from `origin/dev`, after branch reconciliation.
- Full `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` project.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`, using `-m:1` if the known headless parallelism issue appears.
- Use at least a 600000ms timeout for focused/project/build/fast-suite commands; record initial and rerun outcomes separately if `-m:1` is needed after a parallel headless-test failure.
- Manual Windows visual smoke: not required for headless correctness, but recommended for screenshot-level polish.

## Validation Evidence

- Passed: initial and post-review `git diff --check` checks returned no whitespace errors.
- Passed: staged `git diff --cached --check` returned no whitespace errors before the initial plan commit; rerun before the max-confidence update commit.
- Passed: initial and post-review conflict-marker scans over the edited plan returned no marker files.
- Reviewed: `git status --short` and `git diff --stat` showed only this plan file for the initial plan and max-confidence update.
- Passed: 2026-05-18 fresh drift-review update `git diff --check` returned no whitespace errors.
- Passed: 2026-05-18 fresh drift-review update conflict-marker scan over the edited plan returned no marker files.
- Reviewed: 2026-05-18 `git status --short --branch` showed only this modified plan file, with branch state `ahead 2, behind 1` relative to `origin/dev`.
- Product build/tests for this ledger wording correction: not applicable because only this plan document changed.
- Passed: 2026-05-18 ledger-correction docs check `git diff --check -- plans/2026-05-17-zellij-pane-frame-removal-plan.md` returned no whitespace errors; conflict-marker scan found no marker lines.
- Passed: validation lane location check `git rev-parse --show-toplevel` returned `/home/operator/source/repos/worktrees/OpenCodeAvalonia-plan-zellij-pane-card`.
- Passed: validation lane branch check `git branch --show-current` returned `ai/plan-zellij-pane-card`.
- Passed: validation lane status check `git status --short --branch` showed branch `ai/plan-zellij-pane-card...origin/dev [ahead 4]`, only the three expected modified tracked files, and no untracked files.
- Passed: validation lane unresolved-conflict check `git diff --name-only --diff-filter=U` returned no files.
- Passed: validation lane whitespace check `git diff --check` returned no whitespace errors.
- Passed: validation lane conflict-marker scan `git grep -n -E '^(<<<<<<<|=======|>>>>>>>)' -- samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs plans/2026-05-17-zellij-pane-frame-removal-plan.md` returned no marker lines.
- Passed: validation lane focused layout tests: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 2 passed and 0 failed.
- Passed: validation lane project tests: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 44 passed and 0 failed.
- Passed: validation lane solution build: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 0 warnings and 0 errors.
- Passed: validation lane fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 470 total passed across listed projects and 0 failed.
- Not run: Manual Windows visual smoke/screenshot review; optional and non-blocking for automated correctness.
- Passed: push-closeout post-merge whitespace check `git diff --check` returned no whitespace errors.
- Passed: push-closeout post-merge conflict-marker scan over changed source/test/plan files returned no marker lines.
- Failed then rerun passed: push-closeout post-merge fast suite initially hit the known Avalonia headless parallel disposal failure in `HeadlessUnitTestSession.Dispose()` after focused layout tests, full Zellij SampleHost tests, and solution build passed. The required serial rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1` passed with 15 Core, 216 Runtime, 177 Controls, 20 DebugHost, and 44 Zellij SampleHost tests passed.
