# Windows Submodule Worktree Cleanup Policy Plan

Date: 2026-04-28

## Problem
Authorized merge-to-`origin/dev` cleanup can stumble when the completed task worktree has an initialized `upstream/opencode` submodule with Bun `node_modules` content.

Observed failure pattern:
- The remote push and protected-root fast-forward can succeed.
- `git worktree remove <task-worktree>` can fail because the worktree contains initialized submodules.
- Running `git submodule deinit` from the protected root can disturb root submodule registration rather than only cleaning the task worktree.
- `git worktree remove --force` can remove Git worktree metadata while leaving the physical task-worktree directory behind.
- PowerShell `Remove-Item -Recurse -Force` can fail on Windows under `node_modules` because of long or concurrently disappearing paths.
- A long-path-safe Windows removal, such as `cmd /c rmdir /s /q "\\?\<task-worktree>"`, can remove the leftover task directory after branch reachability and cleanliness have been proven.

## Scope
- Add durable policy so future agents know the safe cleanup order before trying ad hoc commands.
- Keep the policy inside existing repo workflow boundaries: task-worktree cleanup is allowed only after authorized merge-to-`origin/dev`, branch reachability, and cleanliness checks.
- Explicitly warn not to deinitialize task-worktree submodules from the protected root checkout.

## Out Of Scope
- No scripts or automation in this slice.
- No changes to submodule source, sidecar artifacts, or runtime behavior.
- No cleanup of user-profile caches, global package caches, sibling repos, or arbitrary external folders.

## Policy Shape
- Add a decision record under `docs/decisions/`.
- Update `AGENTS.md` merge-closeout instructions.
- Update docs/plan indexes so the policy is discoverable.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Add durable cleanup decision | Completed | New `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` |
| Update `AGENTS.md` closeout policy | Completed | Merge-to-dev section includes submodule cleanup sequence and root-checkout warning |
| Update indexes | Completed | `docs/README.md` and `plans/README.md` route to the policy/plan |
| Validate docs diff | Completed | `git diff --check` passed with line-ending warnings only; status/diff summary reviewed |
| Commit local task branch | Pending | Local commit hash recorded in final response |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
