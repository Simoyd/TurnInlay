# Control Header Top Gap Removal Plan

Date: 2026-05-18

## Status

- Phase: implementation lane changes applied; uncommitted for review/validation handoff per user request.
- User request: implement the existing plan-only top-gap removal in the assigned task worktree without unrelated visual polish.
- Current confidence: high after focused headless geometry tests proved the default no-header toolbar starts at `ChromeRoot` top while lower chrome spacing and visible-header spacing are preserved.

## User Request

Remove the blank vertical space inside each `OpenCodeControl` above the compact header/title row. In the provided screenshot, the pane/header content starts lower than the pane's top edge even after prior header and pane-density work.

This plan originally did not implement the change; the later implementation lane updated it with execution evidence.

## Pre-Implementation Evidence

This evidence was captured before the implementation lane changed the control XAML and tests; it is retained as historical rationale, not a description of the current worktree state.

- The screenshot shows empty space above the header row containing the status dot, title (`Planner - Planner`), runtime status chip, `Commands`, close `X`, and workspace detail row.
- At planning time, Zellij sample pane construction already overrode `OpenCodeControlChromePadding` to `1` in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs`, so the remaining top gap was unlikely to be ordinary sample pane padding.
- Before implementation, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` rendered the main control chrome as a five-row `Grid` named `ChromeRoot` with `RowDefinitions="Auto,Auto,*,Auto,Auto"` and `RowSpacing="{DynamicResource OpenCodeControlChromeRowSpacing}"`.
- Before implementation, `HeaderPresenter` was in `ChromeRoot` row `0` and normally hidden when `HeaderContent` was null.
- Before implementation, `ToolbarPanel` was in row `1`; with `OpenCodeControlChromeRowSpacing=8`, Avalonia grid spacing could still reserve space between the hidden row `0` and visible row `1`, which matched the screenshot's blank strip above the toolbar/header.
- Before implementation, existing compact-header tests asserted that hidden optional toolbar rows were not visible, but did not prove that the hidden `HeaderPresenter` row created no top chrome gap before the toolbar.

## Max-Confidence Review Synthesis

Four read-only investigate/xhigh review lanes were run before implementation:

- UX/accessibility and screenshot outcome lane: `session-id-1029`
- Reusable control architecture and product/sample boundary lane: `session-id-1028`
- Implementation feasibility and hidden coupling lane: `session-id-1027`
- Validation, proof quality, and handoff lane: `session-id-1026`

Synthesis:

- No human-needed decision is required before implementation. Default to a top-gap-only, reversible reusable-control fix.
- The strongest default is to group or otherwise structurally couple `HeaderPresenter` with `ToolbarPanel` so a hidden header cannot reserve a row gap before the toolbar, while preserving `OpenCodeControlChromeRowSpacing` for lower chrome separation.
- Do not make a Zellij SampleHost workaround first. The sample already uses real `OpenCodeControl` instances and overrides only `OpenCodeControlChromePadding` to `1`; the remaining gap is in product control chrome.
- Do not remove, rename, or globally zero `OpenCodeControlChromeRowSpacing` as the first move. That risks changing toolbar/transcript/error/composer spacing and hidden-row behavior below the header.
- Add geometry-based headless assertions when possible: with `HeaderContent == null`, `ToolbarPanel` should align to `ChromeRoot` top after intentional chrome padding; with `HeaderContent` supplied, it should still appear above the toolbar with intentional spacing.
- Treat "top of control chrome" as `ChromeRoot` top, not the absolute `OpenCodeControl` top: the Zellij sample's `1` DIP chrome padding, toolbar border, and toolbar padding remain intentional unless the user later promotes a stronger zero-chrome request.
- Final screenshot feel remains manual/operator evidence. Headless tests can prove the structural gap is gone, but cannot honestly claim the Windows screenshot is visually accepted.

## Scope

In scope:

- Remove the normal-state reserved space above `ToolbarPanel` when `OpenCodeControl.HeaderContent` is null.
- Preserve the existing public `HeaderContent`, `ToolbarContent`, `ToolbarDetailContent`, and `HeaderTitle` contracts.
- Keep Zellij SampleHost's per-pane `OpenCodeControlChromePadding=1` behavior and verify the screenshot path no longer has a top blank strip.
- Add or adjust focused tests for reusable control layout and, if useful, Zellij sample layout proof.

Out of scope:

- Do not broaden beyond the requested top-gap implementation.
- Do not remove `HeaderContent` support or change what hosts can put above the toolbar.
- Do not redesign transcript, composer, pane archive/reopen, retention, provider/account UI, recovery, final Zellij parity, or runtime/sidecar behavior.
- Do not globally change dense pane spacing or reusable control chrome padding unless implementation evidence shows that is a separate remaining defect and the user promotes it.

## Proposed Implementation Shape

1. Inspect `OpenCodeControl.axaml`, `OpenCodeControl.Resources.axaml`, and compact-header tests immediately before editing to confirm no newer branch already fixed the top-gap behavior.
2. Prefer a localized structural fix over setting `OpenCodeControlChromeRowSpacing` to `0`, because that resource also controls spacing between toolbar, transcript, error area, and composer rows.
3. Make `ChromeRoot` stop applying row spacing between a hidden optional header row and the visible toolbar. Safe candidate approaches, in preferred order:
   - Put `HeaderPresenter` and `ToolbarPanel` into one top chrome group, or otherwise remove the separate hidden header grid row, so hidden `HeaderContent` cannot reserve a pre-toolbar gap while lower `ChromeRoot` spacing remains intact.
   - Introduce a header-specific spacing resource or margin that is applied only when `HeaderPresenter` has visible content.
   - Replace the top-level `Grid.RowSpacing` with explicit margins/spacers on the visible lower sections only if the localized top-group fix cannot preserve the intended layout; this is a fallback because it is broader and can affect lower chrome rhythm.
4. Preserve the existing visual separation between toolbar, transcript, error card area, and composer after removing only the top blank gap.
5. Keep Zellij-specific layout changes out of the implementation unless visual proof shows the remaining gap is sample-owned rather than reusable-control-owned.
6. Update or add focused control tests that prove:
   - `HeaderPresenter` remains hidden and contentless by default.
   - `ToolbarPanel` is the first visible chrome row when `HeaderContent` is null.
   - No 8 DIP spacing resource or row gap is applied above `ToolbarPanel` in the default control state.
   - Supplying `HeaderContent` still displays it above the toolbar with intentional spacing.
7. If the test surface can measure stable layout positions under Avalonia headless, assert the toolbar's top position relative to the root chrome/padding. If stable position assertions are brittle, assert visual tree structure plus row-spacing/resource placement so the hidden row cannot reserve the old gap.
8. Update Zellij SampleHost tests only if they can cheaply guard the screenshot path: sample panes should keep `OpenCodeControlChromePadding=1`, contain no sample pane wrapper, and show the toolbar as the first visible content inside the pane control.

## Acceptance Criteria

- In the normal Zellij pane state, there is no blank strip above the `OpenCodeControl` toolbar/header beyond the intentional `1` DIP pane chrome padding and border stroke.
- `ToolbarPanel` visually starts at the top of the control chrome when `HeaderContent` is null.
- Hosts that set `HeaderContent` still see that content above the toolbar; only the hidden/default case loses the reserved gap.
- Existing compact header rows, workspace detail row, `Commands`, close `X`, status chip, and title behavior remain unchanged.
- No runtime, sidecar, provider/account, archive/recovery, or final-Zellij-parity claims change.

## Validation Plan For Future Implementation

- Focused reusable control tests around compact header/top-gap behavior, for example the existing `HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows` test plus new assertions or a new targeted test.
- If Zellij sample test coverage is touched, run focused `OpenCodeAvalonia.ZellijSampleHost.Tests` tests for pane density/header placement.
- Because the likely implementation touches product control XAML/resources, run:
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`
- Use the timeout guidance in `docs/playbooks/test-selection.md`; current guidance supports longer timeouts such as `600000ms` for the fast suite and control-rich-surface risk group.
- If implementation changes lower row spacing, `TranscriptScrollViewer`, composer row geometry, or any layout beyond the local header/toolbar grouping, also run the matching transcript/scroll or exact affected layout tests.
- Run docs/code hygiene checks:
  - `git diff --check`
  - conflict-marker scan over edited files.
- Manual screenshot/operator acceptance should confirm the visible blank top strip is gone on the target Windows run path.

## Flat Done Ledger

- [x] Read repo workflow authority and loaded `worktree-flow` before write work.
- [x] Created planning-only task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-control-header-gap-plan` on branch `ai/control-header-gap-plan` from `origin/dev`.
- [x] Inspected current Zellij pane chrome override, reusable control chrome/top rows, and compact-header test coverage.
- [x] Wrote this Markdown plan without implementation changes.
- [x] Ran four read-only investigate/xhigh max-confidence review lanes.
- [x] Updated the plan with synthesized review defaults, lane identifiers, and stronger validation handoff notes.
- [x] Implement the top-gap removal by grouping the optional `HeaderPresenter` and normal `ToolbarPanel` into one top chrome stack while preserving lower `OpenCodeControlChromeRowSpacing`.
- [x] Add/update focused tests for the hidden-header top-gap behavior and visible-header spacing behavior.
- [x] Run implementation validation available in this lane.
- [x] Resolve latest `origin/dev` merge conflict in `plans/README.md` for push closeout while preserving remote plan routes and this plan route.
- [x] Rerun post-merge validation after integrating latest `origin/dev`.
- [ ] Capture manual screenshot-level acceptance if requested/available.

## Planning Validation Evidence

- Passed: `git diff --check` returned no whitespace errors after the max-confidence synthesis update.
- Passed: anchored conflict-marker scan over Markdown under `plans/` returned no files after the max-confidence synthesis update.
- Reviewed: `git status --short`, `git diff --stat`, and `git diff` showed only this plan update for the max-confidence pass.
- Product build/tests: not applicable for this planning-only Markdown update; no product code, public contract, build/test file, runtime behavior, sidecar expectation, or CI workflow changed.

## Implementation Validation Evidence

- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows|FullyQualifiedName~HeaderContentDisplaysAboveToolbarWithIntentionalChromeSpacing" -- RunConfiguration.MaxCpuCount=1` passed 2/2 focused header layout tests.
- Failed then superseded: `dotnet build "OpenCodeAvalonia.sln"` failed in the DebugHost sidecar ensure step because parallel sidecar initialization reported `fatal: Unable to find current revision in submodule path 'upstream/opencode'`.
- Passed: `dotnet build "OpenCodeAvalonia.sln" -m:1` passed after the sidecar/submodule state was initialized by the first build attempt.
- Passed: `git diff --check` returned no whitespace errors after the implementation and plan update.
- Passed: anchored conflict-marker scan over edited `.axaml`, `.cs`, and `.md` files returned no files after the implementation and plan update.
- Passed: handoff validation reran the focused header layout test command and passed 2/2 tests.
- Passed: handoff validation reran `dotnet build "OpenCodeAvalonia.sln" -m:1` successfully.
- Passed: handoff validation ran `dotnet test "OpenCodeAvalonia.sln" --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`; the matching controls tests passed 7/7, with other assemblies reporting no matching tests.
- Passed: handoff validation ran `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`; all matching non-slow tests passed.
- Passed: handoff validation reran `git diff --check`, changed-file conflict-marker scan, and `git diff --name-only --diff-filter=U`; no whitespace errors, conflict markers, or unresolved conflict files were found.
- Push closeout integration: initial `git push origin HEAD:dev` was rejected as non-fast-forward because `origin/dev` had advanced; latest `origin/dev` was merged into this task branch.
- Conflict resolution: `plans/README.md` had a mechanical routing-row conflict. Resolution preserved remote workspace-management, workspace-header-card, and prompt-actions responsive layout plan routes and this task's control header top-gap route.
- Passed post-merge: focused header layout tests reran with `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows|FullyQualifiedName~HeaderContentDisplaysAboveToolbarWithIntentionalChromeSpacing" -- RunConfiguration.MaxCpuCount=1` and passed 2/2.
- Passed post-merge: `dotnet build OpenCodeAvalonia.sln -m:1` completed with 0 warnings and 0 errors.
- Passed post-merge: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1` passed the matching controls tests 7/7, with other assemblies reporting no matching tests.
- Passed post-merge: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1` passed all matching non-slow tests: 494 total across assemblies.
- Passed post-merge: `git diff --check` and `git diff --name-only --diff-filter=U` found no whitespace errors or unresolved conflict files.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation scope transition | User initially requested planning only | User approval or later implementation request | This task could not infer implementation approval before the user supplied it | Wrote the plan first, then implemented only after the later `implement` request | User said `implement` | Cleared | No action. |
| Screenshot-level visual acceptance | Avoid claiming the visible top strip is gone from structural code/tests alone | Windows/sample-host screenshot or operator visual acceptance after implementation | Headless tests can prove structure, not final screenshot feel | Plan requires manual screenshot/operator confirmation for visual acceptance | Not yet supplied for this specific gap | Open, non-blocking for implementation | Report manual acceptance as not run unless supplied. |
| Product-wide spacing tradeoff | Avoid accidentally collapsing toolbar/transcript/composer separation while removing only the top gap | Product decision only if the minimal structural fix cannot preserve lower chrome spacing | Current evidence points to a narrow hidden-header spacing bug | Prefer structural/top-only fix; do not set all chrome row spacing to zero as the first move | Not requested | Clear for default route | Escalate only if implementation cannot isolate the top gap. |
