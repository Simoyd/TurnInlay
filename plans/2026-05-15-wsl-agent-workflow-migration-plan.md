# 2026-05-15 WSL Agent Workflow Migration Plan

> **Correction, 2026-08-24:** This is historical execution evidence, not current workflow authority. Its claims that `/home/operator/source/repos/OpenCodeAvalonia` existed in this environment and that the user explicitly requested that root-`dev` path are false for the user's only development system. Current authority uses `$HOME/source/repos/OpenCodeAvalonia` and `$HOME/source/repos/worktrees`; follow `AGENTS.md`, current decisions, and current playbooks instead of the path and user-request assertions preserved below.

## Scope

Migrate the active OpenCodeAvalonia development workflow to WSL-first operation in this dev environment.

Requested implementation slice:

- Make the WSL root checkout on `dev` the working migration surface for this one bootstrap task, per explicit user instruction.
- Update active workflow docs to reference the reusable `worktree-flow` skill instead of duplicating generic protected-root/task-worktree/merge/cleanup procedure.
- Preserve OpenCodeAvalonia-specific facts in repo docs: WSL root, WSL worktree parent, integration ref, task branch naming, validation commands, product boundaries, and runtime sidecar caveats.
- Add Windows app launchers for running SampleHost and DebugHost from Windows against the WSL checkout.
- Add WSL-first line-ending policy.
- Validate docs/script changes honestly and locally commit the migration changes on the root `dev` branch.

## Explicit Bootstrap Exception

This migration is being implemented directly in the WSL root checkout:

```text
/home/operator/source/repos/OpenCodeAvalonia
```

The user explicitly requested this root-`dev` migration approach so the repo can move away from the old Windows-hardcoded worktree policy. Normal future implementation work should use the WSL-first `worktree-flow` policy documented by this migration.

The existing Windows checkout at `C:\Users\operator\source\repos\OpenCodeAvalonia` and its `/mnt/c/...` view are out of scope and must not be touched by this task.

## Target Repo-Specific Workflow Facts

| Item | Current value |
| --- | --- |
| Protected WSL root | `/home/operator/source/repos/OpenCodeAvalonia` |
| WSL task worktree parent | `/home/operator/source/repos/worktrees` |
| Integration authority | `origin/dev` |
| Protected root branch | local `dev` |
| Task branches | short `ai/<slug>` names |
| Durable handoff | local task-branch commit for normal future work |
| Reusable workflow authority | `worktree-flow` skill |
| Windows validation surface | repo-local `.cmd` launchers executed from Windows against the WSL checkout |

## Read-Only Review Lanes

| Lane | Task/session | Scope | Synthesis |
| --- | --- | --- | --- |
| Docs cleanup scope | `session-id-1096` | Active workflow authority docs and stale Windows-hardcoded paths | Edit active docs (`AGENTS.md`, workflow playbooks, docs indexes/current-state, selected active decisions); leave broad dated plans as historical evidence. Keep repo-specific WSL facts while moving generic procedure to `worktree-flow`. |
| Launcher/artifact scope | `session-id-1095` | Windows `.cmd` launchers, artifact isolation, sidecar risks | Use pure CMD launchers with `pushd "%~dp0"`, temp artifact roots, explicit Windows PowerShell host for project sidecar target, and preserve exit codes. Update run/debug docs. |
| Validation/line-ending scope | `session-id-1094` | Required validation, active plan, line endings, manual proof states | Add repo-local plan with ledger, run docs/script validation, keep LF-first `.gitattributes`, and report Windows GUI proof as not run/blocked unless observed or manually accepted. |
| Workflow diff review | `session-id-1093` | Read-only review of workflow-policy docs after implementation | No blocking authority contradictions found; recommended validation/handoff and noted Windows GUI proof remains open. |
| Launcher diff review | `session-id-1092` | Read-only review of `.cmd`, `.gitattributes`, and run/debug docs after implementation | Found README current-directory invocation polish and RuntimeSidecar artifact-path clarification; both fixes were applied before validation. |
| External temp-plan closeout review | `session-id-1087` | Read-only comparison of `/home/operator/source/repos/OpenCodeAvalonia-wsl-migration-plan.md` against current repo docs | Found two small forward facts to preserve: helper defaults still name retired Windows paths, and CRLF exceptions should remain proof-only. Identified stale parent-plan implementation details not to carry forward. |
| External temp-plan deletion readiness | `session-id-1086` | Read-only readiness review for deleting the parent-directory temporary migration plan | Recommended delete/readiness: repo-local plan and active docs carry the current workflow; outstanding manual items are already tracked locally. |

## Flat Done Ledger

| Item | Status | Evidence / Notes |
| --- | --- | --- |
| Clone WSL repo on `dev` | Complete | `/home/operator/source/repos/OpenCodeAvalonia`, branch `dev`, initial clean status. |
| Record bootstrap exception | Complete | This plan documents explicit root-`dev` migration exception. |
| Run read-only review lanes | Complete | Three investigate lanes listed above. |
| Add WSL-first `.gitattributes` | Complete | Added LF-default text policy plus binary exceptions. |
| Add Windows app launchers | Complete | Added `run-windows.cmd` and `debug-windows.cmd` with `pushd`, temp artifact roots, Windows `dotnet`, sidecar ensure enabled, and exit-code preservation. |
| Improve Windows launcher diagnostics after manual failure | Complete | Manual Windows smoke exposed hidden `EnsureOpenCodeDevSidecar` failure details. The sample project MSBuild hooks now print sidecar script stdout/stderr at high importance, and the sidecar script emits an actionable `safe.directory` hint when Windows Git rejects the WSL checkout as dubious ownership. |
| Move sidecar bootstrap diagnostics out of MSBuild capture | Complete | Manual rerun showed `dotnet run` still hid the PowerShell script output. `run-windows.cmd` and `debug-windows.cmd` now run `ensure-opencode-dev-sidecar.ps1` directly before `dotnet run`, fail fast with the script's visible console output, and disable the duplicate MSBuild sidecar target for the app launch. |
| Normalize Windows `pushd` UNC drive mapping | Complete | Manual rerun exposed a false repo-root mismatch: `pushd` mapped the WSL UNC checkout to `Z:`, while Windows Git reported `//wsl.localhost/...`. The sidecar script now compares normalized paths and resolves mapped filesystem drives through their `DisplayRoot` before enforcing the repo-root check. |
| Avoid Windows Bun install on WSL UNC checkout | Complete | Manual rerun exposed a Bun 1.3.14 internal assertion failure while running `bun install` directly in the WSL UNC checkout. The sidecar script now copies the pinned `upstream/opencode` source to a Windows-local temp build workspace for Bun install/build on Windows, excluding generated/heavy directories, then copies the built current-RID sidecar into the app-local artifacts. |
| Replace Windows temp-copy implementation | Complete | Manual rerun exposed a PowerShell path-binding failure in the first temp-copy helper. The helper now recursively copies through `Get-ChildItem`/`Copy-Item` with explicit excluded directory names instead of `robocopy` or wildcard literal paths. |
| Shorten Windows Bun temp build path | Complete | Manual rerun exposed Bun `ENAMETOOLONG` failures while installing dependencies under `%TEMP%\OpenCodeAvalonia\opencode-sidecar-build\...`. The Windows build workspace now uses `%TEMP%\oca-b\<shortHash>\s` to reduce path length before requiring machine-wide long path settings. |
| Simplify active workflow docs to reference `worktree-flow` | Complete | Pruned and rerouted `AGENTS.md`, workflow playbooks, docs indexes/current-state, and selected decisions to `worktree-flow` plus WSL repo parameters. |
| Update run/debug docs for Windows-from-WSL launchers | Complete | Updated README, repo map, DebugHost diagnostics playbook, test-selection sidecar path note, and Zellij sample README. |
| Close out parent temporary migration plan | Complete | Reviewed `/home/operator/source/repos/OpenCodeAvalonia-wsl-migration-plan.md` with two read-only lanes, folded remaining useful facts into repo docs, and classified the external temp plan as ready to delete. |
| Validate docs/scripts | Complete | `git diff --check` passed; conflict-marker scans over Markdown/CMD returned no files; stale active Windows worktree/root scans over `AGENTS.md` and `docs/playbooks` returned no files; `worktree-flow`, WSL parameters, and launcher references were found in active docs; status/diff/stat reviewed. |
| Commit root-`dev` migration changes | Complete | Local commit created on `dev`; no push performed. Final commit hash is reported in the handoff response. |

## Validation Evidence

| Check | Result | Evidence |
| --- | --- | --- |
| `git diff --check` | Passed | No output. |
| Conflict-marker scan | Passed | `^(<<<<<<<|=======|>>>>>>>)` scan over edited Markdown/CMD returned no files. |
| Active Windows-path stale scan | Passed with intended historical exceptions | No stale `C:\Users\operator\source\repos\...` matches in `AGENTS.md` or `docs/playbooks`; remaining docs matches are historical/platform-specific or manual evidence. |
| `worktree-flow` agreement scan | Passed | Active docs route generic workflow to `worktree-flow` and keep WSL repo parameters in `AGENTS.md`. |
| Launcher reference scan | Passed | `run-windows.cmd` and `debug-windows.cmd` are documented in README, repo map, workflow script playbook, DebugHost diagnostics playbook, current-state, and sample README. |
| CMD source review | Passed source review; runtime not run | `.cmd` files use `pushd "%~dp0"`, temp artifact roots, Windows `dotnet`, sidecar ensure settings, argument pass-through, `popd`, and exit-code preservation. |
| Diagnostic build hook validation | Passed | `dotnet build samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj /p:OpenCodeAvaloniaEnsureDevSidecar=false` and `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj /p:OpenCodeAvaloniaEnsureDevSidecar=false` passed, proving the changed project XML loads and builds when sidecar bootstrap is disabled. |
| Launcher direct-bootstrap source review | Passed source review; runtime not run | `.cmd` launchers now compute the expected artifacts-path target directory, call `ensure-opencode-dev-sidecar.ps1` directly with visible console output, preserve failure exit code, then run `dotnet run` with `OpenCodeAvaloniaEnsureDevSidecar=false` to avoid duplicate hidden MSBuild bootstrap. |
| Windows-local Bun build workspace review | Passed source review; runtime not run | On Windows cache misses, `ensure-opencode-dev-sidecar.ps1` now mirrors `upstream/opencode` to `%TEMP%\oca-b\<shortHash>\s`, excludes `.git`, `node_modules`, `dist`, and known generated directories, runs Bun there, and still validates/copies the exact built current-RID executable. |
| PowerShell syntax validation | Blocked | `pwsh` is not installed in the WSL agent environment, so the updated `ensure-opencode-dev-sidecar.ps1` could not be parser-validated locally; the Windows launcher smoke remains the runtime proof path for this script. |
| Windows GUI launch proof | Passed by manual user observation | User-provided screenshots confirmed `run-windows.cmd` opened the Zellij SampleHost, built/copied the Windows sidecar, and ran a session/tool flow; user-provided screenshots also confirmed `debug-windows.cmd` opened DebugHost and ran a session/tool flow. |
| Product build/tests | Not applicable | Product code/contracts/build/test files were not changed; this task changed docs, line-ending policy, and launch wrappers. |

## Validation Plan

- `git diff --check`
- conflict-marker scan over edited docs/scripts
- targeted stale/agreement scans for old Windows-hardcoded active workflow authority, `worktree-flow`, WSL root/worktree facts, and new launcher names
- `git status --short`, `git diff --name-only`, and `git diff --stat` review
- CMD syntax/source review for `run-windows.cmd` and `debug-windows.cmd`
- Windows GUI launcher proof: not run by the WSL agent unless a Windows command can be safely executed and observed; otherwise hand exact commands to the user/operator and report as `not run` or `blocked` as appropriate
- Product .NET tests: not applicable if only docs, launchers, and line-ending policy change; launchers are runtime convenience scripts and require Windows-side smoke proof rather than WSL product tests

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows GUI launcher proof | Proof that SampleHost and DebugHost actually open from Windows PowerShell via WSL UNC path | User/operator may need to run the `.cmd` files from Windows and report the result | WSL agent cannot directly observe the user's Windows GUI context | Implement launchers from code/docs evidence; use user-provided screenshots as the manual QA checkpoint | User provided screenshots and stated both launchers look good | Closed | No further action for WSL migration launcher proof unless behavior regresses |
| Windows Git dubious ownership | Sidecar bootstrap Git checks must run from Windows against the WSL checkout | User/operator must trust either the repo path or a parent pattern in Windows Git global config | The WSL agent must not mutate the user's Windows global Git config | User can run `git config --global --add safe.directory "//wsl.localhost/Ubuntu-24.04/home/operator/source/repos/*"` or a narrower repo/submodule pair | Successful Windows launcher smoke implies the needed trust entry or equivalent state is present | Closed for this environment | No further action unless Windows Git reports dubious ownership again |

## Current Notes

- Do not touch `/mnt/c/Users/operator/source/repos/OpenCodeAvalonia`.
- Do not add broad helper layers unless required by validation failures.
- Do not claim `run-windows.cmd` or `debug-windows.cmd` passed Windows GUI proof unless that exact proof is observed or accepted through a manual QA checkpoint.
