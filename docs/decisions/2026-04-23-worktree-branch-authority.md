# Worktree Branch Authority

Date: 2026-04-23

## Decision
Normal write work uses one assigned exclusive task worktree per agent thread, and that thread keeps using the same task worktree until the user asks to merge, end, or explicitly switch. Task worktrees for this repo must be created under `C:\Users\operator\source\repos\worktrees`.

If the user wants another independent workspace, they will open a new context. That new context creates its own task worktree from `dev`; it does not share, borrow, or reuse another thread's task worktree.

The worktree directory is only the execution sandbox. The task branch commit is the durable authority and the handoff surface.

Completed work must be committed to the task branch after validation. Agents should not ask for separate permission to commit routine completed work on the assigned task branch.

Task branches stay local by default. Agents must not push task branches to the server unless the user explicitly asks for that branch push.

## Rationale
Using one exclusive worktree per thread avoids fragmented state, accidental movement into another task's workspace, and confusion over which sandbox owns follow-up changes.

Using one canonical parent directory makes task sandboxes predictable for OpenCode permissions, operator cleanup, and cross-agent wayfinding while keeping the protected root checkout separate.

Treating the branch as the authority keeps durable work in Git instead of leaving it only in a local worktree directory.

## Rules
- Do not create a second task worktree in the same thread because scope changes, a follow-up request arrives, or documentation needs updating.
- Create task worktrees for this repo under `C:\Users\operator\source\repos\worktrees`.
- Do not share, borrow, or reuse another thread's task worktree for write work.
- Do not create a new independent workspace inside an existing thread; separate workspace ownership requires a separate user-created context with its own worktree.
- Continue all reads, edits, patches, shell commands, tests, docs updates, and commits inside the thread's assigned task worktree.
- Do not move into the root checkout or another agent's worktree to switch branches, edit, resolve conflicts, merge, commit, or advance the task.
- Commit completed work to the task branch after validation.
- Do not push task branches to the server by default.
- Ask before committing only if the commit would include secrets, unrelated user changes, unresolved conflicts, known failing validation that should block handoff, or files outside the assigned task scope.
- Merge work to `dev` only when the user explicitly asks.
