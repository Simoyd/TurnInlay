# 2026-05-15 .NET 10 Retarget Research And Implementation Plan

## Purpose

Capture the read-only research on whether OpenCodeAvalonia should move from `net8.0` to `net10.0`, the user's selected `.NET 10`-only decision, the implementation-lane results, the coordinator merge commit, and the final post-merge validation status.

The immediate user context was a Windows manual smoke failure before implementation: `run-windows.cmd` successfully built the custom Windows sidecar, but the launched SampleHost displayed a framework prompt because the app then targeted `net8.0` and the Windows machine did not have the .NET 8 runtime installed. The user stated that a prior agent was expected to use the newest LTS supported by Avalonia and asked for xhigh-agent research before changing the target framework.

## Current Decision And Scope

- Mode: implementation/conflict resolution in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-dotnet10` on branch `ai/dotnet10`.
- User decision: Option A, `.NET 10` minimum baseline only. Remove active `.NET 8` target frameworks completely; do not multi-target.
- Preserve custom-sidecar-only/current-RID sidecar policy. This migration does not add official sidecars, ambient sidecars, dynamic negotiation, multi-RID publication, or fake sidecar behavior.
- Preserve local `dev` setup-phase content, including WSL launcher/docs history, rather than replacing it with the abbreviated task-branch plan.
- Coordinator created merge commit `d5c788f` (`Merge local dev setup into .NET 10 task`) on `ai/dotnet10` after accepting the conflict-resolution work.
- Do not push, merge to `origin/dev`, rebase, reset, clean, create branches, or create worktrees from this plan-update lane. This plan update is the final local handoff record for the coordinator-owned task-branch commit; the coordinator final response records the resulting commit hash.

## Research Snapshot Before Implementation

- Product projects previously single-targeted `net8.0`.
- Samples previously single-targeted `net8.0`.
- Tests previously single-targeted `net8.0`.
- CI previously installed .NET `8.0.x`.
- No `global.json` was reported by the research lanes, so SDK selection was operator-machine dependent.
- Sidecar/RID source paths appeared mostly TFM-neutral, but docs included `net8.0` output paths.
- Product assemblies are packable, so changing product TFMs changes downstream host compatibility.
- Windows launchers are intended to run from the WSL checkout through `\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia`.

## Read-Only Research Lanes

All lanes were read-only. No lane mutated files, fetched, restored, built, tested, initialized submodules, staged, committed, pushed, or cleaned state.

| Lane | Task/session | Scope | Synthesis |
| --- | --- | --- | --- |
| Avalonia/package/UI/runtime compatibility | `session-id-1091` | Avalonia/.NET framework support, package compatibility, UI/runtime compatibility | No material Avalonia or sidecar source blocker found. CI is pinned to .NET 8. Product package compatibility and old test SDKs are the main risks. NuGet metadata for pinned Avalonia packages was reported as having `net10.0` groups. |
| Repo/test/CI/build impact | `session-id-1090` | Project files, test infra, CI, build validation | CI `.github/workflows/ci.yml` installs only `8.0.x`. All projects hard-code `net8.0`; there is no central TFM. Test SDK/xUnit package versions are old relative to .NET 10. Docs hardcode sidecar output under `net8.0`. |
| Consumer/package/runtime/deployment impact | `session-id-1089` | Reusable library compatibility, host requirements, Windows Desktop runtime requirements, sidecar launcher behavior | No Windows Desktop SDK blocker found because samples are Avalonia `Microsoft.NET.Sdk` `WinExe`, not WPF/WinForms WindowsDesktop SDK projects. Single-retargeting packable libraries to `net10.0` would force host consumers to .NET 10+. Sidecar launchers appear TFM-neutral. |
| Multi-platform risk | `session-id-1088` | Linux/WSL, Windows, macOS, headless tests, RID artifacts, docs/operator commands | No material RID/sidecar source blocker found. Main risks remain product consumer compatibility, CI SDK pinning, old test infra, and docs paths. Retargeting does not change the repo's current-RID-only sidecar support stance. |

## Consolidated Recommendation

There is no known Avalonia or sidecar source-code reason that forbids `net10.0`.

The material decision is package compatibility:

1. **Single-retarget product packages to `net10.0`** only if the project intentionally drops `net8.0`/`net9.0` host compatibility and makes .NET 10 the minimum supported consumer runtime.
2. **Prefer product multi-targeting (`net8.0;net10.0`)** if the reusable control/runtime/contracts foundation should remain usable from existing `net8.0` host apps while adding explicit .NET 10 support.
3. **Samples/tests can be moved to `net10.0`** if the repo's active development/smoke environment should use newest LTS while preserving product packages on `net8.0` through multi-targeting.

The user selected Option A after research: implement a deliberate `net10.0` minimum baseline and remove active `.NET 8` support rather than multi-targeting.

## Implementation Ledger

| Status | Item | Evidence |
| --- | --- | --- |
| Done | User selected Option A | Current user direction is `.NET 10` only: remove active `.NET 8` completely and do not multi-target. |
| Done | Retarget product projects to `net10.0` | `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, and `src/OpenCodeAvalonia.Runtime` project files now use `net10.0`. |
| Done | Retarget sample projects to `net10.0` | `samples/OpenCodeAvalonia.DebugHost` and `samples/OpenCodeAvalonia.ZellijSampleHost` project files now use `net10.0`. |
| Done | Retarget test projects to `net10.0` | All five `tests/OpenCodeAvalonia.*.Tests` project files now use `net10.0`. |
| Done | Update test infrastructure for `.NET 10` | `Microsoft.NET.Test.Sdk` was updated from `17.6.0` to `18.0.0` in test projects; xUnit, xUnit runner, coverlet, and Avalonia packages were left unchanged because validation did not prove a need. |
| Done | Update CI SDK setup | `.github/workflows/ci.yml` now installs `10.0.x`. |
| Done | Update active docs/current truth | README, current-state, compatibility/versioning, release-readiness, and test-selection now describe the `.NET 10`-only baseline and `net10.0` sidecar proof path. Active docs/project/CI scans in the implementation lane no longer found stale `net8.0`, `.NET 8`, `NET 8`, `8.0.x`, or `net8` references outside historical evidence. |
| Done | Preserve sidecar policy | No resolver, runtime sidecar policy, launcher behavior, or sidecar identity changes were made. |
| Done | Preserve local `dev` setup history during conflict resolution | This plan keeps the detailed research and WSL launcher/setup context from local `dev`; `docs/playbooks/test-selection.md` keeps the app-local and Windows-from-WSL artifact guidance while updating the default TFM path to `net10.0`. |
| Done | Resolve merge conflicts | Conflicts in `docs/playbooks/test-selection.md` and this plan were resolved without changing sidecar policy or reintroducing active `.NET 8` support. |
| Done | Coordinator merge commit | Coordinator created merge commit `d5c788f` (`Merge local dev setup into .NET 10 task`) after accepting the conflict-resolution result. |
| Done | Final local handoff record | This plan update records the completed merge commit and final post-merge validation as the final local handoff record for `ai/dotnet10`; the coordinator final response records the resulting task-branch commit hash. No push, merge-to-`origin/dev`, cleanup, rebase, reset, or branch/worktree creation is claimed here. |

## Validation Results

| Command | Status | Evidence |
| --- | --- | --- |
| `dotnet --info` | passed | Implementation lane recorded SDK `10.0.107`, runtime `10.0.7`, no `global.json`. |
| Active project/docs/CI stale TFM scan | passed | Implementation lane scans found no active `net8.0`, `.NET 8`, `NET 8`, `8.0.x`, or `net8` references under `src`, `samples`, `tests`, `docs`, or `.github/workflows`; historical dated plans intentionally retained historical evidence. |
| `dotnet restore OpenCodeAvalonia.sln` | passed | Implementation lane restored all product, sample, and test projects successfully for `net10.0`. |
| `dotnet build OpenCodeAvalonia.sln --configuration Release --no-restore -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Implementation lane Release build succeeded with 0 warnings and 0 errors; outputs were under `bin/Release/net10.0`. |
| Initial `dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` | failed | Implementation lane first run had two failures: `OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments` timed out waiting for streaming text, and `OpenCodeControlTests.TranscriptMessageGroupsProjectOrderedChildBlocksWithoutFlatteningMessages` hit an `Avalonia.Headless.HeadlessUnitTestSession.Dispose` `NullReferenceException`. |
| Exact failed test reruns | passed | Implementation lane reran both exact failed tests by fully qualified name and both passed. |
| Final `dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Implementation lane recorded Core 15, DebugHost 20, ZellijSampleHost 27, Runtime 216, Controls 170 passed; 0 failed, 0 skipped. |
| `dotnet pack OpenCodeAvalonia.sln --configuration Release --no-build --output artifacts/packages` | passed | Implementation lane created product packages and symbol packages for Core, Runtime, and Controls. |
| Product package content inspection | passed | Implementation lane zip entry inspection showed each `.nupkg` contains `lib/net10.0/...` only for product assemblies; no other `lib/<tfm>` group was present. `unzip` and `pwsh` were unavailable, so inspection used Python's standard `zipfile` module. |
| Conflict-resolution `git diff --check` | passed | No whitespace errors reported after resolving conflicts. |
| Conflict-resolution marker scan | passed | `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'` returned no matches after resolving conflicts. |
| Conflict-resolution `git status --short` | passed | Final status showed the two conflict paths staged as resolved and no `UU`/`AA` entries. |
| Coordinator pre-validation `git status --short` after merge commit `d5c788f` | passed | Status was clean before final post-merge validation. |
| Coordinator post-merge `dotnet --info` | passed | SDK `10.0.107`, runtime `10.0.7`, and no `global.json`. |
| Coordinator post-merge active TFM scans | passed | Active scans under `src`, `samples`, `tests`, `docs`, and `.github` found no active `net8.0`, `.NET 8`, `NET 8`, or `8.0.x` matches. |
| Coordinator post-merge `dotnet restore OpenCodeAvalonia.sln` | passed | Restore succeeded after merge commit `d5c788f`. |
| Coordinator post-merge `dotnet build OpenCodeAvalonia.sln --configuration Release --no-restore -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Release build succeeded with 0 warnings and 0 errors after merge commit `d5c788f`. |
| Coordinator post-merge `dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Fast tests passed after merge commit `d5c788f`: Core 15, DebugHost 20, ZellijSampleHost 27, Runtime 216, Controls 170. |
| Coordinator post-merge `dotnet pack OpenCodeAvalonia.sln --configuration Release --no-build --output artifacts/packages -p:OpenCodeAvaloniaEnsureDevSidecar=false` | passed | Pack succeeded after merge commit `d5c788f`. |
| Coordinator post-merge product package content inspection | passed | Python `zipfile` inspection of product `.nupkg` files showed Core, Runtime, and Controls contain `lib/net10.0` only. |
| Coordinator post-merge `git diff --check` | passed | No whitespace errors reported after merge commit `d5c788f`. |
| Coordinator post-merge conflict-marker scan | passed | No conflict markers were found after merge commit `d5c788f`. |
| Coordinator final post-validation `git status --short` | passed | Final status was clean after post-merge validation. |
| Windows launcher smoke after retarget | not run | `run-windows.cmd` and `debug-windows.cmd` were not rerun from Windows after the retarget. |
| Live `Risk=RuntimeSidecar` validation after retarget | not run | Live runtime sidecar tests were not rerun after the retarget; this is not required unless making a runtime sidecar claim. |

## Research Findings And Implementation Follow-Through

### Project Target Frameworks

Research lanes reported all projects previously hard-coded `net8.0`. The implementation lane kept the boring project-conventional shape and retargeted each project directly to `net10.0` instead of adding broad central-TFM infrastructure.

Likely product projects:

- `src/OpenCodeAvalonia.Core/OpenCodeAvalonia.Core.csproj`
- `src/OpenCodeAvalonia.Runtime/OpenCodeAvalonia.Runtime.csproj`
- `src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj`

Likely sample projects:

- `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj`
- `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`

Likely test projects:

- `tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj`
- `tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj`
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj`

Future TFM centralization remains a possible cleanup, not part of this migration.

### CI / Workflow Tooling

CI was updated for the `.NET 10`-only baseline:

- `.github/workflows/ci.yml`
  - Research reported the previous `dotnet-version: 8.0.x`.
  - Implementation lane changed active CI SDK setup to `10.0.x`.
  - Restore/build/test/pack validation was recorded above.

Consider adding `global.json` only if the repo wants deterministic local SDK selection. This is a policy/tooling decision; do not add it casually if the repo intentionally avoids SDK pinning.

### Test Infrastructure Packages

Research lanes flagged old test infrastructure as a risk, not a proven blocker:

- `Microsoft.NET.Test.Sdk` reported as `17.6.0`
- `xunit` / `xunit.runner.visualstudio` reported as `2.4.x`
- `coverlet.collector` reported as `6.0.0`

Implementation lane inspected package versions and updated only `Microsoft.NET.Test.Sdk` to `18.0.0`; xUnit, xUnit runner, coverlet, and Avalonia package versions were left unchanged because validation did not prove a need.

### Avalonia Packages

Current pinned Avalonia packages were reported as:

- `Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent` / `Avalonia.Headless` around `12.0.1`
- `Avalonia.Controls.ItemsRepeater` around `12.0.0`

Research reported NuGet metadata for these pinned Avalonia packages declares `net10.0` groups. Implementation lane verified via restore/build rather than relying only on metadata.

### Docs With Historical Hard-Coded TFM Paths

At minimum update:

- `docs/playbooks/test-selection.md`
  - Research reported the old hard-coded DebugHost runtime artifact path.
  - Conflict resolution preserves local `dev` app-local and Windows-from-WSL artifact guidance while making the active default DebugHost proof path `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/<rid>/native`.

Implementation lane searched active docs for stale target-framework/runtime guidance and updated current references. Historical dated plans may still mention previous target frameworks as evidence. The research lanes had identified these likely docs to inspect:

- `README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/repo-map.md`
- `docs/playbooks/test-selection.md`
- `docs/playbooks/debughost-diagnostics.md`
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- sample READMEs under `samples/`
- active plans if they present current validation paths rather than historical evidence

Do not rewrite dated historical plans unless they are incorrectly presented as current authority.

### Windows Launchers And Sidecar Bootstrap

Research found no TFM hard-code in:

- `run-windows.cmd`
- `debug-windows.cmd`
- `scripts/ensure-opencode-dev-sidecar.ps1`

The launchers use `dotnet run` and the sidecar script receives paths from launcher/MSBuild state, so they should be TFM-neutral. Still validate after retarget:

- `run-windows.cmd` from Windows PowerShell through the WSL UNC path
- `debug-windows.cmd` from Windows PowerShell through the WSL UNC path

Known Windows launcher/sidecar context from the ongoing WSL migration:

- Windows Git may need `safe.directory` trust for the WSL repo path.
- Windows Bun crashed on direct WSL UNC install; sidecar bootstrap now uses a Windows-local temp source copy.
- Windows long-path settings may still matter for Bun dependency trees; the temp build path was shortened to `%TEMP%\oca-b\<shortHash>\s`.
- The pre-implementation Windows manual smoke had built the custom sidecar successfully before hitting the old runtime prompt.

### Runtime / Sidecar Source

Research reported runtime/sidecar source is mostly TFM-neutral:

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
  - Supports `win`, `linux`, `osx` and `x64`/`arm64` current-RID metadata.
  - Computes current RID manually.
  - Probes `runtimes/<rid>/native` under app base paths.
- `scripts/ensure-opencode-dev-sidecar.ps1`
  - Mirrors current RID sidecar layout.
  - Builds and copies current-RID custom sidecar.

Retargeting does **not** change the repo's sidecar policy: first-RC support remains custom-sidecar-only and current-RID-focused unless a separate product decision changes that.

## Historical Implementation Options Considered

Option A is now selected. Options B and C are retained below only as historical research evidence.

### Option A: .NET 10 Minimum Baseline

Use this only if the intended product decision is to drop `net8.0` host compatibility.

Expected work:

- Change all product, sample, and test project TFMs from `net8.0` to `net10.0`.
- Update CI to install/use .NET 10 SDK.
- Update docs from .NET 8 / `net8.0` to .NET 10 / `net10.0`.
- Update Windows runtime install guidance to .NET 10 runtime/SDK as appropriate.
- Update sidecar proof paths from `net8.0` to `net10.0` or make TFM-neutral.
- Validate restore/build/test/pack and Windows launcher smoke.

Risks:

- Product packages no longer support `net8.0` hosts.
- Consumers must install/use .NET 10.
- CI and operator machines must have .NET 10 SDK.

### Option B: Product Multi-Targeting, .NET 10 Samples/Tests

Use this if product package compatibility matters.

Expected work:

- Product projects under `src/` use `TargetFrameworks` such as `net8.0;net10.0`.
- Samples and tests can target `net10.0` if the active smoke/dev environment should be newest LTS.
- CI installs SDK(s) sufficient for all TFMs.
- Pack validation confirms both product assets exist.
- Docs clearly state product support matrix and sample/runtime requirements.

Risks:

- More validation surface.
- Conditional package references may be needed if any package behaves differently by TFM.
- More docs complexity.

### Option C: Stay On `net8.0` For Now

Use this if fastest Windows smoke is the only goal.

Expected work:

- Install .NET 8 runtime/SDK on Windows.
- Keep repo TFMs unchanged.
- Continue WSL-first migration validation.

Risks:

- Does not satisfy the user's “newest LTS supported by Avalonia” expectation.
- Leaves future retarget work open.

## Validation Expectations After Retarget

Use the repo's normal write workflow for any follow-up after this merge-conflict resolution unless the user explicitly scopes a smaller validation-only or closeout task.

Minimum validation after TFM/tooling changes:

1. `dotnet --info` or equivalent environment capture for SDK version.
2. `dotnet restore OpenCodeAvalonia.sln` if restore is not implicit in build.
3. `dotnet build OpenCodeAvalonia.sln`.
4. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
5. `dotnet pack` or the repo's CI-equivalent pack command if product packages are affected.
6. Avalonia headless/control tests on WSL/Linux; Windows if claiming Windows support for the new TFM.
7. `Risk=RuntimeSidecar` tests with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the correct current-RID sidecar artifact root.
8. Windows manual smoke:
   - `run-windows.cmd`
   - `debug-windows.cmd`
9. `git diff --check` and conflict-marker scan.

Validation notes:

- Normal `Speed!=Slow` tests should not require a live sidecar.
- `Risk=RuntimeSidecar` tests do require a live current-RID custom sidecar artifact.
- WSL/Linux tests need a Linux sidecar artifact.
- Windows launcher smoke needs a Windows sidecar artifact.
- Retargeting to `net10.0` means Windows must have the .NET 10 SDK/runtime required by `dotnet run` and the launched framework-dependent app.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Product compatibility policy | Whether product packages may drop previous consumers | User/product owner decision: `.NET 10` only vs multi-target | This is a support policy decision, not just a code fact | Present options A/B/C from this plan | User selected Option A, `.NET 10` only | Closed | No further compatibility-policy decision needed for this migration |
| Windows .NET runtime/SDK | Windows launcher smoke after retarget | Install or verify .NET 10 SDK/runtime | Agent cannot install Windows machine-wide runtime from WSL without operator approval | User can install with `winget` or official installer | User manually reran both launchers after retarget | Closed by manual smoke | User-provided screenshots confirmed `run-windows.cmd` and `debug-windows.cmd` opened the Windows apps after retarget |
| Windows sidecar build environment | Windows launcher smoke and RuntimeSidecar proof | Windows Git safe.directory, Bun, long-path support if needed | Some settings are user-global or machine-global | Current launcher scripts expose failures; sidecar temp path shortened | User iterated through failures manually and then provided successful launcher screenshots | Closed for launcher smoke; live automated `Risk=RuntimeSidecar` remains separate | No further action for Windows launcher smoke unless behavior regresses; run `Risk=RuntimeSidecar` only if live automated sidecar proof is in scope |
| CI SDK update | CI restore/build/test/pack for `net10.0` | Update GitHub Actions SDK version and observe remote CI | Requires repo workflow edit plus remote CI after push | Install .NET 10 SDK in CI | Option A selected | Closed locally; remote CI not run | Coordinator reviews `.github/workflows/ci.yml` and CI result after push if available; no remote CI result is claimed here |
| Sidecar live proof | Runtime sidecar tests after retarget | Current-RID custom sidecar artifact and env var | Fake servers/source proof do not replace artifact proof | Use DebugHost/app-local sidecar output and set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` | Required by repo policy when touching runtime/sidecar seams or making runtime sidecar claims | Not run; not required for this retarget unless making a runtime sidecar claim | Run exact `Risk=RuntimeSidecar` route only if the coordinator expands scope to runtime sidecar proof, otherwise keep it recorded as not run |
| Merge commit | Completed integration of local `dev` setup history into the `.NET 10` task branch | Coordinator review/commit | Conflict-resolution lane was not allowed to commit; coordinator owned the merge commit | Coordinator accepted the resolved conflicts and committed them | Confirmed by coordinator context | Closed | Merge commit `d5c788f` is complete; do not claim push/merge-to-`origin/dev`/cleanup |
| Final local handoff record | Durable local task-branch handoff after recording final validation | Coordinator-owned final task-branch commit and final-response hash | Current user explicitly forbids this plan-update lane from committing | This plan update is the final local handoff record; the coordinator final response records the resulting commit hash | Confirmed by current user prompt | Closed for this plan-update lane | Coordinator records the resulting `ai/dotnet10` task-branch commit hash in the final response |

## Coordinator Next Action

Use this final plan update as the local handoff record for `ai/dotnet10`; if the coordinator-owned final task-branch commit has not already been created, create it and record the resulting commit hash in the final response. Do not claim push, merge-to-`origin/dev`, or cleanup until explicitly authorized and performed. If Windows launcher smoke or live `Risk=RuntimeSidecar` proof is required before any later closeout, run it then or keep it recorded as not run/out of scope.

## Current Status

- Four read-only xhigh/investigate lanes completed and summarized above.
- User selected Option A, `.NET 10` minimum baseline only.
- Implementation lane completed retargeting and recorded restore/build/fast-test/pack validation above.
- Conflict-resolution lane resolved the local `dev` merge conflicts in this plan and `docs/playbooks/test-selection.md` without committing, pushing, merging further, rebasing, resetting, cleaning, or creating branches/worktrees.
- Coordinator accepted that result and created merge commit `d5c788f` (`Merge local dev setup into .NET 10 task`).
- Coordinator reran final post-merge validation after `d5c788f`; restore/build/fast-test/pack/package inspection/diff/conflict/status checks passed as recorded above.
- Windows launcher smoke was rerun manually after retarget; user-provided screenshots confirmed both `run-windows.cmd` and `debug-windows.cmd` opened and ran session/tool flows. Live automated `Risk=RuntimeSidecar` validation remains not run unless a later coordinator step makes it in scope.
- This plan update is the final local handoff record for the coordinator-owned task-branch commit; the coordinator final response records the resulting commit hash. No push, merge-to-`origin/dev`, cleanup, rebase, reset, or branch/worktree creation is claimed.
