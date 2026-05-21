# Zellij Stacked Pane Outer Card Removal Plan

## Status

- Phase: implemented-in-task-worktree
- Last updated: 2026-05-21
- Current confidence: very high for the narrow sample-local structural/test cleanup; medium for subjective final visual acceptance until a manual screenshot/UI pass is authorized and accepted.
- Next action: coordinator review/handoff; do not push, merge, clean up, stage, or commit from this implementation lane unless explicitly requested.

## Goal

Remove the extra rounded/bordered card around the Zellij SampleHost stacked pane sub-tab host so the stacked sub-tabs and active pane content sit directly in the pane slot. Preserve the stacked sub-tab behavior, style vocabulary, accessibility hooks, and tests that prove one active stacked pane is mounted at a time.

## User Request

- Make a max-confidence plan only; do not implement.
- Specific visual request: get rid of the extra card around the outside of the stacked pane sub-tabs and put it directly into the pane.

## Scope

- Sample-local visual/layout cleanup under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Matching headless tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Plan/index updates under `plans/`.

## Out Of Scope

- No `src/` product/control/runtime changes.
- No parser/model/layout-engine changes unless implementation discovers the card removal unexpectedly depends on them; static review found no need.
- No changes to stacked assignment semantics, selected-pane state, add/close fallback behavior, startup behavior, runtime/sidecar behavior, DebugHost, or broader Zellij parity.
- No GUI/app launch or manual screenshot smoke unless a later prompt explicitly authorizes that exact launch.

## Authority Inputs

- `AGENTS.md`: Zellij SampleHost polish may stay sample-local; no GUI launch by default.
- `plans/2026-05-21-zellij-stacked-subtabs-plan.md`: current stacked sub-tab behavior and validation expectations.
- `plans/README.md`: active Zellij visual/layout polish routing.
- `worktree-flow` skill: planning write uses task worktree and local task-branch commit.
- `max-confidence` skill: read-only investigate lanes review the plan; parent writes the plan artifact.
- `avalonia` skill: keep UI code narrow, preserve framework behavior, and avoid unnecessary control churn.

## Current Evidence

- The likely extra outer card is created in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` by `BuildStackedResolvedNode`, which wraps the stacked host grid in a `Border`, assigns `zellijStackedPaneHost`, and adds that border to the pane parent.
- The card visuals are defined in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml` on `Border.zellijStackedPaneHost`: background, border brush/thickness, corner radius, and padding.
- The useful stacked structure already exists inside the wrapper: a two-row host grid with the sub-tab strip and selected content host.
- The pane-local sub-tabs already reuse top workspace tab chrome classes such as `zellijChromeButton`, `zellijWorkspaceSelect`, `zellijWorkspaceTabBubble`, `zellijChromeActive`, and stacked modifiers.
- Existing focused tests currently expect a `Border` named `Stacked pane group ...` and therefore must change when the outer card is removed.
- Existing tests already cover the important behavior that must remain: assigned-vs-mounted semantics, sub-tab selection, state preservation, close fallback, add-pane selection, and no workspace controls inside the stacked sub-tab strip.

## Max-Confidence Review Lanes

| Lane | Task/session | Scope | Material result |
| --- | --- | --- | --- |
| UX outcome review | `session-id-0863` | Visual hierarchy and user intent | Remove only the enclosing card; keep pane-local sub-tabs and rely on existing pane gaps/content surface for boundaries. |
| Avalonia layout review | `session-id-0862` | Control tree, sizing, parenting risk | Replace the wrapper border with the internal grid added directly to the pane parent; keep the two-row grid and content host. |
| Styles/test review | `session-id-0861` | Style resources and false-confidence traps | Remove/neutralize card visuals, keep sub-tab style assertions, and assert no named card border remains. |
| Scope/validation review | `session-id-0860` | Boundaries, acceptance, validation route | Keep scope sample-local, update focused stacked UI tests, and use normal headless validation; no human decisions needed. |

## Synthesis

- Human-needed decisions: none before implementation.
- True blockers: none found.
- Default implementation boundary: sample-local visual cleanup only.
- Default interpretation of "direct into the pane": remove the stacked group's outer rounded/bordered/background card, not the sub-tab strip or selected/inactive tab bubble styling.
- Default control shape: keep the internal host grid because it owns the tab-strip row and selected-content row; add that grid directly to the pane parent.
- Default test strategy: update tests to prove the card is gone while preserving behavior assertions.
- Subjective visual density remains a manual acceptance item after implementation; do not claim it from headless tests alone.

## Implementation Plan

1. **Remove the structural outer card.**
   - In `BuildStackedResolvedNode`, stop wrapping the stacked host grid in a `Border`.
   - Add the stacked host grid directly to the parent pane slot.
   - Keep the existing two-row structure (`Auto,*`) and selected content host.
   - Keep mounting only the selected child node into the content host.

2. **Preserve test/accessibility handles without card chrome.**
   - Move or keep `AutomationProperties.Name = "Stacked pane group <id>"` on the host grid.
   - Keep stable names for stacked pane tab strip and selection buttons.
   - Prefer keeping a semantic class on the grid only if useful for tests; do not style it like a card.

3. **Remove or neutralize card styling.**
   - Remove `Border.zellijStackedPaneHost` if the class is no longer used on a border.
   - Do not move the card's background, border, corner radius, or padding onto a `Grid` or other wrapper.
   - Keep sub-tab classes and styles intact: tab bubbles, active state, title trimming, tooltips, and automation metadata.

4. **Update focused UI tests.**
   - Replace `FindControl<Border>(..., "Stacked pane group ...")` with a host grid lookup or equivalent stable helper.
   - Add/assert that no `Border` named `Stacked pane group ...` remains and that the stacked group's immediate parent is not a new wrapper card.
   - Keep assertions for assigned panes, mounted controls, active tab class/help text, sub-tab count, style reuse, and absence of workspace controls scoped to the stacked host.
   - Avoid tests that only count `Border` instances globally; they are brittle and can miss behavior regressions.

5. **Preserve behavior coverage.**
   - Do not loosen existing stacked tests for selection persistence, mounted control count, session/draft/operation state preservation, close fallback, re-render pruning, or add-pane selection.
   - Parser/layout-engine tests should remain unchanged unless implementation unexpectedly affects them.

## Acceptance Criteria

- The stacked pane sub-tab strip and selected content are placed directly into the pane slot.
- No extra rounded/bordered/background stacked host card surrounds the sub-tabs/content.
- The sub-tabs still visually reuse the workspace-tab chrome vocabulary.
- Stacked sub-tabs remain selection-only and still exclude workspace add/close/context/corner controls.
- Exactly one selected stacked pane is mounted in the visual tree while assigned pane accounting remains unchanged.
- Existing stacked lifecycle behavior remains covered and passing.
- Manual GUI/screenshot acceptance is not claimed unless explicitly authorized.

## Validation Strategy

- Docs-only planning validation for this plan:
  - `git diff --check`
  - Markdown conflict-marker scan over edited plan/index files.
- Future implementation validation:
  - Focused UI test: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowRendersStackedLayoutAsPaneLocalSubTabsWithoutRealSidecar" -m:1`
  - Stacked regression tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~Stacked" -m:1`
  - Full affected project: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
  - Normal fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- No `Risk=` slow group is expected unless implementation unexpectedly touches slow-risk areas.
- Do not run GUI/app launch commands unless explicitly authorized later.

## Implementation Ledger

- Summary: Removed the stacked pane group's outer `Border` card in `BuildStackedResolvedNode`, kept the two-row host `Grid`, moved `Stacked pane group <id>` automation naming onto that grid, and added the grid directly to the pane parent.
- Summary: Removed the unused `Border.zellijStackedPaneHost` card style without moving background, border, corner radius, or padding to another wrapper.
- Summary: Updated the focused stacked UI test to find the host as a `Grid`, assert no named card `Border` remains, preserve internal tab/content host assertions, and keep assigned-vs-mounted behavior assertions.
- Changed files: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- Changed files: `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`.
- Changed files: `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- Changed files: `plans/2026-05-21-zellij-stacked-card-removal-plan.md`.

## Validation Results

- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowRendersStackedLayoutAsPaneLocalSubTabsWithoutRealSidecar" -m:1` (`1` passed, `0` failed).
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~Stacked" -m:1` (`9` passed, `0` failed).
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` (`83` passed, `0` failed).
- passed: `git diff --check`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (`656` passed, `0` failed across Core, Runtime, Controls, DebugHost, and ZellijSampleHost tests).
- not run: GUI/app launch or manual screenshot smoke; not authorized for this task.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual UI visual acceptance | Not run; required only before claiming subjective final visual fit | User did not authorize an app launch or screenshot smoke in this implementation task. |
| GUI/app launch | Blocked unless explicitly authorized later | Repo policy forbids routine agent-run UI launches. |
| External credentials/accounts/sidecar artifacts | Not applicable | Planned scope is sample-local layout/style/test cleanup. |
| Bypasses used | None | No implementation or validation bypass was used in this implementation pass. |

## Flat Done Ledger

- 2026-05-21: Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-remove-stacked-card-plan` on branch `ai/remove-stacked-card-plan` from `origin/dev`.
- 2026-05-21: Ran four read-only investigate/xhigh max-confidence lanes: UX outcome (`session-id-0863`), Avalonia layout (`session-id-0862`), styles/test (`session-id-0861`), and scope/validation (`session-id-0860`).
- 2026-05-21: Synthesized the lanes into this plan without implementing product/source/test changes.
- 2026-05-21: Implemented the sample-local stacked host card removal in the assigned task worktree without changing `src/`, parser/model/layout-engine code, runtime/sidecar behavior, DebugHost, stacked assignment semantics, selected-pane fallback behavior, startup behavior, or existing sub-tab selection behavior.
- 2026-05-21: Validated focused stacked layout, stacked regressions, full Zellij sample-host tests, `git diff --check`, and the non-slow solution suite; all passed. GUI/manual visual acceptance remains not run because it was not authorized.

## Implementation Handoff

- Start from the current source state and re-check `BuildStackedResolvedNode`, `ZellijSampleChrome.Styles.axaml`, and focused stacked tests before editing.
- Keep the change to the structural/card wrapper and associated tests; do not alter parser/model/layout behavior.
- If implementation discovers behavior changes are needed, update this plan before broadening scope.
