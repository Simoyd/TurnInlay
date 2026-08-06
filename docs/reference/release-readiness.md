# Release Readiness

This note records the current pre-release packaging and validation stance.

## Execution Boundary

WSL agents use only applicable WSL-native Linux routes, such as the repository's `.sh` packaging and native `.NET` validation commands. Windows `.cmd` routes, Windows-oriented `.ps1` routes, Windows package/lifecycle/UI proof, Windows provider launchers, and Windows-hosted CI are operator-owned in a separate Windows-native context. A request for Windows evidence made in a WSL thread does not authorize interop or CI dispatch; the WSL agent records the checkpoint as `not run` or `blocked on operator validation`.

## Current Package Scope
- Product assemblies under `src/` are packable with shared pre-release metadata from `Directory.Build.props`.
- Product assemblies target `.NET 10` only; release validation and package inspection should expect `lib/net10.0` assets only.
- The sample host is intentionally not packable; it remains a debug-container starter and manual smoke path.
- Packages include the root `README.md` and `NOTICE` for context and upstream attribution.
- The pre-release tech-demo may additionally produce an extracted app/demo artifact for manual review. That artifact is separate from the product NuGet packages and must not imply the sample hosts are product packages.
- The local/manual alpha app/demo artifact routes are `scripts/package-zellij-samplehost-portable.cmd` for Windows users who need a process-scoped execution-policy bypass around the PowerShell route, `scripts/package-zellij-samplehost-portable.ps1` for direct PowerShell-capable environments, and `scripts/package-zellij-samplehost-portable.sh` for WSL/Linux validation. They require a first positional release ID/profile label (for example, `main`) before packaging work starts; the scripts lowercase that label before validation/use, write the normalized value as marker `installId`, and use it to select the package configuration/runtime-state root, but it does not change DLL, assembly, NuGet, or package version metadata. They publish the non-packable Zellij SampleHost as a loose-folder `win-x64` framework-dependent app under ignored `artifacts/portable-zellij/`, write an app-local package marker/portable README/checksums, include manual OpenCode provider-setup launchers plus the narrow `OpenCodeAvalonia.OpenCodeLauncher` helper, and zip the folder as `opencodeavalonia-<release-id>.win-x64.zip`. The extracted-folder ZIP is installer-free but requires an installed .NET 10 x64 Runtime or SDK; the package scripts fail before success metadata/ZIP creation if the app `.deps.json` files or staged package files show bundled .NET runtimepack output. The Windows PowerShell/CMD route rejects `-SkipSidecarEnsure` and treats missing/invalid release IDs, restore/clean/publish/SidecarEnsure failures, missing detached authority receipts, and missing `runtimes/win-x64/native/opencode.exe` or managed WSL `runtimes/linux-x64/native/` package assets as hard failures before ZIP creation. The WSL/Linux route does not stage Windows current-RID sidecars and emits only app-inspection output. These are local artifact routes only, not signing, attestation, SBOM, installer, update, or public release infrastructure.

- Portable ZIP creation is now exclusive to the Windows PowerShell/CMD route after exact current-RID and managed-WSL sidecar verification. `-SkipSidecarEnsure` fails before package launchers, marker, or ZIP creation. The WSL/Linux script emits only a loose `README-APP-ONLY.md` inspection folder with checksums and intentionally emits no package marker, provider launchers, or portable ZIP.

## First RC Scope
- First RC is single/current-RID only: it supports exact stamped dev `1.18.13-avalonia.dev` supplied through the app-local or override path for the host's current RID and pinned to the repo gitlink/source/RID/executable-name/hash identity.
- First RC preserves RID-aware resolver/provenance seams for future multi-RID packaging, but it does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix.
- The one-step Debug sample sidecar workflow is a development convenience and proof path, not release artifact distribution.
- Local current-RID sidecar proof can validate the selected app-local or override artifact against fake-provider runtime routes. It does not create CI, multi-RID, release packaging, signing, download, or real provider-quality evidence.
- Same-workspace and cross-workspace shared sidecar leasing, manager-owned `/global/event` fanout, coherent compact `/provider/runtime` plus `/agent`/`/command` bootstrap facts, route-backed session catalog/navigation facts, focused request/event/session/directory isolation, sidecar startup/connection security, tool/action visibility, and local snapshot truth/persistence proof are implemented for the compatible built-in path. The compact provider route retains selectable rows with unknown context as null Runtime metadata, preserves known positive context, reports one nullable effective default, and publishes valid-empty/unsupported/unknown route state without exposing provider configuration. Advanced external endpoints retain `/provider`. Broader shared-topology release claims still require composer reproof, post-parity sample/smoke proof, and Windows/current-RID closeout work units; real provider auth, OAuth, account/config mutation, credential storage, and provider-settings claims remain unclaimed and manual-QA-gated. Local current-RID proof for the integrated path must show multiple built-in sessions sharing one validated custom sidecar process, one global event stream, coherent current capability facts, route-backed session lifecycle/catalog behavior, no premature process teardown, and no cross-session or cross-directory leakage.

## CI
- `.github/workflows/ci.yml` is temporarily manual-only through `workflow_dispatch`; it does not run automatically for push or pull request events.
- When manually dispatched, the workflow runs restore, Release build, serialized fast tests, workflow-helper integration tests under PowerShell 7 and Windows PowerShell 5.1, and product pack smoke on Windows.
- A Windows-native operator owns that manual dispatch. WSL agents never dispatch the workflow or use it as validation from the WSL context.
- Slow risk groups, live custom-sidecar proof, and multi-platform/manual sample smoke are not part of this first CI workflow.
- Current sidecar proof is local-only; CI does not build, publish, download, sign, or validate the custom sidecar matrix.

## Runtime Sidecar Stance
- NuGet packages do not bundle a runtime sidecar yet.
- Built-in startup requires the repo-selected custom sidecar identity supplied through the supported app-local or override path; arbitrary custom suffixes are rejected.
- Official OpenCode sidecars, old official runtime caches, and ambient `PATH` executables are rejected as fallbacks.
- Published multi-RID custom sidecar releases, checksum/signature policy, and release cache/download identity remain future release work and are not required for the first single/current-RID RC. The built-in resolver does not currently accept release-version-only artifacts.

## V0 Alpha Tech-Demo Stance
- A manual/local v0 alpha tech-demo package is acceptable before final WU11/RC closeout if it is labeled as a pre-release/manual-review artifact and does not claim release-candidate readiness.
- The minimum package-side evidence for that checkpoint is: release build/pack at the exact package commit, product package inspection, extracted app/demo artifact inspection when the demo includes a runnable app, package-facing notes/README wording, current-RID sidecar provenance for the demo path, and the safe automated test/risk evidence available at that commit.
- The first pre-release tech-demo must cover the extracted self-hosting scenario routed through `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md`: running the packaged EXE directly from an app/demo copy installed or extracted outside the source checkout can target the WSL OpenCodeAvalonia repo path while keeping package-owned shell state and derived runtime storage separate from source-run/debug-run state; `run-windows.cmd` from PowerShell against the WSL source directory remains a separate source-checkout route.
- The user/operator owns the demo acceptance pass: sidecar-security conversation, extracted-folder-to-WSL-repo manual smoke, DebugHost/SampleHost manual smoke, provider/demo-account setup safety, clean demo state, and review of screenshots/logs/diagnostics/snapshots/autosaves/shell-state files for secrets or local-path leakage.
- HTTP/SSE between the host and built-in managed sidecar is acceptable for a local alpha demo only under the current built-in protections: loopback-only endpoint validation, generated Basic auth on runtime HTTP/SSE requests, selected custom current-RID sidecar artifact proof, fail-closed unsafe endpoint/auth behavior, and no host-provided arbitrary `ServerEndpoint` demo path.
- Alpha notes must say the demo uses a local exact stamped development current-RID sidecar artifact and must not imply public release-artifact availability.
- Direct packaged Zellij SampleHost launches read `opencodeavalonia-package.json` next to the executable and require a valid marker `installId`; missing, blank, unsafe, `source-dev`, or Windows-reserved install IDs fail closed instead of falling back to `main`. Valid markers use `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/` on Windows or the non-Windows local-app-data `opencodeavalonia/<install-id>/` root for shell state, environment metadata, derived runtime storage, and current-RID sidecar config/data/cache/state plus plugin metadata roots. Source/dev launches default to `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/` on Windows or `opencodeavalonia/source-dev/` under non-Windows local app data. Release-profile package markers reject ambient development sidecar override variables unless the artifact is explicitly marked as a dev-snapshot route.
- Managed Ubuntu WSL package assets use the same runtime asset tree as current-RID app-local sidecars: `runtimes/linux-x64/native/`. Zellij current-RID catalog bootstrap and pane startup both use the metadata-owned Windows/source-dev or package `<EnvironmentRoot>/sidecar-state`; a custom shell-state path changes shell persistence/runtime storage only and cannot redirect the sidecar profile. Managed WSL remains separate: runner startup source-tests prove the runtime requires the versioned environment storage root before provisioning, uses the Windows package/source-dev environment root only to resolve a safe environment label, computes mutable OpenCode state under the WSL user's native `$HOME/.local/state/opencodeavalonia/<environment-label>/sidecar-state/`, rejects `/mnt`/DrvFS/9p-like resolved ancestors or final state-root placement, verifies native `config`, `data`, `cache`, `state`, and `locks` children, preserves the distro user's normal `HOME`/XDG/tool environment, and exports only `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` before launching `opencode`. Managed WSL runner runtime/log metadata, WSL dev-build/sidecar caches, and active non-Windows host app-data/runtime roots use the Linux/non-Windows `opencodeavalonia` root. Windows/current-RID roots remain under the metadata-owned Windows environment root such as `%LOCALAPPDATA%/OpenCodeAvalonia/<label>/sidecar-state/`; no migration copies old Linux roots during this pre-release iteration. Live Windows direct-versus-embedded current-RID and Windows-hosted managed-WSL catalog comparisons remain manual/not run until a Windows-native operator runs and records them; a request in a WSL thread never authorizes that interop route.
- Manual provider-setup launchers in source-dev and portable packages are side-effecting operator tooling only. No-argument launch opens the OpenCode TUI; raw CLI passthrough requires explicit `-Cli`. Package launchers require the adjacent marker install id, use `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/sidecar-state/` for Windows setup, use separate native WSL `$HOME/.local/state/opencodeavalonia/<install-id>/sidecar-state/` for WSL setup, preserve normal user/tool environment variables, set only `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` plus `OPENCODE_DISABLE_AUTOUPDATE=1` for OpenCode state isolation, and do not copy credentials between Windows and WSL stores. They invoke the helper's in-process `launch-current` or `launch-managed-wsl` operation so verified mutable paths are never returned to scripts. WSL agents never run these Windows launchers through interop; provider/account setup and same-profile SampleHost concurrency remain manual-QA-gated.
- This checkpoint does not replace final WU11 Windows/current-RID validation, formal RC packaging evidence, provider/account manual QA, formal accessibility validation, stable API review, CI automation, signing/checksum policy, multi-RID sidecar support, or package-managed sidecar acquisition.

## Current Not Claimed
- Production-ready release posture.
- Stable `1.0` API compatibility.
- Package-managed sidecar acquisition.
- Bundled sidecar distribution.
- Complete multi-RID sidecar publication or validation.
- Release-grade sidecar checksum/signature policy.
- Full accessibility validation across supported operating systems.
- Desktop-native IPC, PTY terminal, editor, browser, file-viewer, updater, or window-control parity in the reusable control.
- Embedded terminal, editor, browser, or file-viewer surfaces as OpenCodeAvalonia repo-owned product or sample-host work; external opens remain delegated to host apps or the operating system.

## Required Before Stronger Release Claims
- Successful local `dotnet build OpenCodeAvalonia.sln`.
- Successful local `bash scripts/run-fast-tests.sh` (the bounded canonical `Speed!=Slow`/`-m:1` selection).
- Successful local `dotnet pack OpenCodeAvalonia.sln -c Release` without sample packages.
- Targeted slow/risk tests for touched runtime/control areas through the sidecar-aware route in `docs/playbooks/test-selection.md`, except its documented Windows lifecycle route.
- Live current-RID custom sidecar proof for any runtime route/event claim.
- Published multi-RID custom sidecar artifacts and integrity policy before claiming automatic downstream multi-RID sidecar availability.

## Release Evidence To Record
- Exact commit and CI result URL/status.
- Pack output and package content inspection.
- Current-RID custom sidecar provenance for any live runtime claim.
- Full helper-driven `Risk=RuntimeSidecar` result when sidecar behavior changes or release claims depend on it.
- Multi-control shared-sidecar proof before broader app/process-level sidecar sharing claims, including concurrent startup, same-workspace and cross-workspace sessions on one process, one-control reset/shutdown isolation, manager-owned global event fanout with directory filtering, coherent bootstrap capability facts, route-backed session lifecycle/catalog/navigation behavior, approval/question scoping, and no shell/file/tool execution leakage; Work Units 2-5 cover same-workspace leasing, global event demux, coherent bootstrap facts, and session catalog/navigation facts, while cross-workspace and broader safety scoping are pre-RC evidence.
- Relevant transcript/rendering slow-risk results when transcript projection changes materially.
- Manual accessibility evidence for the platform being claimed.
- Release notes or changelog entry tying package version, sidecar version, and known unsupported behavior together.
