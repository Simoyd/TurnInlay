# Stuck Read Permission Lifecycle — Simplified Repair Plan

Date: 2026-08-04

Status: **Plan v2 — LOCAL QA COMPLETE AFTER COUNTED CONTROLS REVIEW REPAIR. Upstream source remains clean at `b3b75ad85bd72f47922da996184b27e46a02e531` on selected v1.18.13 base `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`; two-parent latest-`origin/dev` integration commit `11c983be71796425c674493d0ac24ead73b48642`, additive proof repair `856267013e2fc5fbeee40e3603c60141e31802d2`, exact-artifact evidence, and accepted Runtime/upstream proof remain unchanged. The complete post-integration review disproved the first completion claim only at the Controls publication-order boundary; additive production repair `a41c34b1` and deterministic proof/harness repair `907098ba` close that finding with exact and affected serialized validation. Every earlier v1.16 source/artifact result below is historical only. Windows operator proof and publication remain not run/not requested and do not block this local handoff.**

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

Integration continuation authority: preserve the three-owner Plan v2 mechanism and the sole-slot Controls repair while integrating the current latest architecture from parent `4451f0e54d45803886309921d1d56aa36a5add2d`. The selected source is additive upstream commit `b3b75ad85bd72f47922da996184b27e46a02e531`, directly based on `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`; the old 1.16 comparison points and proof remain chronology only and cannot satisfy current artifact acceptance.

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

The first closure block records the earlier 1.16 logical attempt and is historical after the selected-source integration. The continuation items beginning with the latest-parent integration are the current completion ledger.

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
- [x] Commit the refreshed parent gitlink/pins and candidate source/tests/docs needed for SidecarEnsure at parent candidate `faa21556d6d77a1539b1bebebf30c00a4f76bb92`.
- [x] Reprovision and reprove the exact selected current-RID artifact plus affected and broad suites.
- [x] Reconcile final Plan v2 evidence, docs maintenance, hygiene, final additive docs commit, and clean whole-QA handoff.
- [x] Integrate latest parent architecture from `4451f0e54d45803886309921d1d56aa36a5add2d` without restoring rejected 1.16 Runtime machinery.
- [x] Advance upstream source, parent gitlink, Runtime pin, SidecarEnsure pin, and current source docs to additive v1.18.13 commit `b3b75ad85bd72f47922da996184b27e46a02e531`.
- [x] Re-run the integrated focused Runtime route-truth matrix (11/11), stale/response ownership matrix (9/9), and complete Controls coordinator class (15/15).
- [x] Create the two-parent local parent merge/integration candidate from parents `c2c384cc61669ccae9688223096bfde178e609eb` and `4451f0e54d45803886309921d1d56aa36a5add2d`.
- [x] Force-provision and record the committed exact `b3b75ad8` current-RID artifact, detached authority, stamps, and byte agreement.
- [x] Pass the selected-sidecar four-Read Stop/new-turn/successor proof and current atomic Task parity.
- [x] Pass focused identity/provenance, solution build, canonical fast, TranscriptRendering, RuntimeSidecar, and RuntimeLifecycle validation on the final tree.
- [x] Reconcile current docs, exact artifact manifest, final history/diff/hygiene, additive parent handoff commit, and clean parent/upstream status.
- [x] Record the complete post-integration Controls review disproof as counted failure 1 in strategy generation 1, close logical attempt 1, and begin logical attempt 2 on the coordinator's existing-slot direct route.
- [x] Add the exact acceptance-before-delayed-publication regression and repair completed-result/publication cleanup so whichever of acceptance or exact completion occurs second clears the retained publication identity.
- [x] Pass the repaired exact test, complete coordinator class, `Risk=TranscriptRendering`, canonical fast suite, and serialized solution build without touching Runtime, upstream, or selected-sidecar mechanisms.
- [x] Create additive Controls source/test repair commit `a41c34b1` and reconcile the final Plan v2 evidence additively.
- [x] Replace the regression's finite no-start observation with deterministic existing-slot operation proof, repair the two directly reached compaction test-harness synchronization failures, and commit additive test proof `907098ba`.
- [ ] Operator: confirm the private original Windows session no longer freezes or resurfaces old approvals.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- |
| Broad dirty candidate | Simplified scope could be contaminated by historical realization | None; perform explicit reduction against keep/remove tables | resolved | Final source maps only to exact tool Effect abort, Permission/Question map-plus-Deferred settlement, and existing Runtime refresh coordination. |
| Exact final upstream SHA | Selected source/pin equality | No placeholder or old-artifact claim | resolved | Upstream branch, parent gitlink, Runtime pin, SidecarEnsure pin, normalization schema 2 stamps, detached authority, and byte-identical cache/cumulative-app/DebugHost artifacts identify `b3b75ad85bd72f47922da996184b27e46a02e531`. |
| Original Windows session | Exact private-incident confirmation | Deterministic selected-sidecar proof is product evidence but not private-session reproduction | pending; operator-owned, not local blocker | Operator retests after validated build. |
| Upstream publication | Later remote recoverability | Complete local upstream-plus-parent unit without publication | not requested; not a blocker | Publish only during later authorized closeout. |
| Real provider/LLM | None | Provider-free or deterministic test-provider proof | not applicable | Keep model-response evaluation out of scope. |
| Gate falsifies simple route | Closed acceptance cannot be met by three owners | No automatic architecture expansion | clear | Stop, record exact failure, and request the smallest user decision. |
| Required fast suite | Final broad validation and local parent handoff | None; do not skip, quarantine, weaken, or claim the suite | resolved through admitted current-test repair | `CONTROLS-FAST-01` now distinguishes synchronous callback re-entry from post-callback pending publication inside the existing coordinator; exact, sibling-class, matching slow-risk, and final fast proof pass. |
| Consolidated QA review wave | Nested plugin, composed Controls transition, and current documentation authority | None; repair all three in one QA packet | resolved | Plugin exact/focused proof, composed Controls exact/siblings/class proof, current docs/routing/pin agreement, selected-artifact proof, and all required broad suites pass. |
| Post-integration Controls publication-order review | A successor must not begin after completed-result acceptance but before the exact publication callback completes | None; retain identity in the existing slot and clear it when acceptance and exact completion have both occurred | resolved in logical attempt 2 after counted failure 1 | Additive production repair `a41c34b1` and proof/harness repair `907098ba`; exact 1/1, coordinator 16/16, TranscriptRendering 126/126, canonical fast 2,542 passed with 8 expected platform skips, and solution build 0 warnings/errors. |
| Final fast compaction harness failures | Broad proof must await authoritative recalled-model and realized-layout state rather than fixed startup delay | Repository-standard model predicates plus four-layout-pass recalled-visual settle; no product fallback | resolved | The first failure reproduced in exact isolation, passed after repair, and then exposed the adjacent same-mechanism sibling; the consolidated exact pair passed 2/2 and final fast passed 2,542 with 8 expected platform skips. |

## Post-Integration Controls Review Repair — 2026-08-05

- Failure accounting: parent `7bf0e08f0bb0ebf724e638f117c7b129635af9a2` was the first complete post-integration owner claim. One complete three-boundary review wave found no upstream lifecycle/atomic-tool, proof/docs/Git, or Runtime gap, but the Controls boundary directly disproved the locked publication-order invariant. This is counted failure 1 in strategy generation 1; logical attempt 1 is closed. Logical attempt 2 used the coordinator's existing slot and selected direct state-lifecycle correction; no repeated-failure investigation or new mechanism was admitted.
- Root cause: `CompleteRender` established completed-result/publication identity, but successful `TryAcceptCompletion` immediately cleared every completed field before `OpenCodeControl`'s later dispatcher-posted exact `Complete(...)`. Because `HasPendingPublication` derives from those fields, normal and stale-completion successor admission could treat the interval as publication-complete and start expensive Markdown work early.
- Corrected lifecycle: completed-result acceptance and exact publication completion remain independent facts in the sole existing render slot. `TryAcceptCompletion` retains completed publication identity when exact completion is still pending. `Complete(true)` records exact completion. Whichever event occurs second clears the completed publication fields. Existing synchronous same-thread `_renderAvailable` callback re-entry remains the only pre-completion successor route; `Complete(false)` retains rejection, accepted-presentation removal, latest-slot removal, and cleanup behavior. No queue, service, coordinator, timer, timeout, retry, fallback renderer, public API, or lifecycle owner was added.
- Exact regression `AcceptedCompletionWaitsForExactPublicationBeforeStartingLatestSuccessor` follows production order: render completion, successful acceptance, delayed exact completion, successor offer, no successor operation/publication, exact completion, then one successor start and current-only acceptance. It first failed on the inherited candidate 0/1 in 155 ms by observing `# latest` start early. The first repaired-tree route failed at compile time on a local pattern-variable shadow and was immediately corrected without changing the causal strategy. Initial repaired proof passed 1/1 in 185 ms; the final deterministic existing-slot-operation proof passed 1/1 in 84 ms. Existing class coverage supplies completion-before-acceptance proof through callbacks that call `Complete(true)` before later successful acceptance.
- Final focused/affected proof passed on the repaired source and deterministic test: complete coordinator class 16/16 in 376 ms; sidecar-aware `Risk=TranscriptRendering` 126/126 in 21 seconds after verifying the existing app-local sidecar was current; canonical fast 2,542 passed with 8 expected platform skips; serialized solution build succeeded with 0 warnings/errors in 4.92 seconds. Additive production repair is `a41c34b1`; deterministic test/harness repair is `907098ba`.
- Broad-proof repair chronology: the first post-hardening fast run failed `DescriptorArchiveRestoresNestedPromptWorkingFinalAndToolPresentation` because recalled model data had arrived but its visual subtree had not completed layout; exact rerun failed again, then passed after authoritative initial-model readiness plus the adjacent repository-standard four-layout-pass settle. The next full run exposed `RepeatedCompactionRendersPredecessorNestedAndNewestSummaryTopLevelExactlyOnce` reading zero initial rows after a fixed startup delay. Replacing that delay with the exact three-row readiness predicate made the consolidated pair pass 2/2 in 2 seconds; the next canonical fast run passed completely. These were test-harness synchronization repairs only, not production or strategy failures.
- Whole-unit scope check: the repair changes the existing coordinator, its focused regression, and only the two directly reached compaction test synchronization points before this evidence update. Consumer ordering, accepted presentation continuity, stale suppression, coalescing, clear/remove, epoch/lifetime/slot identity, fallback, trim, Runtime, upstream, sidecar pins/artifacts, and exact 1.18.13 proof remain unchanged. RuntimeSidecar and RuntimeLifecycle were not rerun because no edit reached those accepted mechanisms. Windows lifecycle/UI/private-session checks remain operator-owned and were not run from WSL. No push, remote-dev merge, protected-root mutation, upstream mutation, artifact rebuild, or cleanup occurred.

## Current Selected v1.18.13 Integration QA Evidence — 2026-08-05

- Parent integration commit `11c983be71796425c674493d0ac24ead73b48642` has exactly parents `c2c384cc61669ccae9688223096bfde178e609eb` and `4451f0e54d45803886309921d1d56aa36a5add2d`. Its tree preserved latest-dev Runtime/provider/catalog/atomic Task/event/normalization behavior plus the three-owner permission lifecycle and sole-slot Controls repair. Additive commit `856267013e2fc5fbeee40e3603c60141e31802d2` restores the selected-sidecar four-Read proof omitted during file-level integration and replaces two post-Stop `Ready`/delay test races with deterministic event/result fences; production source was unchanged.
- Final focused parent proof passed: Runtime direct/routed response, Stop, SSE fanout, exact Always nonmatch/no-progress, direct-question blocking, stale refresh, cancellation/reuse, and response ownership 19/19 in 1 second; the complete Controls publication coordinator passed 15/15 in 408 ms; SidecarEnsure identity/provenance passed 350 with one expected Windows-only skip in 16 seconds.
- Forced normalized selected-source provisioning passed from committed gitlink `b3b75ad85bd72f47922da996184b27e46a02e531` with Bun 1.3.14. The current artifact is `1.18.13-avalonia.dev`, portable RID `linux-x64`, executable `opencode`, size `180783232`, mode `0755`, SHA-256 `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187`, identity hash `8D28D29C0B5D2116794924B8CAE3AA0D20E91481D06D8BE4902B72B97FB1AB3F`, normalization schema 2, and authoritative workspace `packages/opencode`. Cache, cumulative app, and DebugHost executable bytes agree; their stamps and detached authorities identify the same source/version/RID/hash.
- Exact selected-sidecar four-Read/Stop/new-turn/successor proof passed 1/1 in 4 seconds. It observed four authoritative interaction revisions and four Read activities behind one singular approval, Stop to zero old interactions and four terminal tool states without old sentinel execution, then a fresh two-request turn where the first approval exposed its successor before return and only the approved Read executed. PATH was poisoned and source-launch/upstream-root substitution disabled by the test.
- Exact selected-sidecar atomic Task receipt/resume/isolation/pagination parity passed 1/1 in 6 seconds, supplementing the preserved upstream `ToolCallSlot`/Task-admission source and combined lifecycle/atomic proof.
- Final serialized validation: solution build passed with 0 warnings/errors in 4.68 seconds; the first canonical fast run failed 1 after 1,438 Runtime passes because a latest-dev test used already-true `Ready` as a post-event fence; exact repaired siblings passed 2/2 in 511 ms and the full fast suite reproved 2,541 passed with 8 expected platform skips; `Risk=TranscriptRendering` passed 125/125 in 21 seconds; `Risk=RuntimeSidecar` passed 71/71 in 1 minute 45 seconds; `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds. All commands ran serially through repository routes.
- Final docs maintenance passed `git diff --check`, the Markdown conflict-marker scan, local-link validation, targeted pending-gate/current-identity/old-identity scans, gitlink/Runtime/SidecarEnsure agreement, exact ignored-artifact manifest verification, and high-confidence outgoing secret-pattern scans. The remaining v1.16 matches occur only in the explicitly historical sections below.
- Windows `Risk=RuntimeWslLifecycle`, the private original Windows session, and interactive UI were not run from WSL and remain operator-owned. Real-provider/model-response evaluation is not applicable. No push, remote-dev merge, protected-root mutation, cleanup, compatibility shim, fallback, retry, polling, timeout, protocol, EventV2/Runner/processor redesign, or alternate owner was introduced.

### Current ignored selected-artifact manifest

These generated proof artifacts are retained in the assigned worktree and intentionally ignored, not parent commit inputs or release payloads. Provenance is committed parent gitlink/source `b3b75ad85bd72f47922da996184b27e46a02e531`, exact dev version `1.18.13-avalonia.dev`, portable RID `linux-x64`, forced normalized selected-source provisioning, and the bytes/stamps inspected after DebugHost staging.

| Path | Kind/mode | Size | SHA-256 | Intended status |
| --- | --- | ---: | --- | --- |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187` | ignored selected-source cache proof; retain |
| `artifacts/opencode-sidecars/dev/1.18.13-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | regular `0600` | `2454` | `0E72A7D1345B5544E0EB1092C6792BAE9E9244E17CA4ED03DBEEC457ED20BEC9` | ignored cache provenance proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187` | ignored forced cumulative app proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular `0600` | `2567` | `ABA98BAF08639D4E67512A4B7FAA07625AA3C07DEBA185DCB2D60C99B01B9E11` | ignored cumulative app provenance proof; retain |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | regular `0600` | `231` | `87D9ADC4C26587101A22690E69C1068D93396E2E3B8C5BDA15ED8722FA30BA64` | ignored detached cumulative app authority; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | executable `0755` | `180783232` | `AFF1FFDB75A9E89F74A4C91215850C393EB4DA11350E4F7A0D4F7E3F9D96D187` | ignored supported app-local proof; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | regular `0600` | `2580` | `2BCE9CA1DD30D34C635D403A901EF72A80165DCB4C849E994662B2A730835D39` | ignored app-local provenance proof; retain |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | regular `0600` | `231` | `87D9ADC4C26587101A22690E69C1068D93396E2E3B8C5BDA15ED8722FA30BA64` | ignored detached app-output authority; retain |

## Historical QA Evidence — Earlier 1.16 Candidate, 2026-08-05

Everything in this section through the earlier local handoff is retained for failure/repair chronology only. Identities `4123ddab...`, `8befb640...`, version `1.16.2-avalonia.dev`, and their executable/stamp hashes are not current selected-source or artifact proof after the v1.18.13 integration.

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

## Historical Consolidated QA Review Repair Evidence — Earlier 1.16 Candidate, 2026-08-05

- `QA-PROOF-01`: the new actual ToolRegistry-to-SessionTools plugin test passed 1/1 with 11 assertions after formatting; the complete ordinary/MCP/plugin/Permission/Question focused matrix passed 114/114 with 220 assertions. It proves nested `pluginCtx.ask`, exact callback-signal abort, request removal, callback rejection and single settlement, late reply `Permission.NotFoundError`, no post-permission sentinel, repeated abort, and pre-abort with no registration or plugin execution. The first command could not start because non-interactive `PATH` omitted Bun; the repo-authorized existing `$HOME/.bun/bin/bun` route was used. The first harness shape then hit its own 2-second deadline because the resolved build agent did not force the intended ask rule; the corrected test uses an empty test ruleset and the existing one-second request-observation bound. Production source was unchanged. Current-platform upstream build/binary smoke passed at `1.16.2-avalonia.dev`; direct `bun run typecheck` retained the same nine inherited untouched-file/test errors and no candidate-owned error. Additive upstream commit is `8befb640f9a903576f4c9586ed49fc813ade60f1`.
- `CONTROLS-QA-01`: the composed regression passed 1/1 (40 ms final individual run). It schedules `# second` synchronously from the first callback while retaining first publication, schedules `# third` after callback return while second is active, proves second completion does not start or publish third, completes first publication, then proves third starts exactly once and only third is accepted. The prior delayed-publication and callback-continuation tests each passed 1/1 (48 ms and 47 ms final individual runs); the combined publication trio passed 3/3 in 75 ms; the final coordinator class passed 15/15 in 392 ms. The first direct gate patch exposed the callback sibling (0/1, 5 seconds); eagerly clearing completed results then exposed three accepted-result/class siblings (12/15 passed, 3 failed, 3 seconds). The final same-owner shape keeps completed-result acceptance and exact publication completion as separate fields in the existing slot, applies one eligibility predicate to `GetOrSchedule` and stale/non-notification completion, and adds no queue, service, timeout, retry, fallback, renderer, or coordinator.
- Exact source/artifact intake: parent candidate `faa21556d6d77a1539b1bebebf30c00a4f76bb92` records gitlink and both operational pins at `8befb640f9a903576f4c9586ed49fc813ade60f1`. Focused SidecarEnsure passed 345 with one expected Windows-only skip in 14 seconds. The forced normalized selected-source workspace build passed; its command did not emit wall duration. The selected `linux-x64` app-local artifact is `1.16.2-avalonia.dev`, executable `opencode`, mode `0755`, size `150751360`, normalized-selected-source identity `4B1EF59E320BC46CF9BBFC0076BBA462291173C0762F4A32E7BC3F75ED7270FC`, and executable SHA-256 `B4D4AEDFEDE6B576AB2E5FA71FF621F242B7AC5E699EBF896B870F0ACAA008C3`; cache stamp and detached app-output authority agree.

  | Ignored selected-artifact proof path | Size | Mode | SHA-256 | Provenance and intended status |
  | --- | ---: | ---: | --- | --- |
  | `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | `150751360` | `0755` | `B4D4AEDFEDE6B576AB2E5FA71FF621F242B7AC5E699EBF896B870F0ACAA008C3` | Reproducible normalized-selected-source app-local executable; retained ignored validation output, not a handoff file. |
  | `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | `6805` | `0600` | `DA868F4439F948C13BC95A31C599FED72FBBEBCAD2DC95F0663FD506FD4FF60D` | App-local identity/provenance stamp for the exact executable; retained ignored validation output. |
  | `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | `230` | `0600` | `7271F692C610E8A3E2C65D2947E3F06AAA69DD7522CE4DAA425DE1106FC1A4ED` | Detached app-output authority matching source/RID/executable digest; retained ignored validation output. |
  | `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | `150751360` | `0755` | `B4D4AEDFEDE6B576AB2E5FA71FF621F242B7AC5E699EBF896B870F0ACAA008C3` | Reproducible repo-cache copy of the selected executable; retained ignored validation output. |
  | `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | `6679` | `0600` | `E76D2DEA134C616CA8FDD1090E3D88EDF0A805B61ECDC283A990027D448369D4` | Repo-cache identity/provenance stamp; retained ignored validation output. |
- Final selected-sidecar and parent proof: exact four-Read/Stop/new-request advancement passed 1/1 in 2 seconds; solution build passed with 0 warnings/errors in 4.19 seconds; canonical fast passed 2,502 with 8 expected platform skips (Core 36 in 122 ms, Runtime 1,406 with 8 skips in 43 seconds, Controls 602 in 1 minute, DebugHost 89 in 5 seconds, Zellij 327 in 46 seconds, LSP Broker 13 in 66 ms, LiveSmoke 24 in 872 ms, and Controls shaping 5 in 409 ms; the helper did not emit one aggregate wall duration); `Risk=TranscriptRendering` passed 125/125 in 21 seconds; `Risk=RuntimeSidecar` passed 69/69 in 1 minute 2 seconds; and `Risk=RuntimeLifecycle` passed 12/12 in 34 seconds. Commands ran serially under repository watchdogs.
- `QA-RUNTIME-DOC-01`: `docs/architecture/current-state.md` names the current selected identity and labels the old Candidate B proof historical; the sidecar lock decision labels old candidate proof historical; `plans/README.md` routes this task to Plan v2; current Runtime, SidecarEnsure, contract, compatibility, immutable-launch decision, upstream investigation, gitlink, release identity, artifact stamp, and authority agree. Final reconciliation is docs/plan-only after the validated product candidate, so product test reruns are not applicable to that last wording mutation.
- Windows `Risk=RuntimeWslLifecycle`, the private original Windows session, interactive UI, and real-provider/model-response evaluation were not run. The first two remain operator-owned; interactive UI and model-response evaluation are outside this deterministic QA packet. Publication, merge, protected-root sync, cleanup, and push were not requested or performed.

## Historical Local QA Handoff

The prior local QA candidate at parent `1805cbcdb242a0871c8eb7fef2eae7bf6532e8f6` and upstream `4123ddab7a91ce6b7817850ebb3d5a231aebb4ee` was reopened by the complete review wave. The repaired candidate lives in `/home/operator/source/repos/worktrees/stuck-read-permission-plan` on `ai/stuck-read-permission-plan`; parent candidate `faa21556d6d77a1539b1bebebf30c00a4f76bb92` plus the final additive docs commit record the complete unit, and clean upstream branch `avalonia/stuck-read-permission-lifecycle` is at `8befb640f9a903576f4c9586ed49fc813ade60f1`. The retained worktree is required while that upstream commit remains local-only. Publication, merge, protected-root synchronization, cleanup, Windows interop, and interactive UI launch were not requested or performed.

The implementation remains the reduction-first Plan v2 shape: exact tool Effect abort ownership, Permission/Question map-plus-Deferred settlement, existing Runtime refresh coordination, and the separately admitted local Controls publication-order repair. No EventV2, processor V1/V2, Runner, workflow-provider, destructive-route, protocol, tombstone, timeout, retry, polling, alternate reducer, second render coordinator, or fallback mechanism was added.
