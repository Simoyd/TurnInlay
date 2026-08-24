# Codex Workflow Quick Reference

`AGENTS.md` is the canonical repo operating contract. This playbook is a derivative quick reference for Codex-style agents and must not override `AGENTS.md`, current decision records, `docs/architecture/current-state.md`, or `plans/README.md`.

For reusable protected-root, task-worktree, task-branch, merge-to-integration, cleanup, and handoff procedure, load and follow the `worktree-flow` skill. Use `AGENTS.md` for OpenCodeAvalonia-specific WSL paths, integration ref, validation commands, and product boundaries.

For helper-script caveats and recovery notes, use `docs/playbooks/agent-workflow-scripts.md`. For test selection, use `docs/playbooks/test-selection.md`. For docs-only validation, use `docs/playbooks/docs-maintenance.md`.

## Mode Decision

| Mode | Allowed | Forbidden |
| --- | --- | --- |
| Read-only investigation/review | File inspection and read-only Git status/diff style checks from an authorized checkout | Fetch, build, test, restore, submodule init, sidecar setup, worktree creation, docs edits, plan writes, staging, commit, push, merge, cleanup |
| Normal write task | Use this thread's assigned WSL task worktree under `/home/operator/source/repos/worktrees`, update code/docs/plans, validate, commit locally | Editing protected root, sharing another task worktree, writing outside repo/worktree, pushing task branch by default |
| Upstream OpenCode write task | In the assigned parent task worktree, make local upstream and parent commits, finish parent integration/docs/tests/sidecar proof, and validate the complete local unit before publication | Stopping after the upstream commit, treating a local-only gitlink as a local commit blocker, or requiring push authority/credentials/reachability before local completion |
| Local closeout | After explicit user authorization and validation, use the guarded WSL shell route to fast-forward local `dev_local`, including exact-filesystem `local` fetch/push when upstream integration requires it | Any Internet/network remote mutation, protected-root conflict resolution, cleanup before local containment/cleanliness checks, or scripts as expected-failure probes |
| Remote publication/recovery | Separate operator-owned route only | Any implicit agent invocation or inference from ordinary task authority |

## Repo Parameters

| Item | Value |
| --- | --- |
| Protected root | `/home/operator/source/repos/OpenCodeAvalonia` |
| Task worktree parent | `/home/operator/source/repos/worktrees` |
| Integration ref | local `dev_local` with no upstream |
| Permanent upstream ref | sole `dev_local` in canonical `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git` |
| Task branch names | `ai/<slug>` |

The old Windows checkout and `/mnt/c/...` view are not supported active dev workspaces for this environment.

## First Steps For Write Work

1. Read `AGENTS.md` in full and reread it after every compact, compaction, resume, or context loss.
2. Load `worktree-flow` and apply this repo's WSL parameters.
3. Read `docs/README.md`, `docs/architecture/current-state.md`, and area-specific authority docs.
4. Use the existing thread task worktree, or create one only if the thread has none from local `dev_local`.
5. Verify location inside the task worktree:
   `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`.
6. Create/update a dated plan with a flat done ledger and `Manual Blocker And Bypass Ledger` when required by `AGENTS.md`.
7. For workflow-policy edits, apply the risk-triggered review rule from `AGENTS.md`: use one read-only lane per distinct hard-risk/evidence seam, honor explicit user-requested counts, and record triggered review evidence in the required active plan.
8. Edit only inside the assigned task worktree, update durable docs with behavior changes, validate honestly, and commit completed work to the local task branch.

For upstream work, repo-specific policy overrides generic unpublished-gitlink commit prohibitions during local implementation. A clean local upstream commit must be recorded in parent `HEAD`; then finish the parent unit, required sidecar proof, validation, and local handoff commit. Until closeout is authorized, publication is `not requested`, not `blocked`.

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
- Do not push task branches unless the user explicitly asks to push that specific branch.
- A bare `push it` after this agent created a task commit means validated upstream-local integration first and parent-local integration second, followed by root alignment and dual-containment cleanup. It never means Internet publication.
- Clean completion wording is allowed only after requested scope, docs, validation, blocker ledger, and local commit/handoff evidence are complete or explicitly out of scope.

## When In Doubt

Defer to `AGENTS.md` and `worktree-flow`. If this quick reference appears to conflict with either, follow the stronger current authority and update this derivative playbook later.
