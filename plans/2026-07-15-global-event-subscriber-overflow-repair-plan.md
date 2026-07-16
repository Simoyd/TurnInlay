# Global Event Subscriber Overflow Repair Plan

Date: 2026-07-15

Status: Superseded as an implementation route by `plans/2026-07-16-lossless-global-event-runtime-convergence-max-confidence-plan.md`; retained as sanitized incident/root-cause evidence

## Purpose

Repair the pane-local Task-binding failure at its proven source: the managed global-event hub terminates a live `OpenCodeRuntimeSession` subscription when a valid event burst fills an arbitrary 64-item queue, while the Runtime neither surfaces nor clears that terminal failure.

This plan preserves the exact process-dump evidence, source path, causal chain, and no-fallback repair selected by the user. The combined max-confidence plan above is the only current implementation route.

## Human Direction And Locked Outcome

The user explicitly selected a proper wiring fix rather than recovery behavior:

- preserve every correctly routed event in order;
- remove the arbitrary queue-overflow failure;
- stop sending diagnostics, catalog traffic, and unrelated session traffic through every pane's session queue;
- route child events only to the exact child and authoritative parent;
- surface real handler failures visibly;
- do not add automatic resubscription, polling, retries, relaxed identity, or any other fallback.

This documentation task is plan-only. A later explicit implementation prompt owns product changes.

The current user instruction forbids subagent dispatch. Implementation and validation in this thread must remain direct-owner work unless the user explicitly changes that instruction later.

## Scope

### In scope

- `OpenCodeGlobalEventHub` subscriber queue semantics;
- global-event parsing and exact delivery selection;
- diagnostic-only `sync` handling;
- typed session-catalog invalidation delivery;
- authoritative child-to-parent event routing;
- terminal subscription cleanup and Runtime-visible handler failure;
- deterministic regression coverage, current-RID sidecar proof, and one operator-owned Windows acceptance check;
- documentation needed to describe the landed Runtime behavior.

### Out of scope

- Controls presentation fallbacks or relaxed Task-binding eligibility;
- automatic event-subscription restart or replay;
- polling or HTTP repair used to hide missed events;
- title/order-based child identity guesses;
- fabricated child summaries or durations;
- provider behavior, Task execution semantics, or upstream persistence changes;
- sample-only Runtime workarounds;
- the separate display/layout performance change being implemented in another task.

## Proven User-Visible Case

The failing pane was bound to parent session `session-id-0260`. A fresh foreground Task with a blank supplied `task_id` created child `session-id-0243`, returned `pong`, and completed successfully. The visible row remained generic, had no child-navigation affordance, and had no child activity/duration line.

Persisted sidecar records agree exactly:

- child durable parent: `session-id-0260`;
- Task-origin parent: `session-id-0260`;
- source message: `message-id-0004`;
- tool call: `call-id-0001`;
- child turn: `message-id-0005`.

A later fresh Task in the same pane failed the same way. A new pane in the same app against the same shared sidecar worked, localizing the fault to one Runtime/subscription rather than the provider, sidecar process, application, or persisted session.

## Process-Dump Proof

The operator captured the approximately 14 GB full Windows process dump `OpenCodeAvalonia.ZellijSampleHost.DMP` while the pane was still broken. Microsoft `dotnet-dump` loaded the exact Runtime assembly from `C:\Temp\OpenCodeAvalonia Testing\opencodeavalonia-v0.1.win-x64\OpenCodeAvalonia.Runtime.dll`; the process used `Microsoft.NETCore.App` `10.0.8`. The raw dump is sensitive operational evidence and must not be copied into or committed to this repository.

### Exact Runtime correlation

| Evidence | Dump value | Meaning |
| --- | --- | --- |
| `OpenCodeRuntimeSession` object | `0x00000170da7ee628` | Exact live Runtime selected from 13 Runtime objects |
| `<SessionId>k__BackingField` | `session-id-0260` | Correlates the object to the broken pong parent |
| `_eventLoopTask` | `0x00000170e3974a08` | Runtime's managed-global subscription completion task |
| Task `m_stateFlags` | `102761536` / `0x06200440` | Includes `TASK_STATE_FAULTED` (`0x00200000`) |
| Fault exception | `System.InvalidOperationException` | Terminal subscription failure |
| Fault message | `OpenCode global event subscriber queue exceeded its bounded capacity.` | Exact source-selected overflow branch |
| `_globalEventSubscription._disposed` | `0` | Runtime had not intentionally disposed the subscription |
| Subscriber `_stopped` | `1` | Subscriber worker was terminally stopped |
| Subscriber `IsDisposed` | `false` | Failed subscriber remained registered as a live-looking entry |
| Subscriber `SessionId` | pong parent ID | Confirms the stopped subscriber belongs to the broken pane |

### Queue state

| Evidence | Dump value | Meaning |
| --- | --- | --- |
| Channel type | `BoundedChannel<OpenCodeGlobalEventDelivery>` | Current per-subscriber queue implementation |
| `_bufferedCapacity` | `64` | Hardcoded limit |
| `_mode` | `0` (`Wait`) | Channel is configured for backpressure, but dispatch bypasses it with `TryWrite` |
| `_blockedWritersHead` / `_waitingWritersHead` | `null` | No writer waited for capacity |
| Retained deque `_size` | `60` | Sixty deliveries remained unread after terminal stop/cancellation |
| Retained deque head/tail | `41` / `37` | Ring remained populated after failure |

The exception proves the queue reached its full capacity. The later retained size of 60 is consistent with a small number of reads occurring around cancellation; it is not used to infer an exact event rate.

### Route state

The same Runtime's `RuntimeRouteSupportEnvelope.ChildSessions` value was `1`. `OpenCodeRuntimeRouteSupport` defines `Supported = 1`. The exact broken Runtime therefore retained a supported child-session route. The repair must not target child-route support classification for this incident.

### Retained queue sample

Eleven deliveries sampled across the ring contained:

| Category | Count | Session ownership |
| --- | ---: | --- |
| `message.part.updated` | 4 | Three for the pong parent; one for unrelated live session `session-id-0259` |
| `message.updated` | 2 | Both for the pong parent |
| `sync` | 4 | Sync traffic; current parsing sends sessionless sync variants as diagnostic-only global deliveries |
| `session.updated` | 1 | Session ID erased from delivery routing by current catalog-invalidation classification |

This is a sample, not an extrapolated percentage for all 60 retained deliveries. It proves all three traffic classes were present in the failed queue:

1. legitimate current-session streaming traffic;
2. global diagnostic/catalog traffic that did not need the session queue;
3. traffic from an unrelated same-directory session.

The presence of five legitimate parent message events also means routing cleanup alone cannot justify retaining a protocol-unaware capacity of 64. A valid burst from one session may exceed it.

## Source-Proven Causal Chain

### 1. The queue is an arbitrary tripwire, not backpressure

`OpenCodeGlobalEventHub.Subscriber` hardcodes `QueueCapacity = 64` and creates a bounded channel in `Wait` mode. `DispatchAsync` never calls `WriteAsync`; it calls `TryEnqueue`, which delegates to `TryWrite`. The global SSE reader therefore continues reading as quickly as events arrive while each subscriber has one sequential worker.

When `TryWrite` returns false, `DispatchAsync` constructs the exact exception found in the dump and calls `subscriber.Fail(...)`. `Fail` faults `OpenCodeGlobalEventSubscription.Completion` and stops the worker.

Source anchors:

- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`, `DispatchAsync`;
- `Subscriber.QueueCapacity`, constructor, `TryEnqueue`, `Fail`, and `RunAsync`;
- existing test `GlobalHubBlockedSubscriberCannotDelaySiblingAndOverflowFailsOnlyBlockedQueue`, which currently codifies overflow termination as expected behavior.

### 2. Session queues receive traffic that is not session work

Current parsing and dispatch broaden delivery before the Runtime can filter it:

- `IsSyncVariant(...)` produces a sessionless `DiagnosticOnly` delivery for all matching-directory subscribers;
- `HandleGlobalEventDeliveryAsync` consumes a queue slot only to record `ignored-sync` and return;
- `IsCatalogInvalidationEvent(...)` runs before authoritative session-ID extraction, so every `session.created`, `session.updated`, and `session.deleted` becomes a sessionless `ForAll` delivery;
- `AddSameDirectoryChildEventSubscribers(...)` adds every same-directory subscriber for message, part, status, permission, and question candidates, regardless of known parentage;
- non-owning Runtimes reject most of that traffic only after it has consumed queue capacity and worker time.

The dump directly captured `sync`, catalog `session.updated`, and an unrelated session's `message.part.updated` in the pong subscriber queue. Source inspection shows that sessionless sync variants take the diagnostic-only `ForAll` path.

### 3. Runtime silently retains the terminal subscription

`StartGlobalEventSubscriptionIfNeededAsync` stores `subscription.Completion` in `_eventLoopTask`. It does not supervise that task after startup, clear the failed subscription, remove the failed hub subscriber, or transition the Runtime to `Faulted` when the task faults.

The dump confirms the resulting state:

- `_eventLoopTask` faulted;
- `_globalEventSubscription` still present and not disposed;
- subscriber stopped;
- subscriber `IsDisposed == false`;
- Runtime remained alive instead of reporting the event boundary as failed.

This explains the pane-local stickiness. A new pane constructs a new Runtime and subscriber; the old pane keeps the dead one.

### 4. Child execution succeeds while exact binding stops converging

The sidecar persisted correct parent, child, Task-origin, source-message, tool-call, child-turn, and lifecycle facts. The event boundary then died in only the owning Runtime. Controls correctly refused to invent exact child authority from incomplete Runtime state and rendered the generic Task row. Controls behavior is not the repair target.

## Repair Invariants

The implementation must preserve all of these invariants:

1. **Lossless:** every correctly routed product event is accepted and processed in FIFO order.
2. **Isolated:** one pane's event application cannot block the shared global SSE reader or sibling panes.
3. **Exact:** a delivery reaches only its direct session and, for child-owned events, its authoritative parent.
4. **Separate:** diagnostic and catalog invalidation traffic does not consume product session-delivery capacity.
5. **Fail-visible:** an actual handler exception terminates that Runtime boundary visibly and removes the failed subscriber.
6. **No recovery fallback:** no automatic restart, retry, polling, relaxed identity, replay guess, or broad reset is added.
7. **No silent loss:** increasing the capacity, dropping/coalescing mixed events without a proven semantic key, or treating overflow as a recoverable warning is rejected.

## Selected Repair

### Work Unit 0: Re-evaluate the incoming performance change

Before product edits:

1. integrate or inspect the incoming display/layout performance change identified by the user;
2. determine whether it touches `OpenCodeGlobalEventHub`, `OpenCodeRuntimeSession` event application, transcript rebuilding, streaming-delta batching, or only Controls layout/rendering;
3. refresh line-level anchors and affected tests;
4. retain the dump-proven queue/routing invariants even if faster rendering reduces consumer latency.

Performance improvement cannot make a hard protocol-unaware limit of 64 correct. It may only reduce how quickly the existing defect reproduces.

### Work Unit 1: Make each subscriber queue lossless

Replace the bounded channel with an unbounded single-reader queue that preserves existing FIFO ordering and sibling isolation.

Required behavior:

- no `QueueCapacity` constant;
- no overflow exception path;
- no event drop at 65 or any other arbitrary burst size;
- a failed write means the subscriber is already stopped/disposed, not that product traffic was excessive;
- intentional disposal still completes cleanly;
- no automatic resubscription is introduced.

Why unbounded is selected:

- the dump proves normal mixed traffic exceeded 64;
- exact routing cleanup reduces unnecessary volume but cannot establish a finite maximum for valid streaming bursts;
- awaiting bounded writes in the single global stream would let one slow pane head-of-line block every pane;
- dropping or coalescing mixed lifecycle/message/operator events without an event-specific proof risks corruption;
- lossless per-subscriber buffering preserves ordering and isolation with the smallest coherent change.

The queue is internal to the managed built-in shared-sidecar path. Exact routing removes irrelevant volume. If correctly routed production remains continuously faster than the internal handler after the incoming performance work is integrated, that is a measurable throughput defect requiring direct handler optimization; it is not a reason to discard the event boundary at an arbitrary count.

### Work Unit 2: Remove diagnostic-only traffic from session queues

Do not enqueue `DiagnosticOnly` sync variants to `OpenCodeRuntimeSession` subscribers.

Use the hub's existing diagnostic publication path to retain metadata-only observability. Remove the duplicate `ignored-sync` session delivery expectation. No product state depends on applying these payloads; current Runtime code records them and immediately returns.

Acceptance:

- sync variants remain visible through hub diagnostics;
- no Runtime session handler invocation occurs;
- no session queue item is created;
- raw sensitive payload content remains excluded from normal diagnostics.

### Work Unit 3: Separate catalog invalidation from session delivery

Parse authoritative session identity before choosing product-session delivery. Route `session.created`, `session.updated`, and `session.deleted` to the exact session path when they contain authoritative identity.

Add one narrow internal typed catalog-invalidation path owned by the hub:

- payload: normalized directory, invalidation kind, and optional session ID only;
- active and no-active Runtime/catalog consumers receive the existing `SessionCatalogInvalidated` semantics through this path;
- the full lifecycle payload is not duplicated into every session queue merely to invalidate a catalog;
- `server.connected` retains its separate connection/reconciliation semantics;
- mapped-drive/UNC directory equivalence remains enforced by `OpenCodeWorkspaceIdentityComparer`.

Audit `OpenCodeRuntimeSessionRunner` and the no-active catalog subscription so the change preserves current host notifications without adding a public API.

### Work Unit 4: Replace same-directory fanout with authoritative child routing

Delete `AddSameDirectoryChildEventSubscribers(...)` as a directory-wide routing policy.

Maintain an internal workspace-aware child route:

- key: child session identity plus workspace identity;
- value: exactly one authoritative parent session identity;
- seed/update from `session.created` and `session.updated` lifecycle payloads containing explicit parent identity;
- bootstrap from an attached parent's authoritative Children route results so pre-existing children are routable before later activity;
- remove mappings on child deletion, parent deletion, session change, and hub disposal;
- reject conflicting parent claims rather than broadcasting to possible parents.

Delivery rules:

- direct session subscribers still receive their own events;
- mapped child activity/status/operator events additionally reach only the authoritative parent subscriber(s);
- unrelated same-directory subscribers receive nothing;
- missing or ambiguous parent mapping does not fall back to directory fanout;
- lifecycle ordering/bootstrap must establish routing before parent-owned activity publication is considered available.

Audit the event-type list against actual parent handlers. Do not route event classes, including high-volume delta variants, to parents that cannot consume a complete authoritative fact from them.

### Work Unit 5: Make terminal handler failure visible and clean

Unexpected subscriber-handler exceptions remain terminal; they must not be hidden or automatically restarted.

Required behavior:

- hub removes a terminal subscriber from `_subscribersBySessionId` without awaiting its own worker or deadlocking disposal;
- Runtime supervises the current generation's `subscription.Completion`;
- an unexpected handler fault sets `LastError`, transitions the Runtime to `OpenCodeSessionState.Faulted`, and raises Error/State change notification;
- expected disposal/session-generation replacement does not report a false fault;
- `_globalEventSubscription`, `_eventLoopTask`, and cancellation ownership are cleared consistently;
- the failure remains visible until the host/operator intentionally replaces or restarts the Runtime.

This is fail-visible lifecycle ownership, not a restart fallback.

### Work Unit 6: Replace tests that encode the defect

Update or replace current tests rather than preserving the old behavior as compatibility:

- replace `GlobalHubBlockedSubscriberCannotDelaySiblingAndOverflowFailsOnlyBlockedQueue` with a lossless burst test that gates one handler, enqueues substantially more than 64 events, releases it, and proves FIFO receipt without fault or sibling delay;
- prove diagnostic-only sync variants never enter session handlers while hub diagnostics remain available;
- prove `session.updated` reaches only its direct session queue while catalog invalidation still reaches all matching catalog consumers;
- prove an unrelated same-directory message event never enters another pane's queue;
- prove a mapped child event reaches the child and exactly its authoritative parent, not an unbound same-directory Runtime;
- prove lifecycle-event and Children-route bootstrap both establish the same exact child route;
- prove conflicting/missing parent identity fails closed without directory fanout;
- prove a real handler exception removes the subscriber and faults the owning Runtime visibly without resubscription;
- preserve mapped-drive/UNC equivalence and cross-workspace isolation coverage.

Existing tests named `SharedGlobalChildActivityFanoutReachesSameDirectoryExactParentOnly` and `SharedGlobalChildOperatorFanoutReachesSameDirectorySafeParentOnly` currently assert final Runtime state after broad delivery and local rejection. Strengthen them to assert hub-level non-delivery to unrelated subscribers.

### Work Unit 7: Documentation and validation

After implementation:

- update `docs/architecture/current-state.md` with lossless exact managed-global routing;
- update `docs/architecture/task-activity-event-model.md` if child activity routing ownership changes;
- update this plan's evidence, done ledger, validation results, and blocker ledger;
- run focused Runtime tests first;
- run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`;
- run `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` because the change alters the supported current-RID event seam;
- do not launch Windows GUI validation from the agent;
- request one explicit manual QA checkpoint after the operator confirms the original pong workflow in a long-lived pane and a sibling pane.

## Acceptance Criteria

1. A blocked subscriber accepts and later processes more than 64 ordered deliveries without faulting or affecting a sibling subscriber.
2. No arbitrary subscriber-capacity exception remains in product code.
3. Diagnostic `sync` deliveries consume zero session-queue entries.
4. Catalog lifecycle events preserve typed catalog invalidation without broadcasting full payloads through every session queue.
5. Unrelated same-directory session events consume zero entries in the pong parent's queue.
6. Child events reach only the direct child and exact authoritative parent.
7. Handler exceptions visibly fault the owning Runtime and remove the failed hub subscriber.
8. No automatic restart, polling, retry, identity fallback, or Controls relaxation is added.
9. Focused tests, the fast suite, and `Risk=RuntimeSidecar` pass on the final candidate.
10. Operator-owned Windows QA confirms a fresh foreground Task specializes, navigates, and renders its child summary in the formerly failing topology.

## Files Expected To Change During Implementation

- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- narrow internal Runtime data records only if needed for typed catalog/child routing
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionSharedSidecarTests.cs`
- additional matching Runtime tests only when the existing file cannot express a boundary cleanly
- `docs/architecture/current-state.md`
- `docs/architecture/task-activity-event-model.md` when routing semantics change there
- this plan and `plans/README.md`

No Controls, sample-host, public contract, or upstream-sidecar changes are expected unless the pre-implementation overlap audit proves a real current dependency.

## Rejected Repair Shapes

- increase 64 to a larger arbitrary number;
- automatically recreate the subscription after overflow;
- refresh Children/messages/status after losing events and call that success;
- drop oldest/newest events;
- coalesce mixed events without a proven event-specific equivalence key;
- block the single global stream on one bounded subscriber;
- retain broad same-directory fanout and hope display performance keeps up;
- weaken exact Task authority in Controls;
- add sample-local recovery behavior.

## Flat Done Ledger

- [x] Reproduce the generic completed Task row in a live long-lived pane.
- [x] Correlate exact parent, child, source message, tool call, child turn, and persisted lifecycle facts.
- [x] Prove a new pane works against the same shared sidecar.
- [x] Capture a full dump while the original pane remains broken.
- [x] Identify the exact pong `OpenCodeRuntimeSession` in the dump.
- [x] Prove `_eventLoopTask` is faulted by the bounded-capacity exception.
- [x] Prove the subscription was not intentionally disposed.
- [x] Prove the stopped subscriber remained registered as non-disposed.
- [x] Prove the queue capacity is 64 and retained 60 unread deliveries.
- [x] Prove ChildSessions route state is Supported in the broken Runtime.
- [x] Sample retained traffic and prove current-session, diagnostic/catalog, and unrelated-session deliveries coexist in the queue.
- [x] Trace the exact source causal chain and the existing test that codifies overflow failure.
- [x] Select the no-fallback lossless/exact-routing repair.
- [x] Record implementation units, acceptance criteria, and validation route.
- [ ] Re-evaluate the incoming display/layout performance change for overlap.
- [ ] Implement lossless subscriber queues.
- [ ] Separate diagnostic and catalog traffic from product session delivery.
- [ ] Implement authoritative child-to-parent routing.
- [ ] Surface and clean terminal handler failures without restart.
- [ ] Replace defect-preserving tests and add exact-routing coverage.
- [ ] Run focused, fast, and `Risk=RuntimeSidecar` validation.
- [ ] Obtain explicit operator Windows acceptance for the original topology.
- [ ] Update current architecture docs and close the plan.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Incoming display/layout performance work | Final implementation must be based on the integrated event/rendering shape and avoid conflicting edits | Completed branch/diff from the separate agent | That work is owned by another thread/worktree | None; performance work must not be treated as fixing queue correctness | User explicitly identified the incoming work | Open pre-implementation gate | Inspect/integrate the incoming result before product edits and refresh affected anchors |
| Windows manual acceptance | Final user-visible proof in the original long-lived-pane topology | Operator-run Windows SampleHost check and explicit acceptance checkpoint | Repo policy forbids agent GUI launch without exact authorization; provider/UI state is operator-owned | None; deterministic and sidecar tests do not silently replace manual UI proof | Not yet requested for the future implementation | Open for final validation | After automated validation, ask the scoped checkpoint from the manual-QA decision |
| Sensitive full process dump | Durable root-cause evidence without publishing local data | Sanitized findings in this plan; raw dump remains local | The dump may contain prompts, credentials, environment data, and unrelated process memory | Raw dump is not committed; no source-only substitution was used | User supplied the dump and ran targeted commands | Resolved for planning | Retain locally only as long as the operator needs; use the sanitized evidence above in Git |
| Recovery behavior | User requires a proper fix rather than intermittent recovery | No additional decision needed | Not applicable | No retry, restart, polling, identity fallback, or broad reset proposed | Explicitly confirmed by user | Clear | Enforce in implementation and tests |

Manual blocker/bypass ledger: 2 open items; no fallback is accepted or proposed.

## Current Validation Status

- Sidecar persisted identity correlation: **passed**.
- Live child execution and parent result: **passed**.
- Original pane Task specialization/navigation/summary: **failed**, reproducing the issue.
- New-pane comparison against the same sidecar: **passed** by operator observation.
- Full-dump Runtime/session correlation: **passed**.
- Exact event-task exception extraction: **passed**.
- Queue capacity/retained-state inspection: **passed**.
- Retained traffic sample classification: **passed**.
- ChildSessions route-state inspection: **passed** (`Supported`).
- Documentation validation for this plan: **passed** (`git diff --cached --check`, conflict-marker scan, and stale active-routing scan).
- Product implementation validation: **not applicable**; no product fix exists yet.
- Windows post-fix manual validation: **not run**; implementation does not exist.

## Durable Source Anchors

- Active plan: `plans/2026-07-15-global-event-subscriber-overflow-repair-plan.md`
- Historical exact identity and UI handoff: `plans/2026-07-15-session-local-task-binding-failure-handoff.md`
- Earlier broad Live Smoke record: `plans/2026-07-15-persistent-generic-task-row-investigation-plan.md`
- Queue and fanout implementation: `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- Runtime subscription ownership and handler: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- Route enum: `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- Current shared-sidecar tests: `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionSharedSidecarTests.cs`
- Test policy: `docs/playbooks/test-selection.md`

Raw dumps, databases, copied profiles, credentials, and screenshots remain local operational evidence and must not be committed.
