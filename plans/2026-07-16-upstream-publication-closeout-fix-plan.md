# Upstream Publication And Root Alignment Fix Plan

Date: 2026-07-16

Status: Active

## Goal

Remove the effective push-before-build gate for clean local `upstream/opencode` commits, make a later authorized bare `push it` automatically publish the exact upstream task commit before the parent `origin/dev` update, and make protected-root synchronization explicitly fetch and verify a changed submodule commit before aligning the root checkout.

## Locked Scope

- Preserve SidecarEnsure's committed exact-gitlink provenance; local validation uses a local parent candidate commit rather than arbitrary dirty upstream source.
- Permit local-only parent validation commits only inside the assigned retained task worktree and only for a clean task-scoped `avalonia/...` upstream branch.
- Never publish an upstream commit during implementation/testing merely to unlock local validation.
- A bare `push it` authorizes safe task-scoped upstream publication plus the normal parent `origin/dev` closeout; it never authorizes force push, default-branch upstream updates, arbitrary remotes, or parent `ai/...` branch publication.
- Publish/verify upstream reachability before the parent push, initialize the protected-root submodule when needed, and prefetch/verify a changed gitlink before fast-forwarding and aligning the root checkout.
- Preserve task work when publication, reachability, root prefetch, alignment, or cleanup cannot be proven safe.
- Before task-submodule deinitialization/removal, prove every local upstream branch tip is remotely recoverable; unrelated local-only source blocks cleanup instead of being implicitly published or discarded.
- Keep the prior dummy diagnostic branch and commits out of this implementation branch and out of all remote publication.

## Done Ledger

- [x] Reuse the assigned task worktree on a clean implementation branch from fetched `origin/dev`.
- [x] Audit full, fastpath, recovery, publication, common-helper, and root-alignment paths.
- [x] Update repository authority for local validation commits and bare-push upstream publication.
- [x] Implement shared exact-gitlink publication with branch/remote/ancestry guards.
- [x] Invoke automatic publication from full and fast closeout after validation and before parent push.
- [x] Harden equal/already-contained and recovery cleanup against unverified changed gitlinks.
- [x] Prefetch and verify changed protected-root submodule commits before parent fast-forward/alignment, initializing the root submodule first when needed.
- [x] Preserve task worktree source by blocking submodule deinitialization/removal when any local branch tip is not remotely recoverable.
- [x] Improve SidecarEnsure's mismatched-gitlink diagnostic.
- [x] Add deterministic publication/root-prefetch/alignment and unpublished-branch cleanup-guard coverage.
- [x] Run parser/source checks and every locally available deterministic workflow validation.
- [x] Run the canonical fast suite and applicable focused product checks.
- [ ] Create the provisional task commit and complete independent publication/filesystem/workflow review.
- [ ] Remediate accepted findings and rerun affected validation.
- [ ] Commit the final handoff, push to `origin/dev`, then run guarded root-sync/cleanup or report an exact blocker.

## Manual Blocker And Bypass Ledger

- **Publication authority:** the user explicitly requested this implementation and push. This authorizes the normal parent `origin/dev` closeout and safe task-scoped upstream publication when a changed gitlink requires it; it does not authorize force push, upstream default-branch mutation, arbitrary remotes, tags, releases, or deletion.
- **Diagnostic probe lineage:** local parent branch `ai/upstream-local-build-probe` and local upstream branch `avalonia/2026-07-16-local-sidecar-build-probe` are diagnostic-only and must not enter this candidate or be pushed. The new cleanup recoverability guard is expected to preserve the assigned worktree when that unpublished upstream branch is still present; final cleanup must report that exact blocker rather than discard or publish the diagnostic source.
- **PowerShell execution:** WSL has no `pwsh`. Windows PowerShell 5.1 parser execution through stdin is available and passes, but the deterministic harness is blocked: `cmd.exe` rejects the WSL UNC current directory (`UNC paths are not supported... The specified path is invalid`), while Windows PowerShell can read the checkout but cannot resolve/use Git in this environment. No dependency installation or unsupported Windows checkout fallback is authorized. The manual GitHub CI workflow is the post-push Windows PowerShell 5.1/7 execution route.
- **Root alignment live proof:** this task's product gitlink remains unchanged, so local changed-gitlink root-prefetch proof is limited to the deterministic fixture source plus parser validation until the Windows CI workflow executes it. Ordinary post-push root fast-forward supplies operational closeout evidence only for the unchanged-gitlink case.
- **Product/UI scope:** no UI or runtime product behavior changes are intended. GUI launch and manual Windows validation are not applicable.
- **Fallbacks:** no manual bypass past failed publication/reachability guards, no official sidecar fallback, no raw worktree deletion, and no cleanup of unpublished diagnostic source are authorized.

## Validation Ledger

- **passed:** empirical diagnostic proved that SidecarEnsure rejects an upstream commit not recorded by parent `HEAD`, then proved local parent candidate `263de3ae35e6640c6f578b199bb64ec211726350` builds/tests unpublished upstream commit `273726819a0836ffeffcb9ff5041aba53fde3cc3`; `Risk=RuntimeSidecar` passed 54/54 for that diagnostic candidate.
- **passed:** Windows PowerShell 5.1 parser validation through stdin for all six touched `.ps1` files after the cleanup-recoverability and uninitialized-root refinements.
- **passed:** `git diff --check`; no unmerged paths.
- **passed:** current selected gitlink `c86798d049182404ac3308e7a2719a80ca67b329` remains reachable from approved remote ref `origin/avalonia/compaction-memory-windowing`; diagnostic upstream tip `273726819a0836ffeffcb9ff5041aba53fde3cc3` has no containing `origin/*` ref, confirming that final cleanup must preserve this assigned worktree.
- **passed:** `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=false -m:1` with 0 warnings and 0 errors.
- **passed:** focused `FullyQualifiedName~SidecarEnsure` Runtime tests, 340 passed and 1 Windows-only skip.
- **passed after exact transient diagnosis:** the first canonical fast run had one timing-sensitive shared-sidecar failure after 2,295 passes/4 skips; exact rerun of `PostStartupGlobalEventAuthorizationFailureStopsReconnectLoopWithoutPerSessionFallback` passed both theory cases, then the complete `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` rerun passed 2,296 with 4 Windows-only skips and 0 failures.
- **blocked:** direct execution of `tests/WorkflowScripts.Tests.ps1` in this WSL checkout for the Windows-only reasons recorded above. The fixture changes are parser-valid but require the manual GitHub CI workflow after push for executable PowerShell 5.1/7 proof.
- **not applicable:** GUI/manual UI validation and slow runtime risk groups; this candidate changes workflow scripts/policy and one diagnostic message, not product UI, routes, sidecar behavior, or runtime contracts.

## Independent Review Ledger

- Pending. Publication, protected-root filesystem/worktree authority, and cleanup reach require one comprehensive read-only review of the committed candidate before final push.
