# Selected-Sidecar Transcript Size Parity Plan

Date: 2026-08-03

Status: **Plan v1 — implementation and QA attempt 2 complete; follow-up local task-branch handoff is the commit containing this plan**

Planning confidence: high. Implementation, admitted QA gap closure, focused deterministic proof including every exact consumer above 80 MiB, selected-artifact proof, reconstructable retained-boundary proof, documentation closure, canonical validation, and follow-up local handoff are complete.

## Final QA Outcome

- Exact `BuiltInCurrentRid` ordinary-page and exact-message operations now select one complete-document reader while compaction catalogs and every other acquisition/operation matrix cell retain `Facts8M` or their existing independent profile.
- The complete reader retains JSON media-type validation, strict validation of every UTF-8 byte (including ignored string values), comments/trailing-comma rejection, ordinal duplicate-property rejection, typed ownership/identity/page/cursor validation, cancellation/deadline/retry/disposal behavior, revision/generation/tombstone fencing, and publication only after complete convergence.
- Earliest focused proof **passed**: `BuiltInCurrentRidAbove80MiBOrdinaryPageInstallsOnlyAfterCompleteValidationAndOtherAcquisitionsRemainBounded` accepted and exactly installed a declared-length ordinary page above 80 MiB, observed no transcript publication while body serialization was incomplete, and retained `ManagedWsl`/`ExternalEndpoint` rejection.
- Focused fake-transport group **passed 10/10** in 30 seconds (42.32 seconds for the helper route). It covers declared/no-length delivery, page/exact size parity, all exact consumers above 80 MiB, independently counted depth, token, and 250,021-property/container predicates, actual fixed-50 requests, repeated cursors, strict malformed UTF-8 in ignored values, malformed JSON/content type, duplicates, historical nested ownership, page shape, cancellation/no partial publication, redirect rejection, the aggregate 30-second timeout, catalog retention, and acquisition selection.
- Selected-artifact proof **passed**: `CustomSidecarArtifactLoadsProviderFreePersistedTranscriptAbove80MiB` persisted a no-reply complete message before Runtime subscription without a provider process/call, attached through exact `BuiltInCurrentRid`, and verified exact text identity from the app-local `linux-x64` resolver-authorized custom sidecar path. An initial solution-wide exact route passed this Runtime test but an unrelated no-match Controls host hit its 90-second fuse; the unchanged helper rerun passed terminally. QA attempt 2 refreshed the final-tree `Risk=RuntimeSidecar` route at 67/67 in 59 seconds (67.60 seconds for the helper route).
- Canonical fast validation initially exposed unrelated existing test-harness races. Exact reruns preserved each failure. The Todo collapsed-detail test now uses its existing layout-settlement helper before visual-tree sampling; the startup-health test server now clears already-awaited handler/client bookkeeping before disposal returns. Final canonical fast passed 2,493 tests with 8 expected platform skips; exact repair checks and all 16 `SharedGlobalChildActivity` tests passed.
- No upstream source, gitlink/pin, public API, persistence/snapshot shape, UI, `noReply`, SSE, `ManagedWsl`, `ExternalEndpoint`, or protocol change was made. Windows original-session/UI proof remains optional operator-owned and was **not run**.
- QA generation 1 attempt 1 made a canonical completion claim at `5bb1e25d6284d0bbaf03f9eed1789990675307e5`; complete final scout review directly disproved only `TS-PARITY-02` proof because the exact-consumer fixture used the former 8 MiB predicate rather than Plan v1's required over-80-MiB predicate. That counted completion-claim/review-disproof failure remains recorded as 1. Sequential attempt 2 renamed and repaired the exact test, proved all three exact consumers above 80 MiB, and replaced an unreconstructable retained 10/10 statement with the nine authoritative named tests rather than inventing a tenth.

### Closed acceptance disposition

| ID | Final status | Evidence |
| --- | --- | --- |
| `TS-PARITY-01` | passed | Declared >80 MiB, no-length >8 MiB, and selected-artifact >80 MiB ordinary-page proofs installed exact content. |
| `TS-PARITY-02` | passed | `BuiltInCurrentRidExactMessageConsumersAcceptResponsesAboveFormer80MiBLimit` passed with separate revert-boundary, predecessor-summary, and replay-source exact responses, each containing `FormerLargeBodyLimitBytes + 4096` repeated ASCII characters plus JSON framing. Consumer-specific identity/ownership outcomes and one-request counts passed. |
| `TS-PARITY-03` | passed | Independent depth 40, >1,000,000-token, and exactly 250,021-property/container fixtures passed below unrelated former limits. |
| `TS-PARITY-04` | passed | Focused no-partial/cancellation/deadline tests plus six reached lifecycle/convergence tests passed. |
| `TS-PARITY-05` | passed | Actual requests remained `?limit=50` and `?limit=50&before=<opaque>`; repeated cursor failed before publication. |
| `TS-PARITY-06` | passed | Strict UTF-8/JSON/duplicates/ownership/page/cursor/cancellation/redirect/deadline cases and existing retry/stale coverage passed. |
| `TS-PARITY-07` | passed | Catalog, metadata/provider, child-task, snapshot, error, `noReply`, event, Controls, `ManagedWsl`, and `ExternalEndpoint` retained-boundary checks passed without widening. |
| `TS-PARITY-08` | passed | Final scope/gitlink review found no upstream, pin, public API, persistence, snapshot, UI, or protocol change. |
| `TS-PARITY-09` | passed | Current architecture/reference/upstream docs distinguish selected historical parity from retained 8/80 MiB neighboring bounds. |

### Final validation outcomes

| Proof | Outcome |
| --- | --- |
| Earliest owner-reported >80-MiB ordinary-page focused test | passed 1/1; current final tree included in focused matrix |
| Renamed all-exact-consumer >80-MiB test | `BuiltInCurrentRidExactMessageConsumersAcceptResponsesAboveFormer80MiBLimit` passed 1/1 in 579 ms; 39.66 seconds for the sidecar-aware solution route; revert, predecessor, and replay exact responses each used `80 MiB + 4,096` repeated characters plus framing |
| Exact independent property/container test | passed 1/1 in 368 ms; 250,021 nodes, 500,038 tokens, below 8 MiB |
| Full focused transcript parity filter | `FullyQualifiedName~BuiltInCurrentRid|FullyQualifiedName~SelectedTranscript` passed 10/10 in 30 seconds; 42.32 seconds for the sidecar-aware solution route; the renamed exact test was included |
| Reached retry/baseline/stale/selected/catalog siblings | passed 6/6 in 1 second |
| Exact selected-artifact test | Runtime assertion passed 1/1 in 5 seconds on both attempts; initial solution route failed on unrelated no-match Controls-host fuse, unchanged terminal rerun passed |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | final attempt-2 refresh passed 67/67 in 59 seconds; 67.60 seconds for the helper route |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeLifecycle"` | final attempt-2 route passed 7/7 in 30 seconds; 42.63 seconds for the helper route |
| Exact retained-boundary and harness group | passed 9/9 through project-specific exact filters: Core 1 in 51 ms (2.23-second route), Runtime 6 in 428 ms (3.19-second route), Controls 2 in 1 second (3.42-second route); full mapping below |
| Complete `SharedGlobalChildActivity` family | passed 16/16 in 2 seconds; inherited packet omitted the original failure FQN |
| Exact Todo collapsed-detail repair | `TranscriptTodoWriteParsesOwnInputPayloadBeforeLiveFallbackAndShowsCollapsedList` passed |
| Exact startup-health cleanup repair | `StartupHealthServerDisposalCancelsHeldHeaderReadAndDrainsHandler` passed |
| `dotnet build OpenCodeAvalonia.sln -m:1` | attempt-2 final-tree build passed in 5.14 seconds (5.31 seconds wall); 0 warnings, 0 errors |
| Attempt-2 initial `bash scripts/run-fast-tests.sh` | failed after 169.27 seconds with 2 unrelated Avalonia.Headless dispatcher-ownership races after 2,491 passes and 8 expected skips: `DebugLogHeaderContainsTaskTruthCopyActionWithRequiredAccessibilityText` and `PaneRenameMenuActionDismissesSessionFlyoutBeforeDialogOpens` |
| Exact reruns of attempt-2 fast failures | both passed 1/1 without source changes: DebugHost in 822 ms (9.34-second route), Zellij SampleHost in 1 second (12.65-second route) |
| Final `bash scripts/run-fast-tests.sh` | owning-route rerun passed 2,493; 8 expected platform skips; 0 failed; 184.17 seconds wall |
| Windows original-session/UI/operator proof | not run; optional and outside WSL agent authority |
| Provider/LLM output proof | not applicable; deterministic provider-free artifact seed was used |

### Strict historical and retained-boundary evidence map

- Fixed-50 and repeated-cursor: `SelectedTranscriptOrdinaryPageUsesFixedLimitAndRejectsRepeatedOpaqueCursor` observed both actual request query strings and rejected the repeated `X-Next-Cursor` before publication.
- Historical nested ownership: the `contradictory-part-owner` case in `SelectedTranscriptCompleteReaderPreservesStrictUtf8JsonOwnershipShapeAndCursorValidation` traversed the HTTP ordinary-page reader and rejected a foreign part owner before state publication.
- Cancellation, redirect, and deadline: `SelectedTranscriptCancellationPublishesNoPartialStateAndCompactionCatalogRemainsBounded` required `OperationCanceledException`; `SelectedTranscriptOperationRejectsRedirectBeforePublication` rejected an altered response URI; `SelectedTranscriptGetAggregateDeadlineThrowsTimeoutExceptionWithoutPublication` observed the real 30-second aggregate deadline as `TimeoutException` with no publication.
- Metadata and child-task bounds: `ManagedBootstrapRejectsCompactProviderBodyOverRouteLimit` and `CompleteAggregateEnforcesByteCapForUnknownLengthStream` retained their independent caps.
- Snapshot, error, `noReply`, SSE, and Controls boundaries: `BodyFreeSessionSnapshotRoundTripsThroughJson`, `HttpStatusFailureDoesNotRetryTranscriptGet`, `NoReplyReturnedMessageSurvivesOverlappingStaleBaseline`, `ManagedRawGlobalEventDataFailsClosedWithoutPerSessionFallback`, and `OversizeStreamingMarkdownKeepsExactTruncatedPlainFallbackWithoutStartingRenderer` passed. No directly reached numeric one-over test exists for snapshot/error/`noReply`/SSE, and the typed historical GET selector does not enter those mechanisms; no unrelated compatibility expansion was added.
- Same-mechanism lifecycle/convergence: `SuccessfulRetryUsesItsOwnAttemptFrontierAfterFailedAttemptEvent`, `MessagePartDeltaAppliesWhileRefreshMessageFetchIsStalled`, `MultiplePartDeltasSurviveStaleShortRefreshAfterMessageFetchIsStalled`, `StaleRefreshDoesNotReintroduceLiveMessageOrPartRemovals`, `CatalogInvalidationRetiresSelectedRegionAcquisition`, and `SelectedRegionAcquisitionPreservesPartEventsForFetchedParents` passed.

The attempt-2 retained-boundary/harness group is exactly reconstructable as nine tests; there is no claimed tenth test:

- Core 1: `BodyFreeSessionSnapshotRoundTripsThroughJson`.
- Runtime 6: `ManagedBootstrapRejectsCompactProviderBodyOverRouteLimit`, `CompleteAggregateEnforcesByteCapForUnknownLengthStream`, `HttpStatusFailureDoesNotRetryTranscriptGet`, `NoReplyReturnedMessageSurvivesOverlappingStaleBaseline`, `ManagedRawGlobalEventDataFailsClosedWithoutPerSessionFallback`, and `StartupHealthServerDisposalCancelsHeldHeaderReadAndDrainsHandler`.
- Controls 2: `OversizeStreamingMarkdownKeepsExactTruncatedPlainFallbackWithoutStartingRenderer` and `TranscriptTodoWriteParsesOwnInputPayloadBeforeLiveFallbackAndShowsCollapsedList`.

## Decisions for Review

- **D1 — selected-sidecar compatibility authority:** For `BuiltInCurrentRid` transcript message-page and exact-message success responses, the repo-selected OpenCode sidecar is the size authority. OpenCodeAvalonia must accept every schema-valid complete message/parts response that that selected sidecar successfully emits; it must not impose its own 8 MiB, 80 MiB, decoded-code-unit, normalized-memory, token-count, property-count, or equivalent aggregate success-body ceiling on those operations.
- **D2 — ordinary pagination remains:** Preserve the current fixed 50-message ordinary-page request and opaque cursor exhaustion. Fifty is a transport batch, not a total-history or total-body cap. Do not replace it with one-message requests, byte-estimated retries, adaptive page sizing, truncation, or partial publication.
- **D3 — no new body protocol:** Do not add a large-part chunk route, interval protocol, streamed-part contract, second body store, upstream sidecar source change, or Avalonia-specific body representation. OpenCode TUI and Desktop consume complete JSON pages; OpenCodeAvalonia follows that precedent.
- **D4 — retain semantic and transport integrity:** Preserve exact-origin/no-redirect checks, success/content-type checks, strict UTF-8 and JSON parsing, duplicate-property rejection, typed message/part/session ownership and identity validation, page shape/count validation, cursor validation, cancellation, existing operation deadlines, stale-response fencing, retry policy, disposal, and no-partial-state publication. Removing OpenCodeAvalonia-authored size/complexity ceilings must not weaken these independent checks.
- **D5 — keep other bounded domains bounded:** This plan does not change metadata/catalog responses, child-task diagnostic/activity/aggregate acquisition, snapshots, error-detail bodies, provider/model/catalog routes, visible-context `noReply`, SSE event envelopes, Controls render/cache budgets, `ManagedWsl`, or the advanced host-supplied `ExternalEndpoint` trust boundary. Their limits have different owners and failure semantics and are not evidence for rejecting a `BuiltInCurrentRid` historical transcript success response.
- **D6 — exact acquisition predicate:** The parity path is selected only when `OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid` reads ordinary transcript pages or exact messages. A managed lease, selected provenance, or “non-external” test is not an equivalent predicate and must not widen `ManagedWsl` or `ExternalEndpoint` behavior.

## Blockers

- **None for implementation.**
- The original Windows portable-app session remains operator-controlled evidence and is not required to establish the source defect or complete WSL/Linux automated implementation proof.

## Human Decisions

- **None.** The user explicitly selected OpenCode size parity for the reported `BuiltInCurrentRid` page/exact-message failure, ordinary complete-page consumption, no OpenCodeAvalonia-only 8/80 MiB ceiling on those responses, and no new chunked/streamed large-part protocol.

## Outcome

A valid existing `BuiltInCurrentRid` session no longer fails startup, baseline refresh, compact-region recall, or exact replay/predecessor lookup merely because a complete OpenCode message response is larger, deeper, or more structurally populated than an OpenCodeAvalonia-authored transport profile permits. Runtime continues to publish only fully parsed, validated, ownership-consistent state.

## Review Lineage and Finding Dispositions

Comprehensive review `session-id-0015` covered current parent source/docs/tests and selected upstream source. It returned three P1 findings; all are admitted.

Targeted re-review `session-id-0014` verified F1–F3 resolved, found no remediation-caused P0/P1, and returned `targeted-verified`.

| Finding | Disposition | Plan repair |
| --- | --- | --- |
| `F1` — `noReply` conflicts with retained 80 MiB SSE envelope | accepted; subtract optional scope | Remove `noReply` from the page/exact-message repair. Its complete-part event is causally coupled to the HTTP mutation response and needs a separate event/HTTP strategy before any size-parity claim. |
| `F2` — acquisition boundary is inconsistent | accepted; direct repair | Bind every acceptance/proof statement to exact `BuiltInCurrentRid`; preserve `ManagedWsl` and `ExternalEndpoint`. |
| `F3` — proof covers bytes but not depth/complexity and docs use nonnumeric bounded wording | accepted; direct repair | Add independent schema-valid depth and token/property-node predicates; preserve bounded visible-context wording because `noReply` is now explicitly excluded. |

### Reduction Check

- **Patch the broad draft:** keeping `noReply` would force the plan into the independent global-event envelope and mutation/event race, materially broadening the reported startup/page defect.
- **Subtract optional machinery:** removing `noReply` preserves the stable user-selected baseline—`BuiltInCurrentRid` page/exact-message parity—without changing SSE, mutation outcome, or visible-context contracts.
- **Reimplement the whole mechanism:** a new body/event protocol or chunking design is explicitly rejected by the user and unnecessary for historical page/exact reads.

Selected direction: subtract `noReply` from current scope. This is a real causal reduction, not a deferred hidden fallback; visible-context size parity remains unclaimed.

QA attempt 2 did not trigger another Reduction Check. The product mechanism, state owner, lifecycle, synchronization, protocol, and focused falsifier remained unchanged; the direct correction changed only the exact-consumer test predicate/assertions and evidence ledger.

## Root Cause and Precedent

### Reported failure

The existing-session startup path requests:

```text
GET /session/{sessionID}/message?limit=50[&before=...]
```

At the selected parent baseline, `LoadMessagePageAsync(...)` entered `SendIdempotentGetCoreAsync(...)`, which hardcoded `Facts8M`. `ReadBoundedDocumentAsync(...)` then rejected `Content-Length` or streamed bytes above 8,388,608 before JSON or message semantics were evaluated. The exception aborted the mandatory transcript baseline and therefore `InitializeAsync(...)`.

### Why the current limit is not OpenCode parity

- The selected OpenCode V1 message and part schemas declare no application-level message or response byte maximum.
- Message and part data are persisted as JSON `TEXT` rows; the exact-message response combines one message with all of its parts, so SQLite's implementation limits do not define one logical OpenCode message-response contract.
- The sidecar message page hydrates complete parts and eagerly serializes the complete page.
- OpenCode TUI requests complete 100-message pages and materializes them.
- OpenCode Desktop uses the shared app, requests complete pages (80 initially and 200 for history/prefetch), and materializes them through the generated SDK's normal JSON response path.
- Neither client introduces a transcript response byte ceiling or a part-chunk protocol.

The selected parent baseline is `c18e80b6bb413d243e25c654f3646c847e16d386`; its selected upstream gitlink is `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`.

## Closed Acceptance

| ID | Requirement |
| --- | --- |
| `TS-PARITY-01` | A selected built-in sidecar ordinary message page larger than 8 MiB and larger than 80 MiB is read, parsed, validated, and installed without an OpenCodeAvalonia size/complexity-profile rejection. |
| `TS-PARITY-02` | A selected built-in exact-message response larger than the former profiles is accepted through every current exact-message consumer. |
| `TS-PARITY-03` | Schema-valid `BuiltInCurrentRid` page/exact responses exceeding each former depth and token/property-node threshold are accepted independently of the above-80-MiB string fixture. |
| `TS-PARITY-04` | Current-seam baseline, selected compact-region acquisition, predecessor-summary loading, revert-boundary lookup, and replay-source existence retain one coherent acquisition owner, stale-result fencing, and no partial publication. |
| `TS-PARITY-05` | Ordinary pages remain fixed at 50 messages with opaque continuation and no total page/history cap. |
| `TS-PARITY-06` | Malformed content type, invalid UTF-8/JSON, duplicate properties, contradictory ownership/identity, invalid page shape, invalid/repeated cursor, cancellation, timeout, redirect, and stale-generation responses still fail before state publication. |
| `TS-PARITY-07` | Metadata/catalog, child-task, snapshot, error-body, visible-context `noReply`, event-envelope, Controls rendering/cache, `ManagedWsl`, and `ExternalEndpoint` boundaries remain unchanged and retain their current tests. |
| `TS-PARITY-08` | No upstream source/gitlink/pin, public Core/control API, persistence schema, snapshot shape, visible UI, or body chunking/streaming protocol changes. |
| `TS-PARITY-09` | Current runtime/docs no longer describe 8 MiB or 80 MiB as a selected-sidecar transcript message-response compatibility limit. |

## Mechanism Map

| Stage | Current owner and behavior | Required result |
| --- | --- | --- |
| Persisted producer | Selected sidecar persists V1 message info and parts and serves complete `WithParts` pages/exact values. | Remains the sole transcript-body and size-compatibility authority. |
| Page producer | `LoadMessagePageAsync(...)` requests 50 ordinary messages and follows opaque `X-Next-Cursor`. | Keep request shape, count validation, cursor exhaustion, and repeated-cursor rejection. |
| Exact producer | Revert lookup, predecessor continuity, and replay-source verification request exact messages. | Use the same selected-sidecar complete-body compatibility semantics as ordinary pages. |
| Mutation sibling | Visible-context `noReply` append receives one complete returned message while the selected sidecar also emits complete message/part events. | Remains on its existing bounded HTTP/SSE mutation contract; no parity claim in this plan. |
| Transport | The baseline idempotent GET bypassed operation selection and hardcoded `Facts8M`. | Select behavior by typed operation plus exact `BuiltInCurrentRid` acquisition kind, not URL query, lease, provenance, or “non-external” heuristics; included page/exact success bodies must not enter bounded metadata/body profiles. |
| Parse/validate | The baseline reader buffered, applied profile byte/code-unit/memory/complexity/depth gates, parsed JSON, rejected duplicates, and then parsed typed messages. | Preserve complete-document validation and typed checks; remove only the selected-sidecar success-response limits that can reject schema-valid OpenCode message bodies. Do not publish while parsing. |
| Convergence/state | Baseline and selected-body coordinators merge HTTP facts with newer event facts under generation/revision/tombstone rules. | Preserve the existing coordinator and no-partial/stale-result rules without a retry, fallback, second reducer, or alternate body authority. |
| Consumer/outcome | Runtime publishes semantic transcript rows to `OpenCodeControl`; Controls applies existing render/cache fallback policies. | Startup and history acquisition succeed with the complete Runtime body. Controls realization policy is unchanged in this task. |

## Same-Mechanism Closure

### Included whole-message selected-sidecar consumers

- current-seam startup and catalog-invalidated baseline pages;
- selected compact-region ordinary pages;
- revert-boundary exact-message lookup;
- predecessor-summary exact-message lookup;
- replay-source existence exact-message lookup;
- any other current caller routed through the same transcript exact-message operation;

### Explicitly preserved neighboring domains

- Compaction catalog pages remain metadata-only and retain their bounded profile.
- Child-task activity and completed-task acquisition intentionally derive bounded feature-local summaries; they are not transcript body presentation and retain their 1/8 MiB aggregate contracts.
- Snapshot envelopes remain body-free and retain the 8 MiB serialized ceiling.
- Runtime/public error text remains bounded and redacted.
- Visible-context `noReply` retains its 80 MiB HTTP response ceiling and the coupled 80 MiB complete-part event envelope; this plan makes no size-parity claim for that mutation.
- Global/advanced SSE envelope limits remain a separate event-transport contract; this plan does not claim live-event payload size parity above that boundary.
- Controls Markdown/render/cache thresholds remain presentation resilience, not Runtime body acceptance; this plan makes no full-visual-rendering claim for extremely large individual text blocks.
- `ManagedWsl` and host-supplied `ExternalEndpoint` retain existing response defenses. This plan changes only exact `BuiltInCurrentRid` historical page/exact-message reads.

## Implementation Shape

The realization is intentionally revisable, but it must preserve these responsibilities:

1. Introduce an explicit operation/trust selection at whole-message GET call sites so exact `BuiltInCurrentRid` message pages and exact messages cannot accidentally inherit `Facts8M`, `LargeBody80M`, URL-shape, lease, or provenance heuristics.
2. Read and parse one complete selected-sidecar JSON document without an OpenCodeAvalonia-authored aggregate size/complexity profile. Use normal framework streaming/body APIs as an implementation detail; do not expose or add a chunked message/part product protocol.
3. Preserve response disposal, cancellation/deadline ownership, strict content/JSON validation, duplicate rejection, and complete typed validation before returning a document to convergence/application code.
4. Keep metadata, `noReply`, `ManagedWsl`, `ExternalEndpoint`, and other excluded operations on their existing bounded readers. Do not turn the generic bounded reader into an unbounded global path.
5. Remove profile branches only when current callers prove they have no independent owner; preserve the 80 MiB whole-message profile while excluded `noReply` or another current operation owns it.
6. Keep the current page size and coordinator. Do not solve this by reducing page size, retrying smaller, truncating, skipping one message, or falling back to a stale snapshot.

Likely evidence anchors—not locked file manifests—are:

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/`
- `docs/architecture/current-state.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `docs/reference/control-contract.md`
- `docs/reference/transcript-projection.md`
- `plans/README.md`

## Earliest Falsification Gate

Before broad lifecycle, documentation, or selected-artifact expansion, prove one representative exact-`BuiltInCurrentRid` ordinary message page whose valid complete JSON body is larger than 80 MiB can cross the new operation reader, parse to the exact expected message/part text length and ownership, and publish no partial state before completion. The test must fail if acquisition is switched to `ManagedWsl` or `ExternalEndpoint`.

This gate falsifies the core assumption if:

- any OpenCodeAvalonia byte/code-unit/normalized-memory/token/property/depth profile still rejects the valid body;
- the proposed reader requires a new sidecar protocol or truncation to finish;
- cancellation, timeout, malformed JSON, or owner mismatch can publish partial state; or
- the implementation can work only by weakening preserved metadata/external-endpoint defenses.

If falsified, stop and replan the selected-sidecar whole-message read mechanism. Do not raise another number, reduce page size, add retries, or introduce chunking as an automatic fallback.

## Proof Plan

### Focused deterministic proof

1. Reproduce the former failure with valid complete ordinary-page responses above 8 MiB and above 80 MiB, covering declared `Content-Length` and ordinary chunked/no-length delivery as currently supported.
2. Prove exact-message lookup with the same over-80-MiB compatibility predicate.
3. Independently prove schema-valid selected-sidecar bodies above the former token/property-node threshold and above the former depth threshold; keep these fixtures below unrelated size thresholds so each test identifies its own removed rejection.
4. Verify exact body content/length and message/part ownership after parse; do not merely assert that no exception was thrown.
5. Prove no state publication before the complete response validates, including cancellation and malformed/contradictory response cases.
6. Re-run existing current-seam, selected-region, predecessor-summary, replay-source, revert, cursor, retry, and lifecycle tests reached by the shared operations.
7. Prove metadata/catalog, child-task, snapshot, error-body, visible-context `noReply`, event-envelope, `ManagedWsl`, and `ExternalEndpoint` one-over boundaries remain rejected under their existing contracts. Selector tests must show over-limit acceptance only for exact `BuiltInCurrentRid` page/exact operations.

### Selected-artifact proof

- Through `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`, exercise the production selected current-RID sidecar with one persisted complete message response above the former 80 MiB boundary and verify attach/baseline or exact retrieval succeeds with exact content identity. Seed the provider-free message before the Runtime event subscription is active; this is route setup, not proof that `noReply` is size-unbounded.
- Source/fake-server proof is supplemental and cannot replace this selected-artifact checkpoint.
- No provider/LLM call is needed; the proof must be deterministic and must not judge model output.

### Broad validation

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `bash scripts/run-fast-tests.sh`
3. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
4. Run every failed test by exact name after repair, then rerun its owning broad route.
5. `git diff --check`, unresolved-conflict scan, targeted stale `Facts8M`/`LargeBody80M`/safe-route-limit wording scans, pin/gitlink equality, and final scope/secret review.

Product completion must not claim Windows UI, original-session, provider, full visual rendering of an over-80-MiB text block, unbounded `noReply`/SSE payloads, `ManagedWsl`, or `ExternalEndpoint` parity unless separately proven.

## Documentation Closure

Implementation must update current docs in the same unit:

- record selected-sidecar complete-message response parity and the absence of OpenCodeAvalonia-authored transcript success-body ceilings;
- distinguish 50-message cursor paging from a total/history size cap;
- record TUI/Desktop complete-page materialization as precedent without making their UI code product authority;
- retain the independent bounds listed under Same-Mechanism Closure;
- preserve and clarify existing nonnumeric “bounded” wording for visible-context append because that operation remains outside this parity scope;
- route this plan from `plans/README.md` and remove stale statements that imply 80 MiB is the supported selected-sidecar transcript maximum.

No new public API or durable decision record is expected unless implementation discovers that host-supplied endpoint behavior cannot remain isolated without changing a documented public contract.

## Expansion Options

Not current scope:

- removing or redesigning the 80 MiB global/advanced SSE envelope;
- changing visible-context `noReply`, `ManagedWsl`, or `ExternalEndpoint` transcript body limits;
- changing child-task aggregate limits;
- changing Controls' oversized Markdown/plain-fallback or cache behavior;
- measuring or publishing a synthetic numeric “OpenCode maximum”;
- adding message-part range/chunk/stream APIs;
- altering ordinary page size or introducing adaptive byte paging.

Promote one only through a new current requirement with its own producer-to-consumer proof.

## Flat Done Ledger

- [x] Read repository authority and current architecture/plan routing.
- [x] Allocated exclusive plan-artifact worktree `ai/transcript-size-parity` from current `origin/dev`.
- [x] Traced the reported exception from existing-session initialization through baseline paging to hardcoded `Facts8M`.
- [x] Audited selected-sidecar message persistence/page/exact response shapes and established that OpenCode declares no numeric message-response maximum.
- [x] Audited current OpenCode TUI/Desktop clients and confirmed complete-page materialization without a large-part chunk protocol or transcript byte ceiling.
- [x] Closed current page, exact-message, convergence, and preserved neighboring-domain scope.
- [x] Completed comprehensive review `session-id-0015` and admitted F1–F3.
- [x] Completed the Reduction Check and removed `noReply` rather than broadening into its coupled SSE mutation path.
- [x] Repaired exact acquisition scoping and independent depth/complexity proof predicates.
- [x] Completed targeted re-review `session-id-0014`; F1–F3 resolved with no new P0/P1.
- [x] Frozen Plan v1 as implementation-ready and planning-saturated.
- [x] Implementation: introduced selected-sidecar whole-message operation/trust selection without global unbounding.
- [x] Implementation: preserved complete validation, lifecycle fencing, and no-partial publication.
- [x] QA: closed independent property/container, fixed-50/cursor, historical ownership, strict cancellation, redirect, deadline, and retained-boundary proof gaps.
- [x] QA: reran focused, reached-sibling, selected current-RID artifact, build, canonical fast, and matching risk validation on the final tree.
- [x] QA: reconciled current docs, exact outcomes, acceptance dispositions, and final validation/handoff ledger.
- [x] QA: retained the two minimal deterministic test-harness repairs after exact and owning broad routes passed on the final tree.
- [x] QA: completed final scope, stale-wording, secret/private-data, gitlink, artifact, diff, staged, and commit preflight.
- [x] QA: created and verified the local task-branch handoff commit containing this plan.
- [x] QA attempt 1: preserved the canonical completion claim at `5bb1e25d6284d0bbaf03f9eed1789990675307e5` and the final-review disproof of missing exact-consumer over-80-MiB proof; counted generation-1 failure remains 1.
- [x] QA attempt 2: renamed the exact-consumer test, raised every revert/predecessor/replay exact body to `FormerLargeBodyLimitBytes + 4096`, and strengthened consumer identity/ownership/outcome/request-count assertions.
- [x] QA attempt 2: passed the renamed exact test first, the reconstructable 10-test focused matrix, and the explicit nine-test retained-boundary/harness group.
- [x] QA attempt 2: passed build, exact fast-failure reruns, owning canonical fast rerun, `RuntimeLifecycle`, and refreshed final-tree `RuntimeSidecar` proof while retaining initial failure history.
- [x] QA attempt 2: completed follow-up scope, stale-name, secret/private-data, gitlink, artifact, diff, staged, commit, ancestry, and clean-status verification.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed resource/decision | Why the agent cannot supply it | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- |
| Selected current-RID sidecar response proof | `TS-PARITY-01`–`04` | Repo-selected runnable artifact plus deterministic large persisted message | Supplied by the app-local `linux-x64` selected custom sidecar route | None; fake handlers remain supplemental | passed | No further action. |
| Original reported Windows portable session | User-observed regression confirmation | Operator-owned Windows-native app and existing local session/storage | WSL agents cannot invoke Windows interop or access/modify operator session data as task proof | None; deterministic selected-artifact regression proves the product mechanism, not that exact private session | not run; optional and not required | Operator may reopen the original pane after receiving a Windows build. |
| Extremely large Controls visual fidelity | Any claim that every accepted body fully renders rather than using existing fallback | Separate rendering/performance requirement and Windows visual evidence | Current scope changes Runtime acceptance, not Controls budgets/UI | Existing plain/render fallback remains; no broader claim | not applicable; explicitly out of scope | Promote only if full visual parity is requested. |
| `noReply`/SSE/managed/external size parity | Any claim beyond exact `BuiltInCurrentRid` historical page/exact responses | Separate mutation/event-envelope and excluded-acquisition security decision | Those boundaries have independent owners and `noReply` is causally coupled to complete-part SSE | Existing bounds remain; no hidden bypass | not applicable; explicitly out of scope | Promote through a separate plan if a concrete incident reaches one boundary. |

No bypass satisfies selected-artifact proof.

## Implementation Handoff

Plan v1 is complete through QA generation 1 attempt 2. Commit `5bb1e25d6284d0bbaf03f9eed1789990675307e5` remains the attempt-1 implementation/QA candidate; the follow-up local task-branch commit containing this plan is the durable attempt-2 repair handoff for the targeted test/ledger correction in retained worktree `/home/operator/source/repos/worktrees/transcript-size-parity` on `ai/transcript-size-parity`. No upstream source/gitlink changed, and no push, merge, publication, protected-root mutation, cleanup, Windows interop, provider call, or UI launch occurred. The separate custom-code-limit investigation remains a closed unpromoted evidence record and creates no follow-up obligation.
