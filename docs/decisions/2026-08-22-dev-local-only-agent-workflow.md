# Dev-Local Agent Integration And Remote-Mutation Boundary

Date: 2026-08-22
Status: Accepted correction

## Decision

Local `dev_local`, with no upstream, is the sole normal agent integration authority. Ordinary WSL task worktrees branch from its current local tip, retain local `ai/*` branches without upstreams, and close into the protected root only through a clean fast-forward after explicit closeout authority. True divergence is resolved as a real two-parent merge in the task branch before validation and local closeout.

The restriction is **no agent remote mutation**, not no remote contact. Ordinary reads, fetches, dependency acquisition, web research, Bash, native `csharp-ls`, and the .NET LSP broker remain available. Agents must not push or mutate remote refs, tags, releases, or APIs, and no ordinary helper may invoke implicit publication. The restored PowerShell publication/recovery routes are operator-owned capability only.

Local closeout compares `upstream/opencode` only at base `dev_local` and final task tip. Intermediate change-then-restore history is accepted. A final changed gitlink does not block local implementation or commits, but it blocks ordinary local integration and cleanup until an operator supplies publication/durability handling.

Cleanup requires exact worktree/branch registration, tracked cleanliness, operation/conflict absence in both the parent and initialized submodule, local `dev_local` containment, exact branch-scoped allocation-base provenance, and complete artifact classification. The normal WSL cleanup route independently compares the final task gitlink with that allocation base before deleting Live Smoke/artifacts, deinitializing a submodule, removing/pruning a worktree, or deleting branch/provenance state; containment reached through another local route cannot bypass the durability gate. Known disposable output categories may be removed with the worktree; unknown content, nested Git metadata, and links/reparse points in cleanup targets block. A clean initialized submodule may be deinitialized only after a fresh read-only fetch into the workflow proof namespace shows every local branch tip recoverable. Live Smoke cleanup rejects a linked/reparse target or descendant, and one eligible Git-managed force-removal attempt remains. Operator PowerShell recovery treats an absent path as complete only when guarded Git-managed removal already removed registration; absent-but-registered state blocks without pruning so admin operation provenance remains intact. Cleanup assumes no hostile concurrent filesystem replacement between checks and path-based deletion; object-bound/attested deletion hardening is excluded rather than claimed.

## Current Routes

- WSL agent path: `scripts/agent-start-task-worktree.sh`, native guarded commit, `scripts/agent-closeout-dev-local.sh`, and `scripts/agent-cleanup-task-worktree.sh`.
- Operator publication/recovery path: restored PowerShell helpers under `scripts/`, invoked only under separate explicit authority.
- Active implementation ledger: `plans/2026-08-22-dev-local-workflow-scope-correction-plan.md`.

This correction supersedes the broader local-only/no-contact candidate preserved historically by `plans/2026-08-22-dev-local-only-agent-workflow-policy-plan.md`.
