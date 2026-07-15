# Push Cleanup And Bun Discovery Plan

Date: 2026-07-14

Status: In progress — initial hard-risk review findings remediated; final validation and targeted re-review pending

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
- [ ] Complete final validation and targeted re-review of the remediated candidate.
- [ ] Commit the completed task branch handoff.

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
- **Passed after review remediation:** focused SidecarEnsure Bun discovery/native workspace tests, 35/35.
- **Passed after review remediation:** forced exact-source SidecarEnsure build with Bun absent from `PATH` and `BUN_INSTALL`; SidecarEnsure selected `/home/operator/.bun/bin/bun` and produced the selected sidecar.
- **Passed after review remediation:** `dotnet build OpenCodeAvalonia.sln --no-restore -m:1`, 0 warnings/errors.
- **Passed after review remediation:** canonical fast suite, 2,285 passed with four Windows-only skips. An initial run had two unrelated Avalonia headless thread-ownership flakes; both exact reruns passed, and the complete suite rerun then passed.
- **Passed after review remediation:** `Risk=RuntimeSidecar`, 54/54.

## Independent Review Ledger

- Cleanup/filesystem/publication review `session-id-0263` failed provisional commit `56e07a9` on three P1 mechanisms: PowerShell 5.1-incompatible `Join-Path`, full-status gates that let unrelated untracked files preserve sensitive evidence, and symlink/nested-repository coverage that could pass without exercising the boundary. The candidate now uses nested `Join-Path`, tracked-only post-publication gates followed by unchanged full artifact classification, explicit symlink skip reporting, fixed-drive Windows junction coverage, and nested-repository blocking coverage.
- Bun-boundary review `session-id-0262` found three P1 mechanisms: malformed/relative environment roots and PATHEXT traversal, non-runnable higher-precedence candidates masking valid installs, and omitted Homebrew prefixes. The candidate now normalizes fully qualified control-free non-traversing roots, uses fixed native executable names plus Unix execute checks with fallback, includes `/opt/homebrew/bin` and `/home/linuxbrew/.linuxbrew/bin`, and exposes bounded system-directory input for deterministic tests.
