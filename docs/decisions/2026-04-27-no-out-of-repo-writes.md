# No Out-Of-Repo Writes

Date: 2026-04-27

Supersession note, 2026-05-15: current WSL task worktrees for this environment live under `/home/operator/source/repos/worktrees`. The Windows paths retained below are historical cleanup context, not current WSL workflow authority.

## Decision
Agents working in this repository must not mutate files outside this repository's authorized checkout or the current thread's assigned task worktree.

The old user-permission override is removed. A user request, approval, or instruction is not sufficient authorization for this repo's agents to create, edit, delete, move, format, chmod, rename, or otherwise mutate files outside the allowed repo/worktree boundary.

Allowed mutation targets are limited to this repository's authorized checkout, the current thread's assigned task worktree, and submodule checkouts under that assigned worktree when the upstream-update workflow explicitly applies. Creating, using, and removing the current thread's assigned Git worktree under `/home/operator/source/repos/worktrees` remains allowed because that directory is the repo's WSL task-worktree boundary.

The protected root checkout may only be mutated by the guarded local `dev_local` closeout route after explicit authority, validation, and ancestor-safe containment proof. It must not be used for normal feature or fix edits.

If requested work genuinely requires an out-of-repo mutation, the repo agent must stop, report `Blocked`, name the external path or resource when known, explain why it cannot perform the write, and provide a concise prompt that the user can give to a separate outside-repo agent or operator.

## Rationale
Out-of-repo writes hide state from Git, bypass the task-branch handoff model, and make completion claims unverifiable for future agents.

User-profile caches, sidecar caches, manually preserved artifact folders, sibling repos, global tool configuration, and arbitrary temp folders are not durable product artifacts for this repository. Treating them as mutable task scope creates hidden prerequisites and makes later cleanup unsafe.

Separating repo-bound agents from outside-repo operators keeps this repo's work auditable while still allowing the user to delegate machine-local maintenance through a separate context when needed.

## Rules
- Read `AGENTS.md` in full before substantive work and again after every compact, compaction, resume, or context loss.
- Do not create, edit, delete, move, format, chmod, rename, or otherwise mutate files outside the allowed repo/worktree boundary.
- Do not change files in user profile folders, sibling repositories, arbitrary parent folders, package caches, global tool caches, global Git config, temp handoff folders, manually preserved sidecar folders, runtime sidecar caches, or another agent's worktree.
- Do not use user approval as an override for this policy.
- Do not perform best-effort external cleanup from this repo context.
- Exact external-path checks are allowed only when needed to verify a documented blocker, prove absence of a previously recorded external dependency, or avoid a write.
- If an out-of-repo mutation is needed, report it as blocked and provide a handoff prompt for a separate outside-repo agent or operator.

## Sidecar Cleanup Note
The previously documented external sidecar locations are no longer repo handoff locations or product artifacts:

- `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-sidecar-artifacts-1.14.24-avalonia.20260427.1`
- `C:\Users\operator\AppData\Local\OpenCodeAvalonia\runtime-sidecars`

On 2026-04-27, cleanup commands checked both exact paths and found them already absent. Future agents must not recreate, preserve, or delete sidecar caches outside the repo/worktree boundary from this repo context.
