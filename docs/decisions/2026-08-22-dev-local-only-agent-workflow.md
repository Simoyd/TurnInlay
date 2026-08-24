# Dev-Local Agent Integration And Remote-Mutation Boundary

Date: 2026-08-22
Status: Accepted; extended by the permanent local upstream authority on 2026-08-23

## Decision

Local `dev_local`, with no upstream, is the sole normal agent integration authority. Ordinary WSL task worktrees branch from its current local tip, retain local `ai/*` branches without upstreams, and close into the protected root only through a clean fast-forward after explicit closeout authority. True divergence is resolved as a real two-parent merge in the task branch before validation and local closeout.

The restriction is **no agent Internet mutation**, not no remote contact. Ordinary reads/fetches and exact guarded filesystem-`local` fetch/push remain available. Agents must not push or mutate Internet refs, tags, releases, or APIs, and no ordinary helper may invoke implicit publication. Restored PowerShell Internet publication/recovery routes are operator-owned only.

The permanent upstream integration authority is canonical bare `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git`. Its symbolic `HEAD` and sole ref select `refs/heads/dev_local`; it has no remotes, rejects deletes/non-fast-forwards, and is never a task worktree, allocation, lease, artifact, or cleanup target. Initialized root/task submodules retain exact GitHub `origin` for manual use and exact filesystem `local` for ordinary guarded fetch/push.

Task startup requires that authority, creates from parent `dev_local`, initializes the exact gitlink offline, and leaves the submodule detached. Changed upstream work uses a short hyphenated task branch under upstream naming rules. Closeout freezes upstream authority state, requires final upstream history to retain every outgoing gitlink, advances upstream first by containment/fast-forward or an exact ordered two-parent merge, then applies the same ancestry-preserving rules to the parent. An authenticated parent pending task/dev pair remains authoritative until parent containment and protected-root readiness succeed; a newer parent frontier replaces that pair as one config transaction before another ordered merge. Stale, missing, substituted, or uncontained history fails before unauthorized parent advancement.

Cleanup independently proves parent containment, protected-root readiness/alignment, upstream-authority containment of final/outgoing/initialized-HEAD/local-branch tips, operation-state absence, and artifact safety. It completely enumerates ignored/untracked entries so unknown content still blocks, then collapses recognized leaves to their nearest generated owner before expensive prevalidation and exact deletion. It removes only recognized task-generated artifacts and assigned task state; unknown content, nested Git metadata, tracked files, and arbitrary binaries outside admitted generated owners remain blockers. A symbolic link that is itself a recognized owner or appears in an owner’s ancestor chain blocks; a generated symlink strictly below a recognized owner is unlinked without traversal, and its external target remains untouched. After task-submodule deinitialization and every worktree-removal outcome, cleanup restores and verifies protected-root registration, exact-gitlink detached alignment, clean state, and exact GitHub `origin` plus filesystem `local` remotes before deleting task provenance or reporting success. It preserves the permanent authority and unrelated registrations and performs no ordinary global prune or configured-origin recoverability gate.

## Current Routes

- WSL agent path: `scripts/agent-start-task-worktree.sh`, native guarded commit, `scripts/agent-closeout-dev-local.sh`, and `scripts/agent-cleanup-task-worktree.sh`.
- Protected-root activation path: `scripts/agent-bootstrap-local-upstream.sh`, run once by the operator after local integration, never as task-worktree QA activation.
- Operator publication/recovery path: restored PowerShell helpers under `scripts/`, invoked only under separate explicit authority.
- Active implementation/QA ledger: `plans/2026-08-23-local-upstream-integration-authority-plan.md`.

This correction supersedes the broader local-only/no-contact candidate preserved historically by `plans/2026-08-22-dev-local-only-agent-workflow-policy-plan.md`.
