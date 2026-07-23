# Candidate B Transcript History — Final Implementation Plan

Date: 2026-07-22

Phase: **behavior frozen — source-completion status superseded by the 2026-07-23 code-only reassessment**

Status supersession: `plans/2026-07-23-transcript-history-code-only-gap-reassessment.md` records the current source state at parent `b02240eb3ffcf85688694f3c9de63e8cd3e3d15d`. Candidate B and this file's behavioral decisions remain authoritative; later C1–C6 completion claims in this artifact are historical status evidence only.

Planning state: frozen F1 digest `1ecf2418bc23f844107ed9eea6a150f1e515f7bac03106c0c2099ee2f5b998a9` remains the reviewed architecture baseline. The initial D22–D27 remediation candidate did not close that architecture in production source. A later user-authorized six-lane production-source review (`session-id-0047`, `session-id-0046`, `session-id-0045`, `session-id-0044`, `session-id-0043`, and `session-id-0042`) historically found gaps in canonical sidecar integrity, acquisition ownership, application/lifecycle reduction, presentation retirement, and mandatory deletion. Owner synthesis in `plans/2026-07-22-transcript-history-implementation-gap-analysis.md` froze those findings into six closure packets C1–C6, and the then-current candidate was recorded as implementing or deleting every packet. The 2026-07-23 reassessment supersedes that source-completion record without changing Candidate B. Candidate B remains the architecture; no replacement framework is admitted. Executable, exact-artifact, and Windows proof remain `not run` for the replacement candidate by instruction. Prior validation remains historical evidence only. No replay, source sequence, FIFO, polling, fallback, compatibility reader, nested scroller, or whole-timeline virtualization is authorized.

Supersession: this file is the sole current implementation plan. V0 and Plans V1–V12 remain historical evidence and are not implementation authority.

## Decisions for Review

These are the final adopted planning decisions:

- Ordinary persisted V1 messages and parts remain the sole transcript-body authority.
- The sidecar persists only compact-region metadata needed for restart discovery and bounded lookup; it does not persist another transcript body or mutable window replica.
- Runtime owns deterministic HTTP/event convergence, compact-metadata residency, selected-region demand, revert visibility, snapshots, and lifecycle retirement.
- Runtime copies the latest Desktop scoped page/event reconciler for ordinary message and part facts: one active synchronization acquisition per Runtime session, equivalent callers share it, distinct busy calls create no FIFO request, the single controlled owner re-evaluates retained demand, and bounded retry applies only to idempotent typed GET operations. Touched/retained/removed state, attempt-local orphan handling, delta catch-up, and lifecycle generations prevent stale HTTP installation.
- One Runtime session supports one attached `OpenCodeControl` owner and one open compact region. Controlled hosts do not share one Runtime across multiple Controls; a second concurrent attachment to that Runtime fails closed. The restriction is local to the Runtime attachment contract: controlled hosts keep one Runtime/Control pair for each active session binding, and this plan adds no process-global Runtime-owner registry or cross-Runtime arbitration. This removes per-view leases, competing selections, and multi-view body residency.
- Controls preserve the current measured/nonvirtualizing top-level layout and compact disclosure affordance. Ordinary post-compaction messages arrive in the coherent baseline; only one selected compact-region body loads on demand. Whole-timeline UI virtualization is not current scope.
- Official OpenCode update/removal/delta and sync contracts remain unchanged and provide the ordinary facts consumed by the Desktop-style reducer. The fixed selected-sidecar projection adds only an acknowledged, post-commit compact-catalog invalidation fact; it does not add canonical event targets, another body authority, or reconstructive event-triggered body GETs.
- Managed Global Hub and advanced per-session SSE are mutually exclusive entry routes. Both normalize active-session transcript facts and compact-catalog invalidation; managed-only child/operator/activity routing remains managed-only. The routes never coexist, merge, fail over, or synchronize with each other.
- Disconnect uses Desktop's fresh-stream/no-replay model while preserving OpenCodeAvalonia's existing mandatory authoritative transcript baseline for each admitted connection generation. Do not add `Last-Event-ID`, a journal, watermark authority, or reconnect-specific transcript store.
- All superseded transcript-window, range, stale, settlement, fixed-total-budget, fallback, incident-specific retry, and incident-specific diagnostic machinery is deleted. The shared Desktop-parity transient transport retry is retained only at the typed HTTP boundary defined by L2.
- Repo-owned preview APIs, schemas, and snapshots may change cleanly; no migration or compatibility layer is added.
- One transcript acquisition owner remains responsible through fetch, event reconciliation, validation, atomic publication, and priority reevaluation; a completed HTTP task is not an ownership handoff boundary.
- Current-seam and selected-region resident values use the same lifecycle transition semantics. Separate presentation residency is allowed; a second reducer, tombstone model, or orphan lifetime is not.
- A provisional `Compacted` row is not a current requirement. Controls renders completed descriptors and current Runtime loading/error state through the existing disclosure without inventing another protocol-derived row.

## Blockers

- Planning blockers: none.
- Candidate B source implementation: C1–C6 is closed across sidecar truth, Runtime coordinator/application/reducer ownership, presentation lifecycle, Controls identity, and deletion of old authorities. Executable validation remains not run by explicit instruction.
- Repository-green status: not established for this replacement candidate because the user explicitly requested implementation only and directed that no builds or tests run.
- Windows-native visual/lifecycle evidence remains operator-owned and is not runnable from WSL.

Human decisions: none.

## Goal

Replace repeated authoritative transcript-window replacement with Candidate B:

1. use ordinary persisted messages and cursor pagination for all historical bodies;
2. use a small transactional compact-region index to discover completed compacted regions;
3. keep the mutable live tail event-driven;
4. install scoped HTTP results while preserving identities touched by live events;
5. render normal, compacted, expanded, replay, `Working`, and final rows on one stable timeline using the current proven layout behavior; and
6. remove the failed architecture rather than retaining it as a fallback.

## Closed Scope

### Included

- custom-sidecar compact-region schema, projector adjacency, import handling, catalog reads, and transactional message reads;
- official live-update/removal/delta facts plus one fixed private compact-catalog invalidation while preserving current official event contracts;
- Core contracts required by the new descriptor, demand, semantic-row, drain, and body-free snapshot model;
- Runtime convergence, complete baseline current-seam hydration, selected compact-region demand, revert visibility, lifecycle retirement, and both current mutually exclusive event topologies;
- Controls projection with current measured layout and visible behavior;
- controlled sample callers, generated API surfaces, tests, current docs, exact selected-sidecar proof, and local upstream-plus-parent handoff;
- complete deletion of superseded transcript and incident-specific machinery.

### Excluded

- EventV2 birth/revision provenance columns and a platform-wide materialization framework;
- new authority-cut protocols, binary cursor formats, aggregate-head protocols, or duplicate sequencing systems;
- managed-child identity fingerprints, C/O/T/L models, new epoch systems, receipt protocols, or Controls acknowledgements;
- exhaustive cross-product field manifests, frozen registry cardinalities, or generated ten-cell contract matrices;
- reconnect redesign beyond Desktop-parity fresh-stream reconnect plus existing authoritative baseline/refresh behavior;
- legacy schema/snapshot migration, compatibility aliases, or dual readers;
- V2 transcript bodies, official/ambient sidecars, multi-RID first-RC, multi-writer/runtime-owner support, or durable disconnect replay;
- multiple Controls sharing one Runtime, multiple simultaneous expanded regions, viewport-driven history paging, or whole-timeline UI virtualization;
- new UI chrome, icons, nested transcript scrollers, or host-shell behavior.

Current managed-child and interaction behavior must not regress at boundaries touched by this work, but this plan does not redesign those subsystems.

## Required Architecture

### 1. Metadata-only compact-region index

Create one `compaction_region` row per completed region, keyed by session and marker. Store only the ordered boundary keys, physical and semantic message counts, summary identity, and summary preview needed by the catalog and collapsed row. Preserve the selected sidecar's existing preview rule as the sole producer: normalize whitespace, retain a value at or below 80 UTF-16 code units, and for a longer value store the first 77 code units plus `...`. Runtime consumes that persisted preview and does not derive a competing preview length.

Provide indexes for marker lookup/order and start-key lookup/order. Do not store transcript bodies, parts, ordinals, cursor bytes, mutable window revisions, replay lists, leases, staging, repair, or rebuild state.

A region becomes complete when its compaction marker and valid terminal summary coexist. Reconcile the affected region and immediate structural neighbor in the same transaction as synchronized message/part projection. Replay uses the same projectors. Both new- and existing-session import place session/message/part persistence and complete catalog derivation inside one immediate transaction. Logical revert changes visibility only; physical cleanup and session deletion update canonical rows normally.

Before implementation closes, inspect every current production writer that can affect session/message/part rows and ensure it either invokes this reconciliation in its owning transaction or is proven unable to change region truth. Current source establishes one shared synchronized-projector hook plus explicit bulk-import invocation as the minimum shape; no rebuild or repair service is added.

### 2. Region boundaries and semantic classification

Regions are marker-to-marker physical partitions: the first starts at the first physical session message, later regions start immediately after the previous valid marker, and each ends before its own marker.

Replay and continuation protocol rows use explicit internal metadata identifying the owning marker and replay source when applicable. Do not infer identity from text. The classifier must:

- preserve ordinary rows and zero-part ordinary messages;
- hide marker, summary-body, and continuation protocol rows from transcript rendering;
- emit canonical replay once and prevent deleted sources from being resurrected;
- preserve assistant output under the correct semantic owner;
- distinguish scalable `Working` children from terminal output;
- preserve predecessor-summary continuity exactly once; and
- reject contradictory affected regions without partially publishing them.

Sidecar and Runtime share deterministic sanitized fixtures for semantic identity, parent/turn ownership, visibility, physical count, and semantic count.

### 3. Catalog and ordinary-body reads

Expose a cursor-paged compact-region metadata catalog with no total descriptor cap. The route owns a fixed page size of 50 descriptors, matching the current ordinary-message stream batch precedent, and exposes no caller-adjustable limit. A page returns zero through 50 canonically ordered descriptors; when more remain it returns exactly 50 plus one opaque next cursor, and otherwise no next cursor. Runtime exhausts pages until no cursor remains, rejects a repeated or previously seen cursor, and never constructs, decodes, or persists a cursor. Each descriptor returns ordered start/marker identities, a server-generated opaque end-exclusive ordinary-message cursor, exact counts, and summary metadata.

Every committed structural mutation that can be observed while a supported selected publisher is active emits one coalescible private `compaction.catalog.changed(sessionID)` invalidation after commit. An import/replay path invoked while such a publisher is active owes the same invalidation; a genuinely offline import/replay need only leave canonical index truth for the next subscribe-first baseline. Runtime marks the session catalog dirty, retires any baseline or selected-region acquisition based on the old catalog, and stages a replacement by exhausting and validating the authoritative metadata catalog from its first cursor page. It then hydrates the ordinary current seam from the replacement catalog's newest completed boundary, or session start when none exists, and publishes the replacement catalog and current seam together. No descriptor-only intermediate state is visible. This refresh never loads compact-region historical bodies; repeated invalidations while refresh is active collapse to one dirty state and retire that staged result. After coherent publication, the still-selected compact row re-evaluates against the new descriptor set. This is the sole structural-update path, not polling or a fallback.

Ordinary V1 page and exact-message reads remain the only whole-body HTTP route. Message and parts in each response must come from one SQLite read transaction. Initial baseline and catalog-invalidated refresh use the same coherent staging rule: exhaust every catalog page plus every ordinary visible message after the staged catalog's newest completed compact-region marker through the live tail, or the whole ordinary session when no completed region exists. Runtime follows ordinary cursors internally until both sets are complete, reconciles intervening events, validates boundary/count/classifier consistency, and publishes descriptors plus current seam atomically; it does not claim one cross-page database snapshot. Controls never requests ordinary history from viewport scrolling. Region acquisition follows ordinary pagination from the descriptor cursor until start/count/classifier validation succeeds, then publishes only the selected region body.

Delete `/transcript_window`, `/compacted_range`, and `/turns` plus their generated contracts. Do not add a targeted catalog-neighborhood route.

### 4. Event boundary and deterministic convergence

Online source basis, checked 2026-07-22: official `anomalyco/opencode` `dev` resolved to `0a601cf334b9a83cc2854108a2b860f25e6e7e8e`. The primary precedent is `packages/app/src/context/server-session.ts` plus `server-session.test.ts`; `packages/app/src/context/server-sdk.tsx` and its tests establish touched/retained identities, bounded load-owned orphans, tombstones, delta catch-up, event barriers, retry reset, and fresh-stream reconnect. The originating concurrency repair is `3d072112ceff73d7f767dec9f05bc3c1e77bc3b1`. The selected local sidecar already produces the complete ordinary update/removal/delta values Desktop consumes. OpenCodeAvalonia adds only compact-index persistence, catalog invalidation, adapter normalization, and the same scoped reducer.

### Selected projection and adapter contract

Preserve official default event and sync projections exactly. Each selected route uses one fixed version-locked request selector plus exact response acknowledgement. Absence preserves official behavior; unknown selection, missing/wrong acknowledgement, or malformed selected envelopes fail terminally without reconnect fallback. This is fixed capability admission, not negotiation.

For ordinary transcript facts, selected routes carry the same complete `message.updated`, complete `message.part.updated`, identity-local removals, and ordered text-only `message.part.delta` values that latest Desktop consumes. The outer session owner must agree with nested message/part ownership. Runtime does not add event-local canonical order targets, query deleted rows after commit, or issue event-triggered body GETs.

The only selected-sidecar extension is `compaction.catalog.changed(sessionID)`. Synchronized compact-index reconciliation records the invalidation in its owning transaction and exposes it to the selected post-commit route after successful commit; rollback exposes nothing. Replay/import must leave persisted catalog truth correct. If replay/import can commit while a current supported publisher is active, it also owes the post-commit invalidation; offline replay/import relies on the next authoritative baseline instead. The fact carries no descriptor bodies or replacement span because Runtime reloads the complete metadata catalog.

Mutation and catalog-invalidated facts become visible only after commit and retain logical order into the Runtime application lane. Each adapter performs latest-Desktop coalescing immediately before reducer application: an adjacent complete `message.part.updated` with the same `(directory, messageID, partID)` key replaces the previous queued complete update, and adjacent deltas with the same `(directory, sessionID, messageID, partID, field)` key concatenate exactly. Any retained intervening event—including catalog invalidation—breaks adjacency. Embedded part/tool status is not a special key or barrier.

For Managed Global Hub, a merged queue item represents through the newest existing epoch/ordinal and advances the existing applied watermark only after reducer application completes. Ordinals remain completion/diagnostic facts, never conflict authority. The advanced adapter provides the equivalent pre-reducer lane without importing managed-only parent/child routing.

The six-agent Decision 1 investigation inspected the actual selected-sidecar producers, both transport queues, Runtime reducers/notifications, Core contracts, Controls and task/tool consumers, and existing controlled tests/docs. It found no current supported caller or observable contract that requires an intermediate adjacent complete replacement to be delivered rather than latest-state semantics. The apparent task `Running -> Completed/Error` exception did not survive the end-to-end source gate: the concrete immediately adjacent unknown-agent path lacks the child identity, origin, foreground, and exact-live authority required for task lifecycle events; established eligible managed paths retain child message/session/status barriers; and no current advanced-path source establishes both event eligibility and same-batch adjacency. Decision 1 is therefore closed with exact Desktop identity-key behavior and no exception. A new test may verify this source-established contract but cannot manufacture a different requirement from a synthetic schedule. Event IDs, delivery ordinals, and watermarks remain transport/diagnostic facts, never conflict-resolution authority. Verify current consumed event-family dispositions directly without adding a registry.

Topology choice is fixed before subscription for the Runtime lifetime. Exactly one adapter feeds the application lane. Adapter parity covers active-session transcript facts, compact-catalog invalidation, coalescing, lifecycle retirement, and reducer completion; managed child/operator/activity routing remains a documented managed-only capability and is not synthesized for advanced SSE.

### Runtime coordinator state and precedence

Use one application-lane coordinator with two explicit lifetimes:

- **active-acquisition state:** owner generation, exact scope, per-HTTP-operation attempt markers, touched messages/parts, retained parents, load-owned missing-parent parts, observed removals, and cleared-parent-parts markers; and
- **session-lifecycle stream state:** resident complete values, message/part tombstones, supported resident text-part delta bases/accumulators, catalog-dirty state, connection generation, and the single attached presentation owner.

Each Runtime session starts at most one synchronization acquisition at a time; that acquisition may perform sequential cursor GETs. An equivalent call joins the active result. A distinct selected-region call starts nothing and is not queued; the one attached Control retains its selection and re-evaluates after loading clears. Catalog invalidation is mandatory internal state rather than a request: it marks the catalog dirty, retires scopes based on the old catalog, and receives priority at the next admission boundary. Events continue reducing while HTTP is active. Owner retirement cancels the acquisition. Different Runtime instances remain independent. A second Control attachment to one Runtime fails closed; controlled hosts enforce one Runtime/Control pair per active session binding without a process-global Runtime registry or cross-Runtime coordination.

Apply these rules:

1. Register attempt state before the single active acquisition starts and continue reducing ordered events while it runs.
2. A complete message update immediately becomes the live value, marks the message touched, and explicitly re-adds that message. A complete part update immediately becomes the live value, clears that part's older tombstone and delta state, and marks the part touched.
3. A part update/removal/delta for an existing parent records that parent as retained without claiming ownership of its message metadata: response omission preserves the parent, while fresher fetched parent metadata may still install.
4. Message removal creates a lifecycle tombstone, clears owned parts/delta state, and records cleared-parent-parts for the active acquisition, if any. Late child facts cannot cross that tombstone. Explicit message re-add clears the message tombstone but does not let an already-running stale response restore pre-removal parts; a later complete part update may re-add its own part. Part removal has the analogous identity-local behavior.
5. Match Desktop missing-parent lifetime. Outside an active acquisition, drop a complete part whose parent is absent. During an acquisition, retain it only as a load-owned orphan while that scope can still fetch or receive its parent; it may provide a delta base only for that acquisition. Promote it when the parent arrives, otherwise delete it when the acquisition succeeds, fails, cancels, or retires. An orphan delta without a resident or active-load base is ignored and cannot suppress later hydration.
6. Reject responses whose owner generation or scope retired. Absence has authority only inside the exact message, page interval, compact region, or noReply returned-message scope; adjacent out-of-scope facts remain untouched.
7. For event-versus-response overlap, install untouched fetched values, preserve complete event-owned values touched during the attempt, preserve retained parents and in-scope event-only rows, honor cleared-parent-parts, and let tombstones win.
8. Scope state at three levels: acquisition staging survives successful pages; each typed HTTP invocation owns its own overlap markers; each retry attempt resets only that invocation's attempt-local markers and reseeds from surviving resident stream/tombstone state. For fetched text, preserve only the demonstrable accumulated suffix when fetched text lies between the recorded base and accumulated value; clear on exact catch-up or authoritative divergent replacement/omission when no newer current-attempt event owns the identity.
9. Initial baseline catalog/current-seam hydration, catalog-invalidated catalog/current-seam refresh, exact-message GET, and selected compact-region acquisition are distinct serialized acquisition scopes. Cursor continuation stays inside the active scope. On completion, clear loading and re-evaluate in order: catalog-dirty state, mandatory baseline lifecycle, then the still-selected descriptor. This is semantic state evaluation, not FIFO admission or polling.
10. A `noReply` response is reduced immediately as a complete live mutation and marks matching identities touched in an ordinary active read. `noReply` remains a one-attempt POST behind the existing session mutation lease and write-admission gate: it may overlap an ordinary read only after the connection-generation baseline opens writes, never a held reconnect baseline or another session write. L2 never wraps mutation requests.

### First implementation gate

Before compact-index, Core, Controls, or deletion work, make one shared deterministic convergence-kernel suite and thin producer/adapter parity suites pass. Gate A proves:

- complete official update/removal/text-delta facts, owner agreement, fixed selector acknowledgement, malformed-selector terminality, and unchanged default/sync behavior;
- exact latest-Desktop identity-key adjacent replacement coalescing without embedded-status inspection, exact adjacent text-delta concatenation, and preservation of every retained intervening-event boundary;
- pre-reducer adapter placement plus managed applied-watermark advancement only after reducer completion, including snapshot import and subscriber retirement;
- representative event phases before attempt registration, after registration, while a response is held, and after install;
- in-scope versus adjacent out-of-scope omission for complete baseline current-seam, refresh, exact GET, and compact-region response scopes plus the noReply returned-message mutation scope;
- retained-parent, cleared-child, remove/re-add, Desktop-bounded active-load orphan lifetime, orphan-delta rejection, per-operation/per-attempt marker reset, bounded transient retry, and exhausted-read/later-explicit-demand behavior;
- one active acquisition, equivalent joining, distinct selected-region no-admission, catalog-dirty priority, no FIFO/polling, and proof that a second HTTP operation never starts early;
- `noReply` ordinary-read overlap, mutation serialization, reconnect write closure, one-attempt POST behavior, and no L2 write retry; and
- owner-generation retirement, active cancellation, exact L2 classifier/deadline boundaries, mandatory authoritative baseline for each admitted connection generation, managed-only child-lane preservation, and no correctness retry.

Gate A validates the closed, source-established Decision 1 contract; it does not discover or manufacture a product requirement to diverge from Desktop. Synthetic event sequences cannot promote an exception by themselves.

Do not duplicate the whole matrix per topology: prove shared active-session operations once and thin adapter parity separately; managed-only child/operator behavior receives focused non-regression proof. After the minimum selected projection, adapters, and reducer exist, Gate A includes one exact current-RID selected-sidecar overlap sentinel through each real topology. Before step 3, Gate A proves the admitted-connection generation, write-closure, and baseline response-scope rules at the convergence-kernel boundary with staged fixtures; it does not require the not-yet-built compact catalog route or final Controls contract. Gate A must pass before implementation step 3. Gate B is deliberately split: **Gate B1**, completed with the metadata-index step, proves writer/import transaction coverage, index truth, rollback silence, fixed 50-descriptor paging, persisted 80-code-unit preview behavior, and post-commit invalidation production; **Gate B2**, completed after Core/Runtime integration, proves dirty-state coalescing, complete metadata reload, coherent catalog/current-seam publication, stale selected-body-scope retirement, and controlled-host attachment behavior.

The source-cut sentinel holds already-produced ordered SSE delta/full-update events, installs an HTTP value that may already include them, then releases the events. It verifies the direct Desktop-style path only; it is not an alternate-architecture admission gate. No server sequence/cut is authorized. If complete projection and barrier proof pass, the scoped reducer is otherwise correct, source evidence and the exact selected sidecar reproduce the schedule, and two reachable histories still require different outcomes from indistinguishable client facts, stop the affected implementation path and return to planning with that exact blocker. Do not add a source sequence, source-authority watermark, retry loop, fallback, or second reconciliation mechanism in the same implementation run. Existing adapter applied-watermark completion remains diagnostic/lifecycle state, not source authority. Otherwise repair the direct path. Correctness retry, busy polling, stale-window replacement, and V5–V12 provenance/authority frameworks remain forbidden; L2 cannot change this disposition.

### 5. Demand, revert, lifecycle, and snapshots

Subscribe before baseline hydration. Privately exhaust the authoritative metadata catalog and complete current seam—from the newest completed compact-region boundary, or session start when none exists, through the live tail—then publish one coherent baseline without installing a transcript window.

Baseline current-seam hydration is mandatory session setup, not viewport demand. It follows internal cursors to its compact boundary before publishing, so ordinary scrolling never starts an HTTP history request.

Runtime owns one visible historical body demand path for its one attached Control: complete compact-region acquisition for that Control's currently selected descriptor.

Equivalent active acquisition joins the current result. A selected descriptor arriving while another scope is active creates no queued request; the attached Control retains the current selection and re-evaluates after catalog/baseline priority work and loading clear. Keep cursors inside Runtime, preserve scroll anchor when expanded rows are inserted or removed, expose complete/error state for the selected region, and publish only complete validated results. Do not add a total history cap, busy polling, correctness retry, or fallback. After L2 is exhausted, a later explicit expansion may try again.

Apply the current message/optional-part revert cutoff before every catalog, body, event, demand, action, snapshot, and Controls publication. Hidden canonical facts continue converging; unrevert re-exposes them; physical cleanup tombstones apply before cutoff clearing.

Hide, detach, reset, session switch, snapshot import, shutdown, and disposal retire tickets/demands and prevent stale publication. The single presentation attachment retires on detach/switch/disposal. Retain one generalized presentation-drain contract for controlled host callers; remove archive-specific ownership and aliases.

Reconnect retires the disconnected stream generation and starts a fresh stream. Fresh-stream/no-replay is Desktop parity; requiring the existing authoritative transcript/catalog baseline before write admission reopens is retained OpenCodeAvalonia product behavior. Missed events are not replayed. Do not add reconnect-only polling, sequencing, or fallback.

Snapshots remain body-free and contain no transcript/region bodies, cursor, selected compact-history demand, attachment state, acquisition state, or mutable window revision. Preserve Control-owned `OpenCodeTranscriptPresentationState` only for currently persistent tool, `Working`, and generated-context detail keys; compact-summary and reasoning expansion remain volatile. Preserve the existing safe envelope exactly: zero through 2,048 entries, each key at most 1,024 UTF-16 code units, and at most 8 MiB for the complete serialized snapshot. Export and import accept values at the boundary and reject values above it without silent truncation; physically retired semantic owners remove their retained expansion entries. Restore by validating session identity, subscribing first, applying visibility, running the same baseline coordinator, then decorating the Control after successful Runtime import. Reject old preview snapshot shape without migration.

### 6. Controls projection

**UI Affordance Precedent Brief:** retain the existing dense `Compacted - <preview>` disclosure, current text and `+`/`-` marker, existing margins/resources, pointer plus Enter/Space activation, automation semantics, focus restoration, scroll-anchor behavior, one-open-region rule, measured `NonVirtualizingStackLayout`, and one top-level scroll surface. Runtime owns history I/O; Controls owns only selected presentation state. Remove the duplicate Retry button and success-notice row; a collapse/re-expand remains the explicit later demand after an error. Reject new glyphs, icons, toolbars, cards, rows, nested scrollers, partial-region UI, viewport demand, provisional compact rows, and whole-timeline virtualization. Windows-native visual confirmation remains operator-owned.

Before editing visible Controls projection or layout, record a bounded UI Affordance Precedent Brief from the current compact disclosure, keyboard/pointer behavior, focus/anchor tests, and one-scroll-surface layout; the brief must preserve rather than redesign the affordance. Then use one stable-key top-level timeline for normal messages, completed compacted rows, predecessor continuity, the one selected expanded body, replay/continuation output, and scalable `Working` children. Preserve the current measured/nonvirtualizing layout and one scroll surface. Remove process-static archive ownership and superseded archive materialization, but do not introduce a provisional protocol-derived row, whole-timeline virtualization, a new layout algorithm, or a nested scroller.

Preserve existing behavior:

- `Compacted - <preview>`;
- `+`/`-`, pointer, Enter, and Space interaction;
- one open compacted region per control;
- focus and scroll-anchor behavior;
- canonical replay, `Working`, final output, and predecessor exactly once; and
- whole-message copy-only actions for historical rows.

Do not add visible chrome or change the affordance metaphor.

### 7. Deletion and controlled updates

Delete the superseded window/range/turn schemas, routes, generated APIs, services, reconciliation events, revisions, maintenance/staging state, Runtime replacement merges, idle/busy settlement, incident-specific retry machinery, stale/fallback states, archive budgets, process-static owners, and archive-specific drain paths. L2 remains the sole transcript GET retry policy.

Under the accepted preview clean break, delete the old transcript-window migration and generated migration-registry entry rather than adding a follow-on compatibility migration. Remove the five old tables, all eight maintenance triggers attached to canonical session/message/part tables, obsolete indexes, and generated SDK route/types; generate only the new compact-region schema for a fresh supported database. Existing preview databases are intentionally unsupported.

Delete diagnostics and smoke-test machinery whose only purpose was the failed compaction-window incident path. Preserve independently justified generic transport/SSE diagnostics.

Update all controlled callers, fakes, generated custom API surfaces, migration and SDK generators, current architecture/reference docs, test-selection mappings, and sidecar provenance documentation directly. Scoped stale scans cover current upstream source/generated output, `src`, `tests`, `samples`, `tools`, and current docs while allowlisting historical plan evidence. Do not leave a dual-authority intermediate design as the final tree.

## Limits and Alternate Paths

- Introduce no fixed total history, compact-region, resident-body, or descriptor cap.
- Preserve existing independently justified transport/JSON/SSE safety envelopes; bind them to typed operations and prove their existing boundary behavior rather than inventing transcript-specific limits.
- Preserve one open compact region for the one attached Control.
- Managed Global Hub and advanced per-session SSE remain mutually exclusive. Shared parity covers active-session transcript facts and compact-catalog invalidation; managed-only child/operator/activity behavior stays outside advanced parity. No cross-transport merge, duplicate arbitration, synchronization, switching, or failover exists.
- **L1 — per-session synchronization concurrency (planned):** the unit is active synchronization acquisitions per Runtime session. At zero, catalog-dirty state, mandatory baseline lifecycle, or valid selected-region demand may start one acquisition in that priority order; at one, an equivalent caller joins; above one, a distinct selected-region call starts nothing and is not queued. Cursor GETs within the admitted acquisition run sequentially. Runtime owns cancellation and loading state, while the one attached Control retains only its current selection. Events and other Runtime sessions continue independently. Proof covers below/at/above one, dirty-state coalescing, selection reevaluation, and retirement.
- **L2 — Desktop bounded transient GET retry within the existing envelope (planned):** each typed idempotent HTTP GET invocation owns an independent ceiling of three attempts inside one existing aggregate 30-second operation deadline. Attempt 1 is immediate; only a recognized transient failure waits 500 ms before attempt 2 and 1,000 ms before attempt 3. Waits consume the same 30-second deadline, so expiry may prevent a later attempt. The allowlist is case-insensitive `load failed`, `network connection was lost`, `network request failed`, `failed to fetch`, `econnreset`, `econnrefused`, `etimedout`, and `socket hang up`, normalized from the .NET exception chain/socket codes. HTTP statuses, invalid content, failed invariants, reconciliation conflicts, deadline expiry, caller cancellation, owner retirement, disposal, and every mutation request do not retry. Tests inject time; no jitter, polling, fallback, or deadline reset is added.
- **L3 — presentation ownership (planned):** the unit is attached Controls per Runtime session. Zero or one is supported; a second concurrent attachment fails closed. Controlled DebugHost/SampleHost wiring creates one Runtime per Control and never relies on shared Runtime presentation. This clean preview restriction removes multi-view demand/residency state and is proved by attachment and controlled-host tests.
- **L4 — compact-catalog page size (planned):** the unit is descriptors per catalog response and ownership is controlled on both sides. Zero through 50 descriptors are returned in canonical order; if more than 50 remain, the response returns exactly 50 plus one opaque next cursor, and Runtime continues until no cursor remains. There is no caller-adjustable page size, total descriptor cap, truncation, or partial publication. A repeated or previously seen cursor fails the acquisition without decoding it. The value 50 reuses the current ordinary-message stream batch precedent and can be changed later without persisted-schema compatibility.
- **L5 — persisted compact-summary preview (planned):** the unit is UTF-16 code units after whitespace normalization. Values at or below 80 are stored unchanged; values above 80 store the first 77 plus `...`. The selected sidecar owns this existing rule, Runtime does not re-truncate it, and canonical summary bodies remain the only full-text authority. The preview is lossy display metadata and is recomputed transactionally when its canonical summary changes.
- **L6 — snapshot presentation envelope (preserved):** zero through 2,048 persistent detail-expansion entries, keys at or below 1,024 UTF-16 code units, and a complete snapshot at or below 8 MiB are accepted. Above-bound export/import rejects without truncation. Physically retired semantic owners remove retained entries. These are existing safety envelopes, not new transcript-history caps.
- No correctness retry beyond L2, polling, stale snapshot, official-route fallback, topology failover, partial-region publication, migration reader, or compatibility path is adopted.
- After L2 is exhausted, a later explicit demand starts a fresh scoped acquisition; it is not a busy retry loop or permission to retain stale attempt-local markers.

## Dependency-Safe Implementation Sequence

1. Add the shared Gate A deterministic convergence tests, fixed-selector/acknowledgement tests, and thin adapter parity suites.
2. Implement only the minimum selected catalog-invalidated projection, both pre-reducer adapter lanes, and Desktop-style Runtime convergence kernel. Run all Gate A source tests plus one exact current-RID selected-sidecar source-cut sentinel through each topology. If either sentinel proves indistinguishable required outcomes, stop the affected path and return to planning; do not add a cut or fallback. No step 3+ work begins before Gate A passes.
3. Replace transcript-window persistence with the metadata index, transactional writer/import reconciliation, authoritative full metadata catalog, catalog-dirty invalidation production, and transactional ordinary-message reads; then pass Gate B1.
4. Replace Core window/range contracts with coherent baseline, one-Control attachment, selected-region demand, semantic rows, generalized drain, and body-free snapshot contracts that retain bounded presentation state; update controlled callers directly.
5. Complete Runtime full baseline hydration, catalog refresh, selected-descriptor acquisition, revert, reconnect baseline, lifecycle retirement, snapshots, controlled-host attachment wiring, and integration of the proven kernel; then pass Gate B2.
6. Record the bounded UI Affordance Precedent Brief, then project the stable timeline using the current measured/nonvirtualizing layout while preserving disclosure, actions, focus, anchor, one-scroll-surface, and one-open-region behavior. Do not introduce whole-timeline virtualization.
7. Delete every superseded transcript/incident surface, old migration/registry/triggers, and stale generated SDK output; regenerate the clean schema/API and run scoped stale checks.
8. Update current docs and complete focused, solution, slow-risk, rendering, fresh-database, generated-output, and operator-owned Windows validation.
9. Create clean local upstream and parent handoff commits. Do not publish or integrate without later authorization.

## Acceptance Criteria

- Ordinary V1 messages/parts are the only historical body store; no transcript-window replica remains.
- Completed compact regions are restart-discoverable from transactional metadata without a normal startup body scan.
- Normal mutation work reconciles only the affected region neighborhood transactionally, and every current writer/import path preserves index truth.
- Catalog cursors/counts retrieve the intended region through ordinary message reads; message and parts represent one database cut. Catalog pages contain at most 50 descriptors with no total cap or caller-adjustable limit, and persisted previews use the selected sidecar's existing normalized 80-code-unit rule. Structural invalidation reloads metadata and the ordinary current seam needed for coherence, atomically publishes the full catalog/current-seam replacement, and never loads compact-region historical bodies.
- Baseline privately exhausts every descriptor and every ordinary visible message after the newest completed compact-region boundary through the live tail, or the whole ordinary session when no region exists, then publishes one coherent catalog/current-seam state.
- Both selected topologies provide the same complete applicable active-session update/removal/text-delta facts plus post-commit compact-catalog invalidation without changing official/default/sync contracts. Managed-only child/operator/activity behavior remains unchanged and outside advanced parity.
- Exactly one event topology is active per Runtime session, and no product behavior depends on cross-transport merging, deduplication, failover, or simultaneous observation.
- Adjacent same-key complete part replacements and compatible text deltas coalesce exactly as latest Desktop does: embedded part/tool status is not a special key or barrier, while any retained intervening removal, re-add sequence, standalone status/lifecycle/catalog fact, field change, or identity change breaks adjacency.
- Part events for a resident parent retain parent existence without blocking fresher parent metadata; removal barriers prevent stale children from resurrection. Missing-parent complete parts are bounded to the active acquisition and unresolved orphans are removed when it settles.
- One active synchronization acquisition per Runtime session removes response-versus-response races; equivalent callers share it, distinct selected-region calls are not queued, catalog-dirty/baseline/selection state re-evaluates deterministically, and event-versus-response precedence remains exact-scope/identity based.
- L2 applies independently to each typed idempotent GET within one aggregate 30-second deadline using the exact classifier and waits; writes, invalid content, invariants, cancellation, retirement, and reconciliation conflicts never retry.
- Partial server catch-up preserves only the demonstrable unpersisted delta suffix; each retry resets only its HTTP invocation's attempt markers while retaining resident stream and acquisition staging state, and exact catch-up or authoritative replacement/omission clears stale delta state.
- Manual, automatic, repeated compaction and immediate later prompt activity preserve every region and the live tail.
- Ordinary viewport scrolling never requests history; complete body loading after baseline occurs only for the one selected compact-region descriptor, without a fixed total cap.
- Exactly one Control attaches to a Runtime session; a second concurrent attachment fails closed and controlled hosts do not share Runtime presentation.
- Revert, bounded presentation-state snapshots, reset/switch/disposal, and presentation drain reject retired results and preserve current behavior without snapshot bodies or compact-history demand state. The existing 2,048-entry, 1,024-code-unit key, and 8 MiB snapshot envelopes reject overflow without truncation and retire expansion entries with their physical semantic owners.
- Disconnect starts a fresh stream without event replay and requires the existing OpenCodeAvalonia authoritative baseline before write admission reopens.
- Controls render one stable chronological timeline with the current measured/nonvirtualizing layout, existing completed compacted-row interaction, one open region, and historical action policy; no provisional compact row is required.
- Fresh supported databases and generated APIs contain no superseded tables, triggers, migrations, routes, types, state, tests, diagnostics, or current-doc claims; no compatibility migration or reader exists.
- Gate A exact selected-sidecar proof demonstrates the fixed selected projection and one representative overlap through each supported event topology before any broader replacement work; Gate B1 then proves persisted index/publisher truth, and Gate B2 proves coherent Runtime catalog/current-seam integration.

## Validation Strategy

Use deterministic gates and explicit operation ordering; do not use wall-clock sleeps, idle state, polling, correctness retries, or provider prose as correctness proof. L2 tests inject time and prove classifier, independent per-GET budgets, 500/1,000 ms waits, aggregate 30-second expiry, cancellation, and below/at/above attempt boundaries.

Focused cases:

- Gate A fixed selector/acknowledgement, official-shape preservation, adapter/coalescing/watermark, operation-scope, parent/child, bounded-orphan, delta-catch-up, L1 single-flight/no-FIFO, L2 retry/deadline, `noReply` write-admission, reconnect-baseline, and lifecycle cases specified in Section 4;
- Gate B1 writer/import transaction, rollback, post-commit invalidation production, fixed catalog paging, persisted preview, replay persistence, session cascade, and fresh-schema cases specified in Sections 1–4;
- Gate B2 invalidation delivery, dirty-state coalescing, full metadata/current-seam replacement, baseline atomicity, selected-scope retirement, one-Control ownership, and controlled-host wiring cases specified in Sections 3–5;
- the held-SSE/HTTP-caught-up sentinel as a direct-path proof only, with the affected path blocked rather than a sequence/cut or fallback added if indistinguishable histories are reproduced;
- compaction followed immediately by prompt activity;
- multiple compacted regions, replay/continuation, predecessor continuity, `Working`, and terminal output;
- marker/summary/source mutation and cleanup without resurrection;
- complete catalog/current-seam startup publication, no-compaction whole-session case, proof that ordinary top-of-viewport scrolling issues no HTTP request, and selected compact-region expansion/collapse;
- revert/unrevert during acquisition;
- reset, switch, detach, bounded presentation-state snapshot import, shutdown, and disposal while work is in flight;
- one-Control attachment and second-attachment rejection in controlled hosts without a process-global Runtime registry;
- the UI Affordance Precedent Brief plus current nonvirtualizing layout scroll/focus/anchor behavior with expanded rows and no nested scroller; and
- official event contracts unchanged plus fresh-database/generated-output/current-tree stale-surface absence.
- a direct Desktop synchronization-parity inventory in which every borrowed coalescing, single-flight, overlap, tombstone/orphan, delta-catch-up, retry, reconnect, and reducer-completion behavior is exercised against production Runtime, with thin managed and advanced adapter proof where placement differs; isolated helper-only coverage is insufficient when product code bypasses it.

The focused synchronization suite includes the source-cut sentinel only to prove the adopted direct mechanism. A fake-only schedule, missing projection fact, reducer defect, or route-order defect requires repair of the direct path and cannot authorize a cut. Reproducing the controlled indistinguishable-history condition defined in Section 4 blocks the affected path and requires a later explicit planning decision; it does not amend this plan or authorize a source sequence, source-authority watermark, replay, or fallback.

Later write-mode validation after the applicable Gate A/B1/B2 prerequisites:

- focused upstream sidecar projector/import/catalog/page/event tests;
- focused Core/Runtime/Controls tests;
- solution build;
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`;
- every matching slow risk group through `bash scripts/run-slow-tests-with-sidecar.sh`;
- Gate A live proof against the exact repo-selected current-RID custom sidecar for both mutually exclusive selected topologies, including one representative producer→adapter→Runtime overlap sentinel per topology and proof that no fallback route was selected;
- upstream migration/schema and SDK generation checks, fresh-database trigger/table assertions, generated API checks, and scoped stale-wording/symbol scans;
- rendered Avalonia/scroll/focus evidence where affected;
- Windows-native visual and lifecycle validation by the operator in a separate context.

Validation status: **not run for the D22–D27 candidate by explicit user instruction**. Prior evidence remains historical only. A later validation pass must rerun focused upstream semantic/schema/generated checks, exact selected-sidecar artifact proof, production Desktop synchronization parity, Runtime/Controls fast and matching slow-risk proof, canonical serialized fast validation, and final build checks. Windows-native visual/lifecycle validation remains operator-owned and not run from WSL.

## Expansion Options

- Durable disconnect replay: excluded under normal-operation scope; promote only through an explicit current requirement.
- V2 transcript bodies or official sidecars: excluded by the current selected-sidecar/V1 boundary.
- Legacy migration: excluded under preview clean-break policy; promote only at a release boundary requiring persisted-data preservation.
- Multiple Controls sharing one Runtime or multiple simultaneous expanded regions: excluded under the one-presentation-owner/one-open-region model; promote only through an audited current caller and explicit product authority.
- Whole-timeline UI virtualization or progressive partial baseline display: excluded while the current measured layout and atomic baseline satisfy current behavior; promote only through concrete performance/UX evidence and a separate layout plan.
- Additional delta fields: excluded under the current audited text-only producer/Runtime envelope; promote only when a current producer or contract requires another field, then scope base/accumulator state by part and field.
- New child-authority, provenance, reconnect, or universal contract frameworks: excluded unless a concrete supported-path failure against an original acceptance criterion proves the direct design inadequate.

## Consolidated F1 Review Findings And Dispositions

The frozen F1 wave covered complete plan coherence, latest-Desktop parity, selected-sidecar writers/index, Runtime convergence, Managed Global Hub, advanced SSE, Core/Controls, and validation/deletion. One incomplete Runtime lane was replaced. Findings were consolidated as follows:

- **F1-G1 — ordinary event/HTTP parity (`accepted/direct-repair`):** keep Desktop coalescing, touched/retained/removed precedence, per-load orphan lifetime, delta catch-up, fresh-stream reconnect, and bounded retry. Delete session-lifetime nonresident orphan state. Scope L2 to idempotent GETs within the existing aggregate deadline; preserve `noReply` mutation admission and one attempt.
- **F1-G2 — compact catalog (`accepted/delete optional machinery`):** delete canonical event-target and targeted neighborhood-replacement requirements. Add only post-commit catalog invalidation and authoritative full metadata reload with dirty-state coalescing and stale body-scope retirement.
- **F1-G3 — topology adapters (`accepted/direct-repair`):** keep mutually exclusive adapters, pre-reducer Desktop coalescing, managed applied-watermark completion, fixed selector acknowledgement, and parity only for shared active-session/catalog facts. Preserve managed-only child/operator lanes without advanced imitation.
- **F1-G4 — presentation ownership and snapshots (`accepted/direct-repair`):** remove unsupported multi-Control sharing and use one attached Control per Runtime. Preserve bounded `OpenCodeTranscriptPresentationState` while excluding bodies, compact selection/demand, cursors, and acquisition state.
- **F1-G5 — Controls layout (`accepted/delete optional machinery`):** remove whole-timeline virtualization from current scope and preserve the current measured/nonvirtualizing layout, one scroll surface, and one selected compact body.
- **F1-G6 — index/deletion closure (`accepted/direct-repair`):** require synchronized-writer plus bulk-import transaction coverage; delete the obsolete migration/registry/triggers/generated SDK surfaces under clean-break policy; prove a fresh supported schema rather than add a compatibility migration.
- **F1-G7 — architecture-determining proof (`converted-to-hard-gate`):** exact selected-sidecar source-cut sentinels move into Gate A after the minimum projection/adapters/reducer exist and before all broader work. Failure blocks the affected path and cannot authorize fallback architecture.

Rejected reviewer candidates: a follow-on legacy cleanup migration, a new event-target/descriptor-span protocol, per-attempt resets of the existing 30-second deadline, fixed arbitrary virtualization-count thresholds, multi-view demand leases, replay, sequencing, polling, FIFO admission, topology failover, and a second reducer.

## Done Ledger

- [x] Preserve V0 and Plans V1–V12 as historical evidence.
- [x] Identify V1–V4 as the reviewed Candidate B core.
- [x] Reject the V5–V12 scope ratchet as implementation authority.
- [x] Consolidate one reduced final implementation plan.
- [x] Close broad review of the previously settled Candidate B architecture.
- [x] Verify latest official Desktop/TUI synchronization source online at `0a601cf334b9a83cc2854108a2b860f25e6e7e8e`.
- [x] Incorporate the bounded Desktop-style synchronization and projection-sufficiency revision.
- [x] Complete the user-authorized six-lane review of only that synchronization delta against digest `2ead298990d00a8f37b6ce00da31a69ddfc3248a5a8de2e059848d289db32394`.
- [x] Consolidate accepted findings into the minimum direct projection, convergence, proof, and ledger corrections without restoring V5–V12 machinery.
- [x] Simplify the consolidated design to latest-Desktop adjacent coalescing and one active synchronization acquisition per Runtime session; remove response-fence machinery and reverse-response proof.
- [x] Complete a multi-agent read-only current-code investigation of whether Decision 1 needs any source-backed OpenCodeAvalonia exception; no exception was established, and hypothetical new tests cannot create one.
- [x] Align request admission and transient transport retry with current Desktop: remove the Runtime FIFO/pending-request model, retain caller-owned demand re-evaluation, and adopt exact bounded L2 retry only for recognized transient failures.
- [x] Fix current history residency to the product model: baseline loads the whole post-compaction live seam, ordinary scrolling never pages history, and selected compact-row expansion is the only user-driven historical body demand.
- [x] Close the source-cut wording gap: no sequence/cut or fallback is authorized, and an exact-sidecar indistinguishable-history result blocks the affected path and returns to planning.
- [x] Close topology and disconnect interpretation: one mutually exclusive adapter is active per Runtime session, no cross-transport synchronization exists, and reconnect uses a fresh stream plus existing authoritative HTTP convergence without replay.
- [x] Complete frozen F1 comprehensive/specialist challenge and consolidate every admitted finding by root mechanism.
- [x] Remediate F1 in one working revision: simplify catalog refresh, remove multi-Control and whole-timeline virtualization scope, lock exact parity/retry/orphan/snapshot/topology semantics, and close schema/generated deletion reach.
- [x] Complete one direct no-subagent targeted consistency review of F1-G1 through F1-G7 and material adjacency; close gate sequencing, coherent refresh publication, invalidation ownership, local attachment ownership, current finite bounds, stale terminology, and UI precedent routing.
- [x] Receive a later explicit implementation prompt.
- [x] Replace product window/range contracts with coherent baseline and selected-region contracts.
- [x] Implement transactional compact metadata, fixed paging/preview, post-commit invalidation, and generated fresh-schema/API output.
- [x] Implement Runtime baseline coordination, catalog-dirty priority, selected-region retirement, attempt-local event overlap, bounded delta accumulation, and one-Control ownership.
- [x] Preserve the existing compact disclosure, copy policy, focus/anchor, one-scroll-surface, and nonvirtualizing layout without adding chrome.
- [x] Delete remaining superseded route/window fixtures and tests.
- [x] Pass exact current-RID source-cut proof for managed and advanced event topologies.
- [x] Rebuild the final exact sidecar and pass full required parent validation.
- [x] Reconcile final docs, validation evidence, and blockers.
- [x] Implement, validate, document, and create local upstream plus final parent handoff commits.
- [x] Complete the user-authorized six-lane production-code-only post-handoff implementation review and record D01–D21.
- [x] Repair D01–D21 without changing Candidate B or adding an excluded alternate path.
- [x] Complete comprehensive production-path Desktop synchronization-parity coverage (22/22 tagged production-path tests).
- [x] Rebuild, revalidate, target-review, and create the replacement local upstream-plus-parent handoff.
- [x] Deep-review the eight persistent Zellij failures without baseline comparison and record their root-mechanism classification.
- [x] Repair SampleHost startup-status ownership plus stable latest-render test settlement, then pass the exact eight, full Zellij, and repeated canonical fast suites.
- [x] Produce the initial D22–D27 remediation candidate without introducing replay, source sequencing, FIFO, polling, fallback, or compatibility.
- [x] Delete the provisional-compaction-row requirement and preserve the existing completed-region disclosure without replacement chrome.
- [x] Complete the user-authorized six-lane post-candidate production-source review and consolidate its thirty raw observations into fourteen root mechanisms and the fixed C1–C6 closure ledger.
- [x] Close C1–C6 in one uninterrupted implementation run: sidecar truth, one coordinator, one event lifecycle, one reducer, presentation lifecycle, and deletion.
- [ ] Rebuild and validate the exact selected sidecar, production synchronization paths, Controls projection, snapshots, generated output, and canonical solution.
- [x] Create the replacement clean local handoff: upstream `1636d0bd185b90ed282e130d95c4dcf950a50866`, parent commits through predecessor `b0aece4e3d0aa3e0c0dec0b65f52121893642619`, and the commit containing this final reconciliation; both retained worktrees are clean and local-only.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Six-lane synchronization-delta review | complete against one frozen digest; receipts recorded below | findings consolidated without product mutation | no bypass |
| Decision 1 current-code investigation | complete | exact Desktop identity-key coalescing is retained without an embedded-status or event-family exception | six-agent read-only review of current producers, transports, consumers, contracts, existing tests, and docs; the apparent task-lifecycle counterexample failed the combined eligibility-and-adjacency gate |
| Desktop request admission and transport retry parity | complete | no FIFO/busy polling; L2 is per idempotent GET inside the aggregate 30-second deadline; writes never retry | focused retry, cancellation, reconnect, fast, and slow proof passed |
| Current-seam residency and history demand | complete | baseline and catalog-invalidated refresh atomically publish full metadata catalog plus every ordinary post-compaction message; ordinary scrolling has no HTTP demand; only selected compact-region expansion loads historical bodies | Gate B2 and slow rendering/scroll proof passed |
| Source-cut sentinel disposition | closed: hard-stop proof only | no sequence, watermark, replay, fallback, or second reducer is authorized | an exact indistinguishable-history result blocks only the affected path and requires a later explicit planning decision; no implementation-run bypass |
| Topology and disconnect parity | complete | one mutually exclusive adapter feeds shared active-session/catalog facts; managed child lanes remain managed-only; fresh-stream/no-replay is Desktop parity while authoritative reconnect baseline is retained OCA behavior | exact selected-sidecar sentinel passed both adapters; all slow proof passed |
| Compact catalog simplification | adopted from user authority after F1 and consistency-reviewed | targeted neighborhood protocol and canonical event targets deleted; one post-commit invalidation drives full metadata reload plus coherent ordinary current-seam publication | Gate B1/B2 provide executable proof |
| Presentation/layout simplification | complete locally | one Control per Runtime, one open region, bounded presentation snapshot state, current nonvirtualizing layout, no process-global Runtime registry | focused ownership/lifecycle plus all slow rendering/scroll proof passed; Windows operator proof remains separate |
| Technical limits L4–L6 | complete | 50 descriptors per catalog page with no total cap; normalized 80-code-unit persisted preview; preserved 2,048-entry/1,024-code-unit/8 MiB snapshot envelope | upstream paging/preview and parent snapshot boundary tests passed |
| F1 comprehensive review wave | complete against frozen digest `1ecf2418bc23f844107ed9eea6a150f1e515f7bac03106c0c2099ee2f5b998a9` | seven root groups remediated; no fallback architecture admitted | direct targeted consistency review complete; no broad follow-up wave |
| Consolidated remediation verification | complete by direct no-subagent consistency review | at that planning point, implementation handoff required a later explicit prompt; that prompt and source closure subsequently completed | no proof obligations were executed in planning mode |
| Product implementation authorization | complete | direct implementation completed in the assigned task worktree | no bypass |
| Gate A deterministic and artifact proof | complete | selected adapters, baseline write closure, overlap, delta, retirement, and held-event source-cut behavior passed through both exact current-RID topologies | no fallback or source sequence admitted |
| Gate B1 metadata/schema/API proof | complete | paging, preview, import transaction/rollback, post-commit invalidation, session cascade, generated fresh schema, and generated API deletion passed focused tests and clean regeneration | no compatibility migration |
| Gate B2 Runtime integration proof | complete | coherent invalidation replacement, selected-scope retirement, prompt overlap, delta convergence, reconnect write closure, lifecycle ownership, fast suite, and all-slow proof passed | no polling/fallback |
| Windows visual/lifecycle proof | operator-owned, not run | visible Windows acceptance remains unproved | no WSL substitute |
| Pre-existing Runtime/test candidate in worktree | preserved unrelated evidence during planning | was not staged or extended during planning; the later authorized implementation replaced or deleted only reached in-scope mechanisms | none |
| Post-handoff production-code review | initial targeted review `session-id-0057` admitted five direct repairs; targeted verifier `session-id-0056` admitted the remaining D05 external-cancellation mask and five stale current-doc claims, then verified both repairs clean | no remaining targeted findings | no bypass |
| Desktop synchronization parity inventory | passed 22/22 through production Runtime/coordinator/reducer with thin managed/advanced adapter cases | borrowed Desktop semantics have executable production-path coverage | no helper-only substitution |
| Canonical solution fast route | two consecutive final serialized runs pass all projects: Core 34, Runtime 1,345 with 12 existing skips, Controls 544, DebugHost 86, Zellij 327, LSP Broker 13, Live Smoke 24 | repository-wide fast proof is green; an earlier unrelated Zellij compositor ownership initialization failure passed exact rerun before both green canonical runs | no suppression or out-of-scope mutation |
| Zellij eight-failure deep review | `session-id-0055` complete; UI precedent `session-id-0054` complete; exact eight 8/8 and full project 327/327 pass | one direct SampleHost status repair, stable latest-generation helper, eight reached tests, and one same-mechanism workspace-removal sibling repaired; no new UI or Candidate B core architecture | no baseline comparison, retry, timer, status framework, or harness replacement |
| D22–D27 initial production-source review | six read-only lanes complete; owner synthesis produced the initial remediation candidate | superseded as a completion claim by the later C1–C6 closure review; final C1 upstream source is `1636d0bd185b90ed282e130d95c4dcf950a50866` | no provisional row, replacement framework, replay, sequence, FIFO, polling, fallback, or compatibility admitted |
| C1–C6 closure review | six production-source lanes complete; receipts and consolidated source evidence are recorded in the implementation-gap ledger | source closure is implemented; no current build/test/artifact claim exists | no additional broad review or C7 |
| Upstream typecheck | known baseline remains: Core 1 unrelated error; Opencode 12 unrelated errors | focused upstream tests, exact sidecar build, and clean SDK regeneration provide candidate source/artifact proof | no typecheck-error suppression |

## Current Handoff

C1–C6 source closure and the clean local upstream-plus-parent handoff are complete. Executable, exact-artifact, and Windows-native visual/lifecycle proof remain `not run` by instruction, and publication was not requested. Do not reopen architecture planning or create C7 from this closed ledger.

## Bounded Synchronization Revision Record

- Latest official `dev` was resolved online before editing; the inspected immutable snapshot is `0a601cf334b9a83cc2854108a2b860f25e6e7e8e`.
- Desktop is not treated as defective. Its current complete-update, event-barrier, request-attempt, tombstone, delta-base, accumulated-value, and partial/exact catch-up behavior is the primary precedent.
- The earlier identity-only update plus event-triggered GET design was rejected because it removed the complete live part value that establishes Desktop's delta base. Current official complete update/removal/delta facts are now the ordinary reducer input; the selected extension adds only compact-catalog invalidation.
- Six fresh read-only lanes reviewed only the new synchronization delta at digest `2ead298990d00a8f37b6ce00da31a69ddfc3248a5a8de2e059848d289db32394`: `session-id-0082`, `session-id-0081`, `session-id-0080`, `session-id-0079`, `session-id-0078`, and `session-id-0077`.
- Duplicate findings were consolidated into direct contract/order, parent-child/delta lifetime, focused-proof, exact-sidecar, and review-ledger corrections. The initial local response-fence proposal was then deleted in favor of latest-Desktop adjacent coalescing and one active transcript acquisition per Runtime session. Optional selector frameworks, universal journals, broad matrices, correctness retries, busy polling, and pre-adopted source cuts were rejected.
- Six read-only Decision 1 lanes inspected selected-sidecar production/order, managed Global Hub, advanced per-session SSE, Runtime reduction/notifications, Core/Controls/task-tool consumers, and current contracts/tests/docs: `session-id-0076`, `session-id-0075`, `session-id-0074`, `session-id-0073`, `session-id-0072`, and `session-id-0071`. Follow-up source challenges rejected the only apparent task-lifecycle counterexample because no current route proved both event eligibility and same-batch adjacency. Decision 1 is closed with exact Desktop identity-key coalescing, no embedded-status exception, and no fallback or extra synchronization.
- A later direct online check at the same immutable Desktop SHA inspected `packages/app/src/context/server-session.ts` and `packages/core/src/util/retry.ts`. Desktop shares equivalent in-flight work, does not maintain a FIFO of distinct message-load requests, and retries recognized transient transport failures at most three total attempts with 500 ms and 1,000 ms waits. L1/L2 adopt that boundary within the existing aggregate .NET operation deadline; retained semantic state replaces queued request objects, and retry never acts as busy polling or correctness fallback.
- Explicit product clarification removed viewport-driven ordinary history demand: baseline hydrates the complete post-compaction live seam, and the one selected compact row is the only user-driven historical body acquisition. This narrows L1 reevaluation to baseline lifecycle and selected-descriptor state rather than queued page requests.
- Gate A proves the fixed selected catalog-invalidated route, adapters, and convergence kernel before broader work; Gate B1 proves transaction-integrated index/publisher truth, and Gate B2 proves authoritative coherent catalog/current-seam refresh. The source-cut sentinel is a hard-stop proof only: no server sequence/cut or fallback is authorized by this plan.
- Final interpretation cleanup records that the two event topologies are mutually exclusive adapters, never simultaneous streams requiring synchronization, and that disconnect recovery follows Desktop's fresh-stream plus authoritative-refresh model without replay.
- Frozen F1 received comprehensive, Desktop-parity, sidecar/index, managed topology, advanced topology, Core/Controls, and validation/deletion reviews: `session-id-0070`, `session-id-0069`, `session-id-0068`, `session-id-0066`, `session-id-0065`, `session-id-0064`, and `session-id-0063`. Incomplete Runtime lane `session-id-0067` was replaced by complete independent lane `session-id-0062`.
- F1 findings were consolidated once into F1-G1 through F1-G7. The owner rejected compatibility migration, targeted catalog-repair protocol, canonical event-target expansion, per-attempt deadline enlargement, multi-view leases, whole-timeline virtualization, replay, FIFO, and fallback candidates; this revision adopts the direct simplified routes recorded above.
- A final user-directed no-subagent consistency review read the complete consolidated artifact and directly checked current source precedent for catalog batching, compact-summary preview production, and snapshot presentation envelopes. It split the impossible combined Gate B ordering into B1/B2, required coherent catalog/current-seam publication, aligned live import/replay invalidation ownership, narrowed attachment enforcement to one Control per Runtime without a global owner registry, recorded L4–L6, removed stale `replacement refresh` terminology, and added the required bounded UI precedent checkpoint. No broader architecture or review wave was reopened.
- V5–V12 remain historical evidence only. No product implementation, executable validation, staging, or commit occurred during this consolidation.
