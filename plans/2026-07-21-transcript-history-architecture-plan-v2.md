# Clean Candidate B Transcript History Plan — V2

Date: 2026-07-21

Phase: **Frozen Plan V2 — comprehensive re-review barrier**

Confidence: discovery-complete and comprehensively challenged once; all seven Plan V1 findings are consolidated here; not yet re-reviewed, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- **D1 — canonical architecture:** ordinary V1 messages/parts are the only body authority; synchronized events own the live tail; a persisted metadata-only region index owns compacted boundaries; Runtime owns all body/catalog convergence and residency; Controls owns visible demand and one virtualized timeline.
- **D2 — transactional projection:** one idempotent affected-neighborhood reconciler runs after synchronized message and part projector writes; direct CLI import finalizes the same index in its encompassing transaction.
- **D3 — physical versus semantic region facts:** descriptors store both exact physical row count and exact semantic body count. Runtime fetches the physical interval, applies one shared protocol-row classifier, validates the semantic body, and never renders compaction machinery.
- **D4 — complete Runtime authority:** every transcript-bearing event, read response, and visible-context `noReply` response enters one ticket/journal/tombstone/completion coordinator; response installation itself is journaled for older active tickets.
- **D5 — complete demand model:** Runtime owns coequal normal older-history and descriptor-expansion demands, exact exhaustion, cancellation, coalescing, lifecycle, and generalized presentation drain.
- **D6 — revert membership:** one coordinator-owned message/optional-part cutoff governs catalogs, pages, events, resident rows, work boundaries, actions, snapshots, and Controls; unrevert re-exposes persisted facts and cleanup tombstones deleted facts.
- **D7 — complete deletion:** delete whole-window/range/turn/index-lease machinery and the dedicated compaction-incident diagnostic subsystem; retain only independently justified generic transport/stream diagnostics.
- **D8 — no alternate correctness path:** no revision fence, retry, polling, idle gate, partial body, stale snapshot, startup scan, repair service, compatibility reader, or dedicated archive body endpoint.

## Blockers

- **None for Plan V2 review.**
- Implementation remains blocked until the comprehensive V2 review is clean or its accepted findings are remediated and independently verified in a later version.
- Runtime, exact-sidecar, generated-output, Avalonia realization, and Windows visual evidence remain later proof obligations.

Human decisions: none.

## Version Lineage and Review History

| Version | File | State |
| --- | --- | --- |
| V0 | `plans/2026-07-21-transcript-history-architecture-investigation.md` | preserved initial selected-direction plan |
| V1 | `plans/2026-07-21-transcript-history-architecture-plan-v1.md` | frozen first barrier; comprehensively reviewed |
| V2 | this file | consolidated remediation; frozen for comprehensive re-review |

V0, V1, and V2 are immutable review history. Any further remediation uses a new file.

The first attempted V1 reviewer returned incomplete/targeted receipts and was replaced. The completed comprehensive review is task `session-id-0100`.

## V1 Finding Dispositions

| Finding | Root mechanism | Disposition | V2 remediation |
| --- | --- | --- | --- |
| `P1-CB-01` | structural repartition versus protocol-row rejection | accepted; `direct-repair` | one physical/semantic row classifier, dual counts, precise adjacent repartition |
| `P1-CB-02` | missing normal older-history demand | accepted; `direct-repair` | coequal Runtime normal-history demand with viewport producer, exhaustion, coalescing, lifecycle/drain |
| `P1-CB-03` | undefined revert membership | accepted; `direct-repair` | one message/part cutoff across every producer and consumer |
| `P1-CB-04` | omitted transcript-bearing response/reverse ticket ordering | accepted; `direct-repair` | journal every transcript response install, including `noReply`; add multi-ticket order classes |
| `P1-CB-05` | dedicated compaction incident tracer omitted from deletion | accepted; `delete` | explicit sidecar/Core/Runtime/Controls/sample/tool/test/doc removal |
| `P1-CB-06` | schema lacked query-backed locality | accepted; `direct-repair` | marker-order and start-order indexes plus query-plan proof |
| `P1-CB-07` | inaccurate 80 MiB shorthand | accepted; `direct-repair` | operation-bound large profile with every effective threshold/breach proof |

No V1 finding requires Candidate A, a second body store, background repair, compatibility machinery, or a human product decision.

## Goal

Deliver the clean Candidate B implementation plan that:

1. preserves upstream message persistence and V1 cursor paging;
2. persists only compact-region metadata needed for O(affected-region) maintenance and restart discovery;
3. converges every supported normal-operation event/HTTP response exactly once through one Runtime owner;
4. exposes all ordinary and compacted history through demand-driven virtualized presentation;
5. preserves compaction rows, predecessor continuity, turns/`Working`, copy-only history, revert/unrevert, snapshots, focus, anchoring, and lifecycle drain;
6. deletes every obsolete failed mechanism and diagnostic created for it; and
7. proves the result through a complete deterministic semantic matrix and representative exact-sidecar gates before any product-completion claim.

## Scope and Operating Envelope

### Included

- selected custom sidecar schema/projectors/import/catalog/ordinary read transaction and route deletion;
- Core/Runtime/Controls contracts and implementation reach;
- Global Hub and advanced per-session SSE as mutually exclusive coequal event topologies feeding one reducer;
- visible-context `noReply`, snapshots, revert/unrevert/cleanup, fork/import/delete/update, current-tail and older-history demand;
- flat virtualized UI projection with current disclosure appearance and action policy;
- comprehensive deterministic normal-operation proof, exact-sidecar test gates, docs/generated/sample/handoff updates.

### Excluded

- implementation during this max-confidence run;
- durable disconnect/crash replay beyond transaction atomicity and current lifecycle;
- V2 messages/pagination, official/ambient sidecars, multi-RID first-RC, arbitrary negotiation, multi-writer databases, simultaneous event feeds, or multiple independent Runtime state owners;
- legacy schema/snapshot migration or dual readers;
- new icons/chrome/toolbar/nested scroll surfaces;
- LLM-judged tests.

### Supported assumptions

- one repo-selected current-RID sidecar and one Runtime state owner per session;
- one SQLite writer serialized through EventV2 or explicit import transactions;
- V1 `(time_created,id)` message cursor contract;
- repo-owned public APIs/schemas/snapshots are preview and unlocked;
- logical and part-level revert remain supported because the selected upstream protocol exposes both;
- one expanded compacted region per control remains the current reversible interaction, not a Runtime/global cap;
- generic transport/JSON/SSE safety remains independent of transcript acceptance.

## Closed Acceptance IDs

| ID | Requirement |
| --- | --- |
| **CB-ARCH-01** | Ordinary messages/parts are the only historical body store; no second transcript authority. |
| **CB-IDX-01** | Persisted compact-region metadata supports restart with no normal startup history scan. |
| **CB-IDX-02** | Completion/mutation work and queries stay proportional to the affected neighborhood, not previous compaction count. |
| **CB-IDX-03** | Every supported writer transactionally maintains the index. |
| **CB-CLASS-01** | One physical/semantic classifier gives exact transport counts, body counts, protocol suppression, and structural repartition. |
| **CB-PAGE-01** | Generated end cursor plus start/physical/semantic counts retrieves exactly one region. |
| **CB-PAGE-02** | Ordinary page/get returns one coherent message-plus-parts database cut. |
| **CB-HIST-01** | Normal non-compacted and current-tail history remains demand-loadable through exhaustion without a fixed total cap. |
| **CB-SYNC-01** | Every transcript-bearing event and response converges with no loss, duplication, resurrection, or stale overwrite. |
| **CB-SYNC-02** | Valid nonresident-owner events never fault Runtime or invent bodies. |
| **CB-REV-01** | Revert/unrevert/cleanup membership is consistent across every transcript surface. |
| **CB-CMP-01** | Manual, automatic, repeated compaction and immediate later prompts preserve all regions and live tail. |
| **CB-UI-01** | One chronological compacted row per completed region; predecessor exactly once; canonical copy-only history. |
| **CB-UI-02** | Normal, compacted, expanded, and scalable `Working` rows share one virtualized surface. |
| **CB-LIFE-01** | Every demand/read/render owner drains and every retired response is rejected across all lifecycle transitions. |
| **CB-SNAP-01** | Body-free snapshots restore through the same coordinator with no preliminary window. |
| **CB-DIAG-01** | Dedicated compaction-incident diagnostics are deleted while independent generic diagnostics remain. |
| **CB-NEG-01** | No old route/revision/retry/idle/polling/stale/limit/static-owner/compatibility path remains. |
| **CB-LIMIT-01** | Every retained transport/presentation limit has exact ownership, units, breach semantics, and proof. |
| **CB-PROOF-01** | Complete semantic matrix and exact selected-sidecar representative cases pass before acceptance. |

## Mechanism 1 — Transactional Compact-Region Projection

### Schema

Replace old transcript-window/index state with one `compaction_region` table:

- `session_id`;
- `marker_id` — stable identity and end-exclusive marker;
- `marker_time_created`;
- `start_message_id`;
- `start_time_created`;
- `physical_row_count` — every persisted row in `[start,marker)` needed for transport validation;
- `semantic_message_count` — presentational ordinary body rows after canonical protocol classification;
- `summary_message_id`;
- `summary_preview`.

Keys/indexes:

1. primary key `(session_id, marker_id)` for direct identity;
2. ordered index `(session_id, marker_time_created, marker_id)` for catalog paging and predecessor/successor traversal;
3. ordered index `(session_id, start_time_created, start_message_id)` for containing/adjacent neighborhood lookup;
4. no additional index without implementation SQL establishing a required query.

Do not persist transcript bodies, parts, ordinal, predecessor links, cursor bytes, source/window/archive revision, tail-start metadata, replay lists, body byte/part/text totals, staging/status/lease/rebuild fields, or repair cursors.

### Query locality contract

The implementation plan must enumerate each reconciler/catalog query and its matching index:

- direct marker lookup → primary key;
- chronological catalog page and previous/next marker → marker-order index;
- candidate containing interval/start neighborhood → start-order plus marker-order predicates;
- session cascade → session key prefix.

Schema tests use deterministic query-plan inspection to reject full table scans, temporary global sorts, or work proportional to all previous descriptors for normal append/repair.

### Completion and projectors

A descriptor exists only when the persisted local neighborhood contains:

1. one user compaction marker;
2. one non-error assistant summary child with `summary=true`;
3. terminal finish/completion information; and
4. nonempty persisted summary text.

Run one idempotent affected-neighborhood reconciler after both `MessageUpdated` and `PartUpdated` projector writes. Removal projectors preserve the pre-delete ordering/ownership facts needed to reconcile after removal. EventV2 replay invokes the same projector logic. `session.compacted` remains a later notification, not durable authority.

CLI import is the only supported direct body-table writer. Both new- and existing-session import execute body insertion, complete session-local catalog derivation, and commit in one immediate transaction. Explicit import-time session scanning is allowed; it is not normal startup repair.

### Canonical physical/semantic classifier

One classifier is owned by the sidecar contract and mirrored by Runtime validation. It recognizes from raw message/part facts:

- ordinary user/assistant body rows;
- compaction-marker user rows;
- completed summary children;
- compaction replay prompts;
- synthetic continuation prompts; and
- operational assistant rows owned by those protocol prompts.

Rules:

- transport traverses and counts every physical row between start and marker;
- semantic body/count excludes recognized marker/summary/replay/continuation machinery;
- ordinary user/assistant content is never suppressed merely because a descriptor changed;
- contradictory or unknown protocol relationships fail the affected descriptor/body acquisition and publish nothing;
- the same classifier drives projector counts, Runtime acquisition, turn derivation, tests, and current protocol docs.

### Structural mutation and repartition

- Body-only updates leave boundaries/counts unchanged unless they change classifier or summary-preview facts.
- Interior insertion/removal updates physical and semantic counts for the containing region.
- Start removal advances start to the next surviving physical row and reclassifies.
- Marker/summary invalidation removes that descriptor.
- If a surviving successor exists, it inherits the earliest removed start and recalculated physical/semantic counts; known stranded protocol rows remain transport facts but not semantic body.
- Multiple adjacent invalidations propagate the earliest removed start to the nearest surviving successor.
- If no successor exists, surviving facts become normal current-tail history; no synthetic descriptor or guessed summary is invented.
- Restoring valid completion facts recreates a descriptor through normal reconciliation.
- Predecessor summary is always derived from the previous currently visible valid catalog row, not persisted.
- Session deletion cascades rows.

Normal append remains O(new region). Bounded mutation repair touches only containing/adjacent rows and source messages in that neighborhood.

## Mechanism 2 — Catalog and Ordinary Message APIs

### Catalog

Expose one cursor-paged catalog route:

- query newest-first by marker `(time_created,id)`;
- return each page chronologically;
- use catalog-specific opaque `Link` and `X-Next-Cursor` continuation;
- return no more than L1 rows per page and impose no total descriptor cap.

Descriptor fields:

- `markerID`;
- `startMessageID`;
- server-generated ordinary V1 `endBeforeCursor`;
- `physicalRowCount`;
- `semanticMessageCount`;
- `summaryMessageID`;
- `summaryPreview`.

Runtime never constructs, decodes, or persists cursor bytes.

### Ordinary bodies

- Lock to V1 strict end-exclusive `(time_created,id)` paging.
- Wrap page and message-by-ID message-plus-parts hydration in one SQLite read transaction.
- Bind all transcript-bearing page/get/noReply operations explicitly to the reviewed operation transport profile; never select profile by query-string accident.
- Use exact message GET for predecessor summary and nonresident revert-cutoff resolution.
- Delete `/transcript_window`, `/compacted_range`, and `/turns`.

### Region acquisition

1. Start at descriptor `endBeforeCursor`.
2. Fetch L2 one-message physical pages until exactly `physicalRowCount` unique rows are collected.
3. Prepend chronological chunks; enforce cursor/header agreement and reject cycles.
4. Require final first identity `startMessageID`, no marker inclusion, and no duplicate/count mismatch/early exhaustion.
5. Run the canonical classifier; require exactly `semanticMessageCount` body rows.
6. Publish no region until complete physical and semantic validation succeeds.
7. Derive work boundaries over semantic rows.
8. For region N>0, fetch previous visible row’s `summaryMessageID`; validate identity, assistant role, summary flag, parent marker, and text; insert once outside both counts.

Failure is explicit and publishes no partial/stale state. Collapse/re-expand is a new operator action, not automatic retry.

## Mechanism 3 — One Runtime Transcript Coordinator

### State ownership

One coordinator owns:

- session/attachment generation;
- application ordinal;
- canonical ordered resident message/part state;
- message/part tombstones;
- monotonic completed-part identities;
- orphan normalized operations for valid nonresident owners;
- optimistic/terminal overlays;
- active revert cutoff and visibility generation;
- catalog descriptors and descriptor generations;
- normal-history state/cursor/exhaustion;
- region demand/cache/lease state;
- active read/response tickets; and
- a journal retained only to the oldest active ticket.

Exactly one event topology is active per session—Global Hub or advanced per-session SSE. They feed the same reducer; they are not simultaneous feeds, fallback, failover, or replay paths.

### Universal ticket and install protocol

Every transcript-bearing result registers a ticket, including:

- initial/current page;
- catalog page;
- older normal page;
- region body page;
- predecessor/cutoff exact GET;
- snapshot baseline reads; and
- visible-context `noReply` message-with-parts response.

Protocol:

1. under the application lane capture session/visibility/descriptor/demand generations and current application ordinal;
2. perform HTTP outside the lane while events and other response installs continue through the same owner;
3. re-enter the lane and reject retired ownership;
4. merge the candidate against all journal operations newer than the ticket:
   - tombstones win;
   - newer whole values win;
   - event/response-only identities remain;
   - untouched candidate identities may install;
   - orphan operations apply when their owner becomes available;
   - optimistic aliases settle once;
   - final whole part replaces accumulated text;
   - completed parts never reopen and ignore earlier/later stale deltas;
5. validate read-specific boundaries/membership;
6. install as a new application-ordinal journal operation so every older active ticket observes it;
7. prune journal entries only after no active ticket can reference them;
8. publish `Changed` only after authoritative install.

This handles event/event, event/response, and response/response ordering through one algorithm. There is no separate replay merge.

### Baseline

- Subscribe first and create baseline tickets through the universal protocol.
- Load catalog and current ordinary history.
- If catalog rows exist, load backward through the latest visible marker and complete leading turn seam.
- If no row exists, load the newest complete turn.
- Older history remains available through normal-history demand below.
- Snapshot import uses this same baseline exactly once.

### Normal older-history demand

Normal demand is coequal with descriptor expansion:

- Controls emits demand when the first chronological installed normal row becomes the upper realized/visible boundary; no pixel threshold, timer, polling, or cursor logic lives in Controls.
- Demand identity is `(sessionGeneration, visibilityGeneration, oldestInstalledOrderedKey)`.
- Runtime coalesces duplicate demand for that identity to one ticket.
- Runtime starts from the retained server continuation cursor and pages until the preceding opening prompt is reached or storage exhausts.
- Publication atomically prepends validated rows and exposes exact `HasMore`/exhausted state.
- Successful prepend changes the oldest key, permitting a distinct later demand.
- A failed identity latches against automatic re-request; a later distinct operator edge action can request again. No background retry occurs.
- Anchor/bottom-follow state is preserved across prepend.
- Hide/detach/reset/switch/import/shutdown/disposal cancel and drain the demand and reject late publication.
- Multiple controls over one Runtime may share/coalesce the same underlying page state without process-static Controls coordination.

### Region demand

- Controls requests one descriptor-scoped demand/lease.
- Runtime owns all page/predecessor transport, validation, cache, ref-count, cancellation, and publication generation.
- Descriptor change/removal or visibility-cutoff crossing invalidates only affected demand/cache.
- Unrelated live-tail events do not invalidate stable expanded history.
- Current one-expanded-region-per-control behavior remains Controls-owned; Runtime has no global count cap.

### Revert-aware membership

The coordinator stores the active cutoff as message identity, optional part identity, and resolved ordered key.

- Resolve a nonresident cutoff through the same transactional exact-message ticket path.
- Message-level revert excludes the target message and every later message.
- Part-level revert retains only target-message parts before the selected part and excludes selected/following parts plus later messages, matching cleanup semantics.
- Apply the cutoff before publication to catalog descriptors, ordinary pages, resident membership, event/response installs, region bodies, predecessor lookup, turn boundaries, actions, optimistic/terminal overlays, snapshots, and Controls rows.
- Hidden canonical facts may continue converging but cannot publish while beyond the cutoff.
- A descriptor is visible only when its marker and completed summary both precede the cutoff and its semantic body does not contradict the cutoff.
- Revert change advances visibility generation and invalidates only crossing state.
- Unrevert clears the cutoff and re-exposes still-persisted facts through the same coordinator.
- Physical cleanup removals establish tombstones before cutoff clearing, preventing resurrection.

### Nonresident operations and lifecycle

- A valid event for a nonresident owner records only the normalized orphan/tombstone/invalidation needed by active tickets/catalog state; it never invents a body or faults Runtime solely for nonresidency.
- Session switch/reset/import/disposal advance generation, cancel active tickets/demands, await owned drain, and reject retired responses/notifications.
- Observer coalescing remains only after authoritative state install.

## Mechanism 4 — Turn and Work Projection

- Preserve raw role, parent, finish, terminal error, summary, compaction, replay/continuation, and text facts until Runtime classification completes.
- Derive `OpenCodeTranscriptWorkBoundary` from complete semantic resident segments.
- A leading mid-turn fragment remains ordinary rows until normal-history demand reaches its opening prompt.
- Complete regions derive boundaries after full physical/semantic validation.
- The canonical protocol classifier suppresses machinery before turn derivation.
- Sidecar catalog carries no duplicated turn facts; `/turns` is deleted.

## Mechanism 5 — Controls Timeline, Demand, and Drain

### Flat virtualized rows

One typed stable-key sequence contains normal messages, provisional compaction rows, completed descriptor rows, predecessor rows, expanded historical rows, and scalable `Working` children.

- Marker identity is the provisional→completed stable key.
- Completed promotion occurs in place without duplicate or top-pinned row.
- Use one top-level `ItemsRepeater` with virtualizing vertical `StackLayout`.
- Remove nested archive/large `Working` `ItemsControl`s.
- Create render state on realization and retire it on element clearing.

### Controls ownership

- Controls owns visible normal-history and descriptor demand signals, one expanded descriptor, row projection, focus, anchor, loading/failure presentation, and render retirement.
- Controls never owns sidecar cursors, HTTP, catalog mutation, body cache, process-static source ownership, or numeric memory reservation.
- Historical origin is semantic metadata; historical rows allow whole-message Copy only.
- Collapse removes rows immediately and releases demand.
- Expanding B releases A before B publishes.

### Awaitable drain

Retain a clean public `DrainTranscriptPresentationAsync`-style contract because the controlled Zellij host awaits detachment/reparenting safety.

Drain:

1. invalidates control attachment generation;
2. releases normal-history and region demands;
3. awaits Runtime retrieval rejection/release;
4. retires all realized render state; and
5. returns only when no old response/render owner can publish.

Update the controlled host directly; do not retain the archive-named API as an alias.

## Mechanism 6 — Body-Free Snapshot Schema

- Advance preview schema directly; reject old versions with no migration reader.
- Serialize no body, cursor, demand, descriptor revision, route state, or expansion state.
- Bind source identity to session ID, workspace, and exact persisted creation time.
- Import validates identity, advances generation, installs revert visibility, subscribes first, runs one universal catalog/current-history baseline, and publishes after overlapping operations converge.

## UI Affordance Precedent Brief

### Precedent and local constraints

- OpenCode Desktop uses a flat keyed virtualized timeline.
- Avalonia `ItemsRepeater` plus virtualizing `StackLayout` is the fitting local framework pattern; nested `ItemsControl` is not.
- Preserve the existing compact summary Button, `Compacted - <preview>`, `+`/`-`, density, resources, pointer and Enter/Space activation, automation semantics, focus, scroll anchor, and one-open behavior.
- Runtime owns transport/residency; host shell remains host-owned.

### Recommendation

- Keep current visible disclosure unchanged.
- Flatten all scalable child rows into the top-level sequence.
- On removal/recycling, return focus to the owning descriptor before clearing focused historical content.
- Use state-accurate automation name/help text and semantic copy-only action policy.

### Rejected

- new chevrons/icons/emoji/Unicode metaphors, archive toolbar, nested cards, second scroll viewer, separate history list, or progressive partial-region display.

### Required later validation

- light/dark, hover/focus/disabled/loading, narrow width, long preview, keyboard, automation, bounded realization, clearing, anchor/focus, collapse/drain, and manual Windows visual review.
- Status: **not run**.

## Adopted Limits and Alternate Paths

### L1 — Catalog transport

- **Decision:** 100 descriptors per response.
- **Boundary:** 0–100 one page; 101+ continues by catalog cursor; no total cap/truncation/rejection.
- **Owner:** sidecar/Runtime transport.
- **Proof:** 0/1/99/100/101, several pages, equal times, append/delete overlap, no duplicate/skip.

### L2 — Historical body transport and exact large-body profile

- **Decision:** one message per page/get operation, explicitly bound by operation type to the existing large-body profile.
- **Effective bounds:**
  - wire bytes: `83,886,080` (`80 * 1024 * 1024`);
  - decoded UTF-16 code units: `80,000,000`;
  - normalized-memory expression: `wireBytes + 2 × codeUnits <= 201,326,592` (`192 * 1024 * 1024`);
  - JSON depth: `64`;
  - JSON token count: `4,000,000`;
  - object/array/property complexity count: `1,500,000`.
- **Boundary/breach:** crossing any one bound fails the affected response once, publishes no partial state, and causes no retry/fallback; aggregate region size has no byte/count cap and continues one message at a time.
- **Owner:** Runtime transport/profile/parser.
- **Proof:** below/at/above every bound, combined memory boundary, query-bearing page/GET/noReply profile selection, accepted >8 MiB message, aggregate >80 MiB region, no retry.

### L3 — Summary preview

- **Decision:** 512 UTF-16 code units of normalized display metadata.
- **Boundary:** through 512 preserved; above stores 509 plus `...`; exact body never truncated/rejected.
- **Proof:** 511/512/513 and exact summary GET.

### L4 — Expanded descriptor presentation

- **Decision:** one expanded descriptor per control; no Runtime/process-wide cap.
- **Boundary:** expanding B releases A before B publication; other controls/sessions remain independent.
- **Proof:** sibling expansion and no cross-control coordination.

### Coequal paths and defaults

- Global Hub and per-session SSE are mutually exclusive coequal transports into one reducer.
- Normal older-history demand and descriptor demand are coequal user-visible history paths with one Runtime owner.
- Collapse/re-expand or a distinct later top-edge action is a new operator action, not automatic retry.
- Clean prerelease replacement, one writer/owner/current RID, explicit affected-path failure, and no guessed continuity are defaults.
- No revision/range/polling/stale/partial/compatibility alternate path exists.

## Comprehensive Normal-Operation Proof Model

### Oracle and gates

The deterministic oracle contains persisted physical rows, semantic classifier output, catalog descriptors, revert cutoff, accepted event/response operations, Runtime state/tombstones/completions/orphans/optimistic aliases, active tickets/demands, and Controls row keys.

Gate independently:

1. durable commit;
2. subscriber acceptance;
3. reducer application;
4. HTTP query start;
5. message query completion;
6. part query completion;
7. response delivery;
8. response installation/journal append; and
9. Controls projection.

No sleep, idle state, polling, retry, provider prose, or eventual assertion proves order.

### Equivalence classes

Retain V1 EC-01–EC-18 and add:

| ID | Required class |
| --- | --- |
| **EC-19** | visible-context `noReply` response before/inside/after message, part, delta, removal, and completion events |
| **EC-20** | two and three active transcript tickets complete in every material order; earlier ticket observes later response installs through journal |
| **EC-21** | normal older-history demand: top-edge coalescing, turn seam, exhaustion, failure latch, distinct later action, anchor, lifecycle |
| **EC-22** | message and part revert cutoffs before/during/after page, event, catalog, region, predecessor, snapshot, and cleanup |
| **EC-23** | summary/marker/adjacent invalidation with stranded protocol rows; exact physical/semantic counts and ordinary-content preservation |
| **EC-24** | large-body operation profile selection and every L2 below/at/above breach with no retry/partial publication |
| **EC-25** | catalog query-plan/locality proof across 0/1/many/equal-time and large prior descriptor history |
| **EC-26** | dedicated incident diagnostics absent while generic stream diagnostics remain functional |

Cross every semantically valid read/response family, event/mutation class, relative position, ownership form, active event topology, visibility cutoff state, and ticket completion order. A coverage-manifest test fails on every unclassified supported tuple; invalid tuples require reasons.

### Exact selected-sidecar test seams

In explicit test mode only, add one-shot acknowledged gates before commit, after commit/before event publication, after message query, after part query, and after catalog query/before response. Add internal C# gates at event acceptance/reduction, response install/journal append, and Controls projection. No test gate exists as a production capability or introduces timeout/retry behavior.

Representative exact cases:

1. committed but queued mutation versus page install;
2. compaction then immediate prompt;
3. regions 1–3 and predecessor exactly once;
4. structural/revert mutation during expansion;
5. `noReply` response/event overlap;
6. reverse ticket completion;
7. normal-history top-edge demand through exhaustion; and
8. reset/switch during retrieval.

## Complete Deletion Inventory

### Sidecar old transcript machinery

- transcript-window state/manifest/staging/maintenance/admission/status/cursor/triggers/limits/“too large” schema;
- `core/src/session/transcript-window.ts`;
- `opencode/src/session/transcript-index.ts`, `transcript-window.ts`, and transcript-only maintenance;
- full-tail projector touch/refresh, prompt index reconciliation, `session.transcript.reconciled`;
- `/transcript_window`, `/compacted_range`, `/turns`, route groups/handlers/schemas/generated SDK;
- DB transcript-index command, import `index_required`, revisions, continuity/replay body lists, old tests.

### Dedicated compaction-incident diagnostics

Delete, while retaining independent generic stream diagnostics:

- sidecar `diagnostic/compaction` recorder, filesystem writes, old-event correlation, summarize/status/window hooks;
- diagnostic route schema/group/handler and generated surface if produced;
- compaction-specific summarize header/correlation;
- Core diagnostics-root configuration used only by this tracer;
- Runtime `OpenCodeRuntimeSession.CompactionDiagnostics`, `OpenCodeCompactionIncidentRecorder`, route transport profile entry, event hooks;
- Controls incident sync/projection records;
- Zellij configuration;
- LiveSmoke incident polling/evidence path;
- dedicated tests and current docs.

Historical incident plans remain unchanged. Generic stream/transport diagnostics retain their independent tests.

### Core/Runtime/Controls/sample

- old window/status/count/range/reference DTOs and interface;
- `OpenCodeRuntimeSession.Windowing.cs`, window load/retry/parser/revision/stale publication;
- materialization triggers, replacement merge, pending/idle/busy/content heuristics, current rejected idle candidate;
- range recall, `/turns`, snapshot preliminary window/source generation/double hydration, direct transcript installs outside coordinator;
- Controls static archive owners/semaphores/CTS/reservations/range/revision/retry/derived budgets;
- duplicate standalone/inline identities, top-pinned synthetic ordering, nested nonvirtualized body lists, ancestry-only actions;
- archive-named public drain and controlled caller, replaced directly by generalized presentation drain.

Retain unrelated generic transport/SSE/JSON safety, child-task limits, observer coalescing, optimistic/terminal overlays, canonical renderers/actions, and generic diagnostics.

### Tests/docs/generated

- delete tests asserting old routes/status/retry/idle/revision/limits/fallback/incident tracer;
- rewrite incident semantics against the universal coordinator;
- regenerate APIs and assert stale symbols absent;
- update current-state, transcript projection, control contract, repo map if paths move, smoke/test playbooks, and provenance;
- preserve historical plans.

## Dependency-Safe Implementation Sequence

1. Add deterministic sidecar/C# test gates and failing source/coordinator matrix classes.
2. Replace sidecar schema with compact-region table and explicit indexes.
3. Implement classifier, projector reconciliation, import transaction, read transactions, catalog API, and sidecar tests.
4. Introduce clean Core descriptor/history-demand/presentation-drain/snapshot contracts; update controlled fakes/callers directly.
5. Implement universal Runtime coordinator, all transcript-bearing response journaling, normal and descriptor demand, revert membership, turn derivation, snapshots, and both event topologies.
6. Implement flat virtualized Controls timeline, semantic history actions, focus/anchor, demand/drain lifecycle, and update Zellij caller.
7. Run one coherent deletion pass across all listed sidecar/Core/Runtime/Controls/sample/tool/test/doc/generated surfaces.
8. Run focused/upstream/build/fast/slow/exact-artifact/source-stale checks and operator-owned Windows visual/lifecycle validation.
9. Create clean upstream and parent local handoff commits; do not publish/integrate without separate authorization.

## Validation Routes

Later write owner must run:

- focused upstream catalog/projector/import/page/get/classifier/revert/query-plan tests;
- focused Runtime/Controls EC and UI/lifecycle tests;
- solution build;
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`;
- every matching sidecar/rendering/scroll slow risk through `bash scripts/run-slow-tests-with-sidecar.sh`;
- exact selected current-RID sidecar gates/cases with provenance;
- stale-symbol/generated API/docs agreement checks;
- operator-owned Windows SampleHost visual/focus/lifecycle proof.

Validation status: **not run — planning only**.

## Coverage Register

| Obligation | V1 baseline | V2 delta | V2 review state |
| --- | --- | --- | --- |
| architecture/body authority | covered, no finding | unchanged | pending re-review |
| index projection/writers | covered | classifier, dual counts, indexes, locality proof | pending re-review |
| page/get/cursor | covered | physical/semantic validation and exact profile binding | pending re-review |
| normal older history | finding `P1-CB-02` | full coequal demand/lifecycle | pending re-review |
| all response/event ordering | finding `P1-CB-04` | noReply + response journal + reverse tickets | pending re-review |
| revert membership | finding `P1-CB-03` | full message/part cutoff | pending re-review |
| structural invalidation | finding `P1-CB-01` | classifier and adjacent repartition | pending re-review |
| UI virtualization/actions | covered | normal demand producer and generalized drain adjacency | pending re-review |
| snapshot lifecycle | covered with coordinator adjacency | revert + universal response protocol | pending re-review |
| deletion reach | finding `P1-CB-05` | explicit incident tracer removal | pending re-review |
| limits | finding `P1-CB-07` | exact effective L2 profile | pending re-review |
| proof model | covered but findings required additions | EC-19–EC-26 and exact cases | pending re-review |
| implementation/runtime/manual evidence | later proof only | routes unchanged | not applicable to planning review |

## Expansion Options

- **Progressive partial region display:** excluded; promote only by measured unacceptable atomic expansion latency or explicit UX requirement.
- **Faster body batching/streaming:** excluded under L2; promote with performance evidence and a byte-bounded/streaming primary protocol, never retry-to-smaller-page fallback.
- **Multiple simultaneous expanded regions:** excluded under current single-open control interaction; Runtime design must not preclude future promotion.
- **Legacy migration:** excluded under preview clean break; promote only at an explicit release boundary.
- **V2 messages/pagination:** excluded by V1 lock; requires separate cursor/deletion/convergence proof.
- **Durable disconnect replay:** excluded from normal-operation scope; promote only as a current requirement.
- **Empty successful terminal summary:** excluded under current nonempty completion predicate; promote only with exact supported evidence.

## Done and Review Ledger

- [x] Preserve V0.
- [x] Complete discovery and freeze V1.
- [x] Complete comprehensive V1 coverage.
- [x] Accept and consolidate `P1-CB-01` through `P1-CB-07`.
- [x] Freeze V2 in a new file.
- [ ] Run comprehensive V2 re-review because catalog contract, Runtime ownership/lifecycle, and proof routes materially changed.
- [ ] If findings remain, remediate in a new version and perform the applicable verification barrier.
- [ ] Reach planning saturation.
- [ ] Implement only after a later explicit prompt.

## Manual Blocker and Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Comprehensive V2 re-review | pending | blocks planning saturation/implementation handoff | none |
| Build/runtime/exact-sidecar evidence | not run | no product correctness claim | later implementation only |
| Avalonia/Windows visual proof | not run/operator-owned | visible acceptance unproved | no WSL substitution |
| Existing uncommitted idle candidate | preserved rejected evidence | must not be staged/extended | later deletion/replacement |

## Next Action

Run one read-only XHigh `PLAN-REVIEW / COMPREHENSIVE` against this exact V2 file. The named material invalidation is the addition of normal-history demand, revert-wide membership, physical/semantic descriptor contract, response-install journal ownership, query-backed schema, incident-diagnostic deletion, and expanded proof routes. Do not modify V0–V2 and do not implement.
