# Zellij Workspace Icon Catalog Update Plan

Date: 2026-05-31
Status: Implementation and validation evidence recorded for an uncommitted task worktree lane.

## Requested Outcome

Replace the Zellij SampleHost workspace icon picker domain from phase/task-oriented icons to a larger project/workspace-kind catalog, without migration or legacy alias remapping.

## Scope Boundaries

- Scope is sample-local: `samples/OpenCodeAvalonia.ZellijSampleHost`, matching `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`, and durable docs/plan evidence.
- Do not change reusable `src/` contracts/runtime/control code unless a real reusable gap is discovered.
- Do not add an icon browser, custom asset picker, emoji picker, package dependency, SVG renderer, color-coded icons, or migration aliases.
- Do not launch the GUI/sample app; manual UI validation remains operator-owned.
- Local commit, push, merge, and cleanup are out of scope for this lane.

## Implementation Notes

- The existing `ZellijWorkspaceIconCatalog.NormalizeIconId(...)` behavior remains the authority: only ids present in the new visible catalog are accepted; every missing, null, empty, or unknown id returns `default`.
- Old removed ids such as `branch`, `database`, `server`, `bug`, `book`, `beaker`, `rocket`, `shield`, and `sparkles` are not mapped to new ids. Persisted old ids fall through the existing unknown-id path and become `default`.
- The catalog keeps `default` as the null-geometry/no-icon choice and uses Bootstrap Icons path data for the visible project/workspace-kind choices already covered by `NOTICE`.

## Validation Plan

- Run focused Zellij SampleHost tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "WorkspaceIcon|WorkspaceTabShellContextMenuCanOpenFromBlankTabAreaAndKeyboard"`.
- Run the full Zellij SampleHost test project if the focused tests pass.
- Run `git diff --check` and a conflict-marker scan over edited files.
- Do not run `dotnet run`, `run-windows.cmd`, `debug-windows.cmd`, or other GUI/sample launch commands.

## Validation Evidence

- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "WorkspaceIcon|WorkspaceTabShellContextMenuCanOpenFromBlankTabAreaAndKeyboard"` passed: 2 passed, 0 failed, 0 skipped.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` passed: 164 passed, 0 failed, 0 skipped.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed across Core 16, LspBroker 13, Runtime 399, Controls 262, Zellij SampleHost 164, and DebugHost 25 tests.
- `git diff --check` passed with no output.
- Conflict-marker scan over edited C# and Markdown files passed with no matches.
- Manual GUI/sample app launch was not run because it is explicitly out of scope for this lane.

## Flat Done Ledger

- [x] Read `AGENTS.md`, loaded `worktree-flow`, and created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-workspace-icon-catalog` on branch `ai/zellij-workspace-icon-catalog`.
- [x] Inspected the prior Zellij tab/icon plan, current icon catalog, workspace menu rendering, shell-state icon persistence, focused tests, current-state docs, and Bootstrap Icons notice.
- [x] Replaced the visible catalog with the requested project/workspace-kind ids and labels while preserving default-on-unknown normalization.
- [x] Updated tests for new visible label order, project-kind accessibility wording, persistence, and old removed id fallback without quarantine.
- [x] Updated current-state and plan routing docs for the larger workspace-kind icon submenu and stale context-menu wording.
- [x] Ran focused Zellij SampleHost tests, full Zellij SampleHost tests, and the repo fast suite successfully.
- [x] Ran final diff/whitespace/conflict checks.
- [x] Reviewed final diff and reported lane state without committing.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Manual visual acceptance | Final subjective icon metaphor fit and visual quality in the running SampleHost | Operator manual UI/screenshot review | This lane is explicitly forbidden from launching the GUI/sample app | Headless tests cover menu/order/persistence/fallback; visual review remains manual | User explicitly forbade GUI launch | Pending/not run | Coordinator/operator can run manual UI review later if desired. |
| Legacy icon migration | Persisted old task/phase ids could be converted to new concept ids | None; user explicitly rejected migration | Not applicable | Unknown/old ids fall back to `default` through existing normalization | Explicitly confirmed by user | Resolved | Keep no alias/remapping behavior. |
| Runtime/sidecar proof | None for this sample-local icon catalog change | None | Not applicable | No bypass | Not needed | Not applicable | No action. |
