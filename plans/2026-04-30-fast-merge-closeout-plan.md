# Fast Merge Closeout Plan

Date: 2026-04-30

## Scope
- Add a seconds-oriented merge-to-`origin/dev` fast path for already committed, already integrated, already validated task branches.
- Keep `scripts/agent-merge-to-dev.ps1` as the full safe path for validation, automatic `origin/dev` integration, and conflict-producing states.
- Make fast path fail closed with resume guidance instead of silently rerunning expensive validation or attempting repair.

## Read-Only Review Lanes
- Lane 1 analyzed the observed slow push: default full build plus fast tests dominated runtime; cleanup was a separate post-push Windows file-lock blocker after `origin/dev` was already updated.
- Lane 2 recommended a separate `scripts/agent-merge-to-dev-fastpath.ps1` with mandatory prior-validation evidence, ancestor gates, optional expected commit guards, root sync, cleanup, and recovery-oriented blocked output.

## Assumptions And Unknowns
- A caller-supplied validation claim is acceptable only when the branch is already clean and `origin/dev` is already an ancestor of `HEAD`; otherwise the full merge script remains required.
- The fast path should not infer that validation is fresh. It prints the evidence as caller-supplied and blocks without evidence.
- The fast path can coordinate root sync and completed-worktree cleanup from the protected root after push, matching the existing merge workflow boundaries.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Run required read-only workflow review lanes | Complete | Two `investigate` lanes returned root-cause and fast-path design findings before implementation |
| Create task worktree | Complete | `ai/fast-merge-closeout` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fast-merge-closeout` |
| Add fast-path script | Complete | `scripts/agent-merge-to-dev-fastpath.ps1` |
| Keep full merge script as default safe path | Complete | Docs describe fast path as strict prepared-branch closeout only |
| Update workflow authority docs | Complete | `AGENTS.md`, workflow decision, workflow playbook, Codex workflow, repo map, and plan index updated |
| Validate script syntax and fail-closed evidence guard | Complete | Parser, `git diff --check`, and no-evidence guard smoke test passed |
| Commit local task branch | Complete | Implementation commit `4015157d0e94`; validation-results follow-up commit `ac8e06a6c478` |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Parse `scripts/agent-merge-to-dev-fastpath.ps1` with PowerShell parser.
- Run the script from the task worktree without `-PriorValidationEvidence` and verify it blocks before push/root-sync/cleanup.
- Run `git diff --check`.

## Validation Results
- PowerShell parser check for `scripts/agent-merge-to-dev-fastpath.ps1` passed after fixing PowerShell quote escaping in resume strings.
- `git diff --check` passed; Git emitted line-ending normalization warnings only.
- No-evidence guard smoke test passed from a clean task worktree. It blocked at `validation-evidence`, reported `pushAttempted: no`, `pushSucceeded: no`, `rootSyncAttempted: no`, `cleanupAttempted: no`, the task branch/worktree, and the resume instruction to pass `-PriorValidationEvidence` or use the full merge script.
