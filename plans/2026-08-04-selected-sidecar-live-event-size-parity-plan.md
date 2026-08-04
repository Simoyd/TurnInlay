# Selected-Sidecar Live Event Size Parity Plan

Date: 2026-08-04

Status: **Plan v1 — QA strategy generation 2 logical attempt 2 complete with additive proof/docs and local handoff; production realization unchanged; Windows original-session confirmation remains operator-owned/not run**

Planning confidence: high for the reported failure mechanism and proposed narrow repair. The exact failing event type remains unknown because the captured diagnostics omitted global-hub payload metadata; one representative complete `message.part.updated` event is the earliest falsifier.

## Decisions for Review

- **None.** The user locked the simple parity direction: no OpenCodeAvalonia-only live-event size ceiling for the trusted exact `BuiltInCurrentRid` sidecar, no chunking or partial-message protocol, no replacement numeric limit, and no retry/polling/fallback system.

## Blockers

- **None for the validated local candidate or local handoff.**
- Original-session Windows confirmation is operator-owned and remains pending after automated validation; it does not stale the completed local executable proof or block the local handoff.

## Human Decisions

- **None.** If the earliest selected-sidecar proof shows complete-event parity is genuinely impossible without a protocol change, stop and return for a new human decision rather than adding chunking, truncation, smaller retries, polling, or another transport path.

## Outcome

QA completion attempt 1 produced validated source candidate `aa9a95dffeb36e21d9a9a921092602a4d033077a` and reported the focused, build, fast, `RuntimeSidecar`, and `RuntimeLifecycle` routes as passing. A complete subsequent QA review found that its oversized fixture published the complete `data: ...\n\n` bytes in one write, so the candidate did not yet have executable evidence that an incomplete large SSE event remains unpublished; malformed live UTF-8 also lacked byte-level selected-hub Runtime proof. That review disproved attempt 1's completion/proof claim without establishing a product defect. QA completion attempt 2 kept the product candidate unchanged, closed both proof gaps through one byte-level fake-stream capability, and passed fresh focused, build, fast, `RuntimeLifecycle`, and `RuntimeSidecar` validation at executable proof candidate `4a9994ff0e1b0006a29058ae719af16835388b09`.

A targeted completion-integrity review then found that attempt 2's checked ledger still said broad risk-group reruns remained pending even though its detailed evidence recorded both required risk groups as passed. That stale duplicated state disproved attempt 2's whole-packet completion claim without staling its executable proof, and is the second counted QA completion-claim failure in strategy generation 1. Root-cause barrier 1 attributed both QA failures to mutable completion state duplicated across plan status, history, validation, ledger, and handoff sections. QA strategy generation 2 therefore uses a materially different subtraction/reassignment route: remove the duplicate pending-state suffix, reconcile each plan manifestation once, preserve attempt 1 and attempt 2 executable outcomes as historical evidence, and assign the successor only plan-state reconciliation.

QA strategy generation 2 logical attempt 1 produced plan-only successor `000e28648b63c04d142831faf3206b78b04ff228`. One complete review wave then found three admitted completion gaps: the oversized terminator test proved final single-part state but did not directly count exact target delivery before Runtime application, selected-hub byte-invalid UTF-8 proof did not also prove syntactically malformed complete JSON, and two current architecture summaries still described SSE transport generically as bounded. That review closed attempt 1 with one counted completion-claim failure while leaving source generation 2, production realization `aa9a95dffeb36e21d9a9a921092602a4d033077a`, and additive proof candidate `4a9994ff0e1b0006a29058ae719af16835388b09` valid.

QA strategy generation 2 logical attempt 2 keeps the product realization unchanged and repairs the complete admitted packet. The oversized proof now counts only the exact target part at the existing pre-apply observation: zero before the blank-line terminator and exactly one after settled application, while retaining exact content/deep-tool/sibling/later-subscriber/single-hub assertions. A new established-hub test injects terminated syntactically invalid JSON bytes and proves terminal Runtime failure, no target part publication, no `/event` fallback, no reconnect/new global connection, and rejection of a later Runtime by the same terminal hub. The two current architecture summaries now distinguish strict complete selected-current-RID parity from retained bounded modes. The proposed interrupted/unterminated-EOF-as-terminal expansion was rejected because ordinary same-route reconnect/reconciliation after transport interruption is locked and unchanged. No production source, alternate path, limit, upstream source, gitlink, or pin changed.

A schema-valid complete global event emitted by the repo-selected `BuiltInCurrentRid` sidecar must not terminally fault the shared event hub merely because its physical SSE line, JSON payload, decoded text, normalized-memory estimate, or JSON nesting exceeds an OpenCodeAvalonia-authored event profile. Existing subscribers must receive the event, later valid events must continue, and a later session/catalog subscriber must still attach to the same hub.

Malformed UTF-8, malformed JSON/SSE envelopes, contradictory ownership, authorization failure, dead endpoint/process state, and other genuine protocol or lifecycle failures retain their current fail-closed behavior.

## Original Incident And Root Cause

The live portable SampleHost failed after a long run with:

```text
The OpenCode global event boundary is terminal and cannot accept new subscriptions.
Caused by: OpenCode global event stream line exceeds the safe byte limit.
```

The current managed hub reads the selected sidecar's `/global/event` stream through `BoundedSseLineReader`, rejects a physical line above the 80 MiB event profile, classifies that `InvalidDataException` as terminal, fails every active subscriber sharing the hub, and rejects later subscriptions. The selected upstream global handler serializes a complete event as one JSON SSE `data:` value; complete `message.part.updated` events can carry a complete large part.

The existing `ai/transcript-size-parity` commits repair the separate post-restart historical HTTP acquisition failure. They do not change `OpenCodeGlobalEventHub` and do not repair this live terminal boundary.

## Locked Design

1. **Selected sidecar is the size authority.** Apply complete-event parity only to the trusted exact `BuiltInCurrentRid` lease/hub mode. Preserve existing bounded policy for `ManagedWsl`, advanced/external event paths, and unrelated HTTP/metadata operations.
2. **Keep OpenCode's complete event contract.** Consume the complete JSON event emitted by the selected sidecar, matching current OpenCode client precedent. Ordinary internal stream buffers are an implementation detail, not a product chunking protocol.
3. **Remove; do not replace.** Remove the selected-current-RID path's OpenCodeAvalonia-authored physical-line, aggregate-event, decoded-code-unit, normalized-memory, and fixed JSON-depth ceilings. Do not replace them with a larger number, token/property count, adaptive threshold, or hidden secondary cap.
4. **Retain semantic safety.** Preserve strict UTF-8/JSON/SSE parsing, exact envelope shape, duplicate/ownership/routing validation, first-event `server.connected` contract, lifecycle deadlines, cancellation, no partial dispatch, and terminal behavior for genuinely invalid protocol or dead endpoints.
5. **No alternate correctness path.** Do not add chunk/range APIs, partial messages, event replay, polling, per-session fallback, smaller retry, truncation, event skipping, stale-snapshot substitution, a second reducer, or a second transcript/body store.
6. **Use existing diagnostics.** Extend the existing bounded global-hub/runtime diagnostic records and the existing Zellij clipboard capture. Do not add a new logger, file spool, HTTP diagnostics service, raw payload retention, or public host API.
7. **No speculative UI repair.** The reported 1.6 GiB process use and occasional slow workspace hydration remain observations. This task may remove avoidable same-operation body copies if the earliest proof requires it, but it must not add caches, budgets, UI behavior, or tab/render architecture without a separately reproduced causal defect.

## Mechanism Map

| Stage | Current owner and failure | Required result |
| --- | --- | --- |
| Producer | Selected custom sidecar global handler serializes one complete `{ directory, payload }` JSON envelope as SSE data; a complete part may be very large. | No upstream change for the primary strategy; retain the selected sidecar's complete event. |
| Trust selection | Shared lease entry owns the acquisition target and creates one hub for compatible sessions/workspaces. | Carry the exact lease acquisition kind into the hub's internal read policy; do not infer trust from URL, loopback, credentials, or provenance alone. |
| Physical SSE read | `BoundedSseLineReader` rejects a line above `MaxPhysicalLineBytes`. | Exact `BuiltInCurrentRid` reads a complete strict-UTF-8 line without an OCA numeric size ceiling; excluded acquisition modes retain their current bound. |
| Logical event assembly | The hub rejects aggregate bytes/code units/normalized size above the 80 MiB profile. | Selected-current-RID complete event assembly has no replacement size/complexity profile and still dispatches nothing before the complete event validates. |
| Envelope parse | `JsonDocument.Parse(... MaxDepth = 64)` validates and routes the outer envelope. | Remove the selected-current-RID OCA fixed-depth compatibility ceiling while preserving valid JSON, duplicate/shape, directory, session, event-type, and ownership checks. |
| Terminal classification | Any size `InvalidDataException` reaches `IsTerminalTransportFailure`, latches `_terminalFailure`, fails current subscribers, and blocks future subscriptions. | A valid large selected-sidecar event produces no size exception and therefore never enters terminal classification; genuine malformed input remains terminal. Do not add a recovery subsystem. |
| Product delivery | One isolated FIFO per subscriber receives the parsed delivery; catalog and diagnostics use separate existing lanes. | The target subscriber receives the complete event once; sibling subscribers remain live and correctly filtered. |
| Diagnostics | Hub diagnostics already carry event type/routing metadata and delivery logical byte counts, but the useful size is not projected into the user-captured Zellij report. | Add bounded metadata-only event-size facts and outcome classification through existing internal diagnostics; expose safe aggregate facts through the existing clipboard hotkey. |
| Consumer outcome | Runtime applies the event, raises normalized state, and Controls presents it. | Exact content identity/state change is observable after the large event; a later small event and new subscription also succeed. |

## Closed Acceptance

| ID | Requirement |
| --- | --- |
| `LIVE-PARITY-01` | An exact `BuiltInCurrentRid` shared hub accepts and dispatches one valid complete `message.part.updated` envelope larger than the former 80 MiB physical/event boundary. |
| `LIVE-PARITY-02` | The target Runtime applies the exact expected part identity/content only after the complete event validates; there is no partial publication. |
| `LIVE-PARITY-03` | A second already-active session sharing the hub remains healthy and receives a later valid event after the oversized event. |
| `LIVE-PARITY-04` | A later session or catalog subscriber can attach to the same hub after the oversized event; the hub has no terminal latch. |
| `LIVE-PARITY-05` | The parity selector is exact `BuiltInCurrentRid`; `ManagedWsl` and advanced/external paths retain their current independent bounds and tests. |
| `LIVE-PARITY-06` | Malformed UTF-8/JSON/envelopes, unsupported first-event shape, authorization failure, and dead endpoint behavior retain existing fail-closed/no-fallback semantics. |
| `LIVE-PARITY-07` | No chunking, partial-message protocol, body reference protocol, truncation, adaptive sizing, retry, polling, replay, per-session fallback, second state owner, new public API, or upstream/gitlink change is introduced. |
| `LIVE-PARITY-08` | Diagnostics report bounded metadata-only event type, logical/physical size facts where available, acquisition mode/outcome, and terminal classification without raw payload, prompt/transcript/tool text, raw session ids, paths, endpoints, credentials, provider/account data, or environment values. |
| `LIVE-PARITY-09` | Current architecture/reference docs distinguish selected-current-RID complete live-event parity from retained bounded external/managed and genuinely malformed-event behavior. |

## Same-Mechanism Closure

Included:

- the one shared `/global/event` reader owned by a selected current-RID lease;
- physical SSE line reading and multi-`data:` logical assembly already supported by the reader;
- envelope parsing and complete `message.part.updated` routing;
- current session subscriber, sibling subscriber, catalog subscriber, and later subscription outcomes;
- terminal-latch classification reached by the reported size exception;
- bounded internal Runtime/control/sample diagnostic projection needed for the existing Zellij clipboard report;
- existing direct/parent/session routing and queue isolation tests reached by the shared hub.

Preserved neighboring domains:

- historical page/exact-message HTTP parity remains owned by the preceding transcript-size-parity commits;
- visible-context `noReply` product behavior and its bounded HTTP response are unchanged; a test may use a direct internal selected-sidecar route only to produce a deterministic provider-free live event;
- `ManagedWsl`, external endpoints, metadata/catalog HTTP, child-task aggregate, snapshots, error bodies, and Controls render/cache policies retain current contracts;
- genuinely malformed event and endpoint/auth/lifecycle failures remain terminal as currently documented.

## Earliest Falsification Gate

Before diagnostics expansion, broad lifecycle work, or documentation closure, run one focused in-process shared-hub test with two active selected-current-RID-mode subscribers:

1. establish the normal `server.connected` baseline;
2. send one schema-valid complete `message.part.updated` envelope whose physical/logical body is greater than the former 80 MiB boundary;
3. assert the exact target part identity/content appears only after the event completes;
4. send a later small event to the sibling and assert it applies;
5. add a later session/catalog subscriber and assert subscription succeeds without reconnect fallback or a terminal latch.

The strategy is falsified if it requires a replacement number, partial event publication, upstream chunking/reference protocol, polling/replay/fallback, weakened semantic validation, or cannot complete within ordinary framework/process capabilities. If falsified, stop and replan; do not silently broaden architecture.

## Implementation Shape

The realization remains revisable, but it must preserve these responsibilities:

1. Pass an explicit internal selected-current-RID complete-event policy from the lease key/target bucket into the shared hub. Do not infer it from endpoint shape.
2. Make the SSE reader and logical assembler profile-aware: exact selected current-RID has no OCA-authored success-size/complexity ceiling; retained modes use their existing profile.
3. Preserve complete strict decoding and envelope validation before any dispatch. Keep malformed-event terminal classification unchanged rather than introducing recovery machinery.
4. Avoid adding avoidable copies while touching the large-event path. Internal buffered reads are allowed; no partial product message/event contract may escape the reader.
5. Extend existing diagnostic records with logical/physical byte facts and safe outcome labels. Thread only allowlisted aggregates into the existing Zellij diagnostics clipboard report through friend/internal seams; raw payload export remains disabled.
6. Update directly affected docs and tests without widening public APIs or changing the selected sidecar/upstream gitlink.

## Proof Plan

### Focused deterministic tests

1. Add the earliest >80-MiB shared-hub success test described above, asserting exact content and post-event hub usability.
2. Prove declared selected-current-RID parity does not alter retained `ManagedWsl`/external bounds.
3. Re-run malformed raw envelope, invalid UTF-8/JSON, first-event, authorization, endpoint-liveness, reconnect/reconciliation, session routing, parent routing, subscriber isolation, and catalog fanout tests.
4. Prove diagnostic size/outcome fields are emitted for accepted large events, remain bounded, and serialize no raw payload or raw identifiers.
5. Prove the Zellij clipboard report includes only safe aggregate event facts and retains all existing redaction predicates.

### Selected-artifact proof

Use the repo-selected current-RID custom sidecar without a provider/LLM call. Establish a live Runtime subscription, then use an internal test-owned direct sidecar request to persist/emit one complete message part above the former boundary. Verify the production `/global/event` route, hub, Runtime reducer, and exact content identity; do not use the product `noReply` method as evidence that its separate HTTP response is unbounded.

### Broad validation

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `bash scripts/run-fast-tests.sh`
3. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeLifecycle"`
5. Rerun any failed test by exact name after repair, then rerun its owning broad route.
6. `git diff --check`, conflict-marker scan, targeted stale 80-MiB live-event wording scan, secret/private-data review, pin/gitlink equality, and final scope review.

## Documentation Closure

Implementation must update:

- `docs/architecture/current-state.md` for selected-current-RID live-event parity and retained fail-closed boundaries;
- `docs/reference/control-contract.md` for the internal shared-event/runtime behavior if its current description still claims a fixed selected-sidecar envelope cap;
- `docs/architecture/upstream-opencode-investigation.md` or the directly owning upstream-precedent note to record complete event serialization/consumption without inventing a new protocol;
- Zellij diagnostics documentation only if the operator hotkey's safe output contract changes materially.

No new public API or durable policy decision record is expected.

## Expansion Options

Not current scope:

- an upstream chunk/range/reference/invalidation event protocol;
- truncation, adaptive event sizing, replay, polling, or per-session event fallback;
- changing `ManagedWsl` or external-endpoint size policy;
- changing product `noReply` HTTP behavior;
- broad memory budgets, transcript eviction, render/cache policy, or workspace/tab UI performance work;
- provider/LLM semantic evaluation.

Promote one only if the earliest parity proof or post-fix original-session evidence demonstrates a concrete separate failure.

## Source Strategy And QA History

- Source generation 1 received two completion-claim review failures: the first found the downstream Runtime reparse still used the fixed depth default, and the second found live tool detail formatting still passed nested JSON through the depth-limited snapshot serializer.
- Root-cause barrier 1 selected a materially different subtraction: keep the one complete selected-event path and remove the snapshot serializer from live non-string tool detail formatting instead of adding another limit, parser, retry, or fallback.
- Source generation 2 final review found no admitted source gap. QA independently confirmed that the adjacent selected-event coalescer's depth-limited key probe is best-effort only: a deep key parse returns `false` and preserves the already-validated event for normal FIFO delivery rather than rejecting it.
- QA strategy generation 1, logical completion attempt 1 canonically claimed the full packet complete at `aa9a95dffeb36e21d9a9a921092602a4d033077a`; a complete later QA review directly disproved only its no-partial-publication and malformed-live-UTF-8 proof/completion integrity. That is one counted QA completion-claim failure. Attempt 1 is closed.
- QA strategy generation 1, logical completion attempt 2 produced executable proof candidate `4a9994ff0e1b0006a29058ae719af16835388b09` without changing the production realization. A targeted review found its checked ledger retained the duplicate sentence that broad risk reruns remained pending despite the recorded passed results. That directly disproved attempt 2's whole-packet completion-state claim and is the second counted QA completion-claim failure. Attempt 2 is closed; its executable evidence remains valid historical evidence.
- QA root-cause barrier 1 found duplicated mutable completion state across plan sections. It selected the materially different strategy-generation-2 route of subtracting the duplicate pending-state suffix, reassigning the successor to plan-only reconciliation, and preserving detailed executable outcomes at their owning candidates instead of relabeling or rerunning them.
- QA strategy generation 2, logical completion attempt 1 changes only this plan. Production realization `aa9a95dffeb36e21d9a9a921092602a4d033077a` and executable proof candidate `4a9994ff0e1b0006a29058ae719af16835388b09` remain unchanged.
- One complete review wave closed QA strategy generation 2 logical attempt 1 at `000e28648b63c04d142831faf3206b78b04ff228` with one counted completion-claim failure: direct exact-once pre-apply proof, syntactically malformed selected-live JSON proof, and narrow current-summary qualification were missing. The source/production strategy remained accepted and the causal signature remained unchanged.
- QA strategy generation 2 logical attempt 2 implements those three admitted repairs only. Interrupted/unterminated SSE EOF terminalization remains rejected because it would contradict the locked ordinary reconnect path. The final additive handoff commit changes the owning Runtime test, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, and this plan; its exact hash is supplied by the external QA receipt because a commit cannot name itself in its own content.

## Validation Evidence

### QA strategy generation 2 logical attempt 2 final completion

- Runtime test compile: **passed** — `dotnet build tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1`, 0 warnings/errors.
- Earliest exact representative proofs: **passed** — `SelectedSharedHubPublishesOversizedPartOnlyAfterTerminatorAndRemainsReusable`, 1/1, now directly observes zero exact-target pre-apply deliveries before terminator release and exactly one after settled application; `SelectedSharedHubMalformedJsonFailsClosedWithoutPublicationReconnectOrFallback`, 1/1, proves the established-hub terminal/no-publication/no-fallback/no-reconnect/later-rejection contract for terminated syntactically invalid JSON bytes.
- Selected/retained/diagnostics focused group: **passed** — 8/8, including both new/current selected proofs, malformed UTF-8, both retained bounded acquisition modes, receive attribution, allowlisted metadata/privacy, and malformed-envelope terminal diagnostics.
- Reached Zellij diagnostics/privacy suite: **passed** — 5/5.
- Solution build: **passed** — `dotnet build OpenCodeAvalonia.sln -m:1`, 0 warnings/errors.
- Canonical fast suite: **passed** — 2,494 passed and 8 expected platform skips.
- `Risk=RuntimeLifecycle`: **passed** — 12/12, including the new malformed-JSON and strengthened exact-once proofs.
- `Risk=RuntimeSidecar`: **passed** — 68/68 against the current portable artifact-RID selected sidecar, including provider-free selected live-event parity.
- Final hygiene: **passed** — final diff check, conflict-marker and targeted stale bounded/80-MiB wording scans, complete base-to-tip and final-tree scope/sensitive-data/generated-noise/artifact review, and unchanged upstream pin/gitlink proof. Validation-generated ignored `artifacts/`, `bin/`, and `obj/` outputs remain excluded from the handoff.
- Windows original-session/UI confirmation: **not run**; it remains operator-owned and unchanged in the manual ledger.
- Push, merge, publication, protected-root mutation, cleanup, Windows interop, and upstream source/gitlink mutation were not performed. The additive local handoff commit's exact hash is supplied by the external QA receipt.

### QA strategy generation 2 logical attempt 1 plan-only reconciliation at `000e28648b63c04d142831faf3206b78b04ff228`

- Scope: only this dated plan changes. Product source, tests, current architecture/reference/sample docs, configuration, scripts, upstream source, pins, and gitlinks remain unchanged.
- Docs-only validation: **passed** — targeted pending/completion/handoff/current-attempt/count/barrier wording review; `git diff --check`; changed-file conflict-marker scan; exact one-file diff, scope, credential/private-data, status, staged, conflict, and recent-history review.
- Product build, focused tests, fast tests, and slow risk-group tests: **not applicable** and not rerun because this successor changes only historical plan completion state. The detailed final executable results below remain attached to unchanged candidate `4a9994ff0e1b0006a29058ae719af16835388b09` under the docs-only historical-evidence rule.
- Push, merge, publication, protected-root mutation, cleanup, and Windows interop were not performed. Original-session Windows proof remained operator-owned and **not run** as recorded in the manual ledger. The later complete review found the three attempt-1 completion gaps recorded above; this historical section does not claim current completion.

### QA completion attempt 2 executable evidence at `4a9994ff0e1b0006a29058ae719af16835388b09`

- Earliest no-partial-publication proof: **passed** — `SelectedSharedHubPublishesOversizedPartOnlyAfterTerminatorAndRemainsReusable`, 1/1 in 2.9968s before final deterministic gate hardening. The final fake-stream gate delivers the complete oversized `data:` line, withholds the blank-line terminator, and waits until the production reader requests the withheld bytes before checking that Runtime remains `Ready` with no target part. After release, Runtime applies one exact part, preserves the deep-part checks, delivers a later sibling event, accepts a later Runtime on the same single global stream, and retains size diagnostics. The final reduced hardened-gate exact rerun also **passed**, 1/1 in 2.8751s test duration and 6.50s total route elapsed.
- Malformed live UTF-8 proof: initial exact run **failed** only because the test expected the literal label `UTF-8` while the strict decoder reported `Unable to translate bytes`; terminal fail-closed behavior had already occurred. The unchanged-mechanism assertion repair rerun **passed**, 1/1 in 1.1960s. The final test injects an invalid byte into an established selected `/global/event` stream, observes the active Runtime fault without part publication, proves no `/event` fallback, and proves a later Runtime is rejected by the same terminal hub without a new global connection.
- Selected/retained and reached Runtime diagnostics group: **passed** — 7/7 in 5.3362s, including the two new exact tests, both retained bounded acquisition modes, metadata-only projection/privacy, receive attribution, and malformed-envelope terminal diagnostics.
- Reached Zellij diagnostics/privacy suite: **passed** — 5/5 in 1.5227s.
- Solution build: **passed** — `dotnet build OpenCodeAvalonia.sln -m:1`, 0 warnings/errors in 14.04s.
- Canonical fast suite: **passed** — 2,494 passed and 8 expected platform skips. Emitted assembly test durations were Core 133ms, Runtime 44s, Controls 58s, DebugHost 5s, Zellij 45s, LSP Broker 72ms, LiveSmoke 799ms, and shaping 505ms.
- `Risk=RuntimeLifecycle`: **passed** — initial 11/11 in 32s test duration and 44.66s total route elapsed; the final required rerun after deterministic gate hardening/reduction also passed 11/11 in 33s test duration and 46.34s total route elapsed.
- `Risk=RuntimeSidecar`: **passed** — 68/68 in 1m test duration and 72.37s total route elapsed, including the selected current-RID provider-free artifact proof.
- Attempt-2 executable-candidate hygiene: **passed** — `git diff --check`; changed-file conflict and stale-handoff scans; complete diff, scope, credential/private-data, generated-artifact, status, staged, conflict, and recent-history review; and unchanged upstream pin/gitlink proof. Only this plan and the owning Runtime test file were attempt-2 task changes; validation-generated ignored `artifacts/`, `bin/`, and `obj/` outputs were excluded from the commit. The later plan-only review found the duplicated checked-ledger pending suffix, so this historical result did not establish whole-packet completion integrity.
- No production repair was required. The only attempt-2 code change is deterministic test-fixture/proof coverage; no limit, alternate product path, fallback, retry, polling, replay, chunking, upstream source, gitlink, or pin change was introduced.

### QA completion attempt 1 source-candidate evidence

- Earliest direct shared-hub proof: **passed** — `SelectedSharedHubAppliesCompleteOversizedAndDeepPartsAndRemainsReusable`, 1/1 in 2s after the inherited Zellij compile fix. It applies an ordinary text part above the former 80 MiB physical/logical boundary, preserves depth-80 tool input/metadata by JSON-value equivalence, keeps a sibling healthy for a later event, attaches a later Runtime, keeps one `/global/event` connection, and records selected metadata with no terminal classification.
- Retained selector proof: **passed** — the selected proof plus `NonSelectedSharedHubModesRetainOversizedPhysicalEventBoundary` for `ManagedWsl` and `ExternalEndpoint`, 3/3 in 4s.
- Diagnostics focused proof: **passed** — Runtime allowlist/privacy projection 1/1 in 266ms and Zellij bounded formatter/hotkey suite 5/5 in 747ms.
- Selected-artifact proof: **passed** — `CustomSidecarArtifactAppliesProviderFreeLivePartAbove80MiB`, 1/1 in 5s. An active built-in Runtime subscription observed a direct authenticated test-owned part PATCH through the repo-selected current-RID sidecar `/global/event` route and applied exact content above the former boundary without provider/LLM use. The initial run's exact content/transport assertions passed but an out-of-scope `Ready` assertion failed because existing `noReply` state remained `Running`; the test was corrected to require non-faulted transport without changing product `noReply` behavior, then passed.
- Solution build: **passed** — `dotnet build OpenCodeAvalonia.sln -m:1`, 0 warnings/errors in 4.17s.
- Canonical fast suite: first run **failed** only in two reached shared-hub diagnostic assertions after 2,492 passes/8 expected platform skips; both expected the old duplicate fail-closed record. Exact rerun after updating them to the candidate's single `rejected`/terminal-classification envelope record **passed** 2/2 in 296ms. Final canonical fast rerun **passed**: Core 36, Runtime 1,399 with 8 expected platform skips, Controls 601, DebugHost 89, Zellij 327, LSP Broker 13, LiveSmoke 24, shaping 5; 2,494 passed total.
- `Risk=RuntimeSidecar`: **passed** — 68/68, including selected current-RID provider-free live event parity.
- `Risk=RuntimeLifecycle`: **passed** — 10/10, including the three selected/retained oversized hub cases.
- Final hygiene: **passed** — `git diff --check`; changed-file conflict scan; targeted stale selected-event-cap scan; added-line credential/private-data scan; forbidden-architecture review; complete task manifest/status/diff review; and upstream pin/gitlink equality. `upstream/opencode` is clean and unchanged at `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`. Ignored `artifacts/` and DebugHost `bin/obj` are validation outputs only and are excluded from the commit.
- Windows original-session/UI proof: **not run**; operator-owned and still pending in the manual ledger.

## Flat Done Ledger

- [x] Accepted ownership of `ai/transcript-size-parity` and its existing worktree after the prior agent became idle/was removed.
- [x] Verified the worktree was clean before plan creation.
- [x] Separated the already-repaired historical HTTP failure from the unresolved live shared-event terminal failure.
- [x] Traced selected sidecar producer, lease trust owner, physical/logical reader limits, envelope parser, terminal latch, subscriber fanout, and existing diagnostics.
- [x] Audited the completed transcript-size-parity plan's explicit SSE exclusion and promotion trigger.
- [x] Completed comprehensive read-only candidate review and direct focused source/test inspection for this plan.
- [x] Locked no chunking, no replacement limit, no fallback/polling/replay, no new state owner, and no speculative UI work.
- [x] Implementation: select complete-event parity only from exact `BuiltInCurrentRid` lease authority.
- [x] Implementation: remove selected-path physical/logical/normalized/depth compatibility ceilings while preserving strict complete validation.
- [x] Implementation: project metadata-only event size/outcome diagnostics through existing bounded internal and Zellij clipboard surfaces.
- [x] QA: pass earliest >80-MiB existing/sibling/new-subscriber proof.
- [x] QA: pass retained malformed/auth/liveness/routing/fanout and excluded-acquisition boundaries through focused/current existing coverage.
- [x] QA: pass selected-artifact provider-free live-event proof.
- [x] QA attempts 1 and 2: update current docs and pass the executable validation recorded under their historical evidence sections.
- [x] QA attempt 1: create and validate source candidate `aa9a95dffeb36e21d9a9a921092602a4d033077a`.
- [x] QA review: record the missing incomplete-event and malformed-live-UTF-8 executable proof without asserting a production defect.
- [x] QA attempt 2: prove no partial Runtime publication before the oversized SSE event terminator and exact one-time application after release.
- [x] QA attempt 2: prove malformed live UTF-8 terminally fails closed with no transcript mutation, per-session fallback, or later subscription acceptance.
- [x] QA attempt 2: rerun the selected/retained/diagnostics proof and all required broad validation against executable proof candidate `4a9994ff0e1b0006a29058ae719af16835388b09`.
- [x] QA attempt 2: complete executable-candidate hygiene and create additive proof commit `4a9994ff0e1b0006a29058ae719af16835388b09`; the later stale-ledger finding means this row does not claim whole-packet completion integrity.
- [x] QA review: record attempt 2 as the second counted strategy-generation-1 completion-claim failure.
- [x] QA root-cause barrier 1: identify duplicated mutable completion state and select the subtraction/reassignment route for strategy generation 2.
- [x] QA strategy generation 2, logical attempt 1: remove the duplicated pending-state suffix and reconcile plan status, outcome, history, validation, ledger, and handoff without changing executable surfaces.
- [x] QA strategy generation 2, logical attempt 1: preserve detailed attempt-1 and attempt-2 executable outcomes as historical evidence attached to their owning candidates.
- [x] QA strategy generation 2, logical attempt 1: pass docs-only completion-integrity checks and create plan-only commit `000e28648b63c04d142831faf3206b78b04ff228`; a later complete review found the three gaps recorded above.
- [x] QA review: close strategy-generation-2 logical attempt 1 with one counted completion-claim failure covering exact-once observation, syntactically malformed live JSON, and current-summary wording.
- [x] QA strategy generation 2, logical attempt 2: directly observe zero/exactly-one target pre-apply delivery around the withheld oversized-event terminator without changing production behavior.
- [x] QA strategy generation 2, logical attempt 2: prove terminated syntactically malformed selected-live JSON fails the active and later Runtime closed without transcript publication, reconnect, or per-session fallback.
- [x] QA strategy generation 2, logical attempt 2: qualify the two stale generic architecture summaries while preserving selected parity and retained bounded modes.
- [x] QA strategy generation 2, logical attempt 2: reject interrupted/unterminated SSE EOF terminalization and preserve ordinary same-route reconnect/reconciliation.
- [x] QA strategy generation 2, logical attempt 2: pass both exact tests, reached focused groups, solution build, canonical fast suite, `RuntimeLifecycle`, `RuntimeSidecar`, and final hygiene.
- [x] QA strategy generation 2, logical attempt 2: create one additive local handoff commit; the exact hash is supplied by the external QA receipt because a commit cannot name itself in its own content.
- [ ] Operator: reopen the original Windows portable session, continue the affected conversation, switch workspaces, start/attach another pane, and capture sanitized diagnostics if any failure remains.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed resource/decision | Why the agent cannot supply it | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- |
| Original Windows portable-session confirmation | End-to-end confirmation of the user's exact incident and UI observations | Operator-owned Windows-native package, original local sidecar state/session, and normal manual interaction | WSL agents cannot invoke Windows interop or operate the user's private persistent session | None; automated selected-artifact proof establishes the product mechanism but not that private session | pending; not an implementation blocker | After receiving the validated build, operator resumes the original session, sends/continues work, switches workspace, attaches/starts another pane, and saves the sanitized hotkey report if behavior fails. |
| Provider response semantics | None; the failure is transport-size/lifecycle behavior | No provider account or LLM judgment is needed | Deterministic provider-free event production is available | Not applicable | not applicable | Keep provider calls out of automated proof. |
| Chunking/protocol fallback | User-locked simple complete-event parity | New human decision only if earliest proof falsifies complete-event feasibility | Current authority explicitly rejects speculative extra systems | No automatic bypass | clear | Stop and return for decision rather than adding architecture. |

## Implementation Handoff

`aa9a95dffeb36e21d9a9a921092602a4d033077a` remains the unchanged production realization. `4a9994ff0e1b0006a29058ae719af16835388b09` remains the prior executable proof candidate and owns its historical focused/build/fast/slow results. Plan-only successor `000e28648b63c04d142831faf3206b78b04ff228` is the closed QA strategy-generation-2 attempt-1 candidate. Logical attempt 2 adds only the exact-once and malformed-JSON tests, the two current architecture-summary qualifications, and this reconciled plan; its exact local handoff hash is supplied by the external QA receipt. All required focused/build/fast/`RuntimeLifecycle`/`RuntimeSidecar` and final hygiene proof passed for the final tree. Push, merge, publication, protected-root mutation, cleanup, upstream mutation, and Windows interop were not performed. The original Windows portable-session proof remains operator-owned and not run.
