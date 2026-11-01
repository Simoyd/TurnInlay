# SampleHost memory, lifecycle, and redundant-work repair

Status: **Repairs implemented; cumulative slow validation blocked** — build/fast, focused regressions and targeted source review passed; prepared for local handoff with the validation blocker retained. The design below is retained; actual execution is recorded at the end.

## Request and workspace

- User requested repairs for the eight issue groups identified in the preceding source and offline Windows-dump investigation, then explicitly requested this plan.
- Assigned workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-samplehost-memory-lifecycle`.
- Branch: `ai/samplehost-memory-lifecycle`; base: `22b5f1b6f57a8416a96a2ef5e40b11c35776c128`.
- Selected upstream: `86706faf99be0d88087172eb833a4a652208ee80`; no upstream source or dependency change is currently proposed.
- Only this Markdown plan is writable during planning. Bootstrap was saved before further discovery. Retain this workspace for implementation; do not integrate, publish, or clean it up.
- Execution owner: **build**, using this plan and the same workspace for implementation, tests, documentation, and local handoff. No additional design review gate is required.

## Evidence already established

The prior authorized offline dump investigation found four current empty panes, eleven reachable controls/panes, six disposed runtimes retaining 598 message entries, and two empty SSE builders retaining 17,729,958 bytes of character-array storage. Closed startup panes are rooted by the startup pane array; stopped thinking-timer delegates capture retired lifetimes and disposed sessions. Recycled presentation containers remain after transcript clearing; a sampled heavy subtree belongs to a removed pane. Product event queues and disposed-runtime registrations were empty at capture.

Reachable managed objects occupied approximately 413 MB; GC committed approximately 1.856 GB, including approximately 1.110 GB of internal free space (decimal units). These are different measurements, not an exclusive retained-size attribution. All eleven control message collections were empty, but 423 recycling entries remained, 206 belonging to the four current empty controls; heavy sampled message/visual retention belonged to a removed control. Native memory and all remaining UI/binding/composition roots were not exhausted. No assertion of fixing every possible leak is authorized by this evidence.

Evidence provenance: source reviewed at `babdb47143acd52212bb36ce986b06fa90db525f`, then corroborated at the base above with no `src/` or `samples/` delta. Closed MCP jobs `diagnostic-76e63cca76fa` (heap/root/presentation), `diagnostic-99c4f69825ae` (pane/timer ownership), and `diagnostic-76dd550b9c98` (runtime queues/observers) retain the original evidence. Do not copy raw dumps, private strings, or transcripts into Git. Exact original app-build commit identity was not independently established; the inspected fields and root mechanisms match the reviewed source.

## Outcome and protected behavior

Closed/replaced conversation owners must release obsolete sessions and presentation; live sessions must avoid the identified redundant work. Preserve current externally observable behavior except removing stale old-conversation monitor associations.

- Hiding a tab is not closing its session. Retain required status, approval/question, unread, task/child and catalog observation; preserve one cumulative hidden-presentation catch-up and the below-input dispatcher pump.
- Preserve `ShutdownAsync`, `DrainPresentationAsync`, startup cancellation, host-provided-session ownership, and stale-generation fences. New presentation must not wait on old parsing; explicit terminal drains must account for owned unfinished work.
- Preserve `/new`'s initialized runtime/shared lease and lazy next-conversation behavior. No upstream conversation deletion, archive/kill feature, or global persistence cleanup.
- Preserve complete selected-sidecar events, strict validation, session/workspace/epoch routing, lossless product delivery, final-transcript-before-idle ordering, separate catalog/diagnostic lanes, and observer isolation. Retain existing advanced-endpoint/managed-WSL bounds.
- Preserve transcript identity, compaction/current/selected-region semantics, copy/selection/expansion, rendering fallback budgets, prompt history rules, monitor/navigation distinctions, and current visual design.
- No new public API, dependency, upstream/gitlink change, queue/event/history cap, increased cache budget, production forced GC, polling/replay/retry layer, or new diagnostics service is planned. The historical hold-to-close timer defect is already fixed; do not reimplement it.

Current contract anchors: `docs/reference/control-contract.md` lifecycle, presentation, `/new`, runtime-runner and event behavior; `docs/reference/transcript-projection.md`; current source/tests. Historical plans do not add scope.

## Repair units and earliest executable falsifiers

Paths below abbreviate `samples/OpenCodeAvalonia.ZellijSampleHost/` as **S**, `src/OpenCodeAvalonia.Controls/` as **C**, and `src/OpenCodeAvalonia.Runtime/` as **R**. These are mechanism boundaries, not locked file/helper inventories.

| Unit / evidence | Complete first-pass repair | Earliest regression/proof |
| --- | --- | --- |
| **I1 Startup pane ownership — dump-confirmed.** S/MainWindow.cs `_seededPanes`, constructor/startup, pane/workspace removal. | Make the startup snapshot operation-scoped, releasing all pane references once seeded startup settles, including cancellation/failure. Closing before startup completes must prevent stale startup and eventually release the pane. Preserve seeded/restored startup ordering and concurrency. | Keep the window alive; complete seeded startup, close a seeded/restored pane or workspace, settle work, and prove the removed pane/control is collectible. Include close/cancel while startup is gated. Removal from `tab.Panes` alone is insufficient. |
| **I2 Thinking timer capture — dump-confirmed.** C/OpenCodeControl.StartupOverlay.cs `UpdateThinkingAnimation`; SessionLifecycle retirement. | Stop and release the obsolete timer/captured lifetime on retirement. Keep one current animation owner and stale-tick checks; do not rely on disposing a session to erase its object graph. | Enter thinking, retire/reset/shut down while keeping the control alive, then prove the previous session/lifetime collectible. Exercise ready/hide/reattach and repeat cycles; stale ticks must not revive old work. |
| **I3 Transcript recycling — dump-confirmed retention.** C/OpenCodeControl.axaml `TranscriptItems`; SessionLifecycle reset and `/new` handoff. | After explicit conversation retirement has cleared/reconciled the item source, release obsolete recycled containers and their parent-child ownership on the UI thread. Keep ordinary same-conversation recycling and temporary hide/show behavior. Initial candidate: use the existing template `RecyclePool`, taking empty-key entries with `owner: null`; do not clear children ahead of the framework's owner-removal operation or replace the repeater wholesale. | Populate a real control, `/new` or reset, settle layout/rendering, then verify old pool/container/VM ownership is gone while the control stays alive. Repopulate and verify rendering, copy/selection and compaction behavior. Separately prove removed-control collection after I1. Container count and heavy subtree bytes are distinct assertions. |
| **I4 SSE scratch capacity — dump-confirmed.** R/OpenCodeGlobalEventHub.cs `RunStreamOnceAsync`; sibling R/OpenCodeRuntimeSession.cs event reader. | Release completed-event assembly storage instead of preserving the largest prior buffer for the connection lifetime. Apply the same ownership repair to both readers while retaining their different admission limits. No reconnect, truncation or extra payload store. | Send one large valid event followed by small events; release test payload references, keep a sibling lease/connection alive, and prove the old assembly buffer is collectible. Check complete/multiline payloads, malformed rejection and continued delivery; selected-artifact proof follows. |
| **I5 Failed-start diagnostics — source-confirmed cleanup gap, absent in dump.** R/OpenCodeRuntimeSession.cs `CleanupFailedInitializationResourcesAsync`, diagnostic attach/detach. | Symmetrically detach diagnostic registration during failed initialization, including cancellation after attachment. Keep cleanup idempotent and healthy shared leases/subscribers intact. | Keep a healthy sibling; gate the second session's baseline after registration, cancel/fail startup, then verify observer/lease counts return to baseline and the failed session is collectible. Cover early failure and normal disposal too. |
| **I6 Retired render drains — source-confirmed ownership gap, not proven permanent leakage.** C/SessionLifecycle retirement; StreamingMarkdownRenderCoordinator `ClearAsync`/`RemoveAsync`; SelectedCompactionRegion draining. | Preserve ownership of unfinished retired parse/presentation drains until settlement, including operations removed from current slots. Remove settled owners promptly; include earlier retirements in explicit reset/shutdown/drain completion. Keep fresh visible work independent and reject stale publication. Do not create an unbounded completed-task archive or pretend synchronous parsing is cancellable. | Gate a parse, hide/detach, then call shutdown/reset/drain before releasing it. The terminal drain must not falsely complete. A fresh visible lifetime can operate independently; release the gate and prove settlement, no stale publication, and collection. Repeat removal/retirement transitions. |
| **I7 Subagent conversation ownership — source-confirmed.** S/MainWindow.cs identity tracking, source reset/removal, activation registry, task snapshot and grace cleanup. | Reconcile source-owned monitor state on an actual old-conversation replacement/clear, including `/new`, reset, pane and workspace removal. Clear obsolete activation/terminal metadata so export/re-enable cannot resurrect the old conversation. Close source-owned monitor slots through existing lifecycle paths; preserve independent navigation panes and same-conversation missing-snapshot tolerance. Schedule finish grace only for a matching extant slot; reconcile task maps once per snapshot. Keep generation/identity fences until dependent callbacks retire, then release permanently removed-source bookkeeping. | Populate monitor history; `/new`/reset, export/re-enable Fixed Recent and verify no old child returns. Exercise All Active, workspace removal and a gated stale grace callback. Replay a completed task after its slot is removed: no new delay/key. Preserve renewed-active behavior and current navigation-pane tests. |
| **I8 Redundant live work — source-supported; dump was idle.** Detailed subunits below. | Repair each reached mechanism without dropping required work or broad architectural replacement. | Use structural work counts and focused allocation comparisons, then functional/event-order regression and current-RID proof. No unmeasured latency promise. |

I3 uses the public behavior verified in installed ItemsRepeater 12.0.0 source `a112dedb82af5bc9f5b56d52cbb3784ce436550b` (`ItemTemplateWrapper`, `ViewManager`, `RecyclePool.TryGetElement`). Pool draining remains a candidate to falsify first against actual control layout/repopulation. If that local API route fails, preserve the ownership invariant and diagnose it before considering replacement controls/framework changes.

### I8: remove redundant work without changing event semantics

| Subunit / current mechanism | Repair direction and proof |
| --- | --- |
| **I8a Unchanged message rendering.** C/ViewModel `SyncMessages`/render-state creation precedes mounted row fingerprint rejection. | Compare the mounted row's actual render identity before constructing replacement state; preserve explicit invalidation, options and streaming-generation changes. With more rows than the existing cache capacity, a second identical sync and a tail-only update must not reparse unchanged rows. Extend the existing 320-message rendering fixture with a counting renderer; do not increase caches. |
| **I8b Persistence scheduling.** R/Session `QueueRuntimeTerminalBoundaryCapture` always schedules before checking `captureRecoverableBoundary`. | Return before scheduling when there is no capture work. Gate the predecessor and feed nonterminal changes: no successor task chain; real boundaries still capture in order and disposal drains them. |
| **I8c Whole-state projection allocation.** R/OpenCodeRuntimeSession.ChangeProjection.cs deep before/after snapshots repeat unchanged graphs. | Use lightweight scalar/reference snapshots and the existing semantic comparisons for runtime-owned immutable published values. Snapshot actually mutable backing state; `IReadOnlyList` alone is not immutability proof. No new persistent projection/body cache. Capabilities-only changes over small/large transcripts must avoid deep transcript-copy allocation; equivalent replacement remains a no-op and nested changes set correct flags. Preserve title normalization, timestamp exclusions, approval/question-to-State coupling and session-identity invalidation. |
| **I8d Growing delta reserialization.** R/OpenCodeSelectedEventCoalescer.cs, managed and advanced consumers. | Accumulate each adjacent compatible delta run and serialize once at its end; retain existing latest-complete-part behavior. Preserve directory/session/message/part/field/epoch separation, validated original envelopes, final constituent watermark, byte accounting and every intervening event barrier. Test exact text/order and malformed ownership in both adapters; allocation growth must no longer reflect repeated growing-prefix copies. |
| **I8e Repeated UI work.** C/thinking-indicator synchronization and Composer file search. | Update only the active thinking-indicator owner, clearing its predecessor on change. Deduplicate unchanged file-search inputs (session/conversation, query/token location and applicable capability/feature state), retaining current results/status on unrelated sync. Cancel/invalidate changed work and dispose its CTS after settlement; no permanent query cache. Count notifications/search calls while raising unrelated events, then change each real input and verify fresh/stale-result behavior. |
| **I8f Observer settlement bookkeeping.** R/BoundedSemanticObserverLane and `PublishChangedAfterDequeueAsync`. | Share one lazily created dequeue-readiness completion per retained pending notification, not one completion per reserve/release call. Preserve each distinct reservation's exactly-once fulfillment/release and genuine terminal suffix. Avoid reservations for Ready-equivalent no-change idle, without losing drained transcript facts. Complete readiness on dequeue/replacement/Stop; retain Complete's accepted-work draining. Block one callback and repeat reserve/release/duplicate-idle against unchanged pending work: settlement storage stays constant. Then release and prove separate final-transcript-before-idle, distinct terminal transitions, exception/unsubscribe/Stop/Complete and both adapters. |

I8f does **not** promise bounded storage for unlimited distinct required events behind an indefinitely blocked consumer. That would require dropping, backpressure or a changed contract; none is authorized. The repair removes redundant bookkeeping only. The invisible startup-spinner clock hypothesis was not established as a defect and is not an additional fix obligation.

## Implementation sequence and subtraction

1. Repair I1/I2 ownership first. Build's first executable checks (or QA's first checks on the coordinated route) are their collection regressions and I3's real-control retirement/repopulation falsifier, before contingent presentation replacement or performance expansion.
2. Complete I3/I6 presentation retirement and I4/I5 runtime scratch/subscription cleanup. Prove the managed/advanced and cancellation siblings, not only happy paths.
3. Complete I7's source-conversation boundary and I8's local work reductions, preserving current contracts and exact terminal ordering.
4. Run cumulative proof, update docs/ledgers, and create the local task-branch handoff commit. No publication/integration/cleanup is implied.

Subtraction: remove the window-lifetime startup pane owner after its purpose, obsolete timer capture, retired recycling references, dropped/untracked render drains, retained completed-event capacity, stale monitor metadata, no-op capture tasks, redundant projection copies, pairwise growing-payload serialization, and per-request dequeue-completion lists. Remove superseded task-scoped machinery before its replacement; no dual implementations/shims. No whole subsystem, persisted conversation data, API compatibility bridge, dependency, or upstream implementation is to be removed. Preserve existing cache/transport budgets and lifecycle fencing.

Prefer one writer: shell/presentation/event-lifetime changes are coupled. On a coordinated implementation/QA route, implementation must connect all I1–I8 mechanisms before `READY_FOR_QA`; QA owns executable falsifiers, finishing, tests/docs and acceptance. Ordinary source-visible details become required QA starting issues, not another planning cycle. A genuinely missing subsystem/material architecture departure still needs the human checkpoint. Direct `build` owns the complete route.

## Validation and completion

First use existing deterministic fixtures, gated async work and counting renderers. Collection tests must keep the intended surviving owner alive, release fixture references, settle dispatcher/render work, and use collection only as a test instrument. Prefer explicit ownership counts plus weak-reference collection; do not assert a particular Task Manager number or add production GC calls. Source-only issues receive reproducing checks rather than being relabeled dump-proven. If a precise allegation is falsified, record the evidence and remove that unnecessary change instead of manufacturing a patch.

Existing proof anchors:
- Controls lifecycle shutdown/reset and hide/retirement tests; `OpenCodeStreamingMarkdownRenderCoordinatorTests`; long-transcript rendering/cache tests.
- Zellij seeded/workspace close, source-reset, Fixed Recent/All Active and `AllActiveSubagentPanelsRepeatedCompletedObservationDoesNotExtendGrace` tests, extended past successful removal.
- Runtime shared-sidecar late initialization, selected large-event, blocked-observer/terminal-order tests; `BoundedSemanticObserverLaneTests`; change-projection and coalescer fixtures.

After each repair, rerun the earliest failing check first. For the complete cross-cutting candidate run from this workspace:

```bash
dotnet build OpenCodeAvalonia.sln -m:1
bash scripts/run-fast-tests.sh
bash scripts/run-slow-tests-with-sidecar.sh
```

Use `docs/playbooks/test-selection.md` watchdogs and prerequisites. The all-slow route covers the reached RuntimeSidecar, RuntimeLifecycle/RuntimeReconnect and transcript/control risks; preserve Windows-only platform skips as **not run**, never passes. Relevant event/route claims need exact selected current-RID sidecar proof, not just fake-server tests. No provider/LLM call is needed for these deterministic regressions. Do not install missing tools or use official/ambient sidecars as a bypass.

QA/build updates `docs/architecture/current-state.md`, the affected lifecycle/performance wording in `docs/reference/control-contract.md`, and transcript ownership wording where needed; add the current plan link to `plans/README.md`. No new product boundary or policy ADR is planned. Keep all I-unit outcomes and proof statuses in this single ledger. Commit only safe task-owned plan/source/tests/docs after required validation; preserve unrelated work.

Windows follow-up is separately operator-owned: repeat representative open/work/close and `/new` cycles in a repaired build, collect fresh comparable dump/counter evidence, and compare reachable closed-pane/session/visual roots, allocation/GC behavior and responsiveness. Record committed GC space, live heap, private bytes/working set and sidecar-process memory separately. This verifies the original Windows symptom; it is not silently substituted by Linux/headless proof and does not block an honestly scoped local handoff.

## Decisions for Review

- D1 — used: keep dump-confirmed retention separate from source-only defects and performance mechanisms; do not attribute all memory or lag to one cause.
- D2 — used: repair existing owners and lifecycle boundaries; preserve lossless delivery, terminal ordering, and intentional live hidden sessions. Existing public mechanisms are sufficient; no new architecture or compatibility layer is justified.
- D3 — used: clear obsolete presentation pooling at actual conversation/reset/shutdown boundaries, not ordinary updates or temporary tab hiding. The installed framework API route passed focused collection/repopulation proof.
- D4 — used: remove redundant observer readiness storage while retaining genuine ordered obligations. No product technical threshold or universal blocked-consumer memory bound is introduced.
- D5 — used: local deterministic/current-RID repair acceptance and Windows symptom remeasurement are separate claims. Exhaustive leak/native-memory audit remains excluded.

Read-only planning consultation `review-825643827f6c` resolved the I8c/I8d/I8f mechanism choices; its proposals are incorporated above by the plan owner. This was targeted source consultation, not independent plan review. **Review: not run - ordinary planning mode.** Human Decisions: **none**.

## Flat done ledger

- [x] Allocate and verify an exclusive planning/task workspace from local `dev_local`.
- [x] Save this bootstrap before additional discovery.
- [x] Reconcile all eight issue groups and current contracts into one implementation-ready scope.
- [x] Define complete first-pass capabilities, proof, subtraction, documentation, and handoff expectations.
- [x] Finalize planning status and manual-proof boundaries.
- [x] I1: release startup-only pane ownership and prove collection.
- [x] I2: release retired thinking-timer captures and prove collection.
- [x] I3: release obsolete transcript recycling ownership and prove repopulation.
- [x] I4: release completed SSE assembly capacity in both readers (focused proof; cumulative artifact acceptance remains blocked).
- [x] I5: repair failed-initialization diagnostic unsubscription.
- [x] I6: retain and drain unfinished retired presentation/render work correctly.
- [x] I7: reconcile conversation-owned monitor state and terminal cleanup.
- [x] I8a: skip unchanged mounted-message reconstruction.
- [x] I8b: skip no-op persistence scheduling.
- [x] I8c: eliminate unnecessary deep public-state projection copies.
- [x] I8d: accumulate compatible delta runs without repeated growing-prefix serialization.
- [x] I8e: eliminate redundant thinking/search work with correct invalidation.
- [x] I8f: share redundant dequeue readiness without dropping terminal obligations.
- [ ] Finish cumulative build/fast/slow/current-RID proof, current docs and local handoff commit.
- [x] Record the separate Windows operator checkpoint explicitly as not run.

## Manual Blocker And Bypass Ledger

| Item | Status | Effect / next action | Bypass |
| --- | --- | --- | --- |
| Current implementation prerequisites | none known | Build owns focused executable checks; no product decision is outstanding. | none |
| Native/private memory attribution | blocked in prior investigation by unavailable native symbols | Excluded from this repair unit; does not block identified fixes or justify an exhaustive-attribution claim. | none |
| Post-repair Windows behavior / new dump comparison | not run | Separate Windows-native operator validation is required to claim the original Windows symptom repaired, not for scoped local acceptance; even a successful comparison never establishes exhaustive leak freedom. | none |
| Build/test/sidecar prerequisites in this workspace | build/fast and provisioning passed; cumulative slow blocked | Selected artifact is available. Observed backward realtime violates the prior stable-clock assumption; operator stabilization and failing-case/canonical reruns remain required. | none |
| Publication, protected-root integration, cleanup | not requested | Retain the assigned worktree and later local handoff commit. Separate authority is required. | none |

## Planning checkpoint (historical)

- Prior scoped dump/source investigation: **passed**, with the attribution limits above; not proof of a repaired build.
- Planning source/contract reconciliation: **passed**.
- Plan-only whitespace/conflict/scope checks: **passed**; full artifact inspected, no conflict/trailing-whitespace matches, and the plan is the sole untracked change with clean tracked parent/upstream state. No plan commit was created.
- Implementation, regression tests, build, selected-artifact validation and new Windows comparison: **not run**.
- Next primary action: **build** implements this plan in the assigned workspace. No product file has been changed by planning.

Expansion Options: a further native/managed exhaustive retention audit or live Windows allocation profile may be requested separately; promote only with new evidence or explicit scope. No guarantee of finding every leak, fixed memory ceiling, or reclaimed working-set amount is part of this unit.

## Execution record (2026-11-01)

This section records implementation outcomes, not new design requirements. Checked repair items have focused proof; the cumulative validation item remains open. The table below is the current execution state.

| Unit | Current outcome |
| --- | --- |
| I1/I7 | Implemented and focused proof **passed**: startup snapshots release pane ownership; actual conversation retirement clears monitor history, closes source-owned slots and preserves independent navigation panes. Removed-source generations survive canceled grace callbacks until settlement, then release. Finished-task replay without a matching slot creates no cleanup work. Repeated queued slot startup now rechecks the existing owner after its yield. |
| I2/I3/I6 | Implemented and focused proof **passed**: stopped timer captures release, transcript recycling owners clear at reset/visible or hidden `/new`, and earlier/removed-slot parsers remain terminal-drainable without blocking fresh rendering. Tests keep the surviving control/window alive and prove old owners collectible. |
| I4/I5 | Implemented and focused proof **passed**: completed-event builders release capacity in both readers; failed initialization symmetrically detaches diagnostic registration while preserving a healthy sibling. Current-RID cumulative acceptance remains blocked below. |
| I8a/I8e | Implemented and focused proof **passed**: 321 mounted rows parse 321, 321, then 322 times across initial/identical/tail-only synchronization; invalidation still reparses. Indicator updates target only its owner. File searches retain results/status for unchanged identity and retire canceled CTS instances after settlement. |
| I8b/I8d/I8f | Implemented and focused proof **passed**: no-op capture leaves the tail unchanged; adjacent runs serialize once in both adapters; shared readiness removes redundant waiter storage while fulfilled terminal obligations remain protected from ordinary coalescing/eviction. |
| I8c | Implemented and focused proof **passed**: operation-scoped replacement-only transcript/source-ID references retain structural equality; mutable/computed lanes stay value snapshots. Actual commit-path allocation regression reproduced 700,800 versus 5,410,176 bytes over sixteen commits at four versus forty messages, then passed no-growth assertions after repair. Reached no-revert copies and per-message task-index iterators were removed; this is not a universal constant-cost claim for real child facts/visibility transformations. |
| Cumulative build/fast | **passed**; commands and counts below. |
| Cumulative slow/current-RID acceptance | **blocked**; repeated live-sidecar stalls, failed tests and watchdog timeouts below. No failure is waived. |
| Windows symptom remeasurement | **not run**, operator-owned; no exhaustive leak-free or reclaimed-working-set claim. |
| Local handoff | Prepared for a normal task-scoped commit with the slow-validation blocker retained; final commit identity is recorded by Git and the handoff. No publication or cleanup requested. |

Primary adoption: D1-D5 remain unchanged; D2-D4 are now used. The task-scoped additions are ownership tracking for unfinished work and per-pending-notification readiness, not new queues/services/limits. The actual subtraction set matches the design. No public API, dependency or selected upstream change occurred.

Sequential repair contributions: Controls `review-e03d0bf6d2d7`, shell `review-03f826eb1bd6`, runtime events `review-567a04755cd7`, projection `review-1ba32bda3b03`. Each was terminal before the next writer entered; primary inspected their source deltas. Worker reports are scoped evidence, not acceptance.

Independent targeted source verification `review-3540f58458b7` checked frozen staged tree `4237135bee8b380c5b808c941bb73baadedd93e2` against base `22b5f1b6`: observer/terminal ordering, duplicate-idle admission, both coalescer adapters and replacement-only projection producers. **Passed; no material findings.** Ordinary cumulative invalidations are not historical state snapshots; fulfilled terminal suffixes remain distinct. This source result does not waive failed executable proof. Subsequent changes are this receipt/ledger reconciliation and indentation only, with no reviewed Runtime mechanism change.

Test-only measurement choices: existing two/three-second bounded fixture waits and finite collection/render-drain attempts prevent a bad regression from hanging the suite; they do not add product deadlines. The coalescer allocation comparison uses 256 versus 1,024 inputs and a less-than-sixfold growth assertion to distinguish near-linear work from the old approximately sixteenfold quadratic copying, not to promise a byte or latency ceiling. The projection comparison requires no growth for its controlled four/forty-message unchanged-body workload. Production limits and watchdogs are unchanged.

### Focused proof and development failures

All focused workers used `bash scripts/run-fast-tests.sh --filter "<focused selection>"` with `-p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false` (Controls used equivalent `/p:` spelling). Those flags are disclosed fake/headless proof only, not sidecar artifact proof. Existing watchdogs were unchanged.

- Controls: final non-slow **630 passed**, shaping **5 passed**. Tests first reproduced timer/pool retention, forgotten parser drains, unchanged-row reparse, inactive-row notifications and duplicate file search; exact reruns passed after repair. Development compilation failures (missing fixture layout argument, wrong RecyclePool namespace) and fixture failures (search disposal checked before settlement; missing HostManaged `/new` setup) were corrected. Hidden `/new` exposed and received actual retirement reconciliation, not a skipped assertion.
- Shell: final non-slow **353 passed**. Four collection cases initially failed because separate headless dispatches replaced the application/renderer boundary; corrected same-dispatch proof passed 4/4. Three All Active cases exposed duplicate queued startup, repaired and rerun with all six source-retirement cases passing. A turnover test needed the existing hydration barrier rather than one dispatcher turn; exact rerun and the complete group passed. No production timer change or timeout extension was made for that fixture.
- Runtime events: final non-slow **1,492 passed, eight skipped** before I8c. Nineteen added cases cover buffer/failed-start collection, no-op capture, both adapters and observer ordering. An advanced barrier fixture first supplied incomplete message facts, then accidentally multiple helper events; one complete raw event fixed the fixture and its exact rerun passed. Four duplicate-idle cases initially included the genuine first run closure; settling that closure first produced four passing exact reruns. Ordinary terminal obligations were not suppressed to make them pass.
- Projection: final focused **13 passed**, Runtime non-slow **1,505 passed, eight skipped**. A 256-message fixture violated fixed 50-message paging and was corrected to four/forty. After the deep-copy repair, residual allocation growth exposed copied action IDs and per-message child/task traversal; each was repaired and the exact allocation tests passed. One child-reference collection-expression compilation error was corrected. Mutable-lane, nested replacement, identity, descriptor/row/retirement, timestamp and live publication checks all passed.

### Primary cumulative commands and outcomes

1. `dotnet build OpenCodeAvalonia.sln -m:1` — **passed**, zero warnings/errors, 31.90 seconds; built and staged current `linux-x64` custom sidecar using Bun 1.3.14 and unchanged selected source `86706faf99be0d88087172eb833a4a652208ee80`.
2. `bash scripts/run-fast-tests.sh` — **passed**, 2,773 passed and eight existing Runtime skips: Core 36, Runtime 1,505, Controls 630, DebugHost 89, Zellij 353, LSP 13, deterministic LiveSmoke 30, shaping 5, DumpMcp 112. Skips are not passes.
3. First `bash scripts/run-slow-tests-with-sidecar.sh` — **failed**: Runtime 42 passed/one failed (`CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor`, approved-read wait); Controls 21 passed. Exact failing-test rerun through the same helper with `--filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSmokeTests.CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor"` **passed** unchanged, 1/1.
4. Primary corrected a concrete oracle assumption shared by that test and `CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests`: correlate the expected read output with the approval's actual tool-call ID, not concurrent provider-array position. No product permission behavior changed. Their exact-name OR filter through the slow helper **passed**, 2/2. Subsequent failures mean this correction is not claimed as the sole original stall cause.
5. Second full slow helper — Runtime **failed**, 41 passed/two failed: `CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff` and `SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly`. Controls started, then the unchanged 360-second phase watchdog **timed out**. Both exact-name cases rerun together through the helper **passed** unchanged, 2/2.
6. Third full slow helper, with a parallel one-shot clock diagnostic — Runtime **failed**, 40 passed/three failed (all three names above); Controls started and the 360-second phase **timed out**. In 360.008556171 monotonic seconds and 34,050 samples, realtime stepped backward eleven times; largest step was 1,746,184,987 ns and maximum sampling gap 12.301 ms. No machine clock settings were changed. This violates the already documented stable-realtime operating assumption; it is not proof that every stall has this cause. Stop unchanged all-suite retries, do not widen deadlines, stabilize the host, then rerun the failed names and canonical suites.
7. Final `bash scripts/run-fast-tests.sh` after the test-oracle correction and source review — **passed** again, the same 2,773 passes/eight existing skips. Final whitespace/conflict/staged-scope checks **passed**; no product changes followed that run.

Slow runs provisioned/verified `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native` through the canonical helper with no source-launch/official-sidecar fallback. The retained executable SHA-256 is `3eb812f8a4e9656db5be3ce3157a8050a56b1f5aeb96e343470261aa6ebc7284`; its stamp selects `1.18.31-avalonia.dev`, `linux-x64` and the unchanged upstream source above. Passing isolated cases and partial full runs are retained evidence, not full slow acceptance. Native Windows/managed-WSL validation and original Windows dump comparison remain not run.

### Current blockers and handoff

- **Blocker:** full slow/current-RID acceptance needs a stable-clock rerun and resolution of any persisting stalls. All observed failures remain recorded. Continue safe source/doc review and preserve the implementation locally; do not claim complete validation.
- **Human Decisions:** none about product behavior. Host clock stabilization and Windows-native remeasurement are operator actions, not permission to alter machine settings from this task.
- **Bypasses:** only the disclosed sidecar-disabled focused fake/headless runs; cumulative build/slow used the selected artifact. No disabled tests, added retries, changed watchdogs, forced GC, event drops, or relaxed product limits.
