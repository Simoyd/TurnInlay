# Windows Submodule Worktree Cleanup

Date: 2026-04-28

WSL migration note, 2026-05-15: this decision is Windows-only cleanup guidance for historical/platform-specific task worktrees. It is not the default WSL workflow. Current WSL procedure uses `worktree-flow` plus OpenCodeAvalonia parameters in `AGENTS.md`.

## Decision
Completed task worktrees that contain initialized submodules, especially `upstream/opencode` with Bun `node_modules`, need an explicit Windows-safe cleanup sequence during authorized merge-to-`origin/dev` closeout.

This cleanup is allowed only after the remote `origin/dev` update succeeds, the task worktree has no uncommitted parent-repo changes, ignored/untracked artifacts have been classified, and the finalized task branch tip is reachable from `origin/dev`.

Agents must run task-worktree cleanup and Git operations against the task worktree path, not the protected root checkout. In particular, do not run a task-worktree cleanup `git submodule deinit` with the protected root checkout as the Git target, because it can disturb root submodule registration. Repo-local closeout scripts may coordinate cleanup safely only when they pass explicit task-worktree targets such as `git -C <task-worktree>` for task-worktree operations.

On Windows, if preflight shows initialized submodule dependency trees are likely to prevent normal `git worktree remove`, agents should classify ignored/untracked artifacts and follow the documented cleanup sequence. Agent-run raw recursive directory deletion is not an allowed fallback: resolved-path checks cannot bind a later path-based command to the same filesystem object. After all cleanup guards pass, however, one Git-managed `git worktree remove --force` retry has standing authorization when that exact registered task worktree had an initialized clean submodule. This does not authorize repeated force for a locked worktree or deletion of package caches, user-profile folders, sibling repos, or arbitrary external directories.

## Rationale
The repo's upstream submodule can contain deep `node_modules` trees after sidecar builds or upstream validation. Git and PowerShell cleanup paths can fail on Windows even when the branch is safely merged and no durable work remains in the worktree.

Without a written sequence, agents may run cleanup commands from the wrong checkout, partially deinitialize the protected root submodule, or report an avoidable blocker after the remote push has already succeeded.

## Rules
- Before cleanup, verify the completed task branch tip is reachable from `origin/dev`.
- Before cleanup, verify the task worktree has no uncommitted parent-repo changes.
- Before cleanup, classify ignored and untracked artifacts in the parent worktree and initialized submodules. Known disposable generated/dependency paths such as `bin/`, `obj/`, `artifacts/`, `TestResults/`, and `upstream/opencode/node_modules/` may be removed as part of completed-worktree cleanup; unknown ignored or untracked artifacts block deletion until reviewed.
- Before normal removal, record whether the task worktree had an initialized submodule, then deinitialize/remove only the documented in-task-worktree paths.
- If `upstream/opencode` is initialized inside the task worktree, inspect that exact submodule path for uncommitted tracked source changes before deinitialization or any operator-owned dependency-tree cleanup.
- Run task-worktree submodule cleanup with the task worktree as the Git target, for example `git -C <task-worktree> submodule deinit -f -- upstream/opencode`, not with the protected root checkout as the target.
- Repo-local scripts may orchestrate the sequence from an allowed checkout, but they must pass explicit task-worktree targets for task-worktree Git operations and must not infer or mutate the protected root checkout except for the documented post-cleanup root-status/submodule verification.
- Prefer normal `git worktree remove <task-worktree>` after submodule deinitialization.
- If normal removal fails, the task worktree remains registered, and it had an initialized clean submodule before deinitialization, retry once with `git worktree remove --force <task-worktree>`. The prior cleanliness, artifact classification, path/ownership, and `origin/dev` reachability guards are the standing authorization for this narrow Git-managed retry.
- If that single force retry fails, or the failed worktree did not have an initialized submodule, stop with the classified path and blocker. Do not repeat force to override a lock and do not recursively delete the dependency tree.
- If Git worktree metadata has already been removed but the physical task directory remains, prove the path is a direct child of the configured worktree parent, matches the simple `ai/<slug>` task branch name, is not the protected root, the task branch is reachable from `origin/dev`, and residual contents are absent or classified as known disposable artifacts; then stop with an operator-owned cleanup handoff instead of recursively deleting it from an agent helper.
- Before reporting that handoff, resolve the target, configured parent, and protected root through Windows handle-based final-path identity. Reject a reparse-point target, any target that is not a direct child of the resolved parent, and any resolved target equal to, inside, or containing the protected root. If the target is already absent, skip deletion and prune metadata.
- After successful normal/guarded-force cleanup, operator-owned cleanup, or an already-absent target, run `git worktree prune` or an equivalent worktree-list verification.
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
# If normal removal refuses the still-registered worktree solely after the guarded initialized-submodule path:
git worktree remove --force <task-worktree>
git worktree prune
git -C <protected-root> submodule status upstream/opencode
# Restore only when deinitialization disturbed protected-root registration:
git -C <protected-root> submodule update --init upstream/opencode
# Before branch deletion, prove the task path and registration are absent and the root is clean/aligned:
git worktree list --porcelain
git -C <protected-root> status --short
git -C <protected-root> submodule status upstream/opencode
git branch -d <task-branch>
```

If the single guarded Git force retry fails or leaves a physical residual directory, keep it and the local task branch in place and report the validated path plus blocker for explicit operator-owned cleanup. Agent helpers do not issue raw recursive deletion commands.

```powershell
# Operator-owned cleanup occurs outside the agent helper after reviewing the path and blocker.
git worktree prune
```
