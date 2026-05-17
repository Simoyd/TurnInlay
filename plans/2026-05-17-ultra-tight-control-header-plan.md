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

## Proposed Implementation Shape

1. Inspect the current `OpenCodeControl.axaml` header grid, style resources, control tests, and Zellij tests that assert toolbar content placement.
2. Add header-specific compact resources or style classes rather than globally shrinking unrelated transcript/composer controls by accident.
3. Reduce the header panel padding, row spacing, chip padding, status-dot size, and header corner radius to the smallest values that do not clip text in normal font metrics.
4. Compact header-local `Commands`, close `X`, and `WS` buttons with a header-only style/class so they sit on the text baseline with minimal vertical padding.
5. Ensure `ToolbarDetailContent` is presented as the second text line with no extra wrapper margin. In the Zellij sample, reduce `StackPanel.Spacing`, button padding, and path line vertical chrome for the workspace path/`WS` row.
6. Preserve current bindings, automation names, keyboard access, `ToolbarContent`, `ToolbarDetailContent`, and `HeaderTitle` contracts.
7. Add or update focused tests that prove the compact header still renders title/status/commands/toolbar detail content and that hidden optional rows do not occupy visible header space. Use layout-height assertions only where Avalonia headless measurement is stable; otherwise assert resource/style values and visual tree shape.
8. Run a Windows/manual screenshot smoke for subjective density acceptance when available. Automated tests can prove structure and regressions, but the requested visual tightness needs operator acceptance before calling the visual layout accepted.

## Acceptance Criteria

- The normal Zellij pane header has only two text-bearing rows before transcript content: title/status/actions and workspace/path/`WS`.
- The header panel no longer looks like a tall rounded card; radius and padding are visibly reduced.
- Buttons and chips in the header use compact, text-height chrome instead of spacious default control padding.
- Workspace path still truncates safely and the `WS` affordance remains available only under existing empty-session rules.
- `Commands`, pane close `X`, title, status text, and automation names remain functional.
- No product/runtime behavior changes are introduced.

## Validation Plan

- Focused control tests for header/toolbar visual tree and relevant style/resource behavior.
- Focused Zellij SampleHost tests for workspace detail row/`WS` placement after compaction.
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
| Validate docs-only plan update | Complete | Validation evidence below records whitespace, conflict-marker, status, and diff review for this plan-only change. |
| Commit task branch | Complete | This task-branch commit records the plan and routing update; final response reports the commit hash. |

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over Markdown returned no files. The documented `rg` command was unavailable in this environment, so the repository content-search tool was used for the same pattern.
- Reviewed: `git status --short` showed only `plans/README.md` and this new plan file.
- Reviewed: `git diff --stat` showed the tracked `plans/README.md` routing update; the new untracked plan file was separately read/reviewed before commit.
- Product build/tests: not applicable; this is a docs-only planning update with no product code, public contract, build/test file, runtime behavior, sidecar expectation, or CI workflow change.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact final visual density acceptance | Avoid claiming subjective screenshot-driven polish complete from structural tests alone | User/operator screenshot or manual smoke after implementation | Automated headless tests cannot guarantee the visual feel is "tight as heck" on the target Windows render path | Implement smallest safe compact header, provide before/after screenshot or run instructions, and record user/operator acceptance separately | User requested the visual direction but has not accepted an implementation screenshot yet | Open, non-blocking for planning | Implementation handoff must report manual visual acceptance as blocked/not run unless supplied. |
| Optional activity rows above transcript | Preserve feature behavior while making the normal header two lines | Product decision only if active tool/child/task rows must also be forced into two lines | Current request focuses on the shown header state; optional rows can legitimately add visible rows when active | Define normal idle/started pane as the two-line target and leave active conditional row compaction as follow-up unless directly adjacent | Not yet asked; plan narrows this slice | Open, non-blocking | Implementation should not remove activity/child/task rows just to satisfy the normal-state screenshot. |
