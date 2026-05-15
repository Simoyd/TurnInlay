# 2026-05-15 .NET 10 Retarget Research And Implementation Plan

## Purpose

Capture read-only research on whether OpenCodeAvalonia should move from `net8.0` to `net10.0`, and provide a complete handoff for a follow-up workflow/implementation agent.

The immediate user context was a Windows manual smoke failure: `run-windows.cmd` successfully built the custom Windows sidecar, but the launched SampleHost displayed a framework prompt because the app currently targets `net8.0` and the Windows machine did not have the .NET 8 runtime installed. The user stated that a prior agent was expected to use the newest LTS supported by Avalonia and asked for xhigh-agent research before changing the target framework.

## Current Repo State Relevant To This Plan

- Product projects currently single-target `net8.0`.
- Samples currently single-target `net8.0`.
- Tests currently single-target `net8.0`.
- CI currently installs .NET `8.0.x`.
- No `global.json` was reported by the research lanes, so SDK selection is currently operator-machine dependent.
- Sidecar/RID source paths appear mostly TFM-neutral, but docs include `net8.0` output paths.
- Product assemblies are packable, so changing product TFMs changes downstream host compatibility.
- Windows launchers are intended to run from the WSL checkout through `\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia`.

## Read-Only Research Lanes

All lanes were read-only. No lane mutated files, fetched, restored, built, tested, initialized submodules, staged, committed, pushed, or cleaned state.

| Lane | Task/session | Scope | Synthesis |
| --- | --- | --- | --- |
| Avalonia/package/UI/runtime compatibility | `session-id-1091` | Avalonia/.NET framework support, package compatibility, UI/runtime compatibility | No material Avalonia or sidecar source blocker found. CI is pinned to .NET 8. Product package compatibility and old test SDKs are the main risks. NuGet metadata for pinned Avalonia packages was reported as having `net10.0` groups. |
| Repo/test/CI/build impact | `session-id-1090` | Project files, test infra, CI, build validation | CI `.github/workflows/ci.yml` installs only `8.0.x`. All projects hard-code `net8.0`; there is no central TFM. Test SDK/xUnit package versions are old relative to .NET 10. Docs hardcode sidecar output under `net8.0`. |
| Consumer/package/runtime/deployment impact | `session-id-1089` | Reusable library compatibility, host requirements, Windows Desktop runtime requirements, sidecar launcher behavior | No Windows Desktop SDK blocker found because samples are Avalonia `Microsoft.NET.Sdk` `WinExe`, not WPF/WinForms WindowsDesktop SDK projects. Single-retargeting packable libraries to `net10.0` would force host consumers to .NET 10+. Sidecar launchers appear TFM-neutral. |
| Multi-platform risk | `session-id-1088` | Linux/WSL, Windows, macOS, headless tests, RID artifacts, docs/operator commands | No material RID/sidecar source blocker found. Main risks remain product consumer compatibility, CI SDK pinning, old test infra, and docs paths. Retargeting does not change the repo's current-RID-only sidecar support stance. |

## Consolidated Recommendation

There is no known Avalonia or sidecar source-code reason that forbids `net10.0`.

The material decision is package compatibility:

1. **Single-retarget product packages to `net10.0`** only if the project intentionally drops `net8.0`/`net9.0` host compatibility and makes .NET 10 the minimum supported consumer runtime.
2. **Prefer product multi-targeting (`net8.0;net10.0`)** if the reusable control/runtime/contracts foundation should remain usable from existing `net8.0` host apps while adding explicit .NET 10 support.
3. **Samples/tests can be moved to `net10.0`** if the repo's active development/smoke environment should use newest LTS while preserving product packages on `net8.0` through multi-targeting.

The follow-up implementation agent should confirm the intended compatibility policy before changing product project TFMs. If the user says “newest LTS only,” implement a deliberate `net10.0` minimum baseline and update docs accordingly. If compatibility matters, multi-target the product projects and retarget samples/tests/tooling in a controlled way.

## Affected Files And Required Investigation

### Project Target Frameworks

Research lanes reported all projects hard-code `net8.0`; verify before editing.

Likely product projects:

- `src/OpenCodeAvalonia.Core/OpenCodeAvalonia.Core.csproj`
- `src/OpenCodeAvalonia.Runtime/OpenCodeAvalonia.Runtime.csproj`
- `src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj`

Likely sample projects:

- `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj`
- `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`

Likely test projects:

- `tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj`
- `tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj`
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj`

Consider whether to centralize the target framework in `Directory.Build.props` or another props file instead of continuing hard-coded TFMs in every project. Keep the change boring and project-conventional; do not add broad infrastructure unless it reduces ongoing mismatch risk.

### CI / Workflow Tooling

Update CI if the repo should build `net10.0`:

- `.github/workflows/ci.yml`
  - Research reported `dotnet-version: 8.0.x`.
  - Change to a .NET 10 SDK, or install both 8 and 10 if product multi-targeting requires both.
  - Confirm restore/build/test/pack commands remain correct.

Consider adding `global.json` only if the repo wants deterministic local SDK selection. This is a policy/tooling decision; do not add it casually if the repo intentionally avoids SDK pinning.

### Test Infrastructure Packages

Research lanes flagged old test infrastructure as a risk, not a proven blocker:

- `Microsoft.NET.Test.Sdk` reported as `17.6.0`
- `xunit` / `xunit.runner.visualstudio` reported as `2.4.x`
- `coverlet.collector` reported as `6.0.0`

Follow-up agent should inspect current package versions and decide whether .NET 10 requires updating test SDK/runner packages. If package updates are needed, keep them scoped to test infrastructure and validate.

### Avalonia Packages

Current pinned Avalonia packages were reported as:

- `Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent` / `Avalonia.Headless` around `12.0.1`
- `Avalonia.Controls.ItemsRepeater` around `12.0.0`

Research reported NuGet metadata for these pinned Avalonia packages declares `net10.0` groups. Follow-up agent should verify via restore/build rather than relying only on metadata.

### Docs With Hard-Coded `net8.0` Paths

At minimum update:

- `docs/playbooks/test-selection.md`
  - Research reported line 62 hardcodes `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/<rid>/native`.
  - Make this TFM-neutral where possible, or document both `net8.0` and `net10.0` depending on the chosen target policy.

Search all docs for stale `net8.0`, `.NET 8`, `8.0.x`, and runtime install instructions. Likely docs to inspect:

- `README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/repo-map.md`
- `docs/playbooks/test-selection.md`
- `docs/playbooks/debughost-diagnostics.md`
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- sample READMEs under `samples/`
- active plans if they present current validation paths rather than historical evidence

Do not rewrite dated historical plans unless they are incorrectly presented as current authority.

### Windows Launchers And Sidecar Bootstrap

Research found no TFM hard-code in:

- `run-windows.cmd`
- `debug-windows.cmd`
- `scripts/ensure-opencode-dev-sidecar.ps1`

The launchers use `dotnet run` and the sidecar script receives paths from launcher/MSBuild state, so they should be TFM-neutral. Still validate after retarget:

- `run-windows.cmd` from Windows PowerShell through the WSL UNC path
- `debug-windows.cmd` from Windows PowerShell through the WSL UNC path

Known current Windows launcher/sidecar context from the ongoing WSL migration:

- Windows Git may need `safe.directory` trust for the WSL repo path.
- Windows Bun crashed on direct WSL UNC install; sidecar bootstrap now uses a Windows-local temp source copy.
- Windows long-path settings may still matter for Bun dependency trees; the temp build path was shortened to `%TEMP%\oca-b\<shortHash>\s`.
- The current Windows manual smoke had built the custom sidecar successfully before hitting the .NET runtime prompt.

### Runtime / Sidecar Source

Research reported runtime/sidecar source is mostly TFM-neutral:

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
  - Supports `win`, `linux`, `osx` and `x64`/`arm64` current-RID metadata.
  - Computes current RID manually.
  - Probes `runtimes/<rid>/native` under app base paths.
- `scripts/ensure-opencode-dev-sidecar.ps1`
  - Mirrors current RID sidecar layout.
  - Builds and copies current-RID custom sidecar.

Retargeting does **not** change the repo's sidecar policy: first-RC support remains custom-sidecar-only and current-RID-focused unless a separate product decision changes that.

## Implementation Options

### Option A: .NET 10 Minimum Baseline

Use this only if the intended product decision is to drop `net8.0` host compatibility.

Expected work:

- Change all product, sample, and test project TFMs from `net8.0` to `net10.0`.
- Update CI to install/use .NET 10 SDK.
- Update docs from .NET 8 / `net8.0` to .NET 10 / `net10.0`.
- Update Windows runtime install guidance to .NET 10 runtime/SDK as appropriate.
- Update sidecar proof paths from `net8.0` to `net10.0` or make TFM-neutral.
- Validate restore/build/test/pack and Windows launcher smoke.

Risks:

- Product packages no longer support `net8.0` hosts.
- Consumers must install/use .NET 10.
- CI and operator machines must have .NET 10 SDK.

### Option B: Product Multi-Targeting, .NET 10 Samples/Tests

Use this if product package compatibility matters.

Expected work:

- Product projects under `src/` use `TargetFrameworks` such as `net8.0;net10.0`.
- Samples and tests can target `net10.0` if the active smoke/dev environment should be newest LTS.
- CI installs SDK(s) sufficient for all TFMs.
- Pack validation confirms both product assets exist.
- Docs clearly state product support matrix and sample/runtime requirements.

Risks:

- More validation surface.
- Conditional package references may be needed if any package behaves differently by TFM.
- More docs complexity.

### Option C: Stay On `net8.0` For Now

Use this if fastest Windows smoke is the only goal.

Expected work:

- Install .NET 8 runtime/SDK on Windows.
- Keep repo TFMs unchanged.
- Continue WSL-first migration validation.

Risks:

- Does not satisfy the user's “newest LTS supported by Avalonia” expectation.
- Leaves future retarget work open.

## Required Validation For Follow-Up Implementation

Use the repo's normal write workflow for the follow-up implementation unless the user explicitly extends the current root-workspace bootstrap exception.

Minimum validation after TFM/tooling changes:

1. `dotnet --info` or equivalent environment capture for SDK version.
2. `dotnet restore OpenCodeAvalonia.sln` if restore is not implicit in build.
3. `dotnet build OpenCodeAvalonia.sln`.
4. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
5. `dotnet pack` or the repo's CI-equivalent pack command if product packages are affected.
6. Avalonia headless/control tests on WSL/Linux; Windows if claiming Windows support for the new TFM.
7. `Risk=RuntimeSidecar` tests with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the correct current-RID sidecar artifact root.
8. Windows manual smoke:
   - `run-windows.cmd`
   - `debug-windows.cmd`
9. `git diff --check` and conflict-marker scan.

Validation notes:

- Normal `Speed!=Slow` tests should not require a live sidecar.
- `Risk=RuntimeSidecar` tests do require a live current-RID custom sidecar artifact.
- WSL/Linux tests need a Linux sidecar artifact.
- Windows launcher smoke needs a Windows sidecar artifact.
- Retargeting to `net10.0` means Windows must have the .NET 10 SDK/runtime required by `dotnet run` and the launched framework-dependent app.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Product compatibility policy | Whether product packages may drop `net8.0` consumers | User/product owner decision: `net10.0` only vs `net8.0;net10.0` multi-target | This is a support policy decision, not just a code fact | Present options A/B/C from this plan | User has not yet chosen final compatibility policy | Open | Ask/confirm before changing product project TFMs |
| Windows .NET runtime/SDK | Windows launcher smoke after retarget | Install .NET 10 SDK/runtime, or .NET 8 if staying on `net8.0` | Agent cannot install Windows machine-wide runtime from WSL without operator approval | User can install with `winget` or official installer | User indicated .NET 10 may already be installed | Open | Verify `dotnet --list-runtimes` / `dotnet --list-sdks` on Windows |
| Windows sidecar build environment | Windows launcher smoke and RuntimeSidecar proof | Windows Git safe.directory, Bun, long-path support if needed | Some settings are user-global or machine-global | Current launcher scripts expose failures; sidecar temp path shortened | User iterated through failures manually | Open until smoke completes | Rerun Windows launchers after retarget/sidecar changes |
| CI SDK update | CI restore/build/test/pack for `net10.0` | Update GitHub Actions SDK version(s) | Requires repo workflow edit and validation | Install .NET 10 SDK in CI; install both 8 and 10 if multi-targeting | Not decided | Open | Include in implementation scope |
| Sidecar live proof | Runtime sidecar tests after retarget | Current-RID custom sidecar artifact and env var | Fake servers/source proof do not replace artifact proof | Use DebugHost/app-local sidecar output and set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` | Required by repo policy when touching runtime/sidecar seams or validation docs | Open | Run exact `Risk=RuntimeSidecar` route or record blocker |

## Suggested Follow-Up Agent Prompt

Use this or adapt it for the workflow agent:

```text
Read AGENTS.md and load worktree-flow. Use a normal task worktree unless the user explicitly extends the root-workspace migration exception. Implement the .NET 10 retarget decision using plans/2026-05-15-dotnet-10-retarget-research-plan.md as the handoff source. Before editing, confirm whether product packages should be net10-only or multi-target net8.0;net10.0. Update project TFMs, CI SDK setup, test package infrastructure if needed, docs with net8.0 paths, Windows runtime guidance, and validation notes. Preserve current sidecar policy. Validate with restore/build/fast tests/pack and sidecar/manual smoke as available. Record blockers in the plan and commit only scoped changes.
```

## Current Status

- Four read-only xhigh/investigate lanes completed and summarized above.
- No .NET retarget implementation has been performed by this plan.
- This plan is a handoff artifact for a follow-up workflow/implementation agent.
