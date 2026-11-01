# Manual QA Acceptance Checkpoints

Date: 2026-04-28

Status: Accepted; evidence location aligned with direct-build policy 2026-11-01

## Decision

Conversational manual QA from the user is valid repo evidence when, and only when, it is converted into an explicit acceptance checkpoint and recorded durably in owning repository documentation, or an existing plan when the active role may maintain it. The checkpoint does not itself require a new formal plan or design switch.

Agents must not treat casual mentions such as "I've been using it" as automatic validation evidence. They must ask a direct checkpoint question before using manual QA to unblock implementation or remove fallback code:

```text
I am taking this conversation/manual QA as proof of:
- <specific claim>
- Scope covered: <covered scenarios>
- Scope not covered: <known unknowns>

Do you accept this as validation evidence for this implementation?
```

The user's answer must be explicit. If the user does not answer the checkpoint directly, the agent must not infer acceptance. The agent may continue unrelated work, defer the dependent change, or ask the checkpoint again later when it becomes blocking.

## Rules

- Manual QA acceptance is evidence, not a fallback. Once accepted for a named scope, agents should not preserve defensive fallback code solely because they personally lack provider credentials, local devices, or runtime conditions to repeat the manual proof.
- Manual QA acceptance is scoped. If the user accepts normal compaction proof but not repeated compaction, restore, overflow, or non-Windows proof, agents must not claim the unaccepted cases are validated.
- Manual QA acceptance must record the accepted claim, covered scope, uncovered scope, user confirmation state, and remaining next action. Use the owning docs' validation/acceptance record or an existing plan's ledger when the active role may maintain it.
- If the user rejects, ignores, or ambiguously answers the checkpoint, the dependency remains open. Agents must not code around the gap with silent compatibility layers or call the work complete.
- If accepted manual QA intentionally narrows validation scope, agents must document what will fail closed, remain unclaimed, or stay deferred.
- Manual QA can satisfy provider-backed, manual workflow, artifact behavior, or environment-specific validation when automated reproduction is impractical, but it cannot override filesystem write boundaries, branch/worktree policy, or sidecar-source provenance requirements.

## Rationale

This repo previously overcorrected from silent fake-server/source-only proof by treating unrecorded user QA as non-durable. That caused agents to preserve fallback behavior or block cleanup even when the user had already validated the feature manually.

The checkpoint protocol preserves completion integrity without forcing every provider-backed or manual UX proof into an automated harness. It makes the user's QA usable by future agents while keeping scope and unknowns explicit.

## Consequences

- Agents should ask concise checkpoint questions instead of demanding logs by default.
- Users can unblock runtime/provider/manual validation by explicitly accepting a scoped manual QA checkpoint.
- Future agents can rely on durably recorded manual QA acceptance, but only for the recorded scope.
- Work that depends on unaccepted manual QA remains blocked, incomplete, fail-closed, or out of scope until resolved.
