# Codex Workflow Quick Reference

`AGENTS.md` is the canonical repo operating contract. This playbook is a derivative quick reference for Codex-style agents and must not override `AGENTS.md`, current decision records, `docs/architecture/current-state.md`, or `plans/README.md`.

For reusable protected-root, task-worktree, task-branch, merge-to-integration, cleanup, and handoff procedure, load and follow the `worktree-flow` skill. Use `AGENTS.md` for OpenCodeAvalonia-specific WSL paths, integration ref, validation commands, and product boundaries.

For helper-script caveats and recovery notes, use `docs/playbooks/agent-workflow-scripts.md`. For test selection, use `docs/playbooks/test-selection.md`. For docs-only validation, use `docs/playbooks/docs-maintenance.md`.

## Mode Decision

| Mode | Allowed | Forbidden |
| --- | --- | --- |
| Read-only investigation/review | File inspection and read-only Git status/diff style checks from an authorized checkout | Fetch, build, test, restore, submodule init, sidecar setup, worktree creation, docs edits, plan writes, staging, commit, push, merge, cleanup |
| Normal write task | Use this thread's assigned WSL task worktree under `/home/operator/source/repos/worktrees`; current OpenCode shell/LSP execution is blocked after restart | Editing protected root, sharing another task worktree, writing outside repo/worktree, pushing task branch by default, bypassing project permissions |
| Upstream OpenCode write task | Use already-local upstream objects, make local upstream/parent commits, validate offline, and retain the worktree | Fetch/init from URL, publication, or changed-gitlink closeout/cleanup |
| Local closeout | After validation, fast-forward the protected root's local `dev_local` through the guarded helper | Any remote operation, force/ref update, protected-root conflict resolution, or changed-gitlink closeout |

## Repo Parameters

| Item | Value |
| --- | --- |
| Protected root | `/home/operator/source/repos/OpenCodeAvalonia` |
| Task worktree parent | `/home/operator/source/repos/worktrees` |
| Integration ref | local `dev_local` with no upstream |
| Task branch names | `ai/<slug>` |

The old Windows checkout and `/mnt/c/...` view are not supported active dev workspaces for this environment.

## First Steps For Write Work

1. Read `AGENTS.md` in full and reread it after every compact, compaction, resume, or context loss.
2. Load `worktree-flow` and apply this repo's WSL parameters.
3. Read `docs/README.md`, `docs/architecture/current-state.md`, and area-specific authority docs.
4. Use the existing thread task worktree, or create one only if the thread has none from current local `dev_local`.
5. Verify location inside the task worktree:
   `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`.
6. Create/update a dated plan with a flat done ledger and `Manual Blocker And Bypass Ledger` when required by `AGENTS.md`.
7. For workflow-policy edits, apply the risk-triggered review rule from `AGENTS.md`: use one read-only lane per distinct hard-risk/evidence seam, honor explicit user-requested counts, and record triggered review evidence in the required active plan.
8. Edit only inside the assigned task worktree, update durable docs with behavior changes, validate honestly, and commit completed work to the local task branch.

Current project permissions expose no shell, LSP, or custom structured execution route after restart. Command-dependent allocation, validation, and commit work is therefore blocked in OpenCode until a separately requested structured route exists; native/operator use of the local helpers does not create an agent exception.

For upstream work, a clean local upstream commit must be recorded in parent `HEAD`; then finish the parent unit, required sidecar proof, validation, and local handoff commit. Retain the worktree because changed-gitlink integration/cleanup is blocked and publication is prohibited.

## Validation Quick Reference

- Use `docs/playbooks/test-selection.md` for code/test validation selection.
- Use `docs/playbooks/docs-maintenance.md` for docs-only validation.
- Product build/tests are not applicable for wording-only docs updates that leave product/build/test/runtime/public-contract behavior untouched; semantic workflow-policy docs also need the foundational review gate and agreement checks.
- Report validation exactly as passed, failed, timed out, not run, blocked, or not applicable.

## Product Boundary Reminders

- Product code belongs under `src/`.
- Sample/debug starter code belongs under `samples/`.
- Tests belong under `tests/`.
- Durable docs belong under `docs/`; dated execution records belong under `plans/`.
- `SampleOrchestration` is rejected. Reusable DebugHost/SampleHost integration belongs under `src/`, not a shared sample orchestration layer.
- The reusable control must not become an editor, browser, file viewer, PTY terminal, provider-settings app, or canonical ADE shell.

## Commit And Handoff

- Completed write work is committed locally to the task branch without asking; the task branch is the durable handoff.
- A complete upstream local handoff may intentionally record a local-only gitlink in the retained assigned worktree. That is valid local completion, not permission to push the parent and not a reason to report `Blocked`/`Incomplete`.
- Agents never push any branch or contact a remote.
- A bare `push it` after this agent has created a task-branch commit means validated local closeout into `dev_local`.
- Clean completion wording is allowed only after requested scope, docs, validation, blocker ledger, and local commit/handoff evidence are complete or explicitly out of scope.

## When In Doubt

Defer to `AGENTS.md` and `worktree-flow`. If this quick reference appears to conflict with either, follow the stronger current authority and update this derivative playbook later.
