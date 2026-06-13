# Child Operator Global Fanout Plan

## Status

- Phase: implementation and validation complete for coordinator review; uncommitted per lane instruction
- Last updated: 2026-06-12
- Current confidence: high for the targeted managed global-event fanout fix based on focused and fast-suite validation
- Next action: coordinator/review lane should inspect, then commit locally if accepted; no push, merge-to-dev, cleanup, GUI launch, or local task-branch commit was performed in this lane

## Goal

Parent sessions must receive same-directory child permission/question global events for currently safe foreground child tasks so the existing parent-routed pending approval/question runtime/control path can surface them.

## Scope

- Managed shared-sidecar global event delivery only.
- Include child `permission.*` and `question.*` events in the same-directory child fanout candidate set.
- Focused runtime tests for parent-routed child permission/question delivery and fail-closed unbound/cross-workspace behavior.

## Out Of Scope

- Relaxing active safe child-task routing/fail-closed checks.
- Making monitor/subagent panes actionable.
- Zellij UI affordance or layout changes.
- GUI/app launch validation.
- Push, merge-to-dev, worktree cleanup, or local task-branch commit in this lane.

## Done Ledger

- [x] Read `AGENTS.md` and loaded/followed `worktree-flow` before write work.
- [x] Created exclusive task worktree from fetched `origin/dev` on `ai/child-operator-fanout`.
- [x] Inspected current global hub fanout and runtime child operator safety routing.
- [x] Updated global hub same-directory child fanout candidates to include operator events.
- [x] Added focused managed shared-sidecar regression tests.
- [x] Ran targeted validation.
- [x] Ran repo fast non-slow validation.
- [x] Recorded validation result and final state.

## Validation Ledger

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.SharedGlobalChildOperatorFanoutReachesSameDirectorySafeParentOnly" -m:1` — passed, 2/2 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` — passed, 1438/1438 tests across listed projects.
- `git diff --check` — passed.

## Manual Blocker And Bypass Ledger

- None currently. GUI/app launch validation is out of scope and will not be run.
