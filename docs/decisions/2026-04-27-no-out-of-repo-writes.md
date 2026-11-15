# No Out-Of-Repo Writes

Date: 2026-04-27

Supersession note, updated 2026-08-24: current WSL task worktrees for this environment live under `$HOME/source/repos/worktrees`. The Windows paths retained below are historical cleanup context, not current WSL workflow authority.

## Decision
Agents working in this repository must keep normal source mutations in the authorized checkout or assigned task worktree; thread changes do not themselves change task ownership.

The old user-permission override is removed. A user request, approval, or instruction is not sufficient authorization for this repo's agents to create, edit, delete, move, format, chmod, rename, or otherwise mutate files outside the allowed repo/worktree boundary.

Allowed targets are the assigned task and its authorized submodules, plus guarded allocation and lifecycle operations for that task's own worktrees under `$HOME/source/repos/worktrees`. The coordinator's standing same-prompt worker-cleanup authority is limited to terminal workers safely contained by its retained task; it does not cover unrelated workspaces or arbitrary external paths. See [worker consolidation](2026-11-15-worker-worktree-consolidation.md).

Protected-root ref advancement still requires explicit guarded `dev_local` closeout. Worker cleanup may perform the existing exact-gitlink submodule registration restoration required after deinit/removal, but must leave root refs and product files unchanged. The root is never used for normal feature/fix edits.

If requested work genuinely requires an out-of-repo mutation, the repo agent must stop, report `Blocked`, name the external path or resource when known, explain why it cannot perform the write, and provide a concise prompt that the user can give to a separate outside-repo agent or operator.

## Rationale
Out-of-repo writes hide state from Git, bypass the task-branch handoff model, and make completion claims unverifiable for future agents.

User-profile caches, sidecar caches, manually preserved artifact folders, sibling repos, global tool configuration, and arbitrary temp folders are not durable product artifacts for this repository. Treating them as mutable task scope creates hidden prerequisites and makes later cleanup unsafe.

Separating repo-bound agents from outside-repo operators keeps this repo's work auditable while still allowing the user to delegate machine-local maintenance through a separate context when needed.

## Rules
- Read `AGENTS.md` in full before substantive work and again after every compact, compaction, resume, or context loss.
- Do not create, edit, delete, move, format, chmod, rename, or otherwise mutate files outside the allowed repo/worktree boundary.
- Do not change user profiles, sibling repositories, arbitrary parent folders, global caches/config, external sidecar state, or another task's worktree. Only the documented guarded lifecycle route may remove this task's terminal worker allocations.
- Do not use user approval as an override for this policy.
- Do not perform best-effort external cleanup from this repo context.
- Exact external-path checks are allowed only when needed to verify a documented blocker, prove absence of a previously recorded external dependency, or avoid a write.
- If an out-of-repo mutation is needed, report it as blocked and provide a handoff prompt for a separate outside-repo agent or operator.

## Sidecar Cleanup Note
The previously documented external sidecar locations are no longer repo handoff locations or product artifacts:

- `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-sidecar-artifacts-1.14.24-avalonia.20260427.1`
- `C:\Users\operator\AppData\Local\OpenCodeAvalonia\runtime-sidecars`

On 2026-04-27, cleanup commands checked both exact paths and found them already absent. Future agents must not recreate, preserve, or delete sidecar caches outside the repo/worktree boundary from this repo context.
