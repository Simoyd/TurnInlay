# Left Inactive Workspace Tab Hover Corners Plan

## Scope
- Implement sample-local inactive left workspace-tab hover rounding only.
- Match selected vertical tab left-side shape while preserving inactive hover color and transparent inactive borders.
- Do not modify reusable `src/` code, selected tab colors/borders, inactive hover color, Avalonia DevTools setup, GUI launch routes, staging, commit, push, merge, or cleanup.

## Done Ledger
- Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-left-hover-corners` on branch `ai/left-hover-corners` from `origin/dev` at `c1eea59`.
- Identified the minimal selector as `Border.zellijWorkspaceTab.zellijWorkspaceTabInactive.zellijWorkspaceVerticalTab:pointerover` setting only `CornerRadius=8,0,0,8`.
- Extended the existing workspace hover test to cover left-rail inactive hover radius, preserved inactive hover background, and transparent inactive/select presenter borders.
- Pre-recovery validation on stale task `HEAD` had unrelated individual/full-suite failures in `WorkspaceButtonFollowsRecordedUserMessagesNotSessionCreation` and `PaneToolbarDetailLongWorkspacePathStaysInsideSessionMenu`.
- Recovery fetched `origin`, path-stashed the four scoped files, fast-forwarded `ai/left-hover-corners` from `c1eea59` to `origin/dev` at `a0ee7a0`, and reapplied the stash without conflicts.
- After updating to current `origin/dev`, the two unrelated tests still reproduced individually as test-side async render/control hydration races.
- Added a narrow test-only wait fix in those two tests: wait for `CurrentWorkspaceButton`, default startup/render hydration, and flyout detail visual attachment before assertions/measurement.
- Previously failing individual test passed after recovery: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceButtonFollowsRecordedUserMessagesNotSessionCreation"`.
- Previously failing individual test passed after recovery: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.PaneToolbarDetailLongWorkspacePathStaysInsideSessionMenu"`.
- Focused hover test passed after recovery: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct"`.
- Full Zellij SampleHost test project passed after recovery: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj` with 164 tests passed.
- Full repo fast suite passed after recovery: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `git diff --check` passed after recovery.
- Conflict-marker scan passed after recovery: no matches for `^(<<<<<<<|=======|>>>>>>>)`.

## Validation Plan
- Run focused `WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct` test.
- Run `git diff --check`.
- Run conflict-marker scan.
- Run full Zellij SampleHost tests if practical within time.
- Run full repo fast suite if full Zellij SampleHost tests pass and time permits.

## Manual Blocker And Bypass Ledger
- Manual GUI smoke validation is out of scope and not run.
- No credentials, provider accounts, sidecar artifacts, external mutations, fallback behavior, or bypasses are required for this sample-local style/test change.
