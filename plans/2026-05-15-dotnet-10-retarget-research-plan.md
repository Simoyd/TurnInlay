# .NET 10 Retarget Research And Implementation Plan

## Scope
- Mode: implementation in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-dotnet10` on branch `ai/dotnet10`.
- User decision: Option A, `.NET 10` minimum baseline only. Remove active `.NET 8` target frameworks completely; do not multi-target.
- Preserve custom-sidecar-only/current-RID sidecar policy. This migration does not add official sidecars, ambient sidecars, dynamic negotiation, multi-RID publication, or fake sidecar behavior.
- Do not push, merge, rebase, reset, clean, or commit from this implementation lane; coordinator will review and commit.

## Research Summary
- Launch scripts are TFM-neutral because `run.bat` and `debug.bat` invoke `dotnet run --project ...` without hard-coded `net8.0` output paths.
- The sidecar ensure script derives app-local placement from `$(TargetDir)`, so the target framework migration naturally moves Debug build app-local sidecar copies under `bin/<Configuration>/net10.0/runtimes/<rid>/native` without changing sidecar product policy.
- The active stale runtime-proof path was `docs/playbooks/test-selection.md`, which still referenced `bin/Debug/net8.0` for `Risk=RuntimeSidecar` asset roots.

## Implementation Ledger
| Status | Item | Evidence |
| --- | --- | --- |
| Done | Retarget product projects to `net10.0` | `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, and `src/OpenCodeAvalonia.Runtime` project files now use `net10.0`. |
| Done | Retarget sample projects to `net10.0` | `samples/OpenCodeAvalonia.DebugHost` and `samples/OpenCodeAvalonia.ZellijSampleHost` project files now use `net10.0`. |
| Done | Retarget test projects to `net10.0` | All five `tests/OpenCodeAvalonia.*.Tests` project files now use `net10.0`. |
| Done | Update test infrastructure for `.NET 10` | `Microsoft.NET.Test.Sdk` was updated from `17.6.0` to `18.0.0` in test projects; xUnit, xUnit runner, coverlet, and Avalonia packages were left unchanged unless validation proves a need. |
| Done | Update CI SDK setup | `.github/workflows/ci.yml` now installs `10.0.x`. |
| Done | Update active docs/current truth | README, current-state, compatibility/versioning, release-readiness, and test-selection now describe the `.NET 10`-only baseline and `net10.0` sidecar proof path. Active docs/project/CI scans no longer find stale `net8.0`, `.NET 8`, `NET 8`, `8.0.x`, or `net8` references. |
| Done | Preserve sidecar policy | No resolver, runtime sidecar policy, launcher behavior, or sidecar identity changes were made. |
| Done | Validation | Restore, Release build, fast tests after rerun, product pack/package inspection, `git diff --check`, and conflict-marker scan completed with results below. |
| Blocked by user instruction | Local task-branch commit | User explicitly instructed this implementation lane not to commit; coordinator will review and commit. |

## Validation Results
| Command | Status | Evidence |
| --- | --- | --- |
| `dotnet --info` | passed | SDK `10.0.107`, runtime `10.0.7`, no `global.json`. |
| Active project/docs/CI stale TFM scan | passed | `grep` scans found no active `net8.0`, `.NET 8`, `NET 8`, `8.0.x`, or `net8` references under `src`, `samples`, `tests`, `docs`, or `.github/workflows`. Historical dated plans still retain historical evidence and were intentionally not rewritten. |
| `dotnet restore OpenCodeAvalonia.sln` | passed | All product, sample, and test projects restored successfully for `net10.0`. |
| `dotnet build OpenCodeAvalonia.sln --configuration Release --no-restore -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Build succeeded with 0 warnings and 0 errors; outputs were under `bin/Release/net10.0`. |
| Initial `dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` | failed | First run had two failures: `OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments` timed out waiting for streaming text, and `OpenCodeControlTests.TranscriptMessageGroupsProjectOrderedChildBlocksWithoutFlatteningMessages` hit an `Avalonia.Headless.HeadlessUnitTestSession.Dispose` `NullReferenceException`. |
| Exact failed test reruns | passed | Both exact failed tests passed when rerun by fully qualified name. |
| Final `dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Core 15, DebugHost 20, ZellijSampleHost 27, Runtime 216, Controls 170 passed; 0 failed, 0 skipped. |
| `dotnet pack OpenCodeAvalonia.sln --configuration Release --no-build --output artifacts/packages` | passed | Product packages and symbol packages were created for Core, Runtime, and Controls. |
| Product package content inspection | passed | Zip entry inspection showed each `.nupkg` contains `lib/net10.0/...` only for product assemblies; no other `lib/<tfm>` group was present. `unzip` and `pwsh` were unavailable, so inspection used Python's standard `zipfile` module. |
| `git diff --check` | passed | No whitespace errors reported. |
| Conflict marker scan | passed | `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'` returned no matches. |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| No local commit from implementation lane | Durable task-branch handoff normally expects a local commit | Coordinator review/commit | User explicitly instructed this lane not to commit | Leave uncommitted work in assigned task worktree for coordinator | Confirmed by current user prompt | Open until coordinator commits | Coordinator reviews diff, validation, and commits if accepted |
