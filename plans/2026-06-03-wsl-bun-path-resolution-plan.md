# WSL Bun Path Resolution Fix Plan

## Status

- Phase: implementation
- Last updated: 2026-06-03
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-bun-bootstrap`
- Branch: `ai/wsl-bun-bootstrap`

## Goal

Fix managed WSL sidecar auto-build failures found during Windows UNC launcher proof, including `missing required WSL-side build tool: bun` when Bun is installed under a user path and tracked source archive symlink rejection for safe upstream in-tree symlinks.

## Evidence

- Operator screenshot showed SidecarEnsure reached WSL auto-build and failed on `command -v bun` inside `Ubuntu-24.04`.
- Local WSL inspection confirmed Bun is installed at `/home/operator/.bun/bin/bun` with version `1.3.14`.
- The failing SidecarEnsure path used noninteractive WSL probes and later invoked bare `bun`, which can miss user install paths that are normally added by shell startup configuration.
- Follow-up operator screenshot showed the WSL build reached source preparation and failed with `Tracked source archive contains symlinks; refusing managed WSL sidecar auto-build input.`
- The selected upstream tree has tracked Git symlinks, including shared app/web public assets and VS Code extension images, so rejecting every archive symlink blocks valid tracked source.
- Follow-up operator screenshot showed a safe in-tree directory symlink target (`packages/console/app/public/email -> ../../mail/emails/templates/static`) failed because the first materializer only accepted regular files.

## Scope

- Resolve Bun in WSL from `command -v bun`, `$BUN_INSTALL/bin/bun`, `$HOME/.bun/bin/bun`, `/usr/local/bin/bun`, or `/usr/bin/bun`.
- Use the resolved absolute WSL Bun path for install, build, version/stamp data, and tests.
- Preserve fail-closed behavior when Bun is truly missing or the version mismatches `packageManager`.
- Do not download, bootstrap, or install Bun.
- Materialize tracked source-archive symlinks only when their targets resolve to regular files or directories inside the extracted source tree.
- Continue rejecting absolute, escaping, missing-target, unsupported-target, and unmaterialized symlinks.

## Done Ledger

- [x] Verified local WSL has Bun at `/home/operator/.bun/bin/bun`.
- [x] Rejected launcher best-effort bypass as the wrong fix for this report.
- [x] Patched SidecarEnsure to resolve and use absolute WSL Bun paths.
- [x] Added focused fake-runner regression coverage for user-installed Bun path resolution.
- [x] Identified tracked upstream source symlinks as the next Windows UNC launcher failure.
- [x] Patched SidecarEnsure source preparation to materialize safe in-tree archive symlinks as regular files before the final no-symlink check.
- [x] Added prepare-script assertions for safe symlink materialization and ordering.
- [x] Patched SidecarEnsure source preparation to also materialize safe in-tree directory symlinks and avoid the process-substitution loop that emitted noisy Bash context errors on failure.
- [x] Run focused SidecarEnsure tests.
- [x] Run build/fast-suite validation.
- [x] Commit local task-branch handoff.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows UNC launcher proof | Blocked / manual | Required to prove the operator's `run-windows.cmd` path now sees `/home/operator/.bun/bin/bun`; agents do not run GUI launchers without explicit authorization. |
| Installing/upgrading Bun | Out of scope | This fix only resolves existing WSL-side Bun installations; it does not bootstrap/download tools. |
| Unsafe upstream symlinks | Fail closed | Absolute, escaping, missing-target, unsupported-target, or unmaterialized source symlinks remain rejected rather than copied through the managed WSL auto-build input. |

## Validation Plan

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1`
- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `git diff --check`
- Conflict-marker scan over touched files.

## Lifecycle Ledger

- 2026-06-03: Created after verifying the local WSL Bun install exists but SidecarEnsure relied on noninteractive bare `bun` lookup.
- 2026-06-03: Focused SidecarEnsure tests passed `35/35`; solution build passed with `0` warnings/errors; full fast suite passed cleanly.
- 2026-06-03: Reopened for the next Windows UNC launcher failure after Bun resolution: tracked upstream source archive symlinks were rejected before the WSL build could continue.
- 2026-06-03: Symlink follow-up validation passed: focused SidecarEnsure tests `35/35`; WSL-local shell materialization smoke; solution build with `0` warnings/errors; full fast suite `1096/1096`; `git diff --check`; conflict-marker scans.
- 2026-06-03: Reopened again for the next Windows UNC launcher failure: a safe in-tree directory symlink was rejected as not a regular file.
- 2026-06-03: Directory-symlink follow-up validation passed: exact shell smoke for file and directory symlinks; focused SidecarEnsure tests `35/35`; solution build with `0` warnings/errors; full fast suite `1096/1096`; `git diff --check`; conflict-marker scans.
