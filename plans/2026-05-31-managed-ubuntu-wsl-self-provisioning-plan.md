# Managed Ubuntu WSL Runtime Self-Provisioning Plan

Date: 2026-05-31

## Status

- Phase: Phase 5 managed Ubuntu WSL DebugHost/SampleHost smoke surfaces implemented in source; live WSL/server/GUI proof remains out of scope for this lane.
- Branch context: follows `ai/wsl-windows-sidecar-investigation`, where source-tested managed WSL acquisition, packaged Linux sidecar provisioning, and runner launch/cleanup foundations exist, while live Windows+WSL/server/GUI proof remains blocked/not run by this lane scope.
- User decision: remove the manual WSL external-server path from the RC test-client direction. The desired route is managed WSL only.
- Superseding clarification: final packaged Windows app/EXE runtime must own Ubuntu WSL sidecar install, verification, launch, lifecycle, and cleanup. `run-windows.cmd` and `debug-windows.cmd` may remain development convenience launchers and package/build asset warmers, but they must not be the product provisioning architecture.
- Current recommendation: package the repo-selected Windows sidecar plus the Ubuntu WSL `linux-x64` sidecar asset/manifest with the Windows app, then install/verify the Linux asset into the selected Ubuntu distro on first managed WSL use and before each launch as needed.
- Merge note, 2026-06-01: task branch integration from `origin/dev` at `88b88b13185542bebf6a5f13e7447f4443c5582e` preserved the managed WSL runtime/sample-host source path while taking upstream markdown/external-open and Zellij workspace icon/focus polish. No new WSL product decision blocker was introduced; live Windows+Ubuntu WSL proof remains blocked/not run by existing manual/environment gates.
- Post-merge adaptation note, 2026-06-01: Windows dev/smoke launchers now explicitly request managed WSL `linux-x64` package asset staging, and managed WSL file external-open defaults now fail closed unless a host intentionally handles them. URLs remain eligible for normal URL open behavior. Live package/GUI/WSL proof remains blocked/not run by this lane scope.
- Auto-build follow-up note, 2026-06-01: the remaining hidden Windows launcher prerequisite is that the repo-local managed WSL Linux executable cache must already exist. `plans/2026-06-01-managed-wsl-linux-sidecar-auto-build-plan.md` records the follow-up to make `run-windows.cmd`/`debug-windows.cmd` build that Linux `linux-x64` sidecar automatically through Ubuntu WSL when the cache is absent.

## Human Decisions

None for the conservative implementation path.

Default assumptions now locked unless the user explicitly changes them:

- The app requires an already installed Ubuntu WSL distro; it does not install WSL or Ubuntu itself.
- The deliverable can be a Windows app package/folder/installer containing the EXE plus immutable sidecar assets. A literal single-file EXE is possible but not the default because it complicates native asset extraction and provenance.
- Managed WSL stays loopback-only for first support. Non-loopback, WSL-IP fallback, firewall/portproxy changes, or `0.0.0.0` binding require a separate security decision.
- First support is Ubuntu `linux-x64` only. Windows ARM64/Ubuntu ARM64 and non-Ubuntu distros are out of scope unless explicitly promoted.
- First support requires WSL 2 Ubuntu running as the selected distro's default non-root user. WSL 1, root default users, and non-Ubuntu distros fail clearly.
- Generated environment/`WSLENV` credential handoff is acceptable only for the current non-hostile local-user threat model. Hostile same-user secrecy requires a separate security decision and likely a non-environment auth channel.

## Max-Confidence Review Synthesis

Review date: 2026-05-31.

Read-only `investigate`/xhigh lanes used:

| Lane | Session | Lens |
| --- | --- | --- |
| 1 | `session-id-0644` | ADE/IDE WSL and remote-development patterns. |
| 2 | `session-id-0643` | WSL security, lifecycle, networking, cleanup. |
| 3 | `session-id-0642` | Windows packaging/deployment of WSL Linux assets. |
| 4 | `session-id-0641` | OpenCodeAvalonia repo architecture and implementation fit. |

Synthesized findings:

- Runtime/on-connect backend installation is normal for ADEs. VS Code Remote WSL installs VS Code Server inside WSL, JetBrains Gateway installs a remote backend under a cache, and Docker Desktop uses explicit WSL integration/state. The requirement is directionally sound.
- The unusual part is not runtime provisioning; it is shipping the Linux backend asset inside the Windows package instead of downloading it on connect. For this repo, that is acceptable and probably preferable because the sidecar is a repo-selected custom artifact with strict provenance and no official/ambient fallback.
- Wrapper-time provisioning conflicts with the packaged-EXE goal. Wrappers should call or prewarm the same asset path only for developer convenience; the runtime must work from a packaged app without a repo checkout, Bun, Git, submodules, or manually supplied `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH`.
- The OpenCodeControl boundary remains correct: the control consumes runtime configuration. Runtime owns sidecar/package resolution, WSL install/verification, generated endpoint/auth, launch, and cleanup. SampleHost and DebugHost expose target selection/smoke UI only.
- Manual WSL external-server UX should be removed from the simple test-client route. Generic advanced `ServerEndpoint` contracts can remain a separate host-owned escape hatch unless a later compatibility decision removes them.
- Installing into WSL from a Windows app is acceptable only if transparent, scoped to the selected distro/user, app-owned, versioned, provenance-checked, and narrowly cleaned up. Do not write into the workspace, `/mnt/c`, `/usr/local/bin`, global `PATH`, shell profiles, or system locations.

Second max-confidence pass, same date:

| Lane | Session | Lens |
| --- | --- | --- |
| 5 | `session-id-0631` | Threat model, archive/cache hardening, credential secrecy. |
| 6 | `session-id-0630` | WSL lifecycle, exact cleanup, process supervision. |
| 7 | `session-id-0629` | Packaging edge cases, release provenance, package-output proof. |
| 8 | `session-id-0628` | UX/support copy, first-use notice, target wording. |
| 9 | `session-id-0627` | Validation/support claim gates. |

Additional synthesized findings:

- A WSL-side runner/supervisor should be required before any managed Ubuntu WSL support claim. Directly killing the Windows `wsl.exe --exec ...` proxy is not proof that the Linux sidecar and its children are cleaned up.
- Archive extraction and cache promotion are security-sensitive. The runtime must reject traversal, absolute paths, unsafe symlinks/hardlinks/devices, setuid/setgid bits, excessive size/count, duplicate targets, and symlinked cache path components before accepting installed assets.
- The plan's credential secrecy claim must be scoped to non-hostile same-user operation. Linux process environments can be inspectable under ptrace-style access rules, so stronger same-user secrecy needs a different handoff.
- Package-output proof must use an actual published/unpacked Windows app output outside the repo/worktree with dev env vars cleared, not Debug build output or wrapper-warmed artifacts.
- The UX needs a first-use managed WSL notice, clear target labels, WSL provider/config separation wording, and redacted diagnostics/failure categories.

## Locked Product/Test-Client Direction

The simple Windows test-client path should support:

1. Windows/local current-RID built-in sidecar.
2. Managed Ubuntu WSL built-in sidecar, installed and launched by the packaged Windows runtime on demand.
3. Windows and Ubuntu WSL panes/sessions running concurrently with separate lease buckets.

The simple Windows test-client path should not support:

1. Manual WSL external OpenCode servers.
2. User-entered external WSL server endpoints.
3. External endpoint auth UX for WSL.
4. Operator-owned `opencode serve` setup as the normal smoke route.
5. Arbitrary WSL distributions for the first managed test path.
6. Build-script-only WSL provisioning as the product path.

Existing generic `ServerEndpoint` product contracts may still exist for advanced host-owned external servers until a separate breaking-change decision removes them. This plan rejects the SampleHost/DebugHost manual WSL external-server UX and future RC validation route, not necessarily every advanced external-server contract in the reusable runtime.

## Desired Packaged Operator Experience

For the final packaged app:

1. The operator installs or unpacks the Windows app package.
2. The package includes immutable app assets for:
   - Windows current-RID sidecar.
   - Ubuntu WSL `linux-x64` sidecar archive/payload.
   - Manifest/provenance/hash metadata tying those assets to the repo-selected custom sidecar identity.
3. The operator runs the Windows EXE.
4. If the operator selects a Windows/local workspace, runtime launches the Windows current-RID sidecar.
5. If the operator selects a managed Ubuntu WSL workspace, runtime:
   - selects or validates the Ubuntu distro,
   - installs or verifies the packaged Linux sidecar inside that distro under an app-owned Linux cache,
   - validates version, fork identity, RID, stamp, executable hash, and permissions from inside WSL,
   - launches OpenCode inside WSL with generated runtime-owned auth,
   - routes requests with the Linux workspace path in `x-opencode-directory`,
   - stops only the exact runtime-owned WSL sidecar process/process group on close/failure/cancel.

The operator should not manually run `opencode serve`, manually copy Linux binaries into WSL, or manually set `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` for normal packaged use.

For development:

- `run-windows.cmd` and `debug-windows.cmd` may continue to prepare or prewarm local dev/package assets before launching.
- Any wrapper provisioning must be documented as development convenience only and should reuse the same runtime/package asset assumptions where possible.
- Dev wrappers must not become the only way managed WSL works.

## Ubuntu Scope

First managed support should be Ubuntu-only.

Preferred distro policy:

- Support an installed Ubuntu WSL distro whose name is exactly `Ubuntu` or starts with `Ubuntu-`, for example `Ubuntu-24.04`.
- Validate the selected distro as Ubuntu using both WSL distro identity and a WSL-side OS check such as `/etc/os-release`.
- Require WSL 2 for first support. WSL 1 is out of scope until separately proven.
- Require a non-root selected/default WSL user. If the selected distro runs as root by default, fail with remediation instead of using `sudo` or writing root-owned app state.
- Prefer an explicit configured distro; otherwise use the default WSL distro only if it is Ubuntu; otherwise use the sole installed Ubuntu distro; otherwise fail with a clear list and instruction.
- Fail clearly when no Ubuntu distro is available.
- Fail clearly when the selected distro is non-Ubuntu.
- Do not install WSL or Ubuntu from the app in this slice.
- Do not add Debian/Alpine/other-distro support in this RC test path.

The persisted execution target should still record the actual distro authority string, because `Ubuntu` and `Ubuntu-24.04` are different WSL authorities with different filesystems, tools, OpenCode config, provider config, sidecar caches, and process lifetimes.

## Implementation Plan

### Phase 1: Remove Manual WSL External Route From The Test Client

- Remove `Manual WSL external server` from SampleHost workspace/pane target selectors.
- Remove SampleHost prompts for manual WSL external endpoint.
- Remove or rewrite manual-WSL-specific README text and tests so they no longer imply that operator-started external WSL servers are part of the intended test-client route.
- Keep fail-closed behavior for any persisted old manual WSL shell-state records. Prefer dropping those records to local/current or blocking exact recovery with a clear incompatibility message rather than silently replaying them as managed WSL.
- Do not add external endpoint auth as a substitute.

### Phase 2: Add Packaged Linux Sidecar Asset Production

Build/release tooling should produce assets, not own runtime provisioning.

Preferred shape:

- Extend the existing sidecar artifact pipeline or add a narrow packaging mode to produce the repo-selected Ubuntu-compatible `linux-x64` sidecar archive and manifest.
- Package the Linux sidecar asset as immutable app content alongside the Windows app. Do not rely on NuGet's current-RID native asset selection to include non-current Linux assets in a Windows publish unless explicit packaging targets prove it.
- Prefer a compressed archive/payload over loose Windows-installed Linux files so executable mode, symlink behavior, and provenance metadata can be restored and validated inside WSL.
- Manifest metadata should include selected sidecar identity, version, expected fork/source commit, RID, payload hash, executable hash, and stamp/provenance schema.
- Use a neutral release provenance schema for packaged WSL assets. Do not rely on dev-only stamp naming or release validation paths that accept version-only proof.
- Embed or otherwise package-trust expected payload/archive hashes through the signed app/package boundary; do not trust an adjacent editable manifest by itself.
- Use the repo-selected custom sidecar source/version only. Do not fall back to official `opencode`, ambient `PATH`, old caches, downloaded latest builds, or arbitrary custom suffixes.

The existing `tools/OpenCodeAvalonia.SidecarEnsure` can remain dev/release asset-builder tooling, but packaged runtime execution must not depend on a repo checkout, Git, Bun, submodule state, or wrapper scripts.

### Phase 3: Runtime-Owned Ubuntu WSL Install/Verify

Runtime should add an internal managed WSL provisioner before launch resolution succeeds.

Required behavior:

- Locate the packaged Linux sidecar asset/manifest from the Windows app package/output.
- Select/validate the Ubuntu distro.
- Install into a WSL-local app-owned cache, preferably under `$XDG_CACHE_HOME/opencode-avalonia/sidecars/...` with fallback to `~/.cache/opencode-avalonia/sidecars/...`.
- Key install directories by sidecar version, expected fork/source commit, RID, payload hash, and possibly package/runtime version.
- Use a staging directory then atomic same-filesystem promotion. Never overwrite a running executable in place.
- Protect extraction and promotion: reject absolute paths, `..`, unsafe symlinks/hardlinks/device/FIFO entries, setuid/setgid bits, duplicate target paths, unexpected entries, and excessive archive size or entry count.
- Before accepting a cache hit or pruning a directory, verify every path component is app-owned/expected, not a symlink, and under the app cache root.
- Use user-scope install only: no `sudo`, no root/system locations, no global `PATH`, no shell-profile mutation.
- Set secure directory/file permissions from inside WSL: private cache directories, executable bit for the sidecar, and no world-writable state.
- Verify from inside WSL on every launch or cache hit: distro, version, RID metadata, stamp/provenance envelope, executable SHA-256, executable permissions, and `opencode --version`.
- Accept a pre-existing cached sidecar only when every selected custom-sidecar identity/provenance/hash check matches.
- Treat `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` as a development override only after this runtime path exists, or remove it from the normal route. It must not be required for packaged use.

Open implementation details to settle during coding:

- Exact packaged asset layout for folder/installer/MSIX versus literal single-file EXE.
- Whether to stream the Linux archive through `wsl.exe` stdin to a WSL-side installer or copy via `\\wsl.localhost` then verify/chmod inside WSL. Prefer whichever proves more reliable without weakening provenance.
- Exact cache pruning policy. Default: prune only app-owned old sidecar cache directories on future app runs; never broad-clean a user's WSL home or workspace.

### Phase 4: Runtime-Owned WSL Launch And Lifecycle

The source managed WSL launch shape now uses the runtime-owned runner/supervisor foundation, but support claims still need live lifecycle proof.

Required behavior:

- Resolve `wsl.exe` from `%SystemRoot%\System32\wsl.exe` or `%SystemRoot%\Sysnative\wsl.exe`; do not use ambient `PATH` lookup for packaged managed WSL.
- Launch through a runtime-owned WSL-side runner/supervisor. Direct `wsl.exe --distribution <UbuntuDistro> --exec <installed-sidecar> serve ...` startup is not enough for support claims and is no longer the source launch path for managed WSL.
- Bind to loopback only for first support. Reject non-loopback reported endpoints.
- Keep generated credentials runtime-owned, ephemeral, redacted, not persisted, and not passed on command-line arguments. If credentials are passed via environment/`WSLENV`, document the non-hostile local-user threat model; use a private pipe/socket or runner-mediated channel if stronger secrecy is promoted.
- Continue using allowlisted WSL environment/`WSLENV` only if accepted for the local-user threat model; consider a tiny WSL-side runner or private readiness/auth channel if live proof or threat review shows environment handoff is insufficient.
- The runner must create and track an exact Linux child process group/session for the sidecar, provide a host liveness channel, emit machine-readable readiness only after endpoint validation, and stop only the verified group on close/cancel/failure. Normal cleanup should request graceful stop, send `SIGTERM` to the exact group, wait bounded, then send `SIGKILL` to that same verified group if needed.
- Store only non-secret runtime metadata in an app-owned WSL runtime directory, separate from the install cache: runner pid, sidecar pid/process group/session, start time, uid, distro, lease/app instance id, endpoint, sidecar path/hash/version, runner hash/version, and package/manifest identity.
- Stale recovery must verify metadata, ownership, pid start times, executable path/hash, command shape, and lease identity before signaling anything. If proof fails, do not kill; fail closed if the ambiguity blocks startup.
- Do not use `wsl --shutdown`, `wsl --terminate`, broad `pkill opencode`, or distro-wide cleanup.
- Do not treat Windows Job Object containment of `wsl.exe` as proof that Linux child processes are cleaned up.

### Phase 5: DebugHost And SampleHost Managed WSL Smoke Surfaces

- SampleHost should keep explicit target selection but only show Windows/current-RID and managed Ubuntu WSL for this route.
- DebugHost should have a minimal managed Ubuntu WSL startup path or launch option so the reusable control/runtime can be smoke-tested without the full Zellij shell.
- Both hosts should show a first-use managed WSL notice before provisioning: selected distro/user scope, app-owned cache install, no sudo/system/profile/workspace writes, no Windows credential copying, provider/config separation, and where/how app-owned cache can be removed.
- Use operator wording such as `Managed Ubuntu WSL`, `Ubuntu WSL distro`, and `Linux workspace path`; do not expose sidecar path, endpoint, auth, pid, process group, or cache internals in normal UI.
- Disable the Windows folder picker for managed WSL paths unless a later explicit UNC-to-Linux preview flow is designed. Keep `/mnt/<drive>` allowed only with a warning that it is Linux execution against a mounted Windows filesystem.
- Do not shell-open managed WSL file targets on the Windows host by default. Host apps may later add an explicit, tested mapping/open policy, but the conservative source behavior suppresses both Linux-native paths and `/mnt/<drive>` paths while preserving normal URL opens.
- Add managed-WSL-specific redacted diagnostics/failure categories: missing WSL, WSL 1, no Ubuntu distro, ambiguous Ubuntu distro, root default user, invalid Linux path, missing packaged asset, provenance/hash mismatch, localhost forwarding failure, WSL provider not configured, and cleanup uncertainty.
- The reusable `OpenCodeControl` should not own sidecar building/provisioning. The control consumes runtime configuration; provisioning belongs to runtime/package/tooling boundaries.
- Runtime should continue to own generated endpoint/auth/process details for managed WSL.

### Phase 6: Live Validation And Support Claim Gate

Managed Ubuntu WSL remains source-ready but not support-ready until live proof passes.

Required live proof:

- A packaged Windows app/output contains Windows current-RID sidecar plus Ubuntu `linux-x64` sidecar asset/manifest.
- Runtime installs/verifies the Ubuntu sidecar inside WSL without repo checkout, Bun, Git, submodule, wrapper, or manual env-var prerequisites.
- Package proof is from a published/unpacked Windows app output outside the repo/worktree with development source launch disabled and dev env vars cleared.
- DebugHost can start a managed Ubuntu WSL session.
- SampleHost can start a managed Ubuntu WSL pane.
- Managed WSL file/path external-open requests do not call the Windows host shell by default; URLs still open through the normal URL route or host route.
- Windows and managed Ubuntu WSL panes run concurrently without sharing the wrong sidecar/server.
- Multiple managed Ubuntu WSL panes share the compatible Ubuntu WSL lease.
- WSL requests send the Linux workspace path in `x-opencode-directory`.
- Generated credentials are not passed on the command line, not persisted, and not printed in diagnostics.
- Normal close, app crash/liveness loss, startup failure, cancellation, endpoint validation failure, and stale metadata recovery clean up only the runtime-owned WSL server process/process group; no broad `wsl --terminate`, `wsl --shutdown`, or broad `pkill opencode` cleanup.
- Unrelated WSL `opencode` processes survive cleanup proof.
- Missing WSL, missing Ubuntu, missing packaged asset, missing source/build prerequisites during packaging, invalid Linux sidecar provenance, unsupported distro, disabled localhost forwarding, and unsupported package form all fail clearly.

## Best-Practice Notes And Requirement Risk Review

The user requirement is mostly best-practice aligned:

- Explicit target selection is best practice. Mature ADEs make local versus WSL/remote execution visible rather than silently converting paths.
- Backend locality is best practice. Agent shell/file/tool work should run in the environment where the workspace lives.
- Runtime/on-connect backend installation is common. VS Code and JetBrains install managed backend components into the remote/WSL user environment.
- App-owned per-user cache installation is preferable to writing into workspaces, system paths, `/mnt/c`, or global `PATH`.

Unusual or higher-risk aspects to manage deliberately:

- Shipping the Linux backend inside the Windows app package is less common than downloading it on first connect, but it fits this repo's custom-sidecar provenance policy and offline/simple-test-client goal.
- Windows uninstall will not automatically remove files installed into a user's WSL home. Treat WSL installs as reconstructable cache and prune only app-owned cache paths on later app runs; document manual cleanup if needed.
- Same-user Linux processes may be able to inspect process environments depending on WSL/Linux settings. Generated env/`WSLENV` auth handoff is acceptable for the current non-hostile local-user threat model, but not for a hostile same-user threat model.
- WSL networking varies by Windows/WSL configuration. First support should stay loopback-only and fail clearly instead of adding non-loopback fallback.
- Process cleanup is the largest support risk. It needs live proof with a WSL-side runner/supervisor; killing the Windows `wsl.exe` process is not sufficient evidence.

## Validation Strategy

Source validation for the implementation slice:

- Packaging/asset tests for Windows package output including explicit Linux `linux-x64` sidecar archive/manifest.
- Runtime provisioner tests for packaged asset discovery, Ubuntu distro selection, WSL 1 rejection, root-user rejection, non-Ubuntu rejection, `/etc/os-release` mismatch, Linux install path construction, hardened archive extraction, staging/promotion behavior, cache-hit verification, stale/tampered/incomplete cache rejection, provenance parsing, and visible failure text.
- Runtime tests for managed WSL acquisition identity, no external endpoint use, target-aware request headers, startup-failure latch scoping, credential redaction, and no command-line secrets.
- SampleHost/DebugHost tests that no manual WSL external endpoint UI remains in the simple test-client route.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.

Live validation for support claims:

- Windows packaged-app smoke from the assigned task worktree/package output.
- `Risk=RuntimeSidecar` with both Windows current-RID asset root and managed Ubuntu WSL packaged artifact available.
- Manual/operator GUI proof for DebugHost and SampleHost because agents must not launch GUI hosts without explicit authorization.
- Explicit WSL process cleanup proof on normal close, host liveness loss/app crash simulation, startup failure, endpoint validation failure, cancellation, stale metadata recovery, and unrelated-process preservation.
- Manual proof artifacts should include package file tree, sidecar/package SHA-256 values, manifest contents, sidecar `--version`, Ubuntu `/etc/os-release`, selected distro name/version, sanitized startup/runtime logs, process-list before/after cleanup, GUI screenshots or accepted manual checkpoint, and exported state proving no endpoint/auth/process secrets persisted.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual WSL external server route | Rejected for RC test-client direction | Remove from SampleHost/DebugHost intended route. Do not add external endpoint auth as WSL solution. |
| Runtime-managed packaged provisioning | Source implemented; live proof blocked/not run | Runtime source installs/verifies/launches managed Ubuntu WSL from packaged `linux-x64` assets; final support still requires packaged Windows+Ubuntu WSL proof outside repo/worktree artifacts. |
| Ubuntu distro identity | Defaulted | Existing installed Ubuntu WSL 2 only. Exact `Ubuntu`, default Ubuntu, sole `Ubuntu-*`, or explicit setting; fail otherwise. |
| WSL default user | Defaulted | Non-root selected/default user only; fail clearly rather than using sudo/root-owned state. |
| Same-user credential threat model | Defaulted | Environment/`WSLENV` auth is accepted only for non-hostile local-user scope; hostile same-user secrecy is a separate decision. |
| Literal single-file EXE versus app package/folder | Defaulted to package/folder assets | Single-file can be revisited if explicitly required. |
| Linux custom sidecar packaged asset | Source implemented; live proof blocked/not run | Build/release tooling source emits the immutable Ubuntu `linux-x64` custom sidecar archive/manifest for runtime install; package-output proof remains required before support claim. |
| Windows dev/smoke launcher managed WSL asset staging | Source implemented with auto-build follow-up planned | `run-windows.cmd` and `debug-windows.cmd` explicitly request managed WSL package asset staging/build output, but the Linux package source cache still must exist until `plans/2026-06-01-managed-wsl-linux-sidecar-auto-build-plan.md` lands. Actual Windows package/GUI/WSL smoke remains blocked/not run by lane scope. |
| WSL install/cache location | Defaulted | WSL-local app-owned XDG cache/fallback under selected distro user; no workspace/system/global path writes. |
| WSL-side runner/supervisor | Source implemented; live cleanup proof blocked/not run | Source launch path uses the runtime-owned runner/supervisor for exact process group, host liveness, readiness, and cleanup shape; live Windows+Ubuntu WSL cleanup proof remains required before support claim. |
| Live Windows+Ubuntu WSL proof | Blocked/not run | Requires explicit operator authorization and available Windows+Ubuntu WSL environment. |
| WSL process cleanup proof | Blocked/not run | Required before support claim; source tests and Windows Job Object containment are not enough. |
| Managed WSL file external-open mapping | Conservative fail-closed source behavior | Control-owned default opens and DebugHost default bridge suppression avoid shell-opening WSL file targets on the Windows host. Intentional `/mnt/<drive>` or Linux-path mapping remains host-owned future work and requires explicit tests/proof. |
| External `ServerEndpoint` product contract removal | Not decided | This plan rejects the simple test-client manual WSL external route; broader public contract removal needs separate compatibility review. |

## Done Ledger

- [x] Recorded user decision to remove manual WSL external server from the RC test-client direction.
- [x] Recorded user clarification that packaged Windows app runtime, not wrapper/build scripts, owns Ubuntu WSL install/verify/launch/cleanup.
- [x] Ran four read-only xhigh review lanes covering ADE patterns, WSL security/lifecycle, packaging/deployment, and repo implementation fit.
- [x] Ran a second five-lane max-confidence pass covering threat model, lifecycle cleanup, packaging edge cases, UX/support, and validation gates.
- [x] Recorded that runtime/on-connect backend installation is a normal ADE pattern and not weird when transparent/app-owned/versioned.
- [x] Recorded that bundling the Linux WSL backend in the Windows package is somewhat unusual versus download-on-connect but justified by custom-sidecar provenance and simple/offline test-client goals.
- [x] Recorded Ubuntu-only `linux-x64` scope for first managed WSL support.
- [x] Recorded that DebugHost should also get a minimal managed Ubuntu WSL smoke route.
- [x] Tightened support preconditions: WSL 2, non-root Ubuntu user, hardened archive/cache install, local-user credential caveat, WSL-side runner requirement, first-use UX notice, and package-output proof outside repo artifacts.
- [x] Preserved control/runtime boundary: `OpenCodeControl` consumes configuration; runtime/package/tooling own asset discovery, WSL provisioning, launch, and cleanup.
- [x] Recorded validation and live-proof gates before any support claim.
- [x] Implemented Phase 1 Lane 1 SampleHost removal of manual WSL external target selection/dialog endpoint prompts, stale manual WSL shell-state drop-to-local behavior, README wording cleanup, and focused SampleHost tests. Generic runtime `ServerEndpoint` contracts remain out of scope and preserved.
- [x] Implemented source-tested packaged Ubuntu WSL `linux-x64` sidecar asset/provisioning foundation: internal package manifest/archive validation, fail-closed selected custom-sidecar identity checks, Ubuntu WSL2/non-root preflight command seam, app-owned XDG cache install script shape, packaged route as normal managed WSL resolution, and development-only `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` override wording. Live WSL/server proof remains blocked/not run by this lane scope.
- [x] Applied provisioning hardening review fixes: line-preserving `wslpath` output parsing for paths with spaces, strict manifest `executable.path == opencode` acceptance, pre-write/pre-acceptance cache symlink component checks for cache/target/executable/stamp/staging paths, and focused env isolation for missing-package tests.
- [x] Implemented Phase 2 package/build tooling slice: `OpenCodeAvalonia.SidecarEnsure` can emit the provisioner-required Ubuntu WSL `linux-x64` archive/manifest from an explicit repo-selected raw Linux executable source, rejects archive package sources rather than copying them verbatim, both DebugHost and Zellij SampleHost wire that package mode into `win-x64` build/publish output under `opencode-runtime/linux-x64`, and focused tests cover package emission, manifest/provisioner compatibility, project wiring, clear missing-source failure, and clear archive-source rejection. Live WSL/server proof and WSL-side runner/supervisor cleanup remain out of scope/not run for this lane.
- [x] Implemented source-tested managed Ubuntu WSL runner/supervisor launch foundation after package tooling: managed WSL launch now routes through a runtime-owned `/bin/sh -lc` runner script instead of direct `--exec <sidecar> serve`, preserves generated auth in WSL-exported environment rather than command-line arguments, emits machine-readable readiness after runner endpoint validation while preserving current server readiness parsing, records targeted sidecar pid/process-group/start metadata, and source-tests graceful `SIGTERM` then bounded `SIGKILL` against the verified process group with no `wsl --terminate`, `wsl --shutdown`, or broad `pkill` cleanup. Live WSL/server/process cleanup proof remains blocked/not run by this lane scope.
- [x] Fixed managed WSL runner/supervisor disposal wiring blockers from review: normal `OpenCodeServerProcess` disposal now delegates to the process handle without preemptive `Kill()`, managed WSL launches request a parent grace window longer than the runner TERM-then-KILL budget before Windows Job termination, ordinary non-runner sidecars do not take that extra grace delay, and focused tests cover the preemptive-kill regression path plus managed WSL versus non-runner shutdown budget selection.
- [x] Fixed the managed WSL parent-grace environment isolation blocker: ordinary binary/current-RID launch setup now scrubs inherited `OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS`, parent-grace parsing applies only to managed WSL runner-shaped start infos, and focused tests cover ambient invalid host env isolation plus intended runner grace preservation.
- [x] Implemented Phase 5 UI smoke surfaces for this lane: DebugHost now exposes Windows/local versus managed Ubuntu WSL startup configuration with Ubuntu distro and Linux workspace path mapping to `AcquisitionKind = ManagedWsl` plus WSL `ExecutionTarget`; DebugHost and SampleHost show first-use managed WSL copy about app-owned cache install/no sudo/no system-profile-workspace writes/no Windows credential copying/provider-config separation; SampleHost target labels use `Managed Ubuntu WSL`, `Ubuntu WSL distro`, and `Linux workspace path`, disables Windows folder pickers for managed WSL Linux paths, preserves `/mnt/<drive>` warning, and source tests cover the new mapping/labels/state behavior. Live WSL/server/GUI proof remains out of scope and not run for this lane.
- [x] Fixed managed WSL UI review blockers: SampleHost now preserves the `/mnt/<drive>` mounted-Windows-filesystem warning on successful workspace and pane status paths, DebugHost/SampleHost first-use copy tells operators that the app-owned WSL cache can be removed from that distro user's cache/home area, and focused source tests cover warning preservation plus copy assertions. Live WSL/server/GUI proof remains out of scope and not run for this lane.
- [x] Fixed the reusable control startup preflight blocker: `OpenCodeControl.StartAsync()` and automatic startup now skip host-local `Directory.Exists` validation only for `AcquisitionKind = ManagedWsl`, validate the public WSL target shape (`WslDistro`, authority, absolute Linux workspace path, no public endpoint/server-workspace override), keep local/current-RID and advanced external-endpoint host directory validation, and focused control tests prove managed WSL Linux paths reach runtime session creation while missing local paths still fail before session creation. Live WSL/server/GUI proof remains out of scope and not run for this lane.
- [x] Fixed final managed WSL resolver/docs gaps: runtime source now resolves packaged managed WSL `wsl.exe` only from `%SystemRoot%\System32\wsl.exe` or `%SystemRoot%\Sysnative\wsl.exe` with no ambient `PATH` fallback, focused source tests cover no-fallback and System32/Sysnative selection, current-state no longer claims an optional managed WSL Linux RID override, and this plan/ledger now distinguish source implementation from blocked/not-run live proof.
- [x] Merged latest `origin/dev` (`88b88b13185542bebf6a5f13e7447f4443c5582e`) into `ai/wsl-windows-sidecar-investigation`, resolving conflicts in current-state docs, RC prioritization docs, Zellij SampleHost workspace header code, and Zellij SampleHost tests by preserving managed WSL target labels/state plus upstream icon/focus assertions. Validation after resolution: `dotnet build OpenCodeAvalonia.sln -m:1` passed and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed; live WSL/server/GUI proof remains blocked/not run.
- [x] Implemented post-merge WSL source adaptations: top-level Windows dev/smoke launchers explicitly request managed WSL `linux-x64` package asset staging, control-owned default external-open behavior suppresses managed WSL file targets including `/home/...` and `/mnt/<drive>/...` while preserving URL opens, DebugHost suppresses managed WSL file targets in its default bridge shell-open path, and focused source tests/docs cover the behavior. Live Windows package/GUI/WSL proof remains blocked/not run by lane scope.
- [x] Recorded follow-up plan for the remaining Windows launcher hidden prerequisite: when the repo-local Linux `linux-x64` executable cache is absent, `run-windows.cmd`/`debug-windows.cmd` should build the repo-selected Linux sidecar automatically through Ubuntu WSL before packaging/launching.
