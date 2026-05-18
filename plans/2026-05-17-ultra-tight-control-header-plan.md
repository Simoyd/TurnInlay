# Ultra-Tight Control Header Plan

Date: 2026-05-17

## Scope

Plan the first implementation slice for making the `OpenCodeControl` top header materially shorter and less rounded, starting with the header shown in the Zellij SampleHost screenshot.

User request summary:

- Focus only on the top control header first.
- Make the normal header exactly two text lines: title/status/actions on the first line, workspace/path controls on the second line.
- Make the header as vertically narrow as practical: text-console density, almost no margin, and UI chrome acting as text backplates rather than spacious panels.
- Start reducing the current rounded-card look in the header; the rest of the control can be handled later.

## Current Evidence

- The reusable control header is rendered in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` as a padded panel with `CornerRadius="16"` and a multi-row toolbar grid.
- Header spacing is driven by resources in `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`, including `OpenCodeControlChromePadding`, `OpenCodeControlToolbarPadding`, `OpenCodeControlToolbarRowSpacing`, `OpenCodeControlChipPadding`, and button padding resources.
- The screenshot's second line, including the workspace path and `WS` affordance, is supplied by `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` through `OpenCodeControl.ToolbarDetailContent`.
- Existing Zellij header/workspace work already removed the duplicate sample outer header and routed pane title/path/close through the reusable control toolbar, so this pass should compact that single header rather than reintroduce sample-only chrome.
- Max-confidence review additionally found that broad resources and styles such as `OpenCodeControlGhostButtonPadding`, global `Button.ghost`, and `OpenCodeControlToolbarInlineGap` are reused outside the header and should not be globally shrunk for this task.
- Max-confidence review found two sample-owned fixed-size risks that must be handled explicitly during implementation: `samples/OpenCodeAvalonia.ZellijSampleHost/HoldToCloseButton.cs` hard-codes a roughly 30 px close target, and the current workspace detail row uses a horizontal `StackPanel` plus fixed path `MaxWidth`, which can fight narrow-row truncation.

## Product Boundary

- Treat this as reusable `OpenCodeControl` header/chrome density work with matching Zellij sample proof, because the visible header belongs to the product control and hosts will inherit its density.
- Keep Zellij-specific workspace text and `WS` behavior sample-owned.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or a shared sample shell engine.
- Do not change runtime sidecar behavior, provider/account behavior, archive/reopen, retention, recovery, or final Zellij parity claims.
- Do not redesign the transcript, composer, full control corner system, or broader sample layout in this slice unless a directly adjacent style dependency blocks the tight header.

## Target Visual Contract

Normal started-pane header state should render as two tight rows:

1. **Title row:** small status dot, `HeaderTitle`, compact runtime status chip, `Commands`, and host toolbar content such as close `X`.
2. **Detail row:** workspace/path text plus the compact pane `WS` affordance when available.

Density goals:

- Header outer padding should be near text padding, not card padding.
- Vertical row spacing should be `0` or the smallest value that prevents glyph clipping.
- Header controls should not carry default button/chip padding that makes the row taller than text.
- Header corner radius should be small and console-like, not pill/card-like.
- Text should remain readable and keyboard/pointer targets should remain usable, but this slice intentionally favors maximum density over spacious touch UI.

Conditional rows for active tool chips, child sessions, or task progress may still appear below the two normal rows when those features are visible. They should not reserve vertical space when hidden, and they should be reviewed for follow-up compaction separately.

## Max-Confidence Review Synthesis

Read-only investigate/xhigh review lanes were run before implementation:

- UX density/accessibility lane: `session-id-1065`
- Reusable control architecture lane: `session-id-1064`
- Implementation feasibility/coupling lane: `session-id-1063`
- Validation/testability lane: `session-id-1062`

Synthesis:

- No human-needed decision is required before implementation. Exact compact pixel values can be chosen conservatively by the implementer, then judged by manual visual acceptance.
- No true pre-implementation blocker was found.
- The two-line target means the normal started/idle header only. Active tool chips, child-session navigation, and task-progress rows may still add rows when visible, but they must reserve no visible vertical space while hidden.
- Prefer header-specific compact resources/classes and localized layout changes. Do not globally shrink reusable button/chip resources that affect transcript, composer, command palette, external-open, or other non-header UI.
- Treat `OpenCodeControlChromePadding` as whole-control inset, not header-only. Leave it alone or change it minimally unless rendered proof shows it materially blocks the requested header tightness.
- Use structure as well as numeric shrinkage: set normal toolbar row spacing to zero or apply spacing only on visible optional rows; split normal rows from optional rows if hidden `Auto` rows still create gaps.
- Compact the Zellij sample's `HoldToCloseButton` and pane `WS` affordance explicitly; otherwise fixed-size sample controls can keep the reusable header tall.
- Prefer a constrained `Grid` with `*,Auto` columns for the Zellij workspace/path detail row so long paths truncate while `WS` remains visible.
- Preserve readable text, automation names, keyboard reachability, and non-hover-required actions even while favoring desktop-console density over spacious touch targets.

## Proposed Implementation Shape

1. Inspect the current `OpenCodeControl.axaml` header grid, style resources, control tests, and Zellij tests that assert toolbar content placement.
2. Add header-specific compact resources or style classes rather than globally shrinking unrelated transcript/composer controls by accident.
3. Reduce the header panel padding, row spacing, chip padding, status-dot size, and header corner radius to the smallest values that do not clip text in normal font metrics.
4. Compact header-local `Commands`, close `X`, and `WS` buttons with a header-only style/class so they sit on the text baseline with minimal vertical padding.
5. Compact or parameterize the sample-owned `HoldToCloseButton` size for pane toolbar use so the close affordance does not force a tall first row.
6. Ensure `ToolbarDetailContent` is presented as the second text line with no extra wrapper margin. In the Zellij sample, replace the path/`WS` `StackPanel` with a constrained `Grid` if needed, reduce spacing/button padding, and keep the path one-line/ellipsized.
7. Preserve current bindings, automation names, keyboard access, `ToolbarContent`, `ToolbarDetailContent`, and `HeaderTitle` contracts.
8. Add or update focused tests that prove the compact header still renders title/status/commands/toolbar detail content and that hidden optional rows do not occupy visible header space. Use layout-height assertions only where Avalonia headless measurement is stable; otherwise assert resource/style values and visual tree shape.
9. Run a Windows/manual screenshot smoke for subjective density acceptance when available. Automated tests can prove structure and regressions, but the requested visual tightness needs operator acceptance before calling the visual layout accepted.

## Acceptance Criteria

- The normal Zellij pane header has only two text-bearing rows before transcript content: title/status/actions and workspace/path/`WS`.
- The header panel no longer looks like a tall rounded card; radius and padding are visibly reduced.
- Buttons and chips in the header use compact, text-height chrome instead of spacious default control padding.
- Workspace path still truncates safely and the `WS` affordance remains available only under existing empty-session rules.
- `Commands`, pane close `X`, title, status text, and automation names remain functional.
- No product/runtime behavior changes are introduced.

## First Slice Implementation Notes

- Implemented the normal reusable-control header as a compact `StackPanel` row stack instead of a five-row toolbar `Grid`, so hidden optional activity/child/task rows do not reserve grid row spacing in the normal state.
- Preserved `HeaderContent` as a separate optional public host row above the normal toolbar. It is hidden when null and remains outside the two-line normal Zellij target when supplied.
- Kept broad/shared button and inline-gap resources intact where they are reused outside the header, and added header-specific compact resources/classes for the title row, status chip, status dot, toolbar radius, and header actions.
- Added title and status text trimming in the reusable control, and changed the Zellij sample workspace detail content from a fixed-width horizontal `StackPanel` to a constrained `Grid` with a stretch/ellipsized path column and compact `WS` action column.
- Compacted the sample-owned `HoldToCloseButton` to a 22 px header action and scaled its rendered progress radius/strokes to that smaller size.
- Follow-up independent-review fix localized the compact task-progress stack gap to the header-only resource `OpenCodeControlHeaderTaskProgressGap` and gave the transcript diagnostics popup its own `OpenCodeControlDiagnosticsContentGap`, preserving the old non-header 6 px diagnostics spacing.
- No runtime sidecar, provider/account, archive/recovery, sample orchestration, or final-Zellij-parity behavior was changed.

## Validation Plan

- Focused control tests for header/toolbar visual tree and relevant style/resource behavior.
- Focused Zellij SampleHost tests for workspace detail row/`WS` placement after compaction.
- Add or update assertions for compact header resources/classes, title/detail row shape, hidden optional-row non-reservation, long-path/narrow-width truncation, and automation-name preservation.
- Run the matching control-rich-surface risk group or exact slow test after product control XAML/resource changes when available under `docs/playbooks/test-selection.md`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` if product control XAML/resources change, because host-facing control layout is shared surface.
- `git diff --check` and anchored conflict-marker scan over edited files.
- Manual visual/operator acceptance from a current screenshot/run is required before marking visual density accepted.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-tight-header-plan` on branch `ai/tight-header-plan` was created from `origin/dev`. |
| Capture requested visual target | Complete | This plan records the two-line, text-console-density header target from the screenshot request. |
| Inspect current header ownership | Complete | Current evidence identifies reusable `OpenCodeControl` header chrome plus Zellij-owned `ToolbarDetailContent` for workspace path/`WS`. |
| Define implementation route | Complete | `Proposed Implementation Shape` lists the intended product-control and sample-proof sequence. |
| Run max-confidence review lanes | Complete | Four read-only investigate/xhigh lanes reviewed UX density, reusable-control architecture, implementation coupling, and validation/testability. |
| Synthesize max-confidence findings | Complete | `Max-Confidence Review Synthesis` records material defaults, no human-needed pre-implementation decision, and no true pre-implementation blocker. |
| Validate docs-only plan update | Complete | Validation evidence below records whitespace, conflict-marker, status, and diff review for this plan-only change. |
| Commit task branch | Complete | This task-branch commit records the plan and routing update; final response reports the commit hash. |
| Implement first compact-header slice | Complete | Reusable control header/resources/styles/code-behind were updated under `src/OpenCodeAvalonia.Controls`; Zellij sample toolbar detail and close affordance were updated under `samples/OpenCodeAvalonia.ZellijSampleHost`. |
| Add focused structure/resource/sample tests | Complete | Added compact header assertions in `OpenCodeControlTests.BaselineLayout.cs` and Zellij toolbar detail/close compaction assertions in `ZellijSampleHostTests.cs`. |
| Run focused and risk validation for first slice | Complete | Final automated validation after the resource-split fix passed; earlier intermittent Avalonia headless teardown failures remain documented below. |
| Capture manual visual acceptance status | Complete | Manual/operator screenshot acceptance remains not run/blocked for this agent and is still open below. |
| Apply independent review spacing fix | Complete | Header task progress now uses a header-only compact gap, while diagnostics popup content uses its own restored 6 px gap; focused affected control tests passed. |
| Record final validation lane results | Complete | Coordinator validation after the resource-split fix is recorded below, including passing focused/risk/fast-suite checks, unavailable `rg`, passing `git grep` fallback, and manual visual acceptance not run. |

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over Markdown returned no files. The documented `rg` command was unavailable in this environment, so the repository content-search tool was used for the same pattern.
- Reviewed: `git status --short` showed only `plans/README.md` and this new plan file.
- Reviewed: `git diff --stat` showed the tracked `plans/README.md` routing update; the new untracked plan file was separately read/reviewed before commit.
- Passed: follow-up `git diff --check` returned no whitespace errors after max-confidence synthesis updates.
- Passed: follow-up anchored conflict-marker scan over Markdown returned no files after max-confidence synthesis updates.
- Reviewed: follow-up `git status --short` and `git diff --stat` showed only the plan synthesis update.
- Product build/tests: not applicable; this is a docs-only planning update with no product code, public contract, build/test file, runtime behavior, sidecar expectation, or CI workflow change.

First implementation slice validation evidence from 2026-05-18:

- Failed then passed: first parallel focused test batch hit an MSBuild/Avalonia file lock on `src/OpenCodeAvalonia.Controls/obj/Debug/net10.0/OpenCodeAvalonia.Controls.pdb`; serial rerun of `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows"` passed with 1/1 tests.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"` passed with 1/1 tests.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed the matching Controls risk group with 7/7 tests; other projects reported no matching tests for that filter.
- Failed with passing exact rerun: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed in `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.TranscriptMessageActionsRenderCopyOnlyBesideMessages` during `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` with `NullReferenceException`; exact rerun with `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptMessageActionsRenderCopyOnlyBesideMessages"` passed with 1/1 tests.
- Failed with passing exact rerun: second `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed in `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState` during `Avalonia.Headless.HeadlessUnitTestSession.Dispose()` with `NullReferenceException`; exact rerun with `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState"` passed with 1/1 tests.
- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over edited C#, AXAML, and Markdown files returned no files.
- Not run / blocked: manual screenshot or operator visual-density acceptance was not available in this agent run, so subjective visual acceptance is not claimed.

Follow-up independent-review spacing fix from 2026-05-18:

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows|FullyQualifiedName~TranscriptDiagnosticsUseRailHoverPopup"` passed with 2/2 tests.

Final coordinator validation after the resource-split fix from 2026-05-18:

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows|FullyQualifiedName~TranscriptDiagnosticsUseRailHoverPopup"` passed with 2/2 tests.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"` passed with 1/1 tests.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1` passed the matching Controls risk group with 7/7 tests.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1` passed with 470/470 tests across test projects.
- Passed: `git diff --check` returned no whitespace errors.
- Passed: `test -z "$(git diff --name-only --diff-filter=U)"` found no unresolved merge-conflict files.
- Failed due to unavailable tool only: the planned `rg` conflict-marker scan could not run because `rg` was not installed (`rg: command not found`).
- Passed fallback: `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .` found no conflict markers.
- Not run: manual visual/operator acceptance was not performed, so subjective visual acceptance is still not claimed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact final visual density acceptance | Avoid claiming subjective screenshot-driven polish complete from structural tests alone | User/operator screenshot or manual smoke after implementation | Automated headless tests cannot guarantee the visual feel is "tight as heck" on the target Windows render path | Implement smallest safe compact header, provide before/after screenshot or run instructions, and record user/operator acceptance separately | User requested the visual direction but has not accepted an implementation screenshot yet | Open; final automated validation passed, but no screenshot/operator proof was available | Handoff must report manual visual acceptance as blocked/not run until supplied. |
| Optional activity rows above transcript | Preserve feature behavior while making the normal header two lines | Product decision only if active tool/child/task rows must also be forced into two lines | Current request focuses on the shown header state; optional rows can legitimately add visible rows when active | Define normal idle/started pane as the two-line target and leave active conditional row compaction as follow-up unless directly adjacent | Not yet asked; plan narrows this slice | Open, non-blocking | Implementation should not remove activity/child/task rows just to satisfy the normal-state screenshot. |
