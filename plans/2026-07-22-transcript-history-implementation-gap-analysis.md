# Candidate B Transcript History — Implementation Gap Analysis

Date: 2026-07-22

Phase: **Local implementation, validation, and parent handoff complete**

Authority: `plans/2026-07-21-transcript-history-architecture-plan-final.md` is the sole implementation-plan authority. This artifact audits that plan against the exact local candidate; it does not add requirements or promote historical/future scope.

## Decisions for Review

- Candidate B remains the completed architecture; no replacement, sequence, replay, polling, fallback, topology failover, or second reducer was admitted.
- Ordinary selected events converge directly. Initial hydration, reconnect, explicit lifecycle replacement, and catalog invalidation retain authoritative acquisition.
- Body-free snapshot schema 2, current structural presentation keys, one presentation owner, one selected compact region, and clean preview breaking deletion are the current contracts.
- Exact sidecar source proof, deterministic source/fake proof, artifact proof, helper-driven rendering/scroll proof, and operator-owned Windows proof remain separately reported.

## Blockers

- Implementation blockers: none.
- External proof boundary: Windows-native visual/lifecycle validation is operator-owned and was not run from this WSL context.

Human decisions: none.

## Exact Candidate Anchor

| Surface | Exact state at audit start |
| --- | --- |
| Parent worktree | `/home/operator/source/repos/worktrees/event-runtime-convergence-plan` |
| Parent branch | `ai/event-runtime-convergence-plan` |
| Parent commit | `0dcc3c76e79ccafb10df165207ceb39b1c568f90` |
| Upstream branch | `avalonia/event-runtime-convergence-plan` |
| Upstream commit / parent gitlink | `561db1f3a6678f376cdbd98e90e7a5327506972a` |
| Tracked state | clean at audit start |
| Existing artifact proof | exact parent build and current-RID sidecar build passed after the parent recorded `561db1f3a`; full fast suite then failed 17 Runtime tests while all other fast projects passed |

Any later source mutation must update this anchor and invalidate only the evidence affected by that mutation.

### Final local candidate anchor

| Surface | Final local state |
| --- | --- |
| Parent worktree / branch | `/home/operator/source/repos/worktrees/event-runtime-convergence-plan` / `ai/event-runtime-convergence-plan` |
| Provisional parent implementation commit | `7268bf69` (`feat: converge compact transcript history`) |
| Upstream branch / commit | `avalonia/event-runtime-convergence-plan` / `949797902481f1f2e4c6cf80a082b71bd2822104` |
| Parent gitlink | `949797902481f1f2e4c6cf80a082b71bd2822104` |
| Selected identity | exact stamped dev `1.16.2-avalonia.dev`, `linux-x64`, final gitlink/source/name/hash provenance |
| Final reconciliation | selected identity alignment, prior-submit alias handoff repair, obsolete slow-proof cleanup, current docs, and this final ledger are included in the final parent handoff |

The Pass H/M tables below preserve the audit-start findings that drove remediation. They are historical evidence, not the final completion state; final dispositions and proof are recorded below.

## Audit Method

### Pass H — high-level completeness

Map every plan-owned subsystem and acceptance group without inferring detailed completion from the presence of a top-level type, route, or test.

### Pass M — medium-level mechanism completeness

For every high-level group, trace producer or entry point through persistence/transport/transformation/state to each controlled consumer and observable outcome. Record implementation and proof separately.

### Pass D — deep obligation completeness

Check every normative plan detail, including boundary conditions, ownership, lifecycle retirement, exact scope, retry/limit behavior, negative/deletion requirements, generated surfaces, stale controlled callers, and proof route. Reconcile all gaps by root mechanism.

### Read-only audit receipts

- Upstream writer/index/catalog/generated-surface audit: `session-id-0061`.
- Core/Controls/snapshot/controlled-host audit: `session-id-0060`.
- Plan-to-code implementation gap review: `session-id-0059` (`COMPREHENSIVE`, read-only, no executable validation).
- Architecture/rabbit-hole challenge: `session-id-0058` (`SPECIALIST`, read-only, no executable validation).

The coordinator independently checked the material source paths cited by both receipts before adopting their mechanism-level conclusions. Subagent reports are evidence, not completion authority.

### Consolidated continuation-review disposition

Both continuation reviewers found Candidate B to be the correct architecture and found no authority for a replacement design. The selected compact catalog, bounded reconciliation, pre-reducer coalescing, one active acquisition, semantic timeline, one selected body, and one presentation owner remain the intended mechanisms.

The reviews admitted these direct repairs against the frozen plan:

1. **Semantic agreement:** preserve `compaction_owner_marker_id` through protocol parsing; validate canonical replay against session source existence rather than only current-body residency; keep `tool-calls` in `Working`; and ensure Runtime-owned current terminal rows reach the history-session Controls timeline.
2. **Convergence:** delete ordinary update/removal/delta edges that set `_eventTranscriptDirty` and reconstructively reload the baseline; reset overlap ownership per typed GET retry attempt while preserving session-lifecycle stream state; and retire/reacquire installed selected bodies whenever catalog-dirty authority replaces their generation.
3. **Lifecycle:** apply revert cutoff consistently, release presentation ownership on visual detach, make failed attachment transactional, and retire selected demand on snapshot import, session replacement, shutdown, and disposal.
4. **Clean break:** delete obsolete window/range/turn fakes and assertions, stale-live/idle-settlement proof, compatibility aliases/ignored public fields, boundary-era diagnostic names, and contradictory current documentation.

The ordinary-event full-baseline refresh is classified as retained superseded behavior, not an authorized resilience path. Initial connection/reconnect, compact-catalog invalidation, revert, and explicit lifecycle baseline acquisition remain required and are not fallbacks. No source sequence, source-authority watermark, replay journal, polling, FIFO queue, topology failover, compatibility reader, second reducer, or alternate body route is admitted.

The architecture reviewer specifically classified the two remaining window-era failures (`CompactedWindowWaitsForIdleBarrier...` and `CompleteCompactedWindowPreserves...StaleLiveState`) as obsolete proof to delete. Coalesced diagnostics should assert semantic content rather than two physical delta entries. Provisional-alias and semantic continuation/`Working` assertions retain current-contract value and must be repaired or replaced only after tracing their exact behavior.

## Status Taxonomy

| Status | Meaning |
| --- | --- |
| `complete` | Current source, controlled reach, lifecycle behavior, and required focused proof agree. |
| `implemented-unproved` | Source appears complete across audited reach, but a required proof has not run or does not exist. |
| `partial` | Some required source/reach/proof exists, but at least one concrete current obligation is absent or inconsistent. |
| `missing` | Required current mechanism is absent. |
| `obsolete-proof` | Test/fake/doc still asserts a superseded mechanism and cannot prove the current plan. |
| `blocked` | Required proof cannot run in the current authorized environment or an exact hard gate has no honest proof route yet. |
| `not-applicable` | Explicitly excluded or not promoted current scope. |

## Pass H — High-Level Coverage Matrix

These classifications are intentionally provisional until Passes M and D close them.

| ID | Plan-owned subsystem/outcome | Provisional state | Current high-level evidence | Required deeper audit |
| --- | --- | --- | --- | --- |
| H1 | Metadata-only compact-region persistence and writer/import transaction coverage | `partial` | New schema/migration and same-transaction hooks exist, including an immediate CLI import transaction. Normal synchronized writes currently rescan the complete session instead of reconciling the affected region and immediate neighbor; online replay publication is incomplete. | Deep-audit bounded reconciliation inputs, online replay publication, import proof, cleanup/cascade invalidation, and rollback evidence. |
| H2 | Region boundaries and semantic classification | `missing` | The upstream index has a minimal `isSemantic` filter, while parent Runtime/Controls still use superseded work-boundary heuristics. Required explicit marker ownership, full classifier semantics, contradiction rejection, shared fixtures, and exact count validation are absent. | Define the exact missing classifier reach and distinguish deletion of old authority from required replacement behavior. |
| H3 | Catalog paging, transactional ordinary reads, coherent baseline, and selected-body reads | `partial` | Catalog route, fixed paging, Runtime baseline coordinator, selected-region acquisition, and focused tests exist. | Verify exact 50-page semantics/no total cap, opaque cursor behavior, read transaction cuts, complete catalog/current-seam staging, no descriptor-only publication, repeated-cursor rejection, body bounds, and no viewport history demand. |
| H4 | Selected projection, post-commit invalidation, and mutually exclusive topology adapters | `partial` | Both real routes use the fixed selector and exact acknowledgement, and managed applied watermark advances after reducer completion. Neither adapter performs required adjacent complete-update/delta coalescing; advanced owner agreement is incomplete; online replay and exact topology sentinels remain open. | Deep-audit every event family, barrier, owner check, replay route, default/sync projection, retirement, and artifact path. |
| H5 | Runtime event/HTTP convergence and synchronization admission | `partial` | Product Runtime has baseline/selected serialization, revision/tombstone/delta logic, reconnect write closure, and L2 source. The nominal shared kernel/coordinator is test-only and unused. Product scopes omit active-load orphans, cleared-parent markers, selected/exact overlap reconciliation, noReply touch ownership, and several omission/reset rules. | Complete per-scope and per-event deep matrix; separate valid direct code from isolated test-only machinery. |
| H6 | Revert, demand, lifecycle retirement, attachment ownership, drains, and body-free snapshots | `partial` | Body-free schema 2 and numeric guards exist; one owner and one selected request are enforced locally. Revert filters only the public live-message surface, visual detach does not detach ownership, switch/import/dispose retirement is incomplete, and archive-specific public drain remains. | Deep-audit every visibility and lifecycle edge plus exact L3/L6 boundaries. |
| H7 | Controls stable timeline and preserved compact disclosure behavior | `partial` | Visible affordance/layout/copy-only action mechanics are present and fast Controls tests passed, but the timeline is still driven by old work-boundary authority and valid selected-region protocol/zero-part rows are rejected rather than semantically classified. | Deep-audit canonical row semantics and proof coverage without redesigning the UI. |
| H8 | Clean deletion, generated surfaces, controlled callers, diagnostics, and current docs | `missing` | Upstream window/range/turn production APIs are deleted, but dedicated compaction-incident machinery remains end-to-end; parent Core/Runtime/Controls retain old work-boundary/window/archive surfaces and current docs contradict the plan. | Enumerate the complete deletion manifest and historical allowlist. |
| H9 | Validation, exact artifact provenance, ledgers, and local handoff | `partial` | Upstream commits, parent gitlink checkpoint, exact sidecar rebuild, solution build, focused suites, and broad fast-suite evidence exist. | Reconcile exact current test inventory, failed-test dispositions, required slow risks, live source-cut sentinels, generated/schema checks, rendered evidence, Windows handoff, docs, clean final commits, and publication-deferred state. |

## Pass M — Medium-Level Mechanism Ledger

| ID | Authority/mechanism | Producer → consumer map | Implementation evidence | Proof evidence | Medium status and exact gap |
| --- | --- | --- | --- | --- | --- |
| M1 | Transactional compact metadata | `Session.updateMessage/updatePart/remove*` → synchronized `EventV2` transaction → `SessionProjector` canonical rows → `CompactionRegionProjection` → post-commit bridge invalidation | `upstream/opencode/packages/core/src/session/projector.ts:310-393`; `compaction-region.ts:30-108`; `event-v2-bridge.ts:41-59` | Basic catalog mutations and generic EventV2 rollback silence exist and passed previously | `partial`: every complete message/part mutation performs a full session/message/part/descriptor scan (`compaction-region.ts:34-69`), not affected-region-plus-neighbor reconciliation. |
| M2 | Import and replay index truth | CLI import → immediate transaction → canonical rows + reconcile; `/sync/replay`/workspace replay → synchronized projector → canonical rows/index → selected publisher when live | `cli/cmd/import.ts:175-247`; `handlers/sync.ts:37-62`; `core/src/event.ts:476-539` | CLI tests do not exercise persistence; no compact replay fixture | `partial`: import source is atomic but unproved. `/sync/replay` omits `publish:true`; publish-true replay lacks a proven selected advanced-route location/order path. |
| M3 | Region derivation/classification | canonical messages/parts → marker scan → descriptor counts/preview → Runtime descriptor/body validation → Controls semantic rows | `compaction-region.ts:110-175`; parent `Windowing.cs:393-443,836-885`; `OpenCodeControlViewModel.Projection.cs:28-230` | Basic page/count/preview tests; many old work-boundary tests | `missing`: explicit owning-marker metadata is not produced for replay/continue; classifier is only a minimal filter; contradictions are skipped; parent uses a second prompt-grouping heuristic; semantic and part counts are not validated. |
| M4 | Catalog and ordinary transactional reads | `/session/{id}/compaction` fixed pages + ordinary message pages/exact GET → Runtime privately exhausts catalog/current seam or one selected body → coherent baseline/body | `compaction-catalog.ts:16-93`; `message-v2.ts:437-532`; parent `Windowing.cs:286-307,445-587,836-885` | Upstream 51-region/preview tests; focused coherent replacement and selected retirement pass | `partial`: core paging/read transactions are present. Runtime does not validate catalog ordering/uniqueness, selected semantic/part/marker/summary consistency, preceding-summary ownership beyond ID, or event overlap for selected/exact reads. |
| M5 | Selected event projection and adapters | fixed selector/ack → managed `/global/event` channel or advanced `/event` stream → serialized Runtime application lock → reducers → managed applied watermark | `OpenCodeSelectedEventProjection.cs:3-23`; `OpenCodeGlobalEventHub.cs:658-710,2085-2343`; `OpenCodeRuntimeSession.cs:5560-6327` | Isolated selector test and broad topology tests | `partial`: topology exclusivity, exact ack, serial application, and managed post-reducer watermark exist. Required adjacent replacement/delta coalescing is absent from both real adapters; the only coalescer is isolated in unused `TranscriptConvergenceKernel.cs`. Advanced outer/nested session-owner agreement is not enforced. |
| M6 | Product event/HTTP convergence | baseline attempt revision + live revisions/tombstones/delta accumulators → `ConvergeBaselineWithLiveState` → `_liveMessages`/baseline → Controls | `Windowing.cs:22-261`; event reducers `OpenCodeRuntimeSession.cs:8000-8888`; refresh install `:10436-10684` | Focused stale-refresh, delta, removal, prompt, and reconnect tests; isolated kernel tests | `partial`: baseline overlap handles several same-ID cases, but product does not use the shared kernel. Missing-parent parts terminalize instead of using bounded active-load orphans; part-removal does not retain an omitted parent; remove/re-add lacks cleared-parent protection; omitted delta state is not cleared; selected/exact scopes bypass convergence. |
| M7 | L1 admission and priority | refresh message route → shared baseline task; selected request waits/cancels/re-evaluates; invalidation increments demand revision and receives next completion loop | `Windowing.cs:309-391,670-834` | Focused coherent invalidation and selected-retirement tests pass | `partial`: baseline and selected work are serialized, but plan-wide acquisition scopes are not represented in one product coordinator. Test-only `TranscriptAcquisitionCoordinator` is unused, exact/noReply scopes are outside it, and equivalent join does not validate session/scope identity. |
| M8 | L2 retry | each Candidate-B catalog/message/exact GET → independent three-attempt loop inside 30-second deadline | `Windowing.cs:589-635`; `TranscriptGetRetryPolicy.cs` portion at `TranscriptConvergenceKernel.cs:504-545` | Only constant/classifier unit checks; no injected-time transport execution test | `implemented-unproved`: direct source matches core limit shape, but below/at/above attempts, independent per-GET budgets, delays, cancellation, deadline preemption, invalid content/status, retirement, and no write retry lack executable path proof. |
| M9 | `noReply` overlap and write admission | visible-context POST under mutation lease/write permit → returned complete message → live state → concurrent baseline install | `OpenCodeRuntimeSession.cs:1855-1934,13994-14014`; write permit `:5419-5439` | Existing visible-context tests, not focused overlap proof | `partial`: POST is one attempt and write-gated, but `ApplyReturnedMessageAsync` does not mark returned message/parts as touched for an active read, so a concurrent baseline can overwrite or omit it. |
| M10 | Reconnect | selected stream disconnect → close permit → fresh stream → `server.connected` baseline → permit opens after authoritative refresh | `OpenCodeRuntimeSession.cs:5344-5440,5560-5612`; managed equivalent through hub connection epochs | Focused reconnect write-closure tests pass | `implemented-unproved`: core path is present and focused fake proof passes; exact current-RID topology sentinel remains absent. No replay/watermark conflict authority was added. |
| M11 | Revert visibility | session revert metadata → canonical live state → visible projection → catalog/body/events/actions/snapshot/Controls | `_revertMessageId` and visible filtering in `OpenCodeRuntimeSession.cs:14292-14335`; raw baseline/body publication in `Windowing.cs:263-307,763-885` | No baseline/catalog/selected-body revert matrix | `missing`: message cutoff is not centralized across required surfaces and optional-part cutoff is absent. Reverted facts can reach Controls through `TranscriptBaseline` or selected bodies. |
| M12 | Presentation ownership/lifecycle | Control bind → Runtime attach; row selection → Runtime acquisition; collapse/hide/reset/switch/import/detach/shutdown/dispose → cancellation/drain/detach | `OpenCodeControl.SessionLifecycle.cs:25-121,225-301`; `ArchiveMaterialization.cs:38-224`; Runtime `Windowing.cs:637-897`; snapshots `Snapshots.cs:62-272` | Selection-switch and catalog-retirement tests; no complete lifecycle matrix | `partial`: reset/shutdown and selection change are substantially wired. Visual detach/hide drain but retain the Runtime owner; Runtime session switch/import/disposal do not consistently retire selection/owner; public archive-specific drain and controlled caller remain instead of only generalized presentation drain. |
| M13 | Body-free snapshots and L6 | Runtime stable state → schema-2 body-free snapshot → Control decorates bounded persistent expansion state → import validates source/session and hydrates baseline before decoration | `OpenCodeContracts.cs:931-958`; `Snapshots.cs:13-55,274-316,583-712,1121-1154`; Control `axaml.cs:1365-1399` | Body-free snapshot tests exist; exact boundary cases not yet located | `partial`: bodies are not serialized and numeric comparisons accept boundaries/reject above. Old CLR body/work-boundary members and legacy expansion alias import remain; active selected demand is not drained before import; exact 2,048/2,049, 1,024/1,025 and 8 MiB proof is open. |
| M14 | Controls affordance and timeline | baseline descriptors/current seam + selected body → projection → stable `ItemsRepeater` → existing compact disclosure and nested canonical renderer | `OpenCodeControlViewModel.Projection.cs`; `OpenCodeTranscriptDetailViewItems.cs:200-340`; `OpenCodeControl.axaml:688-785` | 550 fast Controls tests passed at anchor; focused copy/focus/anchor tests exist | `partial`: one scroller, `NonVirtualizingStackLayout`, `+`/`-`, pointer/Enter/Space, automation, focus/anchor, and copy-only actions exist. Functional projection still depends on old work boundaries and rejects protocol/zero-part rows rather than classifying them. Rendered and Windows proof remain open. |
| M15 | Controlled hosts | one Control instance/pane → each Control starts its own Runtime; host teardown drains/replaces | DebugHost one-control layout; Zellij creates one control per pane; `MainWindow.cs:3442` drains archive-specific API | Host fast tests passed; no focused distinct Runtime/second-owner acceptance located | `partial`: topology appears one Runtime per Control, but L3 second-owner and remount proof is missing, and Zellij still locks the obsolete public archive drain. |
| M16 | Clean deletion/current docs | remove old upstream and parent routes/contracts/state/tests/diagnostics; regenerate API; update current docs/callers | upstream route/schema deletion is visible; current stale scans enumerate parent and incident surfaces | Fresh migration/API focused tests partly pass; broad fast suite exposes old tests | `missing`: dedicated compaction-incident configuration/storage/route/SDK/Runtime/Controls/SampleHost/LiveSmoke/tests/docs remain. Old work-boundary contracts, capabilities, projection and test fakes remain. Current docs contain superseded `/turns`, window, polling-fallback, archive-drain, and incident-retention claims. |

### Medium-pass conclusions

- The candidate is not merely awaiting final proof. Several source mechanisms required by Gate A, Gate B1, Gate B2, and deletion acceptance are absent or remain dual-authority.
- The selected sidecar schema/catalog/read foundation and visible Controls affordance are real and reusable; they should not be discarded merely because adjacent mechanisms are incomplete.
- `TranscriptConvergenceKernel` and `TranscriptAcquisitionCoordinator` currently prove only themselves. Product Runtime neither instantiates nor references them, and their focused suite does not establish the real managed or advanced producer-to-consumer paths.
- The 17 failing Runtime tests understate the implementation gaps because most fail on obsolete old-authority assertions, while missing current mechanisms have little or no end-to-end proof.

## Pass D — Final Root-Mechanism Disposition

The table below records the first remediation candidate and its then-current proof. It is superseded as a completion claim by the 2026-07-23 post-handoff defect ledger until D01–D21 and the Desktop synchronization-parity test obligation are closed.

### 2026-07-23 Post-Handoff Defect Ledger

All entries trace to the frozen Candidate B behavior and directly reached current callers/tests. They authorize direct repair only; none authorizes replay, sequence/watermark authority, FIFO demand, polling, fallback, a second reducer/body owner, nested scrolling, or whole-timeline virtualization.

| ID | Reached defect | Direct remediation | Current proof state |
| --- | --- | --- | --- |
| D01 | Upstream terminal-summary discovery could select a summary owned by another compaction marker. | Scope discovery to the owning marker. | Upstream focused session/compaction tests and exact artifact build passed. |
| D02 | Failed/incomplete compaction markers could become region boundaries. | Admit only completed markers and retain independent repeated regions. | Upstream core/session focused tests passed. |
| D03 | Fork copied compaction owner/replay/source protocol ids without remapping them to forked identities. | Remap all three protocol identity fields with the fork message map. | Exact fork regression passed. |
| D04 | Replay-derived event publication dropped location, preventing the correct catalog consumer from observing the mutation. | Preserve location through `EventV2` and `EventV2Bridge`. | Event and server-session focused tests passed. |
| D05 | Caller cancellation after durable import commit could suppress required notification/invalidation publication. | Make the post-commit publication tail uninterruptible while restoring external interruption around the complete transaction, including guards/projectors. | EventV2 53/53 passes explicit and external pre-commit cancellation, no-row/no-sequence/no-notification rollback, post-commit completion, and multi-replay stop proof. |
| D06 | Managed subscriber stop did not cancel the generation-owned worker/application token. | Link subscriber cancellation to hub generation and cancel pending application on stop. | Managed cancellation/queue regressions and Runtime fast suite passed. |
| D07 | Selected event adapters admitted incomplete content type, first-event, duplicate-property, required-property, and nested ownership envelopes. | Enforce selected `text/event-stream`, first/unique `server.connected`, duplicate-free JSON, required properties, and complete agreeing outer/nested ownership before coalescing can erase an envelope. | Managed malformed/duplicate tests, advanced missing/contradictory/adjacent ownership tests, parity 22/22, and Runtime fast suite passed. |
| D08 | Connection baseline HTTP blocked the same application lane that must reduce later complete events/deltas. | Start one supervised baseline owner asynchronously; keep writes closed while later selected facts reduce. | Managed/advanced reconnect overlap tests and tagged parity suite passed. |
| D09 | Snapshot import bypassed the production baseline coordinator. | Route import reacquisition through the shared baseline owner. | Snapshot lifecycle tests and Runtime fast suite passed. |
| D10 | Baseline/live publication could retain rows behind the newest marker or admit out-of-scope event rows. | Filter the ordinary current seam at the newest marker and confine historical facts to active exact acquisition scope. | Current-seam/catalog and overlap tests passed. |
| D11 | Catalog invalidation could install a stale fetch, start parallel work, or lose selected demand across descriptor replacement. | Add demand-revision installation guards, dirty-state coalescing, and marker-based selected-demand rebinding. | Coherent invalidation, equal-descriptor reload, selected retirement, and parity tests passed. |
| D12 | Session switch/import/disposal did not consistently retire acquisitions and presentation ownership. | Cancel baseline/selected work, retire the owner, and let an attached Control reclaim ownership on the next session notification. | Lifecycle/owner tests plus Controls and Runtime fast suites passed. |
| D13 | Disconnect queued a pre-stream transcript refresh in addition to the required admitted-generation baseline. | Remove the duplicate disconnect refresh; fresh stream plus one authoritative baseline remains the only route. | Reconnect/write-closure tests passed. |
| D14 | Replay-source validation issued event-adjacent exact message-body GETs. | Resolve canonical replay source ids from selected facts and tombstones only. | Selected-region tests and request-path fast coverage passed. |
| D15 | Complete part updates merged with older partial values instead of replacing them authoritatively. | Install complete part values directly in live, selected, and acquisition state. | Complete-update/coalescing and stale-baseline overlap tests passed. |
| D16 | Missing-parent parts/deltas could outlive acquisition scope or resurrect tombstoned state. | Retain complete orphans only inside the active acquisition; ignore inapplicable deltas and tombstoned late children. | Missing-parent, orphan retirement, remove/re-add, and selected residency tests passed. |
| D17 | HTTP status failures could match textual transient retry phrases. | Carry status as typed inner transport evidence, scan the complete chain for typed status first, and categorically exclude it from L2 retry. | All eight allowlisted outer-text cases plus production status-no-retry and bounded transient retry tests passed. |
| D18 | Controls appended every Runtime message omitted from semantic rows, resurrecting hidden protocol/history rows. | Append only explicit Runtime presentation supplements such as snapshot notices. | Controls projection and complete fast suite passed. |
| D19 | Controls owned a second archive loader/template beside Runtime selected-body ownership. | Select through Runtime, project `SelectedCompactionRegion`, and use the canonical transcript template once. | Focused compaction projection plus Controls 544/544 passed. |
| D20 | Recalled rows displayed granular copy/open actions that were not valid historical operations. | Retain whole-message Copy only while propagating read-only historical state through code, markdown links, reasoning, tool, child, file, retry, and runtime-action surfaces; update Live Smoke expectations. | Comprehensive render-surface regression, canonical predecessor Copy proof, Controls 544/544, and Live Smoke 24/24 passed. |
| D21 | Full transcript sync pruned valid persistent expansion keys merely because a selected body was not currently materialized. | Preserve validated persistent overrides until explicit reset/operator retirement. | Unloaded-tool-key snapshot regression and Controls fast suite passed. |

### Production Desktop Synchronization-Parity Inventory

The executable inventory is selected by `Parity=DesktopSynchronization`. It currently passes 22/22 and exercises production Runtime/coordinator/reducer code; the managed and advanced adapter cases are thin where placement differs.

| Borrowed Desktop behavior | Production-path coverage |
| --- | --- |
| adjacent complete-update coalescing and reducer completion | `AdvancedAdapterCoalescesQueuedAdjacentCompletePartUpdatesBeforeApplication`; `GlobalHubCoalescesQueuedAdjacentPartUpdatesBeforeReducerApplication` |
| single active acquisition, retained demand, and coherent dirty replacement | `CatalogInvalidationDuringBaselinePublishesOnlyCoherentReplacement`; `CatalogInvalidationRetiresSelectedRegionAcquisition` |
| HTTP/event overlap and delta catch-up | `MessagePartDeltaAppliesWhileRefreshMessageFetchIsStalled`; `MultiplePartDeltasSurviveStaleShortRefreshAfterMessageFetchIsStalled`; `FullRefreshDoesNotReplaceAccumulatedStreamingTextWithStaleSnapshot` |
| retained/removed/tombstone precedence | `RemoveAndReaddDuringBaselineCannotRestorePreRemovalParts`; `PartRemovalDuringBaselineRetainsItsFetchedParentMetadata`; `StaleRefreshDoesNotReintroduceLiveMessageOrPartRemovals`; `MessageUpdatedDoesNotClearSameMessagePartRemovalTombstoneForStaleRefresh`; `GlobalHubLifecycleTombstonesRejectStaleSnapshotRouteResurrection` |
| bounded active-load orphan lifetime | `CompletePartForMissingParentLivesOnlyForTheActiveBaselineAndPromotesFromItsResponse`; `UnresolvedBaselineOrphanIsDiscardedWhenTheAcquisitionSettles` |
| selected exact-body overlap | `SelectedRegionAcquisitionPreservesPartEventsForFetchedParents`; `SelectedRegionResidencyAppliesPostLoadUpdateDeltaAndRemovalEvents` |
| per-attempt retry frontier, typed status exclusion, and bounded retry | `SuccessfulRetryUsesItsOwnAttemptFrontierAfterFailedAttemptEvent`; `HttpStatusFailureDoesNotRetryTranscriptGet` |
| fresh-stream reconnect, no replay, baseline write closure, and continued reduction | `ReconnectBaselineMaterializesAllAuthoritativeRoutes`; `FilteredReconnectKeepsWritesClosedUntilCurrentBaselineCompletes`; `ManagedReconnectBaselineFailureKeepsWritesClosedWhileReducingAcceptedEvents`; `GlobalReconnectUsesReconciliationWithoutReplayHeaders` |

| Root group | Final disposition | Final proof |
| --- | --- | --- |
| Semantic producer/parser/classifier agreement | complete | marker ownership survives protocol parsing; canonical replay validates source existence; `tool-calls` remains `Working`; Runtime-owned terminal rows reach Controls semantic projection |
| Event/HTTP and selected-residency convergence | complete | ordinary fallback reload deleted; attempt-local retry frontiers, selected catalog-generation retirement, tombstones, retained parents, bounded deltas, and direct managed/advanced adapter reduction pass focused, fast, and exact-sidecar proof |
| Revert, presentation, and session lifecycle retirement | complete locally | cutoff, attach/detach/remount, second-owner rejection, selected-demand retirement, import/switch/shutdown/disposal, and generalized drain proofs pass; Windows-native operator checkpoint remains separate |
| Preview clean-break deletion | complete | old snapshot fields, window/range/turn routes/fakes, boundary diagnostics, incident machinery, archive-specific drain, compatibility aliases, old generated SDK surfaces, and contradictory current claims are removed or explicitly historical |
| Upstream compact metadata and import transaction | complete | focused OpenCode tests pass existing/new import, derived catalog, rollback silence, paging, preview, event publication, and source deletion; SDK regeneration leaves the upstream tree clean |
| Current sidecar identity and artifact reach | complete locally | upstream `cdbe5a1ab86a91f2e4539a224bc26819b5ad0d3c`, aligned Runtime/SidecarEnsure pins, forced exact-source and app-local `linux-x64` builds, 345/346 SidecarEnsure tests with one Windows-only skip, two-topology source-cut 2/2, all-slow Runtime 18/18 plus Controls 19/19, and zero-warning/error rebuild |

## Failed-Test Reconciliation

Broad fast evidence at the audit anchor:

- Core: 36 passed.
- Runtime: 1,348 passed, 17 failed, 12 skipped.
- Controls: 550 passed.
- DebugHost: 86 passed.
- Zellij SampleHost: 327 passed.
- LSP Broker: 13 passed.
- Live Smoke: 25 passed.

Final reconciliation deleted obsolete route/window assertions, repaired current-contract cases, and removed two slow tests' stale requirement for a `session.transcript-window` refresh summary. Broad runs reproduced two current test-order races. For prompt handoff, the next submit now retains and retires the superseded prior optimistic source ID so delayed events cannot reinsert it or misclassify it as the next alias; the exact regression passed 20 consecutive runs before Runtime and solution-level reruns passed. The failed-submit test now awaits the runtime's existing asynchronous observer lane before asserting its error notification; both focused races then passed together in 10 consecutive runs. One unrelated Avalonia.Headless ownership failure in the Zellij suite passed on exact rerun and the complete Zellij suite then passed 327/327; no product mutation was justified by that environment-only result. A broader 66-test `Risk=RuntimeSidecar` run later timed out in two provider-script tests after 64 passes; both exact tests immediately passed against the same final artifact, while the canonical helper-driven all-slow suite had already passed. The timeout result and exact rerun remain distinct evidence rather than a product bypass.

Replacement-candidate validation at parent `897a0337dfb7067d83e95ad456a2876b24e3ffd3` plus the pending correction found and repaired one same-mechanism revert race: a child-activity snapshot that committed immediately before accepted undo could leave a retained summary after acquisition cancellation. Revert changes now clear committed child-activity state under the state lock before the authoritative baseline rebuild. Two parity tests were also made schedule-deterministic by observing the replacement stream and blocking the production reducer before queueing adjacent updates. Final candidate proof passes SidecarEnsure 345 plus one Windows-only skip, forced exact-source `linux-x64` build, clean SDK regeneration, parity 22/22, Runtime fast 1,334 plus 12 existing skips, Controls fast 544/544, all-slow Runtime 18/18 and Controls 19/19, and serialized solution rebuild with zero warnings/errors. The canonical solution fast route passes Core 34, Runtime 1,334 with 12 skips, Controls 544, DebugHost 86, LSP Broker 13, and Live Smoke 24; the unchanged Zellij SampleHost suite remains 319 passed/8 failed. Five of those sample-host failures passed exact rerun and three reproduced exactly; no Candidate B producer/consumer path or changed sample file reaches those failures, so unrelated sample-host remediation was not admitted. Upstream typecheck retains one known Core environment-test error and 12 known Opencode signal/environment/task/compaction-test/pagination errors; no error was suppressed.

Targeted review `session-id-0057` covered D01–D21 plus correction commit `5917718c` and admitted five direct repairs. Its targeted verifier, `session-id-0056`, verified D07/D17/D20 but first found that `commitSyncEvent` still nested an uninterruptible mask around D05's restored transaction and that five current docs retained fallback/polling/no-copy claims. Upstream `cdbe5a1ab86a91f2e4539a224bc26819b5ad0d3c` restores external interruption around the complete database transaction and keeps only the post-commit synchronization/notification tail protected; EventV2 53/53 proves an externally interrupted replay suspended in a commit guard leaves no event row, sequence row, or notification. The five current-doc claims are removed while intentional negative and historical wording remains. Exact source-workspace-cold/app-local, SidecarEnsure, parity 22/22, Runtime 1,345 plus 12 existing skips, Controls 544/544, all-slow 18/18 plus 19/19, Live Smoke 24/24, and zero-warning/error rebuild proof pass at parent `42dd54f384882990166595e28073636339fd7f8a`; the verifier then closed TV-D05-01 and TV-DOC-01 with no remaining findings. The first all-slow run's advanced source-cut timeout passed exact 2/2 and complete all-slow reruns. Canonical fast remains limited by eight unchanged Zellij SampleHost failures (319 pass), while one transient Controls thread-ownership failure passed exact and complete Controls reruns.

### 2026-07-23 Zellij Repository-Green Follow-Up

Deep read-only review `session-id-0055` rejected the earlier assumption that untouched SampleHost files made the eight red tests unrelated. The current source establishes two direct mechanisms:

1. `AddWorkspaceCreatesSelectsAndStartsGeneratedWorkspacePane` exposes a supported SampleHost defect: `StartAddedPaneAsync` publishes the operation-specific success status, while the asynchronous `pane startup finished` placeholder commit can later replace it with a generic layout summary.
2. The other seven tests inspect chrome, placeholders, or focus before the latest asynchronous render generation has both committed placeholders and completed hydration. `WaitForRenderHydrationAsync` incorrectly treats generation advancement as success instead of following the newer generation to stable settlement; immediate hook removal and fixed sleeps create the same proof defect in reached tests.

The tests' behavior remains current and should be fixed. Candidate B Runtime/event/transcript architecture is not reopened: these tests stub pane lifecycle and no Runtime producer defect was found. SampleHost integration and repository-green completion were narrowly reopened because every detaching render awaits the generalized control presentation drain. UI precedent receipt `session-id-0054` requires no new row, icon, timeout, retry, status framework, layout, focus, automation, or accessibility surface. The implemented repair carries one sample-local startup-status ownership flag through the pending render, follows render generation changes until one latest generation has both committed placeholders and completed hydration, and synchronizes the directly reached tests plus one workspace-removal sibling discovered by the full suite. The exact original eight pass 8/8 and the full Zellij project passes 327/327. One later canonical run hit an unrelated Avalonia.Headless compositor thread-ownership initialization failure in a different Zellij test; its exact rerun passed, followed by two complete green canonical serialized fast runs.

## Adopted Limits And Alternate Paths Under Audit

| ID | Kind | Adopted choice | Audit state |
| --- | --- | --- | --- |
| L1 | synchronization concurrency | zero or one active acquisition per Runtime session; equivalent calls join; distinct selected demand does not queue | adopted and proved by focused plus broad tests |
| L2 | transient GET retry | at most three typed idempotent GET attempts, waits 500/1,000 ms, inside one aggregate 30-second deadline; no mutation retry | adopted and proved, including attempt-local frontier reset |
| L3 | presentation ownership | zero or one attached Control per Runtime; second attachment fails closed | adopted and proved through detach/remount and second-owner cases |
| L4 | catalog page size | zero through 50 descriptors, no caller limit or total cap, opaque continuation cursor | adopted and proved upstream and in Runtime |
| L5 | persisted preview | normalized UTF-16 length <=80 unchanged; above 80 uses first 77 plus `...` | adopted and proved upstream |
| L6 | snapshot envelope | <=2,048 entries, <=1,024 UTF-16 units/key, <=8 MiB snapshot; reject overflow without truncation | adopted and proved by boundary tests |
| A1 | topology route | managed Global Hub or advanced SSE, fixed for Runtime lifetime, never merged/failover | adopted and proved by exact current-RID 2/2 sentinel |
| A2 | reconnect | fresh stream/no replay plus mandatory authoritative baseline before writes reopen | adopted and proved by focused and broad tests |
| A3 | later explicit demand | after exhausted L2, a later operator expansion may start a fresh acquisition; no busy retry | adopted and proved by selected-demand lifecycle tests |

## Done Ledger

- [x] Re-read repository authority and load the worktree workflow.
- [x] Verify the exclusive task worktree, branches, exact parent/upstream commits, gitlink, and clean tracked state.
- [x] Re-read the complete final implementation plan and establish the audit taxonomy.
- [x] Record the high-level subsystem inventory without promoting unverified details to complete.
- [x] Complete medium-level producer-to-consumer maps for H1–H9 across upstream, Core, Runtime, Controls, snapshots, hosts, generated surfaces, tests, and current docs.
- [x] Complete deep obligation audit for every normative requirement and acceptance criterion through the consolidated root-mechanism remediation and final proof pass.
- [x] Reconcile all 17 Runtime failures and relevant skipped tests against current authority.
- [x] Run targeted source/stale/proof checks needed to distinguish implementation gaps from proof gaps.
- [x] Finalize prioritized gap groups, exact completion state, validation limits, and next actions.
- [x] Commit this durable audit artifact on the task branch as part of the final parent reconciliation handoff.
- [x] Record the independent plan-gap and architecture/rabbit-hole reviews and consolidate their accepted direct-repair disposition.
- [x] Read the complete final plan and run the user-authorized six-lane production-code-only post-handoff review.
- [x] Consolidate 27 raw findings into D01–D21 without adding new architecture or product scope.
- [x] Repair D01–D21 across upstream, Core, Runtime, Controls, and controlled callers.
- [x] Complete the production-path Desktop synchronization-parity test inventory and executable coverage (22/22).
- [x] Rebuild the exact selected sidecar and rerun focused, fast, slow-risk, generated-output, and final build validation; record the unrelated Zellij fast-suite limitation without expanding scope.
- [x] Complete targeted post-remediation review and create new clean upstream-plus-parent handoff commits.
- [x] Deep-review and document the eight persistent Zellij failures without baseline comparison.
- [x] Repair the one SampleHost status defect and seven render-settlement test defects; pass exact, project, and repeated canonical validation.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Exact current-RID source-cut sentinels | passed 2/2 for managed Global Hub and advanced per-session SSE against the final `linux-x64` selected artifact | Gate A is closed | none; no sequence, watermark, replay, retry, fallback, or second reducer was added |
| Windows-native visual/lifecycle validation | not run; operator-owned outside WSL | final Windows visual/lifecycle acceptance remains unproved | no WSL interoperability substitute |
| Upstream publication | not requested | no effect on local implementation audit or local commits; eventual parent publication requires upstream reachability first | local-only gitlink remains valid in retained task worktree |
| Full fast Runtime validation | Runtime 1,345 with 12 existing skips, Controls 544/544, Zellij 327/327, and every other fast project pass in two consecutive final canonical serialized runs | Candidate B and repository-wide fast coverage pass | no suppression or out-of-scope mutation |
| Post-handoff code review | targeted review `session-id-0057` admitted five findings; targeted verifier `session-id-0056` admitted the remaining D05 external-cancellation mask and five stale current-doc claims, then verified both repairs clean | no remaining targeted findings | no bypass |
| Desktop synchronization parity inventory | passed 22/22 | production coordinator/reducer plus thin managed/advanced adapter coverage is executable through `Parity=DesktopSynchronization` | no helper-only substitution |
| Zellij repository-green review | deep review `session-id-0055` and UI precedent `session-id-0054` complete; exact eight 8/8, Zellij 327/327, and two final canonical runs pass | sample status ownership and stable latest-render settlement are repaired; Candidate B core remained closed | no baseline comparison or new UI mechanism |

## Next Audit Action

Local implementation, SampleHost remediation, and repository-wide fast validation are complete. Do not publish without explicit authorization; the local-only upstream gitlink remains valid in this retained task worktree. Windows-native visual/lifecycle validation remains operator-owned.
