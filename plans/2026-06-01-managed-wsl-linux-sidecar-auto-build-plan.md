# Managed WSL Linux Sidecar Auto-Build Plan

Date: 2026-06-01

## Status

- Phase: post-review fixes implemented with source/fake validation; live Windows/WSL launcher and runtime proof remains manual/not run.
- Branch context: follows `ai/wsl-windows-sidecar-investigation` after the managed Ubuntu WSL source path and post-merge launcher/package fixes landed.
- Problem: `run-windows.cmd` and `debug-windows.cmd` now request the managed WSL `linux-x64` package asset, but `OpenCodeAvalonia.SidecarEnsure` still fails when the repo-local Linux sidecar executable cache is missing. That leaves a hidden manual prerequisite for the exact Windows smoke the user wants to run.
- Desired outcome: from a Windows dev/smoke launcher, the tool must build the repo-selected Linux `linux-x64` custom OpenCode sidecar automatically when the packaged WSL asset source is missing, then package it into the app output before the host launches.
- Support posture: this plan removes the hidden dev-smoke packaging prerequisite. It does not by itself prove live managed WSL runtime startup, GUI behavior, or cleanup.
- Max-confidence review: complete on 2026-06-01 with five read-only `investigate`/xhigh lanes. Current confidence is high for the source/tooling direction. The user resolved the toolchain decision: WSL-side build tools may be an environment prerequisite, but the Linux sidecar executable itself must be built by the run/debug command when absent.

## Human Decisions

Locked by current user clarification:

- The Windows dev/smoke launcher route must not require the operator to manually prebuild or manually point at the Linux sidecar executable.
- The script/tooling should do the build work automatically when possible and fail with a clear actionable error only for real external prerequisites.
- User clarification, 2026-06-01: assuming the Linux-side build tools are installed is acceptable environment setup. The required behavior is that `run-windows.cmd`/`debug-windows.cmd` build the Linux sidecar executable because the sidecar is part of the product.

Default assumptions unless explicitly changed:

- The app/tool still does not install WSL or Ubuntu. Existing WSL 2 Ubuntu with a non-root default user remains required.
- The auto-build path is development/smoke tooling only. Packaged runtime execution must still consume packaged immutable assets and must not depend on a repo checkout, Git, Bun, submodules, or wrapper scripts.
- Official/ambient OpenCode sidecars remain rejected. The auto-build must produce the repo-selected custom sidecar from the parent-recorded `upstream/opencode` gitlink.
- The tool may initialize/update `upstream/opencode` in the source checkout and write ignored repo/tool artifacts as the existing dev sidecar workflow already does. It must not mutate the operator-selected workspace, WSL system locations, shell profiles, global `PATH`, or arbitrary WSL user files outside app/tool-owned cache roots.
- If WSL-side build tooling such as Bun is unavailable, fail with one clear message naming the missing tool/prerequisite. Do not silently rely on it, but do not bootstrap/download build tools in this plan.

## Max-Confidence Review Synthesis

Review date: 2026-06-01.

Read-only `investigate`/xhigh lanes used:

| Lane | Session | Lens |
| --- | --- | --- |
| 1 | `session-id-0555` | Product/user outcome, support boundary, and hidden-prerequisite removal. |
| 2 | `session-id-0554` | SidecarEnsure implementation feasibility, sequencing, fakeable process seams, cache reuse. |
| 3 | `session-id-0553` | Security, provenance, WSL invocation hardening, environment leakage, safe cache writes. |
| 4 | `session-id-0552` | Validation strategy, acceptance criteria, fake/live proof split. |
| 5 | `session-id-0551` | Windows/WSL deployment operations, repeated launcher runs, distro/cache behavior. |

Synthesized defaults and refinements:

- Keep this as dev/smoke tooling. Packaged runtime still consumes immutable packaged assets and does not depend on repo checkout, Git, Bun, submodules, or launcher scripts.
- `OpenCodeAvalonia.SidecarEnsure` should become the single prewarm path for both Windows current-RID and managed WSL `linux-x64` assets. `run-windows.cmd` and `debug-windows.cmd` should pass the managed WSL package option during the prewarm call, not rely only on the later MSBuild package-only target.
- Both `--include-managed-wsl-package` and `--managed-wsl-package-only` must be auto-build-capable. The sample MSBuild targets currently call `--managed-wsl-package-only`.
- The missing default Linux package source should trigger auto-build only after the default cache is proven absent or stale. A default raw-executable cache needs an identity/hash/version stamp tied to the parent gitlink and selected custom version; `File.Exists` alone is not enough.
- Explicit `--managed-wsl-package-source` remains a trusted development override for now, while still rejecting archives. If release-grade explicit-source proof is needed, add adjacent stamp/hash validation in a separate promoted slice.
- Use hardened `%SystemRoot%\System32\wsl.exe` / `%SystemRoot%\Sysnative\wsl.exe` resolution for all new `SidecarEnsure` WSL build invocations. Do not use ambient `PATH` lookup for `wsl.exe` in the auto-build path.
- Build distro selection should default to: explicit build distro if added; otherwise the WSL UNC checkout distro when valid Ubuntu/WSL2/non-root; otherwise the managed-runtime Ubuntu policy default; otherwise the sole installed Ubuntu; otherwise clear failure.
- Build in a selected-distro WSL-local cache under `${XDG_CACHE_HOME:-$HOME/.cache}/opencode-avalonia/dev-builds/...`. Do not build in the source checkout, selected operator workspace, `/mnt/<drive>`, system paths, or shell profile/global PATH locations.
- Source export should prefer tracked/source-controlled content from the parent-recorded `upstream/opencode` gitlink, not arbitrary untracked files. Avoid symlink-dereference surprises; copy/archive behavior must be covered by tests.
- New WSL process invocations need a fakeable process-runner seam for source tests, bounded timeouts for long-running WSL/Bun commands, and an environment allowlist that prevents leaking inherited `WSLENV`, `OPENCODE_*`, or host secrets into build commands.
- Existing dev-tooling source-checkout mutations remain allowed only for the current source checkout workflow: `upstream/opencode` submodule init/update and ignored repo/tool artifacts. The “do not mutate workspace” rule means do not mutate the operator-selected workspace or WSL system/profile/global locations.
- Validation must prove cold and warm behavior separately: cold missing Linux cache triggers build/package; warm rerun reuses the stamped cache without duplicate expensive build.

Human decision from review, resolved by user clarification:

- Do not bootstrap/download Bun or other Linux build tools in this plan. WSL-side build tools are acceptable environment prerequisites. The implementation must fail clearly when they are missing, but the operator must never have to manually prebuild or provide the Linux sidecar executable.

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
- Add a fakeable process-runner seam for `SidecarEnsure` before implementing WSL auto-build so WSL/git/Bun invocation shapes can be source-tested without live WSL.
- Add bounded command timeouts for WSL/Bun build operations so launcher runs cannot hang indefinitely.
- Ensure both `--include-managed-wsl-package` and `--managed-wsl-package-only` can trigger auto-build; the latter is required because sample MSBuild targets use package-only mode.
- Keep `--managed-wsl-package-source <path>` as an explicit override. When supplied, preserve current strict behavior: it must be a raw repo-selected Linux executable, not an archive.
- Add an explicit opt-out such as `--no-managed-wsl-auto-build` only if needed for tests/CI. The top-level Windows launchers should not use the opt-out.
- Update failure text from “build it yourself” to the real blockers: missing WSL, no Ubuntu distro, root default user, WSL 1, missing WSL build toolchain after allowed bootstrap/cache attempts, dirty/mismatched submodule, or build output mismatch.
- Validate stamped default-cache identity before reuse. Missing or stale stamp/hash/version must trigger rebuild rather than packaging arbitrary bytes from the default path.

### Phase 2: Select And Validate The Build Distro

- Reuse the managed Ubuntu WSL selection policy already planned/implemented for runtime where practical:
  - explicit build distro option if added,
  - otherwise the WSL UNC checkout distro when it is valid Ubuntu/WSL2/non-root,
  - otherwise default Ubuntu distro if valid,
  - otherwise sole installed `Ubuntu*` distro,
  - otherwise fail clearly.
- Validate WSL 2, Ubuntu identity, and non-root user before building.
- Resolve `wsl.exe` through the hardened System32/Sysnative route for Windows tooling, not ambient `PATH`, to match managed WSL launch expectations.
- Keep build-target identity separate from runtime persisted execution target. The dev build distro is just where the Linux executable is built.
- Invoke WSL build commands with an allowlisted environment. Do not inherit arbitrary host `WSLENV`, `OPENCODE_*`, credentials, or sidecar runtime state.

### Phase 3: Prepare A WSL-Local Build Workspace

- Do not build directly in the repo checkout, especially when the Windows launcher sees the repo through `\\wsl.localhost` or another Windows view.
- Create an app/tool-owned WSL-local build workspace under the selected distro user's cache, for example:
  - `${XDG_CACHE_HOME:-$HOME/.cache}/opencode-avalonia/dev-builds/<identity-hash>/source`
  - `${XDG_CACHE_HOME:-$HOME/.cache}/opencode-avalonia/dev-builds/<identity-hash>/output`
- Copy the parent-recorded `upstream/opencode` content into that build workspace with excludes for `.git`, `node_modules`, `dist`, `.turbo`, `.sst`, and known generated artifacts.
- Prefer a tracked-content export from the parent-recorded submodule commit over a broad filesystem copy. If copy-with-excludes remains the implementation, source tests must prove untracked files and unsafe links do not contaminate the build input.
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
- Write a Linux raw-executable cache stamp next to the default cache source, including parent gitlink, upstream commit, selected dev/release version, RID, executable hash, build distro, build workspace identity, and tool versions. Package the default source only when this stamp matches.
- Then run the existing package step to create the runtime-compatible `tar.gz` and manifest in app output.

### Phase 5: Toolchain Handling Without Hidden Sidecar Setup

The implementation must make the WSL-side Bun/toolchain behavior explicit. The user has accepted Linux-side build tools as environment setup, while rejecting the Linux sidecar executable as a manual prerequisite.

Required behavior:

- Detect required WSL-side build tools before the expensive build stage, including Bun at the repo/upstream-selected `packageManager` version when practical.
- Do not install, download, or bootstrap Bun/toolchain pieces in this plan.
- Fail with one exact message naming the missing WSL-side tool and the command/environment needed.
- Treat missing tools as environment setup, not as a sidecar prebuild gap.
- Continue to build the Linux sidecar executable automatically once required build tools are present.

### Phase 6: Wire Top-Level Launchers And MSBuild Targets

- `run-windows.cmd` and `debug-windows.cmd` should keep invoking `OpenCodeAvalonia.SidecarEnsure` before launching/building.
- The explicit `OpenCodeAvaloniaPackageManagedWslSidecar=true` MSBuild property should remain.
- Ensure the prewarm call and the MSBuild package target do not duplicate expensive Linux builds in one launcher run. Preferred shape:
  - prewarm passes the managed WSL package option and builds/caches both Windows and Linux dev sidecars once,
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
  - validates default-cache stamp/hash/version before package reuse,
  - copies/streams the raw executable into the expected Linux cache,
  - uses bounded timeouts and an allowlisted environment,
  - avoids `sudo`, shell profile writes, `wsl --shutdown`, `wsl --terminate`, and broad process cleanup.
- Launcher tests proving `run-windows.cmd` and `debug-windows.cmd` use the auto-build-capable ensure route during prewarm and no longer depend on a pre-existing Linux executable cache.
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
- Rerun `run-windows.cmd` without deleting caches and verify the warm path reuses stamped cache state rather than rebuilding unnecessarily.
- Verify the app output contains the managed WSL archive/manifest.
- Select Windows/local and managed Ubuntu WSL targets and verify both startup paths.
- Keep `Risk=RuntimeSidecar` blocked until `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is supplied, unless the validation lane also provisions that artifact.

## Implementation Validation Record

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter FullyQualifiedName~SidecarEnsureManagedWslPackageTests`: passed, 8 tests.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed across Core, Runtime, Controls, DebugHost, ZellijSampleHost, and LspBroker test projects.
- `git diff --check`: passed.
- Conflict-marker scan over `*.cs`, `*.csproj`, `*.cmd`, and `*.md`: passed after classifying the only match as an intentional Setext-heading test fixture line in `OpenCodeMarkdownRendererTests.cs`.
- Live Windows launcher, GUI, WSL sidecar server, and runtime managed WSL session proof: not run by agent; remains manual/operator-owned under current task constraints.
- Post-review fix validation, 2026-06-01: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter FullyQualifiedName~SidecarEnsureManagedWslPackageTests` passed, 9 tests.
- Post-review fix validation, 2026-06-01: `dotnet build OpenCodeAvalonia.sln -m:1` passed, 0 warnings, 0 errors.
- Post-review fix validation, 2026-06-01: `git diff --check` passed; `git diff --name-only --diff-filter=U` passed with no unresolved paths; conflict-marker scan over `*.cs`, `*.csproj`, `*.cmd`, and `*.md` found only the intentional Setext-heading test fixture line in `OpenCodeMarkdownRendererTests.cs`.
- Post-review live Windows launcher, GUI, WSL sidecar server, and runtime managed WSL session proof: not run by agent under the explicit task constraints.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Existing WSL 2 Ubuntu distro | Windows launcher auto-build and managed WSL runtime proof | Existing installed WSL 2 Ubuntu distro with non-root default user | App/tool must not install WSL or Ubuntu under current scope | Fail clearly when missing/invalid | Default requirement recorded; live proof not yet accepted | Open external prerequisite | Validate during implementation tests with fakes; live proof requires operator environment. |
| WSL-side Bun/toolchain availability | Linux sidecar executable auto-build from the launcher | WSL-side build tools installed in the selected Ubuntu distro | App/tool must not install/download/bootstrap build tools under the resolved user decision | Fail clearly with exact missing-tool setup message | User accepted build tools as environment setup on 2026-06-01 | External prerequisite, not product blocker | Detect early and fail clearly; continue building the sidecar automatically when tools are present. |
| Network access for tool bootstrap | Not applicable after user decision | None for this plan | Tool bootstrap/download is out of scope | No bootstrap fallback; missing tools fail clearly | User accepted environment setup on 2026-06-01 | Closed for this plan | Do not implement tool download/bootstrap unless a later user decision reopens it. |
| Live Windows launcher proof | Claim that `run-windows.cmd` works from cold cache | Operator-authorized Windows execution with Linux cache absent | Agents must not launch GUI/Windows app by default | Source/fake tests only until manual proof | Not accepted | Blocked/not run | Run manually after implementation, capture package tree and startup result. |
| RuntimeSidecar risk proof | Broader runtime sidecar support validation | Valid `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` current-RID artifact root/executable | Missing artifact root in prior validation | Keep classified separately from WSL auto-build proof | Not accepted | Blocked by artifact root unless separately supplied | Provide artifact root and rerun risk suite when required. |

## Done Ledger

- [x] Recorded the user clarification that Windows launchers must automatically build the Linux WSL sidecar when the package source cache is absent.
- [x] Classified the current issue as a dev/smoke tooling hidden-prerequisite gap, not a reusable-control or runtime public-contract gap.
- [x] Preserved current managed WSL constraints: no manual external WSL server, no WSL/Ubuntu install, no official/ambient sidecar fallback, no public sidecar internals on `OpenCodeControl`.
- [x] Defined the preferred auto-build sequence: validate Ubuntu WSL, prepare WSL-local build workspace, build repo-selected `linux-x64` sidecar, validate provenance/version, copy/cache raw executable, package archive/manifest, then launch.
- [x] Recorded the open toolchain decision and validation gates before claiming the Windows smoke route is ready.
- [x] Ran five max-confidence read-only review lanes covering product scope, tooling feasibility, security/safety, validation proof, and Windows/WSL operations.
- [x] Tightened the plan after review: prewarm must be auto-build-capable, package-only must also trigger auto-build, default Linux cache reuse needs stamp/hash/version validation, WSL calls need hardened `wsl.exe` resolution and environment allowlisting, source export must avoid untracked/unsafe inputs, command timeouts and fake process seams are required, cold/warm validation is required, and the manual blocker ledger now uses the repo-required shape.
- [x] Recorded user decision resolving the toolchain question: WSL-side build tools may be required environment setup; the run/debug command must still build the Linux sidecar executable because it is part of the product.
- [x] Implemented SidecarEnsure default managed WSL `linux-x64` cache auto-build for both `--include-managed-wsl-package` and `--managed-wsl-package-only` when the stamped cache is missing or stale.
- [x] Preserved explicit `--managed-wsl-package-source` as a trusted raw-executable override and kept archive source rejection.
- [x] Added hardened WSL executable resolution, conservative Ubuntu WSL 2/non-root build distro selection, WSL-local app/tool build cache usage, tracked-source `git archive` export, bounded WSL command timeouts, allowlisted host environment variables, and early Bun/toolchain failure text without bootstrap/download behavior.
- [x] Wired `run-windows.cmd` and `debug-windows.cmd` prewarm calls to pass `--include-managed-wsl-package` so package-only MSBuild targets can reuse the stamped Linux cache.
- [x] Added focused source tests for cold-cache auto-build/package output, warm-cache reuse, explicit override behavior, archive rejection, launcher prewarm flag, missing Bun failure, hardened WSL command environment/timeout shape, and no sudo/profile/global/broad cleanup command shape.
- [x] Fixed post-review shell compatibility by invoking managed WSL scripts that require `pipefail` through `/bin/bash` instead of Ubuntu `/bin/sh`/dash.
- [x] Fixed post-review distro validation by checking `/etc/os-release` `ID=ubuntu` before accepting an Ubuntu-named WSL 2 non-root distro.
- [x] Fixed post-review WSL cache/workspace hardening by adding shell-side `check_no_symlink_prefix` guards before destructive or installing operations on managed WSL build workspace, source, output, and cache paths.
- [x] Updated current-state docs to describe default Linux cache auto-build behavior and prerequisite failures without claiming live proof.
