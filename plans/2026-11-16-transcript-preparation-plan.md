# Transcript preparation before presentation

Status: **Implementation-ready draft (unversioned)**. Ordinary planning; no product changes or runtime validation. A later explicit implementation request is required.

## Request and authority

Investigate startup visual juggling and place transcript folding, preparation, and cache ownership at the earliest correct shared boundary. Produce one concrete plan, not another display-time workaround. Preserve responsive tab switching, Working/compaction semantics, selection/scroll/disclosure behavior, independent background activity, bounded memory, and reliable disposal.

User clarification: **responsiveness is a hard constraint**. Show lightweight transient loading content within the affected pane while background preparation runs, then replace it with prepared transcript content. Do not block the UI, unrelated panes, tab switching or operator actions in order to achieve a stable first transcript frame.

Current source baseline: `a2fdc72c7f1a89eebe88463b74b4252a46142227`; selected upstream: `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`.
Workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-transcript-preparation`, branch `ai/transcript-preparation`.
Previous materialization work is completed evidence in `docs/architecture/transcript-materialization.md`, not an unfinished implementation assignment.

## Conclusion and evidence

The reported cold/warm difference makes sense, but **Working folding is already before binding**. The missing boundary is **content preparation and first presentation readiness**, not another compaction algorithm. Source establishes a concrete cause of changing geometry; it does not establish which frames dominated the user's desktop symptom.

Paths abbreviated below as Controls/Runtime/Core are under their corresponding `src/OpenCodeAvalonia.*` directories.

| Mechanism | Source-backed finding |
| --- | --- |
| Native acquisition | `upstream/opencode/packages/core/src/session/history.ts:373-456` reads the current window, descriptors and watermark transactionally. `Runtime/OpenCodeRuntimeSession.cs:240-303` subscribes first and reconciles buffered events before baseline publication. Startup does not fetch archived bodies. |
| Completion and grouping | `Runtime/OpenCodeRuntimeSession.NativeHistory.cs:201-223` supplies persisted-completion eligibility. `Controls/OpenCodeControlViewModel.SemanticProjection.cs:57-175` folds user intervals before `OpenCodeControlViewModel.cs:1600-1638` applies rows. No normal settled-baseline raw-children-then-collapse path was found. |
| Cold Markdown | `Controls/OpenCodeControlViewModel.Rendering.cs:115-129` schedules parsing during render-state construction and returns empty content on a miss. `OpenCodeMessageRenderState.cs:285-309` binds it; `OpenCodeControlViewModel.cs:1933-1954` inserts the row. Later `OpenCodeMessageViewItem.cs:82-99` changes its blocks/height. Warm accepted caches avoid this initial miss. |
| Completion amplification | `Controls/OpenCodeControl.axaml.cs:475-488` updates the specific row and then queues a whole Transcript sync for each accepted Markdown completion. Cold arrivals can therefore cause repeated projection/reconciliation and viewport work even though the source topology did not change. |
| Demand hidden in getters | `Controls/OpenCodeTranscriptDetailViewItems.cs:72-83` constructs Working children from `Messages`. The getter is reached by bindings, lookup, diagnostics, expansion export/reset and action decoration, not just clicks (`OpenCodeControlViewModel.cs:914-925,1018-1096,1237-1267,2170-2191,2440-2447`; `OpenCodeControlViewModel.Diagnostics.cs:55-71`). Selected-history `ApplySelectedRegion` separately groups and constructs rows (`OpenCodeTranscriptDetailViewItems.cs:211-250`). |
| Input coherence | `Core/OpenCodeContracts.cs:1467-1515,1646-1662` exposes separate properties and change flags. `Runtime/OpenCodeRuntimeSession.cs:547-572` assigns them under its private writer lock; Controls reads them independently. `Changed` is neither an immutable revision nor render readiness. Capturing these repeatedly during asynchronous preparation would be incorrect. |
| Startup exposure | `Controls/OpenCodeControl.axaml.cs:804-819` finishes runtime binding before Background transcript catch-up (`OpenCodeControl.SessionLifecycle.cs:648-778`). Existing startup overlay release follows runtime state, not prepared content (`OpenCodeControl.StartupOverlay.cs:57-89`). It must not be treated as a presentation barrier. |
| Host mounting | Zellij restores shell identities, then mounts placeholders/controls and starts runtimes on independent timelines (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:242-331,2961-2987,4862-4968,6004-6096`). Hydration completion means mounted, not transcript-ready. DebugHost also embeds before starting (`MainWindow.axaml.cs:74-78,348-359`). |
| Geometry | `Controls/OpenCodeControl.Transcript.cs:505-625,667-803` corrects bottom/anchors after layout changes. Attachment adds 75/100 ms initial-follow nudges (`OpenCodeControl.SessionLifecycle.cs:267-300`). Eventual alignment is not first-exposed-frame correctness. |
| Retention and restore | Hide clears rows/recycled visuals but retains budgeted data (`Controls/OpenCodeControlViewModel.Rendering.cs:290-328`); it is not a retained arranged tree. Snapshot import restores overrides within its dispatcher handoff before catch-up (`OpenCodeControl.axaml.cs:1535-1567`); late overrides were not established as the cause. Selected history retires on hide/deselect. |

Read-only discovery consultations completed: Runtime/Core `review-fd7c4090c336`; host/viewport `review-725aa42d47c2`. Primary adopts the shared Controls ownership and coherent-input findings; rejects moving Working policy into Runtime, making host hydration a readiness gate, and extending startup delays. These consultations were not independent plan review.

## Required outcome and preserved contracts

**First-exposure invariant:** for a settled demanded transcript scope, the first exposed transcript content already has its final folded topology, applicable disclosure state, prepared text, and bottom/message-anchor placement at the actual width. Lightweight pane-local loading content may appear immediately beforehand; it is not a partial transcript. Do not show blank settled-message rails or default-expanded bodies and then correct them. Stable exposure must not be achieved through a long synchronous UI operation. This is not a promise of zero layout work, zero startup latency, or frozen live content.

- Preserve actual-user-message intervals, later Final supersession, hard compaction boundaries, native-completion eligibility, and closure of unfinished/failed/cancelled work without invented answers/errors.
- Preserve pending results, independently running background jobs, approvals/Forms and Stop responsiveness. Runtime facts must not wait for UI preparation.
- Preserve full source/copy, retry identities, current-summary-once behavior, eligible historical actions, links/files, keyboard disclosures, focus/selection, manual scroll and one nonvirtualizing transcript scroller.
- Closed Working bodies remain unconstructed; unselected archive bodies remain unfetched. Selected history retains one Runtime owner/region and its existing Loading/Complete/Error, cancellation and drain semantics.
- Hidden panes do no proactive body preparation. On demand, cold start, first inactive-tab visit and cache-miss remount use the same preparation path; warm return is a cache hit. No new persistence/migration or cross-control cache.

## Decisions for Review

| ID / state | Adopted choice, rationale and follow-up |
| --- | --- |
| D1 — planned | One Controls-owned **capture → project → prepare → commit** path for current, Working and selected history. Runtime remains canonical/semantic authority; hosts remain mount owners. Extract domain-local pure logic rather than introduce a general service framework. Prove all entry points, not only startup. |
| D2 — planned | Add the narrow coherent normalized input capture needed by that path through the existing Core session boundary, implemented under Runtime's existing writer lock. Include history/retirement and presentation-relevant execution/capability/task facts together; no UI types or native protocol revision. Update controlled implementations/callers/tests directly, with no legacy preparation adapter. Separate getters needed by other consumers may remain. Prove capture during baseline/selection/revert changes. |
| D3 — planned | Cache reusable prepared data, not mutable disclosure-bearing row graphs. Explicit demand initiates preparation; getters only expose prepared state. Preserve present retention/renderer budgets and source-owner eviction. Test collection, cache pressure and no hidden work. |
| D4 — planned | Give the existing presenter a real initial/remount/expanded-body commit: ready data, cooperatively staged actual-width layout, current viewport intent, then exposure. Show lightweight pane-local loading while needed, not a modal or input-blocking overlay. Do not use control visibility as a prewarming flag, extend the startup fade, or add a splash. Prove first render frames and input interleaving during preparation/materialization. |
| D5 — planned | Preserve responsive progressive live updates within the same pipeline. Expensive pure preparation runs off the UI thread; necessary UI work returns/reposts below input instead of becoming one large synchronous commit. Settled readiness never waits for session idle, all panes, background completion or a global parser drain. Source/generation/lifetime checks remain authoritative; parse acceptance does not require an already-mounted row. Prove continuous streaming plus retirement races. |

## Implementation design

### 1. Capture and project without display side effects

Capture one immutable/read-only normalized input under its producer's synchronization, then combine it with control-local toggles, disclosure overrides and current selection intent. Do not hold the Runtime lock during projection, parsing, dispatch, layout or callbacks. A change event requests a fresh capture; it is not itself a revision token. Existing native sequence facts remain unchanged.

Keep this capture limited to transcript dependencies, not a new whole-session state framework. Sessions without history supply ordinary messages and their supported facts through the same boundary; no compaction is inferred and no legacy preparation branch is retained. Reuse immutable source references rather than copy/store transcript bodies.

Move the existing interval/retry/compaction projection into one internal data-first owner. Produce stable row/block/source membership plus effective disclosure demand and owner inventory before building bindable rows. Apply restored expansion and the active-selected-child override here, not after publishing a default-collapsed row. Current and selected history consume this same result, including current-summary omission and historical action restrictions.

Use canonical identity and actual presentation dependencies for reuse; a layout remount is not a source change. A changed task decoration need not reparse text, and a closed Working header need not realize its children. No duplicated projector solely for prewarming or diagnostics.

### 2. Explicitly prepare only demanded content

Separate message/block description from binding. The preparer determines coalesced text and Markdown requests using the same part-order logic that the binder consumes; do not write a second Markdown-demand scanner with different grouping rules. Expensive pure projection, hashing, text preparation and Markdown parsing run in background work over captured data and return immutable specs. Avalonia objects, bound collections and notifications remain dispatcher-owned. An `async` method or a single Background-priority dispatcher callback is not proof that CPU work is off the UI thread; no `.Wait()`, `.Result` or synchronous parser/drain wait is allowed on that thread.

Refactor/reuse the existing single-flight renderer so a completion can satisfy a preparation request before a row exists. Cold settled rows are not completed by returning `EmptyResult`; their demanded result must settle, including existing safe renderer fallback, before their scope is committed. Live text can keep its last accepted structured result while a newer version is pending. Do not weaken the existing stale-result tests to publish obsolete completions.

Working expansion becomes an explicit command/demand operation. `Messages`, lookup, diagnostics, export and retirement must never construct children. Expansion intent responds immediately; publish the prepared child collection together, leaving the toggle focusable/cancellable. Collapse invalidates that demand. Selected-region HTTP completion feeds the same preparer; Runtime status is not rewritten to fake render success. Its existing loading surface can remain pending through local preparation, with Runtime error still authoritative.

Cache ownership stays per control/session: lightweight grouped source projection; accepted parsed/prepared data under the existing budgets; mounted adapters only for demanded content. Remove factories that retain obsolete options/source owners through cached mutable detail items. One current preparation operation and one replaceable pending input may exist per presentation scope, not an accumulating revision queue. A preparation temporarily owns the data it needs even if an LRU entry is evicted; eviction cannot cause reparse loops before commit. Release that temporary ownership on commit/retirement.

Existing message-cache retention is 256 entries / 32 MiB estimated; Markdown cache is 128 / 16 MiB estimated. Preserve whichever representation assumes each budget; do not stack a new cache beside the old one. These are retention estimates, not a hard process-memory bound. Preserve renderer limits and live-slot policy, including complete cold-body fallback rather than importing live truncation. No new numeric limit is authorized by this plan.

### 3. Commit content and viewport as one presentation operation

On the UI thread, validate session identity, presentation lifetime, source membership, selection/demand and options before applying prepared results. Reconcile existing row/block identities rather than replace the entire list. A Markdown-only completion updates its affected prepared/bound block and layout needs, not a whole Transcript sync.

For first mount/remount, keep the transcript presenter uncommitted until ready content is bound, measured at the actual width, and bottom-follow or message-anchor intent is applied before exposure. Use the existing presenter/scroller and normal layout/render lifecycle, not a second offscreen visual host. Any narrow exposure gate is subordinate to this real preparation contract; hiding the old eagerly built/raw path is not the repair. Do not toggle `OpenCodeControl.IsVisible`, which retires the preparation lifetime.

**Commit means one coherent exposure, not one giant UI callback.** Stage necessary bindable/visual work cooperatively through the existing below-input presentation pump and normal layout lifecycle, returning to the dispatcher between batches while the local loading content stays visible. Only the final ready-state/viewport handoff exposes the content. Do not synchronously build/measure the entire demanded history inside an uninterruptible dispatcher invocation or repeated forced-layout loop. No new timer, fixed delay or guessed batch-size threshold; establish input interleaving with representative large demanded content.

Do not extend the whole-control startup overlay through rendering: it currently owns focus/input. Runtime readiness continues to release runtime startup; show a simple non-focus-stealing `Loading transcript...` status in the existing transcript area while preparation is pending. Composer, status, approvals, Stop, pane close and tab switching remain usable; each pane becomes ready independently. Replace the local status on completion, error or cancellation. A synchronous warm-cache hit need not flash loading, and no minimum display duration is imposed. New/disconnected sessions never retain a different session's old transcript. On a same-session update, retain only still-valid published content until replacement; revocation/physical retirement and selection removal take effect immediately.

Use one scoped initial commit for settled history and separate incremental commits for genuinely live content. Continuous token/task activity must not repeatedly restart preparation of unchanged historical rows or wait for a globally stable session. Semantic/source changes that affect folding reconcile the affected scope; they do not authorize showing retired or superseded work. Selection/focus/scroll intent is rechecked at commit so user movement during preparation wins.

Zellij keeps its existing visible-first yielding hydration and stable sibling slots; DebugHost consumes the same control behavior. Neither gains its own transcript cache, readiness scheduler or folding logic. Preserve the existing pre-detach drain contract and bring DebugHost's remount probe through it. Shell placeholder transitions remain host behavior, not a reason to redesign shell startup in this task.

### 4. Lifecycle and failure ownership

Preparation operations join the existing presentation lifetime/drain. Hide, detach, collapse, A→B selection, import/new conversation, source removal, feature withdrawal, pane close and shutdown reject late results and release staged adapters/specs. Cancellation cannot stop synchronous parsing already running; retain ownership until it settles, without allowing publication. Final retirement clears accepted caches/owner inventories even if already hidden.

Regrouping alone is not source retirement. An already-started parse whose source moves into closed Working may settle into budgeted data, never hidden UI. Selected-history dependencies retire with selection, including nested/retry owners. Background execution and body-free child activity remain independent. Keep dispatcher-local text decorations and subscription-free deferred templates.

Failures use existing runtime/renderer reporting; no automatic archive retry, catch-and-display stale body, polling, arbitrary delay or new fallback path. A new presentation prerequisite must be observable in tests and resolved by completion/cancellation, not elapsed time.

## Subtraction and execution sequence

No candidate-baseline integration is currently required: task starts at local `dev_local` tip above. Recheck ancestry if implementation starts after it advances.

1. **Earliest falsifier, before architecture expansion:** add/run the controlled cold-start test below on the current code; preserve the observed failure and correct already-folded topology. This is direct-build/QA-owned executable work, not a design result.
2. **Delete the superseded mechanism before replacement:** remove getter-triggered Working materialization and selected-detail direct row construction, the settled-content schedule-and-return-empty publication path, cache ownership of mutable detail/factory graphs, unconditional full transcript resync after a row-only parse, and attach-only 75/100 ms initial-follow nudges. Retain shared parser/projection logic, deferred visual templates, real live extent/anchor handling and lifetime guards. Temporary breakage is expected; no parallel old/new startup path.
3. **Build the full foundation:** coherent capture; shared pure projection/demand preparation; bounded cache reuse; explicit current/Working/history entry points; keyed commit with initial viewport readiness; all retirement paths. Keep tightly coupled Controls/Runtime changes with one writer. Exact helper/type/file splits remain revisable.
4. **Finish and prove:** repair executable findings, update current callers/tests and owning docs, record actual progress/failures in `docs/architecture/transcript-materialization.md` (new dated section preserving prior acceptance), update transcript/control references and current-state summary, then commit the complete local task. No publication/closeout is implied.

Default next route is end-to-end `build`. If explicitly routed through `implementation` → `qa`, step 3 is the complete first-pass foundation; tests/docs/convergence remain QA-owned required work. A named class or startup-only happy path is not readiness.

## Proof plan

**First test:** cold-mount a HostManaged control with an injectable runtime factory and controlled Markdown renderer. Release a settled prompt → work → Final → native-idle baseline with compaction descriptors while holding demanded parses. Observe bound publications and actual headless render ticks, not only state after parser/layout drain. First populated settled scope must already be grouped, have prepared content and correct bottom/anchor geometry; zero closed-child parses/visuals and zero archive fetches. Input/urgent state must progress while held. Release results out of order and verify one coherent initial presentation. Existing tests should already pass the grouping subclaim and fail the premature-content/exposure subclaim; record actual results rather than assuming them.

**Responsiveness proof is coequal:** assert pane-local loading while the worker is held, typing/tab switching/Stop/close and another pane's live updates still progress, and stale completion cannot re-expose a closed/switched pane. After releasing workers, use a representative large demanded transcript to assert Input-priority work runs between UI materialization batches before final exposure. A responsive held parser alone does not prove the later binding/layout handoff is responsive. Retain existing multi-control fairness tests and verify the warm path does not incur an artificial loading dwell.

Then cover these finite sibling paths:

- Restored disclosure; cold and warm Working expansion; selected region with nested Working/retry/predecessor/current-summary; error, collapse/re-expand and held A→B retirement.
- Warm tab return at unchanged and changed width; first inactive-tab visit; off-bottom anchor, selected text, user scroll/focus movement during preparation; unchanged stacked siblings remain mounted.
- Live streaming during cold preparation, successful Final folding, new prompt closing failed work, task-only updates, pending/delivered results and independently running jobs. No global-idle dependency or lost input-priority yield.
- Coherent capture under held baseline/selected/revert publication, capability withdrawal and session replacement. Reject mixed owner sets and stale prepared results. Existing malformed-data/native-completion coverage remains.
- Cache pressure beyond retention capacity without parse/commit loops; twelve warm remounts with unchanged source; collapse/hide/new/close/shutdown weak-reference and subscription checks; parsed-but-unpublished and already-retired in-flight drains. Use composition publication before GC, as established by prior materialization proof.
- Preserve safe fallback/full copy for oversized cold text, exact link/file/action owners, owner-local decorations, keyboard/automation and selected-history no-Retry behavior.

Reuse the controlled renderer, NativeHistory/NativeTurnPresentation fixtures and host hydration fixtures. Add transient-frame assertions using existing headless render publication; the 125 ms settled-follow wait is not a first-frame oracle. Capture normal/narrow host-light/dark startup and expansion frames. Record data readiness, first exposure and layout/parse counts locally; no permanent telemetry/benchmark service or arbitrary latency threshold.

Final `build`/QA: `dotnet build OpenCodeAvalonia.sln -m:1`; `bash scripts/run-fast-tests.sh`; exact reruns after every repair; helper-driven matching `TranscriptScroll`, `TranscriptRendering`, `ControlRichSurface` and affected `RuntimeSidecar` checks, then canonical `bash scripts/run-slow-tests-with-sidecar.sh` because the rework spans shared infrastructure/multiple risks. Use current-RID native attach/selected-history proof, not fake-server evidence alone for runtime claims. Preserve repository deadlines. Windows/manual first-exposure confirmation remains operator-owned.

## UI Affordance Precedent Brief

Reuse the current local brief in `docs/reference/transcript-projection.md:101` and the actual `TranscriptMessageTemplate`, `WorkingDetailToggleButton`, `CompactionSummaryToggleButton` and compacted-range loading/error slots (`Controls/OpenCodeControl.axaml:200-314,774-838`). The existing compacted-range `TextBlock` at line 785 is the precedent for user-authorized transient loading: plain muted text with `FontSize="12"` and `OpenCodeControlTextMutedBrush`, within the affected content area. Use `Loading transcript...` for initial/remount preparation and the existing detail-loading slot for selected history; no new glyph, animation, card, toolbar row or permanent chrome. Rails, margins, density, theme resources, one scroll host and host-owned pane layout stay unchanged.

Pointer and Enter/Space continue through the same disclosure command; focus stays on the initiating control and is never restored over newer operator movement. Expanded/collapsed automation reflects actual presentation intent; uncommitted content must not be independently actionable or exposed as readable content. Loading text has a truthful automation name, is not a focus/tab stop, does not intercept input, and disappears when its owning operation settles/retires. Reuse the compacted-range loading surface without changing Runtime success/error. No new whole-control input-blocking overlay, fade or delay. Validate loading, focus, copy, errors and pending/cancelled expansion at normal/narrow widths and both themes; manual visual proof is **not run**.

## Flat done ledger

- [x] Verify baseline, allocate permitted workspace and save Bootstrap draft before broad discovery.
- [x] Trace native/Runtime/Core publication, shared projection/caches, host mounts, geometry and retirement.
- [x] Reconcile discovery once, adopt D1-D5 and preserve original behavioral/memory requirements.
- [x] Incorporate the user's nonblocking clarification: pane-local loading, background CPU work and cooperative UI staging, with responsiveness proof through final exposure.
- [x] Specify subtraction, full foundation, earliest falsifier, QA proof and durable progress owner.
- [x] Complete plan-only whitespace/conflict/stale-draft checks and inspect the entire plan-only change.
- Local artifact durability: the retained task's Git tip and final handoff record the repository-required plan commit; no product implementation commit is claimed.
- [ ] Implement and validate the planned product change — not authorized by this planning request.

## Manual Blocker And Bypass Ledger

| Item | State | Consequence / next action |
| --- | --- | --- |
| Desktop startup symptom | not run | Source-backed mechanism, not a reproduced desktop diagnosis. Operator must confirm cold startup, warm/off-bottom tab return and history expansion before claiming the original Windows/manual symptom resolved. No Windows interop or app launch authorized. |
| Product builds/tests/frame/GC proof | not run | Planning only. Later build/QA runs the earliest falsifier and acceptance checks above; prior task's passes do not prove this design. |
| Plan hygiene | passed | Whitespace/conflict/stale-draft checks and whole-artifact inspection; product build/tests are not applicable to the plan-only diff. Local artifact commit identity belongs to Git/final handoff. |
| Credentials/tools/artifacts | none identified as a planning blocker | Build owner verifies current-RID prerequisites; do not access real provider accounts/user session data for synthetic proof. |
| Bypasses | none | No stale-body fallback, timer increase, cache-budget increase or operator proof substitution. |

**Blockers:** none for planning. **Human Decisions:** none required now. Material default: immediate pane-local loading followed by a coherent first settled transcript, never UI lockup to make the first frame stable; warm-ready content skips the transient state. No measured startup-duration or universal leak-free claim.

## Expansion Options

Disk-persisted rendered content, prewarming every inactive pane, whole-timeline virtualization and shell-startup redesign are excluded. Promote only with measured residual cost and explicit scope/storage/interaction authority; none is necessary to repair the demonstrated preparation boundary.

## Handoff

Next primary action after an explicit implementation request: **build**, reuse this retained task workspace, read this plan in full, and begin with the cold first-exposure falsifier. No product source/tests/configuration, historical plan or external user data changed during design. No implementation, protected-root integration, publication or cleanup follows this plan-only handoff.

Review: not run - ordinary planning mode.
