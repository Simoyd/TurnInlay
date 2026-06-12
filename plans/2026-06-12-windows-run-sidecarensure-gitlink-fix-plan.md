# Windows run-windows SidecarEnsure Expected Commit Fix Plan

## Status

- Phase: implementation-applied; focused non-UI validation passed.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-samplehost-skill-handoff`.
- Branch: `ai/samplehost-skill-handoff`.
- Scope: fix the `run-windows.cmd` build-time SidecarEnsure exit code 1 without launching the UI.

## Root Cause

- The failing MSBuild target was `PackageOpenCodeManagedWslSidecar` in `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`.
- The task branch's parent submodule gitlink for `upstream/opencode` is intentionally `45d95016ce5b96c172b43a531d32415015ba94dd` after the markdown parser cache fix, while the runtime and SidecarEnsure selected sidecar identity still expected stale upstream commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f`.
- In `--managed-wsl-package-only` mode, SidecarEnsure reads `HEAD:upstream/opencode` before using any explicit or default managed WSL package source. The mismatched gitlink fails closed as a provenance error and exits 1, which MSBuild reports as `MSB3073` on the package target.
- The UNC `CMD.EXE` warning and temporary `Z:` mapping are part of the launcher route, but the focused source evidence shows the current blocker was stale selected-sidecar provenance, not a command-line quoting or UI launch issue.

## Implementation

- Keep the task branch's `upstream/opencode` submodule checkout/gitlink at the parser-fix commit `45d95016ce5b96c172b43a531d32415015ba94dd`.
- Update `OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit`, SidecarEnsure's `ExpectedForkSourceCommit`, and current sidecar truth docs to the same parser-fix commit.
- Do not change SidecarEnsure path handling or launcher scripts unless validation reveals a separate current blocker.

## Validation Plan

- Focused pre-fix proof: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" -m:1` should fail with the stale gitlink.
- Focused post-fix proof: rerun the same test after updating expected commit constants and expect pass.
- Non-GUI MSBuild target proof: build the Zellij SampleHost project with dev sidecar ensure disabled and managed WSL package staging enabled through an explicit raw Linux source path, avoiding Windows launcher/UI execution.
- `run-windows.cmd` itself remains manual/operator-owned because it launches the SampleHost UI after build.

## Validation Results

- [failed / expected pre-fix] `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" -m:1` failed before the gitlink fix with `ExpectedForkSourceCommit '1db1083e6f2e7a48bdd62697539ea5f1ce72a38f'` versus parent `HEAD:upstream/opencode` gitlink `45d95016ce5b96c172b43a531d32415015ba94dd`.
- [passed] Focused guard test after updating selected expected commit to `45d95016ce5b96c172b43a531d32415015ba94dd`: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" -m:1` passed with 1/1 tests.
- [not run] Non-GUI MSBuild package-target validation. The focused guard test covers the stale expected-commit failure that caused `SidecarEnsure` to exit 1; the Windows `run-windows.cmd` route itself remains manual because it launches the SampleHost UI after build.
- [passed] `git diff --check` completed with no whitespace errors.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Windows `run-windows.cmd` end-to-end proof | Blocked / manual | Agent is not authorized to run the UI launcher. Operator must rerun from Windows PowerShell to prove the real UNC/`Z:` route. |
| Managed WSL auto-build proof without explicit package source | Blocked / manual | Requires Windows `wsl.exe`, installed Ubuntu WSL/Bun prerequisites, and the Windows launcher environment. |
| Current-RID custom sidecar artifact proof | Not run | This fix only corrects selected gitlink provenance; it does not rebuild or validate a current-RID custom sidecar artifact. |
| Post-fix SidecarEnsure/MSBuild proof | Partially passed / manual remainder | Focused non-UI guard test passed. End-to-end Windows launcher proof remains manual because `run-windows.cmd` launches the SampleHost UI after build. |

## Done Ledger

- [x] Read task-worktree `AGENTS.md` and loaded `worktree-flow`.
- [x] Verified assigned worktree, branch, and starting clean status.
- [x] Inspected `run-windows.cmd`, Zellij SampleHost package target, SidecarEnsure provenance checks, and current gitlink/constants/docs.
- [x] Proved the stale selected expected commit with the focused guard test before the fix.
- [x] Restored `upstream/opencode` to selected parser-fix commit `45d95016ce5b96c172b43a531d32415015ba94dd`.
- [x] Updated selected expected commit constants/docs to the parser-fix commit.
- [x] Ran `git diff --check`.
- [x] Report manual Windows launcher proof as blocked/not run.
- [x] Reran focused guard validation; `SidecarGitlinkMatchesResolverExpectedCommit` passed.
- [ ] Operator reruns Windows `run-windows.cmd` for end-to-end build/launch proof.
