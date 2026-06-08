# Portable Runtime Layout Plan

## Status

- Phase: final validation/blocker ledger update in assigned task worktree; focused/package validation passed with broad fast-suite caveats
- Last updated: 2026-06-08
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-portable-runtime-layout`
- Branch: `ai/portable-runtime-layout`

## Goal

Implement the locked first-release portable packaging/runtime-layout cleanup:

- Keep `native` in runtime paths.
- Use one portable runtime asset tree for package assets: `runtimes/win-x64/native/...` and `runtimes/linux-x64/native/...`.
- Stop product/runtime/package behavior from emitting, requiring, or probing the pre-release `opencode-runtime/linux-x64` layout.
- Name ZIP artifacts as lowercase `opencodeavalonia-<release-id>.<rid>.zip`.
- Normalize the first positional release ID to lowercase before validation/use in bash and PowerShell package routes, and normalize the package RID before the existing `win-x64` support check.
- Keep `win-x64` as the only supported portable package RID.

## Out Of Scope

- Push, merge, commit, task cleanup, GUI launch, Windows app smoke, provider setup, unrelated refactors, or compatibility fallback for old `opencode-runtime/linux-x64` package assets.
- Multi-RID support expansion beyond the existing `win-x64` portable package route.

## Acceptance Criteria

- `OpenCodeAvalonia.SidecarEnsure` emits the managed WSL archive/manifest under `runtimes/linux-x64/native`.
- Managed WSL package provisioning and runtime sidecar resolution no longer look under `opencode-runtime/<rid>`.
- Portable package scripts and package-facing generated README/marker text refer to `runtimes/linux-x64/native` for managed WSL package assets.
- Bash and PowerShell package routes lowercase release ID and RID before validation/use; uppercase operator input feeds lowercase marker installId, mutable roots/profile label text, README, ZIP name, and checksum content references.
- Portable ZIP/checksum names are release-ID/RID based and lowercase.
- Tests assert the new layout and reject current script expectations for the old package layout.
- Current docs describe the new layout; older plans may retain `opencode-runtime/linux-x64` only as historical execution evidence with supersession routing.

## Flat Done Ledger

- [x] Read repo instructions, `worktree-flow`, test-selection, and docs-maintenance guidance.
- [x] Verified assigned task worktree and branch before editing.
- [x] Patched SidecarEnsure managed WSL package output path to `runtimes/linux-x64/native`.
- [x] Removed old `opencode-runtime/<rid>` product/runtime lookup candidates.
- [x] Patched PowerShell package route release-ID/RID lowercasing, ZIP/checksum names, sidecar asset assertions, and generated package-facing text.
- [x] Patched bash package route release-ID/RID lowercasing, ZIP/checksum names, marker text, and generated README text.
- [x] Patched focused runtime/package tests to assert the new asset path and lowercase package naming source.
- [x] Updated current docs for package/runtime layout and release-ID normalization.
- [x] Added this dated plan and routed the portable package plan index to it.
- [x] Run local validation and record exact results.
- [x] Follow-up: added a negative regression test proving package lookup rejects assets present only under the old `opencode-runtime/linux-x64` layout.
- [x] Follow-up: clarified bash/PowerShell release-ID usage/error wording so uppercase input is described as normalized to lowercase before validation/use.
- [x] Follow-up: rerun focused validation for the new negative test and script wording assertion.
- [x] Follow-up: recorded latest focused runtime package, bash package, broad fast-suite rerun, and live sidecar proof statuses.
- [x] Follow-up: recorded coordinator decision that implementation/review/focused/package validation is acceptable for task-branch commit with caveats, while final user reporting must honestly name broad fast-suite failures and blocked live sidecar proof.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows PowerShell/CMD packaging proof | Confidence that native Windows package route stages and validates `runtimes/win-x64/native` plus `runtimes/linux-x64/native` live | Operator-authorized Windows shell/package run | User explicitly excluded GUI/Windows smoke and this WSL lane is not authorized to run Windows package/app routes | Static script assertions plus non-GUI source tests; leave live Windows package proof to coordinator/operator if needed | Not authorized for this task | Manual-gated/not run | Report not run unless separately authorized. |
| GUI/direct package launch proof | Confidence that extracted package launches and uses lowercase profile root on an installed-.NET Windows machine | Operator-authorized GUI/direct app smoke | User explicitly excluded GUI launch; repo rules forbid agent app launches by default | Source/script tests and docs only | Not authorized for this task | Manual-gated/not run | Keep as manual validation. |
| Live/broad `Risk=RuntimeSidecar` proof | Runtime sidecar claims require live current-RID custom sidecar artifact/root proof, including Windows+Ubuntu WSL environment coverage for this portable layout | Supported live current-RID sidecar artifact/root and authorized Windows+Ubuntu WSL proof lane | This WSL lane lacks the supported live current-RID sidecar artifact/root and is not an authorized Windows environment proof lane | Focused runtime package tests, static script checks, and WSL bash packaging proof only; no live sidecar/package launch claim | Not supplied/authorized for this task | Blocked/not run | Coordinator/operator should run live `Risk=RuntimeSidecar`, Windows PowerShell/CMD package route, and extracted live package launch proof if required before final release claims. |
| Commit handoff | Durable task-branch commit normally required by repo workflow | User authorization to commit or coordinator commit lane | User explicitly excluded commit from this implementation scope | Leave uncommitted changes in assigned task worktree and report state honestly | Explicitly excluded | Blocked by current scope | Coordinator should inspect/validate and commit if safe. |

## Validation Results

- Passed: `bash -n scripts/package-zellij-samplehost-portable.sh`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests|FullyQualifiedName~OpenCodeManagedWslSidecarProvisionerTests" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false /m:1` (`68/68`).
- Passed: `git diff --check` as the first step of the initial fast-suite command, then passed again after plan updates and after the follow-up edits.
- Passed: changed-file conflict-marker scan `git diff --name-only --diff-filter=ACM -z | xargs -0 -r rg -n "^(<<<<<<<|=======$|>>>>>>>)"` returned no matches.
- Passed: current product/runtime/tool/script/docs stale-layout scans found no `opencode-runtime` or old ZIP/checksum naming matches outside historical plans and negative test assertions.
- Passed: follow-up `bash -n scripts/package-zellij-samplehost-portable.sh`.
- Passed: follow-up `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~PackageAssetLookupRejectsLegacyOpencodeRuntimeLayout|FullyQualifiedName~PortablePackageScriptsIncludeOpenCodeLaunchersAndLeakExclusions" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false /m:1` (`2/2`).
- Passed: latest focused runtime package tests `PackageAssetLookupRejectsLegacyOpencodeRuntimeLayout`, `PortablePackageScriptsIncludeOpenCodeLaunchersAndLeakExclusions`, and `ManagedWslPackageOnlyEmitsProvisionerReadableArchiveAndManifest` (`3/3`).
- Passed: `bash scripts/package-zellij-samplehost-portable.sh MAIN --runtime-identifier WIN-X64` produced `artifacts/portable-zellij/opencodeavalonia-main.win-x64.zip` with lowercase ZIP/checksum, marker `installId=main`, marker `runtimeIdentifier=win-x64`, README/manifest references to `runtimes/linux-x64/native`, and no top-level `opencode-runtime/` entries. Caveat: this WSL route does not stage sidecar runtime entries; no Windows sidecar staging is claimed from this evidence.
- Timed out: initial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false /m:1` exceeded `600000ms` while building/running the later fast-suite projects after Core, Runtime, Controls, and DebugHost test projects had passed.
- Failed then exact rerun passed: rerun of `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false /m:1` with `1800000ms` failed `8` Zellij SampleHost headless hydration timeout tests; exact rerun of those `8` fully qualified tests passed (`8/8`).
- Failed then exact rerun passed: another full fast-suite rerun with `1800000ms` failed `2` different Zellij SampleHost headless hydration timeout tests; exact rerun of those `2` fully qualified tests passed (`2/2`).
- Failed then exact rerun passed: latest broad `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run failed `5` Zellij SampleHost headless render hydration timeout tests unrelated to package/runtime layout; exact rerun of those `5` tests passed (`5/5`).
- Failed then exact rerun passed: latest second broad `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run failed `OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose`, also in the intermittent Zellij headless render hydration timeout family unrelated to package/runtime layout; exact rerun passed (`1/1`).
- Passed: latest `git diff --check` and changed-file conflict-marker scan.
- Blocked/not run: live/broad `Risk=RuntimeSidecar` proof because this WSL lane lacks a supported live current-RID sidecar artifact/root and Windows+Ubuntu WSL environment proof; Windows PowerShell/CMD packaging route and extracted live package launch remain manual/not run.

## Coordinator Commit Caveat Decision

- Implementation review plus focused runtime/package tests, WSL bash packaging proof, and docs hygiene checks are acceptable evidence for committing the task branch with caveats.
- The final user response must honestly report the broad fast-suite failures with exact-rerun passes and the blocked/not-run live sidecar/Windows package proof; do not present broad fast-suite or live runtime sidecar validation as cleanly passed.

## Historical Preservation Note

Older dated plans may mention `opencode-runtime/linux-x64` as the package layout that existed before this locked cleanup. Those references are historical evidence only after this plan; current product/runtime/script/test behavior should use `runtimes/<rid>/native` and must not add fallback support for the old package layout.
