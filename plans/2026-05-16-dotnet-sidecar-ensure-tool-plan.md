# .NET Sidecar Ensure Tool Plan

Date: 2026-05-16

## Purpose

Replace the current non-Windows `pwsh` dependency in the dev-sidecar ensure path with a repo-owned .NET console tool while preserving the custom-sidecar-only, current-RID, provenance-stamped validation model.

This is an implementation handoff plan for a follow-up workflow agent after compaction. It does not implement the tool in this planning slice.

## Background

- Current DebugHost and Zellij SampleHost Debug builds call `scripts/ensure-opencode-dev-sidecar.ps1` after `Build` when `OpenCodeAvaloniaEnsureDevSidecar=true`.
- The sample project files choose `powershell` on Windows and `pwsh` everywhere else.
- Linux/WSL `Risk=RuntimeSidecar` proof is currently blocked in this environment because `pwsh` is not installed, so the DebugHost build cannot stage the Linux current-RID custom sidecar.
- Installing `pwsh` remains the fastest immediate operator unblock, but the durable repo shape should not require PowerShell just to run .NET-side validation on non-Windows.
- Bun remains the OpenCode compiler. The proposed .NET tool should orchestrate git/submodule checks, current-RID layout, identity/provenance hashing, cache/app-local copy, and validation, then shell out to Bun only when the selected sidecar needs building.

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

`run-windows.cmd` and `debug-windows.cmd` currently run the PowerShell ensure script directly before `dotnet run` so failures are visible, then pass `OpenCodeAvaloniaEnsureDevSidecar=false` to avoid duplicate hidden MSBuild bootstrap.

The implementation should either:

1. update the launchers to call the new .NET ensure tool directly, then keep the duplicate-target disable behavior; or
2. let `dotnet run` invoke the sample MSBuild target directly only if failures remain equally visible and no duplicate work occurs.

Prefer option 1 for continuity with the current launcher diagnostics model.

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
| WSL PowerShell dependency | Linux/current-RID sidecar proof blocked by missing `pwsh` under the current script flow | Either install `pwsh` for immediate validation or implement this .NET tool | Agent cannot install system packages without explicit operator approval; repo-side fix needs implementation work | Implement .NET ensure tool; do not fake/skip live sidecar proof | User asked to plan the .NET tool route | Open | Workflow agent implements this plan or operator installs `pwsh` as temporary unblock. |
| Windows launcher runtime proof | Ensure the new tool preserves Windows-from-WSL launcher behavior | User/operator Windows GUI smoke if launcher behavior changes | WSL agent cannot observe Windows GUI state | Keep script behavior equivalent; record Windows proof as deferred unless user runs it | User said Windows manual testing will happen closer to RC | Deferred | Do not claim final Windows/WU11 proof until manual evidence is accepted. |
| Bun/toolchain availability | OpenCode sidecar compile requires Bun and git/submodule availability | Bun and Git available in the task environment | Agent can detect missing tools but should not install global tools without approval | Fail loudly with actionable message, same as current script | Not yet requested | Unknown | Implementation validation reports blocked if tools are missing. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Capture user direction | Complete | User asked to replace the PowerShell ensure dependency with a .NET console-tool plan for a later workflow agent. |
| Add structured handoff plan | Complete | This file. |
| Update plan routing | Complete | `plans/README.md` points to this plan. |
| Implementation | Pending | Follow-up workflow agent should implement. |
| Validation of implementation | Pending | Use validation plan above after code changes. |
| Commit planning handoff | Complete | Final response records the local task-branch commit hash. |

## Planning-Slice Validation

- Passed: `git diff --check` returned no output.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over Markdown returned no files.
- Reviewed: `git status --short` and `git diff --stat` showed only `plans/README.md` plus this new plan for this planning slice.
- Product build/tests: not applicable because this slice only adds a plan and routing row.
