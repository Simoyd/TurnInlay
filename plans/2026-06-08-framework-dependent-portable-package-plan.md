# Framework-Dependent Portable Package Plan

## Status

- Phase: max-confidence planning complete; ready for a separate implementation prompt
- Last updated: 2026-06-08
- Current confidence: high that the current portable SampleHost package bundles .NET because both package routes publish self-contained; high that a framework-dependent `win-x64` package is the narrow cleanup; medium on final size until a fresh publish/ZIP is produced and inspected
- Next action: implement the script/docs/test cleanup in this task worktree only after an explicit implementation request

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
- `docs/reference/release-readiness.md`: sample host artifact is local/manual alpha, separate from product NuGets, and currently documented as self-contained.
- `plans/2026-06-07-portable-versioned-packaging-plan.md`: historical/current packaging context; it explicitly called a smaller framework-dependent ZIP a future user decision, which the user has now made.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`: operator-facing package wrapper guidance.

## Current Evidence

- Current package scripts explicitly publish self-contained:
  - `scripts/package-zellij-samplehost-portable.sh` publishes the SampleHost and launcher helper with `--self-contained true`.
  - `scripts/package-zellij-samplehost-portable.ps1` publishes the SampleHost and launcher helper with `--self-contained true`.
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

- Actual final size reduction remains unproven until a fresh framework-dependent publish/ZIP is produced and inspected.
- Current docs and generated package wording still say self-contained and must be reconciled during implementation.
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

Implementation validation for a later task:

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

## Implementation Handoff

Recommended implementation sequence for a later explicit implementation prompt:

1. Update `scripts/package-zellij-samplehost-portable.sh` and `scripts/package-zellij-samplehost-portable.ps1` to publish both executable projects as explicitly framework-dependent while retaining `-r win-x64`.
2. Add a narrow shared validation concept in each script for framework-dependent output:
   - required app files still present;
   - `.deps.json` does not reference .NET runtime packs;
   - known .NET runtime sentinel files are absent;
   - `.runtimeconfig.json` shape is consistent with framework-dependent execution.
3. Ensure the new guard runs for normal publish and skip-publish paths before generated marker/README/checksum/ZIP success output.
4. Update generated `README-PORTABLE.md` text in both scripts and operator docs in `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` and `docs/reference/release-readiness.md`.
5. Update or supersede the relevant parts of `plans/2026-06-07-portable-versioned-packaging-plan.md` only as an implementation ledger if needed; avoid rewriting historical evidence as current authority.
6. Run the validation strategy above, record exact results, inspect diffs, and commit the completed task branch if safe.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows PowerShell/CMD packaging proof | Confidence that `.cmd` and `.ps1` work in Windows PowerShell 5.1 after framework-dependent changes | Operator-authorized Windows shell/package run | WSL lane lacks native Windows shell proof and repo rules do not authorize Windows interop package execution by default | Use static PS 5.1 compatibility scans and bash route artifact proof; mark Windows route not run until authorized | Not authorized in this planning turn | Pending/manual-gated | Ask only if live Windows package proof is needed. |
| Direct extracted EXE launch proof | Confidence that a machine with installed .NET 10 x64 can launch the packaged app outside the repo | Operator-authorized GUI/direct app smoke | Agents must not launch GUI/sample apps by default | Artifact inspection plus manual proof ledger | Not authorized in this planning turn | Pending/manual-gated | Record as not run unless explicitly delegated. |
| Windows+Ubuntu WSL unpacked package proof | Confidence that managed WSL sidecar package assets still work from a framework-dependent ZIP | Operator-authorized Windows+Ubuntu WSL smoke | Depends on local distro/operator state and GUI/app package execution authorization | Preserve existing sidecar layout and assertions; report live proof not run | Not authorized in this planning turn | Pending/manual-gated | Run only under explicit later authorization. |
| Final package size | Quantified size improvement | Fresh framework-dependent package artifact | Planning phase cannot produce write/build artifacts under max-confidence review | Measure during implementation validation | User requested planning only now | Pending implementation | Produce and inspect fresh ZIP in later implementation task. |

## Lifecycle Ledger

- 2026-06-08: User requested investigation into portable package size and concern that .NET is bundled; parent read-only investigation confirmed self-contained publish commands and runtimepack evidence.
- 2026-06-08: User requested max confidence; loaded `max-confidence`, created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-framework-dependent-package-plan` on branch `ai/framework-dependent-package-plan` from fetched `origin/dev` because repo policy requires a task worktree for plan artifact writes.
- 2026-06-08: Ran four read-only investigate/xhigh review lanes listed above; no subagent mutated repo state.
- 2026-06-08: Synthesized review findings into this plan and updated `plans/README.md` current routing for the framework-dependent portable package cleanup.
