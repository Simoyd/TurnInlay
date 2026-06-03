# WSL Text Probe Launch Context Fix Plan

## Status

- Phase: implementation
- Last updated: 2026-06-03
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-text-probe-env`
- Branch: `ai/wsl-text-probe-env`

## Goal

Fix the follow-up managed WSL package staging failure where SidecarEnsure correctly selects the inferred checkout distro `Ubuntu-24.04`, but the `/etc/os-release` validation probe launched through `wsl.exe` fails with `Wsl/Service/0x8007072c` / `The RPC call contains a handle that differs from the declared handle type.`

## Evidence

- Operator manual probe from PowerShell succeeded when running the same distro through `%WINDIR%\System32\wsl.exe` from `C:\Windows\System32`.
- Read-only review found SidecarEnsure's WSL text helpers cleared the Windows environment without restoring the minimal host allowlist already used by non-text WSL commands.
- The failing `/etc/os-release` validation path uses `InvokeWslTextAsync`.

## Scope

- Pass the existing minimal WSL host environment allowlist to WSL text, host-text, WSL-backed git, and workspace-copy calls while still clearing the ambient environment.
- Redirect and immediately close stdin for noninteractive SidecarEnsure WSL subprocesses so WSL does not inherit a mismatched caller/console/UNC-session stdin handle.
- Keep `OPENCODE_*`, `WSLENV`, ambient `PATH`, and secrets out of WSL probe launches.
- Keep `wsl.exe` process working directories host-local and never fall back to the WSL UNC current directory when a system directory is unavailable.
- Add focused fake-runner tests for WSL text/host probe process requests.

## Out Of Scope

- Running Windows GUI launchers from the agent.
- Broad WSL cleanup, `wsl --shutdown`, `wsl --terminate`, or broad `pkill`.
- Broad environment relaxation beyond the existing minimal allowlist.
- Changing distro-selection policy or managed WSL public runtime contracts.

## Done Ledger

- [x] Confirmed operator's normal `%WINDIR%\System32\wsl.exe` probe succeeds from `C:\Windows\System32`.
- [x] Dispatched read-only subagent investigation lanes.
- [x] Patched WSL text helpers and WSL-backed git/workspace-copy calls to use the minimal host environment allowlist.
- [x] Patched noninteractive SidecarEnsure WSL subprocesses to redirect/close stdin.
- [x] Patched WSL tool working-directory fallback away from process current directory.
- [x] Added focused fake-runner regression coverage.
- [x] Run focused SidecarEnsure tests.
- [x] Run build/fast-suite validation.
- [x] Commit local task-branch handoff.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows UNC launcher proof | Blocked / manual | Required to prove this fixes the operator's `run-windows.cmd` path. Agents do not run GUI launchers without explicit authorization. |
| Managed WSL runtime startup/stream/cancel/cleanup proof | Blocked / manual | Out of scope for this source-tested SidecarEnsure launch-context fix. |
| WSL service state if failure persists | Unknown | If the same failure persists after this patch, investigate WSL service/distro state with operator probes. |

## Validation Plan

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1`
- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `git diff --check`
- Conflict-marker scan over touched files.

## Lifecycle Ledger

- 2026-06-03: Created plan after operator probe confirmed normal WSL launch from `C:\Windows\System32` succeeds.
- 2026-06-03: Focused SidecarEnsure tests passed `34/34`; solution build passed with `0` warnings/errors; full fast suite initially exposed unrelated runtime/Zellij timing failures, exact reruns classified them, and the final full fast-suite rerun passed cleanly.
