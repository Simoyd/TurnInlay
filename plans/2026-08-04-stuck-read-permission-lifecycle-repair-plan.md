# Stuck Read Permission Lifecycle — Simplified Repair Plan

Date: 2026-08-04

Status: **Plan v2 — CURRENT. The first complete QA candidate was reopened by the consolidated review wave. Nested-plugin proof and the composed Controls publication-order repair now pass focused proof at upstream `8befb640f9a903576f4c9586ed49fc813ade60f1`; exact-gitlink selected-artifact and broad reproof are in progress. Windows operator confirmation and publication remain outside local completion.**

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

- **None for local QA completion.** The original private Windows-session confirmation remains operator-owned, and publication is not requested; neither blocks the validated local handoff.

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
- [x] Reduce the dirty candidate to the three-owner architecture.
- [x] Pass Gate A and retain only the proven abort-linkage source.
- [x] Pass Gate B and retain only the proven pending-settlement source.
- [x] Pass Gate C and retain only the proven Runtime refresh source.
- [x] Commit the clean upstream source and align exact parent gitlink/pins.
- [x] Pass selected current-RID, focused, broad, and hygiene validation.
- [x] Update required current-state, control-contract, upstream-investigation docs and reconcile this ledger with actual evidence.
- [x] Create the first validated upstream and parent local handoff commits.
- [x] Close `QA-PROOF-01` with actual ToolRegistry-to-SessionTools nested-plugin abort proof and additive upstream commit `8befb640f9a903576f4c9586ed49fc813ade60f1`.
- [x] Close the focused `CONTROLS-QA-01` composed publication-order mechanism and all reached coordinator siblings.
- [x] Repair current-state, sidecar decision evidence labeling, and Plan v2 routing for `QA-RUNTIME-DOC-01` provisionally before exact-artifact reproof.
- [ ] Commit the refreshed parent gitlink/pins and candidate source/tests/docs needed for SidecarEnsure.
- [ ] Reprovision and reprove the exact selected current-RID artifact plus affected and broad suites.
- [ ] Reconcile final Plan v2 evidence, docs maintenance, hygiene, final additive commit, and clean whole-QA handoff.
- [ ] Operator: confirm the private original Windows session no longer freezes or resurfaces old approvals.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- |
| Broad dirty candidate | Simplified scope could be contaminated by historical realization | None; perform explicit reduction against keep/remove tables | resolved | Final source maps only to exact tool Effect abort, Permission/Question map-plus-Deferred settlement, and existing Runtime refresh coordination. |
| Exact future upstream SHA | Selected source/pin equality | No placeholder or old-artifact claim | in progress | Upstream branch is clean at `8befb640f9a903576f4c9586ed49fc813ade60f1`; parent gitlink, Runtime pin, and SidecarEnsure pin are aligned in the candidate. The selected app-local artifact still requires reprovision/reproof from the committed parent candidate. |
| Original Windows session | Exact private-incident confirmation | Deterministic selected-sidecar proof is product evidence but not private-session reproduction | pending; operator-owned, not local blocker | Operator retests after validated build. |
| Upstream publication | Later remote recoverability | Complete local upstream-plus-parent unit without publication | not requested; not a blocker | Publish only during later authorized closeout. |
| Real provider/LLM | None | Provider-free or deterministic test-provider proof | not applicable | Keep model-response evaluation out of scope. |
| Gate falsifies simple route | Closed acceptance cannot be met by three owners | No automatic architecture expansion | clear | Stop, record exact failure, and request the smallest user decision. |
| Required fast suite | Final broad validation and local parent handoff | None; do not skip, quarantine, weaken, or claim the suite | resolved through admitted current-test repair | `CONTROLS-FAST-01` now distinguishes synchronous callback re-entry from post-callback pending publication inside the existing coordinator; exact, sibling-class, matching slow-risk, and final fast proof pass. |
| Consolidated QA review wave | Nested plugin, composed Controls transition, and current documentation authority | None; repair all three in one QA packet | in progress | Plugin exact/focused proof and upstream commit pass; composed Controls exact/siblings/class pass after retaining result acceptance separately from exact publication completion; selected-artifact and broad reproof remain. |

## QA Evidence — 2026-08-05

- Gate A: `bun test test/session/tools-abort.test.ts --timeout 30000` passed 2 tests/13 assertions. Gate B focused upstream matrix passed 103 tests/191 assertions; terminal-publication interruption and accepted disposal/reload proofs passed. Final upstream focused suite passed 103/103 after formatting; current-platform build and binary smoke passed.
- Direct upstream `bun run typecheck` remains **failed** with nine inherited errors in untouched files/tests (ACP/event, stream transport, TUI SDK context, MCP, task tool, two HTTP SDK signal cases, and two compaction processor-shape cases). Owned-file type errors were repaired; current-platform build and focused source tests are the supported candidate proof. No untouched typecheck file was edited.
- Gate C passed 7/7 initially and again after QA repair (final rerun 638 ms). The first `RUNTIME-CURRENT-01` proof returned the resolved first approval; narrow serialization of only exact approval/question response fanout/merge repaired it. An over-broad Stop lock timed out at the unchanged 90-second watchdog and was removed.
- Selected-sidecar attempts retained for failure accounting: attempt 1 let a non-tool title request consume the scripted response; attempt 2 created four tools but the permission diagnostic did not report four; attempt 3 proved that diagnostic count was zero; attempt 4 passed four-request Stop but timed out on the same unsuitable counter during two-request advancement. The transferred revision-count test then failed because its provider matched the historical Stop prompt before the current prompt, and after that repair failed because old and legitimately approved new requests shared sentinel files. Both harness defects were corrected without changing production ownership.
- Final exact selected-sidecar proof passed 1/1 in 2 seconds after the final Runtime repair. The app-local `linux-x64` stamp identifies `1.16.2-avalonia.dev`, parent gitlink/upstream source `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee`, executable `opencode`, and normalized selected-source build provenance. The proof observed four authoritative Permission revisions/four Read activities/one singular approval, Stop to Ready, four terminal old activities, zero old pending interactions, no old sentinel execution, a later two-request turn, immediate successor after one approval, execution of only that approved new Read, and no execution of the still-pending second Read. PATH was poisoned and source-launch/upstream-root substitution disabled, excluding fake, official, ambient, and source-checkout substitution.
- Broad QA first found nine Runtime failures. Two were production closure gaps inside the existing Runtime owner: interaction-only refresh did not reapply cached status, and restored presentation could clear locally despite an attached authoritative request. Seven were stale synchronous-refresh harness expectations. Focused reruns passed 6/9 then 3/3; the original nine are all dispositioned. One prior parallel .NET run's `OpenCodeAvalonia.Controls.dll` lock `IOException` remains classified as an avoided overlapping-command artifact; all continuation commands were serial.
- The pre-Controls solution build passed with 0 warnings/errors in 4.13 seconds. The pre-repair `Risk=RuntimeSidecar` passed 69/69 in 1m04s and `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds. Windows `Risk=RuntimeWslLifecycle` and the private original Windows session were **not run** from WSL and remain operator-owned.
- The first required fast suite **failed** after Runtime passed 1,406 with 8 expected skips: existing Controls test `NotificationCompletionCanDelayTheLatestSuccessorWithoutPublishingStaleText` failed in the broad run and exact rerun (0/1, 47 ms), observing two render starts instead of one. This was the admitted `CONTROLS-FAST-01` starting issue; it did not count as a failed QA completion attempt.
- `CONTROLS-FAST-01` root cause was local lifecycle/order ambiguity in the existing slot owner: `GetOrSchedule` admitted a successor whenever idle without distinguishing synchronous `_renderAvailable` callback re-entry from a later update while the exact publication completion remained pending. The repair retains the coordinator, gate, slot, completion callback, and coalescing; it records callback thread ownership around the synchronous notification in `try/finally`, permits only that callback's synchronous re-entry, and otherwise waits for completion. The original exact test passed 1/1 in 45 ms (29.494-second final supervised route), and the full coordinator class passed 14/14 in 397 ms (10.313-second final route), covering reentrant second-then-third ordering, coalescing, stale results, accepted/pending publication, clear/remove, trim pressure, lifetime/epoch, and slot incarnation.
- Matching `Risk=TranscriptRendering` passed 124/124 in 22 seconds (32.427-second final helper route). Final solution build passed with 0 warnings/errors in 3.998 seconds. Final canonical fast passed 2,501 with 8 expected Windows/platform skips in 2m49.773s. Final `Risk=RuntimeSidecar` passed 69/69 in 1m01s (1m13.440s helper route), and final `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds (44.725-second helper route). Every command ran serially.
- Final artifact inspection reconfirmed app-local and cache stamps plus detached authority for `linux-x64`, exact dev identity `1.16.2-avalonia.dev`, normalized selected source and parent gitlink `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee`, executable `opencode`, and matching selected executable digest. Runtime/SidecarEnsure pins, current contract/reference/decision wording, and upstream checkout remain aligned to that exact commit. Ignored build, test, and sidecar outputs are classified as reproducible validation artifacts and are not handoff files.

## Local QA Handoff

The prior local QA candidate at parent `1805cbcdb242a0871c8eb7fef2eae7bf6532e8f6` and upstream `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee` was reopened by the complete review wave. The active repair remains in `/home/operator/source/repos/worktrees/stuck-read-permission-plan` on `ai/stuck-read-permission-plan`, with clean upstream branch `avalonia/stuck-read-permission-lifecycle` now at `8befb640f9a903576f4c9586ed49fc813ade60f1`. Final parent candidate, selected-artifact reproof, broad validation, evidence reconciliation, and clean handoff remain in progress. Publication, merge, protected-root synchronization, cleanup, Windows interop, and interactive UI launch were not requested or performed.

The implementation remains the reduction-first Plan v2 shape: exact tool Effect abort ownership, Permission/Question map-plus-Deferred settlement, existing Runtime refresh coordination, and the separately admitted local Controls publication-order repair. No EventV2, processor V1/V2, Runner, workflow-provider, destructive-route, protocol, tombstone, timeout, retry, polling, alternate reducer, second render coordinator, or fallback mechanism was added.
