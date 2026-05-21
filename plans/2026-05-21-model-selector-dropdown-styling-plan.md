# 2026-05-21 Model Selector Dropdown Styling Plan

## Status
Completed; ready for local task-branch commit

## Why This Plan Exists
The composer model selector needs its opened picker/dropdown chrome to visually match the normal OpenCodeControl dropdown styling instead of using a separate hard-coded flyout surface.

## Authority Inputs
- `AGENTS.md`
- `worktree-flow` skill
- `avalonia` skill
- User screenshots and request from 2026-05-21
- Read-only xhigh investigation lanes:
  - `session-id-0859`: selector style/source comparison
  - `session-id-0858`: dropdown behavior/resource comparison

## Implementation Scope
- Keep the existing `Button` + attached `Flyout` run target selector behavior.
- Replace hard-coded run-target flyout styling with the same normal dropdown resource palette used by `ComboBox`.
- Add narrow reusable resource tokens only where they reduce hard-coded styling in the touched selector surface.
- Preserve public control/runtime contracts and existing selector behavior.

## Out Of Scope
- Replacing the run-target flyout with a different control architecture.
- Provider/account UI, recent/favorite/search model selector parity, and upstream dialog parity.
- Manual GUI smoke validation unless explicitly authorized by the operator.

## Done Ledger
- [x] status: done | owner: @build | scope: workflow | deliverable: protected-root verified and task worktree created from `origin/dev` | verification: `git rev-parse --show-toplevel && git branch --show-current && git status --short` | blocker: none
- [x] status: done | owner: read-only investigate lane | scope: selector style source | deliverable: identified `RunTargetButton` as `Button` + `Flyout` with hard-coded picker chrome | verification: lane report `session-id-0859` | blocker: none
- [x] status: done | owner: read-only investigate lane | scope: dropdown behavior/resources | deliverable: confirmed no public API change is needed; align internal XAML/resources | verification: lane report `session-id-0858` | blocker: none
- [x] status: done | owner: @build | scope: `src/OpenCodeAvalonia.Controls` | deliverable: model/run-target picker chrome matches normal dropdown palette | verification: focused selector tests and fast suite passed | blocker: none
- [x] status: done | owner: @build | scope: validation | deliverable: focused selector tests, solution build, and fast suite completed | verification: commands listed below | blocker: none
- [x] status: done | owner: @build | scope: handoff readiness | deliverable: task changes reviewed for local branch commit | verification: git status/diff review before commit | blocker: none

## Manual Blocker And Bypass Ledger
- Manual UI validation: not run by default because repo policy forbids agent-launched GUI/app smoke without explicit authorization; source/build/test validation will be used, with visual confirmation left to the operator.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`

## Validation Results
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~RunTargetFlyoutUsesCommittedTargetAndNoOpsOnOpenClose"` passed: 2 tests.
- `dotnet build OpenCodeAvalonia.sln` first failed during parallel sidecar ensure/submodule initialization, then a parallel retry failed on an `OpenCodeAvalonia.Controls.pdb` file lock. `dotnet build OpenCodeAvalonia.sln -m:1` passed after the sidecar was initialized.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` parallel runs exposed existing flaky failures that passed on exact rerun; `dotnet test OpenCodeAvalonia.sln -m:1 --no-build --filter "Speed!=Slow"` passed all fast tests: Core 15, Runtime 317, Controls 220, DebugHost 22, ZellijSampleHost 83.

## Residual Risks
- Avalonia popup internals may still require manual visual confirmation for exact pixel parity; this pass targets the visible flyout resource mismatch shown in the screenshots.
