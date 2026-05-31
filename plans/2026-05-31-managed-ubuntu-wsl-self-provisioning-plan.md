# Managed Ubuntu WSL Self-Provisioning Plan

Date: 2026-05-31

## Status

- Phase: planning locked by user direction; no product implementation in this slice.
- Branch context: follows `ai/wsl-windows-sidecar-investigation`, where source-tested managed WSL acquisition exists but live Windows+WSL proof and Linux sidecar self-provisioning are still missing.
- User decision: remove the manual WSL external-server path from the RC test-client direction. The desired route is managed WSL only.
- Current recommendation: make `run-windows.cmd` and `debug-windows.cmd` provision the Windows current-RID sidecar plus the Ubuntu WSL `linux-x64` custom sidecar before launching the host, so the operator does not manually start `opencode serve` and does not manually set `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH`.

## Locked Product/Test-Client Direction

The simple Windows test-client path should support:

1. Windows/local current-RID built-in sidecar.
2. Managed Ubuntu WSL built-in sidecar.
3. Windows and Ubuntu WSL panes/sessions running concurrently with separate lease buckets.

The simple Windows test-client path should not support:

1. Manual WSL external OpenCode servers.
2. User-entered external WSL server endpoints.
3. External endpoint auth UX for WSL.
4. Operator-owned `opencode serve` setup as the normal smoke route.
5. Arbitrary WSL distributions for the first managed test path.

Existing generic `ServerEndpoint` product contracts may still exist for advanced host-owned external servers until a separate breaking-change decision removes them. This plan rejects the SampleHost/DebugHost manual WSL external-server UX and future RC validation route, not necessarily every advanced external-server contract in the reusable runtime.

## Desired Operator Experience

From Windows PowerShell or Command Prompt, the operator should run one wrapper from the WSL checkout/worktree, for example:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\worktrees\OpenCodeAvalonia-wsl-windows-sidecar\run-windows.cmd"
```

The wrapper should:

1. Ensure/copy the Windows current-RID custom sidecar for the Windows host process.
2. Ensure/build/stamp the Ubuntu WSL `linux-x64` custom sidecar inside Ubuntu.
3. Pass the resolved Linux executable path to the Windows host process without requiring the operator to set `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` manually.
4. Launch SampleHost or DebugHost.
5. Let the host configure managed WSL via `OpenCodeRuntimeConfiguration.AcquisitionKind = ManagedWsl` and `ExecutionTarget = WslDistro` with an Ubuntu authority plus Linux workspace path.

The operator should not manually run `opencode serve` in WSL for the normal managed smoke.

## Ubuntu Scope

First managed support should be Ubuntu-only.

Preferred distro policy:

- Support an installed Ubuntu WSL distro whose name is exactly `Ubuntu` or starts with `Ubuntu-`, for example `Ubuntu-24.04`.
- Allow an explicit repo/test-client setting to choose one Ubuntu distro when multiple Ubuntu distros are installed.
- Fail clearly when no Ubuntu distro is available.
- Fail clearly when the selected distro is non-Ubuntu.
- Do not add Debian/Alpine/other-distro support in this RC test path.

The persisted execution target should still record the actual distro authority string, because `Ubuntu` and `Ubuntu-24.04` are different WSL authorities with different filesystems, tools, OpenCode config, and sidecar processes.

## Implementation Plan

### Phase 1: Remove Manual WSL External Route From The Test Client

- Remove `Manual WSL external server` from SampleHost workspace/pane target selectors.
- Remove SampleHost prompts for manual WSL external endpoint.
- Remove or rewrite manual-WSL-specific README text and tests so they no longer imply that operator-started external WSL servers are part of the intended test-client route.
- Keep fail-closed behavior for any persisted old manual WSL shell-state records. Prefer dropping those records to local/current or blocking exact recovery with a clear incompatibility message rather than silently replaying them as managed WSL.
- Do not add external endpoint auth as a substitute.

### Phase 2: Add Ubuntu WSL Sidecar Ensure/Provisioning

Preferred shape:

- Extend the existing `.NET` sidecar ensure tool, or add a narrowly owned companion mode, to support a `linux-x64` Ubuntu WSL target.
- The Windows wrappers call this provisioning step before launching DebugHost/SampleHost.
- The provisioning step runs WSL-side commands through `wsl.exe --distribution <UbuntuDistro> --exec ...` and produces a Linux executable plus the provenance stamp/hash that the managed WSL resolver already requires.
- Use the repo-selected custom sidecar source/version only. Do not fall back to official `opencode`, ambient `PATH`, old caches, or arbitrary custom suffixes.
- Cache the built Linux sidecar in an ignored, deterministic WSL-local artifact location and expose that resolved Linux path to the launched Windows host process.

Open implementation detail to settle during coding:

- Whether the Linux artifact cache lives under repo ignored `artifacts/opencode-sidecars/dev/linux-x64/` inside the WSL checkout, under a WSL app-data/home cache, or both with copy/stamp behavior matching the Windows current-RID path.
- Whether the ensure route builds directly from the WSL checkout's `upstream/opencode` or copies to a WSL-local Bun workspace before build. The route must preserve the current symlink/UNC safety lessons from the Windows sidecar ensure path.

### Phase 3: Wrapper Integration

`run-windows.cmd` and `debug-windows.cmd` should become the normal one-command managed-Windows-plus-managed-Ubuntu-WSL smoke entry points.

Required behavior:

- Detect the repo/worktree WSL path from the UNC checkout.
- Select or validate the Ubuntu distro.
- Ensure the Windows current-RID sidecar as today.
- Ensure the Ubuntu `linux-x64` sidecar.
- Set the managed WSL sidecar path for the child host process, preferably as an internal wrapper-provided environment variable rather than an operator prerequisite.
- Preserve visible failure output when WSL, Ubuntu, Bun, source cleanliness, provenance stamping, or sidecar version validation fails.

Do not make `run-windows.cmd` silently support arbitrary distros or official OpenCode binaries.

### Phase 4: DebugHost And SampleHost Managed WSL Smoke Surfaces

- SampleHost should keep explicit target selection but only show Windows/current-RID and managed Ubuntu WSL for this route.
- DebugHost should have a minimal managed Ubuntu WSL startup path or launch option so the reusable control/runtime can be smoke-tested without the full Zellij shell.
- The reusable `OpenCodeControl` should not own sidecar building/provisioning. The control consumes runtime configuration; provisioning belongs to the host/runtime wrapper/tooling boundary.
- Runtime should continue to own generated endpoint/auth/process details for managed WSL.

### Phase 5: Live Validation And Support Claim Gate

Managed Ubuntu WSL remains source-ready but not support-ready until live proof passes.

Required live proof:

- Wrapper provisions Windows current-RID sidecar and Ubuntu `linux-x64` sidecar from a clean checkout/worktree.
- DebugHost can start a managed Ubuntu WSL session.
- SampleHost can start a managed Ubuntu WSL pane.
- Windows and managed Ubuntu WSL panes run concurrently without sharing the wrong sidecar/server.
- Multiple managed Ubuntu WSL panes share the compatible Ubuntu WSL lease.
- WSL requests send the Linux workspace path in `x-opencode-directory`.
- Generated credentials are not passed on the command line, not persisted, and not printed in diagnostics.
- Normal close, startup failure, cancellation, and endpoint validation failure clean up only the runtime-owned WSL server process path; no broad `wsl --terminate` or broad `pkill opencode` cleanup.
- Missing Ubuntu, missing WSL prerequisites, missing source/build prerequisites, invalid Linux sidecar provenance, and unsupported distro all fail clearly.

## Validation Strategy

Source validation for the implementation slice:

- Focused SidecarEnsure/provisioning tests for Ubuntu distro selection, non-Ubuntu rejection, Linux artifact path resolution, provenance stamp writing, and visible failure text.
- Runtime tests for managed WSL acquisition identity, no external endpoint use, target-aware request headers, startup-failure latch scoping, and credential redaction.
- SampleHost/DebugHost tests that no manual WSL external endpoint UI remains in the simple test-client route.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.

Live validation for support claims:

- Windows wrapper smoke from the assigned task worktree.
- `Risk=RuntimeSidecar` with both Windows current-RID asset root and managed Ubuntu WSL artifact available.
- Manual/operator GUI proof for DebugHost and SampleHost because agents must not launch GUI hosts without explicit authorization.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual WSL external server route | Rejected for RC test-client direction | Remove from SampleHost/DebugHost intended route. Do not add external endpoint auth as WSL solution. |
| Ubuntu distro identity | Open implementation detail | Support Ubuntu-only; choose exact default/override behavior during implementation. |
| Linux custom sidecar self-provisioning | Required | Wrapper/tooling must build/ensure/stamp the Ubuntu `linux-x64` sidecar so the operator does not manually provide `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH`. |
| Artifact cache location | Open implementation detail | Decide repo ignored artifact path versus WSL app-data/home cache during implementation. |
| Live Windows+Ubuntu WSL proof | Blocked/not run | Requires explicit operator authorization and available Windows+Ubuntu WSL environment. |
| WSL process cleanup proof | Blocked/not run | Required before support claim; source tests are not enough. |
| External `ServerEndpoint` product contract removal | Not decided | This plan rejects the simple test-client manual WSL external route; broader public contract removal needs separate compatibility review. |

## Done Ledger

- [x] Recorded user decision to remove manual WSL external server from the RC test-client direction.
- [x] Recorded desired one-command wrapper behavior for Windows current-RID plus managed Ubuntu WSL provisioning.
- [x] Recorded Ubuntu-only scope for first managed WSL support.
- [x] Recorded that DebugHost should also get a minimal managed Ubuntu WSL smoke route.
- [x] Preserved control/runtime boundary: `OpenCodeControl` consumes configuration; wrapper/tooling/runtime own provisioning and launch.
- [x] Recorded validation and live-proof gates before any support claim.
