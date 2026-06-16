# Worktree Flow Push Cleanup Restoration Plan

## Status

- Phase: planning / ready for scoped implementation after final review-gate confirmation
- Last updated: 2026-06-16
- Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-worktree-push-cleanup-plan`
- Task branch: `ai/worktree-push-cleanup-plan`
- Current intent: restore lost closeout/cleanup behavior in the global WSL `worktree-flow` skill and add explicit OpenCodeAvalonia opt-in policy for protected-root sync after push.

## Goal

Restore the behavior lost in the latest global `worktree-flow` skill refactor so that a bare `push it` / merge-to-integration closeout does more than push the task commit:

- integrate/push the task branch to the documented remote integration branch
- safely update any local integration branch mirror when allowed
- clean up the completed task worktree
- delete the completed local task branch only after it is contained in the updated integration ref
- release/unreserve static-pool slots when static worktrees are used
- keep protected-root updates off by default in the generic skill, while allowing repo-specific opt-in
- explicitly opt OpenCodeAvalonia into guarded protected-root fast-forward after successful `origin/dev` push

## Scope

### In scope for implementation

1. Update the configured WSL global skill repo:
   - repo: `/home/operator/.config/opencode`
   - file: `skills/worktree-flow/SKILL.md`
2. Update OpenCodeAvalonia workflow docs in this repo, likely `AGENTS.md`, to declare:
   - `worktreeAllocationModel: dynamic-task-worktrees`
   - protected-root sync policy enabled for this repo after successful `origin/dev` push
   - cleanup authorization for bare `push it` / merge-to-`origin/dev` closeout
3. Keep changes workflow-only. No product code, sample code, tests, runtime behavior, or UI changes.

### Out of scope

- Changing already-open task worktrees other than this planning branch.
- Cleaning current stale/unmerged task branches.
- Implementing static-pool infrastructure in OpenCodeAvalonia.
- Changing opencode runtime code or non-worktree skills.
- Launching UI apps or running product test suites.

## Authority Inputs

- Current OpenCodeAvalonia authority: `AGENTS.md`, especially workflow facts and root/worktree paths.
- Existing closeout authority: `docs/decisions/2026-04-23-worktree-branch-authority.md`.
- Submodule cleanup/publish gates: `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` and `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`.
- Global skill repo latest commit: `e41f52d workflow skill update` in `/home/operator/.config/opencode`.
- Previous global skill baseline: `46f548f Initial Commit`.
- Diff fact: latest skill commit changed `skills/worktree-flow/SKILL.md` with `134` insertions and `316` deletions.

## Investigation Findings

The latest skill refactor correctly added explicit allocation models, including `dynamic-task-worktrees` and `static-pool-worktrees`, but removed or weakened important closeout behavior from the prior skill.

Important removed/weakened areas:

1. Dynamic closeout flow was removed. The current skill has a dynamic start section, but no dynamic equivalent of the static bare `push it` flow.
2. The prior `Merge To Integration Branch / Bare push it` section was removed, including task-worktree-only integration, fetch/preflight, no task-branch push for bare `push it`, fast-forward push to the remote integration branch, and validation-after-integration expectations.
3. The prior `Post-Push Root Sync And Cleanup` section was removed. That section covered guarded root sync, task worktree removal, pruning, branch deletion, submodule alignment, and cleanup blockers.
4. Generic protected-root behavior should not always sync roots, but the current static flow now hard-says not to mutate protected root, which prevents repo opt-in unless repo docs override it clearly.
5. Static closeout currently mentions slot idling and registry clearing, but cleanup/release should be framed as a critical closeout step for an authorized bare `push it`, not an optional afterthought.
6. The submodule publish gate was removed from the generic skill. OpenCodeAvalonia still needs the gate before pushing parent commits with changed `upstream/opencode` gitlinks.
7. The final response state-line rule, UI-precedent subagent reminder, richer required preflight, validation wording, and upstream/submodule task guidance were also removed.
8. Current skill requires an exact repo-declared allocation model, but OpenCodeAvalonia currently states dynamic worktree facts without the exact token `worktreeAllocationModel: dynamic-task-worktrees`; this should be made explicit.

## Review Gate Ledger

- Required by OpenCodeAvalonia policy before semantic workflow-policy implementation: `2` to `3` read-only `investigate` lanes using `gpt-5.5` / xhigh unless explicitly narrowed by the user.
- Completed review lane:
  - Scope: broader workflow-policy regression audit, static parity, root-sync option, and important refactor removals.
  - Task/session: `session-id-0346`.
  - Result: restore dynamic cleanup parity, static release/unreserve, optional root sync, submodule gates, final state line, UI precedent reminder, and OpenCodeAvalonia allocation/root-sync declarations.
- Attempted but cancelled lane:
  - Scope: focused dynamic closeout diff audit.
  - Result: cancelled twice by the task tool.
- Parent manual audit performed after explicit user direction:
  - Scope: focused dynamic closeout diff audit against `46f548f..e41f52d` and current skill text.
  - Result: confirmed dynamic merge/push, post-push root sync, task worktree cleanup, branch deletion, and submodule cleanup/alignment were the key removed behaviors.

Implementation note: safest policy-complete implementation should either run one more successful read-only `investigate` lane before edits or treat the user's explicit instruction to substitute the parent manual audit for the cancelled lane as the narrowed review path for this scoped repair.

## Planned Skill Changes

Update `/home/operator/.config/opencode/skills/worktree-flow/SKILL.md` as follows:

1. Add a shared `Merge/Push Closeout` section used by both allocation models:
   - enter only after explicit merge/push authorization or bare `push it` after this agent created the task commit
   - current checkout must be the assigned dynamic worktree or claimed static slot
   - current branch must be the task branch, not local integration/default branch
   - tracked status must be clean and task work committed
   - fetch the remote integration authority
   - if the remote integration ref is not an ancestor of task `HEAD`, integrate it inside the task branch, resolve there, validate, and commit
   - push `HEAD` to the documented remote integration branch, e.g. `git push origin HEAD:refs/heads/dev`
   - never push `ai/...` for bare `push it`
   - never force-push

2. Add local integration mirror handling:
   - after successful remote integration push, update local integration branch mirror only when safe
   - skip/report if the local integration branch is checked out in any worktree, dirty, divergent, or missing required refs
   - do not use this as permission to resolve conflicts or edit protected roots

3. Add generic protected-root sync policy:
   - default: do not mutate protected root after push
   - repo docs may explicitly opt in to guarded post-push root sync
   - opt-in sync may only fast-forward a clean protected root on the expected branch when its `HEAD` is ancestor of the pushed integration tip
   - if dirty, wrong branch, divergent, unavailable, or uninspectable: skip/report; do not reset/clean/rebase/resolve/switch branches
   - if a pushed parent commit changes required submodule gitlinks and repo opts into ready-root alignment, align only recorded gitlinks via `submodule update --init --checkout <path>` and report skipped/blocked alignment

4. Restore dynamic cleanup rules:
   - for authorized merge-to-integration / bare `push it`, cleanup is part of closeout after successful remote push and root-sync decision
   - prove remote integration ref contains the task branch tip
   - prove task worktree tracked state is clean
   - classify ignored/untracked artifacts; unknown artifacts block deletion
   - deinitialize initialized task-worktree submodules when needed before removal
   - remove the task worktree, prune stale metadata, then delete the local task branch with `git branch -d`
   - never delete another agent's worktree or force-delete an uncontained branch

5. Strengthen static cleanup/release rules:
   - after authorized successful push, static slot cleanup/release is required unless blocked
   - do not delete the slot directory itself
   - put the slot into the repo-declared idle state, preferably detached at the remote integration ref
   - delete the local task branch only when safely contained and not checked out
   - clear registry `task` and `branch` under the registry lock only after slot cleanup/release is safe
   - if any cleanup/release precondition fails, leave the slot claimed and report exact blocker

6. Restore submodule publish gate:
   - if parent task branch records a changed submodule gitlink, prove the gitlink commit is reachable from the repo-approved remote/ref before parent integration push
   - a local-only submodule commit blocks parent integration push
   - report upstream SHA/ref and sidecar/artifact proof status where relevant

7. Restore general guardrails that should remain reusable:
   - required preflight after resume/uncertainty before mutation
   - exact validation status wording
   - final response state-line guidance for repos that adopt it
   - UI-precedent reminder for visible UI subagent lanes
   - installation handoff note: after editing configured global skill files, restart opencode before relying on the changed skill

## Planned OpenCodeAvalonia Repo Doc Changes

Update `AGENTS.md` with compact repo-specific facts rather than copying the whole skill:

1. Add an explicit workflow fact:
   - `Worktree allocation model | dynamic-task-worktrees`
2. Add an explicit protected-root sync policy fact:
   - after successful `origin/dev` push from authorized closeout, this repo opts into fast-forwarding `/home/operator/source/repos/OpenCodeAvalonia` local `dev` when clean, on `dev`, and ancestor-safe
3. Clarify bare `push it` closeout fact:
   - push/fast-forward task branch to `origin/dev`
   - perform guarded root-sync review/update according to the repo opt-in
   - remove the completed task worktree
   - delete the contained local task branch
4. Keep detailed mechanics in the skill and durable decisions; do not bloat `AGENTS.md`.

The existing decision `docs/decisions/2026-04-23-worktree-branch-authority.md` already contains the OpenCodeAvalonia root-sync and cleanup policy. Implementation should only update or add a decision if the intended policy changes, not merely because `AGENTS.md` gains explicit tokens required by the generic skill.

## Acceptance Criteria

- Global `worktree-flow` skill has a dynamic bare `push it` / merge-to-integration flow again.
- Static and dynamic closeout both require cleanup/release after successful authorized integration push unless a named blocker exists.
- Static-pool closeout includes registry unreserve under lock after safe slot cleanup.
- Generic skill default is no protected-root mutation, with explicit repo opt-in supported.
- OpenCodeAvalonia explicitly declares `worktreeAllocationModel: dynamic-task-worktrees`.
- OpenCodeAvalonia explicitly opts into guarded protected-root fast-forward after successful `origin/dev` push.
- Branch deletion uses safe deletion and only after the branch tip is contained in the updated integration ref.
- Submodule gitlink publish and cleanup/alignment guardrails are present.
- Final wording tells users to restart opencode after skill edits.

## Validation Strategy

- For OpenCodeAvalonia docs/plan changes: run docs-only validation from the task worktree:
  - `git diff --check`
  - conflict-marker scan
  - targeted stale-wording scan for root-sync / allocation-model wording
- For global opencode skill repo changes:
  - inspect `git status --short --branch`
  - inspect `git diff --check`
  - inspect the final skill diff for accidental product-specific overreach
- Product build/test: not applicable if only workflow docs/skill text change.
- Runtime/UI validation: not applicable.

## Manual Blocker And Bypass Ledger

- None currently blocking planning.
- Implementation may need a final review-gate decision if no additional `investigate` lane can be completed.
- Skill edits are outside this repo's checkout and must be made in `/home/operator/.config/opencode`; after edits, opencode must be restarted to load the updated skill.

## Done Ledger

- [x] Identified configured WSL global skill path: `/home/operator/.config/opencode/skills/worktree-flow/SKILL.md`.
- [x] Verified global skill repo latest commit: `e41f52d workflow skill update`.
- [x] Compared latest skill with previous `46f548f` baseline.
- [x] Ran one successful read-only investigate review lane for broader workflow regression/static parity.
- [x] Per user direction, performed parent manual audit for the cancelled closeout-diff lane.
- [x] Created this plan artifact.

## Implementation Handoff

Recommended next implementation sequence:

1. Optionally run one more read-only `investigate` lane if strict workflow-policy gate compliance is desired before edits.
2. Edit `/home/operator/.config/opencode/skills/worktree-flow/SKILL.md` first, restoring generic closeout/cleanup behavior with dynamic/static parity and root-sync opt-in.
3. Edit OpenCodeAvalonia `AGENTS.md` second to declare the exact dynamic allocation model and root-sync opt-in.
4. Validate docs/skill diffs.
5. Commit OpenCodeAvalonia doc/plan changes on `ai/worktree-push-cleanup-plan`.
6. Commit the global opencode skill repo change in `/home/operator/.config/opencode` if desired by that repo's normal config workflow.
7. Tell the operator to restart opencode before relying on the changed skill.
