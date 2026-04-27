# One-Step Dev Sidecar Workflow Implementation Plan

Date: 2026-04-27

## Purpose
Implement the first sample/debug-host one-step sidecar build workflow locked by `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`.

The intended developer path is still:

```text
dotnet run --project samples/OpenCodeAvalonia.SampleHost
```

This implementation is scoped to the sample host build/run path. It must not repoint the product resolver's default official sidecar release, publish fork artifacts, make library/test builds require Bun, or use an ambient `opencode` executable from `PATH`.

## Derived Implementation Shape
- Add a repo-local script that ensures the current-RID dev sidecar from the parent-recorded `upstream/opencode` gitlink.
- Invoke that script from the sample host project after the sample host build so `$(TargetDir)` exists and can receive an app-local `runtimes/<rid>/native` sidecar layout.
- Cache the build under ignored `artifacts/opencode-sidecars/dev/<version>/<rid>/` and write JSON provenance/stamp data.
- Treat the stamp as current only when durable inputs match: parent gitlink, upstream checkout commit, current RID, fork dev version, relevant package/lock/build script hashes, ensure-script hash, build command identity, executable existence, and executable hash. Bun path/version is recorded when a rebuild occurs, but a current sidecar does not require Bun just to skip.
- If the cache is current but the app-local runtime layout is missing or stale, copy from cache without rebuilding.
- Fail loudly when `git`, `bun`, the submodule checkout, dependency install, upstream build, executable discovery, or provenance verification fails.

## Assumptions And Unknowns
- The first local proof target is the current RID only; on this machine that is expected to be `win-x64`.
- The upstream build command remains the proven fork-artifact command from `plans/2026-04-27-fork-sidecar-artifact-provenance-plan.md`: `bun install --frozen-lockfile --ignore-scripts`, then `OPENCODE_VERSION=1.14.24-avalonia.dev` with `bun run build --single --baseline --skip-install` from `packages/opencode`.
- PowerShell is acceptable for the first repo script because this repo already carries PowerShell validation helpers and the current task environment is Windows. Non-Windows sample-host use can override the MSBuild PowerShell host through an MSBuild property if needed.
- A dirty `upstream/opencode` checkout is treated as unsafe for this repo-recorded sidecar workflow; build from uncommitted upstream edits is a separate explicit source-edit/artifact-intake task.

## Done Ledger

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| complete | coordinating agent | task worktree | Create exclusive task worktree from latest `origin/dev` | `git rev-parse`, branch, status | none | all writes are isolated from protected root |
| complete | coordinating agent | required docs/current code | Read workflow, artifact, current-state, repo-map, and test-selection authority | file reads and initial code inspection | none | implementation shape is grounded in current repo truth |
| complete | coordinating agent | `plans/` | Create implementation plan with flat done ledger | this plan | none | plan records scope, assumptions, validation, and handoff evidence |
| complete | coordinating agent | `scripts/`, `samples/OpenCodeAvalonia.SampleHost`, `tests/OpenCodeAvalonia.SampleHost.Tests` | Implement sidecar ensure script plus sample-host MSBuild hook | script build/copy/stamp output, `dotnet build`/target output | none | `dotnet build`/`dotnet run` build phase builds or refreshes app-local sidecar when needed and skips when current; sample-host tests pass `OpenCodeAvaloniaEnsureDevSidecar=false` through their project reference |
| complete | coordinating agent | durable docs | Update current-state/repo-map and developer docs affected by live truth | `AGENTS.md`, `README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md` updated | none | docs describe the implemented one-step dev workflow without overclaiming release artifact publication |
| complete | coordinating agent | validation | Run one-step build proof, targeted tests, `Risk=RuntimeSidecar`, and fast suite or record blockers | commands listed below | none | validation state is explicit and honest |
| pending | coordinating agent | task branch | Commit completed work locally | `git status`, `git log -1` | unsafe changes if found | branch commit is the durable handoff |

## Validation Plan
- Run the sample-host build path that `dotnet run` uses and confirm the sidecar script builds or refreshes the current-RID app-local runtime layout.
- Run the same sample-host build path again to prove the stamp skips a current sidecar.
- Run an exact sample-host or runtime test if implementation exposes one.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` because runtime sidecar launch/artifact behavior is affected.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` before commit unless blocked.

## Validation Results
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\ensure-opencode-dev-sidecar.ps1 -TargetDir artifacts\dev-sidecar-validation\app -Configuration Debug`: passed after initializing `upstream/opencode`, running `bun install --frozen-lockfile --ignore-scripts`, building with `OPENCODE_VERSION=1.14.24-avalonia.dev bun run build --single --baseline --skip-install`, writing `artifacts/opencode-sidecars/dev/1.14.24-avalonia.dev/win-x64/opencode-dev-sidecar.stamp.json`, and copying `opencode.exe` into the requested app-local `runtimes/win-x64/native` layout.
- Repeated `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\ensure-opencode-dev-sidecar.ps1 -TargetDir artifacts\dev-sidecar-validation\app -Configuration Debug`: passed and skipped the rebuild from the current stamp/executable hash.
- Initial `dotnet msbuild samples\OpenCodeAvalonia.SampleHost\OpenCodeAvalonia.SampleHost.csproj -t:EnsureOpenCodeDevSidecar -p:Configuration=Debug -p:TargetDir="artifacts\msbuild-target-validation\app\" -v:minimal`: failed because a trailing MSBuild `TargetDir` backslash interacted badly with command-line quoting. The script now trims accidental quotes and the project passes `$(TargetDir).`.
- Repeated `dotnet msbuild samples\OpenCodeAvalonia.SampleHost\OpenCodeAvalonia.SampleHost.csproj -t:EnsureOpenCodeDevSidecar -p:Configuration=Debug -p:TargetDir="artifacts\msbuild-target-validation\app\" -v:minimal`: passed, rebuilt once after the script hash changed, and copied the current-RID app-local sidecar.
- Repeated MSBuild target command again: passed and skipped the rebuild from the current stamp/executable hash.
- `dotnet run --project samples\OpenCodeAvalonia.SampleHost\OpenCodeAvalonia.SampleHost.csproj --no-restore -- --workspace "C:\Users\operator\source\repos\chat"`: failed before restore because `project.assets.json` was absent in the fresh task worktree; rerun without `--no-restore` was required.
- `dotnet run --project samples\OpenCodeAvalonia.SampleHost\OpenCodeAvalonia.SampleHost.csproj -v:minimal -- --workspace "C:\Users\operator\source\repos\chat"`: build phase passed and showed the sidecar ensure hook using the current cached sidecar and app-local `samples/OpenCodeAvalonia.SampleHost/bin/Debug/net8.0/runtimes/win-x64/native/opencode.exe`; the sample GUI exited after the window was closed.
- Final `dotnet build samples\OpenCodeAvalonia.SampleHost\OpenCodeAvalonia.SampleHost.csproj -v:minimal`: passed after the non-Windows executable-permission hardening and confirmed the Debug build hook rebuilt when the ensure-script hash changed and refreshed the app-local sidecar.
- Final `dotnet build OpenCodeAvalonia.sln`: passed with `0` warnings and `0` errors; the sample-host project used the current cached sidecar during its Debug build target.
- Final `$env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT="...\artifacts\opencode-sidecars\dev\1.14.24-avalonia.dev\win-x64"; dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"`: passed with `5` runtime-sidecar tests.
- Final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed with Core `10`, Runtime `73`, Controls `127`, and SampleHost `11` tests.

## Out Of Scope
- Publishing fork sidecar artifacts.
- Changing `OpenCodeRuntimeSidecarResolver` default repository/version.
- Making normal product library builds require Bun.
- Falling back to an ambient `opencode` executable from `PATH`.
- Adding new upstream runtime seams.
