# Fastpath Cleanup Hardening Plan

Date: 2026-04-30

## Scope
- Harden fast merge closeout after the first real use exposed a cleanup edge case.
- Prevent `agent-merge-to-dev-fastpath.ps1` from pushing when it is executing from the task worktree copy that it will later remove.
- Teach merge closeout recovery to remove a completed task directory that remains after Git worktree metadata has already been removed, but only with strict path and branch-reachability proof.

## Read-Only Review Lanes
- Lane 1 found the remote push path succeeded and the remaining problem was cleanup/recovery: the recovery script handled absent paths and Git worktrees, but not a residual non-Git directory.
- Lane 2 recommended protected-root script invocation for closeout, a pre-push `script-location` guard, and direct-child residual recovery with branch reachability proof.

## Assumptions And Unknowns
- Future fastpath use should invoke the protected-root script copy while the current working directory remains the task worktree.
- Recovery can safely delete a residual non-Git directory only when it is the expected direct child path for a simple `ai/<slug>` branch and that branch is reachable from `origin/dev`.
- The full success path will be proven during the next real merge closeout; this work can smoke-test guards without pushing.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Run required read-only workflow review lanes | Complete | Two `investigate` lanes reviewed root cause and hardening design |
| Create task worktree | Complete | `ai/fastpath-cleanup-hardening` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fastpath-cleanup-hardening` |
| Add fastpath script-location guard | Complete | `scripts/agent-merge-to-dev-fastpath.ps1` blocks before push when `$PSCommandPath` is under the task root |
| Add residual non-Git recovery | Complete | `scripts/agent-recover-merge-closeout.ps1` handles direct-child residual task directories after branch reachability proof |
| Update workflow docs | Complete | Closeout invocation and residual recovery docs updated |
| Validate parser, guards, and whitespace | Complete | Parser, `git diff --check`, task-copy script-location guard, and recovery parent-path guard passed; protected-root no-evidence guard was already covered by the prior fastpath plan and will be exercised by the next real root-copy closeout after merge |
| Commit local task branch | Complete | Implementation commit `53d05636387b`; validation-results follow-up commit `082b9873a8e1` |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Parse `scripts/agent-merge-to-dev-fastpath.ps1` and `scripts/agent-recover-merge-closeout.ps1` with the PowerShell parser.
- Run the task-worktree script copy and verify it blocks at `script-location` before push.
- Run the protected-root script copy from the task worktree without validation evidence and verify it blocks at `validation-evidence` before push/root-sync/cleanup.
- Run recovery with the configured worktree parent path as `-TaskWorktree` and verify path-shape blocking.
- Run `git diff --check`.

## Validation Results
- PowerShell parser checks passed for `scripts/agent-merge-to-dev-fastpath.ps1` and `scripts/agent-recover-merge-closeout.ps1`.
- `git diff --check` passed; Git emitted line-ending normalization warnings only.
- Task-copy fastpath smoke passed: invoking `scripts/agent-merge-to-dev-fastpath.ps1` from inside the task worktree blocked at `script-location` with `pushAttempted: no`, `rootSyncAttempted: no`, and `cleanupAttempted: no`.
- Recovery path-shape smoke passed: passing the worktree parent itself as `-TaskWorktree` blocked at `recovery-path` before cleanup.
- Protected-root no-evidence fastpath smoke was not rerun against the new script before merge because the protected-root script copy cannot contain this task branch until after the branch is integrated. The same validation-evidence guard was already covered in `plans/2026-04-30-fast-merge-closeout-plan.md`; this hardening adds an earlier task-copy `script-location` guard and leaves the validation-evidence guard unchanged for protected-root invocation.
