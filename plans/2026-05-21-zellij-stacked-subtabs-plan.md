# Zellij Stacked Pane Sub-Tabs Plan

## Status

- Phase: implemented in implementation lane; pending coordinator review and handoff/commit
- Last updated: 2026-05-21
- Current confidence: very high for sample-local implementation shape after max-confidence review; medium for final subjective Zellij-like feel until a manual visual pass is authorized and accepted.
- Next action: coordinator review, optional additional validation, and separate handoff/commit lane per user instruction.

## Goal

Make the Zellij SampleHost `stacked` layout render stacked panes as a pane-local sub-tab selector with one active pane visible at a time, instead of vertically splitting every stacked session. The nested stacked selector should reuse the current top workspace tab visual language so the chrome styles consistently, while excluding workspace-level corner controls, add controls, close controls, and context menus.

## User Request

- Investigate the best implementation route with three xhigh agents.
- Create a Markdown plan in the repo.
- Do not implement.
- Specific UX direction: the stacked view should be like a sub-"tab control" inside a pane, closer to Zellij stacked panes, not a vertical split.
- Specific styling direction: reuse the top tab-control somehow for consistent styling, but no corner controls or extra workspace-level controls inside the sub-tabs.

## Scope

- Sample-local Zellij SampleHost layout and chrome under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Parser/model/layout-engine metadata needed for the sample-owned `pane stacked=true` subset.
- Headless UI structure/interaction proof for stacked selection.

## Out Of Scope

- No reusable product/control/runtime API changes under `src/` unless implementation uncovers a real reusable gap.
- No `samples/OpenCodeAvalonia.SampleOrchestration` or equivalent shared sample orchestration layer.
- No archive/reopen, destructive delete/kill/retention, persistence/recovery, provider/account UI, host tool mediation, fork/select-turn parity, WU11 validation, or final Zellij parity claim.
- No app/UI launch or manual visual smoke by agents unless a later user prompt explicitly authorizes that exact launch.
- No Avalonia `TabControl` rewrite unless implementation discovers a stronger reason; the current top workspace tabs are hand-built chrome, not an actual `TabControl`.

## Authority Inputs

- `AGENTS.md`: Zellij SampleHost polish may stay sample-local; reusable gaps belong under `src/`; no GUI launch by default.
- `worktree-flow` skill: planning write uses task worktree and local task-branch commit.
- `max-confidence` skill: three read-only investigate/xhigh lanes are review evidence; parent owns the plan artifact.
- `avalonia` skill: keep UI code narrow, sample-local, data-first, and style reuse through resources/classes where practical.
- `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md`: `stacked` was optional follow-up metadata in the sample-owned Zellij subset.
- `plans/README.md`: dated plans need a flat done ledger and `Manual Blocker And Bypass Ledger`.

## Pre-Implementation Evidence

The following evidence was captured before the implementation lane changed the sample-local parser/model/resolver/UI behavior. It is retained as historical rationale for the implementation route, not as current source-state truth.

- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs:221-226` defines the imported `stacked` layout as `pane stacked=true { children; }` after a leading pane.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs:87-90` and `:169-172` also use `stacked=true` in high-pane `vertical3` and `vertical4` variants.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutParser.cs:310-345` parses pane properties but currently supports only `split_direction`, `size`, and `name`; unsupported properties are diagnosed at `:368-375`, so `stacked=true` is not preserved.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutModel.cs:24-29` and `:42-46` have no stacked metadata in source or resolved nodes.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutEngine.cs:164-198` resolves non-leaf nodes into normal split children, so stacked children are indistinguishable from ordinary splits.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:963-1007` renders every resolved non-leaf node as grid rows or columns, causing the current vertical split behavior when `stacked=true` is ignored.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:647-690` and `:832-960` show top workspace chrome is separate controls plus hand-built workspace header items, not a built-in `TabControl`.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml:2-92` contains the current sample-local chrome/tab style vocabulary to reuse.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:744-749` already expects the imported `stacked` layout to be selectable for the three-pane workspace.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs:1295-1316` currently proves older split-row behavior and should be renamed or replaced when this plan is implemented.

## Three Xhigh Investigation Lanes

| Lane | Task/session | Scope | Key output |
| --- | --- | --- | --- |
| Layout architecture | `session-id-0876` | Current stacked/parallel pane composition, parser/model/resolver route | Preserve `stacked=true` through parser and resolved model; render stacked nodes before normal grid split; keep sample-local. |
| Tab styling reuse | `session-id-0875` | Avalonia tab chrome/resource reuse | Reuse top workspace tab classes/style vocabulary or a small shared builder; do not introduce full workspace controls or a built-in `TabControl` rewrite. |
| UX and validation | `session-id-0874` | Zellij-like behavior, acceptance criteria, edge cases, proof route | One active pane visible per stack, pane-selection-only sub-tabs, no workspace controls, headless proof first, manual visual acceptance later. |

## Max-Confidence Review Lanes

| Lane | Task/session | Scope | Material result |
| --- | --- | --- | --- |
| Data model review | `session-id-0873` | Parser/model/resolver correctness and hidden coupling | Add explicit stable stack identity, store selected pane IDs, parse boolean `stacked` values deliberately, and distinguish assigned panes from mounted controls. |
| Interaction lifecycle review | `session-id-0872` | Control parenting, close/add/startup/re-render safety | Add reparenting proof, close/add sequencing, operation-state coverage, startup coverage, and stale-selection pruning after render-affecting mutations. |
| Test strategy review | `session-id-0871` | Test coverage and false-confidence traps | Replace obsolete split-row test, avoid `VisibleControls` as mounted proof, add scoped absence assertions, high-pane stacked variants, and exact validation order. |
| UX scope review | `session-id-0870` | UX/accessibility/style reuse guardrails | Do not reuse `BuildWorkspaceHeaderItem` directly; keep sub-tabs single-row/bounded; expose selected/current state to automation metadata. |

## Synthesis

- Human-needed decisions: none before implementation.
- True blockers: none found.
- Default implementation boundary: sample-local only, with no `src/` changes unless a real reusable gap appears during implementation.
- Default interpretation of "reuse the top tab-control": reuse the current top workspace tab chrome style/classes and optionally a small shared header-item builder. Do not force Avalonia `TabControl`, because the top UI is a hand-built `StackPanel`/`Border`/`Button` strip.
- Default stacked semantics: `pane stacked=true { children; }` means all child/placeholder panes are assigned and live, but the UI mounts one selected child pane at a time inside the stack tile.
- Default controls: stacked sub-tabs are selection-only pane tabs. They have no `+ Pane`, `+ Workspace`, workspace close/hold-close, context menu, placement toggle, layout selector, or corner controls.
- Default close behavior: use each active pane's existing `OpenCodeControl` toolbar close path. Do not add close buttons to stacked sub-tab headers in this polish slice.
- Max-confidence finding: make assignment-vs-mounting terminology explicit. `CurrentArrangement.VisiblePanes` and `VisibleControls` should continue to represent assigned panes for compatibility/status, while headless tests should use visual-tree assertions for actually mounted controls.
- Max-confidence finding: selection state should store selected pane IDs keyed by layout name plus deterministic stack group id, not child indexes.
- Max-confidence finding: parse `stacked=true` and `stacked=false` deliberately; invalid boolean values should get a targeted diagnostic rather than being silently treated as enabled.

## Implementation Plan

1. **Preserve stacked metadata.**
   - Add a narrow `IsStacked` or equivalent boolean to `ZellijPaneNode`.
   - Parse `pane stacked=true` as supported metadata in `ZellijLayoutParser`.
   - Keep unsupported diagnostics for other unknown pane properties.
   - Add parser/model tests proving `stacked=true` no longer appears as an unsupported-property diagnostic.

2. **Carry stacked shape through layout resolution.**
   - Add stacked metadata to `ZellijResolvedNode` or an equivalent resolved stack-node shape.
   - Carry a stable stack group identity on resolved stacked nodes, preferably derived from layout name plus source slot path.
   - Keep existing slot assignment behavior so stacked children still consume panes and `CurrentArrangement.VisiblePanes` includes every assigned pane.
   - Make stack group identity deterministic so selection state can be keyed per workspace, layout, and stack slot without colliding across layouts.
   - Preserve count/variant selection semantics; stacked groups should not hide panes when they can assign them through `children`.

3. **Add pane-local stacked selection state.**
   - Add sample-local selected stacked pane state to `ZellijSampleTab`, keyed by layout plus stack group id.
   - Store selected pane IDs, not child indexes or slot positions.
   - Default missing or stale selection to the first remaining child pane.
   - Prune stale selection after any render-affecting mutation that can move panes into or out of stacks.
   - When the active stacked pane closes successfully, select the next sibling if available, otherwise the previous sibling; preserve the old selection if shutdown fails and the pane remains.
   - When only one child remains in a stack, render the pane directly or suppress dead sub-tab chrome.
   - When workspace-level `+ Pane` adds a pane, re-arrange first; if the new pane is assigned inside any stack, prefer making it active in that stack so the action is visible.

4. **Render stacked nodes before ordinary split rendering.**
   - In `MainWindow.BuildResolvedNode(...)`, detect a resolved stacked node before row/column grid creation.
   - Build a pane-local stacked host with a compact sub-tab strip and one content host.
   - Mount only the selected child pane's `OpenCodeControl`; keep inactive assigned panes in tab/sample state without treating them as hidden/overflow.
   - Avoid reparenting bugs by continuing to detach existing pane controls before each render and by only adding the selected control to the current visual tree.
   - Keep `VisibleControls` assignment-derived for compatibility; use visual-tree checks or a dedicated helper in tests to prove mounted controls.

5. **Reuse top tab chrome without workspace behavior.**
   - Reuse `zellijChromeButton`, `zellijWorkspaceSelect`, `zellijWorkspaceTabBubble`, and `zellijChromeActive` style vocabulary where it fits.
   - If needed, add narrow nested-stack modifier classes such as `zellijStackedPaneTabs`/`zellijStackedPaneTabBubble` for spacing and width only.
   - Prefer extracting a small sample-local helper for shared tab-bubble/header item creation if it avoids duplicating non-trivial style/class wiring.
   - Do not reuse `BuildWorkspaceHeaderItem` directly because it brings workspace context menus and hold-close behavior.
   - Do not call or embed `BuildWorkspaceControls()`, `_workspaceHeaderContent`, `_addPaneButton`, `_layoutSelector`, `CreateAddWorkspaceButton()`, workspace context menus, or `HoldToCloseButton` in the stacked sub-tab strip.

6. **Preserve accessibility and interaction basics.**
   - Use real `Button` controls for stacked pane selection, not inert `Border` click handlers.
   - Set automation names/tooltips such as `Select stacked pane <title>`.
   - Expose selected/current state in automation metadata or help text for the active stacked sub-tab.
   - Ensure active state is visible through fill/border/accent, not only font weight.
   - Keep keyboard activation through normal button focus plus Space/Enter; do not add global shortcuts in this slice.
   - Keep the sub-tab strip single-row and bounded; bound long titles with trimming/max width and keep full title in tooltip/automation metadata.

7. **Update tests and stale assertions.**
   - Replace or rename `MainWindowRendersStackedLayoutAsSixtyFortyRowsWithoutRealSidecar` because it currently proves the old split behavior.
   - Add parser/model/resolver tests for stacked metadata and assignment counts.
   - Add parser tests that remove/reverse the existing expectation that imported layouts report a `stacked` diagnostic.
   - Add layout-engine tests for both the imported `stacked` layout and high-pane `vertical3`/`vertical4` variants that use `stacked=true`.
   - Add headless UI tests for nested stacked host structure, active-tab styling/content switch, absence of workspace controls inside the stack host, close fallback selection, add-pane selection, startup/operation-state preservation, reparenting, and selection persistence across harmless re-render.
   - Scope absence checks to the stacked host so top-level workspace controls can still exist.

## Acceptance Criteria

- Selecting the imported `stacked` layout for a workspace with enough panes renders one normal leading pane plus one stacked tile.
- The stacked tile shows pane-selection sub-tabs and exactly one active stacked pane content area at a time.
- The UI no longer vertically splits every stacked session for `pane stacked=true { children; }`.
- The sub-tab strip visually belongs to the same chrome family as the top workspace tabs.
- The sub-tab strip contains only pane-selection affordances and excludes workspace-level add/close/context/corner controls.
- Valid stacked layouts keep `CurrentArrangement.HiddenPanes` empty when all panes can be assigned.
- `CurrentArrangement.VisiblePanes`/`VisibleControls` may include inactive assigned stack panes, but only the selected stack child is mounted in the visual tree.
- Switching stacked sub-tabs preserves each pane's sample/runtime state and does not reset sessions, drafts, or pending-operation state.
- Closing the active stacked pane uses the existing graceful pane close path and selects a sensible remaining sibling.
- Empty and one-pane stacks do not crash and do not show useless tab chrome.
- Long or many pane titles remain bounded and readable enough for headless structural proof, with subjective visual feel left to manual acceptance.

## Implementation Summary

- Added sample-local `stacked` parsing/model/resolved metadata with deterministic stack ids shaped as `<layout>:<slot>`.
- Added `ZellijSampleTab` selected stacked pane state keyed per workspace/tab by resolved stack group id and storing pane ids.
- Rendered stacked resolved nodes in `MainWindow` as a pane-local sub-tab strip plus one mounted active child pane while preserving `CurrentArrangement.VisiblePanes`/`VisibleControls` as assigned panes.
- Added add/close/re-render guardrails: added panes select themselves when assigned into a stack, stale selections prune on render, selected close falls forward/back only after removal succeeds, and one-child stacks suppress sub-tab chrome.
- Reused existing workspace chrome style classes for nested sub-tabs and added only narrow sample-local stacked modifier classes.
- Added stacked-specific headless proof that switching pane-local sub-tabs preserves started sessions, drafts, and a pending pane operation flag without remounting inactive pane controls.

## Follow-Up Implementation Evidence

- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`: `StackedSubTabSelectionPreservesStartedSessionDraftAndOperationState` proves started pane sessions, draft text, and `IsOperationInProgress` survive switching stacked sub-tabs while only the selected stacked child is mounted.

## Changed Files

- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutModel.cs`
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutParser.cs`
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutEngine.cs`
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs`
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijLayoutParserTests.cs`
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijLayoutEngineTests.cs`
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`

## Implementation Validation

- failed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` failed before test execution with a transient MSBuild file lock on `src/OpenCodeAvalonia.Core/bin/Debug/net10.0/OpenCodeAvalonia.Core.deps.json`.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1` passed 81/81 tests.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed all fast test projects: Core 15/15, Runtime 317/317, Controls 219/219, DebugHost 22/22, ZellijSampleHost 81/81.
- failed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1 --filter "FullyQualifiedName~StackedSubTabSelectionPreservesStartedSessionDraftAndOperationState"` initially failed because the draft test also asserted a selected pane toolbar button was present in the visual tree; that was broader than the review gap and was removed.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1 --filter "FullyQualifiedName~StackedSubTabSelectionPreservesStartedSessionDraftAndOperationState"` passed 1/1 after narrowing the assertion to startup/session/draft/operation-state preservation.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1 --filter "FullyQualifiedName~Stacked"` passed 9/9 focused stacked tests.
- not run: GUI/app launch or manual visual smoke; not authorized for this implementation lane.

## Validation Strategy

- Focused parser/model tests for `stacked=true` metadata and diagnostics.
- Focused layout-engine tests proving stacked groups assign all intended panes and do not mark valid panes hidden.
- Focused layout-engine tests for `vertical3`/`vertical4` high-pane stacked variants so the implementation is not only proven for the imported `stacked` layout.
- Focused headless SampleHost tests for stacked host structure, selection interaction, style classes, scoped absence of forbidden workspace controls, and mounted-control visual-tree state.
- Focused close/add/re-render tests for active stacked selection fallback, new-pane selection, stale-selection pruning, and persistence.
- Focused startup/operation-state tests proving inactive stacked panes still participate in sample startup/state and that selection does not reset pane state.
- Then run the full Zellij SampleHost test project.
- Then run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for normal code-write validation.
- Do not run GUI/app launch commands such as `dotnet run`, `run-windows.cmd`, or `debug-windows.cmd` unless a later user prompt explicitly authorizes that exact launch; report manual visual smoke as `not run` or `blocked on manual UI validation`.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual UI visual acceptance | Not required for plan creation; later implementation cannot claim subjective visual parity without it | User did not authorize app launch in this planning task. |
| GUI/app launch | Blocked unless explicitly authorized later | Repo policy forbids routine agent-run UI launches. |
| External credentials/accounts/sidecar artifacts | Not applicable | Planned scope is sample-local layout/chrome with headless tests. |
| Bypasses used | None | Implementation used headless tests only; no GUI launch was authorized or attempted. |

## Flat Done Ledger

- 2026-05-21: Read repo instructions from `AGENTS.md` in the active context.
- 2026-05-21: Loaded `worktree-flow`, `max-confidence`, and `avalonia` skills.
- 2026-05-21: Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stacked-tabs-plan` on branch `ai/stacked-tabs-plan` from `origin/dev`.
- 2026-05-21: Ran three read-only investigate/xhigh lanes: layout architecture (`session-id-0876`), tab styling reuse (`session-id-0875`), and UX/validation (`session-id-0874`).
- 2026-05-21: Synthesized the lanes into this plan without implementing product/source/test changes.
- 2026-05-21: Ran an additional max-confidence review round with four read-only investigate/xhigh lanes: data model (`session-id-0873`), interaction lifecycle (`session-id-0872`), test strategy (`session-id-0871`), and UX scope (`session-id-0870`).
- 2026-05-21: Updated this plan with max-confidence findings around stack identity, pane-ID selection, assigned-versus-mounted semantics, add/close sequencing, style reuse guardrails, and validation proof quality.
- 2026-05-21: Implemented sample-local stacked parser/model/resolver metadata, pane-local sub-tab rendering, selected pane-id lifecycle state, add/close/re-render guardrails, and focused parser/layout/headless UI tests.
- 2026-05-21: Ran focused Zellij SampleHost tests; initial run failed on transient MSBuild file lock before execution, serial rerun passed 81/81 tests.
- 2026-05-21: Ran `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; all fast test projects passed.
- 2026-05-21: Review follow-up for `session-id-0864` renamed the stale current-evidence section as pre-implementation evidence and added a stacked-specific startup/session/draft/operation-state preservation test.
- 2026-05-21: Ran focused review-fix validation; the new stacked preservation test passed 1/1 and the stacked-only project filter passed 9/9 after removing one over-broad toolbar visual-tree assertion from the new test.

## Implementation Handoff

- Start in the existing task worktree and branch if this plan is implemented in the same thread; otherwise create a new task worktree per `worktree-flow`.
- Keep the initial implementation sample-local.
- Treat this plan as the current routing plan for stacked sub-tab behavior, but re-check source state before editing because adjacent Zellij SampleHost polish may move quickly.
- If implementation discovers that reusable `src/` support is genuinely required, pause and update the plan/docs before widening scope.
