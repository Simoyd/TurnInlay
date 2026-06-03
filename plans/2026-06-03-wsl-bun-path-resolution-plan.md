# WSL Bun Path Resolution Fix Plan

## Status

- Phase: implementation
- Last updated: 2026-06-03
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-bun-bootstrap`
- Branch: `ai/wsl-bun-bootstrap`

## Goal

Fix managed WSL sidecar auto-build reporting `missing required WSL-side build tool: bun` even when Bun is installed in the selected Ubuntu distro under a user install path such as `~/.bun/bin/bun`.

## Evidence

- Operator screenshot showed SidecarEnsure reached WSL auto-build and failed on `command -v bun` inside `Ubuntu-24.04`.
- Local WSL inspection confirmed Bun is installed at `/home/operator/.bun/bin/bun` with version `1.3.14`.
- The failing SidecarEnsure path used noninteractive WSL probes and later invoked bare `bun`, which can miss user install paths that are normally added by shell startup configuration.

## Scope

- Resolve Bun in WSL from `command -v bun`, `$BUN_INSTALL/bin/bun`, `$HOME/.bun/bin/bun`, `/usr/local/bin/bun`, or `/usr/bin/bun`.
- Use the resolved absolute WSL Bun path for install, build, version/stamp data, and tests.
- Preserve fail-closed behavior when Bun is truly missing or the version mismatches `packageManager`.
- Do not download, bootstrap, or install Bun.

## Done Ledger

- [x] Verified local WSL has Bun at `/home/operator/.bun/bin/bun`.
- [x] Rejected launcher best-effort bypass as the wrong fix for this report.
- [x] Patched SidecarEnsure to resolve and use absolute WSL Bun paths.
- [x] Added focused fake-runner regression coverage for user-installed Bun path resolution.
- [x] Run focused SidecarEnsure tests.
- [x] Run build/fast-suite validation.
- [x] Commit local task-branch handoff.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows UNC launcher proof | Blocked / manual | Required to prove the operator's `run-windows.cmd` path now sees `/home/operator/.bun/bin/bun`; agents do not run GUI launchers without explicit authorization. |
| Installing/upgrading Bun | Out of scope | This fix only resolves existing WSL-side Bun installations; it does not bootstrap/download tools. |

## Validation Plan

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1`
- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `git diff --check`
- Conflict-marker scan over touched files.

## Lifecycle Ledger

- 2026-06-03: Created after verifying the local WSL Bun install exists but SidecarEnsure relied on noninteractive bare `bun` lookup.
- 2026-06-03: Focused SidecarEnsure tests passed `35/35`; solution build passed with `0` warnings/errors; full fast suite passed cleanly.
