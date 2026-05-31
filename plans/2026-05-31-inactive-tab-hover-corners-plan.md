# Inactive Workspace Tab Hover Corners Plan

## Scope
- Implement sample-local inactive top workspace-tab hover rounding only.
- Preserve inactive hover color, selected-tab colors/borders, and transparent inactive hover border/focus surfaces.
- Do not modify reusable `src/` code, launch GUI commands, stage, commit, push, merge, or clean up.

## Done Ledger
- Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-inactive-tab-hover-corners` on branch `ai/inactive-tab-hover-corners` from `origin/dev` at `358b32c`.
- Added a horizontal inactive workspace-tab hover style that sets only `CornerRadius=8,8,0,0`.
- Extended the existing hover-neutralization test to assert rounded top hover corners and transparent inactive shell border.
- Updated `plans/README.md` current routing for this scoped polish task.
- Focused hover test passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct"`.
- Full Zellij SampleHost test project passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj`.
- Repo fast suite passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with Core 16, LspBroker 13, Controls 261, ZellijSampleHost 163, DebugHost 25, and Runtime 399 tests passed.
- `git diff --check` passed.
- Conflict-marker scan passed: `rg -n "^(<<<<<<<|=======|>>>>>>>)" .`.

## Validation Plan
- Run focused `WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct` test.
- Run `git diff --check`.
- Run conflict-marker scan.
- Run full Zellij SampleHost tests if practical within time.

## Manual Blocker And Bypass Ledger
- Manual GUI smoke validation is out of scope and not run.
- No credentials, provider accounts, sidecar artifacts, external mutations, fallback behavior, or bypasses are required for this sample-local style/test change.
