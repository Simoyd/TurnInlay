# Compact Approval Review UX

## Scope

Implement compact approval/question decision review for `OpenCodeControl` without public API expansion: current pending approval/question stays inline in the composer, prior resolved decisions move to the existing session menu, and the composer shows only a compact hint when prior decisions exist during a pending interaction.

## Done Ledger

- [x] Read `AGENTS.md` and loaded required workflow/Avalonia guidance.
- [x] Created exclusive task worktree from fetched `origin/dev`.
- [x] Stop inserting pending approval/question rows into decision review history.
- [x] Replace composer decision-review stack with compact pending-only hint.
- [x] Add recent resolved decisions to the existing session menu.
- [x] Update focused control tests for inline pending context and menu-only history.
- [x] Update current control documentation for the changed internal UX contract.
- [x] Run focused validation and the fast suite, or record exact blockers/failures.
- [x] Commit the task branch as durable handoff.

## Validation

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~DecisionReview"`: passed, 3 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `git diff --check`: passed.
- Exact conflict-marker scan: passed.

## Manual Blocker And Bypass Ledger

- No manual blockers identified.
- GUI/sample app launch is out of scope and will not be run by this agent.
- DevTools migration guidance was loaded, but global-tool/package migration steps are intentionally not applied because they mutate outside the assigned task scope and are unrelated to the requested control UX.
