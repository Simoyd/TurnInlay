# Vertical4 Fifth Pane Stack Plan

## Status

- Phase: implementation changes independently validated for local handoff
- Last updated: 2026-05-21
- Current confidence: high after four read-only max-confidence review lanes
- Supersession note: `plans/2026-05-21-zellij-layout-source-consistency-plan.md` is the current route for follow-up vertical3/vertical4 omitted split-direction consistency and source-fidelity work; this plan remains historical evidence for the earlier layout-text-only `vertical4` fix.
- Next action: use the source-consistency plan for follow-up work rather than extending this layout-text-only route.

## Goal

Make the Zellij SampleHost `vertical4` layout display the fifth user pane stacked vertically with the fourth pane instead of placing panes four and five side-by-side as separate horizontal columns.

## Scope

- Sample-local layout data under `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs`.
- Focused regression tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Implementation validation for the later code change.

## Out Of Scope

- Parser, layout engine, renderer, runtime, sidecar, reusable control, or `src/` contract changes unless implementation uncovers a real reusable defect.
- Broad Zellij parity, dynamic profile loading, floating layouts, archive/reopen, destructive retention, recovery, provider/account UX, final fork/select-turn parity, and WU11 validation.
- Agent-run GUI launch or manual visual smoke without explicit operator authorization.
- Fixing similar anonymous nested groups in other `vertical3`/`vertical4` pane-count variants unless the user separately promotes that scope.

## Authority Inputs

- User request: `vertical4` layout's fifth panel should be stacked vertically, not horizontally; make a max-confidence plan and do not implement.
- `AGENTS.md`: normal writes use a task worktree, dated plans need a flat ledger and `Manual Blocker And Bypass Ledger`, SampleHost layout polish stays sample-local unless a reusable gap is found.
- `plans/README.md`: Zellij sample layout work routes through current polish/local layout import records, and new current implementation plans should be indexed.
- `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md`: `vertical` means side-by-side columns; `horizontal` means stacked rows in this sample subset.
- Source evidence:
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs:96-112` defines `vertical4`; `ui exact_panes=7` contains a fourth child `pane { pane; pane; }`.
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs:29-37` defines the `ui` template with two chrome panes.
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutParser.cs:197-204` and `:305-308` normalize template variant pane counts by subtracting chrome panes, so `ui exact_panes=7` is the five-user-pane case.
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijLayoutEngine.cs:197` defaults nodes with no split direction to `Vertical`.
  - `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:978-1004` renders `Horizontal` as rows and `Vertical` as columns.

## Max-Confidence Review Lanes

| Lane | Task/session | Lens | Result |
| --- | --- | --- | --- |
| 1 | `session-id-0888` | Product/user outcome and sample scope | Defaulted to a narrow sample-local five-pane fix; no human decision needed. |
| 2 | `session-id-0887` | Parser/engine mechanics and hidden coupling | Confirmed target is `vertical4` `ui exact_panes=7`; use explicit horizontal split, not parser defaults or `stacked=true`. |
| 3 | `session-id-0886` | Validation and acceptance proof | Recommended focused `ArrangeSpecificLayout("vertical4", 5 panes)` proof plus later fast-suite validation. |
| 4 | `session-id-0885` | Repo workflow, docs, and handoff | Confirmed dated plan/index/ledger and local task-branch commit expectations for planning handoff. |

## Current Plan

1. In the later implementation task, edit only the `vertical4` five-user-pane variant in `ZellijSampleLayouts.LayoutText`.
2. Keep the root `split_direction="vertical"` so `vertical4` still produces four top-level columns for the five-pane case.
3. Change the fourth root child, currently an anonymous nested pair, so panes four and five have an explicit `split_direction="horizontal"`; this maps to top/bottom rows in the current renderer.
4. Do not use `stacked=true`; existing parser support treats unsupported pane properties as diagnostics/no-ops and this fix needs a deterministic rendered geometry.
5. Add a focused regression test using `ZellijLayoutParser.Parse(ZellijSampleLayouts.LayoutText)` and `ZellijLayoutEngine.ArrangeSpecificLayout(document, "vertical4", CreatePanes(5))` that asserts:
   - arrangement is not null;
   - no hidden panes;
   - five visible panes;
   - root split direction remains `Vertical`;
   - root has four children;
   - the fourth child split direction is `Horizontal`;
   - panes four and five are assigned under the fourth child.
6. Optionally add or extend a headless `MainWindow` test only if the layout-engine proof is not sufficient during implementation review; prefer the narrower engine test first.

## Defaults And Decisions Made

- The target is the five-user-pane case, not all `vertical4` variants.
- The fix belongs in sample-local layout data and matching tests.
- `split_direction="horizontal"` is the correct local mechanism for visual vertical stacking because the renderer maps horizontal split to rows.
- Manual screenshot acceptance is useful but not required for implementation readiness; report it as `not run` unless explicitly authorized.
- No docs beyond this plan and the plan index are expected for the later implementation unless behavior statements change.

## Synthesized Review Findings

- All lanes agreed the current wrong geometry is caused by the anonymous nested two-pane group inheriting/defaulting to `Vertical`, which renders as side-by-side columns.
- All lanes agreed the safe minimal correction is to make that nested group explicit `Horizontal` for the normalized five-user-pane variant.
- All lanes rejected parser/engine default changes as too broad and unnecessary.
- All lanes found no need to touch `src/`, runtime, sidecar, public contracts, or broader sample workflow.

## Human-Needed Decisions

- None.

## Gaps, Concerns, And Blockers

- No true blockers found.
- Residual uncertainty: subjective visual confirmation from the running Windows app remains manual/operator-owned unless the user explicitly authorizes that exact UI launch.

## Acceptance Criteria

- Selecting/rendering `vertical4` with five user panes produces four top-level columns, with the fourth and fifth panes stacked top/bottom inside the fourth column.
- No pane is hidden in the five-user-pane `vertical4` arrangement.
- Existing layout selection behavior and imported layout catalog order remain unchanged.
- No product/runtime/control contract surface changes are introduced.

## Validation Strategy

For the later implementation task:

1. Focused test: run the relevant Zellij SampleHost test project or exact tests that cover the new `vertical4` layout proof.
2. Normal fast validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
3. Static checks: `git diff --check` and conflict-marker scan.
4. Manual UI smoke: not run by default; only run if the user explicitly authorizes the exact GUI/app launch.

For this plan-only task:

- Product tests: not applicable because product/source implementation was not changed.
- Plan/docs validation: diff review, `git diff --check`, and conflict-marker scan.

## Implementation Handoff

- Start from this plan in a normal write task worktree.
- Do not broaden scope beyond the five-pane `vertical4` geometry unless implementation evidence shows the user-visible defect is elsewhere.
- Commit implementation changes on a task branch after validation per `worktree-flow`.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Loaded repo workflow skills | Done | Used `worktree-flow`, `max-confidence`, and Avalonia guidance before planning. |
| Created planning task worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-plan-vertical4-fifth-stack` on `ai/plan-vertical4-fifth-stack`. |
| Investigated target source/tests | Done | Read `ZellijSampleLayouts.cs`, parser/engine/render code, and existing Zellij tests. |
| Ran max-confidence review lanes | Done | Four read-only `investigate` lanes listed above. |
| Synthesized plan | Done | This artifact records defaults, evidence, acceptance criteria, validation, and handoff. |
| Implemented source/test fix | Done | Changed only the `vertical4` five-user-pane sample layout group and added focused engine regression coverage. |
| Recorded implementation-lane self-checks | Done | Implementation lane reported focused Zellij regression, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and `git diff --check` passed. |
| Recorded independent validation lane | Done | Validation lane reported focused regression passed, fast suite passed, `git diff --check` passed, conflict-marker scan passed, and only the three expected task files modified. |

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass/Decision | Notes |
| --- | --- | --- | --- |
| Manual visual UI smoke | Not run | User explicitly forbade GUI/sample-host launch in this lane. | Deterministic layout-engine coverage is the implementation proof. |
| Local task-branch commit | Pending in handoff lane | Final commit hash is reported in the handoff response after staging only the three expected task files. | No push, merge, rebase, amend, cleanup, or worktree deletion is authorized. |
| Provider credentials/sidecar/runtime proof | Not applicable | No bypass needed. | Sample-local layout data/test plan only. |
