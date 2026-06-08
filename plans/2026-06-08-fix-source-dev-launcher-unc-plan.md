# Fix Source-Dev Launcher UNC/WSL Working Directory Plan

## Status

- Phase: follow-up implementation complete for second Windows PowerShell helper-stderr failure; focused noninteractive validation passed; PowerShell parser and manual Windows/TUI smoke remain blocked/not run by scope/environment.
- Last updated: 2026-06-08
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-dev-launcher-unc`
- Branch: `ai/opencode-dev-launcher-unc`

## Scope

- Fix the source-dev Windows launcher path where `scripts/open-opencode-dev.ps1 -Target Windows` resolves/builds the C# helper after poisoning the PowerShell process `HOME`/`USERPROFILE` with isolated OpenCode profile paths.
- Keep direct Windows OpenCode execution isolated under the `source-dev` profile after helper resolution succeeds.
- Set host-local `wsl.exe` working directories for the final managed WSL interactive handoff and runtime noninteractive WSL process runners so `wsl.exe` does not inherit a UNC or temporary mapped-drive checkout cwd.
- Add focused noninteractive/static tests and record that interactive Windows/OpenCode/WSL smoke remains manual and out of scope.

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

### Timed Out Then Passed

- The same focused runtime test command timed out once at 180000 ms before producing a result; rerunning with a 360000 ms timeout passed.

### Blocked / Not Run

- PowerShell parser validation is blocked because neither `pwsh` nor `powershell` exists in this WSL environment.
- Follow-up PowerShell parser validation is blocked because `python3 -c 'import shutil; print(shutil.which("pwsh") or shutil.which("powershell") or "missing")'` returned `missing` in this WSL environment.
- Windows PowerShell UNC launcher smoke, OpenCode TUI, SampleHost/DebugHost/GUI launches, `run-windows.cmd`, and final live managed WSL handoff smoke were not run per user scope.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows PowerShell launcher smoke from WSL UNC checkout | Proving the reported `opencode-dev-windows.cmd` failure is fixed on the operator machine | Operator-authorized Windows PowerShell run from `\\wsl.localhost\\...` after source artifacts exist | User explicitly forbade launcher/TUI interactive smoke and Windows GUI/app routes in this lane | Static ordering/build/tests only | Not authorized | Pending manual validation | Operator/reviewer can run the exact launcher from Windows PowerShell after review. |
| Interactive OpenCode TUI and managed WSL final handoff smoke | Proving `wsl.exe` opens the resolved Linux OpenCode path without `Z:` translation noise | Windows host, WSL distro, staged sidecar artifacts, and interactive console permission | User explicitly forbade OpenCode TUI launches | Host-local working-directory code and noninteractive/static tests | Not authorized | Pending manual validation | Manual operator smoke for `opencode-dev-wsl.cmd` after review. |
| PowerShell parser validation | Native parser/runtime proof for edited `.ps1` | `pwsh` or Windows PowerShell availability | Neither `pwsh` nor `powershell` exists in this WSL environment; Windows route is out of scope unless authorized | C# static tests plus diff/conflict checks | Not authorized for Windows route | Blocked in this environment | Run parser or exact launcher smoke from Windows after review. |
