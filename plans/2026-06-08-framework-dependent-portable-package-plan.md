# Framework-Dependent Portable Package Plan

## Status

- Phase: implementation patched in assigned task worktree; launcher-specific restore/clean fix added after Windows PowerShell launcher publish failure; WSL/bash route artifact validation, stale-output fail-closed review fixes, and targeted script-source test passed; PowerShell/CMD and GUI/package smoke remain manual-gated
- Last updated: 2026-06-08
- Current confidence: high that both package routes now request framework-dependent `win-x64` publish, explicitly restore/clean the launcher helper before launcher publish, and that the WSL/bash route produced an artifact without .NET runtimepack/sentinel evidence; medium on Windows PowerShell/CMD route until operator-authorized Windows execution proves the same route live with sidecar staging
- Next action: coordinator/review lane should inspect the launcher restore/clean diff and decide whether to run broader validation or operator-authorized Windows packaging smoke before handoff commit

## Goal

Reduce the local/manual alpha Zellij SampleHost package by using the installed .NET runtime instead of bundling the .NET runtime with the app, while preserving the current extracted-folder ZIP route, direct `.exe` launch, package marker/profile behavior, and sidecar asset layout.

## Scope

- Convert the portable Zellij SampleHost packaging route from self-contained to framework-dependent for both:
  - `samples/OpenCodeAvalonia.ZellijSampleHost`
  - `tools/OpenCodeAvalonia.OpenCodeLauncher`
- Keep `win-x64` as the only supported RID in this alpha slice.
- Keep an apphost `.exe`, `.dll`, `.deps.json`, and `.runtimeconfig.json` for both executables.
- Keep current Windows current-RID sidecar staging and managed Ubuntu WSL package asset layout unchanged.
- Add packaging guards that prove the generated artifact is not accidentally self-contained.
- Update package-facing docs and generated README text to state the installed .NET prerequisite honestly.

## Out Of Scope

- Splitting, removing, downloading, or redesigning OpenCode sidecar assets.
- Installer/MSIX/MSI/updater/signing/attestation/SBOM/public release infrastructure.
- Product NuGet packaging changes under `src/`.
- Multi-RID support expansion.
- GUI launch, provider setup, Windows PowerShell/CMD live smoke, or Windows+Ubuntu WSL unpacked package smoke unless separately authorized.
- Implementing this plan in the max-confidence planning turn.

## Authority Inputs

- `AGENTS.md`: protected root/task-worktree workflow, dated plan plus manual blocker ledger requirements, validation wording rules, no default GUI launches.
- `worktree-flow` skill: task-branch/worktree and durable handoff rules.
- `max-confidence` skill: read-only investigate lanes, parent-only plan artifact maintenance, stop before implementation.
- `docs/reference/release-readiness.md`: pre-change release-readiness authority documenting the sample host artifact as local/manual alpha, separate from product NuGets, and historically self-contained before this framework-dependent update.
- `plans/2026-06-07-portable-versioned-packaging-plan.md`: historical/current packaging context; it explicitly called a smaller framework-dependent ZIP a future user decision, which the user has now made.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`: operator-facing package wrapper guidance.

## Pre-Change Evidence And Current State

- Pre-change package-script evidence gathered before this implementation showed both routes explicitly published self-contained:
  - `scripts/package-zellij-samplehost-portable.sh` published the SampleHost and launcher helper with `--self-contained true`.
  - `scripts/package-zellij-samplehost-portable.ps1` published the SampleHost and launcher helper with `--self-contained true`.
- Current implemented state in this task worktree: both package routes now publish both executables with `--self-contained false`, retain `-r win-x64`, and run required-file plus framework-dependent guards before writing success marker/README/checksum/ZIP outputs.
- Both relevant executable projects target `net10.0` and have no project-level requirement to be self-contained:
  - `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`
  - `tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj`
- Existing read-only artifact inspection from the parent lane found the published `.deps.json` referencing `runtimepack.Microsoft.NETCore.App.Runtime.win-x64`, and found about `76 MiB` of bundled .NET runtimepack files in the publish folder.
- Other large package drivers are separate from the .NET cleanup: the Windows OpenCode sidecar and managed WSL sidecar package assets remain intentional package assets under the current local/manual alpha scope.

## Max-Confidence Review Lanes

Four read-only investigate/xhigh review lanes completed on 2026-06-08. No subagent was authorized to write, build, test, restore, branch, stage, commit, or update docs/plans.

| Lane | Session | Lens | Material finding |
| --- | --- | --- | --- |
| 1 | `session-id-0435` | .NET deployment semantics | Use explicit framework-dependent publish for both apps, keep `-r win-x64`, add `.deps.json` and runtime-file guards including `hostfxr.dll`/`hostpolicy.dll`. |
| 2 | `session-id-0434` | Sidecar and product-boundary scope | Keep sidecar staging unchanged; do not turn sidecar splitting into current scope; runtime prerequisite can safely be `.NET 10 x64 Runtime or SDK`. |
| 3 | `session-id-0433` | Script/docs/test sequencing | Preserve apphost direct `.exe`; run new guards for fresh publish and skip-publish; update generated README/docs; keep PowerShell 5.1 compatibility. |
| 4 | `session-id-0432` | Validation and release-claim honesty | Avoid ambiguous runtime-free “portable” wording; inspect final ZIP as well as publish folder; manual Windows/GUI/WSL proof remains gated. |

## Defaults And Decisions Made

- The implementation should use framework-dependent `win-x64` publish with explicit intent, preferably replacing `--self-contained true` with `--self-contained false` in both package routes.
- Do not remove `-r win-x64`; keeping the RID preserves apphost/native asset behavior while avoiding the .NET runtime bundle.
- Do not set `UseAppHost=false`; direct `.exe` launch remains a package requirement.
- The package prerequisite should be documented as installed `.NET 10 x64 Runtime or SDK`. Source evidence indicates `Microsoft.NETCore.App` is the shared framework; if later artifact inspection proves a different framework requirement, update the wording before handoff.
- Package guards should run before marker/README/checksum/ZIP success metadata and should also run for `--skip-publish` / `-SkipPublish` to catch stale self-contained publish folders.
- Guards should not ban all `runtimes/` content because `runtimes/win-x64/native/opencode.exe` is an intentional sidecar path.
- Sidecar asset splitting is an optional later size project, not part of this installed-.NET cleanup.

## Human Decisions

None. The user has selected the installed-.NET tradeoff, and reviewers found no remaining non-obvious decision needed for the narrow framework-dependent cleanup.

## Gaps, Concerns, And Blockers

- WSL/bash route framework-dependent artifact size is now measured at `12,065,101` bytes for the ZIP and `31,235,485` bytes across `54` publish-folder files at commit `ea493d44e643` with dirty implementation changes; Windows PowerShell/CMD route size with staged sidecars remains unproven until that route is run under authorization.
- Windows PowerShell route failed after the framework-dependent package change while publishing `OpenCodeAvalonia.OpenCodeLauncher`, reporting missing launcher `.dll`, `.runtimeconfig.json`, and `.deps.json` during MSBuild copy. Investigation found the scripts restored/cleaned only the SampleHost before publishing both executables, allowing stale/mixed launcher `bin`/`obj` state; the current patch restores and cleans the launcher helper for the same RID/configuration immediately before launcher publish in both script routes and adds concise launcher publish failure diagnostics.
- Current docs and generated package wording have been reconciled for installed-.NET/framework-dependent packaging in this implementation lane; review should verify no stale current-authority wording remains outside historical evidence.
- “Portable” should be described as installer-free/extracted-folder, not runtime-free.
- Windows PowerShell/CMD route execution is environment/manual-gated from this WSL lane unless explicitly authorized.
- GUI/direct EXE launch smoke and Windows+Ubuntu WSL unpacked package proof remain manual/operator-gated unless explicitly authorized.

## Acceptance Criteria

- The portable package scripts publish both the Zellij SampleHost and OpenCode launcher helper as framework-dependent `win-x64` apps while preserving required app files.
- The package scripts fail before success marker/README/checksum/ZIP creation if bundled .NET runtimepack evidence is present.
- `--skip-publish` / `-SkipPublish` fails closed on stale self-contained output.
- Generated package README and durable docs clearly state the installed `.NET 10 x64 Runtime or SDK` prerequisite and no longer claim bundled/.NET-runtime-free portability.
- Sidecar staging, sidecar assertions, package marker/profile behavior, package launchers, and local/manual alpha caveats remain unchanged except for installed-.NET wording.
- Validation records distinguish automated publish/artifact proof from manual Windows/GUI/WSL proof.

## Validation Strategy

Planning validation for this max-confidence task:

- `git diff --check`.
- Changed-file conflict-marker scan.
- Product build/tests: not applicable for the planning-only artifact and plans index update.

Implementation validation for this task:

- Static script checks:
  - bash syntax check for `scripts/package-zellij-samplehost-portable.sh`.
  - PowerShell 5.1 compatibility/source scan for the `.ps1` route if `pwsh`/Windows PowerShell execution is unavailable.
- Fresh package creation through the WSL/bash route when safe, with `OpenCodeAvaloniaEnsureDevSidecar=false` and current package caveats honored.
- Publish-folder and ZIP inspection proving:
  - both apps have `.exe`, `.dll`, `.deps.json`, and `.runtimeconfig.json`;
  - both apps are framework-dependent;
  - no `.deps.json` references `runtimepack.Microsoft.NETCore.App.Runtime.*` or WindowsDesktop runtime packs;
  - no packaged .NET runtime sentinel files such as `coreclr.dll`, `clrjit.dll`, `hostfxr.dll`, `hostpolicy.dll`, `System.Private.CoreLib.dll`, or `createdump.exe` are present;
  - expected sidecar assets remain present or the artifact is honestly labeled local/dev-sidecar-dependent when sidecar staging is skipped.
- Existing leak/PDB/source-path scans still run before ZIP success.
- Docs/hygiene: `git diff --check`, conflict-marker scan, and targeted stale-wording scan for `self-contained`, `installed .NET`, `framework-dependent`, and `portable` wording.
- Product tests are not required if only package scripts/docs/tests are touched and no product/runtime/control behavior changes; if implementation changes build targets or runtime behavior, run the repo-required targeted build/tests.
- Windows `.cmd`/PowerShell live packaging, direct extracted EXE launch, provider setup, and Windows+Ubuntu WSL package smoke remain `not run` or `blocked` unless explicitly authorized and recorded.

## Implementation Validation Results

- Passed: `bash -n scripts/package-zellij-samplehost-portable.sh`.
- Failed then passed after assertion fix: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~PortablePackageScriptsIncludeOpenCodeLaunchersAndLeakExclusions" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false /m:1` initially failed because the new test looked for an unescaped `runtimepack.Microsoft` literal in the PowerShell regex source; the assertion was narrowed to `runtimepack`, and rerun passed (`1/1`).
- Passed: `bash scripts/package-zellij-samplehost-portable.sh fdtest` produced `artifacts/portable-zellij/OpenCodeAvalonia.ZellijSampleHost-0.1.0-preview.1-win-x64-dev-snapshot-ea493d44e643.zip` and `artifacts/portable-zellij/publish/win-x64`.
- Passed: `bash scripts/package-zellij-samplehost-portable.sh fdtest --skip-publish` succeeded against the fresh framework-dependent publish folder, proving the normal skip-publish path still runs through package creation.
- Passed: targeted publish/ZIP inspection confirmed both app executables have `.exe`, `.dll`, `.deps.json`, and `.runtimeconfig.json`; both `.deps.json` files lack `runtimepack.Microsoft.NETCore.App.Runtime.*` and `runtimepack.Microsoft.WindowsDesktop.App.Runtime.*`; both runtimeconfig files declare `runtimeOptions.framework` or `runtimeOptions.frameworks` and lack `includedFrameworks`; no package files named `coreclr.dll`, `clrjit.dll`, `hostfxr.dll`, `hostpolicy.dll`, `System.Private.CoreLib.dll`, or `createdump.exe` were present; expected marker/README/checksum/license/notice/package-launcher files were present in the ZIP.
- Passed: `--skip-publish` fail-closed sentinel check created a temporary `artifacts/portable-zellij/publish/win-x64/coreclr.dll`; `bash scripts/package-zellij-samplehost-portable.sh fdtest --skip-publish` failed with `Framework-dependent package validation failed`, then the temporary sentinel was removed and cleanup inspection passed.
- Passed after review fix: stale bash success-output cleanup check seeded `artifacts/portable-zellij/publish/win-x64/coreclr.dll`, stale `opencodeavalonia-package.json`, stale `README-PORTABLE.md`, stale publish `SHA256SUMS.txt`, the matching package ZIP, and `artifacts/portable-zellij/SHA256SUMS-win-x64.txt`; `bash scripts/package-zellij-samplehost-portable.sh fdtest --skip-publish` failed nonzero before success metadata, inspection confirmed the stale marker/README/checksum/ZIP outputs were absent, the temporary sentinel was removed, and a rerun of `bash scripts/package-zellij-samplehost-portable.sh fdtest --skip-publish` regenerated the normal outputs.
- Passed after second re-review fix: `bash -n scripts/package-zellij-samplehost-portable.sh && python3 <stale-wording-and-cleanup-order-check> && git diff --check && python3 <conflict-marker-scan>` confirmed bash syntax, absence of the reported stale future/current plan phrases, cleanup ordering before required-file/framework-dependent guards in both bash and PowerShell source, whitespace hygiene, and no conflict markers in changed files.
- Blocked: PowerShell parser validation was attempted with `pwsh`, but this WSL environment reported `pwsh not found`; live PowerShell execution remains manual/environment-gated.
- Passed: precise PowerShell 5.1 compatibility/source scan found no `GetRelativePath`, null-coalescing `??`, `ForEach-Object -Parallel`, `Join-Path -AdditionalChildPath`, or `.Contains(..., StringComparison)` calls in `scripts/package-zellij-samplehost-portable.ps1`. An earlier over-broad scan falsely matched a line containing `HashSet.Contains(...)` plus a separate `EndsWith(..., StringComparison)` call; the precise rerun passed.
- Passed: generated WSL/bash artifact measurement recorded the ZIP at `12,065,101` bytes and the publish folder at `31,235,485` bytes across `54` files.
- Passed after Windows launcher-publish failure fix: `bash -n scripts/package-zellij-samplehost-portable.sh`.
- Passed after Windows launcher-publish failure fix: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~PortablePackageScriptsIncludeOpenCodeLaunchersAndLeakExclusions" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false /m:1` (`1/1`).
- Passed: `git diff --check`.
- Passed: changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<<|=======$|>>>>>>>)"` returned no matches.
- Product/source behavior tests: not applicable for this implementation because no `src/` product code, runtime behavior, control behavior, project files, or app runtime code changed; touched executable behavior is packaging-script/docs/test-source only.
- Not run/blocked: live Windows PowerShell `.ps1` and `.cmd` packaging execution, direct extracted `.exe` launch, provider setup, GUI smoke, and Windows+Ubuntu WSL unpacked package smoke were not authorized for this WSL lane.

## Implementation Handoff

Implementation state for coordinator handoff:

1. `scripts/package-zellij-samplehost-portable.sh` and `scripts/package-zellij-samplehost-portable.ps1` now publish both executable projects as explicitly framework-dependent while retaining `-r win-x64`.
2. The same scripts now run launcher-specific `dotnet restore` and `dotnet clean` for the target RID/configuration before launcher publish, designed to prevent stale/mixed launcher `bin`/`obj` state from driving MSB3030 missing launcher output failures; launcher publish failures also print the launcher project, expected launcher bin/obj RID folders, and package publish root before rethrowing/exiting.
3. Each script now has a narrow framework-dependent validation concept covering required app files, `.deps.json` runtime-pack references, known .NET runtime sentinel files, and `.runtimeconfig.json` framework metadata.
4. Normal publish and skip-publish paths run the required-file and framework-dependent guards before generated marker/README/checksum/ZIP success output is written; the latest review fix also removes stale generated publish-local success metadata before required-file validation.
5. Generated `README-PORTABLE.md` text and operator docs in `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` and `docs/reference/release-readiness.md` have installed-.NET/framework-dependent wording in this task worktree.
6. `plans/2026-06-07-portable-versioned-packaging-plan.md` is updated only as an implementation ledger/historical-context reconciliation, not as current authority.
7. Coordinator should inspect diffs, decide whether additional Windows/manual smoke is needed, and commit the completed task branch if safe.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows PowerShell/CMD packaging proof | Confidence that `.cmd` and `.ps1` work in Windows PowerShell 5.1 after framework-dependent changes and no longer hit the launcher MSB3030 copy failure | Operator-authorized Windows shell/package run | WSL lane lacks native Windows shell proof and repo rules do not authorize Windows interop package execution by default | Add launcher-specific restore/clean and source assertions; use static PS 5.1 compatibility scans and bash route artifact proof; mark Windows route not run until authorized | Not authorized in this planning turn | Pending/manual-gated | Ask only if live Windows package proof is needed. |
| Direct extracted EXE launch proof | Confidence that a machine with installed .NET 10 x64 can launch the packaged app outside the repo | Operator-authorized GUI/direct app smoke | Agents must not launch GUI/sample apps by default | Artifact inspection plus manual proof ledger | Not authorized in this planning turn | Pending/manual-gated | Record as not run unless explicitly delegated. |
| Windows+Ubuntu WSL unpacked package proof | Confidence that managed WSL sidecar package assets still work from a framework-dependent ZIP | Operator-authorized Windows+Ubuntu WSL smoke | Depends on local distro/operator state and GUI/app package execution authorization | Preserve existing sidecar layout and assertions; report live proof not run | Not authorized in this planning turn | Pending/manual-gated | Run only under explicit later authorization. |
| Final package size | Quantified size improvement | Fresh framework-dependent package artifact, plus optional Windows/sidecar-staged route measurement | WSL implementation lane can measure only the WSL/bash dev-snapshot route; Windows PowerShell/CMD sidecar-staged packaging is not authorized here | Measured WSL/bash ZIP and publish folder; leave Windows route measurement manual-gated | Implementation authorized; Windows route not authorized | Partially addressed; Windows route pending/manual-gated | Use recorded WSL/bash size for review, and run Windows route only under explicit operator authorization if sidecar-staged package size is needed. |

## Lifecycle Ledger

- 2026-06-08: User requested investigation into portable package size and concern that .NET is bundled; parent read-only investigation confirmed self-contained publish commands and runtimepack evidence.
- 2026-06-08: User requested max confidence; loaded `max-confidence`, created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-framework-dependent-package-plan` on branch `ai/framework-dependent-package-plan` from fetched `origin/dev` because repo policy requires a task worktree for plan artifact writes.
- 2026-06-08: Ran four read-only investigate/xhigh review lanes listed above; no subagent mutated repo state.
- 2026-06-08: Synthesized review findings into this plan and updated `plans/README.md` current routing for the framework-dependent portable package cleanup.
- 2026-06-08: Implemented framework-dependent `win-x64` publish in both bash and PowerShell package routes for the Zellij SampleHost and OpenCode launcher helper, added `.deps.json`/`.runtimeconfig.json`/runtime-sentinel package guards, updated generated README wording and durable docs, added focused script-source assertions, and preserved the package marker/profile and sidecar staging/layout routes except for installed-.NET wording.
- 2026-06-08: Ran WSL/bash route validation listed above. Automated artifact inspection passed for framework-dependent output and skip-publish fail-closed behavior; Windows PowerShell/CMD package execution, direct EXE GUI launch, provider setup, and Windows+Ubuntu WSL smoke remain manual-gated/not run.
- 2026-06-08: Patched the bash package route review finding by removing matching stale ZIP/checksum outputs before publish/skip-publish validation and deleting generated marker/README/publish-checksum outputs before the framework-dependent guard; targeted stale-output validation proved the guard failure leaves no stale success outputs and that the skip-publish success path regenerates them.
- 2026-06-08: Patched the second re-review findings by changing stale plan wording to distinguish pre-change evidence from current implemented state, replacing future-implementation handoff wording with current implementation handoff wording, and moving stale generated marker/README/publish-checksum cleanup before required-file validation in both bash and PowerShell routes.
- 2026-06-08: Patched the Windows PowerShell launcher publish failure by adding launcher-specific restore/clean before launcher publish in both package scripts, adding concise launcher publish path diagnostics, and extending the script-source test to assert launcher restore/clean order and framework-dependent launcher publish. Targeted WSL validation passed; live Windows PowerShell rerun remains manual-gated/not run.
