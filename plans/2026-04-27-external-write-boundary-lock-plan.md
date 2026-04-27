# External Write Boundary Lock Plan

Date: 2026-04-27

## Purpose
Lock the repo workflow so agents cannot mutate files outside this repo's authorized checkout or their assigned task worktree, even when the user asks or says they authorize it.

This pass also closes the old external sidecar cleanup record. The exact documented sidecar cache paths were checked for removal and were already absent.

## Requested Scope
- Remove the external official sidecar cache and the external custom sidecar cache if present.
- Update `AGENTS.md` with a firm no-out-of-repo-write rule that survives compaction and removes the old user-permission override.
- Require agents to report a real blocker when requested work needs an out-of-repo write.
- Require agents to provide a prompt for a separate outside-repo agent or operator instead of performing an out-of-repo mutation.
- Update durable docs so the sidecar paths no longer look like live handoff locations.
- Commit the repo policy/docs changes to the task branch.

## Done Ledger

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| complete | coordinating agent | task worktree | Create exclusive task worktree from latest `origin/dev` | `git rev-parse`, branch, status | none | writes are isolated from protected root |
| complete | coordinating agent | external sidecar paths | Check/delete the two exact documented sidecar paths | `Remove-Item` guarded by `Test-Path` reported both paths missing | none | neither exact path remains as a known live cleanup target |
| complete | coordinating agent | `AGENTS.md` | Lock full reread-after-compact and no-out-of-repo-write policy with no user override | diff review | none | future agents have explicit refusal and handoff instructions |
| complete | coordinating agent | docs/decisions | Add durable decision record for the write boundary | diff review | none | policy has a stable decision reference |
| complete | coordinating agent | current-state/repo-map/cleanup plan/playbook | Reconcile docs with deleted/absent sidecar paths and dispatch prompt rules | diff review | none | fresh-start docs no longer present those paths as pending required caches |
| complete | coordinating agent | task branch | Commit repo docs/policy changes | post-commit git status/log recorded in final response | none | task branch commit is the handoff surface |

## Validation
- This is workflow/documentation work plus guarded external cleanup checks.
- No code build is required because no product code changed.
- Required validation is diff review, exact external-path cleanup command output, git status, and post-commit log/status.
