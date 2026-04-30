# Fastpath Root Launch Plan

Date: 2026-04-30

## Scope
- Fix the remaining Windows cleanup lock by allowing fast-path closeout to run from the protected root process location while targeting an explicit task worktree.
- Keep the prior script-location guard, residual recovery hardening, and prepared-branch fast-path gates intact.
- Do not use subagents for this narrow emergency tooling fix per user request.

## Assumptions And Unknowns
- The recurring cleanup lock is likely held by launching the shell from inside the task worktree directory, not only by executing the task-copy script file.
- Running the protected-root script copy from the protected root working directory while passing `-TaskWorktree` should avoid holding the completed worktree as the process current directory.
- The next real `push` of this task will be the success-path proof for root-launched deletion.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `ai/fastpath-root-launch` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fastpath-root-launch` |
| Add explicit task worktree targeting | Complete | `scripts/agent-merge-to-dev-fastpath.ps1` accepts `-TaskWorktree` and validates that path with existing task-worktree guards |
| Update docs for root-launched fastpath | Complete | Workflow docs, decision/current-state docs, AGENTS, and plan index updated |
| Validate parser and guards | Complete | Parser, `git diff --check`, task-copy script-location guard, and root-working-directory `-TaskWorktree` context smoke passed; protected-root success-path proof is deferred to this task's actual push because root does not contain the new script until integration |
| Commit local task branch | Complete | Implementation commit `01695745756e`; ledger follow-up commit pending |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Parse `scripts/agent-merge-to-dev-fastpath.ps1`.
- From the protected root working directory, invoke the root fastpath script with `-TaskWorktree` and no validation evidence; verify it blocks at `validation-evidence` before push/root-sync/cleanup.
- From the task worktree working directory, invoke the task-copy fastpath script and verify it still blocks at `script-location` before push.
- Run `git diff --check`.

## Validation Results
- PowerShell parser check passed for `scripts/agent-merge-to-dev-fastpath.ps1`.
- `git diff --check` passed; Git emitted line-ending normalization warnings only.
- Task-copy script-location guard passed from the task worktree: it blocked before push/root-sync/cleanup.
- Root-working-directory plus task-copy script with `-TaskWorktree` also blocked at `script-location`, proving explicit task-worktree targeting resolves context while still refusing a script file under the directory being deleted.
- Protected-root script-copy success-path proof is deferred to this task's actual merge closeout, because the protected root cannot contain this branch's updated script until after integration.
