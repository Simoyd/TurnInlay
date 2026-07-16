# Upstream Publication And Root Alignment Fix Plan

Date: 2026-07-16

Status: Completed With Retained Cleanup Blocker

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
- [x] Create provisional commit `c5a93c94dd766ff6ad72c7511f5ae6de7e2e1527` and complete independent publication/filesystem/workflow review.
- [x] Remediate accepted source/docs/test findings and rerun every available WSL validation; executable PowerShell fixture proof remains blocked by the explicit WSL-only boundary.
- [x] Commit first remediation candidate `78963f71e35b9437819c56115b05bcf0da5b2a0e` and complete targeted read-only re-review R2; accept the two remaining P1 source gaps.
- [x] Commit final guard repairs as `3096b01ff0f68046d1924d1b8f23eff5c89573b8` and complete narrow targeted re-review R3.
- [x] Push implementation/review tip `4e73e0fec044ede12616d3078286685ad1abefc3` to `origin/dev`, guard-fast-forward the protected WSL root, and retain the assigned worktree because its diagnostic upstream branch is not remotely recoverable.

## Manual Blocker And Bypass Ledger

- **Publication authority:** the user explicitly requested this implementation and push. This authorizes the normal parent `origin/dev` closeout and safe task-scoped upstream publication when a changed gitlink requires it; it does not authorize force push, upstream default-branch mutation, arbitrary remotes, tags, releases, or deletion.
- **Diagnostic probe lineage:** local parent branch `ai/upstream-local-build-probe` and local upstream branch `avalonia/2026-07-16-local-sidecar-build-probe` are diagnostic-only and were not pushed. Final fresh-proof-namespace review confirmed upstream tip `273726819a0836ffeffcb9ff5041aba53fde3cc3` has no containing configured-fork head, so cleanup is blocked and the assigned worktree/task branches remain intact rather than discarding or publishing the diagnostic source.
- **WSL-only execution boundary:** the user explicitly reaffirmed that this task is WSL-exclusive and prohibited all Windows execution, including further local Windows commands or a Windows CI route for this task. Earlier Windows parser/tool attempts were a coordinator error and are not a route to repeat or rely on. WSL has no `pwsh`, dependency installation is not authorized, and executable `tests/WorkflowScripts.Tests.ps1` proof is therefore **not run/blocked**; deterministic fixture source is retained for the repository's normal future capable environment.
- **Root alignment live proof:** this task's product gitlink remains unchanged, so changed-gitlink root-prefetch proof is limited to deterministic fixture source review in this WSL-only task. Ordinary post-push root fast-forward supplies operational closeout evidence only for the unchanged-gitlink case.
- **Product/UI scope:** no UI or runtime product behavior changes are intended. GUI launch and manual Windows validation are not applicable.
- **Fallbacks:** no manual bypass past failed publication/reachability guards, no official sidecar fallback, no raw worktree deletion, and no cleanup of unpublished diagnostic source are authorized.

## Validation Ledger

- **passed:** empirical diagnostic proved that SidecarEnsure rejects an upstream commit not recorded by parent `HEAD`, then proved local parent candidate `263de3ae35e6640c6f578b199bb64ec211726350` builds/tests unpublished upstream commit `273726819a0836ffeffcb9ff5041aba53fde3cc3`; `Risk=RuntimeSidecar` passed 54/54 for that diagnostic candidate.
- **not relied upon:** an earlier Windows parser-only check passed before review remediation, but Windows execution was outside the WSL-only task boundary and will not be repeated or used as final-candidate proof.
- **passed:** final remediation `git diff --check`, changed-file conflict-marker scan, and unmerged-path check.
- **passed:** current selected gitlink `c86798d049182404ac3308e7a2719a80ca67b329` remains reachable from approved remote ref `origin/avalonia/compaction-memory-windowing`; diagnostic upstream tip `273726819a0836ffeffcb9ff5041aba53fde3cc3` has no containing `origin/*` ref, confirming that final cleanup must preserve this assigned worktree.
- **passed:** WSL-native fresh-proof-namespace operational check explicitly fetched all `Simoyd/opencode` heads into `refs/agent-workflow/origin-heads/*`, found selected gitlink `c86798d049182404ac3308e7a2719a80ca67b329`, and did not find diagnostic-only tip `273726819a0836ffeffcb9ff5041aba53fde3cc3`.
- **passed:** final-remediation `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=false -m:1` with 0 warnings and 0 errors in 33.54s.
- **passed:** final-remediation focused `FullyQualifiedName~SidecarEnsure` Runtime tests, 340 passed and 1 Windows-only skip.
- **passed before review remediation:** canonical `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed 2,296 with 4 Windows-only skips and 0 failures. The remediation delta contains only workflow PowerShell, its PowerShell fixture, plans/docs, and no `.NET` source/project changes, so this green product-suite evidence remains applicable.
- **failed with unrelated timing/headless flakiness after remediation; exact reruns passed:** three subsequent canonical fast-suite attempts each failed on different untouched tests (`SafeChildOperatorEventsRefreshRoutedPendingStateDespiteSessionMismatch` plus `WindowCloseCancelsQueuedAddPaneStartupBeforeStart`, then `RevertVisibilityCancelsInFlightAcquisitionAndRedoReacquiresCurrentTask`, then `StartingNewConversationRejectsActivityEventAlreadyWaitingForStateLock`). Exact reruns passed 2/2, 1/1, 1/1, and 1/1 respectively. No product/test source changed in remediation and no failure repeated across the attempts.
- **blocked/not run:** `tests/WorkflowScripts.Tests.ps1`; no WSL `pwsh` is available, dependency installation is not authorized, and the user prohibited Windows execution/CI for this task.
- **not applicable:** GUI/manual UI validation and slow runtime risk groups; this candidate changes workflow scripts/policy and one diagnostic message, not product UI, routes, sidecar behavior, or runtime contracts.
- **passed:** exact parent fetch/push URL was `https://github.com/Simoyd/OpenCodeAvalonia.git`, mirror/follow-tags widening was absent, outgoing history retained only unchanged gitlink `c86798d049182404ac3308e7a2719a80ca67b329`, and approved ref `origin/avalonia/compaction-memory-windowing` contained it; no upstream branch publication was required.
- **passed:** WSL-native exact-ref push advanced `origin/dev` from `c9bbd1e0f35a33a60628abd26ab182d41d4fc602` to implementation/review tip `4e73e0fec044ede12616d3078286685ad1abefc3`; fetch verification proved equality/containment and the parent `ai/...` branch was not published.
- **passed:** protected root `/home/operator/source/repos/OpenCodeAvalonia` was clean on ancestor local `dev`, fast-forwarded to `4e73e0fec044ede12616d3078286685ad1abefc3`, remained clean, and retained aligned submodule gitlink/head `c86798d049182404ac3308e7a2719a80ca67b329`.
- **blocked as designed:** task-worktree removal/deinitialization was not attempted after fresh proof showed `avalonia/2026-07-16-local-sidecar-build-probe` is unrecoverable from every configured-fork head. No `artifacts/live-smoke/` tree existed; ignored build/diagnostic outputs remain only in the retained assigned worktree.

## Independent Review Ledger

- **Review:** comprehensive read-only `investigate` review `INV-20260716-C5A93C94-UPSTREAM-CLOSEOUT`, session `session-id-0232`, against provisional commit `c5a93c94dd766ff6ad72c7511f5ae6de7e2e1527` and base `c9bbd1e0f35a33a60628abd26ab182d41d4fc602`.
- **Accepted findings:** HR-01 effective push destination/ref widening; HR-02 stale remote-tracking cleanup proof; HR-03 recovery publication before post-push preconditions; HR-04 final-removal and published-unrelated multi-gitlink holes; HR-05 wrong-branch protected-root mutation; HR-06 missing executable PowerShell proof; HR-07 current-authority/routing inconsistency.
- **Remediation status:** HR-01 through HR-05 and HR-07 are repaired in source/docs with deterministic fixture coverage: exact effective remote/push-shape guards; explicit single-ref pushes; fresh proof namespace cleanup checks; recovery containment preflight; complete outgoing lineage/final-removal rejection; protected-root cleanup readiness; current-state/date/plan routing agreement. HR-06 remains an explicit WSL-only validation blocker under the user's platform boundary; no Windows workaround or CI execution is permitted. R3 source review cleared the repaired implementation for publication within that disclosed limit.
- **R2 targeted review:** `INV-20260716-78963F71-REMEDIATION-R2`, same session `session-id-0232`, against `78963f71e35b9437819c56115b05bcf0da5b2a0e`. HR-01, HR-02, HR-04, and HR-07 were fixed. Accepted remaining P1s: recovery publication was not yet bound to a worktree registered with the protected-root coordinator or its freshly fetched exact `origin/dev`; centralized post-cleanup verification checked branch/cleanliness but not local-`dev` ancestry for already-absent/residual recovery paths.
- **R2 repair status:** recovery readiness now requires coordinator registration and exact coordinator/task `origin/dev` equality before publication. Central post-cleanup verification now calls the complete branch/cleanliness/ancestry readiness assertion before alignment. Fixtures now distinguish registered vs same-shaped standalone recovery repositories and cover clean divergent local-`dev` roots with initialized and uninitialized submodules. The required narrow R3 result is recorded below.
- **R3 targeted review:** `INV-20260716-3096B01F-R3`, same session `session-id-0232`, against `3096b01ff0f68046d1924d1b8f23eff5c89573b8`. Both R2 findings are fixed: production recovery passes the protected-root coordinator and freshly fetched exact `origin/dev` into registered-worktree readiness before publication; centralized post-cleanup confirmation enforces branch, cleanliness, and ancestry for normal/absent/residual paths. The reviewer found no new P0/P1 and source-cleared publication within scope. Executable PowerShell fixture proof remains honestly blocked/not run under the WSL-only boundary.
