# Automatic Submodule Worktree Cleanup Plan

Date: 2026-07-12
Status: Implemented, validated, and integrated to `origin/dev`; Windows lifecycle execution remains blocked

## Goal

Repair the closeout regression that replaced unsafe raw recursive deletion with a recurring operator prompt instead of a guarded Git-managed cleanup path.

## Scope And Acceptance

- Preserve normal `git worktree remove` as the first attempt.
- When the completed task had an initialized clean submodule, all existing task cleanliness, artifact classification, path/ownership, and `origin/dev` reachability checks passed, and the task remains a registered worktree, automatically retry once with `git worktree remove --force`.
- Never use raw recursive deletion and never use repeated force to override a locked worktree.
- Verify and restore protected-root `upstream/opencode` registration/alignment after task cleanup, before local task-branch deletion.
- Apply the same behavior to full closeout, fast-path closeout, recovery, and documented WSL-native procedure.
- Add disposable linked-worktree/submodule lifecycle coverage plus fail-closed coverage for force-ineligible removal failures.

## Flat Done Ledger

| Item | Status | Evidence / next action |
| --- | --- | --- |
| Create exclusive task worktree from fetched `origin/dev` | Done | `/home/operator/source/repos/worktrees/automatic-submodule-cleanup`, branch `ai/automatic-submodule-cleanup`, baseline `4e8656e559fe6b760928cab4cd8c97664d1b78a3`. |
| Inspect current helper, policy, and test behavior | Done | All three helpers sync root before cleanup, deinitialize initialized task submodules, try normal removal, and stop; none performs guarded Git force removal or post-cleanup root verification. |
| Implement shared guarded force-removal behavior | Done | Shared helper tries normal removal first, permits one Git-force retry only for a still-registered task that had an initialized submodule, and never repeats force. Full, fast-path, and recovery routes use it. |
| Add post-cleanup protected-root verification | Done | All three routes verify/restore protected-root `upstream/opencode` after worktree cleanup and before local branch deletion. |
| Add lifecycle regression coverage | Done | PowerShell harness creates disposable local submodule/superproject/worktrees, proves guarded force cleanup and root alignment, and proves a locked force-ineligible worktree remains untouched. |
| Reconcile current workflow documentation | Done | Decision, helper playbook, current state, and `AGENTS.md` now grant the narrow standing authorization while preserving raw-delete and repeated-force bans. |
| Validate final candidate | Done with platform blocker | Before integration, five edited PowerShell files parsed, `git diff --check` passed, and the serialized fast suite passed 1,986 tests with 1 Windows-only skip. After merging current `origin/dev`, parsing passed again, the outgoing diff check passed, and the serialized fast suite passed 2,015 tests with 4 Windows-only skips. Windows PowerShell harness launch remains blocked because Windows Git is unavailable on `PATH`. |
| Complete required independent review | Done | Comprehensive review `session-id-0283` found three P1 mechanisms in `6a2183a`; first targeted review of `c15000f` found two incomplete repairs plus one strict-mode branch-evidence regression; second targeted review verified commit `69c2406260fb0cc799e51abb7401cbab23235b4c` clean with no remaining/new P0/P1. |
| Commit final task-branch handoff | Done | Implementation and review repairs are committed through `69c2406260fb0cc799e51abb7401cbab23235b4c`; this review/validation reconciliation is the final ledger delta. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed resource | Current state | Bypass | Next action |
| --- | --- | --- | --- | --- | --- |
| Windows fixed-drive lifecycle proof | Execute destructive lifecycle fixture with Windows Git/PowerShell on a supported fixed drive | Manual CI or supported operator environment | Blocked: Windows PowerShell is available, but the harness stopped immediately because Windows Git is unavailable on `PATH`; this WSL checkout is not a supported fixed-drive Windows workspace | None; parser and product-suite proof do not claim lifecycle execution | Run the committed manual CI workflow or the harness from a supported fixed-drive Windows checkout. |
| Concurrent `origin/dev` movement | Integrate/revalidate before authorized push | User supplied explicit `push` authorization | Resolved: merged `origin/dev` commit `837b135a8a0924f7e9ac8150f1633a7c3bfdf1c0` with merge commit `8ae75f0`; no conflicts occurred; parser, outgoing diff, and fast-suite validation passed on the integrated tree | None | Fetch and reclassify immediately before push; push only if `origin/dev` remains an ancestor. |

Manual blocker/bypass ledger: 1 open platform-proof item; no bypass accepted for this task.

## Independent Review Repair Synthesis

- **P1-01:** removal success now requires both physical task-path absence and registration absence; stale metadata is pruned/rechecked, while any physical residual blocks branch deletion. The fixture includes a deterministic successful-Git-result/physical-residual case.
- **P1-02:** every actual removal attempt now performs protected-root verification before removal failure handling. Combined removal/root failures retain command, exit, output, path, registration, and root-error evidence. The fixture includes an initialized locked worktree that receives one force attempt, remains intact, and still runs root verification.
- **P1-03:** the Windows sequence now places complete path/registration and protected-root status/submodule proof before local branch deletion.

The first targeted pass found that stale locked registration could still reach success-shaped branches, postcondition inspection exceptions could still bypass root verification, final blockers omitted original removal evidence, and the full helper referenced a removed branch parameter under strict mode. The final repair centralizes non-throwing removal/postcondition outcomes and one finalizer that always verifies root state before either success or a complete blocker. Second targeted review of `69c2406260fb0cc799e51abb7401cbab23235b4c` marked all findings resolved and found no new P0/P1.

Current `origin/dev` integration changed product/runtime/control surfaces and two overlapping workflow documentation files, but not the reviewed cleanup scripts or lifecycle harness. The documentation merge was conflict-free and retained the reviewed cleanup rules. Parser, diff, and full fast-suite validation were rerun on the integrated tree; the prior cleanup source review remains applicable.

## Integration Closeout

- The user explicitly authorized push after the reviewed local handoff.
- Current `origin/dev` was merged without conflicts, the integrated candidate was revalidated, and the task history was fast-forward pushed to `origin/dev`.
- The final plan receipt is part of the same authorized fast-forward closeout. Guarded protected-root sync and task-worktree cleanup are operational closeout steps whose exact result is reported in the final response; they do not change this implementation candidate.
