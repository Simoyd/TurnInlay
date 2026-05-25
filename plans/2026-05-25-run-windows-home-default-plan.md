# 2026-05-25 run-windows home default plan

## Scope

Fix the Zellij SampleHost Windows launcher/default startup path so a no-workspace launch uses the Windows user home directory instead of inheriting CMD's `C:\Windows`/`C:\Windows\System32` fallback when invoked from PowerShell against the WSL UNC checkout.

## Investigation

- `run-windows.cmd` captured `%CD%` before entering the repo root and passed it as `--workspace` when no arguments were supplied.
- CMD cannot reliably preserve a UNC current directory when launched from PowerShell, so `%CD%` can become a Windows directory before the script reaches the app.
- `ZellijSampleHostSettings.FromArgs(args)` also used `Directory.GetCurrentDirectory()` as the no-workspace app default, so the app could repeat the same bad fallback if the launcher did not supply `--workspace`.

## Plan

1. Change `run-windows.cmd` no-argument behavior to pass `%USERPROFILE%` as the default workspace, with a `HOMEDRIVE`/`HOMEPATH` fallback and a visible failure if no home path can be resolved.
2. Change Zellij SampleHost app startup defaults to resolve the default workspace from `Environment.SpecialFolder.UserProfile` rather than process current directory.
3. Keep explicit `--workspace` and first positional workspace behavior unchanged.
4. Add focused tests for the new home-default resolver and retained explicit workspace parsing.
5. Update launcher documentation and validate without launching the interactive Windows UI.

## Flat Done Ledger

- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-home-dir-default` on branch `ai/home-dir-default` from `origin/dev`.
- [x] Investigated `run-windows.cmd`, `ZellijSampleHostSettings`, `Program`, and existing Zellij SampleHost tests.
- [x] Patched launcher/app/test/docs.
- [x] Ran focused validation: initial parallel build attempt hit an `OpenCodeAvalonia.Controls.pdb` file-in-use race; reran focused tests with `-m:1` and passed 5 tests.
- [x] Ran fast solution validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed.
- [x] Ran diff hygiene checks: `git diff --check`, unresolved-conflict check, and conflict-marker scan passed.
- [x] Prepared local task-branch handoff; commit created as the final repository handoff step after this ledger update.

## Manual Blocker And Bypass Ledger

- Interactive Windows UI launch is not run by the agent per repo policy; validation is limited to source/tests unless the operator performs manual `run-windows.cmd` smoke.
