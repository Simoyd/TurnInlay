# Remove GitHub workflows

Status: Local implementation and Linux validation completed; native PowerShell proof is blocked as recorded below.
Workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-remove-github-workflows`, branch `ai/remove-github-workflows`; parent baseline `696bf3331`, sidecar baseline `37e427b6`.

## Plan
1. Delete every workflow YAML file in the parent and `upstream/opencode` `.github/workflows/` directories.
2. Remove the CI-presence assertions in `tests/WorkflowScripts.Tests.ps1:134–135` and `tests/AgentLocalWorkflow.Tests.sh:2430–2432`; update current CI documentation and plan routing. Keep local build/test tools, sidecar `.github/TEAM_MEMBERS`, and other non-workflow files.
3. Commit the sidecar deletion locally on a short hyphenated branch; record its gitlink and align the existing source-commit pins in Runtime's `OpenCodeRuntimeSidecarResolver.cs` and SidecarEnsure's `Program.cs` in a parent candidate. Validate, then create the final local parent handoff commit. No runtime redesign.

## Validation
Checks ran against parent source candidate `0a7ed655f9dbcbc25afcb6717803137d5faa4908` and sidecar `b751f7c152e8a6cbf8fd171769ba5419d65531fb`; later edits are documentation only.

| Check | Status | Evidence |
| --- | --- | --- |
| Workflow absence and subtraction boundary | passed | Neither HEAD contains `.github/workflows`; upstream diff outside that directory is empty. Local tools and `.github/TEAM_MEMBERS` remain unchanged. |
| `bash tests/AgentLocalWorkflow.Tests.sh` | passed | 98 cases/groups, including the replacement workflow-absence assertion. |
| `bash scripts/run-fast-tests.sh` | passed | 2,583 passed; 8 existing skips. |
| Fresh current-RID sidecar build | passed | Helper built `linux-x64` from the selected gitlink; 28.24s, 0 warnings/errors. App-local stamp identifies `b751f7c15` and `1.18.31-avalonia.dev`. |
| Initial `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | failed | 72 passed, 3 failed at permission-after-Once, Task summary projection, and runner Ready waits. |
| Exact three-test diagnostic selection through the same helper | passed | 3/3 unchanged in 12s; no widened timeouts, weakened assertions, or runtime repairs. |
| Full `Risk=RuntimeSidecar` confirmation through the same helper | passed | 75/75 unchanged in 2m1s; whole route 2m13.746s. Initial intermittent failures remain disclosed; their cause was not proven. |
| Diff whitespace, conflict, and current-doc consistency checks | passed | Both repositories inspected; no unrelated source or workflow replacements. |
| PowerShell workflow harness | blocked | Native `pwsh` is unavailable on PATH; no installation or Windows interop attempted. |

The three diagnostic test names are `CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor`, `CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination`, and `CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider` in `OpenCodeRuntimeSmokeTests`. Read-only consultation `review-10cb880b8d78` found no direct workflow-deletion regression and proposed monotonic test waits; that speculative repair was not adopted after focused and full unchanged passes. Documentation finishing used `review-43a6bb61a500`, then primary delta review. These are not new Windows, provider-quality, or release claims.

## Decisions for Review
- D1 (used): file-only removal, without replacement workflows, GitHub settings changes, Apps investigation, publication, or unrelated cleanup. Existing source pins track the workflow-only sidecar commit; version and runtime logic remain unchanged.
- Independent acceptance review: not run; bounded deletion and pin alignment did not change publication, filesystem, or runtime guard mechanisms. Primary reviewed both complete deltas. Human decisions: none.

## Done Ledger
- [x] Confirm 1 parent workflow and 26 local sidecar workflows; save this plan.
- [x] Remove workflows and update affected checks/docs.
- [x] Run local validation with the initial failures, skips, and PowerShell limit recorded above.
- [x] Commit sidecar `b751f7c15` on `remove-github-workflows` and parent source candidate `0a7ed655f` on `ai/remove-github-workflows`; final documentation is preserved by the commit containing this record.

## Manual Blocker And Bypass Ledger
- PowerShell-only proof: blocked by missing native `pwsh`; no bypass used. Linux validation and file-only cleanup are complete; no Windows proof is claimed.
- GitHub settings/Apps and Internet publication: not requested. The user's subsequent `push` authorizes guarded local `dev_local` closeout and contained task cleanup only. GitHub changes take effect only after the user publishes the removals to the relevant branches, including sidecar `main`; this is not a local implementation blocker.

## Next
The implementation handoff retained both local commits without publication or cleanup. The subsequently authorized local closeout uses the repository helpers, upstream authority first and parent `dev_local` second, followed by dual-containment cleanup. Internet publication remains operator-owned, upstream first and parent second; local closeout does not stop the jobs on GitHub.
