# Windows Submodule Worktree Cleanup

Date: 2026-04-28

WSL migration note, 2026-05-15: this decision is Windows-only cleanup guidance for historical/platform-specific task worktrees. It is not the default WSL workflow. Current WSL procedure uses `worktree-flow` plus OpenCodeAvalonia parameters in `AGENTS.md`.

## Decision
Completed task worktrees that contain initialized submodules, especially `upstream/opencode` with Bun `node_modules`, need an explicit Windows-safe cleanup sequence during authorized merge-to-`origin/dev` closeout.

This cleanup is allowed only after the remote `origin/dev` update succeeds, the task worktree has no uncommitted parent-repo changes, ignored/untracked artifacts have been classified, and the finalized task branch tip is reachable from `origin/dev`.

Agents must run task-worktree cleanup and Git operations against the task worktree path, not the protected root checkout. In particular, do not run a task-worktree cleanup `git submodule deinit` with the protected root checkout as the Git target, because it can disturb root submodule registration. Repo-local closeout scripts may coordinate cleanup safely only when they pass explicit task-worktree targets such as `git -C <task-worktree>` for task-worktree operations.

On Windows, if preflight shows initialized submodule dependency trees are likely to prevent normal `git worktree remove`, agents should classify ignored/untracked artifacts and follow the documented cleanup sequence instead of intentionally running a removal step expected to fail. Long-path-safe removal for the completed task worktree path is allowed after Git metadata cleanup or after a genuine unexpected normal-removal failure only when unknown ignored/untracked artifacts have been reviewed or blocked. This remains inside the authorized task-worktree boundary; it does not authorize deleting package caches, user-profile folders, sibling repos, or arbitrary external directories.

## Rationale
The repo's upstream submodule can contain deep `node_modules` trees after sidecar builds or upstream validation. Git and PowerShell cleanup paths can fail on Windows even when the branch is safely merged and no durable work remains in the worktree.

Without a written sequence, agents may run cleanup commands from the wrong checkout, partially deinitialize the protected root submodule, or report an avoidable blocker after the remote push has already succeeded.

## Rules
- Before cleanup, verify the completed task branch tip is reachable from `origin/dev`.
- Before cleanup, verify the task worktree has no uncommitted parent-repo changes.
- Before cleanup, classify ignored and untracked artifacts in the parent worktree and initialized submodules. Known disposable generated/dependency paths such as `bin/`, `obj/`, `artifacts/`, `TestResults/`, and `upstream/opencode/node_modules/` may be removed as part of completed-worktree cleanup; unknown ignored or untracked artifacts block deletion until reviewed.
- Before normal removal, check whether initialized submodule dependency trees are present; when they are known cleanup blockers, deinitialize/remove only the documented in-task-worktree paths rather than using expected failure as control flow.
- If `upstream/opencode` is initialized inside the task worktree, inspect that exact submodule path for uncommitted tracked source changes before deleting dependency trees.
- Run task-worktree submodule cleanup with the task worktree as the Git target, for example `git -C <task-worktree> submodule deinit -f -- upstream/opencode`, not with the protected root checkout as the target.
- Repo-local scripts may orchestrate the sequence from an allowed checkout, but they must pass explicit task-worktree targets for task-worktree Git operations and must not infer or mutate the protected root checkout except for the documented post-cleanup root-status/submodule verification.
- Prefer normal `git worktree remove <task-worktree>` after submodule deinitialization.
- If Windows `node_modules` content blocks normal removal, first remove only classified known disposable dependency trees inside the completed task worktree, such as `<task-worktree>\upstream\opencode\node_modules`, using a long-path-safe Windows command when needed.
- If Git worktree metadata has already been removed but the physical task directory remains, remove only that completed task-worktree directory with a long-path-safe Windows path, such as `cmd /c rmdir /s /q "\\?\<task-worktree>"`, after proving the path is a direct child of the configured worktree parent, matches the simple `ai/<slug>` task branch name, is not the protected root, the task branch is reachable from `origin/dev`, and residual contents are absent or classified as known disposable artifacts.
- Immediately before any raw recursive directory fallback, resolve the target, configured parent, and protected root through Windows handle-based final-path identity. Reject a reparse-point target, any target that is not a direct child of the resolved parent, and any resolved target equal to, inside, or containing the protected root. If the target is already absent, skip raw deletion and prune metadata.
- After forced or fallback cleanup, run `git worktree prune` or an equivalent worktree-list verification.
- Delete the local task branch only after the task worktree is removed and the branch tip is confirmed reachable from `origin/dev`.
- After any cleanup command that may have affected submodule registration, verify the protected root checkout's `git status --short` and `git submodule status upstream/opencode`; if root submodule registration or checkout state was disturbed, restore recorded-gitlink alignment with `git submodule update --init upstream/opencode` from the protected root checkout.
- Do not use this policy to clean global package caches, user-profile folders, sibling repos, runtime sidecar caches, manually preserved artifact directories, or another agent's worktree.

## Suggested Windows Closeout Sequence
The following sequence is guidance, not a substitute for verifying current state:

```powershell
git -C <task-worktree> status --short
git -C <task-worktree> merge-base --is-ancestor HEAD origin/dev
git -C <task-worktree> submodule status upstream/opencode
git -C <task-worktree> submodule deinit -f -- upstream/opencode
git worktree remove <task-worktree>
git worktree prune
git branch -d <task-branch>
```

If normal removal fails because of leftover Windows `node_modules` or other classified known disposable generated/dependency paths, and only after branch reachability, task-worktree cleanliness, and artifact classification are proven, use a long-path-safe removal for the completed task worktree:

```powershell
cmd /c rmdir /s /q "\\?\<task-worktree>"
git worktree prune
```

Then verify the protected root checkout:

```powershell
git -C C:\Users\operator\source\repos\OpenCodeAvalonia status --short
git -C C:\Users\operator\source\repos\OpenCodeAvalonia submodule status upstream/opencode
```
