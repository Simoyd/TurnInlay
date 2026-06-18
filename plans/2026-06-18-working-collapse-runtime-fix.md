# Working Collapse Runtime Fix Plan

## Status

- Phase: ready for local task-branch handoff commit.
- Worktree: `/home/operator/source/repos/worktrees/recover-working-collapse-review`.
- Branch: `ai/recover-working-collapse-review`.
- Goal: minimally repair runtime work-boundary reconciliation for restored `ExistingSessionId` sessions whose initial `/turns` import was empty or missed, without adding active-streaming `/turns` fanout.

## Done Ledger

- [x] Verified assigned worktree, branch, and clean starting status.
- [x] Reviewed the copied root-cause plan and current runtime/test areas.
- [x] Added bounded stable work-boundary repair scheduling for completed transcript turns missing boundaries.
- [x] Added focused restored-session regression coverage for multiple post-restart completed turns.
- [x] Run targeted runtime tests, full fast suite, RuntimePolling risk tests, `git diff --check`, and conflict-marker scan.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Interactive SampleHost validation | Not run | Out of scope; UI launch is not authorized. |
| Live sidecar/user repro | Not run | Scope is focused runtime regression with fake server. |
| Push/merge/cleanup | Not authorized | Current handoff scope is local task-branch commit only. |
