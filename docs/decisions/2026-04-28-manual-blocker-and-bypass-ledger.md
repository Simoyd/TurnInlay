# Manual Blocker And Bypass Ledger

Date: 2026-04-28

Status: Accepted

## Decision
Every work unit that requires an active dated plan under the proportional planning triggers in `AGENTS.md` must make manual decisions, unavailable resources, policy blockers, and bypass/fallback behavior explicit in that plan.

Agents must not quietly route around a requested requirement because a credential, tool, sidecar artifact, provider account, manual validation step, external mutation, or user decision is missing. If the agent cannot satisfy a write/handoff requirement exactly, it must record that fact in a `Manual Blocker And Bypass Ledger` before reporting status. Read-only investigations should report recommended ledger rows in the response instead of creating or editing plans.

The ledger is mandatory even when the agent believes a fallback is reasonable. A fallback is not completion unless the plan records that the fallback is explicitly accepted, validated, documented, and either matches the requested behavior or the user has accepted the narrower scope.

Manual QA from the user can resolve a ledger item only through the explicit checkpoint protocol in `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`. Casual conversation is not enough; direct acceptance of the named claim and scope is required.

## Required Ledger Shape
Active plans required by `AGENTS.md` must include this table, even when it is empty:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

If any row is not `None`, the coordinator must carry it into every substantive write-work status report and final handoff until resolved, explicitly out of scope, or accepted by the user as a changed requirement.

## Non-Negotiables
- Do not replace a requested runtime/artifact/provider/manual-proof requirement with fake-server, source-only, docs-only, or best-effort proof and call it complete.
- Do not use a fallback, bypass, capability gate, source-only path, dev-only path, skipped test, or local fixture as silent completion evidence.
- Do not downgrade a requirement from `blocked` to `done` because the workaround is directionally useful.
- Do not hide manual blockers in chat only. Put them in the active dated plan.
- Do not infer manual QA acceptance from casual mentions or from the user continuing the conversation. Ask the checkpoint directly and record the answer.
- If a required external mutation is outside this repo's write boundary, stop and record it as blocked with a handoff prompt for an outside-repo operator.
- If a needed credential or provider account is absent or fails, record the exact failing command/stage and what credential or provider state is needed.
- If a required sidecar artifact is missing, build or refresh the supported current-RID custom sidecar through the repo workflow when possible. If that fails, record the failure instead of accepting official sidecars or ambient executables.

## Status Reporting Rule
Every substantive status report for a work unit with a required active plan must include one of these statements:

- `Manual blocker/bypass ledger: clear.`
- `Manual blocker/bypass ledger: <N> open item(s).` followed by the concrete resource/decision and whether any fallback was used.

Clean completion wording is allowed only when the ledger is clear or every non-clear row is explicitly out of scope or accepted by the user as changed scope.

## Parallel Implementation Rule
Read-only subagents may share the coordinator's current repo state for audits.

Write-capable implementation agents must not share a worktree. Real parallel implementation requires separate agent threads, each with its own task worktree and task branch from the current local `dev_local`, a bounded file scope, a required active-plan ledger entry, validation expectations, and a local commit. Those branches may be temporarily broken while the agent works, but the handoff must not claim completion until the branch is validated, documented, and committed or explicitly reported as incomplete/blocked.

The coordinator owns integration. It must review each implementation branch, reconcile conflicts, rerun required validation, and update the manual blocker/bypass ledger before any explicitly authorized guarded closeout to local `dev_local`.

## Rationale
This repo has repeatedly hit layered-work failure modes where an agent made a reasonable local fallback, source-only proof, fake fixture, or docs note because the real runtime artifact, sidecar workflow, or manual validation boundary was not available yet. The fallback was useful, but later agents could mistake it for completion.

The ledger makes that boundary explicit and reviewable. It also gives the user a concrete decision queue instead of forcing them to infer which gaps are engineering work and which are manual/resource decisions.

The companion manual QA checkpoint decision lets user QA count as real evidence without weakening the ledger. It prevents both failure modes: silently treating unscoped QA as proof, and ignoring accepted user proof because the agent cannot personally reproduce a provider-backed scenario.

## Consequences
- Active plans become the durable place to look for manual blockers and bypasses.
- Status reports must reconfirm the ledger every work unit.
- Agents can still make progress behind capability gates or dev-only paths, but those paths must be labeled as incomplete, blocked, or accepted narrower scope until real proof exists.
- Parallel implementation can be real, but only through separate worktrees/branches and explicit integration, not by multiple writers mutating the same workspace.
