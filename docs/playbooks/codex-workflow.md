# Codex Workflow Quick Reference

`AGENTS.md` is the canonical workflow authority. This playbook is a derivative quick reference for Codex-style agents and must not override `AGENTS.md`, current decision records, `docs/architecture/current-state.md`, or `plans/README.md`.

For command details and recovery paths, use `docs/playbooks/agent-workflow-scripts.md`. For test selection, use `docs/playbooks/test-selection.md`. For docs-only validation, use `docs/playbooks/docs-maintenance.md`.

## Mode Decision

| Mode | Allowed | Forbidden |
| --- | --- | --- |
| Read-only investigation/review | File inspection and read-only Git status/diff style checks from an authorized checkout | Fetch, build, test, restore, submodule init, sidecar setup, worktree creation, docs edits, plan writes, staging, commit, push, merge, cleanup |
| Normal write task | Use this thread's assigned task worktree under `C:\Users\operator\source\repos\worktrees`, update code/docs/plans, validate, commit locally | Editing protected root, sharing another task worktree, writing outside repo/worktree, pushing task branch by default |
| Merge/push closeout | After explicit user authorization, run the documented preflight workflow and fast-forward push finalized task branch to `origin/dev`; helper scripts are optional when their preconditions are true | Force push, pushing task branch for a bare `push it`, resolving conflicts in protected root, cleanup before reachability/cleanliness checks, or running scripts as expected-failure probes |

## First Steps For Write Work

1. Read `AGENTS.md` in full and reread it after every compact, compaction, resume, or context loss.
2. Read `docs/README.md`, `docs/architecture/current-state.md`, and area-specific authority docs.
3. Use the existing thread task worktree, or create one only if the thread has none:
   `scripts/agent-start-task-worktree.ps1 -TaskSlug <slug>` from the protected root.
4. Verify location inside the task worktree:
   `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`.
5. Create/update a dated plan with a flat done ledger and `Manual Blocker And Bypass Ledger` for nontrivial write work, durable handoff work, semantic workflow/product/contract/validation changes, upstream/runtime sidecar work, multi-agent work, merge/recovery closeout, or any task with manual blockers/bypasses; small mechanical multi-file edits that do not change semantics/commands/contracts/validation/build/test/runtime/product-boundary expectations may use a lightweight done ledger instead.
6. For semantic foundational workflow-policy edits, run the 2-3 read-only `gpt-5.5`/`xhigh` review gate from `AGENTS.md` before editing and record the evidence in the active plan.
7. Edit only inside the assigned task worktree, update durable docs with behavior changes, validate honestly, and commit completed work to the local task branch.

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
- Do not push task branches unless the user explicitly asks to push that specific branch.
- A bare `push it` after this agent has created a task-branch commit means merge the task branch to `origin/dev` through the preflight workflow in `AGENTS.md` and `docs/playbooks/agent-workflow-scripts.md`, not push the task branch itself.
- Clean completion wording is allowed only after requested scope, docs, validation, blocker ledger, and local commit/handoff evidence are complete or explicitly out of scope.

## When In Doubt

Defer to `AGENTS.md`. If this quick reference appears to conflict with `AGENTS.md`, follow `AGENTS.md` and update this derivative playbook later.
