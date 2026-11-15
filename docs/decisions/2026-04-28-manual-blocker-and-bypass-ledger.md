# Manual Blocker And Bypass Ledger

Date: 2026-04-28

Status: Accepted; evidence location aligned with direct-build policy 2026-11-01

## Decision
Every work unit must make completion-affecting manual decisions, unavailable resources, policy blockers, and bypass/fallback behavior explicit. Follow `AGENTS.md` for formal planning and active-role ownership; encountering one of these conditions does not itself require a plan or design switch.

Agents must not quietly route around a requested requirement because a credential, tool, sidecar artifact, provider account, manual validation step, external mutation, or user decision is missing. Record the facts in relevant owning repository documentation and summarize them in the handoff, or use an existing plan's `Manual Blocker And Bypass Ledger` when the active role may maintain it. Read-only investigations report the evidence in the response without writing files.

The evidence is mandatory even when the agent believes a fallback is reasonable. A fallback is not completion unless the record establishes that it is explicitly accepted, validated, documented, and either matches the requested behavior or the user has accepted the narrower scope. Do not create a formal plan under another name to satisfy this evidence requirement.

Manual QA from the user can resolve a ledger item only through the explicit checkpoint protocol in `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`. Casual conversation is not enough; direct acceptance of the named claim and scope is required.

## Evidence Record
Formal plans include this ledger when authored or maintained by an allowed role. Outside formal planning, use the same relevant facts in the owning docs; a new plan or standalone ledger file is not required. A short clear-status statement is enough when there are no items.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

If any row is not `None`, the coordinator must carry it into every substantive write-work status report and final handoff until resolved, explicitly out of scope, or accepted by the user as a changed requirement.

## Non-Negotiables
- Do not replace a requested runtime/artifact/provider/manual-proof requirement with fake-server, source-only, docs-only, or best-effort proof and call it complete.
- Do not use a fallback, bypass, capability gate, source-only path, dev-only path, skipped test, or local fixture as silent completion evidence.
- Do not downgrade a requirement from `blocked` to `done` because the workaround is directionally useful.
- During write work, do not hide manual blockers in chat only. Record them in owning docs or an existing plan when the active role may maintain it; summarize them in the handoff.
- Do not infer manual QA acceptance from casual mentions or from the user continuing the conversation. Ask the checkpoint directly and record the answer.
- If a required external mutation is outside this repo's write boundary, stop and record it as blocked with a handoff prompt for an outside-repo operator.
- If a needed credential or provider account is absent or fails, record the exact failing command/stage and what credential or provider state is needed.
- If a required sidecar artifact is missing, build or refresh the supported current-RID custom sidecar through the repo workflow when possible. If that fails, record the failure instead of accepting official sidecars or ambient executables.

## Status Reporting Rule
Every substantive status report for a work unit with completion-affecting blocker/bypass evidence must include its current status, for example:

- `Manual blocker/bypass ledger: clear.`
- `Manual blocker/bypass ledger: <N> open item(s).` followed by the concrete resource/decision and whether any fallback was used.

Clean completion wording is allowed only when the ledger is clear or every non-clear row is explicitly out of scope or accepted by the user as changed scope.

## Parallel Implementation Rule
Read-only subagents may share the coordinator's current repo state for audits.

Concurrent implementation writers must not share a worktree. Real parallel implementation requires separate agent threads, task worktrees/branches, bounded scope, recorded ownership/evidence, phase-appropriate proof, and safe local commits. Sequential transfer of one assigned workspace is allowed after terminal/quiescent ownership preflight. A coordinated source handoff identifies required QA starting issues and unrun proof, not final acceptance. Direct build/QA still requires validation, docs and a local commit, or explicit incomplete/blocked reporting.

The coordinator owns integration and same-prompt worker cleanup. It reviews each branch, preserves history while resolving conflicts in the retained task, proves the combined candidate for its phase, reconciles blockers/evidence, and removes its terminal worker allocations through the guarded `--into-task` route before handoff. This standing worker-only authority does not wait for, or authorize, separately requested `dev_local` closeout. A failed safety guard leaves an explicit cleanup blocker, not a hidden leftover.

## Rationale
This repo has repeatedly hit layered-work failure modes where an agent made a reasonable local fallback, source-only proof, fake fixture, or docs note because the real runtime artifact, sidecar workflow, or manual validation boundary was not available yet. The fallback was useful, but later agents could mistake it for completion.

The ledger makes that boundary explicit and reviewable. It also gives the user a concrete decision queue instead of forcing them to infer which gaps are engineering work and which are manual/resource decisions.

The companion manual QA checkpoint decision lets user QA count as real evidence without weakening the ledger. It prevents both failure modes: silently treating unscoped QA as proof, and ignoring accepted user proof because the agent cannot personally reproduce a provider-backed scenario.

## Consequences
- Owning docs or maintainable existing plans hold durable manual-blocker and bypass evidence; their location does not force a design phase.
- Status reports must reconfirm the ledger every work unit.
- Agents can still make progress behind capability gates or dev-only paths, but those paths must be labeled as incomplete, blocked, or accepted narrower scope until real proof exists.
- Parallel implementation can be real, but only through separate worktrees/branches and explicit integration, not by multiple writers mutating the same workspace.
