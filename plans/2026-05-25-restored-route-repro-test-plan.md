# Restored Route Repro Test Plan

Date: 2026-05-25  
Status: reproducer added and targeted validation failed as expected; no production/runtime/sample behavior changes made.  
Task branch: `ai/restored-route-repro-test`  
Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-restored-route-repro-test`

## Scope

Add one automated runtime test for restored `ExistingSessionId` startup where `/session/{id}` and `/session/{id}/message` succeed with prior conversation content, while optional `/session/{id}/turns` returns HTTP 500.

Do not fix production/runtime/sample behavior. Only test code and minimal fake-server knobs/helpers may change.

## Done Ledger

- [x] Read `AGENTS.md` in full from the protected root.
- [x] Loaded and followed the `worktree-flow` skill for assigned worktree handling.
- [x] Verified assigned worktree path, branch, and clean starting status.
- [x] Located existing runtime session tests and fake-server route helpers.
- [x] Add the focused restored-session reproducer test.
- [x] Add only minimal fake-server support for returning HTTP 500 from the turns route, if required.
- [x] Run the narrowest targeted test command for the new test.
- [x] Inspect final git status and diff before reporting.

## Manual Blocker And Bypass Ledger

- No manual blockers identified at plan creation.
- Live sidecar/provider proof is intentionally out of scope; this task uses the existing runtime fake server as a focused reproducer.
- Production/runtime/sample fixes are explicitly out of scope even if the new test fails.
- Targeted validation failed in the new test because the restored session surfaced `LastError = "OpenCode request failed with status 500: turns transient failure"` for the optional turns route.
