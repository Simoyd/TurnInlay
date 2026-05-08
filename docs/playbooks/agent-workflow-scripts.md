# Agent Workflow Scripts

Use these scripts for the repeatable Git workflow operations that agents otherwise perform by hand. They are intentionally conservative: a blocked output means stop, fix the named state, or report the blocker.

## Script Mode And Side-Effect Table

These scripts are never read-only investigation tools. They inspect and mutate Git/worktree/submodule state, run validation, or remove completed task worktrees according to the workflow in `AGENTS.md`.

| Script or route | Purpose | Allowed mode | Required working directory | Main side effects | Do not run when |
| --- | --- | --- | --- | --- | --- |
| `scripts/agent-start-task-worktree.ps1` | Create the thread's exclusive task worktree and branch from `origin/dev` | Write task start only | Protected root checkout, only when the thread has no assigned task worktree | Fetches remote refs, creates branch/worktree under `C:\Users\operator\source\repos\worktrees` | Read-only mode, existing assigned task worktree, dirty/root-unsafe state, or wrong parent path |
| `scripts/agent-commit-task.ps1` | Commit completed task work to the local task branch | Write task handoff | Assigned task worktree | Stages requested paths or all changes and creates a local commit | Read-only mode, protected root, `dev`/`main`, unresolved conflicts, unrelated changes, secrets, or missing validation review |
| `scripts/agent-opencode-submodule.ps1 -Action Init` | Initialize/verify `upstream/opencode` in the assigned task worktree | Upstream write task only | Assigned parent task worktree | Initializes or updates submodule working tree | Read-only mode, protected root upstream checkout, another agent's worktree, or non-upstream task without need |
| `scripts/agent-opencode-submodule.ps1 -Action PrepareBranch` | Prepare a task-scoped upstream branch before upstream source edits | Upstream write task only | Assigned parent task worktree with initialized submodule | Creates/checks upstream `avalonia/...` branch state | Read-only mode, unsafe submodule state, or missing upstream-source edit need |
| `scripts/agent-opencode-submodule.ps1 -Action PublishCurrent` | Publish safe upstream source branch for gitlink fetchability | Upstream source handoff only | Assigned parent task worktree with clean committed submodule branch | Pushes the upstream `avalonia/...` branch to `Simoyd/opencode` | Read-only mode, detached `HEAD`, dirty/uncommitted submodule state, wrong branch, or unsafe content |
| `scripts/agent-opencode-submodule.ps1 -Action VerifyGitlink` | Verify changed gitlink reachability before parent merge | Upstream parent handoff/merge | Assigned parent task worktree | Queries submodule remote reachability | Read-only mode; also not a substitute for sidecar artifact proof |
| `scripts/agent-merge-to-dev.ps1` | Full safe merge-to-`origin/dev` closeout | Authorized merge/push closeout only | Assigned task worktree while invoking protected-root script copy | Fetches, integrates `origin/dev`, validates unless skipped with evidence, pushes `HEAD:dev`, root-syncs if safe, cleans completed worktree | No explicit merge/push authorization, dirty worktree, missing commit, missing validation evidence, read-only mode, or task branch push request ambiguity |
| `scripts/agent-merge-to-dev-fastpath.ps1` | Strict prepared-branch merge closeout | Authorized fast-path closeout only | Prefer protected root working directory with `-TaskWorktree <path>` | Fast-forward pushes already-integrated branch, root-syncs if safe, cleans completed worktree | Branch not clean/current/integrated, validation did not run after integration, changed gitlink proof missing, or launched from a deletable task script copy |
| `scripts/agent-recover-merge-closeout.ps1` | Recover root sync/cleanup after a successful push | Interrupted merge-closeout recovery only | Protected root or other allowed checkout with explicit task path | Completes safe root sync/worktree cleanup after proving pushed commit | Push did not succeed, expected commit is unknown, task branch not reachable, or read-only mode |
| `scripts/dotnet-test-measured.ps1` | Measure `dotnet test` elapsed time | Write-mode validation only | Assigned task worktree | Runs tests and writes normal build/test outputs | Read-only mode or when the matching validation scope is not justified |

If a script reports `[agent-workflow:blocked]`, treat that as an authoritative workflow blocker. Do not continue manually around the guard unless you are fixing the named state inside the assigned task worktree and rerunning the script.

## Start A Write Task

Run from the protected root checkout only when the thread does not already have an assigned task worktree. The script blocks when launched from a task-worktree copy because one thread must not bootstrap a second sibling task worktree.

```powershell
scripts/agent-start-task-worktree.ps1 -TaskSlug workflow-tooling
```

Expected result:

```text
[agent-workflow:ok] Task worktree is ready.
[agent-workflow:summary] branch: ai/workflow-tooling
[agent-workflow:summary] worktree: C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-workflow-tooling
```

Then do all reads, edits, validation, docs updates, and commits from that task worktree.

## Commit A Task Branch

Commit explicit files:

```powershell
scripts/agent-commit-task.ps1 -Message "Add workflow automation scripts" -Paths @("scripts/agent-start-task-worktree.ps1", "docs/playbooks/agent-workflow-scripts.md")
```

If the index already contains staged changes, `-Paths` blocks by default so explicit path commits do not accidentally include unrelated staged content. Use `-IncludePreStaged` only after reviewing the pre-staged diff and confirming it belongs in the same commit.

Commit all task-worktree changes only after reviewing status/diff:

```powershell
scripts/agent-commit-task.ps1 -Message "Add workflow automation scripts" -All
```

The script refuses to run from the protected root checkout, refuses `dev`/`main` branches, refuses unresolved conflicts, refuses empty commits, and blocks staged secret-looking filenames such as `.env`, `credentials.*`, `secrets.*`, `*.pem`, `*.pfx`, and private key names.

The secret check is a guardrail, not a full content audit. Agents still own the normal diff review before committing.

Before committing, record validation honestly in the active plan or final response. You can pass a short note into the commit summary without implying the script ran validation:

```powershell
scripts/agent-commit-task.ps1 -Message "Add workflow automation scripts" -All -ValidationEvidence "Parser checks passed; docs-only validation pending final audit"
```

## Upstream OpenCode Work

Initialize and verify the submodule in the assigned parent task worktree:

```powershell
scripts/agent-opencode-submodule.ps1 -Action Init
```

Prepare a task-scoped upstream branch before upstream source edits:

```powershell
scripts/agent-opencode-submodule.ps1 -Action PrepareBranch -BranchName avalonia/my-runtime-seam
```

After editing, validating, and committing inside `upstream/opencode`, publish the upstream branch for parent gitlink fetchability:

```powershell
scripts/agent-opencode-submodule.ps1 -Action PublishCurrent
```

`PublishCurrent` refuses detached `HEAD` publication and does not run `git submodule update`, because updating during publication can reset a valid upstream source commit back to the parent-recorded gitlink. The submodule must already be initialized, clean, committed, and on the exact `avalonia/...` branch being published.

After publishing upstream source, leave `upstream/opencode` at the published commit, stage the parent gitlink plus parent docs/plan/code changes, and commit the parent OpenCodeAvalonia task branch. The upstream publication is not a complete handoff without the parent gitlink commit.

Before merging a parent branch with a changed gitlink to `origin/dev`, verify the parent gitlink is reachable:

```powershell
scripts/agent-opencode-submodule.ps1 -Action VerifyGitlink
```

This script does not build or prove the supported sidecar artifact. If parent runtime/control code depends on the upstream source change, run the supported current-RID sidecar validation path or capability-gate/fail-closed behavior separately and record that proof.

## Merge To `origin/dev`

After the task branch is committed and the user has authorized merge-to-dev or a bare `push it`, keep the current working directory in the assigned task worktree but invoke the protected-root script copy:

```powershell
& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-merge-to-dev.ps1"
```

Default validation is:

```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln --filter Speed!=Slow
```

Use a custom validation command only when the active plan justifies a narrower or stronger command:

```powershell
& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-merge-to-dev.ps1" -ValidationCommand "scripts/dotnet-test-measured.ps1" -ValidationArguments @("OpenCodeAvalonia.sln", "--filter", "Risk=RuntimeSidecar")
```

Use `-SkipValidation` only when validation already ran after the final integration point and pass the evidence explicitly:

```powershell
& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-merge-to-dev.ps1" -SkipValidation -PriorValidationEvidence "dotnet build and Risk=RuntimeSidecar passed after origin/dev integration"
```

Skipping validation without `-PriorValidationEvidence` is blocked.

When the branch is already prepared and the user wants a quick `push` closeout, run the fast path from the protected root working directory and pass the task worktree explicitly. Use the fast path instead of the full script only if all of these are true:

- the task worktree is clean
- `origin/dev` is already an ancestor of `HEAD`
- validation already ran after that final integration point
- any changed `upstream/opencode` gitlink has explicit `Proven` or `CapabilityGated` sidecar posture

```powershell
& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-merge-to-dev-fastpath.ps1" `
  -TaskWorktree "C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-example" `
  -PriorValidationEvidence "dotnet build and Speed!=Slow passed after origin/dev integration" `
  -ExpectedTaskCommit abc1234 `
  -ExpectedOriginDevCommit def5678
```

`-TaskWorktree` is optional for old task-worktree-launched usage, but preferred for Windows closeout because it lets the shell run from the protected root instead of the directory being deleted. `-ExpectedTaskCommit` and `-ExpectedOriginDevCommit` are optional but recommended when the agent has the values. If the remote moved, if `origin/dev` is not already contained in the task branch, if validation evidence is missing, or if the fast path was launched from the task worktree's own script copy, the fast path blocks before push and tells the agent to use the full merge script or re-integrate, revalidate, and rerun fast path from the protected-root script copy. The fast path never runs default validation and reports validation as caller-supplied evidence.

The default build plus fast suite is only the baseline. Before merge, apply `docs/playbooks/test-selection.md`: if touched code affects a tagged slow risk group, run the matching slow/risk validation before merge or use a custom validation command that covers it.

If the parent branch changed `upstream/opencode`, pass the runtime artifact posture explicitly:

```powershell
& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-merge-to-dev.ps1" -SidecarProofState Proven
```

Allowed values are `NotApplicable`, `Proven`, `CapabilityGated`, or `Blocked`. The script blocks `Blocked`, but agents still own deciding whether a changed gitlink is runtime-consuming and whether the proof is sufficient under the active plan.

The script performs this safe path:

1. Verify it is running from a clean task worktree under `C:\Users\operator\source\repos\worktrees`.
2. Fetch `origin` and integrate `origin/dev` if needed.
3. Verify changed `upstream/opencode` gitlinks are reachable from `https://github.com/Simoyd/opencode.git`.
4. Run validation unless explicitly skipped.
5. Push `HEAD:dev` without pushing the task branch.
6. Fast-forward the protected root checkout only when it is clean on local `dev`.
7. Align initialized root submodules to recorded gitlinks when needed.
8. Deinitialize task-worktree submodules, remove the completed task worktree, prune worktree metadata, and delete the local task branch when reachability is proven.

If the remote push already succeeded but root sync or cleanup was interrupted, do not rerun validation/push. Both merge scripts report a recovery command shape; use the recovery script with the task worktree, branch, and expected `origin/dev` commit:

```powershell
& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-recover-merge-closeout.ps1" -TaskWorktree "C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-example" -TaskBranch ai/example -ExpectedOriginDevCommit abc1234
```

Recovery also handles the Windows partial-cleanup state where the task directory still exists but is no longer a Git worktree. In that case it only removes the residual direct-child task directory after proving the local task branch is reachable from `origin/dev`.

## Blocked Output

When a script fails, copy the blocked output into the active plan or final response. The minimum useful report is:

- stage
- reason
- command and working directory when present
- task branch and task worktree
- parent commit or dirty state
- submodule branch/commit and remote when relevant
- whether validation, push, root sync, or cleanup was attempted
- next honest action

Do not continue manually past a failed guard unless you are fixing the named state in the assigned task worktree and then rerunning the script.

If `agent-merge-to-dev.ps1` blocks during `integrate-origin-dev`, the conflict-resolution policy in `AGENTS.md` still applies: investigate both `origin/dev` and the task branch with the required high-reasoning branch-intent review before resolving conflicts inside the task worktree.

## Final Reporting Cheat Sheet

Carry these fields from script output into status/final reporting:

- local handoff: task branch, task worktree, commit hash, remaining status, validation evidence, and manual blocker/bypass ledger state
- upstream submodule work: upstream branch, upstream commit, parent branch, parent commit, gitlink reachability, sidecar proof state, and validation evidence
- merge-to-dev closeout: final `origin/dev` commit, validation evidence, sidecar proof state, root-sync result, cleanup result, and whether the local task branch/worktree were removed
- blocked handoff: blocked stage, reason, command/working directory when present, branch/worktree, dirty state, push/root-sync/cleanup attempt state, next honest action, and whether any partial work is committed

When a script summary says a proof is not supplied, do not convert that into completion language. Either supply the missing evidence elsewhere in the same final response or report the work as incomplete/blocked.

## Limits

These scripts deliberately do not automate judgment-heavy work: conflict resolution, product decisions, manual accessibility proof, provider credentials, sidecar release publication, secret-content review, or validation repair.
