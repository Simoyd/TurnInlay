# Dev-Local-Only Agent Workflow

Date: 2026-08-22

## Decision

`dev_local` is the sole OpenCodeAvalonia agent integration branch. It remains local, has no upstream, and is checked out in the protected root. Every agent task branch and worktree starts from the current local `dev_local` tip.

Agents never contact or mutate a Git remote or repository API. This prohibition includes fetch, pull, push, clone, `ls-remote`, remote update/prune, submodule acquisition from a URL, remote CI dispatch, and indirect package/build acquisition of repository content. A bare `push it` means validated local closeout into `dev_local`; it never authorizes `git push`.

Repository `opencode.json` denies shell, LSP, and web retrieval. An explicitly configured deny-only guard under `tools/OpenCodeAvalonia.OpenCodePolicy` enforces the same tool denial outside `.opencode` auto-discovery so per-agent permission overrides cannot reopen those routes. The guard exposes no custom tool, so restarted OpenCode sessions cannot run repository commands. `scripts/agent-local-exec.sh` remains a loopback-only wrapper for separately authorized native/operator proof and is not exposed by project permissions. No global OpenCode or host configuration is modified.

## Local Integration

1. Create `ai/<slug>` and its worktree from the exact local `dev_local` SHA while holding the repository-local no-wait integration lock.
2. Implement, validate, and commit in the task worktree.
3. If `dev_local` advanced and histories diverged, merge current local `dev_local` into the task branch with a real two-parent `--no-ff` merge, resolve there, and revalidate.
4. From the protected root, after cleanliness, branch, ancestry, expected-tip, and validation checks pass, fast-forward with `git merge --ff-only <task-tip>`. This one operation advances both the checked-out root and `dev_local`.
5. Cleanup requires exact local `dev_local` containment, an exact registered worktree/branch binding, clean task state, and no unclassified ignored artifacts. Initialized-submodule worktrees remain retained until canonical local object retention is proven.

The integration lock has no timeout, retry, or automatic stale-lock reclamation. Contention or an abandoned lock blocks for operator inspection rather than risking concurrent root mutation.

A task that changes the upstream gitlink may create local upstream and parent commits and validate in its retained task worktree. It must not integrate into `dev_local` or be cleaned up until a canonical local object/ref owner can prove the selected commit survives cleanup and protected-root alignment works with `--no-fetch`.

## Supersedes

This decision supersedes remote integration/publication instructions in:

- `2026-04-23-remote-dev-and-root-fast-forward.md`
- `2026-04-23-worktree-branch-authority.md`
- `2026-04-24-upstream-opencode-update-workspace-policy.md`
- `2026-04-28-upstream-submodule-task-branch-publication.md`
- `2026-04-28-agent-workflow-scripts.md`
- `2026-05-08-preflight-first-agent-workflow.md`

Those records remain historical rationale only. Current operational authority is this decision plus `AGENTS.md` and `docs/playbooks/agent-workflow-scripts.md`.
