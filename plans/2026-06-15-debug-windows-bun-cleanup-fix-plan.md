# Debug Windows Bun Cleanup Fix Plan

## Scope

Fix the `debug-windows.cmd` sidecar ensure failure where a reused Windows-local Bun build workspace aborts with `Access to the path 'check' is denied` while clearing stale `node_modules` state before the Bun build.

## Done Ledger

- [x] Created an exclusive task worktree from `origin/dev` on `ai/fix-debug-windows-sidecar`.
- [x] Identified the failure path as `tools/OpenCodeAvalonia.SidecarEnsure` deleting reused Windows-local Bun `node_modules` contents before `bun install`.
- [x] Replaced direct recursive directory deletion with a helper that retries after clearing restrictive Windows file attributes.
- [x] Applied the same hardened deletion to full Windows-local Bun workspace refresh.
- [x] Added a focused regression test for a read-only `node_modules/.bin/check` entry.

## Manual Blocker And Bypass Ledger

- Windows GUI launch/manual DebugHost smoke is not run by this agent; repo policy requires explicit authorization for `debug-windows.cmd`/GUI launch validation.
- Live Windows-local Bun sidecar artifact proof is not run by this agent in WSL; validation is source/unit focused unless an operator reruns `debug-windows.cmd` manually.

## Validation Ledger

- [x] Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureWindowsBunWorkspaceTests" -m:1`.
- [x] Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- [ ] Not run: `debug-windows.cmd`/GUI smoke, because agent-run Windows GUI launches require explicit authorization.
