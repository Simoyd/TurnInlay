# Lossless Global-Event Runtime Convergence Max-Confidence Plan

Date: 2026-07-16

Status: Final hard-risk remediation is implemented through `dfdfaf349d2fc219ff21c5c6a8ae115fb9668611`, integrated with current `origin/dev` by merge `73a3c442695c57ac963a3821a54ad8d006326cab`, and cumulatively validated on WSL; clean targeted re-review and durable task-branch handoff remain

Confidence: Planning-saturated for source-level implementation guidance after first-wave review, two holistic challenges, explicit artifact-policy resolution, two complete root-cause investigations, two targeted barriers, and two clean finding-only rechecks. Executable/current-RID/manual proof remains correctly deferred to implementation.

Next action: freeze the integrated validated candidate in a local task commit, run clean targeted re-review of the lifecycle and immutable/package seams, resolve any accepted blocker, and create the final local task-branch handoff commit.

## Canonical Routing And Supersession

This is the single combined implementation route for:

- `plans/2026-07-15-global-event-subscriber-overflow-repair-plan.md`; and
- `plans/2026-07-16-lossless-event-driven-runtime-convergence-plan.md`.

The first file remains the sanitized dump/root-cause evidence record. The second remains the promoted investigation seed. Neither is a separate implementation phase after this plan: overflow, broad fanout, silent subscriber death, transport-gap closure, event-to-state mapping, and managed watchdog dependence are one causal/runtime boundary and must be repaired as one coherent candidate.

At implementation WU0, before product edits, update `plans/README.md` and both source-plan headers so they visibly route here and are no longer advertised as separate active implementation sequences. Max-confidence planning may write only this designated artifact, so those authority edits remain intentionally deferred until implementation begins.

This document does not authorize implementation. A later explicit user prompt is required.

## Goal

Make the managed built-in shared-sidecar path converge through one ordered, exact, fail-visible `/global/event` boundary:

1. the selected sidecar installs the global listener before emitting `server.connected`, closing the source-proven startup/reconnect acquisition gap without replay or polling;
2. every correctly routed live product event is accepted and reduced in FIFO order without an arbitrary subscriber-capacity failure;
3. diagnostic, catalog, connection, direct-session, and authoritative child-to-parent traffic use semantically separate lanes and cannot block the shared SSE reader;
4. complete authoritative facts apply directly, while only named baseline, incomplete, aggregate, terminal, or safety gaps enqueue HTTP reconciliation;
5. startup, attach, import, and reconnect establish exactly one authoritative managed baseline for each current `(Runtime/session generation, hub connection epoch)` pair;
6. healthy managed events, not periodic watchdog polling, drive all supported state and operation convergence; and
7. current-generation protocol, transport, subscriber, handler, or core reconciler failure becomes explicit and terminal for the affected Runtime boundary without restart, replay, polling repair, identity relaxation, or Controls/sample fallback.

## User Outcome And Locked Direction

The combined source plans and first-wave review lock these outcomes:

- repair the dump-proven event boundary rather than masking the visible Task-row symptom;
- remove the arbitrary 64-item tripwire rather than increase it;
- preserve correctly routed product traffic in order while one slow pane cannot block the shared reader or siblings;
- route sync, catalog invalidation, direct-session, and child-to-parent facts through exact lanes;
- make managed events the normal convergence driver while retaining bounded authoritative reads;
- visibly surface genuine current-boundary failure;
- retain advanced external-endpoint polling/reconnect behavior as a distinct documented topology;
- make the smallest selected-sidecar source correction needed to register the global listener before `server.connected`; and
- accept only the exact stamped current-RID sidecar built from this repo state, remove version-only release acceptance and the explicit source-launch fallback, and make repo-owned launch/package routes fail closed rather than use a stale or unproven binary; and
- add no event cursor/replay, automatic subscriber recreation, periodic managed polling fallback, broad refresh loop, relaxed identity, or sample/Controls workaround.

Existing transport reconnect remains. It reconnects the one manager-owned stream and establishes one new connection-epoch baseline. It does not recreate a failed subscriber, retry a handler, replay events, or hide a terminal fault.

## Authority Inventory

Authority order:

1. the current user request to combine the two plans and complete max-confidence planning;
2. `AGENTS.md`, including the control-first boundary, protected-worktree flow, preview API posture, selected-sidecar artifact gate, manual ledger, and no-GUI-launch rule;
3. accepted decisions for shared sidecar topology, custom-sidecar-only/version-locked behavior, current-RID scope, upstream publication, runtime artifact intake, connection security, and manual checkpoints;
4. `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `docs/architecture/task-activity-event-model.md`, and current playbooks;
5. current source/tests at implementation base `4a32ed8582ffcc144e1a3d8a20337bda04369d63` (the saturated planning base was `c9bbd1e0f35a33a60628abd26ab182d41d4fc602`);
6. selected upstream source `c86798d049182404ac3308e7a2719a80ca67b329` for schemas, publication order, route acquisition, and projector semantics;
7. the two superseded source plans for sanitized incident evidence and promoted outcome; and
8. six read-only Frozen Plan v1 first-wave review reports, synthesized below.

The Frozen Plan v2 challenge added a holistic report (`session-id-0234`) and an independent sidecar-provenance report (`session-id-0233`). The user then explicitly resolved their only human decision: old version-only release compatibility is not required; branch/runtime/package routes must use the repo's exact provenance-matched sidecar.

Repo-owned preview API shape is not compatibility-locked. The selected upstream protocol and public advanced `ServerEndpoint` behavior are real boundaries. Plan v6 changes no selected wire schema and narrows the repo-owned approval-history contract so response implementations, rather than Controls, own decision persistence exactly once. It corrects selected-fork listener registration ordering and removes the obsolete built-in release/source-launch compatibility paths under explicit user direction.

## Evidence Inventory

### High-quality current evidence

- Sanitized live-dump evidence proves the exact managed Runtime subscription faulted on `OpenCode global event subscriber queue exceeded its bounded capacity.`, retained unread valid traffic, remained registered, and was not intentionally disposed.
- The retained sanitized sample proves parent traffic, `sync`, catalog traffic, and unrelated same-directory traffic occupied the same failed queue.
- `OpenCodeGlobalEventHub.Subscriber` hardcodes capacity 64, configures `Wait`, calls `TryWrite`, and faults/stops on a capacity write failure.
- The hub currently broad-fans selected child candidates, sends sync diagnostics to every Runtime, and invokes diagnostics synchronously.
- Runtime stores subscription completion but does not supervise terminal failure or consistently stop the reconciler/current generation.
- Managed and advanced paths currently share event/reconcile/watchdog machinery; eleven managed-reachable call sites start or extend polling.
- Selected synchronized session/message events commit projectors before ordinary global listener notification, then emit a diagnostic `sync` envelope.
- Selected `session.status` publishes a complete payload before mutating the status map; its event payload, not an immediate GET, is normal-path authority.
- Selected permission/question interruption cleanup can remove pending entries without a reply/reject event.
- Selected error/idle publication can precede processor cleanup message/part commits, while normal completion and `Runner.finishRun` publish canonical status-idle after cleanup; finalization therefore needs a source-backed state machine, not commit or timing heuristics.
- Selected `/global/event` concatenates a lazy callback stream after `server.connected`; sibling `/event` eagerly registers its listener first. The managed global route has no proven lossless acquisition handoff until that ordering is corrected.
- Current `/transcript_window` exposes bounded authoritative transcript, turn/work-boundary, source-generation, and window-revision facts.
- Existing tests cover shared hubs, routing aliases, catalog-only observation, overflow, event reducers, refresh/live races, child activity, and advanced polling, but preserve several defect paths and omit the exact Plan v6 races.
- `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` and `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` provide the task-scoped upstream workspace and standing fetchability-publication route; the artifact intake gate still requires a runnable selected sidecar containing the source change.

### First-wave review evidence

| Lane | Session | Verdict | Material result |
| --- | --- | --- | --- |
| Comprehensive | `session-id-0240` | `comprehensive-complete` | Nine P1 findings; Plan v1 not saturated |
| Protocol/provenance | `session-id-0239` | `specialist-complete` | Seven P1 findings |
| Concurrency/lifecycle | `session-id-0238` | `specialist-complete` | Eight P1 findings |
| Routing/safety | `session-id-0237` | `specialist-complete` | Seven P1 findings |
| Convergence/integration | `session-id-0236` | `specialist-complete` | Eleven P1 findings |
| Validation/contracts | `session-id-0235` | `specialist-complete` | Seven P1 findings |

All first-wave reports were source/evidence-only. No reviewer mutated project state or claimed executable validation.

### Plan v2 challenge evidence

| Lane | Session | Verdict | Material result |
| --- | --- | --- | --- |
| Holistic comprehensive challenge | `session-id-0234` | `comprehensive-complete` | Thirteen P1 findings; Plan v2 not ready |
| Upstream/artifact/provenance challenge | `session-id-0233` | `specialist-complete` | Six P1 findings; four overlap the holistic mechanisms |

Both challenge reports were source/evidence-only. Their single external-contract question was resolved by explicit user direction to remove old release acceptance and always use the exact repo-selected stamped sidecar.

### Plan v3 challenge and root-cause evidence

| Lane | Session | Verdict | Material result |
| --- | --- | --- | --- |
| Frozen Plan v3 holistic challenge | `session-id-0231` | `comprehensive-complete` | One P0 and six P1 findings; Plan v3 not saturated |
| Artifact trust and HTTP budgets root cause | `session-id-0230` | `root-cause-complete` | Replaced pathname trust with one-shot verified launch tickets and froze shared bounded route profiles |
| Finalization, interaction, staged-context, and history root cause | `session-id-0229` | `root-cause-complete` | Replaced terminal heuristics with a source-backed FSM; generalized response claims; added staged-context set reconciliation; removed duplicate history ownership |

The holistic challenge proved that Plan v3's candidate-then-version-probe order could execute an untrusted binary before provenance validation, so the P0 blocks implementation. Plan v4 introduced a one-shot ticket, and targeted verification then proved mutable-path/descriptor gaps remained; Plan v5 replaces them with pinned Windows namespace and sealed Linux/WSL execution pending re-verification. The two root-cause reports were read-only and complete. They are the bounded architectural replan required after two plan-changing holistic challenge results; another routine holistic wave is not justified.

### Plan v4 targeted verification evidence

| Lane | Session | Verdict | Material result |
| --- | --- | --- | --- |
| Artifact trust and HTTP response bounds | `session-id-0230` | `targeted-findings` | One P0 and two P1: pathname/descriptor immutability remained incomplete; transcript scalar cap contradicted current authority; route/profile/disposition inventory was not frozen |
| Convergence ownership | `session-id-0229` | `targeted-findings` | Three P1: error paths do not share one early-idle sequence; staged route success shapes/profile admission were wrong; direct Controls composer/helper history callers were omitted |

Both informed reviewers verified the generalized permission/question claim and transient read-stall corrections. Plan v5 changes only the failed mechanisms and material adjacency: sealed Linux/WSL bytes plus pinned Windows namespace, a source-backed route ledger and field-aware bounds, a phase-aware terminal FSM, source-correct staged success/reconciliation, and the complete Controls history caller set.

### Plan v5 targeted re-verification evidence

| Lane | Session | Verdict | Material result |
| --- | --- | --- | --- |
| Artifact trust and HTTP response bounds | `session-id-0230` | `targeted-findings` | TV4-01 and TV4-02 verified fixed; one P1 remained because HR-19 omitted live child-activity `limit=80` bootstrap and its 1-MiB/80-message/512-part feature-local disposition |
| Convergence ownership | `session-id-0229` | `targeted-findings` | Terminal FSM, Controls history, generalized interaction, and read-stall mechanisms verified; one P1 remained because compaction processor busy can precede staged-context consumption |

Plan v6 changes only those two named rows: HR-19 now includes all three child-message consumers, and staged consumption now requires an exact accepted-prompt-parented non-summary assistant followed by later processor busy, otherwise HR-14 GET.

### Plan v6 finding-only verification evidence

| Finding | Informed owner session | Verdict | Result |
| --- | --- | --- | --- |
| CV6-01 — HR-19 live child bootstrap | `session-id-0230` | `finding-clean` / `targeted-verified` | Exact `limit=80`, 1-MiB/80-message/512-part subprofile, active/reconnect ownership, and child-local failed/nonpublishable reset verified; no P0/P1 |
| CV6-02 — staged consumption causal proof | `session-id-0229` | `finding-clean` | Accepted-prompt normal-pass predicate, summary/subtask disqualification, later processor busy, and HR-14 ambiguity fallback verified; no P0/P1 |

Both required owners declared their lanes planning-saturated. Their clean barrier is terminal under the review strategy; no confirmatory or holistic wave follows absent a later material invalidation.

### Evidence deliberately not consumed

- The raw Windows process dump is sensitive and must not be read, copied, or committed. Its sanitized findings are sufficient.
- No build, test, formatter, package, sidecar, submodule initialization, GUI, provider, publication, or other execution is permitted during this max-confidence pass.
- No claim is made for official, ambient, arbitrary, historical, future, or multi-RID sidecars.

### Evidence unavailable until implementation

- Final overlap against any not-yet-published display/layout performance branch.
- A deterministic upstream source test and a selected-artifact test proving listener-before-connected behavior.
- Queue throughput, item/byte high-water, and drain evidence under representative bursts and blocked handlers.
- Exact selected-artifact event ordering for terminal, interruption, import, and reconnect sequences.
- Operator-owned Windows proof of the original long-lived-pane Task workflow.
- Final executable proof that every repo-owned launcher/package route rejects missing, stale, release-version-only, source-launch, or mismatched-stamp sidecars.

## Current Architecture And Causal Model

### Current lifecycle

1. One shared lease owns one `OpenCodeGlobalEventHub` and one `/global/event` stream.
2. Each active Runtime subscribes by workspace/session; no-active catalog users use a synthetic session id.
3. The global route emits `server.connected` before its lazy listener is proven registered.
4. The hub parses an envelope, broad-selects subscribers, and `TryWrite`s into bounded workers.
5. A worker serially awaits Runtime handling, including notifications and some HTTP I/O.
6. Runtime separately queues broad refreshes and starts periodic watchdog reconciliation.
7. Overflow or worker failure faults completion without reliably unregistering/faulting the Runtime.

### Proven failure chain

Broad/duplicate traffic and I/O/callback work slow one subscriber; valid events reach 64; the hub kills only that queue; the failed subscriber remains live-looking; Runtime does not supervise it; exact child/task state stops converging while the shared sidecar and siblings remain healthy.

### Selected Plan v6 lifecycle

1. The selected sidecar eagerly registers the global listener, then emits `server.connected`.
2. The hub bounds and parses one envelope, validates duplicate/nested identity, assigns a connection epoch and event ordinal, and classifies one lane.
3. Sync/heartbeat end in bounded metadata diagnostics; catalog invalidations use isolated coalesced subscriptions; product payloads route only to exact direct and proven parent recipients.
4. Each live product subscriber owns an unbounded single-reader FIFO with item/logical-byte accounting. Enqueue never blocks the shared reader or fails because a count was crossed.
5. Runtime event ingestion performs bounded reduction and queues exact tracked intent; normal route/filesystem I/O and host callbacks are not awaited on the product worker.
6. A generation-owned reconciler applies route results through per-lane observation fences and a frozen failure taxonomy.
7. A composite generation/connection-epoch coordinator owns each managed baseline; direct events received during a baseline remain authoritative and stale route lanes cannot overwrite them.
8. Expected stop and stale completion exit quietly. Current terminal protocol/transport/handler/core-reconcile/deletion failure quiesces the boundary, unregisters delivery, clears ownership, and publishes one bounded visible fault.
9. Every built-in process launch consumes one verified launch ticket whose immutable file object or helper-owned descriptor was provenance-checked before any sidecar code executes.
10. Every authoritative HTTP route reads through a named bounded profile; finalization, operator response, and staged-context ownership are explicit finite-state machines rather than response/event timing assumptions.

## Acceptance Criteria

### Lossless boundary

- **AC-01:** A blocked managed product subscriber accepts and later processes the exact sequence `0..511` in FIFO order while a fast sibling drains, with no fault, loss, duplicate application, or producer wait.
- **AC-02:** No product queue-capacity constant, drop policy, mixed-event coalescing, overflow exception, or shared-reader await remains.
- **AC-03:** Strict UTF-8 framing enforces an 80-MiB aggregate event-data limit, 80,000,000 decoded-code-unit limit, 192-MiB normalized estimate, JSON depth 64, identity length 4,096, general event-array count 4,096, part-array count 32,768, approval-pattern count 32, and public error length 2,000 before unbounded product retention; raw diagnostic payload retention is zero.
- **AC-04:** Internal payload-free diagnostics expose per-subscriber and hub-aggregate pending item/logical-byte counts, high-water values, processing state, terminal reason, and unread-at-terminal count.

### Exact routing and isolation

- **AC-05:** An ordinary/sync duplicate pair applies product state once; sync and heartbeat consume zero product/catalog entries.
- **AC-06:** Lifecycle events emit typed catalog invalidation while full payload reaches only exact direct/parent product recipients.
- **AC-07:** Unrelated same-directory traffic consumes zero entries in another Runtime's product queue.
- **AC-08:** Child traffic reaches the direct child and only proven workspace-scoped parent subscribers; parent `message.part.updated` eligibility requires one canonical coherent whole tool part.
- **AC-09:** Mapped-drive/UNC equivalence, Linux managed-WSL equality, directory-bearing/directoryless connection signals, duplicate controls, and uppercase-only same-session mismatch tolerance remain exact without broad parent/catalog attribution.
- **AC-10:** Contradictory outer/nested owner, lifecycle directory, alias, parent, or duplicated container evidence fails closed before direct, parent, catalog, or state attribution.
- **AC-11:** Diagnostic, catalog, Runtime change, and runner notification observers cannot block or fault the SSE/product/reconcile lane; each callback family uses a bounded semantic reducer rather than one generic flag slot, observer exceptions are isolated, and disposal never awaits an arbitrary blocked host callback.

### Failure and lifecycle

- **AC-12:** Current terminal handler, core reconciler, unsafe protocol, post-start authorization/process death, exhausted startup budget, unexpected `server.instance.disposed`/`global.disposed`, or active-session deletion removes/quiesces the exactly affected boundary and emits `Error|State` exactly once with bounded redacted text. Eligible established EOF/socket/408/429/5xx/timeout/read-idle stalls reconnect under AC-18 and never enter the terminal row unless the endpoint/process becomes ineligible or the bounded startup state is exhausted.
- **AC-13:** Disposal, `/new`, replacement, stale generation, shared-hub expected shutdown, and feature-local child fail-closed paths do not produce false Runtime faults, self-await, lock inversion, or lost wakeups.
- **AC-14:** No automatic resubscribe, handler retry, replay, polling repair, action continuation, or identity relaxation occurs after a latched terminal boundary fault.

### Event-driven managed convergence

- **AC-15:** Every selected managed event, including `server.instance.disposed` and `global.disposed`, freezes recipients, direct reducer, exact reconciliation/finalization, exact `OpenCodeSessionChangeKind`, persistence effect, malformed/incomplete policy, and failure disposition.
- **AC-16:** Complete events apply directly; incomplete/out-of-order facts trigger only the named route, with per-lane observation fences preventing stale responses from regressing newer live state.
- **AC-17:** Status payloads apply directly. One phase-aware source-backed terminal FSM distinguishes: pre-busy route failure, busy-before-processor failure, processor-active failure, clean completion, continuation/compaction, abort, and late outer error. Clean idle closes; pre-busy error closes after the route has unwound; busy/no-assistant error closes on Runner idle; processor-active error closes only when an exact terminal assistant completion qualifies a later canonical idle or composite reconnect baseline. An idle observed before that completion cannot close; an overflow path whose completion precedes its first idle may close on that idle; successful abort is post-finalizer authority. Deprecated idle and nonterminal message/part commits never authorize closure; unresolved ownership survives reconnect; no debounce timing or immediate status GET is correctness authority.
- **AC-18:** Baselines are keyed by `(Runtime/session generation, hub connection epoch)`: each newly established generation receives one baseline in the current epoch and each epoch advance gives every current generation one new baseline, while live events and route reads merge without gaps or stale-lane overwrite.
- **AC-19:** Every public mutator—initialize/new/import, prompt/follow-up/retry, staged-context set/clear, visible-context append, command/shell, cancel, model/variant/agent selection, runtime actions, and direct/routed permission/question response—has a named response/event/reconcile/persistence path, one common terminal/generation gate, and zero managed watchdog dependence.
- **AC-20:** Interrupted permission/question state is reconciled once at a terminal boundary only when local pending state exists. Persisted `Always` reuse and every human permission/question response share one generalized atomic request-response claim outside ingestion: at most one POST is attempted for an exact request revision, unknown outcome is repaired by one authoritative set read, and approval history is recorded exactly once by the successful response owner rather than again by Controls.
- **AC-21:** Active `session.deleted` has one fixed terminal policy: retain inspectable transcript/title/session identity, clear operator/child/actionable state, stop delivery/reconcile work, set `Faulted` with fixed bounded text, and never GET/recreate the deleted session.

### Advanced path, proof, and handoff

- **AC-22:** Public `ServerEndpoint` with no injected client/managed lease preserves filtered/unfiltered per-session SSE reconnect and active-run polling settlement.
- **AC-23:** Deterministic focused tests, build, fast suite, `Risk=RuntimeSidecar`, `Risk=RuntimePolling`, and helper-driven all-slow validation pass on the final candidate.
- **AC-24:** Every built-in app-local/override/managed-WSL artifact is the exact stamped current-RID dev sidecar matching the committed parent gitlink, selected upstream commit, RID, version, and executable hash; old release-version-only and explicit source-launch paths are rejected. Before any `--version` probe or server launch, a bounded duplicate-safe stamp is validated and executable bytes are bound into a one-shot launch ticket: Windows retains no-delete-share/no-reparse handles for the complete volume-GUID namespace plus a no-write/delete executable handle through `CreateProcessW`; Linux copies and hashes through pinned no-follow descriptors into a sealed executable `memfd` and executes that descriptor; the existing managed-WSL shell supervisor starts one preflighted `/usr/bin/python3` child that performs the same copy/hash/seal and immediately execs the sidecar while preserving runner liveness/log/cleanup ownership. The ticket fails closed if any primitive or helper prerequisite is unavailable.
- **AC-25:** The exact artifact proves listener-first inclusion through deterministic source test plus stamp/hash composition, pre-execution canaries proving rejected candidates are never invoked, one composite-key baseline, representative convergence, no managed polling through the full keepalive window, and exact parent/child Task routing. `run-windows`, slow tests, runnable portable packaging, current docs/routing/provenance/validation/manual ledgers, and later operator-owned Windows QA all resolve that same ticketed artifact.
- **AC-26:** Every authoritative managed HTTP response uses `ResponseHeadersRead`, rejects redirects, and is incrementally bounded by exactly one frozen route-ledger profile: ACK/error 64 KiB/depth 16; metadata 512 KiB/depth 32/4,096 items; facts 8 MiB/depth 32/4,096 items; large-body 80 MiB/depth 64/4,096 messages/32,768 parts. Identity fields remain 4,096 units and summaries/descriptors retain existing 512-unit limits; body-bearing transcript fields may consume the remaining 80M-code-unit/80-MiB/192-MiB normalized aggregate rather than an invented per-string cap. Other strings are bounded by the remaining profile bytes unless an existing narrower field contract is named. Content-Length over budget fails before reading; chunked/unknown bodies fail at `limit+1`; success/error responses are disposed on every branch; exact method/path, topology, success body, profile, DTO, optional status, and oversize/malformed disposition are frozen below.

## Scope

### In scope

- selected-fork `/global/event` listener-registration ordering and its focused upstream test;
- task-scoped upstream commit publication, parent gitlink/pin alignment, selected current-RID dev artifact, and provenance proof;
- removal of version-only custom release acceptance, release download metadata, and the explicit repo-source launch fallback from built-in Runtime; exact-stamp enforcement for every accepted built-in artifact;
- branch-exact `run-windows`, slow-test, and runnable portable-package staging, including fail-closed handling of ambient overrides and sidecar-skipping package routes;
- global envelope bounds, identity consistency, classification, exact product/catalog/diagnostic/connection lanes, queue semantics, child routes, terminal cleanup, and diagnostics;
- managed Runtime subscription supervision, caller-token separation, generation/connection epochs, per-lane fences, reconciler lifecycle, finalization, and persistence intents;
- all currently supported managed event and mutating-operation convergence paths;
- removal of periodic correctness polling from the managed built-in path only;
- exact parent operator safety, persisted-grant side effects, active deletion, and runner/control visibility;
- focused deterministic, concurrency, upstream-source, selected-sidecar, slow-risk, and manual proof;
- current docs, plan routing, test selection, and local/upstream durable handoff required by landed behavior.

### Out of scope

- event cursor replay, `Last-Event-ID`, persisted cursors, aggregate replay consumption, or a new wire handshake/schema;
- changing provider execution, prompt queue, Task tool semantics, or upstream persistence beyond listener registration ordering;
- official/ambient/arbitrary/version-only release sidecars, dynamic negotiation, old caches, multi-RID first-RC claims, or any release creation/publication;
- removal of advanced external-endpoint per-session SSE/polling fallback;
- Controls eligibility relaxation, UI redesign, sample Runtime workarounds, or host policy;
- archive/reopen, destructive retention, provider/account UI, or unrelated shell behavior;
- formal latency or production-memory SLOs. Sustained overload remains observable but physically unbounded under the locked lossless queue policy.

## Material Assumptions And Proof Routes

| Assumption | Planning state | Consequence if wrong | Required proof |
| --- | --- | --- | --- |
| Selected schemas contain the listed routing ids/facts | Proven from source; artifact proof required | Direct apply/routing may be incomplete | Identity tests plus representative current-artifact wire evidence |
| Current global route can lose an event between connected baseline and lazy listener acquisition | Contradicted Plan v1; source gap accepted | No client-only baseline can prove gap closure | Upstream eager-registration source test and artifact reconnect barrier test |
| Eager registration before connected closes the no-replay transport acquisition gap without schema change | Implementation/runtime proof required | Managed event-driven convergence remains unsound | Deterministic publish-during-acquisition test and selected-artifact reconnect proof |
| Ordinary synchronized message/part events arrive only after transcript-window projector commit | Proven from selected source | Post-event read could still be stale | Source anchor plus request-start-after-event deterministic test |
| Status event payload is authoritative although status-map mutation follows publication | Proven | Immediate status GET can regress state | Direct reducer and zero-status-read tests |
| Terminal authority varies by source phase: pre-busy route errors are published after unwind; busy/no-assistant errors precede Runner idle; processor-active standard errors can publish an early idle before cleanup; overflow may omit that early idle; terminal assistant completion precedes Runner idle; a late outer error may follow Runner idle | Proven from selected source; artifact proof required | Finalization could read early, remain armed, or close twice | Phase-specific pre-busy/pre-processor/processor/overflow/compaction/late-error/reconnect permutations and selected-artifact traces; contradiction replans rather than adds polling |
| Exact routing plus bounded non-I/O handlers makes supported bursts drain | Implementation/runtime proof required | Memory can grow under sustained overload | Item/byte high-water, finite blocked bursts, drain-to-zero, representative throughput |
| `/transcript_window` is managed transcript/work-boundary authority | Proven from source/docs; runtime proof required | Final state may remain stale | Current-RID completion, compaction, reconnect, cancellation, and Task proof |
| Lifecycle plus `/children` can establish one parent through epochs | Source-supported; implementation proof required | Parent misses or cross-routes child state | Route-state permutation and reconnect tests |
| A 30-second read-idle/heartbeat deadline is conservative for the selected 10-second heartbeat | Conservatively defaulted; implementation proof required | Too short causes false reconnects; absent deadline leaves dead streams live | TimeProvider tests across heartbeat jitter/stall and current-artifact observation |
| Advanced polling can remain isolated | Proven by topology; regression proof required | Refactor may remove public fallback | Real public `ServerEndpoint` tests and `Risk=RuntimePolling` |
| Exact stamped-dev-only built-in selection matches the user's branch-build requirement | Explicitly decided by user | A stale release/source checkout could bypass branch changes | Resolver/launcher/package rejection tests plus exact stamp/hash/runtime proof |
| Windows complete-namespace handle pinning and Linux/WSL sealed-memory execution can preserve verified bytes through process creation | Platform API design frozen; executable proof required | Namespace or same-inode mutation could execute bytes that were never trusted | Ancestor/path/same-inode canaries plus started-image hash/identity proof for Windows volume-GUID launch and Linux/WSL sealed `memfd`; fail closed before invocation |
| Named route profiles cover every managed authoritative HTTP response without rejecting supported selected-artifact payloads | Source-supported; implementation/artifact proof required | Unbounded allocation remains or a valid route is overconstrained | Exhaustive route inventory, `Content-Length` and chunked `limit+1` tests, representative current-artifact maximums |
| Task-scoped upstream publication is authorized and available | Proven policy; credentials/runtime availability unknown until implementation | Parent gitlink could be local-only | PublishCurrent reachability proof or explicit implementation blocker; never commit unavailable gitlink |
| Windows original workflow is reproducible | Manual proof required | Incident closure remains open | Explicit operator checkpoint after automated evidence |

## Repair Invariants

1. **Listener-first:** every selected-sidecar global connection registers its listener before the connected boundary that authorizes baseline repair.
2. **Lossless while live:** every correctly routed accepted product event is processed once in FIFO order per live subscriber.
3. **Isolated:** no product, catalog, diagnostic, reconcile, persistence, or host callback lane blocks the shared reader or sibling product lane.
4. **Exact:** coherent direct session plus proven workspace-scoped parent are the only product recipients.
5. **Separate:** sync/heartbeat and catalog invalidation never consume product queue entries.
6. **Bounded input:** queue losslessness does not remove input, identity, route, transcript, diagnostic, or payload bounds.
7. **Direct-first:** complete facts apply directly; HTTP is restricted to named baseline, incomplete, aggregate, terminal, or safety gaps.
8. **Fresh merge:** each route lane commits only if its captured observation revision is still current.
9. **Source-backed finalization:** clean and error/interruption terminal paths close only on their source-proven post-cleanup authority; timing, deprecated idle, and message/part commits are never closure authority.
10. **Event-driven:** healthy managed steady state creates no periodic correctness poll or watchdog task.
11. **Fail-visible:** unexpected current core-boundary failure is terminal and exactly once; feature-local fail-closed behavior remains scoped.
12. **Generation-safe:** stale event, route, side effect, callback, import, `/new`, replacement, or disposal work cannot mutate a new generation.
13. **Observer-contained:** arbitrary host observers cannot become product-handler or shared-reader failures.
14. **No security regression:** raw payloads, credentials, endpoints, prompts, tool details, and child transcript never enter diagnostics/public errors.
15. **No fallback disguise:** retry, replay, broad reset, guessed identity, Controls relaxation, or sample repair is not convergence.
16. **Exact artifact:** built-in startup accepts only a provenance-stamped binary matching the committed gitlink/source/RID/version/hash; version strings, ambient overrides, stale package folders, and source-launch labels cannot substitute.
17. **Transport-live:** heartbeat/read-idle deadlines and managed process liveness detect a dead stream without becoming product-state polling.
18. **Validate-before-execute:** no candidate sidecar code, including `--version`, executes before bounded stamp validation and immutable executable binding; the same bound file object is consumed once for launch.
19. **Bounded authority:** every authoritative HTTP response has one named incremental byte/depth/string/item budget, one disposal guarantee, and one explicit oversize disposition.
20. **One response owner:** permission and question side effects claim one exact request revision before POST; unknown outcomes reconcile once; only the successful permission owner writes approval history.
21. **Reconciled staged context:** set/clear/prompt transitions serialize under one generation, use client-known context ids, and repair uncertain outcomes by exact staged-set comparison rather than retry or timer.

## Selected Internal Design

### 1. Correct selected-sidecar acquisition ordering

Change only the selected fork's global handler implementation:

- create/register the `GlobalBus` callback/listener before yielding `server.connected`, following the eager-listener lifetime pattern already used by sibling `/event`;
- tie listener removal to stream disposal and preserve existing connected envelope and heartbeat schema;
- add a deterministic source test that publishes at the acquisition barrier and proves the event appears after connected;
- introduce no cursor, replay field, negotiation, or API shape; and
- commit/publish the task-scoped upstream branch before recording its gitlink, align both expected-source pins, and build/prove the current-RID selected artifact.

### 2. Bound, parse, and validate one canonical envelope

The hub creates one internal envelope with bounded raw product payload and metadata:

- connection epoch and monotonically increasing accepted-event ordinal;
- event type and lane;
- normalized directory plus presence/equivalence state;
- canonical direct session id and source field;
- canonical lifecycle parent id when allowed;
- canonical nested owner/part classification where present; and
- payload-free diagnostic flags.

Identity table:

- lifecycle: outer `properties.sessionID` equals nested `properties.info.id`; nested directory, when present, is equivalent to envelope directory; parent authority is only `properties.info.parentID`;
- `message.updated`: outer session equals `properties.info.sessionID`;
- `message.part.updated`: outer session equals `properties.part.sessionID`; parent eligibility additionally requires a whole canonical `type=tool` part;
- session-bound `session.error`: exact session id routes direct; absent session id is valid metadata-only workspace/hub diagnostics; contradictory aliases are terminal protocol failure;
- duplicate accepted containers/aliases must be byte/semantic equivalent independent of property order; conflict fails closed;
- `session.diff` and `permission.updated` are selected-sidecar diagnostic-only events with zero product/catalog routing.

Frozen input budgets reuse the current largest selected-product authorities rather than inventing a smaller legacy SSE limit:

| Form | Budget |
| --- | --- |
| Strict UTF-8 aggregate SSE event data | 80 MiB; each physical field line is additionally bounded to aggregate budget plus 4 KiB framing |
| Decoded event JSON | 80,000,000 code units and 192 MiB normalized estimate |
| JSON depth | 64 |
| Session/message/part/request/directory identity | 4,096 code units |
| General event array, including Todo/questions | 4,096 entries |
| Message-part array if a safe repair shape contains one | 32,768 entries |
| Approval-history patterns | existing 32-entry limit |
| Runtime-owned public error | existing 2,000-code-unit limit |
| Raw payload in diagnostics | zero |

The reader must enforce bytes with strict invalid-UTF-8 rejection before string retention, preserve valid multiline SSE data semantics within the aggregate cap, and parse with depth 64. Boundary-minus-one/exact/plus-one behavior is part of WU2 proof. Any current selected-artifact event exceeding these existing 80-MiB/80M/192-MiB authorities is a plan contradiction, not permission to fall back or silently drop.

Malformed JSON, oversized envelopes, ambiguous/contradictory identity, unsafe directory attribution, and selected-schema violations are protocol-terminal after startup rather than reconnect loops. Exact identity with an incomplete but safe reducer payload follows the row's targeted repair policy.

### 3. Separate delivery and observer lanes

- **Product:** unbounded single-reader FIFO per subscriber; nonblocking writer; no capacity fault/drop/coalescing.
- **Catalog:** typed metadata invalidations through an isolated serial subscription. Equivalent pending invalidations may coalesce by workspace/session/kind because they are level-triggered invalidation, not product events.
- **Diagnostics:** atomic counters/snapshots plus bounded/coalesced metadata publication. Diagnostic drops/coalescing are themselves counted; raw payload is never retained/exported.
- **Connection:** connected signals one managed connection-epoch baseline and catalog invalidation; heartbeat is liveness only.
- **Runtime/public notification:** one bounded lane per registered callback occurrence, with family-specific semantic state: Runtime `Changed` ORs level flags; diagnostics retains the latest bounded snapshot/counters; catalog retains one workspace-level invalidation plus exact current keys; runner/control retains terminal fault severity until delivered and recomputes current actionable approval/question identities through existing dedupe. At most one callback invocation executes and one semantic state is pending. Exceptions are isolated; a blocked callback cannot block state/reconcile/SSE or create unbounded notification tasks.

Remove the synthetic catalog session id. Unsubscription/disposal detaches pending semantic state and does not await an arbitrary executing host callback; at most that one callback occurrence remains detached until it returns. Never invoke external callbacks, cancellation, task completion, or awaits while holding hub/event/Runtime state locks.

### 4. Make product retention observable without pretending it is bounded

Track, without payload content:

- per-subscriber pending items, pending logical UTF-8 bytes, processing flag, item/byte high-water, terminal reason, and unread-at-terminal values;
- hub aggregate logical item/byte values, explicitly documented as retention accounting that may double-count shared payload references;
- monotonic/nonnegative enqueue, dequeue, processing, disposal, and terminal transitions; and
- bounded diagnostic history/snapshots consumed through the existing internal Runtime diagnostic surface.

AC-01 freezes a 512-item sequence. Separate variable-size bounded-resource tests exercise byte accounting and one near-limit input; no process-GC assertion or product memory SLO is introduced.

### 5. Own child routes through an epoch-fenced state machine

Key route state by `(canonical workspace, child session id)`.

- Lifecycle claims use only canonical `info.parentID` and the hub's `(connection epoch, event ordinal)`.
- A parent `/children` request captures a route observation token before I/O. A successful snapshot atomically replaces only that subscription/generation owner's claims and cannot add/remove/override a lifecycle observation newer than its token. Failed reads change nothing.
- Current claims must agree on one parent id. Conflict poisons the route and delivers direct-child only until current evidence retracts/replaces the conflict.
- On reconnect, prior-epoch claims become stale before new product selection. Direct-child delivery continues; the new baseline repopulates routes. Parent aggregate reconciliation closes any fail-closed interval.
- Root transition/missing parent retracts that lifecycle claim. Disposal/replacement removes only its owner-generation snapshot claims.
- Child deletion selects direct/parent recipients from pre-delete state, enqueues the lifecycle fact, then retracts the child route. Parent deletion similarly delivers its own direct fact before removing parent-owned routes.
- Duplicate subscribers for the same parent id agree rather than conflict.

Parent-consumable types are frozen to lifecycle, `message.updated`, canonical whole tool `message.part.updated`, `session.status`, and permission/question asked/terminal events. Deltas, text/reasoning/step parts, session errors, Todo, diff, and unknown events never fan to parents.

### 6. Stage parent operator facts until actionability is proven

Exact parent routing grants observation, not actionability.

- Stage parent-routed asked/terminal events by exact `(child session, request id, kind, generation, operator revision)`.
- Reconcile current child binding and exact pending route before exposing a parent row or considering persisted reuse.
- Keep terminal tombstones so terminal-before-asked and refresh races cannot resurrect requests.
- Conflicting duplicate ids fail closed; direct active-session authority wins over parent staging.
- Preserve deterministic row ordering and all existing foreground-Task/unsafe-route rules.
- Persisted `Always` reuse remains behind this same proof gate.

### 7. Use a reason-coded subscription terminal protocol

Each product/catalog subscription has one idempotent terminal result with reason and final worker completion.

- Caller cancellation applies only to setup/wait. Accepted lifetime uses Runtime disposal plus explicit session/catalog generation tokens.
- Expected stop intent is recorded before removal/cancellation.
- Registry removal occurs once under the registry lock; channel stop/completion, callbacks, and awaits occur outside it.
- Completion observed by Runtime represents worker termination, not merely a pre-termination TCS signal.
- Intentional disposal/replacement may discard unread work and records unread counts. A live boundary never discards correctly routed work.
- Handler failure atomically stops/removes only that subscription; hub transport terminal failure stops all subscriptions sharing that failed endpoint.
- Supervisor classifies expected, stale, reconnecting, and terminal reasons; stale/expected completion never clears a newer generation.
- No worker awaits itself, and lock order never nests event lock after Runtime state lock or vice versa.

### 8. Use one generation-owned exact reconciler

Refactor the existing queue rather than add fire-and-forget work.

- The product worker only validates, reduces bounded facts, records lane revisions, publishes to internal notification/persistence intents, and enqueues exact route intent.
- One tracked loop owns pending/running/terminal state, no-lost-wakeup handoff, cancellation, and disposal/replacement drain.
- Route lanes are transcript/work-boundary, session info, status, Todo, permission, question, staged-context set, children/routes, capabilities, and catalog start.
- Each request captures the relevant lane revision(s); merge applies each result only when its lane remains unchanged, so one stale lane does not discard unrelated fresh lanes.
- Unexpected core baseline/aggregate/merge failure latches the Runtime boundary, cancels pending/in-flight core work, unregisters product delivery, and cannot restart.
- Unsupported optional capabilities degrade only through their existing explicit policy. Child activity initialization remains feature-local fail-closed until binding generation/reconnect; completed-child acquisition remains privacy-preserving omission; route identity conflict remains nonpublication.

### 9. Use one source-backed terminal FSM and conditional operator cleanup

Own one terminal FSM per `(session generation, accepted run/work boundary)`:

| State | Entered by | Allowed transition / authority |
| --- | --- | --- |
| `AdmittedNoBusy` | accepted prompt/command/retry before any boundary busy | route-layer error known to be emitted after the admitted work unwound -> `Closing`; synchronous operation failure follows its response row; busy -> `RunningNoProcessor`; successful abort -> `Closing` |
| `RunningNoProcessor` | first boundary busy, before the exact boundary assistant identity and processor busy are observed | error before processor identity -> `PreProcessorErrorPending`; exact assistant plus later processor busy -> `ProcessorActive`; canonical Runner idle with no prior processor error -> `Closing` and any later outer error becomes a closed-boundary annotation |
| `PreProcessorErrorPending` | busy-path error before processor activity/terminal assistant ownership | next canonical Runner idle -> `Closing`; reconnect preserves this state and cannot close from status alone; only a coherent composite baseline containing the accepted prompt, prior local busy evidence, no exact assistant descendant, and idle may prove the no-processor run unwound |
| `ProcessorActive` | exact boundary assistant exists and the source-ordered processor busy has been observed | clean canonical idle -> `Closing`; exact error -> `ProcessorErrorPending`; terminal assistant completion is phase evidence but not closure; continuation/compaction remains active |
| `ProcessorErrorPending` | error while processor-active | canonical idle before exact terminal assistant completion records a premature idle and remains pending; exact boundary assistant update with `time.completed` plus error/finish -> `CleanupCommitted`; successful abort response -> `Closing` |
| `CleanupCommitted` | exact terminal assistant completion after processor error/interrupt | later canonical idle or a reconnect composite baseline that starts after the completion and coherently shows terminal assistant + idle -> `Closing`; later busy/compaction -> `RunningNoProcessor` for the continuing boundary and invalidates the old error arm |
| `Closing` | one source-proven post-cleanup authority | enqueue exactly one bounded transcript/work-boundary reconciliation plus conditional permission/question cleanup; generation/lane fences still apply |
| `Closed` | successful authoritative reconciliation/capture, or an explicit no-transcript-mutation abort closure | publish exact final flags and recoverable capture once; duplicate status/deprecated idle/error/message/part facts are idempotent |
| `Superseded` | replacement, `/new`, disposal, or a later accepted boundary | stale terminal/route continuations cannot mutate current state; reconnect alone never supersedes unresolved terminal ownership |

The FSM does not assume every error has an early idle. Standard processor failure emits error/early idle, then cleanup commits the terminal assistant, then Runner idle. Auto/nested context overflow can omit the early idle, so completion followed by its first idle is final. Pre-run failure can emit no idle; pre-busy `prompt_async` error is emitted only after its background effect unwinds, while synchronous command/shell failure is closed by its HTTP response row. Busy/pre-processor failure can emit error then Runner idle without a terminal assistant. A failure after Runner idle can emit a late outer error; `Closed` applies its bounded error/state annotation without reopening or a second transcript read because Runner idle followed all run commits. Deprecated `session.idle` is compatibility state indication only. Nonterminal message/whole-part commits prove projector progress but never finality; only the exact assistant's terminal completion qualifies a subsequent idle/baseline. A successful abort response is post-finalizer authority, including no-mutation cancellation. If artifact traces violate these phase orders, stop and replan; do not add a timer, immediate status GET, debounce, or generic commit heuristic.

On transition to `Closing`, and only when local direct or safely staged child permission/question state exists, enqueue one bounded authoritative set read per affected kind. Upstream interruption can silently delete those entries. Operator revisions/tombstones prevent stale resurrection; no pending state means zero operator GETs.

### 10. Own every interaction response and staged-context mutation atomically

**Permission and question response owner**

- Use one serialized claim record keyed by `(kind, canonical target session, request id, Runtime generation, operator revision)`, with states `Visible`, `ClaimedNotSent`, `ResponseUnknown`, and `Resolved`.
- Persisted-grant auto-reuse and every direct/routed human permission reply acquire the same permission claim. Every direct/routed question reply/reject acquires the same generalized interaction claim. Claim acquisition occurs atomically under operator ownership before any POST; duplicate asked/baseline/reconnect/reconcile observations create no second intent.
- Immediately before POST, revalidate request existence, current generation, exact target route, parent actionability, safety, and revision. A deterministic pre-send failure releases the still-current claim. After send begins, any missing/failed/oversized response marks `ResponseUnknown`; no blind second POST is permitted.
- Resolve unknown permission outcomes with one bounded permission-set read and unknown question outcomes with one bounded question-set read. Exact request absent or a terminal event resolves the claim. Exact request still present remains visible but `ResponseUnknown` and nonactionable for that exact revision; only a newly observed higher request/operator revision or explicit generation replacement can create a new claim. Conflicting/ambiguous results remain fail-visible and nonactionable. Terminal, replacement, or unsafe-route state cancels stale unsent claims. A sent exact revision is never posted twice.
- The successful permission response implementation is the sole approval-history write owner and records the accepted decision only after authoritative success. Controls never performs a second history write. Narrow `IOpenCodeApprovalHistorySession` to read/reuse semantics or replace it with the smallest repo-owned read contract. Remove both response-path calls to `RecordApprovalDecisionForReviewAsync` from `OpenCodeControl.Composer.cs` and `OpenCodeControl.SessionLifecycle.cs`; remove session mutation from the owning helper in `OpenCodeControl.Approvals.cs` while retaining view-only projection from the response-owned `ApprovalHistory`/change notification; update every audited implementer/test. History-write failure is a bounded nonterminal Error and does not replay the side effect.
- Snapshot import never performs persisted reuse. Pending permission/question bodies and active-deletion transcript bodies remain memory-only under the current body-free snapshot contract.

**Staged-context set reconciler**

- Serialize stage, clear-one, clear-all, and prompt admission under one `(Runtime generation, staged-set revision)` owner. Allocate the exact context id client-side before stage POST and retain the expected normalized item so the write is idempotently recognizable.
- Before stage POST, serialize the normalized returned-item shape and the known resulting set. Reject locally when the item, text/label field, item count, or resulting-set JSON cannot fit the frozen `Metadata512K` profile; Runtime cannot create state that its own list repair cannot represent.
- A successful stage response is one bounded `SessionStagedContext.Info`, not the set: require the preallocated id/session/mode/visibility/consume/parts/content and merge that one item into the owned set. A successful clear-one/clear-all response is 204 No Content and applies the exact local removal. Only GET `/session/{id}/context/stage` returns the authoritative full set. A deterministic pre-send failure leaves the prior set unchanged. Once send begins, any missing/failed/oversized response enters `OutcomeUnknown`, blocks further staged-context mutation/prompt admission, and schedules exactly one bounded staged-context-set GET.
- Reconcile stage unknown as committed only when exactly one returned item has the preallocated id and expected normalized content; absent means not committed; duplicate id/content conflict is fail-visible and remains blocked. Reconcile clear-one as committed only when the id is absent, and clear-all only when the set is empty. Never retry a write to discover its outcome.
- Prompt HTTP 204 proves admission, not staged-context consumption. Raw busy ordinals are never authority: run-loop busy and compaction processors can occur before `injectAndConsume`. Bind the accepted visible user prompt to one exact later **normal-pass candidate**: current generation/boundary, `parentID` equals that prompt id, `summary != true`, `time.completed` absent, and no canonical whole Task tool part/subtask marker or `finish=tool-calls` is observed before the qualifying busy. Summary/compaction assistants fail the summary predicate; subtask assistants are disqualified by their source-ordered Task part/completed `tool-calls` evidence before any later parent-session processor busy. Only a canonical processor busy ordered after an undisqualified candidate is sufficient live proof, because selected source has no compaction/subtask branch between normal assistant creation and `injectAndConsume`/that assistant's `handle.process`. All earlier busies are excluded. Keep the admitted set pending until that qualified pair. If error, terminal, reconnect, compaction, or pre-processor failure intervenes, or candidate/part/busy evidence is incomplete or ambiguous, perform one bounded staged-set read because consumption may have occurred without qualified processor busy. Only an empty/expected-consumed set clears local state; retained/conflicting items remain visible and block implicit resubmission.
- Every continuation is generation/revision fenced. Replacement, `/new`, import, terminal boundary, and disposal cancel stale unsent work but preserve unknown-outcome visibility until authoritative set reconciliation or supersession.

Directly applied snapshot-owned facts that the existing schema actually carries, concretely title/model/agent/capability facts, enqueue one coalesced generation-safe recoverable capture/autosave intent without transcript HTTP reads. Existing fingerprint dedupe and autosave-disabled behavior remain.

### 11. Freeze managed versus advanced ownership

- A managed baseline coordinator keys ownership by `(Runtime/session generation, hub connection epoch)`: a generation joining an already-connected hub receives one baseline for the current epoch, and each epoch advance gives every current generation one new baseline. Duplicate connected within one stream is rejected by the transport state machine.
- Direct events arriving while baseline routes are in flight increment lane revisions and win over stale route results.
- The coordinator is installed before subscription callbacks can run. Import/restore establishes the target managed subscription/generation before its complete authoritative baseline and coalesces publication until that baseline plus queued live facts are applied.
- The managed path never creates or keeps the periodic polling task.
- Advanced direct/non-managed per-session SSE retains current reconnect and active-run polling fallback. Generic event handling must branch on topology before baseline or polling decisions.

### 12. Make exact stamped provenance the only built-in artifact path

The user explicitly rejects old release compatibility for branch/runtime/package use.

- Remove `CustomReleaseVersion`, `ReleaseTag`, release download URI metadata, `OpenCodeRuntimeSidecarIdentityKind.Release`, and every version-only/no-stamp acceptance branch from Runtime and SidecarEnsure.
- Accept only the current custom dev version with a required stamp whose parent gitlink, upstream commit, RID, version, and executable SHA-256 exactly match the committed repo state and binary.
- Remove `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH` product fallback and its source-checkout labeling path. Dirty or old source is not an artifact.
- Keep `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` only as an exact-stamp test/operator input; it never weakens provenance. Repo-owned source launchers such as `run-windows.cmd` clear ambient asset/source overrides and consume a ticket for the freshly staged app-local output.
- Default Windows portable packaging must run SidecarEnsure and refuse a runnable ZIP without the exact app-local Windows stamp and exact managed-WSL package provenance. Skip-sidecar and WSL-only app packaging may remain only as explicitly non-runnable/app-only intermediate output and cannot claim a portable Runtime package.
- Slow-test helpers continue to set the exact freshly provisioned asset root. Package launchers continue to reject ambient overrides by default.
- Supersede current dual-identity decisions/docs; historical plans remain historical evidence rather than live authority.

Replace the current path-returning resolver contract with one internal, disposable, one-shot `VerifiedSidecarLaunchTicket` created and consumed in the same launch flow:

1. **Enumerate deterministically:** inspect the exact override root when explicitly allowed, otherwise the exact app-local roots. Reject ambiguity when more than one distinct candidate exists. Traverse each path component with platform no-follow semantics and retain the root/ancestor authority needed by the platform binding below; reject symlink/reparse points and non-regular files. Do not probe a candidate executable or return its path as launch authority.
2. **Read bounded provenance:** open the colocated stamp with no-follow semantics; cap it at 1 MiB, strict UTF-8, JSON depth 32, 4,096-code-unit scalar strings, and duplicate-property rejection. Require exactly one schema/version/RID/parent-gitlink/upstream-commit/executable-name/SHA-256 value and compare all expected source facts before touching executable code.
3. **Bind immutable executable bytes:**
   - **Windows:** open and retain no-delete-share handles for the volume root and every ancestor directory through the candidate root with `FILE_FLAG_BACKUP_SEMANTICS|FILE_FLAG_OPEN_REPARSE_POINT`; reject every reparse tag and any component whose stable volume/file identity changes during traversal. Open stamp and executable while the namespace chain is pinned. Open the executable for read/execute with no write/delete sharing, so pre-existing writers make verification fail and later writers/replacement cannot open; hash that held handle. Derive the application name as the volume-GUID final path from the held file identity, revalidate the complete chain/file identity/length, and keep all directory/executable handles alive until suspended `CreateProcessW` has opened the application. Only then assign containment/resume and dispose the ticket.
   - **Linux current-RID:** open the pinned root and stamp/executable with `openat2(RESOLVE_BENEATH|RESOLVE_NO_SYMLINKS|RESOLVE_NO_MAGICLINKS)` or an equivalent component-by-component `openat(O_NOFOLLOW)` fallback whose identities remain retained. Copy from the pinned executable descriptor into `memfd_create(MFD_ALLOW_SEALING|MFD_CLOEXEC|MFD_EXEC where required)` while hashing; compare the copied hash/length to the stamp; apply and verify `F_SEAL_WRITE|F_SEAL_FUTURE_WRITE|F_SEAL_GROW|F_SEAL_SHRINK|F_SEAL_SEAL`; execute only the sealed descriptor via `fexecve` or `/proc/self/fd/<n>` with an explicit inheritable duplicate. Never execute the mutable source inode.
   - **Managed WSL:** retain the current `wsl.exe --distribution <distro> --exec /bin/sh -lc <runner>` parent supervisor, native-state setup, stdout/stderr forwarding, PID/PGID/start-time ownership, parent-stdin liveness, and TERM/KILL cleanup. Replace only its pathname `setsid -- "$sidecar" ...` child with `setsid -- /usr/bin/python3 -I -S -c <repo-owned embedded verifier> <base64url expected-facts> <candidate-path> <sidecar-args>`. Preflight `/usr/bin/python3` as the distro-owned absolute platform helper and require Python 3 with directory-descriptor `os.open`, `os.memfd_create`, `fcntl` seals, `/proc/self/fd`, and `os.execve`; fail closed if missing. Expected nonsecret facts travel as bounded base64url JSON argv, not stdin, so runner liveness remains unchanged. The embedded program performs duplicate-rejecting bounded JSON parsing, component-safe no-follow open, copy/hash into sealed `memfd`, then immediate `execve` in that same child. Runner metadata/classification records the launched memfd identity/hash plus PID/start/PGID rather than treating the candidate pathname as executable proof. No resolved path or mutable descriptor crosses back to Windows or a later launcher.
4. **Consume once:** the ticket owns canonical diagnostic identity, expected version/hash, Windows namespace/file handles or Linux sealed descriptor, and sanitized failure category. It is single-consumption and generation-bound; disposal before consumption executes nothing. Process startup consumes it directly and keeps the immutable binding alive through successful process creation. Interactive tickets preserve inherited console/stdin/stdout and exit-code forwarding; managed tickets preserve current pipe/job/supervisor containment.
5. **Remove discovery probes:** stamp/source/hash is selection authority. Remove normal resolver `--version` probing. A focused smoke test may execute `--version` only by consuming its own sealed/pinned ticket; that process authorizes nothing later. Normal server launch always creates and consumes a new ticket.

SidecarEnsure uses the same bounded verifier for built outputs and staged package candidates after it has recorded the exact parent/source facts. `OpenCodeManagedSidecarProcessLauncher`, `OpenCodeManagedWslRunnerSupervisor`, managed lease start, `OpenCodeAvalonia.OpenCodeLauncher`, `run-windows`, slow-test provisioning, LiveSmoke, and every dev/package wrapper must call in-process `launch-current`/`launch-managed-wsl` operations that verify and launch without a path handoff. Remove `resolve-current`/`resolve-managed-wsl` output contracts from runnable routes. Package-only validation may consume a read-only verification receipt containing canonical source facts/hash/file identity, but that receipt is not launch authority and cannot be passed to a later pathname launch.

Canary proof is mandatory: every missing/oversized/malformed/duplicate-key/mismatched stamp, wrong RID/gitlink/source/version/hash, ambiguous root, symlink/reparse, ancestor rename/directory swap, stamp/executable swap, same-inode write-after-hash, version-probe, interactive launcher, and WSL-helper case uses an executable canary that records invocation. Every rejection asserts zero invocation. Windows acceptance proves the started image resolves to the pinned volume/file identity and hash; Linux/WSL acceptance proves the executed sealed bytes hash exactly. Unsupported namespace, sealing, `/proc`, Python-helper, or console-preservation primitives fail closed rather than falling back to pathname execution.

No new release identity, release asset, tag, or release publication is in scope. Future release work may introduce a new immutable identity only through its own explicit plan and artifact proof.

### 13. Freeze the managed transport state machine

For every managed current-RID and managed-WSL acquisition:

- process liveness is wired into the hub for the full process lifetime, not only managed WSL;
- redirects are disabled/rejected;
- a new HTTP stream has a 30-second startup budget and its first complete event must be exactly one `server.connected`; wrong, missing, malformed, or duplicate same-stream connected is terminal protocol failure;
- after connected, each heartbeat/useful event advances read liveness; 30 seconds without a complete event is a transport stall and triggers eligible reconnect while the process/endpoint remains valid;
- startup EOF, 408, 429, timeout, socket failure, or 5xx retries only within the bounded 30-second startup budget; 401/403, 404/405, unsafe redirect, malformed/oversized protocol, or process death fails closed immediately;
- established EOF, 408/429/5xx, timeout, socket failure, or read stall reconnects with existing bounded backoff and produces one new epoch baseline;
- `server.instance.disposed` unexpectedly terminates only matching workspace subscribers/catalog observers; `global.disposed` unexpectedly terminates all hub subscribers. Manager-owned expected shutdown records expected-stop intent before either event/completion and emits no false Runtime fault.

These deadlines use existing `TimeProvider` seams and are transport-liveness detection, not product-state correctness polling.

### 14. Bound every authoritative HTTP response through shared route profiles

Replace unbounded `ReadAsStringAsync`/`JsonDocument.Parse` route reads with one shared incremental reader. Every call uses `HttpCompletionOption.ResponseHeadersRead`, rejects redirects, validates status/content type, checks `Content-Length` before allocation, reads at most `limit+1` for chunked/unknown length, decodes strict UTF-8, parses with the profile depth, validates field/item/normalized-memory limits while projecting the smallest owned DTO, and disposes response/content/stream on success, cancellation, oversize, parse failure, and transport failure. Non-success error text is always capped by `StatusAck64K`, redacted, and never authorizes state application.

| Profile | Frozen success-body contract |
| --- | --- |
| `StatusAck64K` | Success authority is status/header only; no-content, boolean, or intentionally ignored success bodies are never buffered and are disposed immediately. Non-success error body is strict UTF-8, 64 KiB, depth 16 when JSON, 2,000 public characters after redaction. |
| `Metadata512K` | 512 KiB encoded, depth 32, 4,096 total collection items, 1.5 MiB normalized estimate. Identities are 4,096 units; other strings may use remaining encoded/profile budget unless an existing narrower field contract applies. |
| `Facts8M` | 8 MiB encoded, depth 32, 4,096 general items, 24 MiB normalized estimate. Identities are 4,096 units; body-bearing fields may use remaining aggregate. Child-task acquisition additionally preserves 100/page, 20 pages, 2,000 messages, 10,000 parts, and 8 MiB aggregate; live child-activity bootstrap uses the narrower 1 MiB, 80-message, 512-part subprofile. |
| `LargeBody80M` | 80 MiB encoded, depth 64, 80,000,000 decoded code units, 192 MiB normalized estimate, 4,096 messages, and 32,768 parts. Identities remain 4,096 and summaries/descriptors 512; transcript text/reasoning/tool input/output/details and other body-bearing strings may consume the remaining aggregate with no invented 8-MiB scalar cap. |

Frozen source-backed route ledger:

| ID | Method/path pattern | Topology / success authority | Profile and projected DTO | Optional/non-success contract | Malformed/oversize disposition |
| --- | --- | --- | --- | --- | --- |
| HR-01 | `GET /global/health` | managed startup probe and Runtime health; success status only | `StatusAck64K`; no success DTO/body read | no 404 optionality; 401/403/404/405 follow transport table; bounded redacted error | startup retries/fails by startup table; post-start active health failure is owning-boundary terminal |
| HR-02 | `GET /debug/stream-diagnostics` | diagnostic-only snapshot | `Metadata512K`; payload-free diagnostic DTO | 404 means unsupported; all non-success remains diagnostic-only | record bounded diagnostic failure; never fault product/convergence |
| HR-03 | `GET /provider`, `/agent`, `/command` | shared managed bootstrap capabilities | `Facts8M`; provider/model, agent, command DTOs | 404 means explicit unsupported route; other non-success => route `Unknown` | malformed/oversize degrades only that capability route and records bounded diagnostic; no active transcript fault |
| HR-04 | `GET /find/file?...limit<=200` | user file-mention query | `Metadata512K`; at most 200 file options | no optional 404 contract | fail that user operation visibly/nonterminal; no Runtime-boundary fault |
| HR-05 | `GET /session`, `GET /session/{id}` for catalog | catalog generation/list/item | `Facts8M`; session summary/item DTO | list 404 => catalog unsupported; item 404 => null | invalidate/fail only current catalog request/generation; do not poison active Runtime |
| HR-06 | `POST /session`, `GET /session/{activeId}` for create/attach/baseline/import | setup or active session identity | `Facts8M`; exact `SessionInfo` | create has no optional status; attach 404 => setup failure | before activation, fail/rollback setup; for current active core baseline/import, terminal owning Runtime with no partial apply |
| HR-07 | `GET /session/status` | active/baseline status map | `Facts8M`; bounded exact-session status projection | no optional 404 contract | active core baseline/targeted status repair failure is terminal; stale generation discarded |
| HR-08 | `GET /session/{id}/todo` | optional task-progress lane | `Metadata512K`; at most 4,096 Todo DTOs | 404 => task-progress unsupported | mark lane `Unknown`/degraded and bounded visible diagnostic; event ingestion continues |
| HR-09 | `GET /session/{id}/children` | active route ownership, catalog child list, or child-task acquisition | `Facts8M`; bounded session references | 404 => unsupported when optional; fail-closed caller retains its explicit failure | active route-ownership baseline failure is terminal; catalog/child-acquisition caller uses its frozen generation-local/feature-local fail-closed policy |
| HR-10 | `GET /session/{id}/turns` | optional authoritative work boundaries | `Facts8M`; at most 4,096 turn DTOs | 404 => unsupported; transport/invalid JSON => route `Unknown` | mark work-boundary lane unavailable/stale with bounded diagnostic; a terminal closure requiring this authority cannot claim completion and faults only through the core finalization row |
| HR-11 | `GET /permission`, `GET /question` | baseline/terminal cleanup or exact response-unknown repair | `Metadata512K`; bounded permission/question sets | no optional 404 contract in supported artifact | baseline/core cleanup failure is terminal; response-unknown repair stays visible/nonactionable and never retries; stale generation discarded |
| HR-12 | `POST /permission/{id}/reply`, `POST /question/{id}/reply|reject` | exact-revision interaction side effect; success status only | `StatusAck64K`; success body ignored | non-success before transport send is deterministic failure; once send begins, any missing/non-success/oversized error response is unknown | enter exact kind `ResponseUnknown`, one HR-11 read, no second POST; permission history writes only after authoritative success |
| HR-13 | `POST /session/{id}/context/stage` | stage one exact preallocated item | `Metadata512K`; one exact staged `Info` | 404 => staged route unsupported | after send begins, malformed/oversize/mismatch => `OutcomeUnknown`, one HR-14 read; no local merge or retry |
| HR-14 | `GET /session/{id}/context/stage` | authoritative staged set/baseline/unknown repair | `Metadata512K`; full bounded set | 404 => staged route unsupported | unknown repair remains visible/blocked; baseline marks staged capability unavailable; no partial set apply |
| HR-15 | `DELETE /session/{id}/context/stage[/{contextId}]` | clear-all/one; success 204 | `StatusAck64K`; no success body | 404 => staged route unsupported | after send begins, non-success/missing result => `OutcomeUnknown`, one HR-14 read; no retry |
| HR-16 | `POST /session/{id}/prompt_async`, `/abort`, `/command`, `/shell` | prompt admission, post-finalizer abort, or command/shell admission; success status only | `StatusAck64K`; prompt/abort no-content/boolean and command/shell returned message bodies intentionally unread/disposed | no optional 404 contract | prompt unknown uses optimistic/admission repair plus staged-set reconciliation; abort unknown remains cancelling until terminal evidence; command/shell unknown is visible and event/FSM-repaired; no blind POST |
| HR-17 | `POST /session/{id}/message` | visible-context append returns one message | `LargeBody80M`; exact returned message DTO | 404 => visible-context route unsupported | fail operation visibly; after coherent response apply idempotently with event; malformed/oversize applies nothing |
| HR-18 | `GET /session/{id}/transcript_window`, `/compacted_range` | transcript/work-boundary or archive authority | `LargeBody80M`; transcript window/range DTO | compacted-range 404 => recall unsupported; transcript route required | active finalization/baseline malformed/oversize is terminal; recall operation fails visibly/stale without poisoning unrelated Runtime |
| HR-19 | `GET /session/{child}/message?limit=64`, live bootstrap `?limit=80`, paged acquisition `?limit=100[&before]` | diagnostic child sample, active/reconnect child-activity initialization, or completed child-task acquisition | `Facts8M`; diagnostic summary; live bootstrap subprofile exactly 1 MiB/80 messages/512 parts; acquisition page under 8-MiB/100-page-item/20-page/2,000-message/10,000-part aggregate | no optional 404 for a proven child | diagnostic sample failure remains diagnostic; live bootstrap failure marks only that child activity initialization failed/nonpublishable until its allowed binding-generation/reconnect reset; completed acquisition failure is feature-local fail-closed/privacy-preserving omission; neither uses broad transcript fallback or faults siblings |
| HR-20 | `POST /session/{id}/summarize|revert|unrevert|fork|share`, `DELETE .../share` | runtime action response | `Facts8M`; action-specific compact/session/share/fork DTO | no generic optional status | undo/redo => one transcript/work-boundary repair; share/unshare => one session-info repair; compact => FSM/events; fork => lifecycle/children evidence or visible unknown with no retry; setup remains safe |
| HR-21 | `/global/event`, advanced `/event[?sessionID]`, diagnostic protocol streams | streaming SSE, not document response | excluded from document profiles; governed by AC-03/Design 2/13 framing and liveness | streaming status errors still use bounded redacted `StatusAck64K` text | event transport table; never route through document reader |

SidecarEnsure currently has no HTTP client response surface; the inventory records that explicit zero rather than inventing a profile. Maintain a compile-time/source inventory test: every `HttpClient.Send*`, `Get*`, `Post*`, and response-content read in managed Runtime, server startup, lease/bootstrap, child acquisition, session actions, operator/staged paths, diagnostic probes, launch tools, and SidecarEnsure must map to exactly one HR row or the HR-21 streaming exclusion. The expected ledger above is test data, so selecting merely “some profile” cannot pass. Fake handlers prove route-specific status/body contracts, header rejection without body read, chunked `limit+1`, strict UTF-8/depth/field/item/normalized-memory boundaries, cancellation, response disposal, empty body, error redaction, and exact disposition. Representative current-artifact proof records route/profile/size/status metadata without payload content.

## Frozen Managed Event Matrix — Plan v6

`Notify` names exact existing `OpenCodeSessionChangeKind` flags. `Persist` means coalesced recoverable capture/autosave only after the named authoritative boundary.

| Event | Recipients | Direct reducer | Exact reconcile/finalization | Notify / Persist | Incomplete, malformed, or failure policy |
| --- | --- | --- | --- | --- | --- |
| `server.heartbeat` | diagnostics/liveness | none | none | none | metadata only; observer failure isolated |
| `sync` variants | diagnostics | none | none | none | metadata only; zero product/catalog entries |
| `server.connected` | managed active sessions + catalog observers; directoryless global | advance connection epoch; stale old route claims | one baseline per `(Runtime generation, epoch)`; catalog invalidation only | actual baseline diff flags; Persist once if stable | must be first/unique in stream; baseline core failure follows terminal table; no advanced-path broadening |
| `server.instance.disposed` | exact workspace active/catalog subscribers | quiesce matching managed boundary and clear route claims | none; no reconnect/recreate for disposed instance | unexpected active Runtime `Error|State`; catalog `SessionCatalog` | expected manager stop is quiet; unrelated workspaces survive |
| `global.disposed` | all managed hub subscribers | quiesce all managed boundaries and clear hub routes | none | unexpected active Runtimes `Error|State`; catalog invalidation | expected manager shutdown is quiet; unexpected is process-wide terminal |
| `session.status` | exact; exact parent for child | apply complete busy/retry/idle with per-boundary busy ordinal; parent child activity | phase FSM: first run busy, later processor busy, clean/preprocessor/processor-error idle rules, continuation supersession, conditional operator cleanup; no immediate status GET | `State`; parent `ToolActivity|TaskProgress`; Persist once at closed boundary | missing/invalid status with exact id => one bounded HR-07 repair; identity conflict => protocol terminal |
| `session.idle` | exact | idempotent deprecated state indication | never closure authority; merge only for visible compatibility state | `State` only on actual change; no independent Persist | never a second read or finalization |
| `message.updated` | exact; exact parent for child ownership | apply coherent message info, never aggregate `parts[]`; bind exact assistant to accepted boundary | transcript window only for admission/unknown/repair gap; exact assistant `time.completed` + error/finish is processor-cleanup phase evidence but never closure without qualifying later idle/baseline | exact `Transcript|State`; parent `ToolActivity|TaskProgress`; Persist at FSM closure | coherent but incomplete => bounded HR-18 repair; owner conflict => protocol terminal |
| `message.part.updated` | exact; parent only for coherent whole tool part | apply whole part; update exact child activity | transcript only for missing message/part/order gap; children only for unresolved Task route metadata; never terminal closure authority | exact `Transcript`; parent `ToolActivity|TaskProgress`; Persist at FSM closure | non-tool remains direct-only; coherent incomplete => bounded transcript repair; owner conflict => terminal |
| `message.part.delta` | exact only | append validated text/reasoning delta | transcript only for repairable missing/order gap | `Transcript`; no immediate Persist | malformed delta with exact owner => transcript repair; never parent |
| `message.removed` | exact only | tombstone/remove exact message | transcript only when local tombstone cannot safely represent removal | `Transcript`; Persist after stable repair | unsafe identity => terminal |
| `message.part.removed` | exact only | tombstone/remove exact part | transcript only when local tombstone cannot safely represent removal | `Transcript`; Persist after stable repair | unsafe identity => terminal |
| `permission.asked` | exact; proven parent stage | direct exact pending row/revision; parent nonactionable staging | bounded permission read only if incomplete/conflicting; generalized claim/persisted-reuse intent after safety proof | direct `Approval|State`; parent only after proof; no snapshot Persist | malformed exact id => permission read; unsafe parent stays hidden; response owner retains pending/unknown |
| `permission.replied` | exact; proven parent stage | clear/tombstone exact request and generalized claim | bounded permission read only for unknown/conflict/send-unknown; successful response owner alone writes history | `Approval|State`; no snapshot Persist | terminal-before-asked tombstone; no resurrection or duplicate history write |
| `question.asked` | exact; proven parent stage | direct exact pending row/revision; parent nonactionable staging | bounded question read only if incomplete/conflicting; generalized response claim after safety proof | direct `Question|State`; parent only after proof; no snapshot Persist | malformed exact id => question read; unsafe parent stays hidden; response owner retains pending/unknown |
| `question.replied` / `question.rejected` | exact; proven parent stage | clear/tombstone exact request and generalized claim | bounded question read only for unknown/conflict/send-unknown | `Question|State`; no snapshot Persist | terminal-before-asked tombstone; no resurrection or second POST |
| `todo.updated` | exact only | apply complete bounded list | GET Todo only if payload is incomplete but identity safe | exact `TaskProgress|Capabilities`; Persist only if current schema carries resulting stable capability facts | invalid identity => terminal; invalid list => targeted repair |
| `session.updated` | exact; exact parent lifecycle; catalog invalidation | apply coherent title/share/revert/session facts; update route claim | session info only if incomplete; transcript/work-boundary reconcile when coherent revert cursor changes; parent children only for child lifecycle | exact diff of `Title|Capabilities|State`, plus `Transcript` for revert change; parent `Children|TaskProgress`; Persist schema-owned title/session facts | outer/nested/directory/parent conflict => terminal |
| `session.created` | exact if subscribed; exact parent; catalog invalidation | establish coherent child route/lifecycle | parent children plus Task metadata only | parent `Children|TaskProgress`; catalog `SessionCatalog`; Persist when active | incomplete/contradictory lifecycle => terminal; no workspace fanout |
| `session.deleted` | exact; pre-retraction parent; catalog invalidation | active direct uses fixed terminal-deletion policy; parent removes child after delivery | parent children only; never GET deleted session | direct `Error|State`; parent `Children|TaskProgress`; catalog `SessionCatalog`; retained transcript/title are memory-only | duplicate idempotent; no recovery/resubscribe/autosave claim |
| `session.compacted` | exact only | mark bounded transcript window stale; supersede armed error when continuation is source-coherent | one bounded transcript/work-boundary read; closure remains status-FSM-owned | `Transcript|Capabilities`; Persist at FSM closure | invalid exact payload => transcript repair or protocol terminal by identity |
| `session.error` with exact session | exact only | apply bounded sanitized error and enter the FSM state selected by observed busy/assistant/processor phase; closed-boundary outer error annotates without reopening | pre-busy route error, preprocessor error, processor cleanup, overflow, abort, continuation, and reconnect follow Design 9; then one final HR-18 read + conditional operator cleanup | `Error|State`; Persist at FSM closure | no parent fanout; raw error never exported; processor-active idle before terminal assistant completion cannot close |
| `session.error` without session | diagnostics only | none | none | none | bounded category/workspace metadata only; no Runtime/catalog attribution |
| `session.diff` | diagnostics only | none | none | none | zero product/catalog entries; Undo/summary converge through authoritative operation/events |
| `permission.updated` | diagnostics only | none | none | none | unsupported selected event; artifact contradiction requires replanning |
| unknown selected-sidecar event | diagnostics only after safe classification | none | none | none | no dynamic support advertisement or product delivery |

## Frozen Managed Operation Matrix — Plan v6

Every mutator checks one current boundary/generation gate before local mutation or send, links in-flight work to terminal-boundary cancellation, and discards response continuation when its captured generation is no longer current. After a latched terminal fault, every mutator fails closed; documented read-only inspection/catalog/recall/export operations remain separately governed by their existing contracts.

| Operation | Pre-route ownership | Response/direct fact | Event/authoritative closure | Notification/persistence | Failure/generation policy |
| --- | --- | --- | --- | --- | --- |
| Initialize/create/attach | create managed generation and subscription before baseline/action | create/attach identity | one connection-epoch baseline plus queued live facts | exact diff flags; stable Persist | rollback failed setup; accepted lifetime excludes caller token |
| Import snapshot / latest autosave restore | stop old generation; establish target subscription and publication gate first | staged snapshot is provisional | complete target baseline, then merge queued live facts before publication | one `All`-equivalent exact diff; Persist once; no persisted reuse | rollback/fault per import contract; stale old/target work discarded |
| Fresh prompt / active follow-up | record accepted visible prompt id/run boundary and current staged-set revision before POST | HR-16 success proves admission only | ordinary message/part/status plus phase FSM; undisqualified normal-pass assistant candidate parented to that prompt followed by later processor busy proves staged consumption; summary or pre-busy Task/`tool-calls` subtask evidence disqualifies; otherwise HR-14 read | `Transcript|State|Capabilities`; Persist at closure | send-unknown uses exact admission/optimistic repair without repeat POST; unknown staged consumption blocks implicit resubmission; no watchdog |
| Retry last turn | same ownership as fresh prompt; reject when no exact retry source | true alias of prompt admission with exact retry identity | prompt event/finalization row | prompt flags/Persist | common terminal/generation gate; no separate polling path |
| Stage / clear staged context | serialize generation/set revision; preallocate exact stage id/expected item; prove item and resulting set fit `Metadata512K` before send | HR-13 returns one exact item and merges it; HR-15 204 applies exact local removal; pre-send failure preserves prior set | send-unknown => exactly one HR-14 GET; compare exact id/content for stage, absence for clear-one, empty for clear-all | `Capabilities|State`; Persist only schema-owned selections | unknown/conflict blocks later stage/clear/prompt; no write retry; stale continuation discarded |
| Runtime command | record command/run generation before POST | HR-16 status proves admission; returned body is intentionally ignored | selected events plus phase FSM; unknown remains visible and event-repaired without repeat POST | exact affected flags; Persist at closure | command failure does not start polling |
| Shell command | record command/run generation before POST | HR-16 status proves admission; returned body is intentionally ignored | selected message/part/status plus phase FSM | `Transcript|State|Capabilities`; Persist at closure | common terminal/generation gate; no ambient process fallback or repeat POST |
| Cancel | record exact target message/run and `Cancelling` before abort | HR-16 abort success is post-finalizer closure; send-unknown remains cancelling | phase FSM and conditional operator/staged cleanup; terminal event can resolve unknown | `State`, then final flags/Persist | delayed response, duplicate idle, caller cancel, replacement fenced; no repeat abort |
| Permission/question reply/reject | generalized atomic claim over kind/target/request/revision before POST | successful bounded response clears exact row/claim; permission owner writes history once | terminal event or one bounded kind-specific set read repairs unknown outcome | exact `Approval|Question|State`; no snapshot Persist | human/auto permission and all question paths share owner; stale requests cannot post/resurrect; no second POST |
| Visible-context append | record generation before POST | authoritative returned message applies directly | matching event is idempotent; no broad refresh | `Transcript`; coalesced Persist | response/event order permutations fenced |
| Undo / Redo | record operation revision | authoritative response/session facts | one explicit transcript/work-boundary operation reconcile plus selected session/message events; never `session.diff` | `Transcript|State|Capabilities`; Persist | action failure preserves prior generation; stale read discarded |
| Fork | create target identity/generation only after authoritative response | returned child/fork session info | subscribe-before-baseline target attach | exact attach flags; Persist after baseline | failed target setup leaves original safe |
| Share / Unshare | record session-info lane revision | response or coherent `session.updated` applies share state | session-info read only if response/event incomplete | exact `Capabilities|State`; Persist if snapshot-owned | no transcript refresh or polling |
| Set model / variant / agent | capture generation and prior selection | local selected capability fact; later prompt carries selection | no HTTP reconcile unless operation already owns one | exact `Capabilities`; coalesced schema-owned Persist | terminal/stale generation rejects or rolls back local continuation |
| `/new` / reset | record expected-stop reason; stop active generation | clear active state and enter catalog generation | catalog subscription only | `All` exact reset diff; no active Persist | no false terminal fault; stale active work discarded |
| Title/Todo/compaction/child facts | current generation/route ownership | direct event payload | row-specific exact repair/finalization | matrix flags and Persist policy | no catch-all refresh/watchdog |

## Frozen Terminal-Cause Table — Plan v6

| Cause | Boundary result |
| --- | --- |
| Expected Runtime dispose, `/new`, active replacement, catalog replacement, or clean shared-hub shutdown | reason-coded expected stop; unregister/clear/await externally; no Error/State fault |
| Stale generation/connection completion | discard and record metadata only; never clear current ownership |
| Missing/oversized/malformed/duplicate-key/mismatched sidecar stamp, old release version, source-launch request, dirty/stale artifact, ambiguous root, symlink/reparse candidate, wrong RID/hash/gitlink, namespace/same-inode mutation, unavailable pinned-namespace/sealed-memory/Python-helper primitive | startup fails closed before any candidate invocation, including `--version`; canary remains unexecuted; no alternate pathname/binary/source path |
| Startup EOF, timeout, socket reset, HTTP 408/429/5xx | retry only inside one 30-second startup budget; fail startup when exhausted |
| Established EOF, read-idle stall, timeout, socket reset, HTTP 408/429/5xx while endpoint/process remains eligible | reconnect with existing bounded backoff; listener-first connected boundary starts one baseline per current generation |
| First/post-start 401/403, 404/405, unsafe redirect, process/liveness death | terminal hub reason; all current subscribers on that endpoint quiesce and fault visibly once |
| First event not exactly one `server.connected`, duplicate same-stream connected, malformed JSON, invalid UTF-8, oversized line/envelope, contradictory identity/schema | terminal protocol reason; no reconnect loop |
| Oversized/malformed authoritative core baseline, transcript, session, status, or route-ownership HTTP response | owning current Runtime boundary faults visibly and quiesces; no partial apply or generic retry |
| Oversized/malformed operator/staged-context response after send begins | exact operation enters `ResponseUnknown`/`OutcomeUnknown`; one bounded set read is the only repair; conflicting repair remains visible and blocked |
| Unexpected `server.instance.disposed` | matching workspace product/catalog boundaries fault; unrelated workspaces survive |
| Unexpected `global.disposed` | every current boundary on that hub faults; manager-marked expected shutdown remains quiet |
| Product handler exception | remove/fault only that subscription and owning Runtime; siblings continue |
| Core active-session baseline/reconcile/merge exception | latch owning Runtime, cancel core work, unregister product delivery, no restart |
| Optional unsupported capability | existing explicit degraded capability policy; no generic terminal promotion |
| Child activity initialization/acquisition/identity failure | documented feature-local fail-closed/nonpublication/privacy-preserving omission; reset only at allowed generation/reconnect |
| Persisted-grant history/interaction response failure | exact request remains visible or outcome-unknown; bounded nonterminal Error/diagnostic; no duplicate POST/history write and no ingestion fault |
| Autosave/recoverable persistence failure | preserve current documented visible Error behavior without event-boundary termination |
| Diagnostic/catalog/public callback exception or permanent block | isolate that callback occurrence, preserve family-specific bounded pending semantics, continue product/other callbacks; disposal detaches without waiting |
| Active `session.deleted` | fixed `Faulted` policy from AC-21; no GET/recreate |

After any terminal Runtime boundary fault, later product events, route intents, persistence side effects, and mutating actions fail closed until explicit host replacement/disposal. Read-only inspection of retained state remains available where current public contracts permit it.

## Failure, Concurrency, And Platform Matrix

| Intersection | Required behavior/proof |
| --- | --- |
| Publish during global stream acquisition | event appears after connected or in the post-listener baseline; no gap |
| Late Runtime joins an established hub epoch | new `(generation, epoch)` baseline runs once; existing Runtime does not duplicate |
| Reconnect during attach/import baseline | old composite key is fenced; one current generation/epoch baseline wins |
| Blocked subscriber + fast sibling + 512 events | fast sibling drains; blocked sequence remains exact; shared reader never waits |
| Variable payload sizes/duplicate direct/parent recipients | item/logical-byte counters remain exact/nonnegative; aggregate semantics documented |
| Handler throw versus dispatch/dispose/replacement | one reason/registry removal/completion; expected generation wins where applicable; no self-await |
| Reconciler enqueue-at-exit/failure-with-pending/disposal-during-I/O | no lost wakeup/restart; terminal or expected disposition follows table |
| Old status/Todo/session-info/children response after newer event | only stale lane discarded; newer fact and unrelated fresh lanes remain |
| Lifecycle versus old `/children` snapshot in both orders | epoch/token precedence is deterministic; stale snapshot cannot add/remove/poison newer authority |
| Reconnect with child removal/reparent | old claims stale immediately; direct child continues; baseline establishes only current parent |
| Child deletion/parent deletion | recipients selected before exact retraction; no later cross-route |
| Parent operator duplicate/conflict/terminal-before-asked | no unsafe row/action/reuse; tombstone and direct precedence hold |
| Clean completion status-idle after one or many message/part commits | canonical status-idle enters `Closing`; one bounded final read/capture; commits and deprecated idle cannot close independently |
| Pre-busy route error with no Runner idle | source-known post-unwind error enters `Closing`; one bounded final read; no timer/status poll |
| Busy + no assistant + error + Runner idle | `PreProcessorErrorPending`; Runner idle closes; reconnect requires coherent accepted-prompt/prior-busy/no-assistant/idle composite rather than status alone |
| Processor error + early idle + delayed cleanup + terminal assistant update + Runner idle | early idle cannot close; exact terminal assistant completion qualifies only the later idle; one closure/read/capture |
| Processor/compaction overflow error + terminal assistant update + first Runner idle | no assumed early idle; completion precedes and qualifies the first idle, which closes exactly once |
| Runner idle followed by outer route error | idle already follows all run commits; late error annotates the closed boundary without reopening or another transcript read |
| Processor error/completion followed by continuation/compaction/busy | continuation supersedes the armed error boundary; stale idle cannot close the continuing run |
| Successful abort with no transcript mutation or response/event reordering | pre-recorded target plus successful post-finalizer response closes once; delayed status/deprecated idle is idempotent |
| Repeated status-idle + deprecated idle + compaction/error | one logical FSM closure and exact notification set; deprecated idle is never authority |
| Interruption silently removes operator request | one conditional permission/question read clears it; no read when none pending |
| Persisted reuse versus permission reply/reconnect/replacement | one generalized exact-revision claim wins; at most one POST and one history write; unknown outcome gets one bounded set read |
| Question reply versus reject/terminal/reconnect/replacement | one generalized exact-revision claim wins; no duplicate POST; unknown outcome gets one bounded question-set read |
| Stage/clear response lost after server commit | preallocated id/set revision plus one bounded set read classifies committed/not-committed/conflict; no blind write retry |
| Stage success / clear success / response loss | stage validates one returned `Info`; clear validates 204; only list returns set; unknown uses exact set read and no blind retry |
| Prompt admitted with compaction/subtask/summary work before normal assistant | no raw busy clears staged state; summary fails candidate predicate and subtask Task/`tool-calls` evidence disqualifies before later busy; only undisqualified accepted-prompt-parented normal candidate plus later processor busy proves consumption; otherwise HR-14 GET |
| Import events during target baseline | no event gap, stale publication, persisted reuse, or old-generation mutation |
| Cancel event before abort response | pre-recorded target yields correct final state; failure rollback is idempotent |
| Throwing/blocked first/middle/last public observers | product/reconcile and other callback lanes continue; bounded pending state |
| Ready→Faulted / approval→question while callback blocked | family reducer preserves terminal severity and current actionable identities; no generic flag loss |
| Silent stream after heartbeat | 30-second TimeProvider deadline reconnects or terminal-faults by process status; no product-state poll |
| Instance/global disposal versus manager shutdown | expected intent suppresses false faults; unexpected scope faults exactly matching subscribers |
| Rejected sidecar candidate with executable canary | bounded stamp/source/hash validation fails before any `--version` or server invocation; canary count remains zero |
| Ancestor rename/directory swap on Windows | retained no-delete-share root/ancestor/file handles plus volume-GUID application path keep `CreateProcessW` on the verified identity or startup fails before invocation |
| Same-inode/source write after hash on Linux/WSL | process executes sealed copied `memfd` bytes, never the mutable source descriptor/path; hash remains exact |
| `run-windows` with ambient old override | launcher clears override and consumes one verified ticket for the freshly staged exact app-local artifact |
| Portable package with sidecar ensure skipped/stale folder | cannot produce a runnable Runtime package or claim sidecar availability |
| Single transcript body string above 8 MiB but within aggregate / near-aggregate multibyte or escaped JSON | `LargeBody80M` accepts until existing 80M-code-unit/80-MiB/192-MiB aggregate; identity/summary caps remain narrow |
| Oversized `Content-Length` / chunked route body / invalid UTF-8 / excessive depth or items | shared profile rejects at the exact HR-ledger boundary, disposes response, applies no partial state, and follows that row's core/optional/unknown-outcome disposition |
| Managed WSL / mapped drive / external workspace override diagnostics | same canonical workspace/comparer as routing; no cross-workspace metadata attribution |
| Public `ServerEndpoint` disconnect | no managed lease/hub; per-session reconnect/polling settles as documented |
| Sustained overload | diagnosed by item/byte growth; no silent drop/capacity fault; no claim of physical memory ceiling |

## Implementation Work Units

### WU0 — Rebase, authority routing, upstream workspace, and overlap

1. Reuse this task worktree if valid; fetch/rebase/integrate only through current repo workflow at implementation start.
2. Inspect newly landed performance/event changes and refresh all source/test/doc anchors.
3. Update `plans/README.md` and both source-plan headers to route here before product edits.
4. Initialize `upstream/opencode` only inside this task worktree, verify clean exact gitlink/remote, and create a task-scoped `avalonia/event-runtime-convergence` branch.
5. Record selected base/source commit and exact stamped-dev artifact/provenance matrix; record the user's supersession of dual release/dev acceptance and no-release scope.

Exit: authority is unambiguous, overlap is classified, and the coordinated parent/upstream workspace is safe.

### WU1 — Close the selected-sidecar listener acquisition gap

1. Implement eager global-listener registration before connected using the sibling `/event` lifetime precedent.
2. Add a deterministic handler/stream test that holds before connected emission, proves listener registration, emits in that interval, observes connected then event FIFO, proves disposal restores listener count, repeats reconnect, and fails against the old lazy implementation.
3. Run appropriate upstream validation and create the local upstream commit on `avalonia/event-runtime-convergence`.
4. Record the commit as local-only and retain this assigned worktree. Current publication authority defers the exact safe non-force upstream branch push until a later explicitly authorized parent closeout; local parent candidate validation does not publish merely to unlock build/test.

Exit: the exact upstream commit is source-validated and locally committed; remote fetchability remains a closeout gate and artifact proof remains WU9.

### WU2 — Bound and type canonical envelopes and lanes

1. Add global line/envelope limits and duplicate-safe identity parsing.
2. Implement the Plan v6 numeric budget table with strict byte-level UTF-8, multiline SSE, depth, identity, field-aware string, array, text, and normalized-memory enforcement.
3. Implement the identity table, diagnostic-only events, canonical tool-part parent eligibility, selected disposal events, and terminal protocol classification.
4. Introduce typed catalog/connection lanes and remove the synthetic catalog session id.
5. Add the shared `ResponseHeadersRead` incremental route reader, four frozen profiles, exact HR-01–HR-21 call-site ledger, source inventory enforcement, and row-specific disposition plumbing.
6. Add boundary-minus-one/exact/plus-one, `Content-Length`/chunked `limit+1`, single transcript strings above 8 MiB, near-aggregate ASCII/multibyte/escaped JSON, invalid UTF-8, multiline, depth/field/item/normalized-memory, cancellation/disposal, status/empty-body, classification, identity, workspace, sessionless-error, disposal-event, unsupported-event, and no-partial-apply tests, including HR-19 diagnostic `limit=64`, live `limit=80` at 1 MiB/80 messages/512 parts, and paged `limit=100` acquisition dispositions.

Exit: one bounded event parser supplies exact lane/recipient authority and one bounded HTTP reader supplies every authoritative route fact.

### WU3 — Implement product FIFO, diagnostics, and observer isolation

1. Replace bounded product channels with unbounded single-reader FIFO.
2. Add item/logical-byte/high-water/terminal accounting and bounded diagnostics.
3. Add isolated catalog and callback-family-specific semantic notification lanes with exception containment and nonawaiting disposal.
4. Prove blocked/throwing observers, Ready→Faulted/current actionable identity preservation, keyed catalog invalidation, sibling delivery, terminal unread accounting, unsubscription, and disposal behavior.

Exit: no observer or valid burst can kill/block the shared product boundary.

### WU4 — Implement epoch-fenced child routes and parent safety

1. Add connection/event ordinals, route observation tokens, owner-generation snapshot replacement, conflict poisoning, and stale-epoch invalidation.
2. Implement exact lifecycle/delete ordering and canonical parent-consumable types.
3. Add parent operator staging, tombstones, direct precedence, and actionability gates.
4. Prove all lifecycle/snapshot/reconnect/delete/operator permutations at hub and Runtime levels.

Exit: directory fanout is gone and parent state/actionability is exact.

### WU5 — Implement reason-coded subscription and reconciler lifecycles

1. Separate setup tokens from accepted lifetime tokens.
2. Implement idempotent terminal reasons, registry removal, worker completion, generation supervision, and lock-safe disposal.
3. Refactor one tracked exact reconciler with no-lost-wakeup state and per-lane observation revisions.
4. Implement composite `(Runtime generation, connection epoch)` baseline ownership and late-subscription/reconnect fencing.
5. Implement the complete transport state machine, 30-second startup/read-idle deadlines, strict first connected, all-managed process liveness, disposal events, terminal taxonomy, feature-local child exceptions, and post-fault quiescence.

Exit: dead-but-live, stale overwrite, unobserved refresh fault, and silent restart states are impossible.

### WU6 — Implement the event matrix and terminal arbiters

1. Implement every Plan v6 event row with exact flags, persistence effect, and malformed policy.
2. Remove normal-path route I/O from event ingestion.
3. Implement the phase-aware pre-busy/preprocessor/processor/error-overflow/late-outer-error/reconnect terminal FSM, exact assistant-completion evidence, successful-abort closure, continuation supersession, one final bounded read/capture, and conditional terminal operator cleanup.
4. Implement one generalized atomic permission/question response owner, kind-specific send-unknown set repair, and active-deletion memory-only semantics.
5. Make the successful permission response owner the only approval-history writer; narrow the repo-owned history contract to read/reuse semantics and remove duplicate writes from `OpenCodeControl.Composer.cs`, `OpenCodeControl.SessionLifecycle.cs`, and the mutation branch in `OpenCodeControl.Approvals.cs` while retaining view projection.
6. Replace defect-preserving `session.diff`/`permission.updated` fixtures with canonical events.

Exit: AC-15 through AC-21 are represented by deterministic table-driven proof with no catch-all refresh.

### WU7 — Implement operation, import, cancellation, and persistence convergence

1. Inventory every public mutator and implement every operation-matrix row/common terminal-generation gate, including subscribe-before-baseline import publication gating.
2. Record cancellation target before abort and prove response/event permutations.
3. Implement the serialized staged-context set reconciler with client-known ids, pre-send item/resulting-set profile admission, one-item stage response, 204 clear response, GET-only exact set comparison, no blind retry, blocked unknown state, and accepted-prompt-parented undisqualified normal-pass candidate plus later processor-busy/GET consumption proof; summary and source-ordered Task/`tool-calls` subtask evidence disqualify candidates.
4. Add title/direct-fact recoverable capture independent of transcript reads.
5. Preserve route/revision/fingerprint/generation fencing and exact notifications.

Exit: every current mutator has a no-watchdog final-state path.

### WU8 — Remove stale sidecar paths and managed watchdog ownership

1. Remove release-version/no-stamp acceptance, release identity/download metadata, source-launch fallback, and their positive tests/docs from built-in Runtime and SidecarEnsure.
2. Replace path-returning resolution with the bounded duplicate-safe stamp verifier and one-shot `VerifiedSidecarLaunchTicket`; implement Windows retained complete-namespace/file handles with volume-GUID `CreateProcessW`, Linux sealed-`memfd` execution, and managed-WSL `/usr/bin/python3` copy/hash/seal/exec without a pathname handoff.
3. Require exact stamp/gitlink/source/RID/version/hash for every app-local, override, and managed-WSL built-in artifact; reject ambiguous roots, links/reparse points, non-regular files, duplicate stamp keys, ancestor/same-inode mutation, missing helper/sealing/namespace primitives, and every mismatch before invocation.
4. Migrate `OpenCodeManagedSidecarProcessLauncher`, `OpenCodeManagedWslRunnerSupervisor`, managed leases, `OpenCodeAvalonia.OpenCodeLauncher`, `run-windows`, slow-test helpers, LiveSmoke, SidecarEnsure, and every dev/package wrapper to in-process verify-and-launch commands or non-launch receipts. Remove runnable `resolve-current`/`resolve-managed-wsl` path outputs. Preserve interactive console and managed containment semantics; classify skip/WSL-only packaging as non-runnable app-only output.
5. Add executable canary, ancestor/directory swap, same-inode write, stamp/executable swap, interactive console, helper-preflight, and launch-race tests proving zero rejected-candidate invocation and exact pinned/sealed-byte launch on Windows, Linux, and managed WSL; remove normal version probing and require a separate consumed ticket for any test-only probe.
6. Remove every managed call/keepalive/task ownership path for periodic polling.
7. Keep polling only under advanced non-managed topology with naming/diagnostics that cannot imply managed use.
8. Add structural managed-negative, advanced-positive, and public `ServerEndpoint` reconnect/polling tests without injected-client shortcuts.

Exit: no built-in sidecar code executes before exact immutable provenance binding, branch/package launches cannot select stale/unproven bytes, managed polling cannot false-pass by finishing before a timer, and advanced behavior remains proven.

### WU9 — Align source/gitlink/pins and prove the selected artifact

1. After the WU1 local upstream commit and coherent parent source/test/pin candidate exist, update the parent gitlink and both expected-source pins together and create an unpushed local **prevalidation parent commit**; SidecarEnsure reads `HEAD:upstream/opencode`, so staged/working-tree gitlinks are insufficient.
2. Prove equality among `HEAD:upstream/opencode`, submodule HEAD, resolver pin, SidecarEnsure pin, bounded stamp parent gitlink/upstream commit, RID/version, executable hash, Windows pinned image identity, and Linux/WSL sealed executed-byte hash.
3. Build/provision the exact current-RID selected dev sidecar through focused SidecarEnsure tests and the documented forced source-workspace-cold route.
4. Compose deterministic old-code-negative source barrier proof with exact stamp/hash inclusion and pre-execution canary proof; black-box artifact smoke proves startup/reconnect convergence but does not independently claim internal listener ordering.
5. Prove startup/reconnect/late-attach/import baselines and representative prompt/error/cancel/operator/title and parent/child Task convergence against that artifact.
6. Observe beyond the full managed watchdog/keepalive window and prove no managed polling task, diagnostics, or route requests.
7. Record source commit, branch/base, reachability, prevalidation/final parent commits, gitlink, artifact path class, version, hash, stamp, and runtime test identities without endpoint/auth/private content.

Exit: the local committed source and supported runnable artifact contain the same listener/runtime behavior; remote source reachability remains an explicit authorized-closeout gate.

### WU10 — Cumulative validation, docs, manual gate, and durable handoff

1. Run focused exact tests, build, fast suite, matching risk groups, and all-slow suite in the documented order; rerun each corrected failure exactly.
2. Update current architecture, control contract, task-activity model when changed, upstream investigation/parity docs, test selection, diagnostics playbook/allowlists when schema changes, and plan routing.
3. Perform stale-wording, conflict, secret/private-data, raw-payload, artifact, gitlink/pin, outgoing-history, and scope reviews.
4. Ask the explicit Windows checkpoint only after automated proof.
5. Reverify WU1's upstream reachability and WU9's exact committed gitlink/pins/artifact identity. Create additive local correction/final evidence commits as needed; WU9's prevalidation commit is not amended. Do not push the parent branch without later authorization.

Exit: implementation is documented, validated, provenance-safe, manually honest, and durably handed off.

## Expected Implementation Surfaces

### Upstream and provenance

- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/global.ts`
- matching selected-upstream global-event source tests
- parent `upstream/opencode` gitlink
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`
- matching pin/provenance/sidecar tests and current source-identity docs

### Parent product/runtime

- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- existing Runtime partials where event, windowing, snapshot, child activity/acquisition, transport, staged context, operator response, or diagnostics logic already belongs, including `OpenCodeRuntimeSession.Transport.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSessionRunner.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeServerProcess.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedSidecarProcessLauncher.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslRunnerSupervisor.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeSharedSidecarLeaseManager.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeStreamDiagnostics.cs` and `OpenCodeSidecarConnectionSecurity.cs` where source-launch environment classification is removed
- the narrow Core approval-history/reuse contract currently exposing `RecordApprovalDecisionAsync`, plus every audited implementer
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Composer.cs`, `OpenCodeControl.SessionLifecycle.cs`, and `OpenCodeControl.Approvals.cs`, removing both duplicate response-path history writes and retaining view-only projection
- `tools/OpenCodeAvalonia.OpenCodeLauncher/Program.cs` and its project/tests, replacing path-return output with console-preserving in-process verify-and-launch commands

### Tests

- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionSharedSidecarTests.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionRunnerTests.cs`
- matching Controls lifecycle tests for background `Ready -> Faulted` projection
- matching Controls direct composer/approval-manager and HostBridge permission-response/history tests proving exactly one Runtime-owned history write and view-only helper projection
- matching sidecar/provenance/SidecarEnsure/managed-WSL/lease/security/smoke tests, executable canaries, Windows ancestor/directory swaps, Linux/WSL same-inode races, Python-helper preflight, interactive console behavior, and every positive release/source-launch/path-return fixture found by stale scan
- exhaustive HR-01–HR-21 bounded-route ledger/inventory tests, including large scalar transcript authority, and source-correct staged-context success/unknown-outcome/consumption tests
- matching SampleHost package/launcher tests and exact-sidecar rejection tests
- selected current-RID runtime smoke tests

### Documentation and consumers

- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`, including the preview approval-history ownership change
- `docs/reference/transcript-projection.md`
- `docs/reference/compatibility-versioning.md`
- `docs/reference/release-readiness.md`
- `docs/architecture/task-activity-event-model.md` when route/lifecycle semantics change
- `docs/architecture/upstream-opencode-investigation.md`
- `docs/reference/desktop-parity-seams.md`
- `docs/playbooks/test-selection.md`
- `docs/playbooks/debug-host-live-diagnostics.md` and `samples/OpenCodeAvalonia.DebugHost/DebugHostDiagnostics.cs` only if diagnostic metadata/allowlists change
- `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md` and every current decision that advertises dual release/dev acceptance
- `run-windows.cmd`, `scripts/run-slow-tests-with-sidecar.sh`, `scripts/open-opencode-dev.ps1`, `scripts/open-opencode-package.ps1`, `scripts/package-zellij-samplehost-portable.cmd`, `.ps1`, and `.sh`, plus `ZellijSampleHostPackageManifest` and `tools/OpenCodeAvalonia.LiveSmoke` only as needed to remove source-launch/release assumptions and enforce exact runnable-package behavior
- `plans/README.md`, both source-plan headers, and this plan

Controls/sample product workarounds, new host policy, protocol schema redesign, and arbitrary-sidecar compatibility are not expected surfaces.

## Validation Strategy

### Deterministic source and adapter proof

1. Upstream listener-registration barrier, connected ordering, event delivery, and disposal tests.
2. Event parser bounds/identity/unsupported/sessionless-error classification tests plus exhaustive HR-01–HR-21 route/profile/disposition tests for header/chunked/depth/field/item/UTF-8/normalized-memory/cancellation/disposal/no-partial-apply behavior, including one transcript body string above 8 MiB and near-aggregate escaped/multibyte cases.
3. Exact hub-level direct/parent/catalog/diagnostic zero/nonzero delivery tests.
4. 512-item ordered blocked-subscriber test plus fast sibling; variable-size byte accounting, drain-to-zero, and intentional unread-disposal tests.
5. Terminal subscription/reconciler/lock/token/race tests with deterministic gates.
6. Route epoch/snapshot/lifecycle/reconnect/delete/operator staging permutations.
7. Table-driven event and operation tests covering complete, malformed, duplicate, out-of-order, stale-generation, exact route counts, flags, persistence, and terminal results.
8. Source-backed pre-busy error, busy/no-assistant error, standard processor early-idle cleanup, overflow with no early idle, nested compaction stop, late outer error, abort, continuation, disconnect-before/after cleanup, and composite-baseline final-FSM permutations plus eventless operator cleanup; prove ordinary commits/deprecated idle never close a boundary.
9. Throwing/blocked diagnostic/catalog/Runtime/runner/Control observer containment and redaction sentinels.
10. Structural managed-negative polling ownership and advanced-positive polling ownership.
11. Exact-sidecar matrix: release-version-only; missing/oversized/malformed/duplicate-key stamp; mismatched source/gitlink/RID/version/hash; ambiguous/link/reparse/non-regular candidate; Windows ancestor rename/directory swap; Linux/WSL same-inode mutation; missing Python/sealing/namespace primitive; source-launch/path-return request; ambient `run-windows` override; package skip/stale folder; exact app-local/override/managed-WSL ticket. Every rejection uses an invocation canary; Windows acceptance proves pinned image identity and Linux/WSL acceptance proves sealed executed-byte hash.
12. Generalized permission/question claim permutations, exactly-one permission history write across direct composer/approval-manager and HostBridge paths, Controls helper nonownership, send-unknown bounded set repair, and no second POST.
13. Staged-context stage-one-Info/clear-204/list-set shapes plus pre-send item/result-set profile boundaries, committed response loss, exact set reconciliation, conflict blocking, summary predicate and source-ordered subtask Task/`tool-calls` disqualification, accepted-prompt-parented normal-pass candidate plus later busy consumption, pre-processor consumption failure, reconnect, terminal, and replacement.
14. Exhaustive reflected/public mutator inventory proving every entry point is classified and post-fault gated while read-only operations remain separately positive.

### Executable candidate proof

Run only during later implementation from the assigned task worktree:

1. from `upstream/opencode/packages/opencode`, `bun test test/server/httpapi-global.test.ts --timeout 30000` and `bun typecheck`;
2. focused exact .NET tests while iterating;
3. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1`;
4. after the prevalidation parent commit, the documented forced exact-selected-source command: `repo_root="$(git rev-parse --show-toplevel)"; dotnet run --project "$repo_root/tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj" -c Debug -- --target-dir "$repo_root/artifacts/sidecar-ensure-cumulative/app" --configuration Debug --repo-root "$repo_root" --force`, reported only as **source-workspace-cold** unless an empty dependency cache is separately proven;
5. verify the selected checkout remains unchanged and the disposable lock-normalized build used `HEAD:upstream/opencode`;
6. `dotnet build OpenCodeAvalonia.sln -m:1`;
7. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`;
8. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`;
9. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimePolling"`;
10. `bash scripts/run-slow-tests-with-sidecar.sh` because shared Runtime/event infrastructure spans slow groups;
11. exact rerun of every corrected failure; and
12. final diff/conflict/stale-wording/secret/private-data/gitlink/pin/artifact/outgoing-range review.

Use documented timeouts. No LLM-judged test, provider wording assertion, fake-sidecar substitution, source-only artifact claim, or unauthorized GUI launch is permitted.

### Current-RID artifact proof

The only accepted built-in sidecar must be freshly stamped to the new parent gitlink/upstream commit and prove:

- every rejected candidate is inert before `--version`/server execution; Windows starts through the complete pinned volume-GUID namespace/file identity, and Linux/managed WSL execute the exact sealed copied-byte hash;
- listener registration precedes connected for startup and reconnect;
- one managed baseline per epoch, with no import/attach/reconnect gap;
- direct event facts and final transcript/work-boundary state converge;
- interrupted operator state clears through one conditional terminal read;
- pre-busy, preprocessor, standard processor, no-early-idle overflow, nested compaction, late-outer-error, interruption, reconnect, and abort boundaries close exactly once at their phase-proven post-cleanup authority;
- permission/question unknown outcomes and staged-context unknown writes/consumption converge through one bounded exact set read without duplicate POST;
- every HR-ledger route fits its frozen profile/disposition, a supported transcript scalar above 8 MiB remains accepted within aggregate authority, and every read body remains incremental;
- title and other direct persistent facts reach recoverable/autosave state without broad HTTP reads;
- exact child/parent Task routing and activity converge;
- siblings remain isolated; and
- managed polling remains absent through at least the full current 3-second keepalive window, while public advanced `ServerEndpoint` polling remains positive in its own test.

Also prove `run-windows` stages and consumes a ticket for that app-local identity despite an ambient stale override, default Windows portable packaging contains that identity and refuses skip/stale routes as runnable output, and the WSL shell packaging route cannot claim a runnable Runtime package without later exact staging. No old release version, source launch, no-stamp binary, path-only resolution, or independently reopened verified pathname remains accepted anywhere in built-in Runtime.

### Manual proof

After all automated evidence passes, ask:

> I am taking your Windows manual QA as proof that, in the original long-lived-pane topology, a fresh foreground Task in the affected parent pane specializes to the exact child, exposes navigation, renders the child activity/final summary, and does not break a sibling pane on the shared sidecar. Scope not covered: arbitrary providers/models, multi-RID release readiness, or formal UI/accessibility validation. Do you accept this as validation evidence for this implementation?

Until accepted, final incident closure remains incomplete.

## Accepted Material Findings And Dispositions

All 49 first-wave P1 reports are accepted and deduplicated into 25 parent mechanisms. No P0/P2 finding or genuine human decision was reported.

| Parent ID | Source findings | Disposition in Plan v2 |
| --- | --- | --- |
| MC-01 | PR-01, CONV-02 | Expanded event matrix with recipients, reducer, reconcile/finalization, exact flags, persistence, malformed, and failure policy |
| MC-02 | PR-02, PP-03, PP-04, CONV-01, PV1-MATRIX-05 | Froze `session.diff` and `permission.updated` as diagnostic-only; canonical events/operations replace fixtures |
| MC-03 | PP-06, RS-01, RS-02 | Added outer/nested/container/directory consistency and canonical whole-tool parent eligibility |
| MC-04 | PR-03, CON-LIFE-08, RS-03 | Added epoch/ordinal/token child-route state machine, reconnect invalidation, and delete ordering |
| MC-05 | RS-04 | Added nonactionable parent operator staging, tombstones, exact proof gate, and direct precedence |
| MC-06 | PR-04, CON-LIFE-05, CON-LIFE-07 | Added isolated/coalesced catalog, diagnostics, and per-callback lanes with exception containment |
| MC-07 | PR-05, CON-LIFE-03, CONV-11, PV1-LIFE-03 | Added one tracked reconciler, terminal ownership, no restart, and feature-local failure taxonomy |
| MC-08 | PR-06, PP-07, CONV-09 | Added tracked deduplicated persisted-grant side-effect owner outside ingestion |
| MC-09 | PR-07, PV1-LIFE-03 | Froze transient versus terminal transport/protocol/auth/liveness classifications |
| MC-10 | PR-08, CON-LIFE-06, PV1-DIAG-06 | Froze 512 FIFO proof plus item/logical-byte/high-water/terminal diagnostics through an internal evidence surface |
| MC-11 | PR-09, PV1-HANDOFF-07 | Expanded live docs/diagnostic consumers and moved canonical routing to WU0 |
| MC-12 | CON-LIFE-01 | Added selected-upstream listener-before-connected change, publication, and artifact gate |
| MC-13 | CON-LIFE-02 | Added per-lane observation revisions and conditional route-result commits |
| MC-14 | CON-LIFE-04, CONV-08 | Added reason-coded worker completion, lock-safe lifecycle, and setup-token/lifetime-token separation |
| MC-15 | PP-01 | Added conditional one-shot terminal permission/question cleanup for eventless interruption removal |
| MC-16 | PP-02, CONV-04 | Added commit-backed per-boundary finalization and duplicate terminal arbitration |
| MC-17 | PP-05, RS-06, RS-07 | Split session-bound/sessionless error, unified diagnostic workspace identity, and froze redaction proof |
| MC-18 | RS-05 | Froze active deletion terminal state, retained/cleared data, notifications, and no-GET/no-recreate policy |
| MC-19 | CONV-03 | Added complete managed operation matrix including import, context append, actions, and `/new` |
| MC-20 | CONV-05, CONV-06 | Added topology-scoped one-baseline-per-epoch ownership and subscribe-before-baseline import gating |
| MC-21 | CONV-07 | Moved cancellation target ownership before abort and froze rollback/permutation proof |
| MC-22 | CONV-10 | Added direct-fact recoverable/autosave intent independent of transcript reconciliation |
| MC-23 | PV1-VAL-01 | Added structural and delayed full-window no-managed-polling proof |
| MC-24 | PV1-CON-02 | Added actual public `ServerEndpoint` reconnect/polling proof with no injected-client shortcut |
| MC-25 | PV1-CON-04 | Froze ready-state runner/control fault visibility, dedupe, UI-thread projection, and sibling isolation proof |

### Plan v2 challenge findings

All 19 P1 challenge findings are accepted and deduplicated into 16 additional mechanisms. The sole human-decision mechanism is resolved by the user's exact-sidecar-only direction.

| Parent ID | Source findings | Disposition in Plan v3 |
| --- | --- | --- |
| CV3-01 | FP2-HC-01 | Replaced “any commit since boundary start” with a strict post-terminal ordering fence and explicit no-mutation closure |
| CV3-02 | FP2-HC-02 | Keyed baseline ownership by `(Runtime/session generation, hub connection epoch)` and covered late join/reconnect races |
| CV3-03 | FP2-HC-03 | Added explicit `server.instance.disposed` and `global.disposed` route/terminal policies |
| CV3-04 | FP2-HC-04 | Added strict first connected, 30-second startup/read-idle budgets, redirect rejection, all-managed process liveness, and status-class policy |
| CV3-05 | FP2-HC-05 | Replaced generic callback flags with family-specific bounded semantic reducers and nonawaiting disposal |
| CV3-06 | FP2-HC-06 | Added one atomic approval response claim shared by auto-reuse and human direct/routed paths, including send-unknown repair |
| CV3-07 | FP2-HC-07 | Removed unsupported pending-operator/deletion autosave claims and kept current body-free snapshot semantics |
| CV3-08 | FP2-HC-08, PA-01 | User resolved exact stamped-dev-only built-in behavior; remove old release/no-stamp and source-launch acceptance rather than create a release |
| CV3-09 | FP2-HC-09, PA-03 | Split deterministic old-code-negative source barrier proof, exact stamp/hash inclusion proof, and honest black-box convergence proof |
| CV3-10 | FP2-HC-10 | Froze Todo as `TaskProgress|Capabilities` and revert-changing session updates as `Transcript` plus exact fact flags |
| CV3-11 | FP2-HC-11 | Froze strict UTF-8/body/text/depth/identity/array/normalized-memory budgets and boundary tests |
| CV3-12 | FP2-HC-12 | Added exhaustive public-mutator inventory and common post-fault/generation gate |
| CV3-13 | FP2-HC-13, PA-05 | Added transcript projection, compatibility/versioning, release readiness, version-lock decisions, and exact provenance matrix to handoff |
| CV3-14 | PA-02 | Added an unpushed parent prevalidation commit before SidecarEnsure/artifact proof because the tool reads `HEAD:upstream/opencode` |
| CV3-15 | PA-04 | Added exact upstream, focused SidecarEnsure, forced source-workspace-cold, fast, risk, and all-slow commands |
| CV3-16 | PA-06 | Froze explicit WSL helper parameters or equivalent native non-force publication with collision/reachability proof |

### Plan v3 challenge findings and root-cause dispositions

All seven Plan v3 findings are accepted. The P0 and six P1 mechanisms required the bounded root-cause architecture pass recorded above rather than another routine patch/review loop.

| Parent ID | Source finding | Disposition in Plan v4 |
| --- | --- | --- |
| CV4-01 | FP3-HC-01 (P0) | Replaced candidate `--version` probing/path return with bounded stamp-first verification and one-shot immutable launch tickets for Windows, Unix, and managed WSL; added zero-invocation canaries and swap-race proof |
| CV4-02 | FP3-HC-02 | Replaced first-post-terminal-commit closure with a selected-source FSM: clean idle closes, first error-path idle waits, later `Runner.finishRun` idle closes, successful abort closes, continuation supersedes |
| CV4-03 | FP3-HC-03 | Generalized atomic response ownership across permission and question replies/rejects with exact-revision claims and bounded kind-specific unknown-outcome repair |
| CV4-04 | FP3-HC-04 | Added serialized staged-context set ownership, client-known ids, exact set reconciliation after unknown writes, consumption proof after prompt admission, and blocked conflicts |
| CV4-05 | FP3-HC-05 | Added one incremental bounded HTTP reader, four named profiles, exhaustive route inventory, disposal rules, and route-specific failure disposition |
| CV4-06 | FP3-HC-06 | Made the successful permission response implementation the only approval-history writer and removed Controls' second write; narrowed the repo-owned preview history contract |
| CV4-07 | FP3-HC-07 | Reconciled AC-12 with the terminal table: eligible established read stalls reconnect; only ineligible/exhausted/unsafe boundaries terminate |

### Plan v4 targeted findings and Plan v5 dispositions

Both targeted lanes returned findings. The permission/question generalized claim and transient read-stall mechanisms were explicitly verified and are unchanged. The six failed mechanisms are accepted:

| Parent ID | Targeted finding | Disposition in Plan v5 |
| --- | --- | --- |
| CV5-01 | TV4-01 (P0) | Replaced mutable Unix descriptors with hash-while-copy sealed `memfd`; pinned the complete Windows no-reparse volume-GUID namespace and executable through `CreateProcessW`; froze `/usr/bin/python3` WSL helper/preflight; added interactive launcher/path-output surfaces and ancestor/same-inode canaries |
| CV5-02 | TV4-02 | Removed the invented 8-MiB transcript scalar cap; retained existing identity/summary caps while allowing body fields to consume the existing 80M-code-unit/80-MiB/192-MiB aggregate |
| CV5-03 | TV4-03 | Added frozen HR-01–HR-21 method/path/topology/body/profile/DTO/optional-status/disposition ledger and made that exact ledger inventory test data |
| CV5-04 | TV4-CONV-01 | Replaced universal early-idle logic with phase-aware pre-busy, no-processor, processor-active, standard-error, no-early-idle overflow, nested-compaction, late-outer-error, abort, and reconnect transitions using exact terminal assistant completion only as phase evidence |
| CV5-05 | TV4-CONV-02 | Froze stage success as one `Info`, clear success as 204, GET as the only full set; added pre-send item/resulting-set profile admission and second-processor-busy versus GET consumption proof |
| CV5-06 | TV4-CONV-03 | Added `OpenCodeControl.Composer.cs`, `OpenCodeControl.SessionLifecycle.cs`, and owning `OpenCodeControl.Approvals.cs` helper; removed both response-path mutation calls while preserving view-only projection |

### Plan v5 targeted findings and Plan v6 dispositions

All P0 mechanisms and the major Plan v5 architectures verified. Two P1 adjacency findings remain accepted:

| Parent ID | Targeted finding | Disposition in Plan v6 |
| --- | --- | --- |
| CV6-01 | TV5-HTTP-01 | Extended HR-19 and `Facts8M` with live child-activity `GET .../message?limit=80`, exact 1-MiB/80-message/512-part subprofile, active/reconnect initialization ownership, and feature-local failed/nonpublishable reset policy |
| CV6-02 | TV5-CONV-01 | Removed raw second-busy authority; consumption now requires the accepted prompt's exact incomplete non-summary normal-pass candidate, undisqualified by pre-busy Task/`tool-calls` subtask evidence, followed by later processor busy; all ambiguity falls back to HR-14 |

## Parent Coverage Register — Frozen Plan v6

| Coverage obligation | Authority | Review owner | Plan v6 state | Result / next proof |
| --- | --- | --- | --- | --- |
| Requirement/acceptance trace and coherence | User + max-confidence | comprehensive waves + both root-cause/target owners | covered | MC-01–25, CV3-01–16, CV4-01–07, CV5-01–06, and CV6-01–02 incorporated; terminal finding-only barrier clean |
| Selected schemas/publication/HTTP authority | Selected source | protocol first wave + HTTP target owner | covered | Field-aware profiles and HR-01–HR-21 ledger include all three child message routes; CV6-01 verified clean; executable proof deferred |
| Listener acquisition and source/artifact provenance | Selected source + artifact decisions + user | provenance challenge + artifact target owner | covered | Pinned Windows namespace, sealed Linux/WSL bytes, helper/caller surfaces, canaries, and publication sequence verified at planning level; executable proof deferred |
| Managed transport/process liveness | Selected heartbeat/source + topology | Plan v2/v3 holistic challenge | covered | Startup/established/disposal table and AC-12 reconnect/terminal taxonomy reconciled; executable proof deferred |
| Queue/order/disposal/memory/reconnect | Dump + topology | concurrency + comprehensive | covered | Exact lifecycle/counters/composite baseline/proof frozen; executable proof deferred |
| Child/operator/catalog/workspace isolation | Current contracts | routing first wave + convergence target owner | covered | Generalized interaction claim and complete direct/HostBridge/history ownership verified; executable proof deferred |
| Event/operation no-polling convergence | Combined outcome + selected processor source | convergence first wave + convergence target owner | covered | Phase terminal FSM and causally qualified staged reconciler verified clean; executable proof deferred |
| Public advanced behavior and Controls/runner visibility | Contract + tests | validation/contracts + convergence target owner | covered | Public endpoint/ready-fault and all Controls history ownership verified; executable proof deferred |
| Validation/current-RID/manual proof quality | AGENTS + playbooks | validation/contracts + both target owners | covered | Exact platform canary/terminal/history/HR-19/staged-consumption proof routes verified at planning level; executable/manual proof deferred |
| Security/redaction/raw-data posture | Decisions + contract | routing + comprehensive | covered | Fixed metadata-only/redacted design; executable sentinels deferred |
| Product/sample boundary and future-scope gate | AGENTS | validation/contracts + comprehensive | covered | No sample/UI/provider/arbitrary-sidecar expansion |

Every coverage row is planning-complete. CV6-01 and CV6-02 both received clean same-owner finding-only rechecks, so the terminal barrier is satisfied; no confirmatory or new holistic wave follows.

## Human Decisions

None remaining.

Resolved explicitly by the user after the Plan v2 challenge: branch builds and built-in Runtime must use this repo's exact sidecar containing committed gitlink/source changes; remove the old release-version-only pathway rather than preserve compatibility or create a new release. The selected-sidecar listener correction remains the technical consequence of the locked no-replay/no-polling/lossless outcome. Current repo decisions require local upstream and parent candidate commits for validation and defer task-scoped upstream publication until explicitly authorized closeout; missing artifact tooling is an implementation blocker, while later publication credentials are a closeout blocker rather than a reason to publish during implementation.

## Blockers And Residual Risks

### Planning blockers

- None. Frozen Plan v6 is planning-saturated; all P0/P1 findings are dispositioned and the terminal finding-only barrier is clean. Implementation and runtime/manual evidence remain intentionally unperformed rather than planning blockers.

### Implementation/runtime proof risks

- The selected artifact may contradict source ordering or terminal-sequence assumptions. Such a contradiction invalidates the affected plan row; it must not be hidden by polling or relaxed routing.
- A supported platform may lack the planned complete Windows namespace pin, Linux executable sealing, or managed-WSL Python/seal prerequisite. That blocks built-in launch on that platform; implementation must not degrade to mutable-descriptor or verified-path/reopen execution.
- Frozen route budgets may contradict a valid selected-artifact payload. Record the route and measured payload metadata, stop, and replan the named profile rather than reading unboundedly.
- Unbounded lossless queues have no physical production memory ceiling under sustained overload. Exact routing, bounded payloads, non-I/O ingestion, item/byte diagnostics, and measured drain are the selected controls.
- Arbitrary blocked host callbacks cannot be forcibly canceled; per-callback bounded coalescing isolates product progress while retaining at most one executing callback occurrence.
- Parent route conflicts intentionally fail closed until current evidence agrees; direct-child delivery and baseline reconciliation preserve safety and eventual aggregate convergence.
- A local-only upstream commit is valid only in this retained assigned worktree for local validation; it, an unstamped/mismatched artifact, or runnable package without exact staged sidecar blocks remote parent closeout.
- The original Windows-visible incident remains open until the later explicit operator checkpoint.

## Plan v1 -> Plan v2 Material Delta

- Added selected-upstream listener-before-connected source change, publication, pin/gitlink, and artifact intake; removed the Plan v1 “no upstream change” assumption.
- Expanded five-column event guidance into a complete reducer/reconcile/flags/persistence/malformed/failure contract and froze unsupported event policies.
- Added an operation matrix, terminal-cause table, connection epochs, per-lane revisions, commit-backed finalization, and conditional eventless-operator cleanup.
- Replaced informal child claims with an epoch/ordinal/observation-token state machine and parent operator staging.
- Added reason-coded subscription/reconciler ownership, setup-token separation, post-fault quiescence, and feature-local failure exceptions.
- Added isolated diagnostics/catalog/public callback lanes and item/logical-byte diagnostics.
- Froze active deletion, sessionless error, identity consistency, cancellation ordering, import gating, direct persistence, runner/control visibility, and real public advanced-endpoint proof.
- Moved canonical plan routing to implementation WU0 and expanded expected docs/diagnostic/provenance surfaces.

This delta invalidates first-wave baseline coverage for lifecycle, provenance, routing, validation, and proof shape; therefore a holistic challenge is required rather than only local targeted rechecks.

## Plan v2 -> Plan v3 Material Delta

- Applied the user's exact-sidecar-only decision: remove version-only release acceptance, release metadata, and source-launch fallback; require exact stamp/gitlink/source/RID/version/hash for every built-in artifact.
- Made `run-windows`, slow tests, and runnable Windows portable packaging branch-exact and fail closed; classified WSL-only/skip-sidecar packaging as non-runnable app-only output.
- Replaced pre-terminal-commit finalization with a post-terminal ordering fence and explicit no-mutation closure.
- Keyed baseline ownership by Runtime generation plus hub epoch and added late-join/reconnect/import races.
- Added selected `server.instance.disposed`/`global.disposed` rows and a complete strict-first-connected, heartbeat/read-idle, process-liveness, redirect, startup, and established transport table.
- Replaced generic callback flags with family-specific bounded semantic reducers and added one atomic approval response owner.
- Removed unsupported operator/deletion autosave claims, corrected Todo/revert flags, and exhaustively classified public mutators/post-fault behavior.
- Froze numeric input budgets, old-code-negative listener proof, prevalidation parent commit sequencing, exact upstream/SidecarEnsure commands, expanded current docs, and explicit WSL publication parameters.

These changes materially invalidate Plan v2 lifecycle, external artifact contract, platform/launch, transport, persistence, and proof coverage. One final holistic challenge is therefore required. A clean result is terminal; no confirmatory challenge will follow.

## Plan v3 -> Plan v4 Material Delta

- Replaced all path-based candidate probing/launch authority with bounded stamp-first validation and a disposable one-shot ticket backed by the same immutable file object through process creation on Windows, Unix, and managed WSL.
- Added duplicate-safe stamp/schema limits, deterministic root ambiguity/link rejection, executable canaries, swap-race proof, and a strict separation between non-launch verification receipts and launch authority.
- Replaced generic unbounded route body reads with four shared incremental profiles, exhaustive route classification, response disposal, no-partial-apply guarantees, and explicit core/optional/unknown-outcome dispositions.
- Replaced commit-backed terminal heuristics with a selected-source FSM that distinguishes clean post-cleanup idle from error-path pre-cleanup idle, closes on later finalizer idle or successful abort, and treats continuation/compaction as supersession.
- Generalized exact-revision response claims across permissions and questions, made unknown-outcome repair kind-specific, and assigned exactly-once approval-history persistence to the successful response owner rather than Controls.
- Added a serialized staged-context set reconciler with preallocated ids, exact set comparison, no blind retries, blocked conflicts, and post-admission consumption proof.
- Reconciled transient established read stalls as reconnectable rather than terminal and expanded work units, matrices, validation, contracts, and handoff around the corrected architectures.

These are material corrections to the seven named Plan v3 challenge mechanisms, but their reach is bounded by the two root-cause packets. Targeted verification by those two informed ownership lanes is therefore required; a third holistic wave would repeat already-closed surfaces without a new whole-plan invalidation.

## Plan v4 -> Plan v5 Material Delta

- Closed the residual P0 design gap by pinning every Windows namespace component/file through volume-GUID `CreateProcessW`, copying mutable Linux/WSL source bytes into sealed executable `memfd`, and freezing the exact `/usr/bin/python3` managed-WSL verifier/preflight.
- Added actual interactive/package launcher and supervisor surfaces, removed runnable path-output commands, and expanded canaries to ancestor rename, directory swap, same-inode mutation, helper failure, and console-preserving launch.
- Removed unsupported scalar caps and replaced broad route families with the exact HR-01–HR-21 source ledger, including success body authority, DTO, optional statuses, and route-specific failure outcomes.
- Replaced the universal error/early-idle assumption with a phase FSM covering pre-busy, no-processor, processor-active standard errors, overflows without early idle, nested compaction, late outer error, abort, and reconnect.
- Corrected staged-context source contracts to one-item stage, 204 clear, GET-only set, profile-safe pre-admission, and second-busy/GET consumption authority.
- Added both Controls response callers and the owning approval-history helper, preserving view projection while removing all duplicate session-history mutations.

This delta is restricted to the six failed targeted mechanisms and their named adjacency. The same two informed owners must re-verify those corrections; no whole-plan architecture or already-clean permission/question claim and read-stall mechanism was invalidated.

## Plan v5 -> Plan v6 Material Delta

- Added the previously omitted live child-activity bootstrap to HR-19: `GET /session/{child}/message?limit=80`, exact 1-MiB/80-message/512-part subprofile, active/reconnect initialization ownership, and child-local failed/nonpublishable disposition.
- Replaced raw “second busy” staged-consumption authority with a causal pair: exact current accepted-prompt-parented incomplete non-summary normal-pass candidate, undisqualified by source-ordered Task/`tool-calls` subtask evidence, then a later processor busy. Compaction, summary, subtask, and all earlier busy events are excluded; ambiguity uses HR-14 GET.

Both corrections are local to the two findings returned by Plan v5 re-verification. Their informed owners need only recheck CV6-01 and CV6-02 respectively; all P0 architecture, terminal FSM, history ownership, generalized interaction, read-stall, scalar-bound, and other HTTP-ledger results remain fresh.

## Plan Version History

- **Plan v1 (2026-07-16):** combined overflow and event-convergence plans; froze the first common source/protocol packet.
- **Plan v2 (2026-07-16):** synthesized all six first-wave reports into 25 accepted mechanisms; added listener-first upstream scope, complete matrices, exact lifecycle/failure/route/finalization designs, artifact proof, and an explicit v1-to-v2 invalidation map. Frozen for challenge.
- **Plan v3 (2026-07-16):** synthesized both Plan v2 challenge reports and the user's exact-sidecar-only decision into 16 additional mechanisms; froze transport liveness, composite baselines, ordering-aware finalization, callback/response ownership, exact budgets/mutators/persistence, branch/package provenance, prevalidation commit order, commands, and docs. Frozen for final holistic challenge.
- **Plan v4 (2026-07-16):** accepted the final Plan v3 challenge's P0/six P1 findings and synthesized two complete root-cause investigations; froze validate-before-execute tickets, bounded route profiles, source-backed terminal FSM, generalized interaction ownership, staged-set reconciliation, exactly-once history ownership, and corrected stall taxonomy. Frozen for targeted verification.
- **Plan v5 (2026-07-16):** synthesized the first targeted barrier's one P0/five P1 findings; froze pinned/sealed platform execution, exact launcher reach, HR-01–HR-21 field-aware HTTP authority, phase-aware terminal variants, source-correct staged contracts, and complete Controls history ownership. Frozen for targeted re-verification.
- **Plan v6 (2026-07-16):** synthesized the second targeted barrier's two bounded P1 findings; completed HR-19 live child bootstrap and causally qualified staged consumption. Both same-owner finding-only rechecks returned clean with no P0/P1; planning-saturated and terminal.

## Flat Done Ledger

- [x] Load max-confidence and protected-worktree procedures.
- [x] Allocate one exclusive plan-artifact worktree from fetched `origin/dev`.
- [x] Read both source plans, current authority, product source/tests/docs, and selected upstream source.
- [x] Map current queue/routing/failure/event/reconcile/watchdog lifecycle.
- [x] Freeze Plan v1 for one common first-wave packet.
- [x] Complete all six required Plan v1 read-only review lanes.
- [x] Recover complete reports and deduplicate all 49 P1 findings into 25 parent mechanisms.
- [x] Revise to Frozen Plan v2 and record the exact v1-to-v2 coverage delta.
- [x] Complete the Plan v2 holistic and upstream-artifact/provenance challenge barrier.
- [x] Obtain and record the user's exact-sidecar-only decision; no release compatibility or release work remains.
- [x] Deduplicate all 19 challenge findings into 16 parent mechanisms and revise to Frozen Plan v3.
- [x] Complete the final Plan v3 holistic challenge; accept one P0 and six P1 findings.
- [x] Stop routine challenge cycling after two plan-changing holistic results and complete two bounded root-cause investigations.
- [x] Disposition all seven Plan v3 findings and revise to Frozen Plan v4 with explicit architecture deltas.
- [x] Complete the two-lane targeted Plan v4 verification barrier; accept one P0 and five P1 findings while retaining two explicitly verified mechanisms.
- [x] Disposition all six targeted findings and revise to Frozen Plan v5 with explicit v4-to-v5 delta.
- [x] Complete the same-owner two-lane targeted Plan v5 re-verification barrier; verify the P0/major architectures and accept two bounded P1 adjacency findings.
- [x] Disposition both findings and revise to Frozen Plan v6 with explicit v5-to-v6 delta.
- [x] Complete finding-only rechecks for CV6-01 and CV6-02; both owners returned clean and saturated their lanes.
- [x] Reach planning saturation with no remaining blocker; stop review without a confirmatory/holistic wave.
- [x] Inspect the final plan-only diff/worktree state; only this untracked plan artifact exists and Markdown whitespace/conflict checks are clean.
- [x] Receive the explicit implementation prompt and switch from plan-artifact mode to normal upstream/submodule write mode.
- [x] Complete WU0: fast-forward to current `origin/dev`, classify landed overlap, initialize/verify the exact upstream checkout and remote, create `avalonia/event-runtime-convergence`, and make this plan canonical in source-plan routing.
- [x] Complete WU1: eagerly register the selected global listener before connected, prove acquisition/reconnect FIFO and listener cleanup, and commit upstream `91dd2fc84f8803c40efdff7c670d6ecf2aac0429` locally on `avalonia/event-runtime-convergence`.
- [x] Implement WU2–WU8 as one coherent Runtime/control/provenance candidate.
- [x] Complete WU9 automated Linux exact selected-artifact and no-managed-polling proof; keep Windows/managed-WSL live evidence in the manual blocker ledger.
- [x] Run all required upstream/deterministic/current-RID/slow validation available in WSL; retain Windows-only proof in the blocker ledger.
- [x] Complete the second-wave targeted review remediation and preserve it in local commits `29ddc6f2` and `dfdfaf34`.
- [x] Integrate current `origin/dev` `8e8f93f6f038f6be982f1d536955dab8096a5aa18b` through merge commit `73a3c442695c57ac963a3821a54ad8d006326cab`, preserving both WSL-native workflow authority and this plan's Runtime/sidecar authority.
- [x] Run final cumulative WSL validation on the integrated candidate and record exact results and the unavailable native-PowerShell parser checkpoint.
- [x] Complete targeted hard-risk review of integrated candidate `460d6f80`; accept and remediate the five lifecycle P1 findings plus one immutable-package P0 and one P1 finding.
- [x] Owner-validate the repaired candidate, including deterministic correction of the fake-server delta projection race and two complete serialized fast-suite passes.
- [x] Complete finding-only informed rechecks of frozen repair commit `e846e91f`; accept three lifecycle P1 findings and one warm-package P0 finding.
- [x] Remediate generation-scoped terminal admission, disposal classification, and warm-package pinned-source authority; owner-validate the resulting candidate.
- [x] Freeze remediation commit `0223ff3b` and complete finding-only informed rechecks; accept three lifecycle P1 findings and one warm-manifest P0 finding.
- [x] Remediate failed-initialization intent survival, atomic catalog retirement, snapshot-disposal classification, and validated warm-hash handoff; owner-validate the candidate.
- [x] Freeze adjacency-remediation commit `b16e8510` and complete finding-only informed rechecks; immutable/package returned clean and lifecycle retained one P1.
- [x] Bind catalog terminal expectation to the refresh generation captured when its subscription was installed and owner-validate the narrow repair.
- [x] Freeze catalog-fence commit `a42eb283` and complete its finding-only lifecycle recheck; accept one P1 installation-linearization finding.
- [x] Move refresh-generation capture to the successful catalog-subscription installation point and owner-validate the narrow correction.
- [x] Freeze install-time capture commit `aa564c32` and complete the final finding-only lifecycle recheck; `LC-A42-01` returned clean with 0 P0 / 0 P1.
- [ ] Obtain explicit Windows manual acceptance or record it as an open operator blocker.
- [x] Complete the local upstream and parent durable handoff; defer upstream publication and parent closeout until later explicit authorization.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed resource | Why unavailable now | Bypass/fallback | Confirmation/authority | Status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Unpublished concurrent performance work | Final overlap | Published/integrated branch if it exists | Current fetched refs expose no separate candidate and `origin/dev` changed no Runtime/event surface | None; performance cannot substitute for correctness | WU0 source comparison | Resolved | Re-evaluate only if later integration introduces actual overlap |
| Upstream task-branch publication | Fetchable remote gitlink at parent closeout | Configured fork credentials/network and safe task branch | Current policy prohibits implementation-time publication merely to unlock validation | None; local commit `91dd2fc84f8803c40efdff7c670d6ecf2aac0429` on `avalonia/event-runtime-convergence` remains confined to this retained worktree | Standing repo decision | Deferred to authorized closeout | Validate locally, retain worktree, and publish/verify only after later explicit closeout authorization |
| Selected current-RID artifact and route profile evidence | AC-24/25/26 | Bun/Git/cache/network, Windows namespace handles, Linux/WSL sealing and Python helper, and helper-driven build/test | Forced identical-source Bun builds proved the executable is byte-nondeterministic, invalidating a compile-time digest. SidecarEnsure now emits a detached app-output authority for the exact staged bytes; current repaired-candidate evidence has `Risk=RuntimeSidecar` passed 64/64, `Risk=RuntimePolling` passed 3/3, and all-slow passed 36/36 | None; source/fake evidence supplemental only | User exact-sidecar decision + repo artifact gate | Automated Linux proof passed | Preserve detached-authority/pin proof through final review; record Windows/managed-WSL proof separately |
| Windows original-topology acceptance | AC-25 incident closure | Operator-run Windows workflow and explicit answer | GUI/provider environment is operator-owned | None | Not yet requested | Open for final validation | Ask after automated proof passes |
| PowerShell syntax parser freshness | Changed `.ps1` launch/package scripts | WSL-native `pwsh` or a separate operator/CI checkpoint | WSL-native `pwsh` is not installed; repo policy prohibits installation and Windows interop fallback | None; product/source tests and prior parser evidence are supplemental, not fresh final-candidate parser proof | WSL execution boundary | Blocked | Record as blocked; a Windows-native operator or later environment with native `pwsh` may run the parser check |
| Sensitive full dump | Privacy/root-cause evidence | Sanitized findings only | Raw dump may contain private data | Raw dump excluded; sanitized evidence sufficient | Existing source plan | Resolved | Never read/copy/commit it |

Manual blocker/bypass ledger: later upstream publication and Windows/operator acceptance remain open; automated Linux selected-artifact proof passed with no bypass or fallback.

## Implementation Evidence Ledger

| Work unit | State | Evidence | Remaining qualification |
| --- | --- | --- | --- |
| WU0 | Passed | Parent fast-forwarded from planning base `c9bbd1e0f35a33a60628abd26ab182d41d4fc602` to fetched `origin/dev` `4a32ed8582ffcc144e1a3d8a20337bda04369d63`; no landed Runtime/event overlap; upstream remote/gitlink verified; canonical plan routing updated | Final parent diff/authority recheck remains WU10 |
| WU1 | Passed with unrelated upstream typecheck baseline failures | Upstream focused test passed 3/3 with 10 assertions after formatting; deterministic barrier proves listener registration before connected, queued event FIFO, cleanup, and reconnect. Prettier check passed. Local upstream commit `91dd2fc84f8803c40efdff7c670d6ecf2aac0429` on `avalonia/event-runtime-convergence` | Full package `bun run typecheck` remains failed by four pre-existing errors in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`; the new global handler/test has no remaining type error. Current-RID artifact proof remains WU9 |
| WU2 | Implemented; owner validation passed | Strict bounded UTF-8/SSE/JSON envelope parsing, duplicate rejection, typed product/catalog/diagnostic lanes, redirect rejection, bounded `ResponseHeadersRead` route profiles, and terminal protocol failure are implemented with deterministic boundary coverage | Final finding-only informed recheck remains WU10 |
| WU3 | Implemented; owner validation passed | Product lanes use isolated lossless single-reader FIFO queues with logical item/byte/high-water/terminal accounting; blocked 512-item subscriber proof preserves order while a sibling drains; observer exceptions and diagnostic CTS disposal races are isolated | Final finding-only informed recheck remains WU10 |
| WU4 | Implemented; owner validation passed | Direct/parent recipients are frozen from lifecycle/snapshot claims with conflict poisoning, stale-epoch replacement, direct precedence, and fail-closed unrelated traffic; deterministic parent/child/operator permutations are present | Final finding-only informed recheck remains WU10 |
| WU5 | Implemented; owner validation passed | Managed subscription/reconciler lifecycle uses reason-coded terminal completion, epoch/generation baselines, fail-closed process liveness, reconnect fencing, mutation-serialized terminal admission, post-terminal waiter failure, and producer-before-queue disposal | Final lifecycle finding-only informed recheck remains WU10 |
| WU6 | Implemented; owner validation passed | Event reducers and phase-aware terminal FSM distinguish pre-busy/processor/clean/continuation/abort/error paths; interaction replies use atomic exact-revision claims and Runtime is the sole approval-history writer | Final finding-only informed recheck remains WU10 |
| WU7 | Implemented; owner validation passed | Public mutator convergence, cancellation targeting, serialized staged-context exact-set repair, title/direct-fact capture, revision fencing, and terminal-generation gates are implemented; the repaired candidate passed two complete serialized fast suites with 2,340 tests passed and 4 Windows-only skips in each run | Final finding-only informed recheck remains WU10 |
| WU8 | Implemented; owner validation passed | Release/no-stamp/source-launch/path-return acceptance is removed; exact bounded stamps and one-shot immutable tickets now bind retained Windows namespace/file handles, sealed Linux `memfd` bytes, and managed-WSL Python copy/hash/seal/exec. Focused Linux immutable-ticket tests pass 7/7 and managed full-keepalive no-polling proof passes 1/1 | Windows immutable-launch and live managed-WSL proof remain operator-owned; cumulative hard-risk review remains WU10 |
| WU9 | Remediated automated Linux proof passed | Parent gitlink, submodule HEAD, resolver pin, and SidecarEnsure pin equal `91dd2fc84f8803c40efdff7c670d6ecf2aac0429`. Two forced exact-selected-source builds had equal size but different hashes and over 42 million differing bytes, so static digest authority was replaced by a detached SidecarEnsure app-output authority. Current repaired-candidate evidence has `Risk=RuntimeSidecar` passed 64/64, `Risk=RuntimePolling` passed 3/3, all slow tests passed 36/36, and a successful forced exact-selected-source build | Windows immutable-launch and live managed-WSL evidence remain operator-owned; preserve evidence freshness through WU10 |

Current WU10 owner validation also passed: solution build with 0 warnings/errors, serialized fast suite 2,300 passed/4 Windows-only skips, Release pack for all three product assemblies, PowerShell parser checks for both changed launchers, exact pin/hash equality, and `git diff --check`. Review and final post-review freshness checks remain open.

### Required cumulative hard-risk review of candidate `29283fbc`

| Lane | Task/session id | Scope | Result |
| --- | --- | --- | --- |
| Holistic convergence | `session-id-0227` | Full `4a32ed85..29283fbc` runtime/control/provenance/docs candidate | Not clean: redirect leakage plus lifecycle, observer, parser, queue, operation, artifact, packaging, and evidence findings |
| Immutable launch security | `session-id-0226` | Windows/Linux/managed-WSL execution identity, TOCTOU, environment, cleanup, diagnostics | Not clean: managed archive TOCTOU P0 plus provenance, verifier, cleanup, WSLENV, output-bounds, and proof P1s |
| Event lifecycle/concurrency | `session-id-0225` | Lossless queues, epochs/routes, terminal/reconciler FSM, interactions, staged context, disposal | Not clean: observer, terminal, epoch, route ownership, reconciler, FSM, interaction, staged-context, parser, accounting, and disposal P1s |

Synthesis: accept the shared mechanisms as current blockers and remediate by mechanism rather than by duplicate finding id. The affected work units are reopened. The low-priority inherited sealed-descriptor lifetime note is deferred because the descriptor is the executable authority for script/interpreter launch and no identity bypass was shown; all P0/P1 mechanisms remain active. Validation recorded above applies only to `29283fbc` and becomes stale for each affected surface after remediation.

### Remediated candidate evidence before targeted re-review

- Observer/catalog/runner callbacks now retain FIFO below capacity and apply family-specific semantic reduction only at saturation; product queues remain lossless and callback failures remain isolated.
- Hub/session lifecycle now latches terminal boundaries, preserves route tombstones and stale-response fences, coordinates exactly one full baseline per Runtime event-loop generation/hub epoch, and drains shared disposal completion safely.
- Prompt, command, shell, abort, interaction response, staged-context, and approval-history ownership now records authority before transport, performs one bounded exact reconciliation after uncertain cancellation, rejects duplicate side effects, permits request-id reuse only after authoritative absence, and assigns approval-history persistence to one Runtime owner.
- Runtime and SidecarEnsure archive intake now hashes and copies from one no-follow regular-file descriptor before extracting a private copy; exact build identity, verifier bounds, conservative cleanup, host-environment filtering, and omission-only startup diagnostics are enforced.
- Owner validation passed: solution build with 0 warnings/errors; immutable/SidecarEnsure focus 211/211; operation races 6/6; epoch baseline focus 3/3; exact remediation regression rerun 11/11; serialized fast suite 2,326 passed with 4 Windows-only skips after an initial 10-test failed run was repaired; forced exact-selected-source build; `Risk=RuntimeSidecar` 61/61; `Risk=RuntimePolling` 3/3; all-slow 36/36; Release pack for Core/Runtime/Controls; exact pin/gitlink/hash checks; and `git diff --check` before the final docs mutation.
- Windows immutable-launch and live managed-WSL validation remain operator-owned and open in the manual blocker ledger. Upstream publication remains unauthorized.

### Second-wave targeted review and remediation after `72a3bb85`

| Lane | Informed session | Result before repair |
| --- | --- | --- |
| Event lifecycle/concurrency | `session-id-0225` | 0 P0 / 7 P1 |
| Immutable launch/security | `session-id-0226` | 0 P0 / 3 P1 |
| Holistic convergence | `session-id-0227` | 0 P0 / 11 P1 |

Accepted mechanisms were repaired directly in the current worktree: workspace-scoped terminal latching and former-parent retraction; strict properties-bearing sessionless error diagnostics; advanced terminal quiescence; nonblocking product-event reduction with exact targeted repair; mutation admission/disposal ordering and post-commit caller-cancellation ownership; bounded 30-second transport; staged transport-failure uncertainty retention; exact interaction revision/event tombstones and atomic pre-send claim validation; cross-instance approval-history path serialization; import notification suppression plus target subscriber watermark drain; per-registration Runtime/catalog/runner observer lanes; architecture-stable Linux `statx`; final-`)` `/proc/<pid>/stat` parsing and leader-exited descendant ownership; omission-only FIFO runner output with no raw spool; one combined bounded host-command output budget; removal of direct candidate `--version` execution; detached SidecarEnsure app-output digest authority; and package-route separation that rejects `-SkipSidecarEnsure` portable creation while limiting the WSL route to app-only loose output.

Current automated evidence after these mutations: focused runner/privacy, event routing, operation commit-point, observer-sibling, immutable resolver, package-contract, and resumed-child pending-promotion tests passed. The final serialized fast suite passed 2,335 with 4 Windows-only skips; `Risk=RuntimeSidecar` passed 62/62; `Risk=RuntimePolling` passed 3/3; all-slow passed 36/36; the solution build passed with 0 warnings/errors; all three product Release packs passed; changed shell/PowerShell parsers passed; pin/gitlink equality and `git diff --check` passed. Root-cause lane `session-id-0224` identified historical completed child invocations incorrectly disqualifying current resumed pending activity; the fix retains facts only for one eligible active candidate and the previously failing live parity test now passes. Windows immutable launch and real Windows-to-Ubuntu managed-WSL lifecycle remain operator-owned/not run. Upstream publication remains unauthorized.

### Final hard-risk review, remediation, and integration

| Lane | Informed session | Result before repair |
| --- | --- | --- |
| Event lifecycle/concurrency | `session-id-0223` | 0 P0 / 8 P1 |
| Immutable launch/package security | `session-id-0222` | 2 P0 / 7 P1 |

All reported P0/P1 mechanisms were accepted. The lifecycle repair now faults outstanding import-watermark waiters on subscriber termination; applies the 30-second deadline to body reads and optional diagnostic clients; links terminal mutation admission; cancels mutation admission before synchronizing with `_sessionMutationLock`; defers product-event terminal persistence and subscription disposal to tracked tasks so a subscriber cannot await itself; and reconciles authoritative pending interaction state before surfacing non-cancellation transport failure while recording committed approval decisions. The immutable/package repair now snapshots package source through a held non-write-sharing handle before hash/archive creation; carries resolver authority through `OpenCodeResolvedRuntimeSidecar` into `VerifiedSidecarLaunchTicket`; binds managed WSL execution to both executable SHA-256 and the exact validated provenance-stamp SHA-256; requires detached authority for app-local warm reuse and managed-WSL provisioning; rejects `-SkipSidecarEnsure` before PowerShell package mutation; writes BOM-free stamps and revalidates staged executable/archive hashes plus detached authorities; removes the launcher and stale package-only artifacts from WSL/Linux app-inspection output; and parses `/proc/<pid>/stat` start time using the final `)` boundary.

The accepted repair is preserved in `dfdfaf349d2fc219ff21c5c6a8ae115fb9668611`. Post-repair focused remediation tests passed 299/299. Current integration authority `origin/dev` `8e8f93f6f038f6be982f1d536955dab8096a5aa18b` was merged as `73a3c442695c57ac963a3821a54ad8d006326cab`; its product changes are documentation-only.

Final cumulative WSL evidence on the integrated tree passed: solution build with 0 warnings/errors; serialized fast suite with 2,337 passed and 4 Windows-only skips; `Risk=RuntimeSidecar` 63/63; `Risk=RuntimePolling` 3/3; all slow tests 36/36; forced exact-selected-source SidecarEnsure build; Release packs for Core, Runtime, and Controls; shell parser; exact parent gitlink/submodule/resolver/SidecarEnsure pin equality at `91dd2fc84f8803c40efdff7c670d6ecf2aac0429`; clean submodule; and `git diff --check`. The pin scan also found and corrected one stale root-README sentence that still advertised release-version acceptance. Fresh PowerShell parser validation is blocked because WSL-native `pwsh` is absent and Windows interop/tool installation are prohibited. Windows immutable-launch and real Windows-to-Ubuntu managed-WSL lifecycle proof remain operator-owned/not run. Upstream publication remains unauthorized. Clean targeted re-review remains required against the frozen integrated candidate.

### Integrated candidate re-review and repaired final candidate

| Lane | Informed session | Result against `460d6f80` |
| --- | --- | --- |
| Event lifecycle/concurrency | `session-id-0223` | 0 P0 / 5 P1 |
| Immutable launch/package security | `session-id-0222` | 1 P0 / 1 P1 |

All seven findings were accepted. Lifecycle repairs now order snapshot import as event-application before mutation admission; release the event-application gate before global terminal latching; defer global-baseline terminal transitions without inverting refresh/event/mutation locks; retain terminal watermark failure for waiters created before or after termination; apply the common mutation-serialized terminal latch to refresh failure; preserve one operation-owned deadline through headers and response-body reads with explicit timeout/caller/terminal/disposal classification; and close deferred persistence/subscription admission only after all producers drain during disposal. Immutable-package repairs now open every source component without following links, validate and retain the final nonempty regular-file handle with write/delete sharing denied where supported, and derive package snapshots, hashes, archives, manifests, and detached authority only from those held bytes. Managed-WSL resolver validation transports bounded base64 and hashes the exact decoded raw installed-stamp bytes rather than normalized JSON text.

Focused repaired-candidate evidence passed: authority/watermark set 5/5; managed-WSL SidecarEnsure package tests 145/145; terminal lifecycle set 4/4; snapshot terminal lock-order regression 1/1; raw installed-stamp digest regression 1/1; `Risk=RuntimeSidecar` 64/64; `Risk=RuntimePolling` 3/3; and all slow tests 36/36. Root-cause lane `session-id-0221` identified a fake-server-only race in which the test fixture projected a streaming delta into HTTP transcript state before delivering its SSE event, unlike the selected sidecar. The target regression now uses the existing no-projection event helper; five exact reruns, the full Runtime fast suite at 1,313 passed/4 Windows-only skips, and two complete serialized solution fast suites at 2,340 passed/4 Windows-only skips each passed.

Final owner evidence also passed: solution build with 0 warnings/errors; Release packs for Core, Runtime, and Controls; forced exact-selected-source SidecarEnsure build; exact parent gitlink/submodule/pin equality at `91dd2fc84f8803c40efdff7c670d6ecf2aac0429`; clean upstream checkout; and `git diff --check`. Fresh native-PowerShell parser validation remains blocked, Windows immutable-launch and real Windows-to-Ubuntu managed-WSL lifecycle proof remain operator-owned/not run, and upstream publication remains unauthorized. The repaired parent candidate still requires one frozen commit plus finding-only informed rechecks of the two accepted hard-risk lanes.

### Finding-only recheck of `e846e91f` and final remediation

| Lane | Informed session | Result against `e846e91f` |
| --- | --- | --- |
| Event lifecycle/concurrency | `session-id-0223` | 0 P0 / 3 P1 |
| Immutable launch/package security | `session-id-0222` | 1 P0 / 0 P1 |

All four findings were accepted. Runtime now publishes a generation-fenced terminal intent synchronously before a deferred transition can wait for mutation ownership; mutation admission checks that intent both before and after waiting. Event-loop, catalog, and refresh expectations are revalidated under mutation ownership before the lifetime admission token is cancelled, so an already-owning replacement generation can win without leaving a ready session poisoned. Concurrent terminal attempts retain an intent count and serialize their latch work without a handoff gap. Disposal is visible from `_disposeStarted` before admission cancellation, and transport cancellation classification excludes both timeout and terminal dispositions once disposal starts. SidecarEnsure now pins the managed-WSL package source once before either warm reuse or fresh packaging, retains every namespace/source handle through the reuse decision or authority publication, and computes the warm source hash from that held nonempty regular-file authority.

Deterministic remediation proof passed: deferred terminal intent versus queued mutation 1/1; retired event/catalog/refresh generation versus replacement admission 3/3; in-flight prompt disposal without terminal recovery 1/1; snapshot import/terminal ordering 1/1; final/ancestor linked warm-package rejection without authority publication 2/2; complete managed-WSL package tests 147/147; and the complete Runtime fast suite 1,320 passed with 4 Windows-only skips. `Risk=RuntimeSidecar` passed 64/64, `Risk=RuntimePolling` passed 3/3, and all slow tests passed 36/36. One canonical attempt entered an unrelated Zellij headless dispatcher cross-thread failure cascade and timed out; the same 326-test Zellij project passed immediately in isolation. A later canonical attempt exposed a debounced fake-server refresh race in `SubmittedPromptPartialRefreshPreservesNonLexicalPartIdsForLaterSseUpdates`; the test now invokes its intended authoritative refresh directly and passed three exact reruns. The final canonical fast suite then passed 2,347 tests with 4 Windows-only skips.

Final build/artifact evidence passed again: solution build with 0 warnings/errors; Release packs for Core, Runtime, and Controls; forced exact-selected-source SidecarEnsure build; and current sidecar/pin alignment. The final remediation still requires a local commit, diff/pin checks, and one finding-only informed recheck per affected hard-risk lane. Native-PowerShell parser freshness, Windows/operator evidence, and upstream publication remain blocked or deferred as recorded above.

### Finding-only recheck of `0223ff3b` and adjacency remediation

| Lane | Informed session | Result against `0223ff3b` |
| --- | --- | --- |
| Event lifecycle/concurrency | `session-id-0223` | 0 P0 / 3 P1 |
| Immutable launch/package security | `session-id-0222` | 1 P0 / 0 P1 |

All four findings were accepted. Failed-initialization cleanup now preserves current event/catalog generations while a terminal intent is outstanding, allowing the initial baseline failure to latch after the initialization mutation owner releases. Catalog supervision registers terminal intent under the same event-loop lock that retires the failed subscription, and catalog startup rejects disposal, terminal state, or any outstanding terminal intent both before and inside that lock. Snapshot import now propagates disposal-owned cancellation without publishing `LastError`, terminal generation/failure, or recovery rows. Warm package validation returns the exact hash derived from the retained source handle and validated archive directly to detached-authority publication; the mutable manifest pathname is not reopened after validation.

Adjacency-focused proof passed 151/151, including failed-initialization cleanup while terminal intent waits, disposal during in-flight prompt and snapshot import, snapshot/terminal lock ordering, and all 147 managed-WSL package tests. The complete Runtime fast suite passed 1,321 with 4 Windows-only skips; `Risk=RuntimeSidecar` passed 64/64; `Risk=RuntimePolling` passed 3/3; and all slow tests passed 36/36. Repeated complete solution fast attempts passed every touched Runtime test but each exposed one unrelated Avalonia headless ownership failure in an untouched UI project: first Zellij's compositor was owned by another thread, then a Controls compositor was owned by another thread. Both exact failed tests passed immediately in isolation, and the complete Zellij project had already passed 326/326 in isolation. These canonical runs remain recorded as failed with passing isolated reruns, not as a green canonical suite.

Final build/artifact evidence again passed with 0 warnings/errors, all three Release packs, and a forced exact-selected-source SidecarEnsure build. The adjacency remediation still requires its local commit, clean diff/pin checks, and one final finding-only informed recheck per affected hard-risk lane. Native-PowerShell parser freshness, Windows/operator evidence, and upstream publication remain blocked or deferred.

### Finding-only recheck of `b16e8510` and final catalog fence

| Lane | Informed session | Result against `b16e8510` |
| --- | --- | --- |
| Event lifecycle/concurrency | `session-id-0223` | 0 P0 / 1 P1; initialization cleanup and snapshot disposal closed, catalog replacement still open |
| Immutable launch/package security | `session-id-0222` | Clean: 0 P0 / 0 P1 |

The remaining lifecycle finding was accepted. Catalog supervision now receives the refresh generation captured under `_eventLoopSync` when that subscription is installed and carries both catalog and refresh generations into terminal expectation. Incidental catalog reads/refreshes remain blocked by the atomically registered intent and cannot advance either expectation, while an already-owning `/new` or snapshot replacement advances refresh generation and cleanly retires the old catalog intent. Exact event/catalog/refresh generation proof passed 3/3, the complete Runtime fast suite passed 1,321 with 4 Windows-only skips, and `Risk=RuntimeSidecar` passed 64/64. One accidental broad `~Catalog` selector included two slow live-smoke tests without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; those two failed for the explicitly missing artifact environment and were replaced by the exact fast and documented risk routes above.

This narrow repair still requires its local commit, clean diff/pin checks, and one final finding-only lifecycle recheck. The immutable/package lane is closed and does not require another review.

### Finding-only recheck of `a42eb283` and install-time capture

Lifecycle lane `session-id-0223` returned 0 P0 / 1 P1 against `a42eb283`: catalog startup sampled refresh generation before awaiting subscription creation, so a replacement completed during that await could make the later-installed subscription carry stale authority. The finding was accepted. Refresh generation is now sampled inside the successful installation branch under `_eventLoopSync`, immediately after `_catalogGlobalEventSubscription` is assigned and before its supervisor is created. Replacement-before-install therefore belongs to the new generation and a later genuine failure latches; replacement-after-install advances generation and can retire the older failure. Exact generation proof passed 3/3, the complete Runtime fast suite passed 1,321 with 4 Windows-only skips, and `Risk=RuntimeSidecar` passed 64/64. The correction was frozen in `aa564c32` for final review.

Frozen commit `aa564c322ffad6f3216e9ebae8415e4cd85dc98a` received the final finding-only recheck from the same informed lifecycle lane: targeted verified, 0 P0 / 0 P1, and `LC-A42-01` closed. The reviewer verified subscription assignment, immediate installed-generation capture, supervisor flow, generation revalidation before admission cancellation, and exactly-once intent decrement across latch/stale/cancellation/failure outcomes. The immutable/package lane had already returned clean at `b16e8510`. No accepted P0/P1 review blocker remains. Final post-review source proof passed with solution build 0 warnings/errors and Release packs for Core, Runtime, and Controls; no product source changed after the reviewed commit.

## Implementation Handoff And Lifecycle Ledger

The later implementation owner must:

1. reuse this assigned task worktree if still valid or follow repo-authorized ownership recovery;
2. reread `AGENTS.md`, this saturated/final plan version, upstream publication policy, and artifact intake gate after resume;
3. complete WU0 authority/overlap/upstream preflight before product edits;
4. keep one coherent candidate across the selected upstream handler, parent gitlink/pins, hub, Runtime, runner/control proof, tests, docs, and plan routing;
5. commit the upstream source locally, record the clean gitlink in the local parent candidate, validate without publication, and retain the worktree until a later authorized closeout publishes/verifies the exact task-scoped branch;
6. remove old release/no-stamp/source-launch/path-return acceptance, create the unpushed parent prevalidation commit, and never claim source reachability, a verification receipt, or a prior version probe as launch authority;
7. implement the pinned-Windows/sealed-Linux-WSL launch ticket and exact HR-ledger bounded reader before migrating callers; stop if a platform cannot preserve immutable execution identity or a supported payload contradicts its field-aware profile;
8. implement the phase-aware terminal FSM, generalized interaction claims, source-correct staged-set reconciler, and exactly-once response-owned approval history as one lifecycle candidate; neither Controls response path nor the shared helper may retain a session write;
9. execute WU1-WU10 in dependency order and record validation exactly as passed, failed, timed out, blocked, not run, or not applicable;
10. stop on selected-artifact/protocol/source-order contradiction instead of adding fallback, timer, blind retry, or unbounded read;
11. ask the Windows checkpoint only after automated proof;
12. inspect parent and upstream status/diffs/conflicts/secrets/artifacts/outgoing history/gitlink reachability/staged scope before commits; and
13. leave the validated parent task commit local unless the user later authorizes parent closeout.

Implementation status from Frozen Plan v6: all accepted P0/P1 mechanisms are implemented, owner-validated, locally committed, and clean under the required lifecycle and immutable/package finding-only reviews. Current `origin/dev` is integrated. Final WSL product validation passed except for unrelated canonical Avalonia headless ownership failures in untouched UI projects whose exact tests passed immediately in isolation; the canonical command is therefore recorded as failed rather than green. Native-PowerShell parser freshness and Windows/operator evidence remain blocked, upstream publication remains deferred, and no push was performed.
