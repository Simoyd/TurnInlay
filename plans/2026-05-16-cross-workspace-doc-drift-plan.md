# Cross-Workspace Shared-Sidecar Doc Drift Plan

Date: 2026-05-16

## Scope

- Align active README/release/compatibility wording with current implemented cross-workspace shared-sidecar truth.
- Preserve the remaining RC gates for tool/action visibility, snapshot truth, provider/account audit, composer reproof, post-parity sample/smoke proof, Windows/current-RID validation, and packaging evidence.
- Dispatch a separate validation subagent to attempt Linux/current-RID `Risk=RuntimeSidecar` proof now, without treating it as Windows manual smoke or final WU11 evidence.
- Do not re-enable CI, change GitHub workflow triggers, add package publishing, change sidecar policy, or claim multi-RID/non-Windows release readiness.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create WSL task worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-cross-workspace-doc-drift` on `ai/cross-workspace-doc-drift`. |
| Dispatch Linux RuntimeSidecar validation subagent | Complete | Subagent `session-id-1085` used its own worktree and reported blocked on missing `pwsh` before sidecar staging. |
| Align active cross-workspace wording | Complete | Updated `README.md`, `docs/reference/release-readiness.md`, and `docs/reference/compatibility-versioning.md`. |
| Preserve CI-disabled posture | Complete | No `.github/workflows` files were changed; CI remains manual-only until packaging/evidence work promotes it. |
| Validate docs-only change | Complete | `git diff --check` passed; conflict-marker scan found no Markdown markers; targeted active-doc stale wording scans returned no README/docs matches; status/diff/stat reviewed. |
| Commit task branch | Complete | Final response records the local task-branch commit hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Linux `Risk=RuntimeSidecar` proof | Automated live current-RID sidecar validation on Linux/WSL | `pwsh` available to run `scripts/ensure-opencode-dev-sidecar.ps1`, or a pre-staged Linux current-RID custom sidecar artifact plus exact `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` | The validation subagent could not build/stage the sidecar because `pwsh` is missing in the WSL environment | Report blocked; do not run fake-server tests as live artifact proof | User asked to try the automated tests now | Blocked | Install/provide PowerShell in WSL or provide a valid Linux current-RID sidecar artifact path, then rerun `Risk=RuntimeSidecar` with the documented environment variables. |
| Windows manual smoke | Final Windows/current-RID manual proof near RC | User/operator Windows GUI validation | WSL agent cannot observe final Windows GUI state | Defer to RC closeout as requested | User said manual Windows testing will happen closer to RC | Deferred by user | Do not claim final WU11 evidence until that proof is run and recorded. |

## Validation Plan

- `git diff --check`
- anchored conflict-marker scan over edited Markdown
- targeted stale-wording scan for cross-workspace unclaimed/same-workspace-only wording in active front-door docs
- scoped `git status --short` and `git diff --stat` review
- Product build/tests: not applicable for this docs-only wording alignment.

## Validation Evidence

- Passed: `git diff --check` returned no output.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over Markdown returned no files.
- Passed for active front-door docs: targeted stale-wording scans over `README.md` and `docs/**/*.md` found no remaining `cross-workspace ... unclaimed`, `unclaimed until isolation proof lands`, or same-workspace-only shared-sidecar wording. Remaining broad-plan matches are historical plan context or this plan's validation wording, not active docs authority.
- Reviewed: `git status --short`, `git diff --stat`, and scoped diff for `README.md`, `docs/reference/compatibility-versioning.md`, `docs/reference/release-readiness.md`, `plans/README.md`, and this plan.
- Product build/tests: not applicable for this docs-only wording alignment; no product code, public contracts, build/test files, runtime behavior, sidecar policy, or CI workflow changed.
