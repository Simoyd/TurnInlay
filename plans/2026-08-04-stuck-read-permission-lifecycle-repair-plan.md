# Stuck Read Permission Lifecycle — Simplified Repair Plan

Date: 2026-08-04

Status: **Plan v2 — CURRENT, implementation-ready, reduction-first. Existing dirty source is unvalidated and must be reduced before proof.**

Planning confidence: high. The reported behavior has three direct mechanisms: the tool callback's abort signal does not own the waiting Effect, reply settlement can separate request visibility from waiter completion, and Runtime does not immediately reload authoritative pending state after response or Stop. The implementation must repair only those mechanisms unless an earliest executable gate disproves this plan.

## Compaction And Supersession Lock

This file is the sole current implementation plan for this task.

- **Plan v2 supersedes Plan v1 and every generation-1/2/3 realization discussed or left dirty in this worktree.** Git history preserves that earlier evidence; it is not current implementation authority.
- After compact, compaction, resume, agent replacement, or context loss, reread this file in full before source work.
- The dirty candidate is evidence only. Do not preserve a mechanism merely because it is already edited.
- The latest user decision is reduction-first: keep the three direct repairs below and remove unrelated EventV2, V1/V2 mirroring, Runner, destructive-route, workflow-provider, protocol, and tombstone work unless Gate A, B, C, or the selected-sidecar proof demonstrates that exact need.
- No summary, review receipt, finding, or historical strategy can silently re-expand this plan.

## Decisions for Review

- **None.** The user explicitly selected the simplified implementation.

## Human Decisions

- **None.** If a focused executable gate proves that the three-owner design cannot satisfy the closed acceptance, stop with the evidence and smallest missing decision. Do not add architecture automatically.

## Blockers

- **None for implementation.** The worktree contains a broad unvalidated candidate; reducing it is Phase 1, not a blocker.

## Goal

Fix the stuck Read permission lifecycle so that:

1. Stop cancels the real permission-waiting tool Effect, not just its presentation;
2. an accepted/rejected permission or question always settles its exact waiter;
3. response and Stop immediately reload authoritative pending state so the next request or empty state appears without another prompt; and
4. a cancelled tool never executes after a late approval.

This is not a filesystem Read performance change and not a generic session/event-system redesign.

## Simplified Architecture — Exactly Three Owners

| Owner | Owns | Required behavior |
| --- | --- | --- |
| Tool execution owner | The current run's `AbortSignal` and the exact launched tool Effect | Pre-abort starts no work; later abort interrupts that Effect; post-permission execution cannot run afterward. |
| Pending interaction owner | Existing Permission/Question pending map entry plus Deferred | One terminal decision removes/claims the entry and settles the Deferred; reply events are observations, not correctness owners. |
| Runtime projection owner | Authoritative `/permission`, `/question`, transcript, and status reads reduced to existing singular public state | After response, reload permission+question. After Stop, reload transcript+status+permission+question once through the existing refresh coordinator. |

Secondary surfaces do not own correctness:

- SSE/EventV2 is a fast notification path, not the repair authority.
- Existing V1 persisted tool parts remain the selected OCA transcript truth.
- Experimental V2 tool mirroring is outside this repair.
- Control, composer, manager, HostBridge, unread state, and samples keep their current singular contracts.

## Locked Behavior

1. Keep public `PendingApproval` and `PendingQuestion` singular; no queue UI or plural public collection.
2. Keep OCA `Always` as sidecar `once` plus local reuse only for the same session/workspace storage identity, permission, and exact ordinal pattern sequence.
3. Preserve permission same-session reject-all, other-session isolation, and request-specific Question reject.
4. Preserve direct-over-routed precedence and current safe child filtering.
5. Use existing refresh generation, connection ownership, mutation ownership, and refresh coordination. Do not add another queue owner, permanent tombstones, persisted run identity, or modern protocol field.
6. Do not add polling, retry, general tool/approval timeout, watchdog, prompt-triggered refresh, or arbitrary iteration cap.
7. Do not change EventV2 core lifecycle, Runner state semantics, destructive part routes, provider model caching, workflow-provider behavior, or processor V1/V2 mirroring in this task unless a focused gate first proves one is required.
8. No visible UI change.

## Closed Acceptance

| ID | Requirement |
| --- | --- |
| `SIMPLE-PERM-01` | Aborting the exact tool callback while it waits on permission interrupts its Effect, removes the request, settles the callback, and never enters post-permission execution. |
| `SIMPLE-PERM-02` | Permission and Question reply/reject settle the captured Deferred exactly once even if terminal event publication is interrupted; the pending list no longer contains the request. |
| `SIMPLE-PERM-03` | Four concurrent external Reads can create four requests while one approval is shown; Stop leaves zero old requests, four terminal tool states, and no later target execution. |
| `SIMPLE-PERM-04` | After answering the first request, Runtime exposes the next authoritative request without another prompt, polling, reconnect, or unrelated event. |
| `SIMPLE-PERM-05` | After Stop, Runtime performs one authoritative transcript/status/permission/question repair; a later prompt cannot reveal a cancelled-run request, while a genuinely new request remains actionable. |
| `SIMPLE-PERM-06` | A removed request's late/duplicate action is not found or a no-op and cannot affect the current successor. Production-generated request IDs remain the supported assumption. |
| `SIMPLE-PERM-07` | Exact local `Always`, rejection, routed-child, singular API, and existing UI contracts remain unchanged. |
| `SIMPLE-PERM-08` | The exact committed upstream gitlink and aligned Runtime/SidecarEnsure pins pass selected current-RID sidecar proof; source/fake-server proof alone is supplemental. |

## Current Candidate Disposition

Use upstream base `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` and parent production base `29bec18accc96f3e983f6bb239c86f17f3fec2a5` as stable comparison points. Do not reset or discard unrelated work; reduce only this task's dirty changes.

### Keep or reimplement narrowly

- `packages/opencode/src/effect/bridge.ts`
  - one internal abort-aware Effect-to-Promise path;
  - no custom lifecycle service.
- `packages/opencode/src/session/tools.ts`
  - ordinary and MCP callbacks use the abort-aware path;
  - preserve `Tool.Context.abort` and current result/error mapping.
- `packages/opencode/src/tool/registry.ts`
  - keep only the nested plugin `ask` abort linkage if the ordinary plugin-tool path requires it.
- `packages/opencode/src/permission/index.ts`
  - one-winner pending-entry settlement and idempotent cleanup/disposal.
- `packages/opencode/src/question/index.ts`
  - the same narrow settlement shape for the reached sibling.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
  - use the existing refresh coordinator/application ownership to refresh both pending lists after response;
  - after Stop, request one transcript+status+permission+question authoritative refresh;
  - retain only the minimum existing stale-result fences and exact `Always` behavior.

### Remove this task's changes unless an executable gate promotes them

- `packages/core/src/event.ts` — restore baseline EventV2 behavior.
- `packages/opencode/src/provider/provider.ts` — remove task-specific fresh workflow-model behavior.
- `packages/opencode/src/session/llm.ts` — remove task-specific workflow approval/concurrency changes.
- `packages/opencode/src/session/processor.ts` — restore baseline processor terminal/V1/V2 behavior; do not retain the task-specific terminal state machine. Existing processor cleanup remains a regression surface, not a new owner.
- `packages/opencode/src/server/routes/instance/httpapi/handlers/session.ts` — remove task-specific permission/delete-part hardening from this repair.
- Runtime acquisition-token/success-watermark, permanent identity provenance, protocol, or alternate reducer machinery introduced only by the broad candidate — remove unless already required by an independent baseline caller. Prefer the existing refresh coordinator and one current ownership check.

If reduction reveals that a listed file has an independent pre-existing dirty change, preserve it and report the overlap; do not erase unrelated work.

## Earliest Executable Gates

Run these before broad diagnostics or adjacent lifecycle work.

### Gate A — Stop owns the real tool Effect

1. Start a tool Effect that publishes one permission request and waits on its Deferred.
2. Abort the exact callback signal.
3. Prove the callback settles, the request disappears, and a post-permission sentinel remains untouched.
4. Prove pre-abort publishes nothing and a late/repeated abort adds no second outcome.

Failure action: repair only the callback/bridge ownership. Do not add a timeout or change Runner/EventV2.

### Gate B — Reply cannot orphan the waiter

1. Fork Permission/Question ask and wait for request presence.
2. Begin reply/reject, block terminal event observation, and interrupt the reply fiber.
3. Prove the Deferred is terminal and the pending list is empty.
4. Cover permission once, same-session reject-all, safe Always matching, question reply/reject, disposal, and duplicate/unknown IDs.

Failure action: repair only pending-entry claim/settlement ordering. Events remain observational.

### Gate C — Runtime advances from route truth

1. Expose three ordered active-session requests through the existing fake server.
2. Answer the first and emit no unrelated event.
3. Prove Runtime refreshes both lists and publishes the second before the operation finishes.
4. Repeat for Question and for Stop with empty pending lists plus authoritative transcript/status repair.

Failure action: route the operation through the existing refresh coordinator. Do not add polling, another queue, EventV2 redesign, or request tombstones.

## Implementation Sequence

### Phase 0 — preflight and preserve evidence

1. Verify parent worktree/branch and upstream branch/status.
2. Capture parent and upstream task diffs for reduction reference.
3. Confirm no unrelated dirty changes are mixed into the listed files.

### Phase 1 — reduce before adding

1. Remove the explicitly excluded task changes.
2. Reduce Runtime to one existing refresh-coordinator path rather than parallel acquisition/reducer machinery.
3. Reinspect the resulting diff against this file's keep/remove tables before implementing anything new.

Phase 1 exit: the remaining production diff maps only to the three owners.

### Phase 2 — minimal upstream repair

1. Implement the abort-aware bridge and ordinary/MCP callback use.
2. Apply nested plugin ask linkage only if reached by that callback path.
3. Implement the narrow Permission/Question one-winner settlement and finalizer behavior.
4. Add only fixed, sanitized lifecycle evidence at these boundaries when existing logging cannot distinguish wait, abort, reply settlement, and callback exit.

### Phase 3 — minimal Runtime repair

1. After direct/routed approval or question response/reject, invoke one existing targeted refresh that loads both `/permission` and `/question`.
2. After successful Stop, invoke one existing refresh operation that covers transcript, status, permission, and question.
3. Apply through existing generation/connection/mutation fences and publish one coherent state change.
4. Drive exact local `Always` successors only from each fresh authoritative result; stop at the first nonmatching request or no removal progress.

### Phase 4 — QA, exact source intake, and handoff

1. Run Gates A, B, and C in order; repair only demonstrated failures.
2. Commit the clean upstream repair locally.
3. Record that exact gitlink and align Runtime/SidecarEnsure pins.
4. Build/stage the exact current-RID selected sidecar and run the four-Read Stop/new-request/queue proof.
5. Run focused upstream proof, parent build/fast tests, `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, and final hygiene.
6. Update current architecture/control/upstream investigation docs and this ledger.
7. Create the validated parent task-branch handoff commit. Publication remains deferred until explicitly authorized.

## Scope Guard And Expansion Options

Not current scope:

- generic EventV2 post-commit interruption or aggregate-wakeup redesign;
- Runner `Idle`/`Cancelling`, direct-client concurrent-submit, or general cleanup ownership redesign;
- processor V1/V2 dual-write atomicity, mirror state machine, or attachment projection policy;
- GitLab workflow-model caching/concurrency or workflow approval lifecycle;
- destructive `deletePart`/`updatePart` concurrency;
- modern route session/revision fields, request-ID tombstones, or fake forced-ID reuse;
- public plural queues, approval policy editing, broad grants, timeouts, retries, polling, watchdogs, or provider/LLM semantic evaluation.

Promote one item only when Gate A/B/C or the exact selected-sidecar proof fails because of that exact mechanism. Record the proof and obtain a new user decision before expansion.

## Proof Plan

### Upstream focused

- Gate A callback/bridge proof.
- Permission and Question Gate B files.
- Exact owning files after any failure.
- Upstream typecheck/build command exposed by the changed package.

### Parent deterministic

- three-request direct advancement without events;
- Stop empty pending sets plus transcript/status repair;
- stale pre-operation refresh cannot overwrite the operation-owned result;
- exact Always matching and first nonmatch;
- direct-over-routed precedence and one coherent notification.

### Selected current-RID artifact

1. Start four external-directory Reads.
2. Observe four sidecar requests and one singular actionable approval.
3. Invoke normal Runtime Stop.
4. Prove zero old requests, four terminal tools, and no later target execution.
5. Submit a new request and prove no old identity reappears.
6. Separately answer one of multiple requests and observe the next immediately.

### Broad validation

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `bash scripts/run-fast-tests.sh`
3. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeLifecycle"`
5. Final diff, conflict, secret/private-data, exact-pin/gitlink, and workspace-cleanliness review.

Windows original-session confirmation remains operator-owned and is not run from WSL.

## Flat Done Ledger

- [x] Preserve the incident evidence and separate permission lifecycle from filesystem performance.
- [x] Identify the three direct owners: tool Effect, pending entry/Deferred, Runtime authoritative projection.
- [x] Define reduction-first keep/remove boundaries for the existing dirty candidate.
- [x] Lock singular UI, exact local Always, no late execution, no polling/timeouts/protocol expansion.
- [x] Define Gates A, B, C and selected current-RID proof.
- [x] Supersede Plan v1 and generation-1/2/3 realization machinery.
- [ ] Reduce the dirty candidate to the three-owner architecture.
- [ ] Pass Gate A and retain only the proven abort-linkage source.
- [ ] Pass Gate B and retain only the proven pending-settlement source.
- [ ] Pass Gate C and retain only the proven Runtime refresh source.
- [ ] Commit the clean upstream source and align exact parent gitlink/pins.
- [ ] Pass selected current-RID, focused, broad, and hygiene validation.
- [ ] Update required docs and reconcile this ledger.
- [ ] Create validated upstream and parent local handoff commits.
- [ ] Operator: confirm the private original Windows session no longer freezes or resurfaces old approvals.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- |
| Broad dirty candidate | Simplified scope could be contaminated by historical realization | None; perform explicit reduction against keep/remove tables | pending; not a blocker | Phase 1 reduction before new source work or proof. |
| Exact future upstream SHA | Selected source/pin equality | No placeholder or old-artifact claim | pending; QA-owned after upstream commit | Commit clean upstream repair, then atomically align gitlink and pins. |
| Original Windows session | Exact private-incident confirmation | Deterministic selected-sidecar proof is product evidence but not private-session reproduction | pending; operator-owned, not local blocker | Operator retests after validated build. |
| Upstream publication | Later remote recoverability | Complete local upstream-plus-parent unit without publication | not requested; not a blocker | Publish only during later authorized closeout. |
| Real provider/LLM | None | Provider-free or deterministic test-provider proof | not applicable | Keep model-response evaluation out of scope. |
| Gate falsifies simple route | Closed acceptance cannot be met by three owners | No automatic architecture expansion | clear | Stop, record exact failure, and request the smallest user decision. |

## Implementation Handoff

Next primary action: **implementation** in `/home/operator/source/repos/worktrees/stuck-read-permission-plan` on `ai/stuck-read-permission-plan`, with upstream branch `avalonia/stuck-read-permission-lifecycle`.

Implementation must begin with Phase 1 reduction. The prior dirty source, previous plan version, investigation barriers, and historical review findings are not authority to retain EventV2, processor V1/V2, Runner, workflow-provider, destructive-route, protocol, tombstone, or alternate reducer machinery.

After compact, the implementation coordinator should identify this exact path and `Plan v2 — CURRENT` before dispatching source work.
