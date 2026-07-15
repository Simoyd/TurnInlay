# Push Cleanup And Bun Discovery Plan

Date: 2026-07-14

Status: Complete with validation debt — live closeout exposed ignored-parent deletion broadening, exact-path hotfix `25256c2` is published to `origin/dev`, and the unavailable full Git-backed/native-junction harness remains recorded below

## Goal

Make normal authorized push closeout delete repo-owned sensitive Live Smoke evidence automatically before task-worktree removal, and make ordinary SidecarEnsure/MSBuild routes locate an existing supported Bun installation without requiring the caller to patch `PATH` manually.

## Locked Scope

- Cleanup applies only after remote integration containment is proven and only inside the assigned task worktree.
- Automatically remove the repo-owned ignored `artifacts/live-smoke/` tree during successful closeout. Do not broaden cleanup to unknown ignored/untracked content, arbitrary paths, or failed/unpublished work.
- Preserve fail-closed path, ownership, worktree, branch, publication, and submodule guards before destructive cleanup.
- Resolve Bun from the current `PATH` first, then bounded platform-appropriate existing-install locations. Do not download, install, mutate shell profiles, use ambient unrelated executables, or weaken version/source checks.
- Keep diagnostics sanitized and report the resolved Bun route without exposing unrelated environment data.

## Done Ledger

- [x] Audit current merge-helper cleanup and artifact classification.
- [x] Audit current native SidecarEnsure Bun resolution and existing WSL resolution precedent.
- [x] Implement post-containment Live Smoke evidence cleanup with narrow path/ownership guards.
- [x] Implement bounded native Bun discovery for ordinary SidecarEnsure/MSBuild routes.
- [x] Add deterministic cleanup and Bun-discovery coverage.
- [x] Update workflow/current procedure docs.
- [x] Run focused tests, solution build, canonical fast tests, and applicable risk groups.
- [x] Complete initial independent destructive-cleanup/filesystem/publication and Bun-boundary review.
- [x] Remediate accepted initial-review findings.
- [x] Complete final validation and targeted re-review of the remediated candidate.
- [x] Commit the completed task branch handoff.

## Manual Blocker And Bypass Ledger

- **Destructive cleanup authority:** explicitly granted by the user for normal push closeout. The deletion target is limited to repo-owned ignored Live Smoke evidence after successful remote containment.
- **Existing sensitive evidence:** the retained task worktree currently contains historical Live Smoke run directories. They may be deleted only through the new guarded closeout cleanup or an equivalent explicitly validated local cleanup after implementation.
- **Bun installation:** Bun already exists at `/home/operator/.bun/bin/bun` in the current environment. The fix must discover an existing installation; no dependency installation or shell-profile mutation is authorized.
- **PowerShell workflow-test runner:** the WSL image has no `pwsh`. Windows PowerShell is present, but Windows Git cannot treat the WSL UNC-created fixture repositories as native Git worktrees, so `tests/WorkflowScripts.Tests.ps1` is blocked in this environment. The deterministic cleanup cases are added for the supported PowerShell test route and require independent source review here; no dependency installation or Windows-checkout fallback is authorized.
- **Fallback/bypass:** no broad artifact deletion, raw recursive worktree deletion, force push, PATH persistence, Bun download, or official/ambient sidecar fallback is authorized.
- **Manual UI validation:** not applicable; this task changes workflow tooling, build-tool discovery, deterministic tests, and documentation only.

## Acceptance

After a successful authorized closeout, the helper proves remote containment, deletes only `<task-worktree>/artifacts/live-smoke`, continues normal guarded worktree cleanup, and leaves unknown artifacts as blockers. An ordinary `dotnet build OpenCodeAvalonia.sln --no-restore -m:1` from an environment where Bun is absent from `PATH` but present at a supported existing-install location must provision the exact selected sidecar without caller-supplied PATH changes.

## Validation Ledger

- **Passed:** SidecarEnsure Bun discovery/native workspace tests, 25/25.
- **Passed:** forced exact-source SidecarEnsure build with Bun absent from `PATH` and `BUN_INSTALL`; SidecarEnsure found `/home/operator/.bun/bin/bun`, propagated its directory only to child build `PATH`, and produced the selected sidecar.
- **Passed:** `dotnet build OpenCodeAvalonia.sln --no-restore -m:1`, 0 warnings/errors.
- **Passed:** canonical fast suite, 2,275 passed with four Windows-only skips.
- **Passed:** `Risk=RuntimeSidecar`, 54/54.
- **Blocked:** `tests/WorkflowScripts.Tests.ps1` for the environment reason recorded above; the new tests remain deterministic and committed for a supported PowerShell route.
- **Passed after final remediation:** focused SidecarEnsure Bun discovery/native workspace tests, 36/36.
- **Passed after review remediation:** forced exact-source SidecarEnsure build with Bun absent from `PATH` and `BUN_INSTALL`; SidecarEnsure selected `/home/operator/.bun/bin/bun` and produced the selected sidecar.
- **Passed after review remediation:** `dotnet build OpenCodeAvalonia.sln --no-restore -m:1`, 0 warnings/errors.
- **Passed before the final effective-access/submodule-gate edits:** canonical fast suite, 2,285 passed with four Windows-only skips. After those narrow edits, the full suite had one unrelated runtime snapshot race and the Runtime test-project rerun had two different shared-sidecar timing failures; all three exact reruns passed. The latest complete fast run is therefore honestly `failed` on unrelated intermittent runtime tests rather than claimed green.
- **Passed after review remediation:** `Risk=RuntimeSidecar`, 54/54.
- **Passed after final remediation:** Windows PowerShell 5.1 parser validation for the four touched workflow scripts and `tests/WorkflowScripts.Tests.ps1`.
- **Failed during first live closeout:** `git clean -fdX -- artifacts/live-smoke` selected and removed the ignored `artifacts/` parent; the exact-path invariant was not met even though no tracked or external path was affected.
- **Passed for hotfix candidate:** Windows PowerShell 5.1 parsed the touched helper/tests and directly executed `Remove-WorkflowLiveSmokeEvidence` against a repository-local mocked Git boundary; `artifacts/live-smoke` was removed while a sibling cache and its content remained unchanged. A second direct execution proved a nested `.git` metadata file blocks before mutation.
- **Blocked for hotfix candidate:** the complete Git-backed PowerShell harness and native fixed-drive junction lane remain unavailable for the environment reason above; the hotfix therefore requires independent source/mechanism review before emergency republish.

## Independent Review Ledger

- Cleanup/filesystem/publication review `session-id-0263` failed provisional commit `56e07a9` on three P1 mechanisms: PowerShell 5.1-incompatible `Join-Path`, full-status gates that let unrelated untracked files preserve sensitive evidence, and symlink/nested-repository coverage that could pass without exercising the boundary. The candidate now uses nested `Join-Path`, tracked-only post-publication gates followed by unchanged full artifact classification, explicit symlink skip reporting, fixed-drive Windows junction coverage, and nested-repository blocking coverage.
- Bun-boundary review `session-id-0262` found three P1 mechanisms: malformed/relative environment roots and PATHEXT traversal, non-runnable higher-precedence candidates masking valid installs, and omitted Homebrew prefixes. The candidate now normalizes fully qualified control-free non-traversing roots, uses fixed native executable names plus Unix execute checks with fallback, includes `/opt/homebrew/bin` and `/home/linuxbrew/.linuxbrew/bin`, and exposes bounded system-directory input for deterministic tests.
- Targeted review of `06c7aae` found two residual P1 mechanisms plus one test-policy regression. Cleanup tracked status still observed untracked-only submodule state, Unix any-mode-bit checks did not prove effective executable access, and the attempted `%TEMP%` Windows fixture route violated repository-local write policy. The final candidate adds `--ignore-submodules=untracked` while preserving tracked submodule blocking and final recursive artifact classification, tests untracked/dirty/unknown submodule sequencing, uses libc `access(X_OK)` for effective Unix access with production-predicate fallback coverage, and restores every workflow fixture under the checkout's ignored `artifacts/` tree. Fixed-drive junction coverage now runs only from an authorized native fixed-drive checkout and otherwise reports the explicit skip/blocker.
- Targeted review of `eb93a40` verified every Bun finding and cleanup submodule sequencing, then found the Windows fixed-drive test gate still constructed `DriveInfo` for a UNC root before reaching its skip. The final gate now constructs `DriveInfo` only after a drive-letter-root check; UNC, mapped/network, invalid, and unavailable roots route to the explicit repository-local skip without external writes.
- Final cleanup re-review `session-id-0263` verified the UNC gate and all prior cleanup remediations at `0d654d1` with no remaining P0/P1 finding. Final Bun re-review `session-id-0262` verified every Bun discovery, executable-access, precedence, system-location, and child-only environment finding at `eb93a40` with no remaining P0/P1 finding.
- **Push-closeout incident:** after `99ec687` reached `origin/dev`, the first guarded cleanup invocation printed `Removing artifacts/` and removed the whole ignored disposable `artifacts/` directory. No tracked files or external paths were affected and Live Smoke evidence was removed, but sibling disposable caches were removed contrary to the exact-path contract. Root-cause review `session-id-0261` identified Git's `-X` ignored-parent traversal collapse. The hotfix replaces `git clean` with exact-path .NET directory deletion after parent/reparse/nested-Git preflight and strengthens sibling-preservation coverage; the blocked full PowerShell harness remains an explicit publication risk.
- Comprehensive remediation review `session-id-0261` found no P0 and approved exact candidate `25256c2` for emergency republish because leaving the confirmed destructive selector on `origin/dev` was higher risk than the explicitly recorded harness gap. The review verified the dangerous Git deletion is absent, the target is fixed, parent/reparse/nested-Git guards and all three callers remain intact, sibling-preservation tests are material, and supplied PS5 exact-delete behavior passed. `25256c2` was then fast-forward-published and independently matched the remote `dev` tip before this docs-only closeout update.
