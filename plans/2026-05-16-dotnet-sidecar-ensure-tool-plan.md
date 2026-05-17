# .NET Sidecar Ensure Tool Plan

Date: 2026-05-16

## Purpose

Replace the current non-Windows `pwsh` dependency in the dev-sidecar ensure path with a repo-owned .NET console tool while preserving the custom-sidecar-only, current-RID, provenance-stamped validation model.

The first commit on this plan was a planning handoff. This task implemented the tool and records the implementation/validation state below.

## Background

- Before this implementation, DebugHost and Zellij SampleHost Debug builds called `scripts/ensure-opencode-dev-sidecar.ps1` after `Build` when `OpenCodeAvaloniaEnsureDevSidecar=true`.
- Before this implementation, the sample project files chose `powershell` on Windows and `pwsh` everywhere else.
- Linux/WSL `Risk=RuntimeSidecar` proof was blocked in this environment because `pwsh` was not installed, so the old DebugHost build could not stage the Linux current-RID custom sidecar.
- This implementation removes `pwsh` from the normal sample Debug-build sidecar ensure path. Bun remains the OpenCode compiler and is still required on cache misses.
- The .NET tool now orchestrates git/submodule checks, current-RID layout, identity/provenance hashing, cache/app-local copy, and validation, then shells out to Bun only when the selected sidecar needs building.

## Scope

Implement a small repo-owned .NET console project for dev-sidecar ensure, wire sample Debug builds to invoke it, and keep the existing PowerShell script only as a temporary compatibility path or remove it if parity is proven in the same task.

Required behavior parity with the current script:

- verify the repository root and parent-recorded `upstream/opencode` gitlink;
- initialize/update `upstream/opencode` only inside the assigned task worktree;
- reject tracked local changes inside `upstream/opencode` before building a repo-recorded dev sidecar;
- compute current RID for Windows/Linux/macOS `x64`/`arm64` where current policy allows metadata;
- map RID to exact upstream `dist` folder and executable name;
- preserve default dev version `1.14.24-avalonia.dev` and `OPENCODE_AVALONIA_DEV_SIDECAR_VERSION` override semantics if still needed;
- build identity from parent gitlink, upstream commit, upstream package version, RID, configuration, expected commands, and input file hashes;
- reuse cache only when the stamp identity and executable hash match;
- run `bun install --frozen-lockfile --ignore-scripts` and `bun run build --single --baseline --skip-install` with `OPENCODE_VERSION` when rebuild is needed;
- validate that the exact expected executable exists and reports the expected custom version;
- copy the executable to app-local `runtimes/<rid>/native/<executable>`;
- write cache and app-local stamp JSON with the existing schema or a consciously versioned compatible schema;
- apply executable permission on non-Windows;
- fail loudly with actionable messages; do not fall back to official sidecars, ambient `PATH`, old caches, or skipped proof.

## Non-Goals

- Do not change selected custom sidecar identity or version policy.
- Do not add official sidecar, ambient `PATH`, arbitrary custom suffix, dynamic sidecar negotiation, package-managed acquisition, or multi-RID RC publication.
- Do not re-enable CI triggers or create release packaging evidence in this task.
- Do not use fake servers as a substitute for live current-RID artifact proof.
- Do not implement a Bash duplicate of the PowerShell script unless the .NET tool route proves impossible.
- Do not require Windows manual smoke for the Linux tool migration itself; keep Windows manual proof for RC closeout unless the implementation touches Windows launcher behavior materially.

## Proposed Project Shape

Preferred path:

```text
tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj
tools/OpenCodeAvalonia.SidecarEnsure/Program.cs
```

Alternative if repo conventions prefer source-like placement:

```text
src/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj
```

Preferred project settings:

- `TargetFramework` = `net10.0`.
- `IsPackable=false`.
- no dependency on product runtime assemblies for the first pass unless sharing code is clearly worth it;
- keep logic boring and procedural: parse args, inspect environment, run external tools, copy/stamp files.

Suggested CLI:

```text
dotnet run --project tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj -- \
  --target-dir <sample bin output> \
  --configuration Debug
```

Optional flags:

- `--force`
- `--repo-root <path>` only if needed for robust MSBuild invocation
- `--dev-version <version>` as explicit form of the current env override

## MSBuild Integration Plan

Update both sample project files:

- `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj`
- `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`

Replace or gate the PowerShell host properties and `Exec` command with a .NET invocation that runs after Debug build.

Implementation caution:

- Avoid recursive restore/build surprises when invoking a repo tool from a sample build.
- Prefer invoking a built tool executable if a safe target dependency is straightforward; otherwise use `dotnet run --project ... --no-restore` only after proving restore/build ordering.
- Keep `OpenCodeAvaloniaEnsureDevSidecar=false` as the supported opt-out for tests and packaging-like builds.
- Preserve high-importance stdout/stderr so sidecar failures are visible from `dotnet build` and Windows launchers.

## Windows Launcher Impact

Before this implementation, `run-windows.cmd` and `debug-windows.cmd` ran the PowerShell ensure script directly before `dotnet run` so failures were visible, then passed `OpenCodeAvaloniaEnsureDevSidecar=false` to avoid duplicate hidden MSBuild bootstrap.

The implementation should either:

1. update the launchers to call the new .NET ensure tool directly, then keep the duplicate-target disable behavior; or
2. let `dotnet run` invoke the sample MSBuild target directly only if failures remain equally visible and no duplicate work occurs.

Prefer option 1 for continuity with the current launcher diagnostics model.

Implemented option 1: both Windows launchers now run `dotnet run --project tools\OpenCodeAvalonia.SidecarEnsure\OpenCodeAvalonia.SidecarEnsure.csproj ...` directly, then keep `OpenCodeAvaloniaEnsureDevSidecar=false` for the sample launch.

## Implementation Result

- Added `tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj` and `Program.cs` as a non-packable `net10.0` console tool.
- Added the tool project to `OpenCodeAvalonia.sln` under a new `tools` solution folder.
- Replaced `OpenCodeAvaloniaPowerShellHost` / `pwsh` sample build wiring with a non-reference `ProjectReference` to the tool and a post-build `dotnet <built-tool-dll>` invocation.
- Updated `run-windows.cmd` and `debug-windows.cmd` to pre-run the .NET tool visibly before the sample `dotnet run`, preserving the duplicate ensure-target opt-out.
- Retained `scripts/ensure-opencode-dev-sidecar.ps1` as a legacy compatibility artifact; current docs no longer route normal sample Debug builds or Windows launchers through it.
- Updated current docs: `README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/README.md`, `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/test-selection.md`, and `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`.
- Hardened live runtime smoke workspaces so file-search proof uses non-ignored temp workspaces and the shell-command isolation test uses deterministic `/bin/sh` on non-Windows instead of depending on the agent user's login shell profile.

## Implementation Review Lanes

| Lane | Task/session | Mode | Scope | Verdict used by coordinator |
| --- | --- | --- | --- | --- |
| Sidecar contract parity | `session-id-1084` | Read-only `investigate` | Current PowerShell script, sidecar decisions, runtime resolver/provenance expectations | Preserve app-local layout, exact dev version/stamp fields consumed by resolver, parent gitlink/upstream commit checks, current-RID dist names, Bun commands, cache identity/hash checks, and fail-closed behavior. |
| Build wiring | `session-id-1083` | Read-only `investigate` | Solution/project/MSBuild and Windows launcher integration | Use a solution-owned tool project, non-reference sample `ProjectReference`, built-tool `dotnet <dll>` invocation from MSBuild, top-level launcher `dotnet run --project` invocation, and keep `OpenCodeAvaloniaEnsureDevSidecar=false` opt-out. |
| Final implementation review | `session-id-1082` | Read-only `investigate` | Implemented tool, build wiring, launcher wiring, runtime stamp expectations, and validation ledger | Conditional pass for commit; no identity/stamp/layout/recursion/hidden-failure blocker found. Review noted live proof still blocked by missing Bun and requested the `current-state.md` date update, which was applied. |

## Suggested Implementation Work Units

1. **Research current script contract**
   - Read `scripts/ensure-opencode-dev-sidecar.ps1`, sample `.csproj` targets, Windows launchers, `docs/playbooks/test-selection.md`, current sidecar decisions, and runtime resolver stamp expectations.
   - Record any behavior that should intentionally change before coding.

2. **Add the .NET console tool**
   - Implement command-line parsing and core procedural flow.
   - Use `System.Diagnostics.Process` for `git`, `bun`, built sidecar version check, and `chmod` if needed.
   - Use `System.Text.Json` for deterministic enough stamp JSON; preserve property names expected by current docs/tests.
   - Use `SHA256.HashData` for file/string hashes.

3. **Wire sample builds and launchers**
   - Replace non-Windows `pwsh` requirement in sample Debug build ensure path.
   - Update Windows launchers if they call the old script directly.
   - Keep `OpenCodeAvaloniaEnsureDevSidecar=false` test opt-out intact.

4. **Update docs and active plan evidence**
   - Update README run/debug notes, `docs/playbooks/test-selection.md`, `docs/playbooks/agent-workflow-scripts.md`, `docs/architecture/current-state.md` if live truth changes, and this plan.
   - Remove or mark the PowerShell script as legacy only if the implementation actually stops using it.

5. **Validation and handoff**
   - Validate in the task worktree, not the protected root.
   - Commit the implementation on the task branch after validation.

## Validation Plan For Implementation

Minimum source/build validation:

- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- focused build of the new sidecar ensure tool project
- focused tests for any new pure helpers if split into testable units
- `git diff --check`
- conflict-marker scan

Sidecar ensure validation on Linux/WSL:

1. Build DebugHost with sidecar ensure enabled from the implementation worktree:

   ```bash
   dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -c Debug
   ```

2. Verify the app-local Linux native path exists, expected default:

   ```text
   samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode
   ```

3. Run strict live sidecar proof:

   ```bash
   OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT="<DebugHost bin>/runtimes/linux-x64/native" \
   OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 \
   dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false
   ```

Recommended compatibility validation:

- Rerun DebugHost and ZellijSampleHost builds with `-p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- If Windows launcher scripts are touched, run source/syntax review in WSL and defer actual Windows GUI smoke to user/manual proof unless the user explicitly runs it now.
- If the old `.ps1` is retained, no need to prove it still works unless docs still route normal flow through it.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| WSL PowerShell dependency | Linux/current-RID sidecar proof blocked by missing `pwsh` under the old script flow | Implement this .NET tool | Agent cannot install system packages without explicit operator approval; repo-side fix needed implementation work | Implemented .NET ensure tool; no fake/skip live proof | User requested implementation | Closed for normal sample Debug builds | DebugHost and Zellij ensure-enabled builds now reach the .NET tool and fail on missing Bun, not missing `pwsh`. |
| Windows launcher runtime proof | Ensure the new tool preserves Windows-from-WSL launcher behavior | User/operator Windows GUI smoke if launcher behavior changes | WSL agent cannot observe Windows GUI state | Keep script behavior equivalent; record Windows proof as deferred unless user runs it | User said Windows manual testing will happen closer to RC | Deferred | Do not claim final Windows/WU11 proof until manual evidence is accepted. |
| Bun/toolchain availability | Live current-RID sidecar compile and `Risk=RuntimeSidecar` proof require Bun on cache misses | Bun available to the validation process | Agent can detect missing tools but should not install global tools without approval | No bypass used; validation used `PATH="/home/operator/.bun/bin:$PATH"` because non-interactive shell PATH did not include Bun by default | User provided Bun setup evidence | Closed for this WSL proof | Bun `1.3.14` was used to build and validate the Linux current-RID app-local dev sidecar. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Capture user direction | Complete | User asked to replace the PowerShell ensure dependency with a .NET console-tool plan for a later workflow agent. |
| Add structured handoff plan | Complete | This file. |
| Update plan routing | Complete | `plans/README.md` points to this plan. |
| Implementation | Complete | Added `tools/OpenCodeAvalonia.SidecarEnsure`, solution entry, sample build integration, launcher integration, and docs updates in this task branch. |
| Source/build validation | Complete | Tool build, opt-out DebugHost build, solution build with `OpenCodeAvaloniaEnsureDevSidecar=false`, and serialized fast suite passed after exact reruns of intermittent failures. |
| Sidecar live artifact validation | Complete | Ensure-enabled DebugHost built/staged the Linux current-RID dev sidecar with Bun `1.3.14`, Zellij ensure-enabled build reused the cache and copied app-local, and `Risk=RuntimeSidecar` passed against the DebugHost app-local artifact. |
| Commit planning handoff | Complete | Final response records the local task-branch commit hash. |
| Commit validation closeout | Complete | Coordinator created the validation/test-hardening commit; final response records the hash. |

## Implementation-Slice Validation

- Passed: `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj -c Debug`.
- Passed: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -c Debug -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` before later test hardening.
- Passed: `dotnet run --project tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj -- --help`.
- Blocked: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -c Debug` invoked the .NET tool, initialized `upstream/opencode`, then failed with `Required tool 'bun' was not found`.
- Blocked: `dotnet build samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj -c Debug` invoked the .NET tool, then failed with `Required tool 'bun' was not found`.
- Blocked/not run: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false` was not run because the ensure-enabled DebugHost build could not produce the app-local Linux current-RID sidecar without Bun.
- Passed after Bun was added to PATH: `PATH="/home/operator/.bun/bin:$PATH" bun --version` reported `1.3.14`.
- Passed after Bun was added to PATH: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -c Debug` built the Linux `linux-x64` dev sidecar, wrote the cache stamp, and refreshed `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`.
- Passed: executable/stamp check for `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`; `opencode --version` reported `1.14.24-avalonia.dev`.
- Failed, then fixed: first `Risk=RuntimeSidecar` run failed in `CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated` because runtime smoke workspaces lived under repo-local ignored `artifacts/` and file search returned no results. The test helper now creates those live smoke workspaces under temp.
- Timed out, then fixed: exact reruns of `CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated` hung because upstream shell execution used the agent user's login shell profile. The test now pins non-Windows live shell-command proof to `/bin/sh` when available and waits for the own-session transcript event instead of assuming it has already fired.
- Passed: exact rerun of `CrossWorkspaceBuiltInRuntimeSessionsShareOneSelectedSidecarProcessAndKeepCatalogsIsolated` after the live smoke test hardening.
- Failed once, exact rerun passed: `Risk=RuntimeSidecar` later failed in `CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider`; exact rerun passed, then the full risk group was rerun.
- Passed: `PATH="/home/operator/.bun/bin:$PATH" OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=".../samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native" OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 17 runtime sidecar tests.
- Passed: `PATH="/home/operator/.bun/bin:$PATH" dotnet build samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj -c Debug` reused the current Linux sidecar cache and refreshed the Zellij app-local sidecar.
- Failed during parallel fast-suite reruns, exact reruns passed: intermittent `RuntimeRejectsWorkBoundaryFinalOutputThatDuplicatesToolPreamble`, `MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments`, `DiagnosticsLogExportRedactsBearerToken`, `CommandPaletteOpensWithCtrlPAndInvokesControlLocalRuntimeActions`, and `ImportedSnapshotMessagesParticipateInRuntimeActionVisibilityAndUndoTargeting` failures each passed when rerun by exact name.
- Passed: serialized fast suite `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1` passed across Core, Runtime, Controls, DebugHost, and ZellijSampleHost tests.
- Passed: `git diff --check` returned no output after implementation/docs updates.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over Markdown/C#/project/launcher/solution files returned no files.
- Reviewed: targeted stale PowerShell wording scan found only this implementation record, older historical plans, and a submodule publication reference; current docs and build/launcher files no longer route normal sample Debug builds through PowerShell.

## Planning-Slice Validation

- Passed: `git diff --check` returned no output.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over Markdown returned no files.
- Reviewed: `git status --short` and `git diff --stat` showed only `plans/README.md` plus this new plan for this planning slice.
- Product build/tests: not applicable because this slice only adds a plan and routing row.
