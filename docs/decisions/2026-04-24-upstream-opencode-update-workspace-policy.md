# Upstream OpenCode Update Workspace Policy

Date: 2026-04-24

Correction note, 2026-08-22: local implementation and parent commits remain unchanged, but ordinary agent integration now targets local `dev_local`. A final changed gitlink blocks that local closeout with an operator publication/durability handoff; intermediate changed-then-restored history does not. Publication language below is operator-owned, not implicit agent authority.

## Decision
Requests to update upstream OpenCode are still OpenCodeAvalonia write tasks. They must start in this repo's assigned exclusive task worktree and must end with a commit on this repo's task branch that records the upstream update through the `upstream/opencode` gitlink plus any required docs or plan notes.

Because `upstream/opencode` is a submodule, an upstream source edit uses two workspaces in one coordinated task:

- the OpenCodeAvalonia task worktree, which owns repo docs, plans, integration code, and the final handoff commit
- the `upstream/opencode` checkout initialized inside that same task worktree, which owns upstream OpenCode source edits and upstream OpenCode commits

Agents must not use the protected root checkout's `upstream/opencode` directory, another task's initialized submodule checkout, or any other upstream workspace to make or commit upstream changes for the current task.

If the upstream update only advances the submodule pointer to an existing upstream commit or release, no upstream source commit is needed, but the pointer advance still must be committed in this repo's task branch with the rationale and validation notes.

If the upstream update edits OpenCode source, first create the local upstream submodule commit inside the task worktree's `upstream/opencode` checkout on a task-scoped `avalonia/...` branch, then create a local parent OpenCodeAvalonia candidate commit recording that clean gitlink and aligned source pins. SidecarEnsure and tests run from that committed local parent candidate without publishing the upstream branch. The parent record must document the upstream commit hash, branch/base, reason for the change, and validation performed.

For upstream source edits, `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` is the locked publication process. Local implementation and validation do not publish. A later bare `push it` or explicit merge-to-dev request authorizes the closeout owner to publish the exact clean task-scoped `avalonia/...` branch to `Simoyd/opencode` when required for outgoing gitlink fetchability, verify every outgoing gitlink, and only then update the parent `origin/dev`.

No push request, missing publication credentials, unavailable publication network access, or absent remote reachability is a blocker during local implementation. The worker must continue through the complete parent integration, required sidecar proof, final validation, and local parent handoff commit; those publication concerns become active only after authorized closeout begins.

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
- For an upstream source edit, commit the upstream OpenCode change inside the task worktree's submodule checkout first, then commit the parent repo gitlink plus aligned pins/docs/plan updates locally and validate from that parent candidate. Do not publish merely to unlock local build/test.
- Do not stop after the upstream source commit or classify deferred publication as `Blocked`/`Incomplete`. Finish all controlled parent callers, contracts, tests, docs, sidecar intake proof, validation, and local commits required by the requested unit.
- The generic upstream `/commit` command creates a local commit only. It must not publish by itself or replace the authorized closeout publication/reachability gate; `PublishCurrent` remains an optional explicit publication action, not a prerequisite for local validation.
- For an upstream source edit consumed by `OpenCodeAvalonia.Runtime`, record the source-vs-artifact matrix required by the upstream runtime artifact intake gate.
- Before marking such work complete, prove the supported sidecar artifact includes the upstream change, or document and implement capability-gated/fail-closed behavior for sidecars that do not include it.
- When the user asks to upgrade upstream to a release, rebase or port fork changes onto that release line before claiming the upgrade is complete. Do not separately bump the supported custom sidecar to a newer release while leaving the source gitlink on an older fork lineage unless no product code depends on the older-lineage fork changes.
- Record the upstream commit hash and the parent repo commit hash in the final response for any completed upstream update.
- During authorized merge-to-dev closeout, run final validation before any upstream publication. Then enumerate every `upstream/opencode` gitlink in the outgoing parent history, publish the exact final clean task-scoped branch when any are local-only, verify all outgoing gitlinks are reachable from approved `origin/avalonia/...` refs, and only then push the parent branch. If publication fails, preserve the task worktree and report the failure using the 2026-04-28 decision's ledger.
- Before protected-root fast-forward when `origin/dev` selects a changed gitlink, initialize the root submodule when needed, then explicitly fetch and verify that exact commit from an approved task branch. After parent fast-forward, align with `--no-fetch`. Never rely on another worktree's submodule object store or an implicit post-fast-forward fetch.
- Before task-worktree submodule deinitialization/removal, clear a workflow-owned proof namespace, explicitly fetch every configured-fork head there, and prove every local upstream branch tip is reachable from that fresh namespace rather than trusting configured/stale remote-tracking refs. Preserve the worktree and report unrecoverable branches instead of deleting local-only source. Cleanup also requires the protected root to remain clean on ancestor local `dev` before worktree removal or post-cleanup alignment.
- Do not push the OpenCodeAvalonia parent task branch unless the user's instruction authorizes that specific parent branch push or the documented merge-to-`origin/dev` flow authorizes the parent repo update. The 2026-04-28 decision authorizes only the narrow upstream submodule branch push to `Simoyd/opencode` for gitlink fetchability.
