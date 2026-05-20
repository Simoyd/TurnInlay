# Workspace Detail Overflow Plan

Date: 2026-05-20

## Status

- Phase: implemented and validating focused session-menu workspace detail overflow fix.
- User request: long workspace paths in the session `⋮` flyout push the `Change workspace...` button off the right edge; investigate, make a plan with an xhigh agent, then use a general agent to implement.
- Xhigh investigation lane: `session-id-0972`.
- Current confidence: high for a small reusable-control constraint plus Zellij sample proof; no human-needed decision found.

## Current Evidence

- The one-line header implementation moved Zellij workspace detail content into the `OpenCodeControl` session flyout.
- The session flyout body is a fixed-width surface, but `ToolbarDetailContent` can measure wider than the body if its presenter/content is not constrained.
- Zellij supplies `ToolbarDetailContent` as a two-column grid: path text in a star column and `Change workspace...` in an auto column. That preserves the button only when the grid receives a finite width.
- The user screenshot shows a long WSL/UNC-style path occupying the Details row and pushing the `Change workspace...` button out of view.

## Scope

In scope:

- Constrain session-menu detail content so long workspace paths trim instead of widening the flyout or pushing the action button away.
- Keep `Change workspace...` visible/clickable in the session menu.
- Preserve reusable-control semantics: `ToolbarDetailContent` stays host-supplied content in a generic constrained details surface.
- Add/update focused control and Zellij tests for overflow containment.
- Update the control contract only if needed to clarify constrained session-menu details placement.

Out of scope:

- Runtime, sidecar, provider/account, archive/reopen, recovery, retention, destructive close/delete, or final Zellij parity behavior.
- Reworking the one-line header/menu architecture beyond the detail overflow bug.
- Adding public API for menu width or workspace behavior.
- Embedding workspace semantics in reusable `OpenCodeControl` code.

## Recommended Implementation Shape

1. Inspect current session flyout XAML and Zellij toolbar detail construction before editing.
2. Add a reusable-control constraint around `ToolbarDetailPresenter` inside the session menu:
   - `HorizontalAlignment="Stretch"`.
   - `ClipToBounds="True"`.
   - bind width/max-width to adjacent named session-menu resources rather than relying on an unconstrained presenter.
3. Prefer adjacent resources in `OpenCodeControl.Resources.axaml` such as session-menu width and content max width so width assumptions do not drift.
4. Keep Zellij's path/action grid sample-owned:
   - retain `ColumnDefinitions="*,Auto"`.
   - keep path `TextTrimming="CharacterEllipsis"`.
   - expose the full path via tooltip and/or automation help text on the path text.
   - keep `Change workspace...` visible in the auto column.
5. Avoid a horizontal scroll viewer; the target is one-line path ellipsis plus visible action.
6. Update docs only for the constrained details placement, not broader product claims.

## Acceptance Criteria

- A long workspace path in the session menu Details section trims within the available path column.
- `Change workspace...` remains visible and clickable inside the flyout.
- The session flyout does not widen beyond its intended width and does not introduce horizontal scrolling.
- Full workspace path remains available through tooltip/automation text.
- No public API, runtime behavior, or sample orchestration behavior changes.

## Validation Plan

- Focused control test proving long host `ToolbarDetailContent` is constrained inside the session menu body.
- Focused Zellij test opening the session menu with a long workspace path and asserting path/button bounds are contained in the menu/details area.
- Assertions for `TextTrimming.CharacterEllipsis`, full-path tooltip/help text, and visible `Change workspace...` button.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1` if product control layout is touched.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`.
- `git diff --check` and conflict-marker scan over edited files.
- Manual screenshot/operator acceptance is useful but not available in this agent lane unless supplied later.

## Flat Done Ledger

- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-workspace-detail-overflow` on branch `ai/workspace-detail-overflow` from `origin/dev`.
- [x] Ran xhigh read-only investigate lane `session-id-0972`.
- [x] Wrote this implementation plan.
- [x] Implemented constrained session-menu details layout and Zellij proof.
- [x] Ran focused and required validation.
- [x] Commit durable task-branch handoff.

## Planning Validation Evidence

- Superseded by implementation validation below because the user requested immediate implementation after planning.

## Implementation Validation Evidence

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SessionMenuConstrainsToolbarDetailContentToFlyoutWidth" -- RunConfiguration.MaxCpuCount=1`: passed after fixing the test's over-specific scroll-viewer ancestor assertion.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~PaneToolbarDetail" -- RunConfiguration.MaxCpuCount=1`: passed after fixing test usage of Avalonia's `IsEffectivelyVisible` property.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`: passed; only the controls test assembly contained matching tests, with 7 passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`: passed; Core 15, Runtime 244, Controls 197, DebugHost 20, and ZellijSampleHost 60 tests passed.
- `git diff --check`: passed for tracked diffs.
- `git diff --check --no-index /dev/null "plans/2026-05-20-workspace-detail-overflow-plan.md"`: passed for the untracked implementation plan file.
- Conflict-marker scan over `*.cs`, `*.axaml`, and `*.md` files using repository content search for `^(<<<<<<<|=======|>>>>>>>)`: passed.
- Coordinator final validation repeated the required route before commit: `dotnet build OpenCodeAvalonia.sln -m:1`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`, `git diff --check`, unresolved-conflict scan, and fallback conflict-marker scan all passed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Screenshot visual acceptance | Avoid claiming final visual feel from automated geometry tests only | User/operator screenshot or app smoke after implementation | The agent can run headless tests but cannot see the final target screenshot unless supplied | Use automated containment tests and report manual acceptance as not run | Not supplied | Open, non-blocking | Do not claim screenshot acceptance until manually verified. |
| Menu width choice | Avoid overfitting a new public sizing API | Human decision only if existing fixed-width flyout cannot contain usable details | Current evidence supports a local constraint with existing menu width | Use local named resources and no public API | Not requested | Clear default | Escalate only if implementation cannot preserve the button without a broader menu redesign. |
| Local task-branch commit | Repo default durable handoff expects a task-branch commit | Coordinator commit after implementation and validation | Implementation subagent was told not to commit; repo workflow still requires coordinator durable handoff | Coordinator will commit validated scoped task changes on the task branch | User requested implementation; no user no-commit instruction | Clear | Commit before final response. |
