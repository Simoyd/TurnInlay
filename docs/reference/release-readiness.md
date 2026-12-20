# Release Readiness

**Publishing source is not a product release.** A public repository, a preview version number or a successful local build does not mean that packages, platform support or API compatibility are ready for downstream use.

> **Not release-ready.** TurnInlay is a buggy, security-unaudited alpha for education and evaluation. Existing controls and focused evidence are engineering safeguards, not a security or fitness guarantee. See `docs/reference/alpha-status-and-known-limitations.md`.

## Current Evidence Summary

| Surface | Current evidence | Honest conclusion |
| --- | --- | --- |
| Current release branch/commit | None designated | A working branch or local commit is not a release identity. Any authorized publication must record the exact commit and prove that the public default branch contains it. |
| CI | Parent and sidecar workflow YAML removed from the local candidate; no GitHub Actions jobs defined | Validation is local-only; no CI-backed current release-quality claim or verified remote job-state change. |
| Product tests | Deterministic, headless/fake, selected-artifact, and risk-focused subsets | Useful engineering evidence, not broad usability or security proof. |
| Current-RID sidecar | Local selected development artifact, commonly with fake/deterministic provider | Does not prove real-provider quality, release packaging, or multi-platform support. |
| Windows desktop/package | Source and focused tests plus incomplete operator checkpoints | `implemented-unvalidated`; no release claim. |
| Managed Ubuntu WSL | Source/fake/headless evidence; live Windows+WSL proof incomplete | `implemented-unvalidated`; no support claim. |
| Accessibility | Partial automated evidence; manual platform checks missing | Incomplete and unclaimed. |
| Release artifacts | Local/manual, unsigned, unattested previews | No public release-grade artifact exists from these routes. |

## Pre-Publication Operator Checklist

- Record the exact approved documentation/package commit. A branch name, working tree, plan status, or local validation result is not a publication identity.
- Verify that GitHub's public default branch contains that exact commit before changing repository visibility or directing evaluators to the repository. The 2026-08-21 audit found GitHub defaulting to stale `main` while `origin/main` was an ancestor of `origin/dev`; do not publish with only stale `main` carrying the public front door.
- Enable GitHub Private Vulnerability Reporting and verify that the repository's **Security → Advisories → Report a vulnerability** route is available before relying on `SECURITY.md` publicly.
- At the exact publication commit, regenerate the product NuGet packages and inspect their description, MIT license metadata, and packed root README for the alpha/security/support warning.
- Keep release, visibility, default-branch, merge, and push actions in their separately authorized closeout. This documentation unit does not perform them.

## Execution Boundary

WSL agents use only applicable WSL-native Linux routes, such as the repository's `.sh` packaging and native `.NET` validation commands. Windows `.cmd` routes, Windows-oriented `.ps1` routes, Windows package/lifecycle/UI proof, Windows provider launchers, and Windows-hosted CI are operator-owned in a separate Windows-native context. A request for Windows evidence made in a WSL thread does not authorize interop or CI dispatch; the WSL agent records the checkpoint as `not run` or `blocked on operator validation`.

## Current Package Scope
- Product assemblies under `src/` are packable with shared pre-release metadata from `Directory.Build.props`.
- Product assemblies target `.NET 10` only; release validation and package inspection should expect `lib/net10.0` assets only.
- The sample host is intentionally not packable; it remains a debug-container starter and manual smoke path.
- Packages include the root `README.md` and `NOTICE` for context and upstream attribution.
- Release builds map source paths and omit automatic Source Link URLs. Core and Runtime produce `.snupkg` symbols. Controls omits Release symbols because the Avalonia XAML compiler reintroduces physical checkout paths; use a local Debug build for debugging. Inspect all three `.nupkg` files, the two symbol packages and the repository commit together. Never publish a private build.
- The pre-release tech-demo may additionally produce an extracted app/demo artifact for manual review. That artifact is separate from the product NuGet packages and must not imply the sample hosts are product packages.
- The local/manual alpha app/demo artifact routes are `scripts/package-zellij-samplehost-portable.cmd` for Windows users who need a process-scoped execution-policy bypass around the PowerShell route, `scripts/package-zellij-samplehost-portable.ps1` for direct PowerShell-capable environments, and `scripts/package-zellij-samplehost-portable.sh` for WSL/Linux validation. They require a first positional release ID/profile label (for example, `main`) before packaging work starts; the scripts lowercase that label before validation/use, write the normalized value as marker `installId`, and use it to select the package configuration/runtime-state root, but it does not change DLL, assembly, NuGet, or package version metadata. They publish the non-packable Zellij SampleHost as a loose-folder `win-x64` framework-dependent app under ignored `artifacts/portable-zellij/`, write an app-local package marker/portable README/checksums, include manual OpenCode provider-setup launchers plus the narrow `TurnInlay.SidecarLauncher` helper, and zip the folder as `turninlay-<release-id>.win-x64.zip`. The extracted-folder ZIP is installer-free but requires an installed .NET 10 x64 Runtime or SDK; the package scripts fail before success metadata/ZIP creation if the app `.deps.json` files or staged package files show bundled .NET runtimepack output. The Windows PowerShell/CMD route rejects `-SkipSidecarEnsure` and treats missing/invalid release IDs, restore/clean/publish/SidecarEnsure failures, missing detached authority receipts, and missing `runtimes/win-x64/native/opencode.exe` or managed WSL `runtimes/linux-x64/native/` package assets as hard failures before ZIP creation. The WSL/Linux route does not stage Windows current-RID sidecars and emits only app-inspection output. These are local artifact routes only, not signing, attestation, SBOM, installer, update, or public release infrastructure.

- Portable ZIP creation is now exclusive to the Windows PowerShell/CMD route after exact current-RID and managed-WSL sidecar verification. `-SkipSidecarEnsure` fails before package launchers, marker, or ZIP creation. The WSL/Linux script emits only a loose `README-APP-ONLY.md` inspection folder with checksums and intentionally emits no package marker, provider launchers, or portable ZIP.

## First RC Scope
- First RC is single/current-RID only: it accepts exact stamped dev `2.5.1-turninlay.dev` supplied through the app-local or override path and pinned to gitlink/source/RID/executable-name/hash identity.
- Current source/gitlink, native V2 identity and candidate-specific proof/review status are recorded in [current state](../architecture/current-state.md); [validation history](../architecture/2026-11-01-sidecar-validation-history.md) retains earlier failures and dispositions. Prior acceptance is not proof for a newer source pin. Local development evidence does not establish release packaging, publication, signing, attestation, multi-RID support, Windows proof or real-provider quality. No clock repair, provider/network-cutoff repair or Windows deployment is implied.
- First RC preserves RID-aware resolver/provenance seams for future multi-RID packaging, but it does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix.
- The one-step Debug sample sidecar workflow is a development convenience and proof path, not release artifact distribution.
- Local current-RID sidecar proof can validate the selected app-local or override artifact against fake-provider runtime routes. It does not create CI, multi-RID, release packaging, signing, download, or real provider-quality evidence.
- Source and focused tests exist for shared leasing, global-event fanout, bootstrap, catalog/navigation, isolation, startup safeguards, tools/actions, and snapshot/persistence paths. This is mixed `E1`–`E3` evidence, not proof that the integrated product is usable, secure, or release-ready.

## Local Validation And Removed CI
- The parent `.github/workflows/ci.yml` and all 26 workflow YAML files in `upstream/opencode/.github/workflows/` are removed. This candidate defines no automatic or manually dispatched GitHub Actions jobs; the earlier manual-only CI plan is historical.
- This is file-only cleanup. Other `.github` metadata and local build/test/pack tools remain; GitHub settings, Apps, remote refs, and publication are unchanged by the local work. Remote job state is not verified, and the file removals take effect on GitHub only after separately authorized publication to the relevant branches.
- Record local build, fast-suite, workflow-harness, pack, and affected slow-risk results as applicable, using `docs/playbooks/test-selection.md`. Windows-native checks remain operator-owned; absence of native PowerShell is a proof limitation, not permission to install tools or invoke Windows interop.
- Current sidecar proof remains local/current-RID only; no CI, publication, download, signing, or custom-sidecar matrix validation is claimed.

## Runtime Sidecar Stance
- NuGet packages do not bundle a runtime sidecar yet.
- Built-in startup requires the repo-selected custom sidecar identity supplied through the supported app-local or override path; arbitrary custom suffixes are rejected.
- Official OpenCode sidecars, old official runtime caches, and ambient `PATH` executables are rejected as fallbacks.
- Published multi-RID custom sidecar releases, checksum/signature policy, and release cache/download identity remain future release work and are not required for the first single/current-RID RC. The built-in resolver does not currently accept release-version-only artifacts.

## V0 Alpha Tech-Demo Stance
- A manual/local v0 alpha tech-demo may be produced only as an explicitly pre-release, manual-review artifact. It remains security-unaudited and must not imply release-candidate readiness.
- The minimum package-side evidence for that checkpoint is: release build/pack at the exact package commit, product package inspection, extracted app/demo artifact inspection when the demo includes a runnable app, package-facing notes/README wording, current-RID sidecar provenance for the demo path, and the safe automated test/risk evidence available at that commit.
- The first pre-release tech-demo must cover the extracted self-hosting scenario routed through `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md`: running the packaged EXE directly from an app/demo copy installed or extracted outside the source checkout can target the WSL TurnInlay repo path while keeping package-owned shell state and derived runtime storage separate from source-run/debug-run state; `run-windows.cmd` from PowerShell against the WSL source directory remains a separate source-checkout route.
- The user/operator owns the demo acceptance pass: sidecar-security conversation, extracted-folder-to-WSL-repo manual smoke, DebugHost/SampleHost manual smoke, provider/demo-account setup safety, clean demo state, and review of screenshots/logs/diagnostics/snapshots/autosaves/shell-state files for secrets or local-path leakage.
- HTTP/SSE is present on the local built-in path with intended loopback, generated-auth, selected-artifact, and fail-closed controls. The design remains experimental and security-unaudited; these controls do not make the transport “safe” or acceptable for sensitive/production use.
- Alpha notes must say the demo uses a local exact stamped development current-RID sidecar artifact and must not imply public release-artifact availability.
- Direct packaged Zellij SampleHost launches read `turninlay-package.json` next to the executable and require a valid marker `installId`; missing, blank, unsafe, `source-dev`, or Windows-reserved install IDs fail closed instead of falling back to `main`. Valid markers use `%LOCALAPPDATA%/TurnInlay/<install-id>/` on Windows or the non-Windows local-app-data `turninlay/<install-id>/` root for shell state, environment metadata, derived runtime storage, and current-RID sidecar config/data/cache/state plus plugin metadata roots. Source/dev launches default to `%LOCALAPPDATA%/TurnInlay/source-dev/` on Windows or `turninlay/source-dev/` under non-Windows local app data. Release-profile package markers reject ambient development sidecar override variables unless the artifact is explicitly marked as a dev-snapshot route.
- Managed Ubuntu WSL package assets use the same runtime asset tree as current-RID app-local sidecars: `runtimes/linux-x64/native/`. Zellij current-RID catalog bootstrap and pane startup both use the metadata-owned Windows/source-dev or package `<EnvironmentRoot>/sidecar-state`; a custom shell-state path changes shell persistence/runtime storage only and cannot redirect the sidecar profile. Managed WSL remains separate: runner startup source-tests prove the runtime requires the versioned environment storage root before provisioning, uses the Windows package/source-dev environment root only to resolve a safe environment label, computes mutable OpenCode state under the WSL user's native `$HOME/.local/state/turninlay/<environment-label>/sidecar-state/`, rejects `/mnt`/DrvFS/9p-like resolved ancestors or final state-root placement, verifies native `config`, `data`, `cache`, `state`, and `locks` children, preserves the distro user's normal `HOME`/XDG/tool environment, and exports only `TURNINLAY_ENVIRONMENT_ROOT` before launching `opencode`. Managed WSL runner runtime/log metadata, WSL dev-build/sidecar caches, and active non-Windows host app-data/runtime roots use the Linux/non-Windows `turninlay` root. Windows/current-RID roots remain under the metadata-owned Windows environment root such as `%LOCALAPPDATA%/TurnInlay/<label>/sidecar-state/`; no migration copies old Linux roots during this pre-release iteration. Live Windows direct-versus-embedded current-RID and Windows-hosted managed-WSL catalog comparisons remain manual/not run until a Windows-native operator runs and records them; a request in a WSL thread never authorizes that interop route.
- Manual provider-setup launchers in source-dev and portable packages are side-effecting operator tooling only. No-argument launch opens the OpenCode TUI; raw CLI passthrough requires explicit `-Cli`. Package launchers select the adjacent marker's profile; Windows and managed-WSL stores remain physically separate, with no credential copying. The helper's verified `launch-*` and explicit `connect-*` scopes share [profile ownership and native API access](native-api-access.md); they never return runnable mutable paths to scripts. Real provider/account setup, Windows containment/ACLs and Windows-hosted managed-WSL execution still require operator proof. WSL agents never run these Windows launchers through interop.
- This checkpoint does not replace final WU11 Windows/current-RID validation, formal RC packaging evidence, provider/account manual QA, formal accessibility validation, stable API review, CI automation, signing/checksum policy, multi-RID sidecar support, or package-managed sidecar acquisition.

## Current Not Claimed
- Production-ready release posture.
- Stable `1.0` API compatibility.
- Package-managed sidecar acquisition.
- Bundled sidecar distribution.
- Complete multi-RID sidecar publication or validation.
- Release-grade sidecar checksum/signature policy.
- Full accessibility validation across any claimed operating-system matrix.
- Desktop-native IPC, PTY terminal, editor, browser, file-viewer, updater, or window-control parity in the reusable control.
- Embedded terminal, editor, browser, or file-viewer surfaces as TurnInlay repo-owned product or sample-host work; external opens remain delegated to host apps or the operating system.

## Required Before Stronger Release Claims
- Successful local `dotnet build TurnInlay.sln`.
- Successful local `bash scripts/run-fast-tests.sh` (the bounded canonical `Speed!=Slow`/`-m:1` selection).
- Successful local `dotnet pack TurnInlay.sln -c Release` without sample packages.
- Targeted slow/risk tests for touched runtime/control areas through the sidecar-aware route in `docs/playbooks/test-selection.md`, except its documented Windows lifecycle route.
- Live current-RID custom sidecar proof for any runtime route/event claim.
- Published multi-RID custom sidecar artifacts and integrity policy before claiming automatic downstream multi-RID sidecar availability.

## Release Evidence To Record
- Exact commit and local validation commands/results, including failures, skips, and blocked or unrun checks. CI is not applicable to this workflow-free candidate; no CI result URL is required or implied.
- Pack output and package content inspection.
- Current-RID custom sidecar provenance for any live runtime claim.
- Full helper-driven `Risk=RuntimeSidecar` result when sidecar behavior changes or release claims depend on it.
- Multi-control shared-sidecar proof before broader app/process-level sidecar sharing claims, including concurrent startup, same-workspace and cross-workspace sessions on one process, one-control reset/shutdown isolation, manager-owned global event fanout with directory filtering, coherent bootstrap capability facts, route-backed session lifecycle/catalog/navigation behavior, approval/question scoping, and no shell/file/tool execution leakage; Work Units 2-5 cover same-workspace leasing, global event demux, coherent bootstrap facts, and session catalog/navigation facts, while cross-workspace and broader safety scoping are pre-RC evidence.
- Relevant transcript/rendering slow-risk results when transcript projection changes materially.
- Manual accessibility evidence for the platform being claimed.
- Release notes or changelog entry tying package version, sidecar version, and known unsupported behavior together.
