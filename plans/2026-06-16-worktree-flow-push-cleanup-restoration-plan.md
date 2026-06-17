# Worktree Flow Push Cleanup Restoration Plan

## Status

- Phase: final validation passed after targeted review fixups; coordinator handoff still pending
- Last updated: 2026-06-16
- Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-worktree-push-cleanup-plan`
- Task branch: `ai/worktree-push-cleanup-plan`
- Current committed baseline: original plan committed at `24bf89b`
- Current implementation route: repo docs are edited in this task worktree; the updated `worktree-flow` skill is produced only as a local in-repo handoff draft at `local-handoff/opencode-config/skills/worktree-flow/SKILL.md`.
- Important handoff fact: the skill draft is not installed and will not affect running opencode until a human/operator copies it to the configured skill path and restarts opencode.

## Goal

Restore the workflow behavior lost in the latest global `worktree-flow` skill refactor without mutating out-of-repo global configuration from this task lane:

- integrate/push the task branch to the documented remote integration branch during authorized closeout
- safely update any local integration branch mirror when allowed
- keep protected-root sync off by default in the generic skill, while supporting explicit repo opt-in
- explicitly opt OpenCodeAvalonia into guarded protected-root fast-forward after successful `origin/dev` push
- clean up completed dynamic task worktrees after successful authorized push unless blocked
- release/unreserve static-pool slots after successful authorized push unless blocked
- delete completed local task branches only after containment is proven
- restore submodule publish/cleanup/alignment gates and final handoff guardrails

## Scope

### In scope for implementation

1. Update `AGENTS.md` with compact OpenCodeAvalonia workflow-policy facts only:
   - exact `worktreeAllocationModel: dynamic-task-worktrees` table declaration
   - explicit protected-root sync opt-in for `/home/operator/source/repos/OpenCodeAvalonia` local `dev` after successful authorized `origin/dev` push
   - clarified bare `push it` closeout: remote integration push, root-sync review/update, dynamic task-worktree cleanup, and contained branch deletion unless blocked
2. Update this plan with max-confidence synthesis, the changed implementation route, validation evidence, and the manual blocker/bypass ledger.
3. Create a full standalone local skill handoff draft at `local-handoff/opencode-config/skills/worktree-flow/SKILL.md`.

### Out of scope

- Reading, writing, staging, committing, pushing, branching, merging, cleaning, or fetching outside this task worktree.
- Editing the real global skill at `/home/operator/.config/opencode`.
- Adding `.opencode` or any auto-loaded project skill path.
- Modifying product code, samples, tests, runtime code, or UI.
- Committing from this implementation lane; staging/commit are left to the coordinator after validation.
- Cleaning current stale/unmerged task branches or other agents' worktrees.
- Implementing static-pool infrastructure in OpenCodeAvalonia.

## Authority Inputs

- Current OpenCodeAvalonia authority: `AGENTS.md`, especially workflow facts and root/worktree paths.
- Existing closeout authority: `docs/decisions/2026-04-23-worktree-branch-authority.md`.
- Submodule cleanup/publish gates: `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` and `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`.
- Global skill latest-refactor fact from planning: latest configured skill commit was `e41f52d workflow skill update`, previous baseline was `46f548f Initial Commit`, and the latest skill diff removed/weakened dynamic closeout, post-push cleanup, and submodule/final-state guardrails.
- User's implementation instruction for this lane: produce a local dirty skill draft in the task worktree instead of mutating global config.

## Investigation Findings

The latest skill refactor correctly added explicit allocation models, including `dynamic-task-worktrees` and `static-pool-worktrees`, but removed or weakened important closeout behavior from the prior skill.

Important removed/weakened areas:

1. Dynamic closeout flow was removed. The current skill had a dynamic start section, but no dynamic equivalent of the static bare `push it` flow.
2. The prior merge-to-integration / bare `push it` section was removed, including task-worktree-only integration, fetch/preflight, no task-branch push for bare `push it`, fast-forward push to the remote integration branch, and validation-after-integration expectations.
3. The prior post-push root sync and cleanup section was removed. That section covered guarded root sync, task worktree removal, pruning, branch deletion, submodule alignment, and cleanup blockers.
4. Generic protected-root behavior should not always sync roots, but the skill must allow explicit repo opt-in.
5. Static closeout must frame slot cleanup/release as required after an authorized successful push unless blocked.
6. The submodule publish gate must be present before pushing parent commits with changed submodule gitlinks.
7. Final response state-line guidance, UI-precedent subagent reminders, richer preflight, validation wording, and upstream/submodule task guidance need to remain reusable guardrails.
8. OpenCodeAvalonia previously stated dynamic worktree facts without the exact allocation-model token required by the generic skill.

## Max-Confidence / Review Gate Synthesis

- Required by OpenCodeAvalonia policy before semantic workflow-policy implementation: `2` to `3` read-only `investigate` lanes using `gpt-5.5` / xhigh unless explicitly narrowed by the user.
- Earlier review lane completed before the committed baseline plan:
  - Scope: broader workflow-policy regression audit, static parity, root-sync option, and important refactor removals.
  - Task/session: `session-id-0346`.
  - Result: restore dynamic cleanup parity, static release/unreserve, optional root sync, submodule gates, final state line, UI precedent reminder, and OpenCodeAvalonia allocation/root-sync declarations.
- Repo docs review:
  - Task/session: `session-id-0345`.
  - Result: update `AGENTS.md` only by default; no new decision doc or `plans/README.md` update by default; do not duplicate the whole skill into `AGENTS.md`; add exact dynamic allocation-model declaration, protected-root sync opt-in, and clarified bare `push it` closeout including root-sync review/update plus worktree/branch cleanup.
- Closeout safety review:
  - Task/session: `session-id-0344`.
  - Result: cleanup is required after authorized successful remote push unless blocked; dynamic and static need parity; cleanup needs containment/path/clean-state/submodule/artifact proofs; branch deletion happens only after containment and when not checked out; static slots release under registry lock without deleting slot directories; root sync must remain distinct from cleanup.
- Validation handoff review:
  - Task/session: `session-id-0343`.
  - Result: create non-autoloading local skill draft at `local-handoff/opencode-config/skills/worktree-flow/SKILL.md`; avoid `.opencode`; stage only repo docs/plan paths later; final handoff must say the draft is not installed and restart/manual copy is pending; plan must not imply direct edits to `/home/operator/.config/opencode`.
- Cancelled skill-rewrite review was manually covered by the coordinator per user instruction:
  - Result to incorporate: keep allocation model/static-pool improvements from the current skill while restoring prior dynamic merge/push closeout, post-push root sync optionality, task worktree cleanup, branch deletion, submodule publish/cleanup/alignment gates, final state line, UI-precedent reminder, and validation/preflight guardrails.

## Implemented Changes

### `AGENTS.md`

Implemented compact repo-specific policy additions only:

1. Added `Worktree allocation model | dynamic-task-worktrees` to the workflow facts table.
2. Added protected-root sync opt-in for guarded fast-forward of `/home/operator/source/repos/OpenCodeAvalonia` local `dev` after successful authorized `origin/dev` push, only when clean, on `dev`, and ancestor-safe.
3. Clarified bare `push it` closeout to merge/fast-forward the task branch to `origin/dev`, never push `ai/...` by default, then run guarded root-sync review/update and clean up the completed task worktree plus contained local branch unless blocked.
4. Updated First 60 Seconds merge/push bullets to mention root-sync/cleanup according to repo policy.

### `local-handoff/opencode-config/skills/worktree-flow/SKILL.md`

Created a full standalone local skill draft with:

1. Preserved frontmatter name/description/compatibility plus metadata for domain/style/allocation models.
2. Generic default: protected-root sync is off; repos may explicitly opt in.
3. Exact allocation model gate requiring one declared model before writes, build, test, validation, branch integration, cleanup, reset, or push.
4. Strict read-only no-mutation rules and common protected-root contract.
5. Resume/uncertainty preflight before mutation.
6. Dynamic model start flow and dynamic closeout through shared merge/push closeout plus dynamic cleanup.
7. Static model declarations, minimal registry contract, claim flow, validation, closeout through shared merge/push closeout, and static release/unreserve.
8. Shared merge/push closeout for both models, including assigned-worktree/claimed-slot restriction, committed clean task branch, fetch, integration of remote integration ref when needed, validation after final integration point, push `HEAD` to the remote integration branch, no bare `push it` task-branch push, and no force-push.
9. Local integration mirror safe-update rules.
10. Protected-root sync opt-in rules and optional recorded-gitlink submodule alignment under repo opt-in.
11. Required cleanup after authorized successful push unless blocked, with common proofs, dynamic cleanup, and static cleanup/release.
12. Restored submodule publish gate and upstream/submodule task notes.
13. Restored subagent dispatch UI-precedent and repo-declared workflow-policy gate reminders.
14. Restored validation wording, completion integrity, final state-line guidance, and installation/restart handoff note.

## Acceptance Criteria

- [x] Local `worktree-flow` skill draft has a dynamic bare `push it` / merge-to-integration flow again.
- [x] Static and dynamic closeout both require cleanup/release after successful authorized integration push unless a named blocker exists.
- [x] Static-pool closeout includes registry unreserve under lock after safe slot cleanup.
- [x] Generic skill default is no protected-root mutation, with explicit repo opt-in supported.
- [x] OpenCodeAvalonia explicitly declares `worktreeAllocationModel: dynamic-task-worktrees` in `AGENTS.md`.
- [x] OpenCodeAvalonia explicitly opts into guarded protected-root fast-forward after successful `origin/dev` push.
- [x] Branch deletion uses safe deletion and only after the branch tip is contained in the updated integration ref.
- [x] Submodule gitlink publish and cleanup/alignment guardrails are present.
- [x] Handoff wording records that the local skill draft is not installed until copied to the configured skill path and opencode is restarted.

## Validation Strategy

- Docs-only validation from the task worktree:
  - `git diff --check`
  - conflict-marker scan
  - targeted stale-wording scan for global-config direct-edit wording, allocation-model wording, protected-root sync wording, and accidental `.opencode` path creation
- Product build/test: not applicable; product code/contracts/build/runtime/tests are untouched.
- Runtime/UI validation: not applicable; runtime/UI are untouched.
- Global opencode skill repo validation: not run by this lane because global config is out of scope and must remain unmodified.

## Validation Results

Implementation-lane validation already recorded before targeted review fixups:

- passed — `git diff --check` from the task worktree produced no output.
- passed — conflict-marker scan for Markdown files found no conflict markers.
- passed — targeted stale-wording scan found no remaining old instructions to edit or commit `/home/operator/.config/opencode` directly from this lane.
- passed — targeted allocation/root-sync/handoff scan found the intended `AGENTS.md`, plan, and local skill draft wording.
- passed — accidental `.opencode` path scan found no `.opencode/**` files.
- not applicable — product build/test, runtime validation, and UI validation; this lane changed only workflow docs and a local skill handoff draft.
- not run — global opencode skill repo validation; global config is out of scope and was not modified.

Final validation after targeted review fixups passed in lane `session-id-0342`:

- passed — `git status --short --branch` matched the expected dirty handoff shape: `M AGENTS.md`, `M plans/...`, and `?? local-handoff/`.
- passed — `git diff --check` produced no output.
- passed — conflict-marker scan over the exact touched files found no conflict markers.
- passed — accidental `.opencode/**` path check found no `.opencode/**` path.
- passed — `AGENTS.md` exact token check found line 27 contains `worktreeAllocationModel: dynamic-task-worktrees`.
- passed — local skill draft token checks found protected-root sync default/off, `git branch -d`, `registry lock`, `submodule`, `not installed`, and restart handoff wording.
- not applicable — product/runtime/UI validation; product/runtime/UI files and behavior are untouched.

## Manual Blocker And Bypass Ledger

- Global skill installation is out of scope for this repo-limited task. The local draft at `local-handoff/opencode-config/skills/worktree-flow/SKILL.md` is a handoff artifact only; a human/operator must copy it to the configured skill path and restart opencode before it takes effect.
- This implementation lane is explicitly not committing. Coordinator must stage/commit repo docs/plan paths later and leave or separately handle the local skill draft according to the requested uncommitted handoff.
- No product/runtime/UI validation is required because only workflow docs and the local skill handoff draft changed.

## Done Ledger

- [x] Identified configured WSL global skill path during planning: `/home/operator/.config/opencode/skills/worktree-flow/SKILL.md`.
- [x] Verified global skill latest planning baseline: `e41f52d workflow skill update` compared against previous `46f548f` baseline.
- [x] Created committed baseline plan artifact at `24bf89b`.
- [x] Incorporated repo docs review synthesis from `session-id-0345`.
- [x] Incorporated closeout safety review synthesis from `session-id-0344`.
- [x] Incorporated validation handoff review synthesis from `session-id-0343`.
- [x] Updated implementation route from global config edit to local non-autoloading skill draft.
- [x] Updated `AGENTS.md` with compact allocation-model, root-sync opt-in, and bare `push it` cleanup policy.
- [x] Created `local-handoff/opencode-config/skills/worktree-flow/SKILL.md` as the uninstalled skill handoff draft.
- [x] Updated this plan with implementation evidence, validation strategy, and blockers.
- [x] Recorded final validation from lane `session-id-0342` after targeted review fixups.

## Coordinator Handoff

Recommended next sequence:

1. Review the recorded final validation evidence from lane `session-id-0342`.
2. Review diffs for `AGENTS.md`, this plan, and `local-handoff/opencode-config/skills/worktree-flow/SKILL.md`.
3. Stage only intended repo docs/plan paths for commit unless the coordinator intentionally decides how to handle the local skill draft; the draft was requested to remain an uncommitted dirty handoff file.
4. Tell the operator that the skill draft is not installed; manual copy to the configured skill path and opencode restart are pending.
