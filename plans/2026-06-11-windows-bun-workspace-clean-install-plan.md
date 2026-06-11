# 2026-06-11 Windows Bun Workspace Clean Install Plan

## Status

- Phase: implemented / awaiting operator Windows launcher retry
- Branch: `ai/markdown-source-boundaries`
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-markdown-gap-selection`

## Problem

The manual Windows `run-windows.cmd` route failed during the Zellij SampleHost build while `OpenCodeAvalonia.SidecarEnsure` was building the Windows current-RID dev sidecar from the Windows-local Bun workspace under `%TEMP%\oca-b\...`:

```text
EXEC : error cannot test case insensitive FS, CLIENT_ENTRY does not point to an existing file: ...\node_modules\.bun\vite@7.1.4...\node_modules\vite\dist\client\client.mjs
EXEC : error script "build" exited with code 1
```

The workspace stamp could remain current after an install/build failure, so later builds can reuse a source workspace whose `node_modules` tree is missing required Bun/Vite package files.

## Scope

- Harden the Windows-local Bun build workspace path in `tools/OpenCodeAvalonia.SidecarEnsure`.
- Keep source copy/stamp reuse, but treat `node_modules` as disposable install state and clear it before each Windows-local Bun install/build.
- Add focused test coverage for the cleanup helper.

## Non-Goals

- Do not run `run-windows.cmd` or launch the Zellij SampleHost from the agent.
- Do not change the repo-selected sidecar version, upstream gitlink, runtime resolver policy, or managed WSL package behavior.
- Do not delete operator temp/cache folders outside the SidecarEnsure-owned Windows build workspace.

## Validation Plan

- Focused runtime test for Windows Bun install-state cleanup.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1`
- `dotnet build samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj` with app launch avoided; if Windows-only route cannot be reproduced from WSL, report as not run/blocked for agent.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` before handoff if feasible.

## Flat Done Ledger

- 2026-06-11: Recorded the manual Windows build failure and likely stale/corrupt Bun `node_modules` reuse path.
- 2026-06-11: Added SidecarEnsure cleanup for `node_modules` under the Windows-local Bun build workspace before `bun install`.
- 2026-06-11: Added focused test coverage proving cleanup removes root/package `node_modules` without deleting source files.
- 2026-06-11: Validation passed: focused cleanup test, SidecarEnsure runtime tests, non-GUI Zellij SampleHost build with sidecar packaging disabled, `git diff --check`, conflict-marker endpoint scan, and fast suite.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual Windows launcher proof | Not run by agent | `run-windows.cmd` launches the UI and remains operator-owned unless explicitly delegated. |
| Existing corrupt `%TEMP%\oca-b` workspace | Bypassed by product fix | Future SidecarEnsure runs clear disposable `node_modules` before install instead of reusing a corrupt dependency tree. |
| Exact Windows `run-windows.cmd` repro | Not run by agent | The agent did not launch the UI route; operator should retry the original command after this fix. |
