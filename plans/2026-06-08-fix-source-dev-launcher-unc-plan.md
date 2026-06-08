# Fix Source-Dev Launcher UNC/WSL Working Directory Plan

## Status

- Phase: origin/dev integration/reconciliation complete; focused noninteractive validation passed; PowerShell parser and manual Windows/TUI smoke remain blocked/not run by scope/environment; final staged-helper task changes remain uncommitted for the handoff lane.
- Last updated: 2026-06-08
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-dev-launcher-unc`
- Branch: `ai/opencode-dev-launcher-unc`

## Scope

- Fix the source-dev Windows launcher path where `scripts/open-opencode-dev.ps1 -Target Windows` resolves/builds the C# helper after poisoning the PowerShell process `HOME`/`USERPROFILE` with isolated OpenCode profile paths.
- Keep direct Windows OpenCode execution isolated under the `source-dev` profile after helper resolution succeeds.
- Set host-local `wsl.exe` working directories for the final managed WSL interactive handoff and runtime noninteractive WSL process runners so `wsl.exe` does not inherit a UNC or temporary mapped-drive checkout cwd.
- Stop source/dev provider-config launchers from invoking `dotnet run --project tools/OpenCodeAvalonia.OpenCodeLauncher/...` at launch time from a WSL UNC/mapped-drive checkout; instead stage a framework-dependent `win-x64` launcher helper into the Windows-local source-dev artifact directory during `run-windows.cmd` staging and execute that staged helper for Windows and managed WSL helper commands.
- Add focused noninteractive/static tests and record that interactive Windows/OpenCode/WSL smoke remains manual and out of scope.

## Deep-Dive Root Cause

- Running `opencode-dev-windows.cmd` from Windows PowerShell on a WSL UNC checkout makes `cmd.exe` warn about UNC current directories and `pushd` map the checkout to a temporary drive such as `Z:`.
- The source-dev PowerShell launcher still built `OpenCodeAvalonia.OpenCodeLauncher` with `dotnet run --project ...OpenCodeAvalonia.OpenCodeLauncher.csproj` during provider setup.
- Because the helper project references `src/OpenCodeAvalonia.Runtime`, Windows `dotnet run` on the mapped WSL source tree depended on stale/mixed source `obj` state and failed with missing reference metadata such as `src/OpenCodeAvalonia.Runtime/obj/Debug/net10.0/ref/OpenCodeAvalonia.Runtime.dll`.
- The portable package route already avoided this by publishing `OpenCodeAvalonia.OpenCodeLauncher.exe` and invoking the adjacent helper executable directly; the source-dev route now follows the same direct-helper shape after `run-windows.cmd` stages the helper into the Windows-local artifact root.

## Done Ledger

- [x] Read `AGENTS.md`, loaded `worktree-flow`, created exclusive task worktree from fetched `origin/dev`, and verified task branch/status.
- [x] Inspected source-dev/package launchers, helper, runtime managed WSL process paths, focused tests, and the prior launcher plan as evidence.
- [x] Split source-dev Windows profile path creation from process environment activation so `resolve-current` runs before isolated `HOME`/`USERPROFILE` mutation.
- [x] Passed only `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` around the source-dev `resolve-current` helper invocation so version/provenance probing keeps the source-dev profile root without changing dotnet/MSBuild home directories.
- [x] Added bounded captured-output diagnostics for source-dev helper failures with explicit redaction for known OpenCode credential environment names.
- [x] Set host-local working directories for the C# final managed WSL launcher, runtime managed WSL provisioning runner, and managed WSL workspace picker runner.
- [x] Added/updated focused tests for source-dev script ordering, helper diagnostics, final WSL helper working-directory setup, runtime WSL working-directory resolution, and workspace WSL runner working-directory setup.
- [x] Run focused noninteractive validation and record exact results.
- [x] Recorded the second user screenshot where Windows PowerShell from a UNC task-worktree path defaulted `cmd.exe` to the Windows directory and `dotnet.exe` surfaced as `NativeCommandError` at `scripts/open-opencode-dev.ps1:40` before helper output handling ran.
- [x] Guarded source-dev helper `dotnet run ... 2>&1` capture by saving `$ErrorActionPreference`, setting it to `Continue`, capturing `$LASTEXITCODE`, and restoring the preference so native stderr is captured instead of terminating under global `Stop`.
- [x] Added focused static assertions that the source-dev helper capture uses scoped `$ErrorActionPreference` handling and keeps bounded captured-output failure diagnostics.
- [x] Run follow-up focused noninteractive validation and record exact results.
- [x] Inspected `debug-windows.cmd`; left it unchanged because `open-opencode-dev.ps1` resolves the source-dev artifact target under the `run-windows` Zellij SampleHost staging root, while DebugHost uses its own artifact root and is not the documented provider-config staging target.
- [x] Updated `run-windows.cmd` to publish `tools/OpenCodeAvalonia.OpenCodeLauncher` as a framework-dependent `win-x64` helper into `%SIDECAR_TARGET_DIR%` with `--artifacts-path "%ARTIFACT_ROOT%"`, then verify `.exe`, `.dll`, `.deps.json`, and `.runtimeconfig.json` exist before launching SampleHost.
- [x] Updated `scripts/open-opencode-dev.ps1` to require the staged helper files under `$targetDirectory`, execute the staged `OpenCodeAvalonia.OpenCodeLauncher.exe` for `resolve-current`, `resolve-managed-wsl`, and final `launch-managed-wsl`, and remove all source `dotnet run --project` helper invocations.
- [x] Preserved the Windows `resolve-current` environment override by passing only `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` before full profile environment activation.
- [x] Preserved bounded captured helper output, credential redaction, `$LASTEXITCODE` diagnostics, and added clearer missing/incomplete staged-helper messages that direct the operator to rerun `run-windows.cmd`.
- [x] Updated static runtime tests to assert no `dotnet run --project`/helper `.csproj` launch path remains in the dev script, that required staged helper files are checked, that `run-windows.cmd` stages the helper into `%SIDECAR_TARGET_DIR%` with `%ARTIFACT_ROOT%`, and that package coverage stays direct-helper based.
- [x] Updated source-dev provider launcher docs in `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` and `docs/playbooks/agent-workflow-scripts.md`.
- [x] Run staged-helper follow-up focused noninteractive validation and record exact results.
- [x] Fetched `origin`, stashed the uncommitted staged-helper changes, merged `origin/dev` into `ai/opencode-dev-launcher-unc` with merge commit `4480f28`, reapplied the stash, and reconciled the uncommitted staged-helper changes over the current portable runtime asset layout wording.
- [x] Confirmed current runtime package wording uses `runtimes/linux-x64/native` for managed WSL package assets where applicable and that the source-dev PowerShell launcher no longer contains source `dotnet run --project`/helper `.csproj` invocation paths.
- [x] Run post-integration focused noninteractive validation and record exact results.

## Validation Notes

### Passed

- `git diff --check` passed.
- Unresolved conflict marker scan passed with `^(<<<<<<< .+|=======$|>>>>>>> .+)` and no files found.
- `dotnet build "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"` passed: 0 warnings, 0 errors.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests|FullyQualifiedName~OpenCodeManagedWslWorkspaceSupportTests|FullyQualifiedName~WslHostProcessWorkingDirectoryUsesExecutableDirectoryWhenAvailable"` passed on rerun: 56 passed, 0 failed, 0 skipped.
- Follow-up `git diff --check` passed.
- Follow-up unresolved conflict marker scan passed with `^(<<<<<<< .+|=======$|>>>>>>> .+)` and no files found.
- Follow-up `dotnet build "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"` passed: 0 warnings, 0 errors.
- Follow-up `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests|FullyQualifiedName~OpenCodeManagedWslWorkspaceSupportTests|FullyQualifiedName~WslHostProcessWorkingDirectoryUsesExecutableDirectoryWhenAvailable"` passed: 56 passed, 0 failed, 0 skipped.
- Staged-helper follow-up `git diff --check` passed.
- Staged-helper follow-up unresolved conflict marker scan passed with `^(<<<<<<< .+|=======$|>>>>>>> .+)` and no files found.
- Staged-helper follow-up `dotnet build "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"` passed: 0 warnings, 0 errors.
- Staged-helper follow-up `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests|FullyQualifiedName~OpenCodeManagedWslWorkspaceSupportTests|FullyQualifiedName~WslHostProcessWorkingDirectoryUsesExecutableDirectoryWhenAvailable"` passed: 56 passed, 0 failed, 0 skipped.
- Post-integration `git diff --check` passed.
- Post-integration changed-file unresolved conflict marker scan passed with `^(<<<<<<< .+|=======$|>>>>>>> .+)` and no files found.
- Post-integration static scan of `scripts/open-opencode-dev.ps1` for `dotnet run --project|OpenCodeAvalonia\.OpenCodeLauncher\.csproj` passed with no matches.
- Post-integration `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests|FullyQualifiedName~OpenCodeManagedWslWorkspaceSupportTests|FullyQualifiedName~WslHostProcessWorkingDirectoryUsesExecutableDirectoryWhenAvailable"` passed: 56 passed, 0 failed, 0 skipped.

### Timed Out Then Passed

- The same focused runtime test command timed out once at 180000 ms before producing a result; rerunning with a 360000 ms timeout passed.

### Blocked / Not Run

- PowerShell parser validation is blocked because neither `pwsh` nor `powershell` exists in this WSL environment.
- Follow-up PowerShell parser validation is blocked because `python3 -c 'import shutil; print(shutil.which("pwsh") or shutil.which("powershell") or "missing")'` returned `missing` in this WSL environment.
- Staged-helper follow-up PowerShell parser validation is blocked because `python3 -c 'import shutil; print(shutil.which("pwsh") or shutil.which("powershell") or "missing")'` returned `missing` in this WSL environment.
- Post-integration PowerShell parser validation is blocked because `python3 -c 'import shutil; print(shutil.which("pwsh") or shutil.which("powershell") or "missing")'` returned `missing` in this WSL environment.
- Windows PowerShell UNC launcher smoke, OpenCode TUI, SampleHost/DebugHost/GUI launches, `run-windows.cmd`, and final live managed WSL handoff smoke were not run per user scope.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows PowerShell launcher smoke from WSL UNC checkout | Proving the reported `opencode-dev-windows.cmd` failure is fixed on the operator machine | Operator-authorized Windows PowerShell run from `\\wsl.localhost\\...` after `run-windows.cmd` stages source-dev artifacts/helper files | User explicitly forbade launcher/TUI interactive smoke and Windows GUI/app routes in this lane | Static ordering/build/tests only | Not authorized | Pending manual validation | Operator/reviewer can run `run-windows.cmd` once for staging, close SampleHost, then run the exact provider launcher from Windows PowerShell after review. |
| Interactive OpenCode TUI and managed WSL final handoff smoke | Proving `wsl.exe` opens the resolved Linux OpenCode path without `Z:` translation noise | Windows host, WSL distro, staged sidecar artifacts, and interactive console permission | User explicitly forbade OpenCode TUI launches | Host-local working-directory code and noninteractive/static tests | Not authorized | Pending manual validation | Manual operator smoke for `opencode-dev-wsl.cmd` after review. |
| PowerShell parser validation | Native parser/runtime proof for edited `.ps1` | `pwsh` or Windows PowerShell availability | Neither `pwsh` nor `powershell` exists in this WSL environment; Windows route is out of scope unless authorized | C# static tests plus diff/conflict checks | Not authorized for Windows route | Blocked in this environment | Run parser or exact launcher smoke from Windows after review. |
