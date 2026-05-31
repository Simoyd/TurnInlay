# Managed Ubuntu WSL Runtime Self-Provisioning Plan

Date: 2026-05-31

## Status

- Phase: max-confidence planning updated; no product implementation in this slice.
- Branch context: follows `ai/wsl-windows-sidecar-investigation`, where source-tested managed WSL acquisition exists but live Windows+WSL proof and packaged Linux sidecar runtime provisioning are still missing.
- User decision: remove the manual WSL external-server path from the RC test-client direction. The desired route is managed WSL only.
- Superseding clarification: final packaged Windows app/EXE runtime must own Ubuntu WSL sidecar install, verification, launch, lifecycle, and cleanup. `run-windows.cmd` and `debug-windows.cmd` may remain development convenience launchers and package/build asset warmers, but they must not be the product provisioning architecture.
- Current recommendation: package the repo-selected Windows sidecar plus the Ubuntu WSL `linux-x64` sidecar asset/manifest with the Windows app, then install/verify the Linux asset into the selected Ubuntu distro on first managed WSL use and before each launch as needed.

## Human Decisions

None for the conservative implementation path.

Default assumptions now locked unless the user explicitly changes them:

- The app requires an already installed Ubuntu WSL distro; it does not install WSL or Ubuntu itself.
- The deliverable can be a Windows app package/folder/installer containing the EXE plus immutable sidecar assets. A literal single-file EXE is possible but not the default because it complicates native asset extraction and provenance.
- Managed WSL stays loopback-only for first support. Non-loopback, WSL-IP fallback, firewall/portproxy changes, or `0.0.0.0` binding require a separate security decision.
- First support is Ubuntu `linux-x64` only. Windows ARM64/Ubuntu ARM64 and non-Ubuntu distros are out of scope unless explicitly promoted.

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

The current managed WSL launch shape can remain the foundation, but support claims need harder lifecycle proof.

Required behavior:

- Launch with `wsl.exe --distribution <UbuntuDistro> --exec <installed-sidecar> serve ...`.
- Bind to loopback only for first support. Reject non-loopback reported endpoints.
- Keep generated credentials runtime-owned, ephemeral, redacted, not persisted, and not passed on command-line arguments.
- Continue using allowlisted WSL environment/`WSLENV` only if accepted for the local-user threat model; consider a tiny WSL-side runner or private readiness/auth channel if live proof or threat review shows environment handoff is insufficient.
- Add exact process/process-group supervision for the WSL sidecar before support claims. A small runtime-owned WSL runner is acceptable if it helps record non-secret metadata, start the sidecar in an exact group, emit readiness, and stop only that verified group.
- Do not use `wsl --shutdown`, `wsl --terminate`, broad `pkill opencode`, or distro-wide cleanup.
- Do not treat Windows Job Object containment of `wsl.exe` as proof that Linux child processes are cleaned up.

### Phase 5: DebugHost And SampleHost Managed WSL Smoke Surfaces

- SampleHost should keep explicit target selection but only show Windows/current-RID and managed Ubuntu WSL for this route.
- DebugHost should have a minimal managed Ubuntu WSL startup path or launch option so the reusable control/runtime can be smoke-tested without the full Zellij shell.
- The reusable `OpenCodeControl` should not own sidecar building/provisioning. The control consumes runtime configuration; provisioning belongs to runtime/package/tooling boundaries.
- Runtime should continue to own generated endpoint/auth/process details for managed WSL.

### Phase 6: Live Validation And Support Claim Gate

Managed Ubuntu WSL remains source-ready but not support-ready until live proof passes.

Required live proof:

- A packaged Windows app/output contains Windows current-RID sidecar plus Ubuntu `linux-x64` sidecar asset/manifest.
- Runtime installs/verifies the Ubuntu sidecar inside WSL without repo checkout, Bun, Git, submodule, wrapper, or manual env-var prerequisites.
- DebugHost can start a managed Ubuntu WSL session.
- SampleHost can start a managed Ubuntu WSL pane.
- Windows and managed Ubuntu WSL panes run concurrently without sharing the wrong sidecar/server.
- Multiple managed Ubuntu WSL panes share the compatible Ubuntu WSL lease.
- WSL requests send the Linux workspace path in `x-opencode-directory`.
- Generated credentials are not passed on the command line, not persisted, and not printed in diagnostics.
- Normal close, startup failure, cancellation, and endpoint validation failure clean up only the runtime-owned WSL server process/process group; no broad `wsl --terminate`, `wsl --shutdown`, or broad `pkill opencode` cleanup.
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
- Same-user Linux processes may be able to inspect process environments depending on WSL/Linux settings. Generated env/`WSLENV` auth handoff is acceptable for the current local-user threat model, but not for a hostile same-user threat model.
- WSL networking varies by Windows/WSL configuration. First support should stay loopback-only and fail clearly instead of adding non-loopback fallback.
- Process cleanup is the largest support risk. It needs live proof or a WSL-side runner; killing the Windows `wsl.exe` process is not sufficient evidence.

## Validation Strategy

Source validation for the implementation slice:

- Packaging/asset tests for Windows package output including explicit Linux `linux-x64` sidecar archive/manifest.
- Runtime provisioner tests for packaged asset discovery, Ubuntu distro selection, non-Ubuntu rejection, Linux install path construction, staging/promotion behavior, provenance parsing, and visible failure text.
- Runtime tests for managed WSL acquisition identity, no external endpoint use, target-aware request headers, startup-failure latch scoping, credential redaction, and no command-line secrets.
- SampleHost/DebugHost tests that no manual WSL external endpoint UI remains in the simple test-client route.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.

Live validation for support claims:

- Windows packaged-app smoke from the assigned task worktree/package output.
- `Risk=RuntimeSidecar` with both Windows current-RID asset root and managed Ubuntu WSL packaged artifact available.
- Manual/operator GUI proof for DebugHost and SampleHost because agents must not launch GUI hosts without explicit authorization.
- Explicit WSL process cleanup proof on normal close, startup failure, endpoint validation failure, and cancellation.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual WSL external server route | Rejected for RC test-client direction | Remove from SampleHost/DebugHost intended route. Do not add external endpoint auth as WSL solution. |
| Runtime-managed packaged provisioning | Required | Final app runtime must install/verify/launch managed Ubuntu WSL from packaged assets; wrappers are dev convenience only. |
| Ubuntu distro identity | Defaulted | Existing installed Ubuntu only. Exact `Ubuntu`, default Ubuntu, sole `Ubuntu-*`, or explicit setting; fail otherwise. |
| Literal single-file EXE versus app package/folder | Defaulted to package/folder assets | Single-file can be revisited if explicitly required. |
| Linux custom sidecar packaged asset | Required | Build/release tooling must produce an immutable Ubuntu `linux-x64` custom sidecar archive/manifest for runtime to install. |
| WSL install/cache location | Defaulted | WSL-local app-owned XDG cache/fallback under selected distro user; no workspace/system/global path writes. |
| Live Windows+Ubuntu WSL proof | Blocked/not run | Requires explicit operator authorization and available Windows+Ubuntu WSL environment. |
| WSL process cleanup proof | Blocked/not run | Required before support claim; source tests and Windows Job Object containment are not enough. |
| External `ServerEndpoint` product contract removal | Not decided | This plan rejects the simple test-client manual WSL external route; broader public contract removal needs separate compatibility review. |

## Done Ledger

- [x] Recorded user decision to remove manual WSL external server from the RC test-client direction.
- [x] Recorded user clarification that packaged Windows app runtime, not wrapper/build scripts, owns Ubuntu WSL install/verify/launch/cleanup.
- [x] Ran four read-only xhigh review lanes covering ADE patterns, WSL security/lifecycle, packaging/deployment, and repo implementation fit.
- [x] Recorded that runtime/on-connect backend installation is a normal ADE pattern and not weird when transparent/app-owned/versioned.
- [x] Recorded that bundling the Linux WSL backend in the Windows package is somewhat unusual versus download-on-connect but justified by custom-sidecar provenance and simple/offline test-client goals.
- [x] Recorded Ubuntu-only `linux-x64` scope for first managed WSL support.
- [x] Recorded that DebugHost should also get a minimal managed Ubuntu WSL smoke route.
- [x] Preserved control/runtime boundary: `OpenCodeControl` consumes configuration; runtime/package/tooling own asset discovery, WSL provisioning, launch, and cleanup.
- [x] Recorded validation and live-proof gates before any support claim.
