# Upstream OpenCode Update Workspace Policy

Date: 2026-04-24

Correction note, 2026-08-23: ordinary local integration now writes changed upstream history to permanent filesystem `local` before parent `dev_local`, so a changed final gitlink no longer requires Internet publication for local closeout/cleanup. Upstream task branches follow `upstream/opencode/AGENTS.md`: at most three lowercase hyphen-separated words and no slash. Internet publication language below is operator-owned historical/manual-publication context.


## Decision
Requests to update upstream OpenCode are still OpenCodeAvalonia write tasks. They must start in this repo's assigned exclusive task worktree and must end with a commit on this repo's task branch that records the upstream update through the `upstream/opencode` gitlink plus any required docs or plan notes.

Because `upstream/opencode` is a submodule, an upstream source edit uses two workspaces in one coordinated task:

- the OpenCodeAvalonia task worktree, which owns repo docs, plans, integration code, and the final handoff commit
- the `upstream/opencode` checkout initialized inside that same task worktree, which owns upstream OpenCode source edits and upstream OpenCode commits

Agents must not use the protected root checkout's `upstream/opencode` directory, another task's initialized submodule checkout, or any other upstream workspace to make or commit upstream changes for the current task.

If the upstream update only advances the submodule pointer to an existing upstream commit or release, no upstream source commit is needed, but the pointer advance still must be committed in this repo's task branch with the rationale and validation notes.

If the upstream update edits OpenCode source, first create the local upstream submodule commit inside the task worktree's `upstream/opencode` checkout on a short task-scoped hyphenated branch, then create a local parent OpenCodeAvalonia candidate commit recording that clean gitlink and aligned source pins. SidecarEnsure and tests run from that committed local parent candidate without Internet publication. The parent record must document the upstream commit hash, branch/base, reason for the change, and validation performed.

For upstream source edits, `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` records local completion and later manual publication. Local implementation and validation do not publish. A later bare `push it` authorizes only guarded upstream-local then parent-local integration; Internet publication remains a separate human/operator action.

No push request, missing publication credentials, unavailable publication network access, or absent remote reachability is a blocker during local implementation. Direct build/QA must continue through complete parent integration, required sidecar proof, final validation, and the local parent handoff commit; those publication concerns become active only after authorized closeout begins.

Phase clarification, 2026-11-01: a coordinated source pass must supply the substantial upstream-plus-parent foundation and required local candidate commits, not merely an upstream-only change. It may then transfer ordinary finishing issues and unrun proof to QA under `AGENTS.md`. That source handoff is not final acceptance or permission to claim supported runtime behavior. Record provenance/blockers in owning docs or an existing plan when the active role may maintain it; upstream work does not itself require a new formal plan.

If OpenCodeAvalonia product/runtime code depends on that upstream source change, the update also falls under `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`. A gitlink update is not enough to make the supported runtime use the change.

An upstream update is not complete if only the upstream checkout changed, only the upstream submodule commit exists, or only chat records the decision. The parent repo commit is the required durable handoff.

## Rationale
OpenCodeAvalonia is the product and planning authority for this fork. Even when the changed source lives under upstream OpenCode, this repo must retain the durable record that explains why the fork moved, which upstream commit is expected, and how the change was validated against the control-first product boundary.

Using the submodule checkout inside the assigned task worktree gives the upstream source a real Git workspace without reusing the protected root checkout or another agent's workspace. Committing the parent gitlink keeps future agents, merges, and release work from depending on untracked local state.

The supported OpenCodeAvalonia runtime launches a custom fork sidecar artifact rather than the repo-local `upstream/opencode` source checkout. This policy therefore records source-handoff requirements only; runtime-consuming upstream seams must also satisfy the artifact intake gate and custom-sidecar-only policy before they are considered complete.

## Rules
- Treat `update upstream OpenCode`, `update upstream/opencode`, and equivalent requests as normal write tasks in the current thread's OpenCodeAvalonia task worktree.
- Initialize or update `upstream/opencode` only inside the assigned task worktree when upstream inspection or edits are needed.
- Do not edit, branch, merge, resolve, or commit upstream changes from the protected root checkout's submodule or another agent's upstream checkout.
- For an upstream pointer-only update, commit the changed `upstream/opencode` gitlink in this repo's task branch with a plan/docs note explaining the target commit or release.
- For an upstream source edit, commit the upstream OpenCode change inside the task worktree's submodule checkout first, then commit the parent repo gitlink plus aligned pins/docs/evidence locally and validate from that parent candidate according to the active phase. Do not publish merely to unlock local build/test.
- Do not stop at an upstream-only commit or classify deferred publication as `Blocked`/`Incomplete`. Connect all required parent callers/contracts. Direct build/QA finishes tests, docs, sidecar intake proof, validation, and local commits for final acceptance; coordinated source transfers its complete foundation and required QA starting issues as described above.
- The generic upstream `/commit` command creates a local commit only. It must not publish by itself or replace the authorized closeout publication/reachability gate; `PublishCurrent` remains an optional explicit publication action, not a prerequisite for local validation.
- For an upstream source edit consumed by `OpenCodeAvalonia.Runtime`, record the source-vs-artifact matrix required by the upstream runtime artifact intake gate.
- Before marking such work complete, prove the supported sidecar artifact includes the upstream change, or document and implement capability-gated/fail-closed behavior for sidecars that do not include it.
- When the user asks to upgrade upstream to a release, rebase or port fork changes onto that release line before claiming the upgrade is complete. Do not separately bump the supported custom sidecar to a newer release while leaving the source gitlink on an older fork lineage unless no product code depends on the older-lineage fork changes.
- Record the upstream commit hash and the parent repo commit hash in the final response for any completed upstream update.
- During authorized local closeout, enumerate every outgoing parent gitlink, integrate the final retaining upstream task history into permanent upstream `dev_local`, prove every outgoing gitlink contained, then advance parent `dev_local` and align the protected root. Cleanup consumes the same dual containment and never substitutes configured-origin recoverability.
