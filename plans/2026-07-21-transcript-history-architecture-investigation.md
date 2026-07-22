# Transcript History Architecture Investigation Handoff

Date: 2026-07-21

Status: active architecture investigation and conversation handoff. The compaction disappearance/fault mechanism is proven, but no replacement architecture is selected. Do not implement the earlier revision-fenced design or the uncommitted idle-barrier candidate until this investigation chooses the least-complex model that preserves current archive requirements.

## Resume Here

- Worktree: `/home/operator/source/repos/worktrees/event-runtime-convergence-plan`
- Parent branch: `ai/event-runtime-convergence-plan`
- Upstream branch retained for any later authorized source work: `avalonia/event-runtime-convergence-plan`
- Read this file first, then read `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md` for incident proof.
- Treat `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md` as the detailed design for **Candidate A**, not current implementation authority.
- The user explicitly requested continued design discussion and investigation before implementation.

## Goal

Decide whether OpenCodeAvalonia needs a revision-fenced, repeatedly replaced authoritative transcript window at all, or whether it can use the simpler upstream shape:

1. persisted normal message pages;
2. an event-driven live tail;
3. a small sidecar-owned compact-region index for efficient discovery after restart; and
4. Runtime/Controls-owned collapse, virtualization, and row-local historical loading.

The chosen design must preserve current required compaction-region behavior without reintroducing polling, unbounded history hydration, stale snapshot overwrite, or control-side guesses about sidecar persistence.

## Plain-English Problem Statement

There are two independent input channels:

- SSE events say what is changing live; and
- HTTP reads return a snapshot or page of persisted state.

The current OpenCodeAvalonia compaction path repeatedly downloads a special authoritative transcript window while live events continue arriving. The two channels do not currently expose a common cut. An older or differently timed window can therefore overwrite state established by newer events.

The previous replan assumed the special window must remain and selected source revision numbers as the correct synchronization mechanism. Later discussion identified a more fundamental question: **could the special replace-the-current-window model be removed instead?** If normal persisted message pagination plus a compact-region index satisfies the product, most of the cross-channel replacement problem disappears.

## Corrected Shared Understanding

### Upstream already persists and reopens conversations

OpenCode TUI and Desktop are not ephemeral clients. They save and reopen sessions and messages through ordinary session/message APIs. OpenCodeAvalonia did not add basic conversation persistence or restart recovery.

The custom behavior added for OpenCodeAvalonia is richer:

- a bounded `transcript_window` aggregate;
- body-free archive descriptors;
- explicit compacted-range recall;
- current-tail turn facts;
- exact predecessor-summary continuity; and
- repeated authoritative window replacement after structural events.

The architecture question is about that richer archive/window model, not whether conversations survive restart.

### OpenCode compaction and UI collapse are different concerns

OpenCode compaction changes model context by producing a summary and moving forward from older conversational material. That is durable semantic behavior, not merely a visual fold.

The UI does not necessarily need the sidecar to materialize and repeatedly replace a complete display window. A sidecar can remain authoritative for persisted messages, compaction boundaries, summary identity, and compact-region metadata while Runtime/Controls own:

- which pages are resident;
- collapsed versus expanded presentation;
- virtualization;
- row-local loading; and
- release of materialized archive bodies.

### Efficient restart does not require loading all history

Without metadata, a client might need to page through all history to discover every compacted region. That is not required if the sidecar exposes a small region catalog/index containing stable boundaries and page/range references. Runtime could fetch that catalog plus only the recent message page at startup, then load old bodies on demand.

A sidecar-owned compact-region index therefore remains useful even if the current transcript-window replacement model is removed.

### Why not force everything through one channel?

An event-only client still needs a baseline for startup, restart, reconnect after a gap, and history loaded before the client existed. Making events the only channel would require a durable replay protocol and cursor lifecycle that current scope does not need.

A snapshot-only client would lose low-latency streaming or reintroduce polling.

The simpler objective is not literally one transport. It is to keep the mutable live tail event-driven, keep historical pages/catalog facts bounded and mostly immutable, and define one deterministic cut only where a live HTTP hydration can overlap events.

### Event Edge was directionally correct

Both upstream TUI and Desktop are event-driven after hydration. The Event Edge refactor was therefore not unnecessary. It removed broad refresh dependence and moved direct facts onto their natural event path. The defect is that OpenCodeAvalonia retained a second mutable authoritative transcript-window replacement without a reliable event/snapshot cut.

## Confirmed Incident Mechanism

The exact incident remains authoritative and is not reopened by this architecture question:

1. the sidecar completed compaction and returned one current message plus one complete archive descriptor;
2. synchronized message/part events were already queued but not yet applied by C# Runtime;
3. Runtime concurrently fetched and merged the HTTP transcript window;
4. its local revision did not reflect those queued events;
5. the merge removed or archived a message still needed by a queued part event;
6. the queued part event then found no owning message and faulted the Runtime subscriber; and
7. Controls received a stale descriptor window and correctly rendered no `Compacted` row.

This proves that the current heuristic replacement merge is unsafe. It does **not** by itself prove that revision-fenced replacement is the only acceptable architecture.

Sanitized evidence, failed candidate history, exact component ownership, and validation history remain in `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`.

## Medium Upstream Client Investigation

This investigation was intentionally bounded. It traced the state acquisition and live-update paths used by TUI and Desktop; it did not attempt a whole-upstream audit.

### TUI: normal message hydration plus explicit in-flight event protection

Relevant code:

- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sdk.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/event.ts`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync-v2.tsx`
- `upstream/opencode/packages/opencode/test/cli/cmd/tui/sync-live-hydration.test.tsx`
- `upstream/opencode/packages/opencode/test/cli/tui/sync-v2.test.tsx`

Observed shape:

1. TUI listens to global events and ignores the companion `sync` envelope.
2. The established message model hydrates at most 100 recent messages through `session.messages(...)`.
3. During that HTTP hydration, it tracks message and part identities touched by live events.
4. When the response arrives, touched live values/removals win over stale response values; event-only rows are retained inside the bounded 100-message window.
5. Tests specifically prove that stale hydration cannot erase streamed text, resurrect a removed message and its parts, or discard a live row added while hydration is in flight.
6. The newer `SyncV2` path uses a clearer protocol: begin buffering session events, capture the pre-hydration state, load the snapshot, install it, then replay buffered events. Event ids are deduplicated.
7. After hydration, the TUI primarily follows events rather than repeatedly replacing the transcript with an archive/window aggregate.

Conclusion: TUI synchronization is not merely a timing guess. It establishes a deterministic local cut around one bounded hydration request. It does not use source revision numbers, but its scope is simpler than OpenCodeAvalonia's current repeated transcript-window replacement.

Revision numbers could strengthen TUI reconnect and repeated-snapshot proof, but they are not automatically better for its current narrow hydration lifecycle. Exposing them is more than copying one field: normal route schemas/SDKs must carry the value, reset/generation behavior must be defined, and each client must decide when a snapshot covers or supersedes an event. TUI's existing tested buffer/touch model avoids that complexity for the race it currently owns.

### Desktop: shared web app, paged messages, direct event reduction

Relevant code:

- `upstream/opencode/packages/desktop/src/renderer/index.tsx`
- `upstream/opencode/packages/app/src/context/server-sdk.tsx`
- `upstream/opencode/packages/app/src/context/server-sync.tsx`
- `upstream/opencode/packages/app/src/context/directory-sync.ts`
- `upstream/opencode/packages/app/src/context/global-sync/event-reducer.ts`
- `upstream/opencode/packages/app/src/pages/session.tsx`

Observed shape:

1. Desktop embeds the shared `@opencode-ai/app`; the Electron renderer does not own separate transcript convergence.
2. The shared app fetches ordinary paginated `session.messages(...)` data, initially 80 messages and then older pages in batches of 200 using a cursor.
3. It applies message/part update, delta, and removal events directly into its local store.
4. It merges locally optimistic submitted messages into fetched pages until the server confirms them.
5. It batches/coalesces selected events for rendering efficiency, reconnects the event stream, refreshes broad state on connection events, and refreshes stale cached first pages by age.
6. It ignores the companion `sync` envelope and does not use transcript event sequence as a message-page fence.
7. No TUI or Desktop consumer of OpenCodeAvalonia's custom `transcript_window`/archive-recall contract was found.

Conclusion: Desktop can reopen and page backward through persisted history, but it does not implement the same sidecar-authoritative archive-window replacement model. Its normal page/event model has partial protections and may still permit a transient stale-page race, but it does not have the exact OpenCodeAvalonia compaction failure surface because it does not replace its live transcript with the custom compacted window.

## Separate The Concerns

The next investigation must not treat these as one mechanism:

| Concern | Required owner/fact |
| --- | --- |
| Durable sessions/messages across restart | Already upstream-owned persistence |
| Model-context compaction and summary | Upstream/sidecar semantic authority |
| Efficient discovery of compacted regions | Likely sidecar-owned index/catalog |
| Which history pages are resident | Runtime ownership |
| Collapse/expand and virtualization | Controls/Runtime presentation ownership |
| Live current-tail updates | Event-driven Runtime replica |
| Historical body loading | Bounded row-local HTTP read |
| Snapshot/event cut during a mutable read | Explicit buffer/replay or source revision, only where that overlap still exists |
| Runtime-owned optimistic/terminal rows | Runtime-local overlay, never sidecar history authority |

## Candidate A: Revision-Fenced Authoritative Window

Detailed design: `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md`.

Shape:

- keep `transcript_window` as the authoritative bounded base;
- expose synchronized EventV2 `seq` on normal event deliveries;
- relate event `seq` to `(sourceGeneration, windowRevision)`;
- retain durable-event, ephemeral-delta, optimistic, and Runtime-owned overlays;
- install/retire state by source revision; and
- make reconciliation results revision-identifying and success/failure total.

Benefits:

- mathematically identifies which synchronized events a window contains;
- handles repeated mutable window replacement, reconnect, and queued events;
- preserves current sidecar-authoritative archive model.

Costs:

- changes upstream event envelopes and SDK/runtime parsing;
- requires generation/reset semantics and strict revision comparison;
- requires a layered Runtime replica and typed reducer dispositions;
- retains repeated whole-window materialization and its state machine; and
- may solve complexity created by an architecture the product does not need.

Candidate A remains valid if repeated authoritative current-window replacement is a binding requirement. It is no longer selected merely because the current merge is broken.

## Candidate B: Paged Persisted Log Plus Compact-Region Index

Provisional shape to investigate:

### Sidecar owns durable facts

- ordinary persisted messages and normal cursor pagination;
- compaction execution and persisted summary messages;
- a small compact-region catalog/index;
- stable region identity and immutable completed-region boundaries;
- exact summary/marker identities needed by projection;
- bounded range/page retrieval for expanded history; and
- enough catalog metadata to discover all regions after restart without scanning all message pages.

Potential catalog facts, subject to evidence rather than preselection:

- source/session generation;
- stable archive/region id;
- completion state;
- first/last or boundary message identities;
- compaction marker identity;
- summary message identity;
- predecessor-summary relationship;
- message/turn counts;
- bounded range or page cursor references; and
- an optional catalog revision only if catalog replacement/concurrent mutation needs one.

No field list is an adopted public contract yet.

### Runtime owns residency and the live tail

- subscribe before hydration;
- hydrate one recent normal message page;
- use TUI-style buffering/replay or an equivalent deterministic cut for events arriving during that page read;
- apply later message/part/removal events directly;
- retain optimistic and Runtime-owned rows separately;
- fetch the small region catalog on startup/reconnect and named compaction edges;
- load historical bodies only after explicit expansion; and
- release materialized history under existing bounded ownership rules.

### Controls owns presentation

- project one collapsed row per completed region;
- virtualize the normal transcript/history page collection;
- request older pages or one region body on demand;
- keep active actions unavailable in recalled history; and
- preserve existing nested rendering, copy, expansion, and drain semantics where still required.

Benefits:

- aligns with upstream TUI/Desktop's normal persisted message APIs;
- avoids repeatedly replacing live transcript state with a separate aggregate;
- keeps UI virtualization where it belongs;
- retains fast restart through a small sidecar index; and
- may delete much of the heuristic snapshot merge, pending settlement, and retry machinery.

Costs/questions:

- must prove ordinary message pagination retains every body required after repeated compaction;
- must prove compaction does not delete or rewrite history in a way that normal pages cannot safely expose;
- must define region boundaries without forcing Runtime to scan all pages;
- must preserve exact predecessor-summary and current-tail projection behavior or explicitly simplify the requirement;
- must determine reconnect behavior if events were missed; and
- may still need a narrow cut/version for the recent page or mutable region catalog.

## Candidate C: TUI-Style Cut As A Local Mechanism

Buffering/replaying events around an HTTP read is a mechanism, not necessarily a whole architecture.

It may be sufficient when:

- the event listener is active before the request starts;
- every relevant event during the request is captured in order;
- the response is installed once;
- captured events are replayed afterward;
- reconnect/loss is handled by a fresh bounded hydration; and
- historical regions are immutable and do not compete with the live tail.

It is not sufficient by itself when:

- a response can represent events accepted before buffering began but not yet delivered;
- the stream can reconnect with an unobservable gap;
- multiple independently mutable snapshots replace the same state; or
- the client must prove which removals/archives a response includes.

Candidate C is likely a component of Candidate B. It is not a return to busy/idle/content guessing.

## Does A Region Index Require Full Revision Fencing?

No.

A region index requires stable identities, boundaries, and a clear mutation contract. If completed regions are immutable and catalog updates are additive, Runtime may only need idempotent region ids plus a bounded refresh after a named compaction/reconnect edge.

A small catalog revision could still be useful, but that is materially different from requiring every transcript event and every current-window snapshot to share one revisioned replica.

Full source revision fencing becomes necessary only if the selected architecture continues to replace mutable live state with snapshots that overlap the event stream and cannot be deterministically cut by listener-first buffering/replay.

## Current Recommendation

Investigate Candidate B first because it may remove the mechanism that repeatedly failed. Keep Candidate A as the proven stronger fallback if current archive requirements cannot be met with ordinary pages plus a region catalog.

Do not select Candidate B merely because it sounds simpler. Promote it only after proving the sidecar storage/page behavior and all current required consumers. Conversely, do not implement Candidate A merely because the needed source sequence already exists internally.

## Required Investigation Before Selection

### 1. Prove persisted message semantics across compaction

Trace producer/storage behavior through:

- message persistence tables/repositories;
- compaction summary and prune writers;
- normal `session.messages` pagination;
- `TranscriptWindowProjection` and `SessionTranscriptIndex`; and
- compacted-range recall.

Answer with code evidence:

1. Are pre-compaction ordinary messages retained indefinitely, deleted, rewritten, or hidden?
2. Can normal pagination retrieve them after one and multiple compactions and after restart?
3. Are message ids/order/cursors stable enough for virtualized history?
4. Which facts exist only in `transcript_window` or compacted-range recall?

### 2. Inventory current required archive consumers

Map each current requirement from producer to Controls outcome:

- one row per non-overlapping completed region;
- summary preview;
- exact region expansion;
- turn/working projection inside recalled bodies;
- predecessor source-summary continuity for region N>0;
- current tail after manual and automatic compaction;
- copy-only recalled messages;
- one materialized archive per control/process generation;
- snapshot import/reprojection behavior;
- repeated compaction Live Smoke expectations; and
- bounded resident memory.

Classify each as:

- binding current requirement;
- current implementation detail that can be simplified; or
- historical/future-only behavior.

### 3. Compare end-to-end state machines

For Candidate A and Candidate B, draw startup, live prompt, streaming, compaction, region expansion, reconnect, session switch, reset, and disposal paths. Count ownership/state surfaces rather than files.

Candidate B wins only if it can remove the repeated authoritative-window merge and materially reduce state/lifetime complexity without weakening current accepted behavior.

### 4. Decide the minimum synchronization cut

For every remaining HTTP read that can overlap live events, state exactly one rule:

- immutable/history-only read needing no event merge;
- listener-first buffer/install/replay;
- source-revision fence; or
- affected-path blocker if the source cannot provide an honest cut.

Do not mix local revision, idle, pending-id disappearance, descriptor presence, content length, retries, or delays as freshness proof.

### 5. Produce one selected implementation plan

After the evidence closes the questions above:

- select A, B, or a minimal combination;
- list deleted/superseded machinery;
- update controlled contracts/docs directly;
- define focused deterministic proof;
- identify exact selected-sidecar artifact proof; and
- only then request/accept implementation authorization.

## Closed Acceptance Set For The Investigation

The investigation is complete when it can answer, with source references:

1. whether normal message pages retain all required historical bodies across repeated compaction/restart;
2. whether a compact-region catalog can replace the current `transcript_window` for archive discovery;
3. which exact current behavior would be lost or changed by Candidate B;
4. which synchronization mechanism remains for startup, reconnect, live tail, and catalog refresh;
5. why the chosen route is materially simpler or why the stronger revision replica is necessary; and
6. what current code/endpoints/tests/docs can be deleted, retained, or reshaped.

## Preserved Failed-Strategy And Validation State

- Committed parent repair `87a45b81` fixed the settled zero-pending case but is incomplete.
- Documentation commit `ce1102e0` preserved the earlier compaction-region root cause.
- The uncommitted Runtime/test candidate adds an upstream-idle barrier and deterministic regression. It is evidence only, unvalidated after the source edit, and rejected as a final design.
- Prior proof for `87a45b81` remains scoped to that candidate: focused Runtime 3/3, focused Controls 1/1, solution build with no warnings/errors, fast suite 2,400 passed with 12 expected skips, and `Risk=RuntimeSidecar` 64/64.
- The deterministic latest-incident regression failed against `87a45b81` as intended by observing Runtime `Faulted` after the late part update.
- No product test/build/sidecar/Live Smoke/Windows proof applies to either new architecture candidate.
- Live Smoke remains 6/50 authorized prompt submissions consumed; do not spend more before deterministic and exact-sidecar proof of a selected candidate.

## Decisions For Review

- **Adopted:** the current heuristic transcript-window merge is unsafe and must not receive another incremental condition.
- **Adopted:** preserve event-driven live updates; Event Edge was the correct direction, but its snapshot interaction is incomplete.
- **Adopted:** upstream already persists/reopens conversations; persistence alone does not justify the custom archive-window model.
- **Adopted:** sidecar authority for durable compaction facts does not imply sidecar ownership of UI virtualization or repeated current-window replacement.
- **Adopted for investigation:** evaluate paged normal history plus a small compact-region index before selecting full revision fencing.
- **Proposed, not adopted:** Runtime/Controls own page residency, virtualization, and collapse while sidecar owns persisted history and region metadata.
- **Candidate only:** EventV2 `seq` plus `windowRevision` as the full live replica authority.
- **Rejected:** treating TUI hydration protection as hand-wavy; it has explicit buffering/touch tracking and focused race tests.
- **Rejected:** claiming Desktop/TUI cannot reopen sessions or load history.
- **Rejected:** implementing from this discussion before the persistence/page/index evidence is complete.

## Limits, Alternate Paths, And Safe Defaults

- No new numeric limit is adopted by this investigation. Existing TUI page sizes are evidence, not OpenCodeAvalonia design choices.
- Current OpenCodeAvalonia bounded payload, transcript, archive ownership, and transport limits remain unchanged until a selected plan explicitly revisits them.
- TUI-style buffer/install/replay is a candidate primary synchronization mechanism for bounded hydration, not a defect fallback.
- Revision fencing remains a candidate primary mechanism if mutable snapshot replacement remains necessary.
- Narrow operating assumption remains one repo-selected custom sidecar, one Runtime subscriber per active session, and current-RID first-RC scope.
- Official/ambient sidecars, multi-writer Runtime state, compatibility adapters, event replay services, periodic polling, and broad per-event refresh remain excluded.

## Done Ledger

- [x] Preserve both complete incident chains and failed repair history.
- [x] Trace the existing EventV2 sequence to transcript `windowRevision` and prove normal event envelopes omit it.
- [x] Inspect TUI normal sync and SyncV2 hydration/event race handling.
- [x] Inspect the focused TUI tests proving live updates/removals survive stale hydration.
- [x] Inspect Desktop's shared-app message pagination, event reduction, optimistic merge, reconnect, and stale-page refresh shape.
- [x] Confirm TUI/Desktop persist and reopen ordinary sessions rather than using the custom transcript-window contract.
- [x] Separate durable compaction facts, archive discovery, page residency, UI virtualization, live-tail convergence, and historical recall.
- [x] Reopen architecture selection and preserve revision fencing as Candidate A.
- [ ] Prove normal persisted message-page behavior across repeated compaction and restart.
- [ ] Inventory every binding current archive consumer and classify removable implementation detail.
- [ ] Compare Candidate A and Candidate B state/lifecycle complexity end to end.
- [ ] Select the minimum synchronization mechanism for each remaining mutable HTTP/event overlap.
- [ ] Write the selected implementation/proof plan.
- [ ] Implement; not authorized by this handoff.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Architecture selection | intentionally open | no revision-fence or paged-history implementation may be called current direction yet | none; complete the source-backed investigation |
| Uncommitted Runtime/test candidate | preserved, unstaged, unvalidated, rejected as final | useful deterministic evidence but unsafe to commit as product repair | do not stage; replace only after architecture selection |
| Exact selected-sidecar proof | not run for either architecture | no runtime/artifact acceptance claim exists | required after an exact upstream/parent candidate exists |
| Real-provider repeated-compaction smoke | deferred at 6/50 prompts consumed | no new provider evidence should drive architecture selection | deterministic/source proof first |
| Windows SampleHost proof | operator-owned and not run for a future candidate | final original-host scenario remains unverified | WSL proof cannot replace it |
| Persistent false-busy/close-blocked symptom | separate incident class | excluded unless new evidence joins it to this mechanism | none |

## Next Action For A New Conversation

Continue in read-only investigation mode from this file. First trace ordinary message persistence/pagination through one and repeated compactions, then determine whether every current archive descriptor/recall requirement can be served by a small sidecar region catalog plus normal paged messages. Do not edit product code or adopt either architecture until that producer-to-consumer map is complete.

## Relevant Files

### Current OpenCodeAvalonia mechanism

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `docs/reference/transcript-projection.md`
- `docs/reference/control-contract.md`

### Sidecar transcript/archive mechanism

- `upstream/opencode/packages/core/src/event.ts`
- `upstream/opencode/packages/core/src/session/projector.ts`
- `upstream/opencode/packages/core/src/session/transcript-window.ts`
- `upstream/opencode/packages/opencode/src/session/transcript-window.ts`
- `upstream/opencode/packages/opencode/src/session/transcript-index.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/session.ts`
- `upstream/opencode/packages/opencode/src/event-v2-bridge.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/event.ts`

### Upstream client comparison

- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sdk.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/event.ts`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/sync-v2.tsx`
- `upstream/opencode/packages/opencode/test/cli/cmd/tui/sync-live-hydration.test.tsx`
- `upstream/opencode/packages/opencode/test/cli/tui/sync-v2.test.tsx`
- `upstream/opencode/packages/desktop/src/renderer/index.tsx`
- `upstream/opencode/packages/app/src/context/server-sdk.tsx`
- `upstream/opencode/packages/app/src/context/server-sync.tsx`
- `upstream/opencode/packages/app/src/context/directory-sync.ts`
- `upstream/opencode/packages/app/src/context/global-sync/event-reducer.ts`
- `upstream/opencode/packages/app/src/pages/session.tsx`

### Evidence and candidate designs

- `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`
- `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md`
- `plans/2026-07-21-compaction-incident-trace-implementation.md`
