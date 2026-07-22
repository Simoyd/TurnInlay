# Clean Candidate B Transcript History Plan — V1

Date: 2026-07-21

Phase: **Frozen Plan V1 — comprehensive review barrier**

Confidence: discovery-complete, not yet comprehensively reviewed, not planning-saturated, and not implementation-authorized.

## Decisions for Review

- **D1 — selected architecture:** upstream ordinary messages remain the sole body store; the event stream owns the mutable live tail; a persisted metadata-only compact-region index supplies discovery; Runtime owns page/event convergence and residency; Controls owns projection and visible demand.
- **D2 — no second transcript authority:** delete `transcript_window`, `compacted_range`, `/turns`, whole-window/source/archive revisions, stale-window states, retries, idle/busy settlement, polling, and fallback paths.
- **D3 — transactional index:** reconcile the compact-region index inside synchronized message/part projector transactions; make direct CLI import finalize the same index inside its own encompassing transaction.
- **D4 — ordinary reads:** generate the end-exclusive ordinary V1 message cursor server-side; make ordinary page and message-by-ID body hydration one SQLite read transaction.
- **D5 — one convergence protocol:** use one Runtime ticket/journal/tombstone/completion coordinator for every page/body read and both event topologies; do not combine identity merging with a separate replay algorithm.
- **D6 — presentation:** flatten normal, compacted, predecessor, expanded-history, and scalable `Working` rows into one virtualized timeline while preserving the current visible `Compacted - <preview>` disclosure and `+`/`-` grammar.
- **D7 — clean prerelease break:** no legacy database migration, old snapshot reader, compatibility alias, dual route, or feature flag.

## Blockers

- **None for Plan V1 review.**
- Implementation remains blocked until the comprehensive review, consolidated remediation, and required verification barrier complete.
- Runtime, exact-sidecar, Avalonia realization, and Windows visual evidence are later proof obligations and are not planning evidence.

Human decisions: none.

## Version Lineage

- **V0 input, preserved unchanged:** `plans/2026-07-21-transcript-history-architecture-investigation.md`
- **V1:** this file; first frozen implementation-plan barrier after unversioned max-confidence discovery.
- Every later reviewed/remediated version must use a new file. V0 and V1 remain immutable review history.

## Goal

Replace the repeatedly refreshed custom transcript-window replica with the smallest coherent Candidate B model:

1. normal upstream `MessageTable`/`PartTable` rows and ordinary V1 message routes are the only historical body authority;
2. synchronized events directly own live message, part, delta, removal, compaction, and revert presentation state after hydration;
3. the custom sidecar persists only compact-region metadata needed to find old regions without rescanning history;
4. Runtime uses generated ordinary cursors and exact counts to retrieve history;
5. every normal-operation HTTP/event overlap converges deterministically without revision fencing, timing, retries, stale fallback, or whole-window replacement;
6. Controls render one chronological virtualized timeline and never own sidecar transport or process-global archive coordination; and
7. every superseded failed mechanism is deleted across source, contracts, schemas, generated APIs, tests, samples, and current docs.

## Scope

### Included

- custom sidecar schema, EventV2 projectors, import path, catalog API, ordinary message page/get coherence, and old route deletion;
- Core contracts, Runtime hydration/reduction/residency/snapshot lifecycle, both current event topologies, and obsolete path deletion;
- Controls projection, virtualized expanded history, copy-only action semantics, focus/accessibility, and deterministic drain;
- deterministic normal-operation synchronization tests and exact selected-sidecar representative overlap proof;
- current controlled docs, generated SDK/API surfaces, DebugHost/SampleHost callers, upstream and parent local handoff.

### Excluded

- product implementation during this max-confidence run;
- disconnect/crash replay protocols beyond transaction atomicity and current lifecycle preservation;
- official/ambient sidecars, V2 message storage/pagination, arbitrary sidecar negotiation, multi-RID first-RC claims, multi-writer databases, or multiple independent Runtime owners;
- legacy database/snapshot compatibility and migration;
- new visible chrome, iconography, archive toolbar, nested scroll surfaces, or a different disclosure metaphor;
- LLM-judged tests.

## Authority and Evidence Inventory

### Authority

1. Current user outcome: clean Candidate B, comprehensive normal-operation desynchronization proof, no unnecessary limits/fallbacks, complete deletion of failed machinery, planning only.
2. Repository `AGENTS.md`: custom-sidecar-only current-RID first-RC, preview API clean-break posture, exact-sidecar runtime proof, WSL/Windows boundary, upstream-plus-parent handoff.
3. V0 and incident handoffs: established whole-window replacement failure and current behavior inventory.
4. Current production source and controlled callers/tests/docs.
5. Current official OpenCode source for external cursor/page/client precedent.

### Discovery coverage

| Lane | Task ID | Covered obligation |
| --- | --- | --- |
| Sidecar index/cursor/writers | `session-id-0106` | Event transaction, completion predicate, imports, cursor, read coherence, deletion reach |
| Runtime convergence/lifecycle | `session-id-0105` | both event topologies, hydration coordinator, snapshots, limits, Runtime/Controls adjacency |
| Controls contract/lifecycle | `session-id-0104` | binding UI behavior, turn facts, demand ownership, virtualization, public contract deletion |
| Synchronization proof | `session-id-0103` | finite semantic matrix, harness gates, exact-artifact route, obsolete test map |
| Latest upstream | `session-id-0102` | v1.18.4/dev cursor, page, compaction, TUI/Desktop, API gaps |
| Complete deletion reach | `session-id-0101` | old mechanisms, limits/fallbacks, callers, snapshots, generated APIs, docs |

### External identities

- selected custom source: package `1.16.2`, local selected gitlink source retained by the assigned worktree;
- authoritative release inspected: OpenCode `v1.18.4`, release commit `49c69c5ed3ccf706b61b3febb43c8aaff7f8325e`, published 2026-07-20;
- current `dev` inspected during discovery: `c9db6e9a1fe181fad2259689ef4ad9a5e89fbd5b`;
- current upstream retains V1 `(time,id)` cursor paging, page-plus-event TUI/Desktop ownership, no official transcript window, and no official compact-region catalog.

### Evidence limits

- no build, test, package generation, exact sidecar, UI launch, or Windows validation ran;
- Candidate B implementation does not exist;
- sensitive runtime configuration, logs, credentials, and personal data were not inspected;
- planning can select proof routes but cannot claim runtime correctness.

## Closed Acceptance IDs

| ID | Requirement |
| --- | --- |
| **CB-ARCH-01** | Ordinary messages are the only historical body authority; no duplicate archive body store or transcript-window replica remains. |
| **CB-IDX-01** | A persisted metadata index discovers every completed region after restart without a normal startup history scan. |
| **CB-IDX-02** | Normal compaction touches only the new/affected region neighborhood, never every previous compaction. |
| **CB-IDX-03** | Every supported writer leaves body rows and index rows transactionally coherent. |
| **CB-PAGE-01** | A server-generated end-exclusive V1 cursor plus exact start/count retrieves precisely `[start,marker)`. |
| **CB-PAGE-02** | Ordinary page/get responses represent one coherent message-plus-parts database cut. |
| **CB-SYNC-01** | No supported normal-operation overlap loses, duplicates, resurrects, or stale-overwrites message/part/delta/removal/optimistic facts. |
| **CB-SYNC-02** | A valid event for a nonresident owner never faults Runtime. |
| **CB-CMP-01** | Manual, automatic, repeated compaction and immediate later prompt activity preserve every region and the live tail. |
| **CB-UI-01** | One stable chronological compacted row per completed region; predecessor summary exactly once; canonical copy-only historical rendering. |
| **CB-UI-02** | Normal and expanded history share one virtualizing surface; fixed archive budgets are unnecessary. |
| **CB-LIFE-01** | Collapse, detach, feature loss, reset, session switch, snapshot import, shutdown, and disposal reject every retired response and drain ownership. |
| **CB-SNAP-01** | Snapshots stay body-free and restore through the same page/catalog coordinator without a preliminary window install. |
| **CB-NEG-01** | No old window/range/turn route, revision, retry, idle gate, polling loop, stale fallback, process-static archive owner, or obsolete acceptance cap remains. |
| **CB-PROOF-01** | The complete semantic synchronization matrix passes deterministically, then representative classes pass against the exact selected sidecar. |

## Supported and Provisional Operating Assumptions

| Assumption | Status | Consequence/proof |
| --- | --- | --- |
| One repo-selected custom sidecar and one active Runtime owner per session | current repo authority | no multi-owner protocol planned |
| One SQLite writer serialized through EventV2/import transactions | source-proven for current writers | writer sibling tests required |
| V1 message API remains selected | source-proven at local, v1.18.4, and inspected dev | V2 is an expansion option |
| Preview schemas/APIs/snapshots are not compatibility-locked | repo authority | clean direct replacement |
| Correctly functioning normal HTTP/SSE operation is the target matrix | explicit user scope | disconnect/crash proof does not substitute |
| Current single-open-region-per-control presentation remains | current source/docs/tests; reversible default | Runtime receives no global/numeric residency cap |
| Current transcript messages up to the existing independent 80 MiB response envelope remain accepted | current behavior | one-message body batches preserve it |
| Catalogs are metadata-small but not given a total descriptor cap | current product evidence plus no-cap requirement | cursor-page catalog transport |

## Discovery Findings and V1 Dispositions

### F1 — Existing whole-window replacement has no deterministic event cut

- **Class:** admitted P1 current defect.
- **Path:** queued synchronized message/part events overlap a separate whole-window read; the merge removes an event prerequisite; the later event faults Runtime and Controls lose the row.
- **Disposition:** `accepted`; route `delete`.
- **V1 repair:** remove the complete replacement mechanism and every dependent revision/retry/stale path.

### F2 — V0 did not name a replay-safe transactional catalog completion seam

- **Class:** current proof gap.
- **Path:** live compaction writes parts before terminal summary info; fork writes message info before parts; import bypasses projectors; `session.compacted` is later and unsynchronized.
- **Disposition:** `accepted`; route `direct-repair`.
- **V1 repair:** idempotent region reconciliation after both synchronized message and part projections; explicit import transaction/finalization; no correctness dependence on `session.compacted`.
- **Rejected candidate:** a new durable `region-recorded` event. Existing replayed projectors provide the same authority with less protocol surface.

### F3 — Ordinary page/get hydration is currently split across database cuts

- **Class:** current proof gap.
- **Path:** message rows are selected, then parts are selected in another statement while normal writes can commit.
- **Disposition:** `accepted`; route `direct-repair`.
- **V1 repair:** wrap each ordinary page and exact-message hydration in one SQLite read transaction.

### F4 — V0 treated identity preservation and plain buffer/replay as interchangeable

- **Class:** current proof gap.
- **Path:** candidate pages may include or exclude persisted completion while queued ephemeral deltas/full updates remain unapplied.
- **Disposition:** `accepted`; route `minimum-complexity`.
- **V1 repair:** one ticketed identity/tombstone/orphan/delta-completion coordinator, defined below; no second replay algorithm.

### F5 — Current normalized messages omit a raw fact used by turn classification

- **Class:** current proof gap.
- **Path:** upstream turn classification uses terminal error/finish/summary facts; page seams can begin mid-turn.
- **Disposition:** `accepted`; route `direct-repair`.
- **V1 repair:** derive boundaries in Runtime from raw ordinary messages before dropping terminal/error facts; never guess across an unresolved leading seam.

### F6 — Current Controls structure cannot virtualize expanded history

- **Class:** current proof gap.
- **Path:** outer `ItemsRepeater` uses `NonVirtualizingStackLayout`; archive/`Working` bodies are nested `ItemsControl`s.
- **Disposition:** `accepted`; route `direct-repair`.
- **V1 repair:** one flat typed row sequence and one virtualizing `StackLayout`.

### F7 — Moving transport from Controls needs an explicit demand/drain contract

- **Class:** current proof gap.
- **Path:** delayed page completion overlaps collapse/detach/reset/switch/disposal.
- **Disposition:** `accepted`; route `direct-repair`.
- **V1 repair:** Runtime-owned region demand/lease keyed by session generation and descriptor value; Controls owns only visible demand and render rows.

## Mechanism 1 — Persisted Compact-Region Index

### Schema

Replace the current transcript-window/index tables with one `compaction_region` table keyed by `(session_id, marker_id)`:

- `session_id` with cascade deletion;
- `marker_id` — stable region identity and end-exclusive marker;
- `marker_time_created` — immutable cursor/order component;
- `start_message_id` — inclusive first body message;
- `start_time_created` — immutable neighborhood/order component;
- `message_count` — exact ordinary rows in `[start,marker)`;
- `summary_message_id` — exact completed assistant summary child;
- `summary_preview` — normalized display-only preview.

Do not persist bodies, parts, ordinals, predecessor links, opaque cursor bytes, source/window/archive revisions, tail-start identity, replay/continuation lists, part/text/byte totals, staging state, status, leases, or repair cursors.

The predecessor for region N is derived from ordered catalog row N−1. Persisting it would create unnecessary suffix updates.

### Completion predicate

A row exists only when the local persisted neighborhood contains:

1. one user compaction marker;
2. one non-error assistant child with `summary=true`;
3. terminal finish/completion information; and
4. nonempty persisted summary text.

Run one idempotent reconciler after both `MessageUpdated` and `PartUpdated` projector writes, because live compaction and fork materialize those facts in opposite orders. Removal projectors run the same affected-neighborhood repair after preserving the pre-delete ordering facts they need.

`session.compacted` remains only a post-commit notification. It is not the durable completion fact.

### Region derivation and locality

- Reuse the current source-message selection semantics already encoded by the custom transcript scanner.
- A normal completed compaction derives only the new region from the previous completed marker neighborhood through the new marker.
- Normal append is O(new region), not O(total history) or O(previous regions).
- Body-only part updates leave boundaries/counts unchanged.
- Summary text changes update only that row’s preview.
- Interior insertion/removal updates only the containing row’s count/start as required.
- Marker/summary invalidation deletes that descriptor and boundedly repartitions its surviving body with the immediately adjacent successor/current tail; never guess a predecessor summary.
- Session deletion cascades rows.

### Supported writer table

| Writer | Required index behavior |
| --- | --- |
| Normal prompt/processor/compaction/summary/tools | synchronized projectors run affected-neighborhood reconciliation |
| Manual/automatic/repeated compaction | append one row when the completion predicate first becomes true; replay/continuation remain outside `[start,marker)` |
| Fork | message-before-parts clone sequence naturally publishes only after complete facts coexist |
| EventV2 replay | replayed message/part projectors reconstruct the same rows idempotently |
| HTTP update/delete | synchronized projectors update/remove affected rows |
| Logical revert | keep persisted rows; filter catalog visibility at the active revert cutoff so unrevert re-exposes them |
| Revert cleanup | physical removal projectors repair affected rows incrementally |
| CLI import | new- and existing-session imports use one immediate transaction, insert bodies, derive the imported session catalog, then commit |
| Session deletion | foreign-key cascade |
| Arbitrary raw operator SQL | unsupported trusted-operator mutation; no background repair architecture |

Import may scan the session being explicitly imported. That is import work, not normal startup repair or a fallback.

### Restart and compatibility

- Candidate B databases restart by reading `compaction_region`; no history scan or rebuild occurs.
- Existing databases using the rejected transcript-window schema are not migrated.
- Schema replacement is direct; old schemas/tables/routes are removed.
- If release authority later requires legacy preservation, it receives a separate release-boundary plan.

## Mechanism 2 — Catalog and Ordinary Body APIs

### Catalog API

Expose one cursor-paged catalog route. Catalog pages query marker `(time_created,id)` newest-first and return each page in chronological order, with catalog-specific opaque `Link`/`X-Next-Cursor` continuation.

Each descriptor returns:

- `markerID`;
- `startMessageID`;
- server-generated ordinary V1 `endBeforeCursor` encoded from marker `(time_created,id)`;
- exact `messageCount`;
- `summaryMessageID`; and
- `summaryPreview`.

The Runtime never constructs, decodes, or persists either cursor type. Catalog pagination has no total descriptor cap.

### Ordinary page and exact-message reads

- Lock Candidate B to V1 strict end-exclusive `(time_created,id)` cursor semantics.
- Wrap message-row and part-row hydration for both `MessageV2.page` and `MessageV2.get` in one SQLite read transaction.
- Use ordinary message-by-ID retrieval for predecessor summaries.
- Delete `/transcript_window`, `/compacted_range`, and `/turns`.

### Region acquisition

For descriptor R:

1. start at `endBeforeCursor`;
2. request ordinary backward pages until exactly `messageCount` unique messages are collected;
3. prepend each chronological chunk because chunks arrive newest-region-first;
4. require final first identity `startMessageID`;
5. reject early exhaustion, marker inclusion, duplicate identity, count overrun, cursor disagreement/cycle, or protocol-only rows;
6. publish no body until the complete region validates;
7. derive work boundaries over that complete region; and
8. for N>0, fetch row N−1’s `summaryMessageID`, validate assistant/summary/parent marker/text, and insert it exactly once outside N’s count/body.

Failure is explicit for the affected user-requested expansion. There is no automatic retry, partial newest-first body, alternate endpoint, stale fallback, or guessed continuity. Collapse/re-expand is a new operator action, not a defect fallback.

## Mechanism 3 — Runtime Page/Event Convergence

### One owner

One per-session transcript coordinator owns:

- session/attachment generation;
- monotonically increasing local application ordinal;
- canonical resident message/part maps and ordered membership;
- message and part tombstones;
- completed text/reasoning part identities;
- orphan operations for valid nonresident owners;
- Runtime-owned optimistic and terminal overlays;
- catalog descriptors and descriptor-local generations;
- current/older page residency;
- region demand records and validated body caches; and
- read tickets plus an operation journal retained only to the oldest active ticket.

Global Hub and advanced per-session SSE are coequal event producers into this one reducer. Neither has separate transcript semantics.

### Read ticket protocol

1. Under the application lane, capture session generation, descriptor generation where applicable, and current application ordinal; register a ticket.
2. Perform the HTTP read outside the lane while accepted events continue reducing and journaling.
3. Re-enter the lane; reject a retired session/demand/descriptor before touching state.
4. Merge by identity:
   - post-ticket tombstones win;
   - post-ticket whole values win;
   - event-only identities remain;
   - untouched response identities may install;
   - orphan operations apply only when their owner becomes available;
   - optimistic aliases settle exactly once.
5. Apply delta/completion rules:
   - a final whole part replaces accumulated text exactly;
   - once a part is known complete, an earlier/incomplete update cannot reopen it;
   - deltas for a completed identity are ignored;
   - candidate persisted completion plus queued earlier deltas cannot duplicate text;
   - the raw page/parser must preserve the completion/terminal fact needed for this decision.
6. Validate page or region boundaries after the merge.
7. Install authoritative state, close the ticket, prune journal entries no active ticket needs, then publish `Changed`.

There is one reducer and one install protocol. “Buffer/replay” is not a second algorithm.

### Initial baseline

- Subscribe before creating the baseline ticket.
- Hydrate the catalog and recent/current-tail ordinary messages through the same ticket protocol.
- If compacted regions exist, load backward through the latest marker plus the complete leading turn seam.
- If none exist, load the newest complete turn and let viewport/history demand acquire older pages.
- Never run a preliminary transcript-window install.

### Catalog changes

- Completion-causing synchronized summary/message/part events, marker/summary updates, and removals are the correctness triggers.
- Run catalog reconciliation on the application lane using the catalog cursor protocol.
- Diff by marker identity; increment only changed/deleted descriptor generations.
- Cancel affected reads/leases; retain unrelated expansions and live-tail state.
- Later ordinary events remain ordered through the same lane.

### Nonresident events

A valid event whose owner is not resident records the minimum normalized orphan/tombstone/invalidation operation needed by active tickets/catalog regions. It never invents a body and never faults Runtime solely because the owner is nonresident.

### Lifecycle

- Collapse releases the corresponding demand.
- Feature loss/hide/detach invalidates Controls attachment publication immediately and releases demand through Runtime.
- Reset/session switch/snapshot import/disposal advance generation and await owned demand/page drain before rebinding or disposal.
- No retired HTTP response or observer notification may install into a newer owner.
- Existing observer coalescing may remain because authoritative state installs before notification.

## Mechanism 4 — Work/Turn Projection

- Delete the exhaustive `/turns` route and parser.
- Preserve raw role, parent, finish, summary, terminal error, compaction, replay/continuation, and text facts from ordinary responses until Runtime classifies turns.
- Derive `OpenCodeTranscriptWorkBoundary` over each complete resident segment.
- A leading mid-turn page fragment stays as ordinary source rows until the opening prompt is loaded; never guess a boundary.
- Continue ordinary backward demand until a requested seam reaches its opening prompt. This has no product count cap.
- Complete compacted regions derive boundaries after exact full acquisition.
- Controls keep consuming normalized boundaries; sidecar descriptors carry no duplicated turn facts.

## Mechanism 5 — Controls Projection and Residency

### Flat row model

Use one typed, stable-key transcript sequence containing:

- normal live/current/history message rows;
- provisional compaction rows;
- completed compact-region descriptor rows;
- region-qualified predecessor-summary rows;
- expanded historical message rows; and
- scalable `Working` children.

Marker identity is the provisional→completed stable row key. A provisional row promotes in place when its descriptor appears; it does not duplicate or jump to an arbitrary top block.

Use one top-level `ItemsRepeater` with virtualizing vertical `StackLayout`. Remove nested archive and scalable `Working` `ItemsControl`s. Create render state on realization and retire it on element clearing.

### Demand contract

- Replace `IOpenCodeTranscriptWindowSession` with a clean history-capable Runtime contract.
- Controls request a descriptor-scoped Runtime demand/lease and render only complete validated state.
- Controls dispose/release on collapse, sibling expansion, descriptor replacement/removal, feature loss, hide/detach, reset, session switch, shutdown, or disposal.
- Runtime ref-counts same-region body ownership; no process-static cross-control owner or reservation exists.
- Preserve current one-expanded-region-per-control accordion behavior. Runtime does not encode this as a global or numeric cache cap.
- Rename the public host drain to a presentation-semantic drain only if a public awaitable handoff remains necessary; update the controlled Zellij caller directly.

### Historical actions

Historical origin is explicit row metadata, not inferred from visual ancestry. Historical messages allow whole-message Copy only and suppress fork, revert, file/link open/copy, child navigation, block-level copy, reasoning copy, and tool-field actions.

## Mechanism 6 — Body-Free Snapshots

- Advance the preview snapshot schema directly; do not retain old readers.
- Remove transcript window, archive bodies, route state, revision, and source-generation fields.
- Bind source identity to session ID, workspace identity, and exact persisted session creation time.
- Import verifies that identity, advances session generation, subscribes first, runs one coordinator catalog/page baseline, applies overlapping events through the same ticket protocol, then publishes once.
- Expanded bodies and leases remain volatile and are never serialized.

## UI Affordance Precedent Brief

### External precedent

- Current OpenCode Desktop uses a flat keyed virtualized timeline and page/event-owned history rather than a second archive body store.
- Avalonia guidance/source supports `ItemsRepeater` with virtualizing `StackLayout`; nested `ItemsControl` does not provide the required virtualization.
- WAI-ARIA disclosure precedent requires a focusable button, exposed state, and Enter/Space activation.

### Local constraints and siblings

- Preserve the existing compact summary Button, one-line preview, transcript margins/resources, `+`/`-` disclosure grammar, pointer behavior, Enter/Space handlers, automation semantics, scroll-anchor behavior, and single-open control-local interaction.
- Sibling reasoning, `Working`, generated-context, and tool disclosures use the same dense Button grammar.
- Runtime owns transport/residency; Controls cannot regain cursor/catalog logic.
- Host shell and pane layout remain host-owned.

### Recommendation

- Keep the visible `Compacted - <summary preview>` row and existing disclosure slot unchanged.
- Flatten expanded rows into the same top-level virtualized sequence.
- Keep focus on the descriptor while rows insert/remove; if focused historical content is removed, return focus to its descriptor before clearing.
- Use state-accurate automation name/help text and preserve copy-only semantics.

### Rejected

- new chevrons, archive icons, emoji/Unicode glyphs, toolbar/history chrome, nested cards, second scroll viewer, or changed disclosure placement;
- a separate nested archive renderer or list;
- progressive partial region display in V1.

### Validation status

- Theme, hover/focus/disabled/loading, narrow width, long preview, automation, keyboard, realized-row count, scroll anchoring, and manual visual review: **not run**; required after implementation.

## Adopted Limits, Alternate Paths, Defaults, and Blockers

### L1 — Catalog transport batch

- **Decision:** planned; request up to 100 descriptors per catalog response.
- **Units/boundary:** 0–100 rows return one page; 101+ continue through catalog cursors; no total descriptor cap, truncation, rejection, or degraded catalog.
- **Ownership:** sidecar/Runtime transport.
- **Rationale:** reuses existing local pagination scale while descriptor rows remain metadata-only; value is reversible without schema change.
- **Proof:** 0, 1, 99, 100, 101, equal timestamps, and several pages with no duplicate/skip.

### L2 — Body transport batch and response envelope

- **Decision:** planned; request one message per ordinary historical-body page and use the existing independent 80 MiB large-body response profile.
- **Units/boundary:** one message per response; region totals have no byte/count cap and continue through cursors; a single message above the pre-existing 80 MiB supported envelope fails explicitly.
- **Ownership:** Runtime transport.
- **Rationale:** preserves every body accepted by the old 80 MiB route without adding byte-estimation metadata, retry-to-smaller-page fallback, or aggregate-region cap.
- **Proof:** 8–80 MiB single message, multi-message region exceeding 80 MiB in aggregate, and exact multi-page ordering.

### L3 — Summary preview

- **Decision:** planned; preserve the current 512 UTF-16-code-unit normalized display preview.
- **Boundary:** through 512 units preserves normalized preview; above it stores 509 plus `...`; authoritative summary body is never truncated or rejected.
- **Ownership:** sidecar catalog display metadata.
- **Proof:** 511/512/513 plus exact summary GET.

### L4 — Expanded-region presentation

- **Decision:** planned; one expanded region per control, matching current behavior.
- **Boundary:** expanding B releases A before B publishes; other controls/sessions are independent; Runtime has no global count cap.
- **Ownership:** Controls interaction.
- **Proof:** sibling expansion lifecycle and no cross-control coordination.

### Alternate/coequal paths

- Global Hub and advanced per-session SSE are coequal supported event transports feeding one reducer.
- Collapse/re-expand is an explicit user action, not automatic retry or fallback.
- There is no revision-fenced, range-endpoint, polling, stale, partial-body, or whole-window alternate path.

### Safe defaults

- clean prerelease schema/API/snapshot replacement;
- one writer/one Runtime owner/current-RID selected sidecar;
- affected protocol inconsistency fails visibly and publishes no partial state;
- no automatic repair, retry, timeout abandonment, or guessed continuity.

## Comprehensive Normal-Operation Synchronization Proof

### Test model

Maintain a deterministic oracle containing persisted ordered messages, parts, catalog descriptors, accepted normalized operations, Runtime residency/tombstones/completions/optimistic aliases, descriptor generations, and Controls row keys.

Every test records:

- lost expected identities/segments;
- unexpected or resurrected identities;
- duplicate message/part/row keys;
- exact delta token sequence;
- exact order;
- exact descriptor/invalidation set; and
- retired-owner publications.

Unique value/segment tokens prevent equal text from hiding duplication or loss.

### Explicit harness gates

Independently gate:

1. durable event commit;
2. subscriber queue acceptance;
3. Runtime reducer entry/completion;
4. HTTP query start;
5. message-row query completion;
6. part-row query completion;
7. response delivery;
8. candidate installation; and
9. Controls projection application.

No sleep, idle state, polling, retry, provider prose, or eventual assertion establishes ordering.

### Semantic equivalence classes

| ID | Forced ordering/outcome |
| --- | --- |
| **EC-01** | mutation committed/applied before read; response merge is idempotent |
| **EC-02** | mutation included by read but event queued/unapplied; later event cannot duplicate |
| **EC-03** | read excludes mutation while event is accepted/unapplied; event wins |
| **EC-04** | event applied before stale candidate install; touched value/tombstone survives |
| **EC-05** | read cut precedes commit; event arrives after candidate install and converges directly |
| **EC-06** | event occurs after install; normal direct reduction only |
| **EC-07** | writer attempts commit between message and part queries; transactional read remains one cut |
| **EC-08** | read at every start/delta/final-full boundary; exact final text, no reopen/duplication/drop |
| **EC-09** | HTTP/event confirmation overlaps optimistic row; settles exactly once |
| **EC-10** | event targets valid nonresident owner; no Runtime fault or invented body |
| **EC-11** | recent page and catalog straddle compaction completion; descriptor appears once |
| **EC-12** | completion-triggered catalog read overlaps queued later prompt activity; live tail survives |
| **EC-13** | summary/marker/revert/delete mutation during expansion; only affected demand invalidates |
| **EC-14** | structural mutation between body pages; acquisition cancels with no partial publication |
| **EC-15** | unrelated live-tail event during historical expansion; both remain valid |
| **EC-16** | owner retires before/after query, response, install, or Controls projection; no late publication |
| **EC-17** | body-free snapshot import across EC-02–EC-06; one baseline and no old owner publication |
| **EC-18** | manual region 1, automatic/continuation region 2, manual region 3, immediate prompt; all regions/tail exact |

Cross every semantically valid read family, mutation class, relative cut, resident/response-only/event-only/nonresident owner form, and both event topologies. A coverage-manifest test fails when a supported tuple is unclassified or uncovered. Invalid tuples are listed with reasons rather than silently skipped.

### Required source/unit/integration proof

#### Sidecar

- projector transaction rollback commits neither body/event nor catalog mutation;
- completion in message-last and parts-last order;
- manual/automatic/repeated compaction, fork, replay, import, revert/unrevert/cleanup, explicit mutation, and session cascade;
- no row before completion; restart reads populated index without scan;
- cursor/count/start/equal-time semantics;
- transactional page/get message-plus-parts read;
- catalog pagination and no old tables/routes.

#### Runtime

- all EC classes under both event topologies;
- one- and multi-page exact region loads and predecessor GET;
- page-seam turn/error/tool/summary classification;
- valid nonresident event handling;
- demand/reference lifecycle, snapshot import, session switch/reset/disposal;
- request ledger proves zero old route/retry/poll/fallback calls.

#### Controls

- one marker-keyed provisional→completed row without movement/duplication;
- regions 1–3, predecessor exactly once, copy-only actions;
- viewport-bounded realization for normal, expanded, and `Working` rows;
- element clearing retires render state;
- focus/anchor/keyboard/automation/narrow-width/theme behavior;
- every demand release and no late reappearance.

### Exact selected-sidecar test seams

Add opt-in one-shot test controls available only in explicit selected-sidecar test mode at:

- before durable commit;
- after commit/before subscriber publication;
- after message-row query;
- after part-row query; and
- after catalog query/before response delivery.

Add internal no-op-by-default C# hooks at event acceptance, reducer application, candidate install, and Controls projection. Gates acknowledge entry and require explicit release; they contain no product retry/timeout/fallback behavior and are unavailable outside test mode.

Representative exact-artifact cases:

1. committed but queued mutation before page install;
2. compaction completion immediately followed by prompt activity;
3. regions 1–3 with ordinary-page expansion and predecessor continuity;
4. historical mutation during expansion; and
5. reset/session switch during in-flight retrieval.

Every case proves artifact/gitlink provenance, real route/event payloads, final Runtime/Controls oracle equality, and absence of old routes.

## Complete Deletion Inventory

### Sidecar

- old transcript-window state, manifest, staging, maintenance/admission, indexing status/cursor, write-blocking trigger, limit, and “too large” schema;
- `core/src/session/transcript-window.ts`;
- `opencode/src/session/transcript-index.ts` and `transcript-window.ts`;
- `SessionMaintenance` machinery used only by transcript indexing;
- projector full-tail touch/refresh and prompt post-run index reconciliation;
- `session.transcript.reconciled`;
- `/transcript_window`, `/compacted_range`, `/turns`, old route groups/schemas/handlers/generated SDK types;
- old DB transcript-index command and import `index_required` path;
- dedicated range/window/source/archive revisions, continuity/replay body lists, and old tests.

### Core and Runtime

- `OpenCodeTranscriptWindow`, status/count/range DTOs, range references, and `IOpenCodeTranscriptWindowSession`;
- `OpenCodeRuntimeSession.Windowing.cs`;
- window load/retry/parsing, `_liveTranscriptRevision` replacement uses, window freshness/stale publication;
- `QueueTranscriptWindowMaterialization`, `MergeRefreshedSnapshotWithLiveState`, pending settlement, descriptor-presence, busy/idle, and local-overlap heuristics;
- current uncommitted idle-barrier candidate;
- range recall transport/parser/revision validation;
- `/turns` loader/parser;
- snapshot preliminary window install/source-generation requirement/double hydration;
- child/session repair paths outside the one coordinator;
- old route diagnostics and mechanism-specific limits/fallback results.

Retain unrelated generic transport/SSE/JSON safety, child-task-specific limits/schedulers, event loops, observer coalescing, optimistic/terminal overlays, and host action routes.

### Controls and samples

- process-static archive owners/coordinators, semaphores, CTS scope, 384 MiB reservation, range call, revision validation, old public archive drain;
- stale-window descriptor suppression, standalone/inline duplicate identities, Unix-epoch prepending;
- nested archive/large `Working` `ItemsControl`s and nonvirtualizing outer layout;
- range DTO validation, retry/fallback state, derived message/part/node/byte budgets;
- visual-ancestry-only history action policy;
- old Zellij explicit archive drain caller, replaced directly if a generalized presentation drain remains.

Retain visible compaction disclosure, canonical renderers, copy path, focus/anchor behavior, and awaited render retirement.

### Tests/docs/generated artifacts

- delete tests asserting old window status/retry/idle/revision/range/limit/fallback behavior;
- rewrite incident regressions against the coordinator invariant;
- retain ordinary pagination and body-free snapshot semantics after contract replacement;
- update generated API surfaces, current-state, transcript projection, control contract, repo map if paths change, test-selection risk mapping, and sidecar provenance;
- preserve historical plans unchanged.

## Dependency-Safe Implementation Plan

1. **Sidecar schema/projector foundation**
   - replace old migration/schema with `compaction_region`;
   - implement reconciler and import transaction;
   - make page/get reads transactional;
   - add catalog API and focused tests.
2. **Core contracts**
   - introduce clean descriptor/history-demand/snapshot schema;
   - update all controlled fake sessions/callers directly; no aliases.
3. **Runtime coordinator**
   - establish deterministic test hooks and failing semantic matrix first;
   - implement ticket/journal/tombstone/completion reducer;
   - switch baseline, catalog, older pages, region demand, turn derivation, snapshots, and both event topologies.
4. **Controls projection**
   - establish UI precedent requirements in implementation packet;
   - flatten row model and virtualize;
   - move expansion transport to Runtime demand/lease;
   - preserve interaction/actions/focus/drain.
5. **Coherent deletion pass**
   - remove every old sidecar/Core/Runtime/Controls/sample/generated/test/doc surface in this inventory;
   - do not leave a dual-authority intermediate candidate as final state.
6. **Validation and docs**
   - focused tests, upstream tests, solution build, fast suite, matching slow risks, exact selected-sidecar cases, source stale-symbol scans, docs updates;
   - operator-owned Windows visual/lifecycle proof;
   - clean upstream and parent local commits, no publication without later authorization.

## Validation and Handoff Routes

Later write owner, from the retained task worktree:

- run focused upstream catalog/page/projector/import tests;
- run focused Candidate B Runtime and Controls tests;
- build the solution;
- run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`;
- run every matching slow risk group through `bash scripts/run-slow-tests-with-sidecar.sh`;
- run exact current-RID sidecar overlap/provenance proof;
- run transcript rendering/scroll risk groups when the flat virtualized projection changes those mechanisms;
- record Windows-native SampleHost visual/focus/lifecycle validation as operator-owned;
- inspect complete upstream and parent diffs/history before local handoff commits;
- do not push/integrate until explicitly authorized.

Validation status for V1: **not run — planning only**.

## Parent Coverage Register

| Obligation | Authority | Coverage | Result |
| --- | --- | --- | --- |
| Persistence/cursor/compaction | user + current source | covered | mechanisms 1–2; F2/F3 dispositioned |
| All current writers | current supported callers | covered | writer table and tests specified |
| Runtime both topologies | current product | covered | mechanism 3; F4 dispositioned |
| Turn/predecessor facts | current UI contract | covered | mechanisms 2/4; F5 dispositioned |
| Controls behavior/lifecycle | current tests/docs + user | covered | mechanism 5; F6/F7 dispositioned |
| Limits/fallbacks | explicit user outcome | covered | L1–L4 and deletion inventory |
| Normal-operation sync proof | explicit user outcome | covered | EC-01–EC-18 and coverage manifest |
| Exact artifact route | repo authority | covered as later proof | test seams/cases specified; not executed |
| Latest upstream drift | current external source | covered | V1 semantics remain current |
| Generated/docs/samples/handoff | repo authority | covered | deletion/update/handoff routes specified |
| Runtime/manual/Windows evidence | later implementation proof | not applicable to planning completion | explicit routes; not run |

## Expansion Options

- **Progressive partial region display:** excluded under atomic complete-region publication. Promote only with measured unacceptable expansion latency or explicit UX demand.
- **Faster body batching/streaming:** excluded under one-message/80 MiB safe transport. Promote with performance evidence and a source-proven byte-bounded or streaming protocol; never add retry-to-smaller-page fallback.
- **Multiple simultaneous expanded regions:** excluded under current single-open interaction. Promote through explicit product/UI authority; Runtime demand ownership must not preclude it.
- **Legacy schema/snapshot migration:** excluded under preview clean-break posture. Promote only through a release-boundary preservation requirement.
- **V2 pagination/storage:** excluded by V1 lock. Promote only with a separate current requirement and full cursor/deletion/convergence proof.
- **Durable disconnect replay:** excluded from the normal-operation synchronization scope. Promote only if disconnect-gap replay becomes a current requirement.

## Done and Lifecycle Ledger

- [x] Preserve V0 unchanged.
- [x] Complete one coordinated unversioned discovery wave.
- [x] Build producer/consumer/ownership/lifecycle/sibling/proof maps.
- [x] Disposition discovery findings and material decision candidates.
- [x] Freeze Plan V1 in a new file.
- [ ] Run one comprehensive Plan V1 review.
- [ ] Consolidate accepted findings into a new Plan V2 file.
- [ ] Run targeted verification of changed root mechanisms, or name a material invalidation requiring comprehensive review.
- [ ] Reach planning saturation.
- [ ] Implement only after a later explicit prompt.

## Manual Blocker and Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Comprehensive V1 review | pending | blocks planning saturation and implementation handoff | none |
| Implementation/runtime/exact-sidecar proof | not run | no product correctness claim | later implementation validation only |
| Windows visual/focus proof | operator-owned, not run | visible UI acceptance remains unproved | WSL cannot replace it |
| Existing uncommitted Runtime/test candidate | preserved evidence, rejected design | must not be staged or extended | later implementation deletes/replaces it |

## Next Action

Dispatch one read-only XHigh `PLAN-REVIEW` with `COMPREHENSIVE` coverage against this exact V1 file and the compact preflight above. Wait for the complete result, synthesize accepted findings by root mechanism, and write the consolidated remediation to a new V2 file. Do not modify V0 or V1 and do not implement.
