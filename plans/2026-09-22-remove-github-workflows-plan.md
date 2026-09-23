# Remove GitHub workflows

Status: Implementation-ready draft (unversioned). Plan only; implementation not started.
Workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-remove-github-workflows`, branch `ai/remove-github-workflows`; parent baseline `696bf3331`, sidecar baseline `37e427b6`.

## Plan
1. Delete every workflow YAML file in the parent and `upstream/opencode` `.github/workflows/` directories.
2. Remove the CI-presence assertions in `tests/WorkflowScripts.Tests.ps1:134–135` and `tests/AgentLocalWorkflow.Tests.sh:2430–2432`; update current CI documentation and plan routing. Keep local build/test tools, sidecar `.github/TEAM_MEMBERS`, and other non-workflow files.
3. Commit the sidecar deletion locally on a short hyphenated branch; record its gitlink and align the existing source-commit pins in Runtime's `OpenCodeRuntimeSidecarResolver.cs` and SidecarEnsure's `Program.cs` in a parent candidate. Validate, then create the final local parent handoff commit. No runtime redesign.

## Validation
First verify both workflow directories contain no workflow YAML. Run `git diff --check` in both repositories and the affected local workflow harnesses (PowerShell only with already-installed native `pwsh`). After recording the new gitlink/pins, run `bash scripts/run-fast-tests.sh` and `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`. Never dispatch GitHub jobs or launch Windows tools. These checks are **not run** during planning.

## Decisions for Review
- D1 (planned): file-only removal, without replacement workflows, GitHub settings changes, Apps investigation, publication, or unrelated cleanup. User explicitly chose this scope.
- Review: not run - ordinary planning mode. Human decisions: none.

## Done Ledger
- [x] Confirm 1 parent workflow and 26 local sidecar workflows; save this plan.
- [ ] Remove workflows and update affected checks/docs.
- [ ] Validate and create local handoff commits.

## Manual Blocker And Bypass Ledger
- Blockers/bypasses: none identified. GitHub changes take effect only after the user publishes the removals to the relevant branches, including sidecar `main`; this is not a local implementation blocker.

## Next
`build`: implement these three steps in this retained task worktree after the user's implementation prompt.
