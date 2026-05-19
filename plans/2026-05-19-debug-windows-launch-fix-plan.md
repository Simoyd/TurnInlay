# Debug Windows Launch Fix Plan

Date: 2026-05-19

Branch: `ai/debug-windows-launch`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-debug-windows-launch`

Status: implemented; local handoff is the task-branch commit containing this update; Windows GUI proof remains user/manual.

## Goal

Make `debug-windows.cmd` reliably launch DebugHost from a WSL checkout when invoked through a Windows UNC path, so the user can capture the new streaming cadence diagnostics.

## Observed Failure

The script successfully enters the WSL repo through `pushd` and confirms the app-local dev sidecar is current, then returns to the PowerShell prompt without showing DebugHost.

## Planned Fix

- Keep the explicit sidecar ensure step.
- Build DebugHost into the same temp artifact root used by the app-local sidecar.
- Verify the built `OpenCodeAvalonia.DebugHost.exe` exists.
- Launch that executable directly with `start /wait` so the temporary UNC `pushd` drive mapping is not removed while a detached GUI app is still starting.
- Pass the repo root as the default `--workspace` so diagnostics runs start against the checkout unless the caller overrides with later args.

## Out Of Scope

- No Zellij SampleHost launcher changes unless validation shows the same failure there.
- No DebugHost UI/runtime behavior changes.
- No sidecar policy changes.

## Validation Plan

- Static script review and `git diff --check` in WSL.
- Windows manual execution of `debug-windows.cmd` is required for full proof; if unavailable, record as deferred.

## Flat Done Ledger

- [x] Read repo instructions and loaded `worktree-flow` earlier in this thread.
- [x] Created task worktree and branch.
- [x] Inspected current `debug-windows.cmd` and DebugHost startup args.
- [x] Patch launcher.
- [x] Run available validation.
- [x] Prepare local handoff commit.

## Validation Evidence

- passed: `git diff --check`.
- passed: conflict-marker scan over edited Markdown/CMD files.
- not run: Windows GUI execution of `debug-windows.cmd`; requires the user's Windows PowerShell/UNC session.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows DebugHost launch proof | Proving the Windows GUI actually opens from the user's PowerShell/UNC scenario | Run `debug-windows.cmd` in Windows and observe DebugHost window/diagnostics endpoint | The agent shell is WSL/Linux and cannot interact with the user's Windows GUI session | Static script fix plus WSL-safe checks; ask user to rerun if live proof is needed | User reported failure screenshot | Open until user reruns | Provide exact rerun command and endpoint to check |
