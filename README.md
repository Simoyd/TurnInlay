# OpenCodeAvalonia

> OpenCodeAvalonia is an independent fork/framework built on OpenCode. It is not built by, affiliated with, or endorsed by the OpenCode team.

> [!WARNING]
> **Alpha — educational and evaluation use only.** Main scenarios can run, but the project is buggy and incomplete. Substantial portions were AI-assisted and have not received comprehensive human review or end-to-end validation. Some major features are known broken or unusable, and many secondary features are unavailable or unclassified. The project has not received a comprehensive security audit; vulnerabilities may exist. Do not use it with sensitive data, in production, or for critical workflows. No support or response-time commitment is provided. Use at your own risk. The software is provided “AS IS” under the [MIT License](LICENSE).

“Educational and evaluation use only” is safety guidance, not a restriction on the permissions granted by the MIT License.

OpenCodeAvalonia is an experimental control-first Avalonia/.NET foundation for OpenCode-backed session UI and runtime integration. The repository contains substantial source and test scaffolding, but source presence and test counts do not mean a feature is usable, reliable, secure, or release-ready. See [Alpha Status And Known Limitations](docs/reference/alpha-status-and-known-limitations.md), [Security](SECURITY.md), and [Support](SUPPORT.md) before evaluating it.

Current product, sample, and test projects target `.NET 10` only; earlier target framework baselines are not retained.

The intended product boundary is the foundation itself, not a finished shell product or one required application shape.

The long-term goal is to become a useful open-source foundation for teams that want OpenCode-backed workflow infrastructure in their own Avalonia/.NET toolchain instead of inside a vendor-defined shell.

## Status

Early alpha. Security-unaudited. Not supported for production use.

The authoritative functional-status and evidence matrix is in [Alpha Status And Known Limitations](docs/reference/alpha-status-and-known-limitations.md). Unlisted or unclassified behavior must be treated as `unknown`, not working.

### API stability

The public API is intentionally **not stable** and should not be treated as close to, or representative of, a future `1.0` API. OpenCodeAvalonia is still pre-first-RC/preview-stage: repo-owned control, runtime, and contract surfaces may be renamed, removed, narrowed, or reclassified before stable package claims. The experimental default path is the black-box `OpenCodeControl` with built-in runtime startup; retained host-provided session and direct runtime-session seams are advanced preview escape hatches, not a hardened third-party adapter framework.

### Preview package status

The current portable package path is a local/manual alpha preview for extracted-folder review of the Zellij SampleHost. It is a framework-dependent Windows `win-x64` package and requires an installed .NET 10 x64 Runtime or SDK. Direct packaged EXE launch reads `opencodeavalonia-package.json` next to the executable, uses package-owned mutable state under `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/`, and keeps source/dev runs separate under `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/`.

Preview artifacts are not signed. Package checksums are for accidental corruption detection only; they are not signing, attestation, certification, or release-grade authenticity evidence. Signing/certification is deferred to the RC/public release path.

First RC is single/current-RID only for sidecar support; it will not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix. Additional route-first runtime seams, stronger compaction/snapshot proof, release-sidecar integrity posture, accessibility/manual validation, host-session compatibility hardening, deeper API minimization, later SampleHost parity reproof, and follow-up sample refinement are before-RC or stronger-release-claim work, not prerequisites for a local/manual alpha preview package.

## Why This Exists

AI-assisted development capability increasingly becomes part of a company's internal toolchain and workflow stack, not just another standalone app.

For some teams, a finished vendor product is the right tradeoff. For others, it creates constraints:

- recurring platform spend
- roadmap dependence
- a shell and workflow shaped around someone else's priorities
- friction around enterprise-specific approvals, persistence, identity, and surrounding tools
- real exit cost later when the team wants to migrate or take control back

If OpenCode-backed capability needs to live inside your own engineering stack, the framework layer matters.

OpenCodeAvalonia exists for teams that want to evaluate reusable infrastructure, currently unstable integration seams, and host-owned control over workflow, policy, UX, and future tooling choices.

## Not claimed yet

- RC readiness.
- Stable API or `1.0` compatibility.
- Signed or certified artifacts.
- Installer, MSIX/MSI, updater, attestation, or SBOM.
- CI-backed release quality unless a specific release record says otherwise.
- Complete multi-RID sidecar distribution or validation.
- Package-managed sidecar acquisition for downstream hosts.
- Provider/account/OAuth/settings UX ownership.
- Formal accessibility validation.
- Production support posture.
- Comprehensive security review or security assurance.
- Reliable operation across the advertised source-present feature set.
- Human review of all AI-assisted implementation.

## Why Avalonia

Avalonia is the UI layer because this project is meant to be embedded into host-owned .NET software, not shipped as one fixed ADE or IDE shell. It gives the framework a cross-platform-capable C#/XAML control surface for teams building internal tools, productivity apps, and developer workflow platforms around their own shell and policy; release support claims still follow the validation evidence in `docs/reference/release-readiness.md`.

- Compared with WPF or WinUI, Avalonia keeps familiar XAML-style application patterns without being Windows-only.
- Compared with browser-shell or non-.NET UI stacks, it keeps the operator surface, domain models, tests, and host integration in the .NET ecosystem.
- Because Avalonia renders its own cross-platform-capable UI, `OpenCodeControl` can provide a consistent branded operator surface while the host owns composition, identity, storage, and surrounding tools.
- Avalonia's official documentation/API tooling can support AI-assisted UI work; interactive Avalonia Developer Tools remain prohibited in this repository.

The point is not that every team should choose Avalonia. The source is aimed at teams evaluating Avalonia/.NET host integration on platforms and paths they validate for themselves; this alpha does not provide a broad platform-support promise.

## What This Repository Provides

Think of it as a reusable AI operator surface plus runtime/session infrastructure for host software.

The following list describes repository components and intended responsibilities, not verified availability. Consult the [status matrix](docs/reference/alpha-status-and-known-limitations.md) before relying on any item.

- `src/OpenCodeAvalonia.Controls`
  The embeddable `OpenCodeControl` UI component for one active OpenCode session, with default automatic bare-control startup, reusable session-menu workspace selection, transcript UI, status, cancellation, approvals, and message actions inside host software. Advanced hosts can set `StartupMode="HostManaged"` to keep explicit startup/workspace policy.

- `src/OpenCodeAvalonia.Runtime`
  Built-in OpenCode-backed runtime adapter with startup, custom app-local sidecar support, automatic same-workspace and cross-workspace shared sidecar leasing for compatible built-in sessions, manager-owned global event fanout, coherent provider/agent/command bootstrap facts, route-backed session catalog/navigation facts, HTTP plus SSE transport, snapshots, autosave, and stable-resume mechanics. Official OpenCode sidecars, old official caches, and ambient `PATH` executables are unsupported fallbacks.

- `src/OpenCodeAvalonia.Core`
  Durable host-facing contracts, normalized session models, approvals, questions, capabilities, and external-open requests.

- `tests/`
  Mixed evidence around contracts, runtime behavior, lifecycle rules, transcript performance, and control behavior. Much of it is deterministic, headless, fake-server/provider, or stub-lifecycle evidence and does not establish product fitness.

- `samples/`
  A runnable `OpenCodeAvalonia.DebugHost` for smoke testing `OpenCodeControl` in a host plus `OpenCodeAvalonia.ZellijSampleHost` as an early richer host-owned shell/layout proof with dynamic sample panes. `SampleOrchestration` is rejected; product-worthy integration belongs under `src/`, and sample-shell/demo convenience stays inside sample-host projects.

## Where It Fits

OpenCodeAvalonia is meant to sit inside a broader internal developer toolchain, workflow stack, or platform foundation.

Use it when OpenCode-backed session UX needs to live inside your own host software rather than in a vendor-defined external app, or when you need embeddable AI UI and in-app AI integration without adopting a full shell.

The framework owns the common reusable infrastructure:

- embeddable operator surface
- runtime startup and transport
- streaming session state
- approvals and questions
- tool visibility
- persistence and restore mechanics
- host integration seams

The host (you) still owns shell composition, workflow doctrine, identity, approval policy, storage policy, branding, and surrounding tools.

## Who May Want To Evaluate This

This alpha is for learning, source review, experimentation, and contribution—not operational deployment.

- teams building custom AI-enabled developer workflows inside an existing product or internal tool
- teams that want an embeddable AI operator surface instead of a vendor-owned workspace
- platform teams that need host-managed policy, approvals, persistence, and surrounding UX
- teams that want reusable transcript/session infrastructure instead of rebuilding the same runtime and UI seams from scratch

## Repository Product Boundary

- control-first framework foundation anchored by `OpenCodeControl`
- reusable runtime and contract layers under `src/`
- starter/reference paths under `samples/`
- one-control debug/proof host under `samples/OpenCodeAvalonia.DebugHost`
- separate early richer Zellij-style sample shell under `samples/OpenCodeAvalonia.ZellijSampleHost`
- no `SampleOrchestration` project or future sample orchestration layer; common runtime/session/control integration should move into `src/`, while sample-shell/demo convenience stays inside sample-host projects
- not a finished end-user shell product
- not one canonical shell or workflow doctrine
- not an embedded editor, browser, or general file-viewer shell

## Reference Starter Path

The `samples/` path is intended as a small starter path, not as the public product contract.

The first starter is `samples/OpenCodeAvalonia.DebugHost`, a focused debug container that embeds one `OpenCodeControl`, starts the black-box runtime path from a host-provided workspace, logs control events, and delegates external opens through a debug-host `HostBridge`; approvals/questions remain composer-contained by default unless the host explicitly opts into bridge routing.

The richer public sample-host direction is represented by `samples/OpenCodeAvalonia.ZellijSampleHost`, an early Zellij-style shell proof around host-owned tabs, panes, workspace paths, and real `OpenCodeControl` instances. `SampleOrchestration` is rejected: if duplicated DebugHost/SampleHost code is product-worthy integration, it belongs in `src/`; sample-shell/demo convenience stays in the relevant sample host project.

That path is there to help teams get moving faster, but it is not meant to define the architecture for everyone.

## Quick Start

These are contributor/evaluation commands, not a production installation path. A successful build or test run does not promote feature status.

```bash
dotnet build OpenCodeAvalonia.sln
bash scripts/run-fast-tests.sh
```

The following launcher is an operator-owned route for a separate Windows-native PowerShell context. A WSL agent never invokes it through interop:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\run-windows.cmd" --workspace "<path-to-workspace>"
```

`run-windows.cmd` opens the richer Zellij sample shell from Windows against the WSL checkout. It maps the WSL UNC path through `pushd`, uses Windows `dotnet build` with the sample build targets as the authoritative current-RID sidecar and managed WSL package staging route, verifies the built Zellij exe, and launches that exe directly. `debug-windows.cmd` opens the one-control DebugHost with the local diagnostics endpoint enabled and keeps its explicit repo-owned .NET sidecar ensure pre-run before building and launching the DebugHost exe. Both launchers route .NET artifacts under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\<route>\...`; canonical WSL UNC identity, mapped-drive rejection, and a fail-closed atomic identity stamp prevent protected-root and task-worktree builds from sharing compiled `obj`/AXAML or final `bin` output.

Manual provider setup is intentionally separate from the reusable control/sample UI. Operators can run `opencode-dev-windows.cmd` or `opencode-dev-wsl.cmd` after source-dev artifacts are staged, and portable packages include `opencode-package-windows.cmd` / `opencode-package-wsl.cmd` next to the package marker. These launch OpenCode's own TUI by default with isolated profile state and repo-selected custom artifacts only; agents should not run them as automated validation.

Agent note: native WSL build and test commands are side-effecting and are not allowed in read-only investigation mode. WSL-native app launches additionally require explicit authorization for that exact launch. A WSL agent never runs `run.bat`, `debug.bat`, `run-windows.cmd`, `debug-windows.cmd`, Windows `dotnet`, `opencode-dev-*.cmd`, package `opencode-package-*.cmd`, or any other Windows process through interop; those remain operator-owned in a separate Windows-native context. Debug sample-host run paths can initialize/verify the upstream submodule, build/cache the dev sidecar under ignored repo-local artifacts, and copy app-local runtime assets.

Public evaluation should start at [Alpha Status And Known Limitations](docs/reference/alpha-status-and-known-limitations.md). Contributor/agent docs start at `docs/README.md`; historical gap routing starts at `plans/README.md`.

## Alpha Status Summary

| Area | Functional status | Strongest current evidence | Important limitation |
| --- | --- | --- | --- |
| Basic single-session control/runtime path | `alpha-working-buggy` | `E3 exact-artifact` plus maintainer observation | Defects are expected; no production, security, or broad platform claim. |
| Windows built-in startup | `implemented-unvalidated` | `E1 deterministic` | Corrected normal operator-route startup remains unproved. |
| Managed Ubuntu WSL | `implemented-unvalidated` | `E1 deterministic` / `E2 headless/fake` | Live Windows+WSL package, lifecycle, networking, and cleanup proof is incomplete. |
| Zellij SampleHost | `implemented-unvalidated` | `E2 headless/fake` | Automated shell tests replace lifecycle delegates and do not launch the sidecar. |
| Repeated compaction/history | `tested-known-broken` | `E3 exact-artifact` / recorded Live Smoke | A persistent false-active trigger remains open. |
| Other maintainer-reported major and secondary paths | `tested-known-broken` or `unknown` | Maintainer observation; incomplete inventory | Do not rely on unlisted behavior; known failures and unavailable features have not all been individually catalogued. |
| macOS built-in sidecar launch | `unavailable` | `E0 source` | No supported immutable launch primitive is implemented. |
| Unlisted features | `unknown` | varies | Do not infer availability from source, plans, or test names. |

Every row is also **security-unaudited**. Full definitions, evidence references, and additional unavailable areas are in the [authoritative matrix](docs/reference/alpha-status-and-known-limitations.md).

## Why Not Build This From Scratch

Teams evaluating this category usually do not just need a chat box.

They need a reusable foundation for:

- embeddable AI transcript and operator UI
- streaming session state and cancellation
- human-in-the-loop approvals and questions
- stable runtime startup, transport, and resume behavior
- host-facing events and policy seams
- bounded long-session rendering and transcript performance

OpenCodeAvalonia is aimed at that reusable layer.

## Customization And Toolchain Strategy

For many teams, the question is not whether to use AI in development, but where that capability should live in the stack.

A host-owned framework layer gives teams control over workflow, policy, and surrounding tool integration while keeping future runtime and product choices open.

That matters because teams evaluating this space usually want more than a demo. They want embeddability, resumable sessions, human-in-the-loop control, stable contracts, and a path to bring AI into existing software on their own terms.

Illustrative downstream work can include:

- integrating company SSO and role-aware approvals
- routing file and URL opens into approved enterprise tools
- moving model selection and diagnostics into host-owned surfaces
- adding workspace policies, audit logging, and persistence rules
- adapting the host shell to your review, release, or incident workflow

Illustrative prompts a team could hand to an agent starting from the sample host:

```text
Starting from the sample host, add Entra or Okta sign-in, role-based approvals, and audit logging. Keep enterprise behavior in host code and preserve the product boundary.

Route external file opens into our editor integration and URLs into our approved browser policy without embedding those surfaces in the control.

Move model selection out of the control and into a host-owned policy panel while keeping OpenCodeControl as the active session surface.

Add workspace-scoped persistence settings, retention rules, and restore notices to the host app.
```

## Build And Test

Use a `.NET 10` SDK.

```bash
dotnet build OpenCodeAvalonia.sln
bash scripts/run-fast-tests.sh
bash scripts/run-slow-tests-with-sidecar.sh
```

The fast helper preserves the exact `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` selection while supervising the whole route and each xUnit test. Running both helpers is the canonical full local contributor-validation route; the slow helper first bounds RID/Bun discovery, then provisions and verifies the repo-selected current-RID sidecar without launching a GUI. These checks do not establish release readiness, UI usability, provider quality, or security. Arguments after `--` remain RunSettings/application arguments and cannot override helper-owned filters or no-dump policy.

## Run The Sample Host

Pass `--workspace` to choose the target workspace. A no-argument DebugHost launch opens idle with no workspace selected; choose an existing workspace in the UI or pass one on the command line to start the built-in path. A no-argument Zellij sample launch opens the host-owned shell and automatically starts its constructor-seeded panes against the selected/default workspace; panes added later with `+ Pane` auto-start after being added.

The DebugHost and Zellij SampleHost `dotnet run` paths ensure the repo-recorded fork sidecar before launch in Debug builds through `tools/OpenCodeAvalonia.SidecarEnsure`: they initialize/verify `upstream/opencode`, build the current-RID dev sidecar with Bun when the cache is missing or stale, write provenance under ignored `artifacts/opencode-sidecars/dev/`, and copy the executable into the app-local `runtimes/<rid>/native` layout. The selected source/pin is local upstream commit `66744099780f2a379219f23a4eb972e73a91a00f` with exact stamped development version `1.18.20-avalonia.dev`; it follows real Q15-first/official-v1.18.20-second merge `6578e4cfce5a68a34aea36973ecbba4b747e5373` and its additive QA test reconciliation. It adopts the target compaction prompt/tail/metadata, terminal Task errors, finite retry/WebSocket fallback, provider/workspace, and Core behavior while retaining one physical-order/provenance owner, one-message compaction serialization, the 2,000 UTF-16 tool-result boundary, atomic per-call Tool/Task admission, ACP drain/cache, proxy routing, compact provider-catalog parity, selected-event SDK alignment, callback AbortSignal ownership, one-winner Permission/Question settlement, and blocked-rejection terminalization. An executable becomes accepted only after current-RID name/hash/build-provenance proof agrees with detached authority. Official `anomalyco/opencode` binaries, release-version-only artifacts, old official caches, ambient `opencode` executables from `PATH`, and arbitrary custom suffixes are rejected instead of used as fallbacks. First-RC sidecar support is current-RID only; multi-RID sidecar publication is future release work. Current execution evidence is recorded in `plans/2026-08-21-opencode-1-18-20-update-plan.md`.

Agent note: these launch paths are implementation/write-mode smoke commands, not read-only checks. A WSL-native app launch requires explicit authorization for that exact launch and must run only from the assigned task worktree. Windows launchers are operator-owned and are never WSL-agent commands.

```powershell
.\debug-windows.cmd --workspace "<path-to-workspace>"
```

Early Zellij-style sample shell:

```powershell
.\run-windows.cmd --workspace "<path-to-workspace>"
```

Windows-native operators can use the `*-windows.cmd` launchers from Windows PowerShell when running this repo from the WSL UNC path. From the repo root, invoke them as `./run-windows.cmd` or `./debug-windows.cmd` in PowerShell form (`.\...`); from elsewhere, use the full UNC path with `& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\run-windows.cmd"`. `run-windows.cmd` builds Zellij with sidecar/package targets enabled before launching the built exe; `debug-windows.cmd` keeps the explicit sidecar ensure pre-run before its build. Both preserve app arguments and return the launched process exit code. The older `run.bat` and `debug.bat` remain simple local pass-through launchers for environments where direct `.bat` execution is already known to work. WSL agents do not execute, probe, or wrap any of these Windows routes.

The Zellij sample host auto-starts constructor-seeded panes on window open, auto-starts later `+ Pane` additions through the same sample pane startup path, disables re-rendered pane chrome while an operation is pending, and shuts down started or pending panes on window close, including panes not currently visible in the active shell view. Its automated tests replace pane lifecycle delegates when proving startup behavior, and the test project opts out of the Debug build sidecar ensure target, so parser/layout/shell/lifecycle tests do not launch the sidecar.

Optional autosave smoke path:

```bash
dotnet run --project samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -- --workspace "<path-to-workspace>" --storage-root "<debug-storage-path>" --autosave true
```

The debug host owns workspace and storage choices for this smoke loop. Explicit `--workspace` or positional workspace launches still auto-start the embedded control on window open; no-argument launches stay idle until `Start / Restart` resets and starts the control with the current settings. External opens delegate to the OS/default handler through `HostBridge`; approvals/questions stay composer-contained by default and use host dialogs only when the debug-host opt-in is enabled. v1 still has no host tool override/control seam.

## Documentation

- `docs/reference/alpha-status-and-known-limitations.md`
- `SECURITY.md`
- `SUPPORT.md`
- `docs/README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/repo-map.md`
- `docs/playbooks/test-selection.md`
- `docs/playbooks/code-style.md`
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- `docs/reference/accessibility-acceptance.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/README.md`

## License

MIT

This repository includes work derived from OpenCode. See `NOTICE` for upstream attribution.
