# Fix OpenCode Interactive Launchers Plan

## Status

- Phase: implementation complete for requested files; focused validation passed; aggregate fast suite remains not clean because of likely unrelated intermittent Zellij SampleHost render-hydration timeouts; interactive/manual validation not run by request.
- Last updated: 2026-06-08
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-fix-opencode-launchers`
- Branch: `ai/fix-opencode-launchers`

## Scope

- Fix PowerShell `$HOME` automatic variable collisions in `scripts/open-opencode-dev.ps1` and `scripts/open-opencode-package.ps1`.
- Make the managed WSL final launch path less fragile by moving the final `wsl.exe` handoff to the C# launcher helper with `ProcessStartInfo.ArgumentList` and inherited console IO.
- Add safe diagnostics for launcher target/root/profile label, helper-output key presence, resolved distro, Linux path empty/relative state, `wsl.exe` resolution, and final launch context without logging raw OpenCode arguments or secrets.
- Update focused static/package regression tests only.

## Done Ledger

- [x] Read `AGENTS.md`, loaded `worktree-flow`, created exclusive task worktree from fetched `origin/dev`, and verified branch/status.
- [x] Read launcher scripts, helper, runtime managed WSL resolver/provisioner, focused tests, and historical launcher plan as evidence only.
- [x] Renamed PowerShell local/parameter `$Home`/`$home` collision points to non-automatic-variable names in both launch scripts.
- [x] Added helper-output key-presence and Linux-path empty/relative diagnostics for Windows and WSL launcher resolution failures.
- [x] Added C# helper `launch-managed-wsl` final handoff using `ProcessStartInfo.ArgumentList`, resolved `wsl.exe`, inherited console IO, no raw argument logging, and WSL profile isolation script.
- [x] Routed both dev and packaged WSL PowerShell launchers through the C# helper final handoff after runtime/helper resolution.
- [x] Updated focused static regression tests for `$HOME` collision avoidance, helper diagnostics, and C# final WSL handoff patterns.
- [x] Run focused non-interactive validation and record coordinator handoff caveats, including blocked PowerShell parser validation and aggregate fast-suite flake evidence.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Interactive OpenCode TUI smoke | Proving the launchers open an actual interactive OpenCode console | Operator-authorized Windows/WSL interactive run | User explicitly forbade interactive OpenCode TUI/app launches for this lane | Static tests plus non-interactive compile/test validation | Not authorized | Pending manual validation | Do not launch; report manual validation not run. |
| PowerShell parser execution | Native PowerShell parse/runtime proof for the edited `.ps1` files | `pwsh` or Windows PowerShell in the validation environment | WSL container includes neither `pwsh` nor `powershell`; Windows launch is out of scope unless explicitly authorized | C# static tests plus `git diff --check` | Not authorized for Windows route | Blocked in this environment | Operator/reviewer can run a PowerShell parser check or manual launcher smoke on Windows. |
| Live managed WSL package handoff | Proving `wsl.exe` starts the resolved Linux OpenCode path under an operator's distro | Windows host, WSL distro, staged sidecar artifacts, and interactive console permission | User forbade launcher/TUI runs; live WSL launch would open an interactive OpenCode session | Move final handoff into helper and validate statically/build-time | Not authorized | Pending manual validation | Manual operator smoke after review. |

## Validation Notes

### Passed

- Preflight/status passed in the task worktree on branch `ai/fix-opencode-launchers`.
- `git diff --check` passed.
- Unresolved conflict scan passed.
- `dotnet build "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"` passed: 0 warnings, 0 errors.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests"` passed: 46 passed, 0 failed.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~InteractiveOpenCodeLaunchersUseDirectExecAndProfileIsolation|FullyQualifiedName~LauncherHelperScrubsManagedWslOverridesAndUsesRuntimeProvisioner|FullyQualifiedName~PortablePackageScriptsIncludeOpenCodeLaunchersAndLeakExclusions"` passed: 3 passed, 0 failed.
- Non-interactive expected-failure probe `dotnet run --project "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj" -- launch-managed-wsl --package-root /tmp/package --state-label source-dev --target Wsl --resolved-distro Ubuntu --linux-executable-path relative-opencode -- --version` returned the intended fail-closed diagnostic with `target`, `root`, `stateLabel`, `resolvedDistro`, `linuxExecutablePathEmpty=False`, and `linuxExecutablePathRelative=True` before any `wsl.exe` launch.

### Failed Then Fixed

- Initial focused static test run failed because order assertions still expected `$home = Set-WindowsProfileEnvironment...`; assertions were updated to the non-colliding `$profileHome` variable and the rerun passed.
- Initial helper build failed with `CS1503` on `linuxExecutablePath.StartsWith('/')`; changed it to `StartsWith("/", StringComparison.Ordinal)` and the rerun passed.

### Blocked

- PowerShell parser validation is blocked because neither `pwsh` nor `powershell` exists in this environment.

### Failed / Not Clean

- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed twice in aggregate due to Zellij SampleHost `WaitForRenderHydrationAsync` timeouts. Triage is likely unrelated intermittent Zellij hydration flake, but the aggregate fast suite remains not clean.
  - First aggregate failure: `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`; exact rerun passed.
  - Second aggregate failure: `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot`; exact three-test rerun passed.

### Not Run

- Interactive OpenCode TUI, managed WSL `wsl.exe` handoff smoke, GUI apps, `run-windows.cmd`, `debug-windows.cmd`, and sample host launches were not run per user scope.
