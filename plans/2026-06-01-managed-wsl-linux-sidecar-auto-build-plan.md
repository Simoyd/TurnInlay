# Managed WSL Linux Sidecar Auto-Build Plan

Date: 2026-06-01

## Status

- Phase: planning only.
- Branch context: follows `ai/wsl-windows-sidecar-investigation` after the managed Ubuntu WSL source path and post-merge launcher/package fixes landed.
- Problem: `run-windows.cmd` and `debug-windows.cmd` now request the managed WSL `linux-x64` package asset, but `OpenCodeAvalonia.SidecarEnsure` still fails when the repo-local Linux sidecar executable cache is missing. That leaves a hidden manual prerequisite for the exact Windows smoke the user wants to run.
- Desired outcome: from a Windows dev/smoke launcher, the tool must build the repo-selected Linux `linux-x64` custom OpenCode sidecar automatically when the packaged WSL asset source is missing, then package it into the app output before the host launches.
- Support posture: this plan removes the hidden dev-smoke packaging prerequisite. It does not by itself prove live managed WSL runtime startup, GUI behavior, or cleanup.

## Human Decisions

Locked by current user clarification:

- The Windows dev/smoke launcher route must not require the operator to manually prebuild or manually point at the Linux sidecar executable.
- The script/tooling should do the build work automatically when possible and fail with a clear actionable error only for real external prerequisites.

Default assumptions unless explicitly changed:

- The app/tool still does not install WSL or Ubuntu. Existing WSL 2 Ubuntu with a non-root default user remains required.
- The auto-build path is development/smoke tooling only. Packaged runtime execution must still consume packaged immutable assets and must not depend on a repo checkout, Git, Bun, submodules, or wrapper scripts.
- Official/ambient OpenCode sidecars remain rejected. The auto-build must produce the repo-selected custom sidecar from the parent-recorded `upstream/opencode` gitlink.
- The tool may use WSL to build the Linux executable, but it must not mutate WSL system locations, shell profiles, global `PATH`, or the workspace.
- If WSL-side build tooling such as Bun is unavailable, the preferred implementation should either use a repo/tool-owned WSL-local dev-tool cache or fail with one clear message. It must not silently rely on undocumented operator setup.

## Goal

Running either top-level Windows launcher should have one coherent path:

1. Ensure/copy the Windows current-RID sidecar for the host output.
2. Ensure the Linux `linux-x64` sidecar executable exists for managed Ubuntu WSL packaging.
3. If the Linux executable is missing, build it automatically inside the selected Ubuntu WSL distro from the repo-recorded custom source.
4. Package the Linux executable into `opencode-runtime/linux-x64/opencode-linux-x64-baseline.tar.gz` plus `opencode-wsl-sidecar.manifest.json` in the app output.
5. Launch DebugHost or Zellij SampleHost only after both needed asset paths are ready or a clear external prerequisite failure has been reported.

## Non-Goals

- Do not restore the manual WSL external-server route.
- Do not install WSL, install Ubuntu, change distro defaults, use `sudo`, write root-owned files, or mutate shell startup files.
- Do not add official sidecar downloads, ambient `PATH` OpenCode fallback, old cache fallback, or arbitrary sidecar suffix acceptance.
- Do not make `OpenCodeControl` aware of sidecar build, package, endpoint, auth, process, or cache internals.
- Do not claim support readiness until live Windows+Ubuntu WSL startup/package/cleanup proof passes.

## Implementation Plan

### Phase 1: Make The Missing Linux Package Source A Build Trigger

- Extend `OpenCodeAvalonia.SidecarEnsure` so `--include-managed-wsl-package` and `--managed-wsl-package-only` no longer immediately fail when the default Linux package source is missing.
- Keep `--managed-wsl-package-source <path>` as an explicit override. When supplied, preserve current strict behavior: it must be a raw repo-selected Linux executable, not an archive.
- Add an explicit opt-out such as `--no-managed-wsl-auto-build` only if needed for tests/CI. The top-level Windows launchers should not use the opt-out.
- Update failure text from “build it yourself” to the real blockers: missing WSL, no Ubuntu distro, root default user, WSL 1, missing WSL build toolchain after allowed bootstrap/cache attempts, dirty/mismatched submodule, or build output mismatch.

### Phase 2: Select And Validate The Build Distro

- Reuse the managed Ubuntu WSL selection policy already planned/implemented for runtime where practical:
  - explicit distro option if added,
  - otherwise default Ubuntu distro if valid,
  - otherwise sole installed `Ubuntu*` distro,
  - otherwise fail clearly.
- Validate WSL 2, Ubuntu identity, and non-root user before building.
- Resolve `wsl.exe` through the hardened System32/Sysnative route for Windows tooling, not ambient `PATH`, to match managed WSL launch expectations.
- Keep build-target identity separate from runtime persisted execution target. The dev build distro is just where the Linux executable is built.

### Phase 3: Prepare A WSL-Local Build Workspace

- Do not build directly in the repo checkout, especially when the Windows launcher sees the repo through `\\wsl.localhost` or another Windows view.
- Create an app/tool-owned WSL-local build workspace under the selected distro user's cache, for example:
  - `${XDG_CACHE_HOME:-$HOME/.cache}/opencode-avalonia/dev-builds/<identity-hash>/source`
  - `${XDG_CACHE_HOME:-$HOME/.cache}/opencode-avalonia/dev-builds/<identity-hash>/output`
- Copy the parent-recorded `upstream/opencode` content into that build workspace with excludes for `.git`, `node_modules`, `dist`, `.turbo`, `.sst`, and known generated artifacts.
- Stamp the workspace with parent gitlink, upstream commit, dev version, excluded-name policy version, and source hash/identity so repeated launches can reuse a current WSL build workspace.
- If the parent submodule is missing, initialize/update it through the existing assigned checkout flow before copying. If tracked upstream changes exist, fail rather than packaging an unrecorded custom sidecar.

### Phase 4: Build The Linux Executable Inside WSL

- Invoke the same custom sidecar build shape inside the WSL build workspace for `linux-x64`:
  - install dependencies with frozen lockfile and ignored scripts where the upstream build supports it,
  - run the repo-selected Bun build command,
  - set `OPENCODE_VERSION` to the selected custom dev/release version,
  - require the produced executable path matching the `linux-x64` layout.
- Validate the produced executable inside WSL:
  - file exists,
  - executable bit is set,
  - `opencode --version` equals the selected custom version,
  - parent gitlink/provenance matches the repo-selected fork source commit,
  - output is not an official/ambient sidecar.
- Copy or stream the raw Linux executable back to the Windows-side dev cache path expected by `ResolveManagedWslPackageSource`, preserving enough metadata for the later tar packaging step to set executable mode.
- Then run the existing package step to create the runtime-compatible `tar.gz` and manifest in app output.

### Phase 5: Toolchain Handling Without Hidden Setup

The implementation must make the WSL-side Bun/toolchain behavior explicit. Acceptable paths, in preference order:

1. Use a repo/tool-owned WSL-local Bun/tool cache if already implemented or practical for this slice.
2. If the tool is allowed to bootstrap Bun for dev smoke, install it only under the app/tool-owned WSL cache, never system locations or shell profiles, and record/download/version/hash decisions before implementation.
3. If tool bootstrap is not accepted or not implemented, fail with one exact message naming the missing WSL-side tool and the command/environment needed. This is worse for “magic” but still better than a hidden Linux sidecar source prerequisite.

This phase needs an implementation-time decision. The current user direction strongly favors route 1 or 2 for the Windows launcher path.

### Phase 6: Wire Top-Level Launchers And MSBuild Targets

- `run-windows.cmd` and `debug-windows.cmd` should keep invoking `OpenCodeAvalonia.SidecarEnsure` before launching/building.
- The explicit `OpenCodeAvaloniaPackageManagedWslSidecar=true` MSBuild property should remain.
- Ensure the prewarm call and the MSBuild package target do not duplicate expensive Linux builds in one launcher run. Preferred shape:
  - prewarm builds/caches both Windows and Linux dev sidecars once,
  - MSBuild package target reuses the current Linux cache and only repacks/copies if needed.
- Keep artifact output under the existing launcher artifact root or repo-local ignored `artifacts/` cache. Do not write outside the repo/worktree/approved temp/dev artifact boundaries except the selected distro user's app/tool-owned WSL cache.

### Phase 7: Tests

Add source tests that do not require live GUI/server startup:

- Command parsing tests for the new auto-build/opt-out options.
- Package-source resolution tests:
  - explicit source still wins,
  - archive explicit source still rejected,
  - missing default source triggers auto-build path,
  - opt-out preserves clear fail-closed behavior.
- WSL invocation-shape tests with a fake process runner seam:
  - validates Ubuntu/WSL2/non-root checks,
  - copies source to WSL-local cache workspace,
  - runs frozen install/build command in WSL,
  - validates `--version`,
  - copies/streams the raw executable into the expected Linux cache,
  - avoids `sudo`, shell profile writes, `wsl --shutdown`, `wsl --terminate`, and broad process cleanup.
- Launcher tests proving `run-windows.cmd` and `debug-windows.cmd` use the auto-build-capable ensure route and no longer depend on a pre-existing Linux executable cache.
- Packaging tests proving the final app output still includes:
  - `opencode-runtime/linux-x64/opencode-linux-x64-baseline.tar.gz`,
  - `opencode-runtime/linux-x64/opencode-wsl-sidecar.manifest.json`.

### Phase 8: Validation

Source validation for implementation:

- Focused `SidecarEnsure` tests for auto-build and packaging.
- Focused launcher/script tests.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.

Live/manual validation before claiming the Windows smoke is ready:

- Run `run-windows.cmd` on Windows with the Linux sidecar cache deleted/absent.
- Verify the script builds the Linux sidecar automatically and then launches the Zellij SampleHost.
- Verify the app output contains the managed WSL archive/manifest.
- Select Windows/local and managed Ubuntu WSL targets and verify both startup paths.
- Keep `Risk=RuntimeSidecar` blocked until `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is supplied, unless the validation lane also provisions that artifact.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Existing WSL 2 Ubuntu distro | Required external prerequisite | The tool may validate and fail clearly, but it must not install WSL or Ubuntu. |
| Non-root default WSL user | Required external prerequisite | Build and runtime should fail clearly for root default users. |
| WSL-side Bun/toolchain | Open implementation decision | Preferred route is repo/tool-owned WSL-local cache or explicit bootstrap; hidden “install Bun yourself” setup is rejected for the desired launcher experience. |
| Network access for tool bootstrap | Conditional blocker | Only relevant if implementation chooses WSL-local Bun bootstrap. If unavailable, fail clearly and record the narrowed proof. |
| Live Windows launcher proof | Blocked/not run | Requires operator-authorized Windows execution. Agents must not launch GUI by default. |
| RuntimeSidecar risk proof | Blocked by artifact root unless separately supplied | Auto-building the WSL sidecar does not automatically satisfy current-RID runtime asset-root tests. |

## Done Ledger

- [x] Recorded the user clarification that Windows launchers must automatically build the Linux WSL sidecar when the package source cache is absent.
- [x] Classified the current issue as a dev/smoke tooling hidden-prerequisite gap, not a reusable-control or runtime public-contract gap.
- [x] Preserved current managed WSL constraints: no manual external WSL server, no WSL/Ubuntu install, no official/ambient sidecar fallback, no public sidecar internals on `OpenCodeControl`.
- [x] Defined the preferred auto-build sequence: validate Ubuntu WSL, prepare WSL-local build workspace, build repo-selected `linux-x64` sidecar, validate provenance/version, copy/cache raw executable, package archive/manifest, then launch.
- [x] Recorded the open toolchain decision and validation gates before claiming the Windows smoke route is ready.
