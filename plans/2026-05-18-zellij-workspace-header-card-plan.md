# Zellij Workspace Header Card Plan

## Status

- Phase: post-origin-dev-merge-validation-passed
- Last updated: 2026-05-18
- Current confidence: high
- Next action: complete the authorized merge/push closeout to `origin/dev`; request a manual Windows visual checkpoint only if subjective screenshot-level visual acceptance is required.

## Goal

Make the Zellij SampleHost workspace corner controls part of the same workspace card as the workspace buttons. The separate corner-controls card should become a compact header area inside the active workspace header/card so the UI does not spend extra space on margins/gaps between controls and workspace buttons.

## Scope

- Sample-local Zellij shell layout polish under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Focused headless tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` for shared containment, top/left placement, and preserved behavior.
- Update stale automation/container names only where the old separate-card shape would become misleading.

## Out Of Scope

- Product control/runtime changes under `src/` unless implementation uncovers a real reusable gap.
- New sample orchestration layers or shared sample framework.
- Archive/reopen, destructive delete/kill/retention, persistence/recovery, provider/account UI, final fork/select-turn parity, or WU11 validation.
- Manual Windows screenshot acceptance during this implementation lane unless the coordinator explicitly requests it.

## Authority Inputs

- User request: the separate corner card should be part of the same card the workspaces are on; use all available space; no extra card margins; do not implement.
- Implementation prompt: implement the planned sample-local workspace-header card consolidation in the existing task worktree without commit, push, merge, cleanup, protected-root edits, or `src/` changes unless a real reusable gap is found.
- `AGENTS.md`: Zellij visual/layout polish is sample-local; use task worktrees and active plans for nontrivial/multi-agent work.
- `docs/architecture/current-state.md`: Zellij SampleHost is sample-owned, non-authoritative, and currently open for bounded visual/layout polish.
- `plans/README.md`: dated plans need a flat ledger and `Manual Blocker And Bypass Ledger`.
- Max-confidence lanes: `session-id-1033`, `session-id-1032`, `session-id-1031`, `session-id-1030`.

## Current Plan

1. Replace the separate bordered `BuildWorkspaceControls()` card with an unbordered compact controls row/panel.
2. Build one active workspace header/card container that owns both the controls row and `_tabButtons`.
3. In top mode, place the single card across the top row, spanning both columns; controls lead the workspace buttons inside the card, and the pane grid stays below spanning both columns.
4. In left mode, place the single card in the left rail spanning both rows; controls appear as the small header above the vertical workspace list, and the pane grid occupies the right column spanning both rows.
5. Preserve all existing button/selector behavior: placement toggle, `+ Pane`, layout selector, active `WS`, per-workspace `WS`, workspace editor flow, and pane state during placement toggles.
6. Update tests that currently assert the old separate `Fixed workspace bar controls`, `Top workspace tabs`, and `Left workspace list` structure so they prove the controls and workspace buttons share one visible card/container.

## Defaults And Decisions Made

- Apply the user's "same card" requirement to both top-header and left-rail modes.
- Keep the change in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` and matching tests only.
- Do not duplicate controls for each orientation; keep one authoritative controls cluster to avoid double event wiring or state drift.
- Keep root `RowSpacing`/`ColumnSpacing` only as the gap between the combined workspace card and pane area, not between controls and workspace buttons.
- Prefer minimal internal spacing inside the shared card rather than matching the old external card gap.
- No `docs/architecture/current-state.md` change is expected if the implementation remains this visual/layout polish only.

## Synthesized Review Findings

- The current shell creates separate root-grid children for controls and workspace headers with `RowSpacing`/`ColumnSpacing = 10`, which causes the visible card gap the user called out.
- The current controls are a standalone bordered card named `Fixed workspace bar controls`.
- The current workspace headers are separate bordered top/left hosts, and placement logic moves only `_tabButtons` between those hosts.
- Existing Zellij SampleHost tests already cover this area and should be updated from old-card assertions to shared-card assertions.
- Automated headless tests can prove containment, grid placement, orientation, and preserved command behavior; subjective final visual density still benefits from user/operator screenshot review.

## Human-Needed Decisions

- None for implementation. Exact pixel density is safely defaultable to compact internal spacing and can be refined after visual review.

## Gaps, Concerns, And Blockers

- No engineering blocker found.
- Manual screenshot acceptance is not available in this automated implementation lane and should not be claimed unless a later user/operator checkpoint explicitly accepts it.

## Acceptance Criteria

- Top mode shows one workspace/header card, not a separate controls card beside the workspace buttons.
- Left mode shows one left-rail workspace/header card, with the controls as the small header above the workspace buttons.
- There is no external root-grid margin/gap between corner controls and workspace buttons in either orientation.
- Controls and workspace buttons share the same visible card background, border, corner radius, and padding.
- Pane grid placement and available space remain correct in top and left modes.
- Existing behaviors remain intact: placement toggle, `+ Pane`, layout selector, active workspace editor, per-workspace editor, and pane state preservation.

## Validation Strategy

- During implementation, run focused tests around `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome` and `WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState` after updating them for the new shared-card shape.
- Run behavior-focused Zellij tests covering layout selector and `+ Pane` auto-start if touched by reparenting.
- Run the full `OpenCodeAvalonia.ZellijSampleHost.Tests` project.
- Before commit for code work, run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- No slow `Risk=` group is expected unless implementation touches `src/` product controls/runtime or other shared infrastructure.
- Manual Windows screenshot/smoke was not run and is out of scope for this automated handoff; do not claim subjective visual acceptance from the automated evidence.

## Final Validation Evidence

- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState"` passed 2/2 tests.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed 45/45 tests.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed 474/474 tests.
- passed: `git diff --check`.
- passed after integrating latest `origin/dev`: focused Zellij header tests passed 2/2, full `OpenCodeAvalonia.ZellijSampleHost.Tests` passed 45/45, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed 474/474.
- not applicable: slow `Risk=` tests, because the implementation touched only sample/test/plan files and no `src/` product or shared area.
- not run: manual Windows screenshot/smoke; this handoff makes no subjective visual-acceptance claim.

## Implementation Handoff

- Start in task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-workspace-header-card-plan` on branch `ai/workspace-header-card-plan`, or create a new implementation worktree if this planning branch has already been finalized/closed.
- Likely files: `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`, and this plan if implementation evidence/ledger changes.
- Preserve sample-local scope and avoid creating reusable product abstractions unless a real `src/` gap is proven.
- Local implementation commit: `7158c7196d61b94c317347c14ddf50f2ebc4f557` (`Consolidate Zellij workspace header card`).
- Post-implementation status before this plan correction was clean on `ai/workspace-header-card-plan`.
- Final local handoff evidence correction commit: `89bee878fed872f84415661ae5f141bbbdc27ab4` (`Record Zellij header card handoff`).
- During authorized push closeout, latest `origin/dev` was merged into the task branch; conflicts in `plans/README.md` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` were resolved by preserving both the remote pane-density route/assertions and this task's workspace-header-card route/assertions.

## Lifecycle Ledger

- 2026-05-18: Created planning worktree from `origin/dev` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-workspace-header-card-plan` on `ai/workspace-header-card-plan`.
- 2026-05-18: Ran four read-only max-confidence investigate lanes covering UX/scope, Avalonia feasibility, validation, and workflow/docs.
- 2026-05-18: Synthesized lanes into this implementation handoff plan.
- 2026-05-18: Applied sample-local implementation in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`: one `Workspace header card` now owns the compact controls and workspace buttons in top and left placements.
- 2026-05-18: Updated focused Zellij SampleHost tests in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` to assert shared card containment, grid placement, and preserved toggle behavior.
- 2026-05-18: Validation passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState"` passed 2/2 tests.
- 2026-05-18: Validation passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed 45/45 tests.
- 2026-05-18: Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed 474/474 tests.
- 2026-05-18: Validation passed: `git diff --check`.
- 2026-05-18: Slow `Risk=` tests were not applicable because no `src/` product/shared area was touched.
- 2026-05-18: Manual Windows screenshot/smoke was not run and remains out of scope for this automated handoff; no subjective visual-acceptance claim is made.
- 2026-05-18: Local implementation handoff committed as `7158c7196d61b94c317347c14ddf50f2ebc4f557` (`Consolidate Zellij workspace header card`); post-commit status was clean before this plan correction.
- 2026-05-18: Local handoff evidence correction committed as `89bee878fed872f84415661ae5f141bbbdc27ab4` (`Record Zellij header card handoff`).
- 2026-05-18: Authorized push closeout found `origin/dev` had advanced with Zellij pane-density work; merged `origin/dev` into the task branch and resolved conflicts by retaining both the pane-density routing/assertions and workspace-header-card routing/assertions.
- 2026-05-18: Post-merge validation passed: focused Zellij header tests 2/2, full `OpenCodeAvalonia.ZellijSampleHost.Tests` 45/45, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` 474/474, and `git diff --check`.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
