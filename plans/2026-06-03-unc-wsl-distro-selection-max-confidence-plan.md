# UNC Managed WSL Build Distro Selection Max-Confidence Plan

## Status

- Phase: review-blockers-fixed-uncommitted; coordinator handoff commit still pending
- Last updated: 2026-06-03
- Current confidence: high source confidence for the narrow fix; live Windows/WSL proof remains manual/not run.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-unc-wsl-distro-selection-plan`
- Branch: `ai/unc-wsl-distro-selection-plan`
- Next action: coordinator review/handoff lane should inspect, decide whether to rerun the full fast suite after the transient-looking runtime failures, and commit the task branch if accepted.

## Goal

Fix the `run-windows.cmd` WSL UNC checkout failure where SidecarEnsure logs a detected checkout distro such as `Ubuntu-24.04:/home/operator/source/repos/OpenCodeAvalonia` but then emits only the generic managed WSL build distro selection failure.

Observed operator output:

- PowerShell current directory was `\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia`.
- `CMD.EXE` warned UNC paths are unsupported and defaulted to the Windows directory.
- The launcher still reached SidecarEnsure, which logged `Using WSL git for WSL checkout checks: Ubuntu-24.04:/home/operator/source/repos/OpenCodeAvalonia`.
- SidecarEnsure then failed: `Unable to select a managed WSL build distro. Provide --managed-wsl-build-distro <UbuntuName>, or configure one existing Ubuntu WSL 2 distro with a non-root default user. Debian/non-Ubuntu, WSL 1, root-default, and ambiguous multiple-Ubuntu selections are rejected.`

## Scope

- Make inferred WSL checkout distro rejection visible and specific rather than silently swallowed.
- Preserve validation: installed distro, supported Ubuntu name, WSL 2, `/etc/os-release ID=ubuntu`, non-root default user.
- Add explicit build-distro pass-through for launchers/MSBuild/package-only paths using SidecarEnsure's existing `--managed-wsl-build-distro` option.
- Align SidecarEnsure's Ubuntu distro name predicate with runtime first-slice policy: exact `Ubuntu` or `Ubuntu-*`.
- Add focused source/fake-runner tests for selection, pass-through, and predicate behavior.
- Update docs/plan only to record internal tooling behavior and manual proof caveats.

## Out Of Scope

- Bypassing WSL distro validation.
- Accepting arbitrary/renamed Ubuntu distro identities.
- Installing WSL, Ubuntu, Bun, or other WSL tooling.
- Broad WSL/process cleanup, `wsl --shutdown`, `wsl --terminate`, or broad `pkill`.
- Changing public runtime/control contracts.
- Claiming stable/support-ready managed WSL or UNC launcher behavior without manual proof.
- Rewriting `run-windows.cmd` into a build-plus-direct-exe launcher unless implementation reveals a concrete argument-boundary bug.

## Authority Inputs

- `AGENTS.md`
- `worktree-flow` skill
- `max-confidence` skill
- `docs/architecture/current-state.md`
- `docs/playbooks/agent-workflow-scripts.md`
- `plans/2026-06-01-managed-wsl-linux-sidecar-auto-build-plan.md`
- `plans/2026-06-02-script-process-error-class-audit.md`
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`
- `run-windows.cmd`, `debug-windows.cmd`
- sample host `.csproj` package targets

## Review Lanes

| Lane | Session | Scope |
| --- | --- | --- |
| Distro selection review | `session-id-0497` | SidecarEnsure selection root cause and safest fix. |
| Launcher route review | `session-id-0496` | UNC launcher route, `dotnet run` shape, pass-through. |
| Test plan review | `session-id-0495` | Fake-runner/source validation and manual proof gaps. |
| Policy boundary review | `session-id-0494` | Product boundary, distro policy, docs/manual blockers. |

## Synthesized Review Findings

- The `CMD.EXE` UNC warning is not the root cause. `run-windows.cmd` uses `pushd "%~dp0"`, validates the repo root, and SidecarEnsure successfully inferred the WSL checkout distro.
- The most likely code-level cause is silent rejection of the inferred checkout distro in `SelectManagedWslBuildDistroAsync`: `TryValidateManagedWslBuildDistroAsync` catches all validation failures and returns `null`, then selection falls through to default/sole-distro logic and generic failure.
- The screenshot cannot reveal which validation failed because the code discards the reason. Likely causes include root default user, WSL 1, missing installed distro under the Windows user, `/etc/os-release` mismatch, probe failure, or fallback ambiguity.
- For a WSL UNC checkout, the checkout distro is the obvious intended build distro. If it is invalid, fail fast with the exact validation reason rather than silently falling back.
- Explicit operator override should be available through SidecarEnsure's existing `--managed-wsl-build-distro` path and should propagate through the top-level launchers and MSBuild package-only targets.
- Do not expose build-distro as a Zellij/DebugHost app argument. Use an environment variable and/or MSBuild property consumed by launcher/build tooling.
- SidecarEnsure's `IsUbuntuDistroName` previously accepted any case-insensitive `StartsWith("Ubuntu")`; runtime policy is narrower. Align the predicate and reject unsafe pass-through characters.
- `dotnet run` launcher conversion is not necessary for the observed failure and should be deferred unless implementation discovers a concrete arg-boundary issue.

## Defaults And Decisions Made

- First implementation should patch SidecarEnsure selection and diagnostics first.
- Add launcher/MSBuild pass-through in the same slice because otherwise prewarm and build/package targets can select different distros.
- Prefer an operator-facing environment variable such as `OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO`, mapped by launchers/MSBuild to SidecarEnsure's managed build-distro selection without adding app-level arguments.
- Validate/restrict any value before splicing it into `.cmd` or MSBuild `Exec`; keep accepted names consistent with `Ubuntu` or `Ubuntu-*`.
- Source/fake tests are enough for selection and pass-through behavior; live Windows UNC launcher proof remains manual.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- The exact environmental rejection for `Ubuntu-24.04` remains unknown until the user runs manual checks or the implementation surfaces the reason.
- Existing fake process hooks may need a small test seam because `ResolveGitTool` uses `OperatingSystem.IsWindows()` directly for UNC checkout inference.
- Live proof is still required for Windows `pushd`, `WNetGetConnection`, real `wsl.exe --list --verbose`, `wslpath`, WSL git, cold/warm cache, and GUI launch.

## Acceptance Criteria

- If a WSL checkout distro is inferred and invalid, the error names that distro and the exact validation reason.
- Explicit `--managed-wsl-build-distro` still wins and validates specifically.
- Launchers and sample MSBuild package targets can pass an explicit managed WSL build distro to SidecarEnsure.
- Without an inferred checkout distro or explicit override, existing default/sole-valid Ubuntu fallback remains conservative.
- SidecarEnsure only accepts `Ubuntu` or `Ubuntu-*` distro names for this first slice.
- Supplied launcher/MSBuild/SidecarEnsure distro names reject unsafe suffix characters before command/environment pass-through, including when `--managed-wsl-package-source` bypasses WSL auto-build selection.
- No public runtime/control API changes.
- No stronger live managed WSL support claims.

## Test Plan

Focused tests should live primarily in `SidecarEnsureManagedWslPackageTests`:

- Inferred WSL checkout distro `Ubuntu-24.04` is preferred over default `Ubuntu` and multiple installed distros.
- Rejected inferred checkout distro includes the checkout distro name and validation reason in failure text.
- Explicit build distro overrides checkout distro.
- Multiple Ubuntu fallback remains rejected when no checkout distro/explicit override exists.
- `UbuntuPreview`/`UbuntuFoo` are rejected even if WSL 2, non-root, and `/etc/os-release ID=ubuntu`.
- Launcher script tests assert explicit build-distro pass-through shape.
- Sample project target tests assert build and publish package-only paths propagate `OpenCodeAvaloniaManagedWslBuildDistro`.

Validation after implementation:

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1`
- `dotnet build OpenCodeAvalonia.sln -m:1`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `git diff --check`
- conflict-marker scan

Manual proof still needed:

- PowerShell `run-windows.cmd` from WSL UNC checkout, cold cache.
- Same path warm rerun proving cache reuse.
- Explicit build distro override from launcher environment/property.
- Managed WSL startup/stream/cancel/cleanup proof before any support-ready claim.

## Implementation-Lane Validation

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1` passed: 15 passed, 0 failed.
- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false` passed.
- `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=true -p:OpenCodeAvaloniaManagedWslBuildDistro=Ubuntu-24.04 -p:OpenCodeAvaloniaManagedWslPackageSource=/bin/sh` passed as a non-GUI MSBuild package-target smoke using an explicit raw source; it did not exercise WSL auto-build.
- Review-blocker focused rerun: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1` passed: 33 passed, 0 failed.
- Review-blocker MSBuild positive smoke: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=true -p:OpenCodeAvaloniaManagedWslBuildDistro=Ubuntu-24.04 -p:OpenCodeAvaloniaManagedWslPackageSource=/bin/sh` passed.
- Review-blocker MSBuild negative smoke: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=true -p:OpenCodeAvaloniaManagedWslBuildDistro=Ubuntu-24.04%PATH% -p:OpenCodeAvaloniaManagedWslPackageSource=/bin/sh` failed as expected with `OpenCodeAvaloniaManagedWslBuildDistro must be Ubuntu or Ubuntu-* with only ASCII letters, digits, dot, underscore, or hyphen.`
- Review-blocker solution build: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false` passed.
- Review-blocker fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed in `OpenCodeAvalonia.Runtime.Tests` with two failures: `OpenCodeRuntimeSessionSharedSidecarTests.SharedManagedSessionsAutosaveIndependentlyUnderOneStorageRoot` missing an autosave snapshot file, and `OpenCodeRuntimeSessionTests.ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions` expected one route call but saw two. Exact rerun of those two tests passed: 2 passed, 0 failed.
- `git diff --check` passed.
- Conflict-marker scan over `*.{cs,csproj,cmd,md}` reported only the existing Setext-heading fixture line `==============` in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeMarkdownRendererTests.cs`; no merge marker was found in touched files.
- Full `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` was run in the review-blocker fix lane and failed as described above; exact failed-test rerun passed.
- Live Windows UNC launcher and GUI/manual managed WSL proof not run; still manual/operator-owned.

## Implementation Handoff

Recommended sequence:

1. Add/adjust SidecarEnsure selection so inferred checkout distro validation failure is visible and fail-fast.
2. Align SidecarEnsure `IsUbuntuDistroName` with runtime first-slice predicate.
3. Add explicit build-distro pass-through for launchers and sample host package targets.
4. Add or refine test seams for Windows UNC checkout inference if required.
5. Add focused tests listed above.
6. Update `docs/architecture/current-state.md`, `docs/playbooks/agent-workflow-scripts.md`, and `plans/README.md` only if the implemented behavior changes current wording/routing.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live Windows UNC launcher proof | Blocked / manual | Required before claiming stable UNC launcher behavior. |
| Actual `Ubuntu-24.04` rejection reason | Unknown | Implementation should surface this clearly; user can also run manual `wsl.exe` checks. |
| Managed WSL startup/cleanup proof | Blocked / manual | Remains separate from selection source tests. |

## Done Ledger

- [x] Captured screenshot failure and context.
- [x] Ran four read-only max-confidence review lanes.
- [x] Synthesized implementation direction.
- [x] Implement SidecarEnsure/launcher/MSBuild pass-through fix.
- [x] Add tests.
- [x] Run focused/source validation.
- [ ] Commit task branch handoff.

## Lifecycle Ledger

- 2026-06-03: Created max-confidence plan and stopped before implementation.
- 2026-06-03: Implementation lane added SidecarEnsure selector diagnostics/predicate alignment, launcher/MSBuild build-distro pass-through, focused tests, current-state/playbook docs, and focused validation; no commit/push/merge/cleanup performed.
- 2026-06-03: Review-blocker fix lane tightened distro-name validation to safe ASCII suffixes, validated CLI/env values before package-source bypass, removed MSBuild command-fragment distro pass-through in favor of a gated environment variable, added unsafe value tests, and reran focused/build/fast validation; no commit/push/merge/cleanup performed.
