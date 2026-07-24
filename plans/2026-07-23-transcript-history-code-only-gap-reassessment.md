# Candidate B Transcript History — Code-Only Implementation Gap Reassessment

Date: 2026-07-23

Phase: **C1–C6/R1–R9 implementation, status-liveness QA, final validation, and local handoff complete**

Authority: `plans/2026-07-21-transcript-history-architecture-plan-final.md` remains the sole behavioral authority. This record supersedes only the source-completion status in `plans/2026-07-22-transcript-history-implementation-gap-analysis.md`; it does not add C7, change Candidate B, or promote excluded architecture.

## Decisions for Review

- Candidate B remains the implemented architecture. R1–R9 are closed aliases inside C1–C6; no replacement architecture or C7 was introduced.
- The implementation anchor advances from the reassessment baseline to local upstream `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` plus the retained parent Candidate B task worktree.
- Choice A remains the implemented presentation-state ownership model; no compatibility reader, polling, replay, refresh fallback, retry, or alternate reducer was introduced by final status-liveness stabilization.
- Canonical ownership/order, Runtime acquisition/connection ownership, revert/snapshot/presentation lifecycle, bounded deletion, observer settlement, disposal cancellation ordering, and shared-hub epoch retirement are implemented and covered by focused and broad proof.
- Automated WSL proof is current. Windows-native visual and managed-WSL lifecycle validation remains operator-owned and was not run; no interactive app/provider smoke ran.

## Blockers

- Investigation blockers: none.
- Later implementation blockers established by this review: none.
- Implementation blockers: none.
- Local publication blocker: none because publication was not requested; the clean local-only upstream gitlink intentionally remains in the retained worktree.

Human decisions: none.

## Exact Review Anchor

| Surface | Reviewed state |
| --- | --- |
| Worktree | `/home/operator/source/repos/worktrees/event-runtime-convergence-plan` |
| Parent branch | `ai/event-runtime-convergence-plan` |
| Parent implementation base | `81d499b53969ecb7b5eaca48d5d518a16866d896` plus the final status-liveness Runtime/test/docs repair recorded by the handoff commit containing this ledger |
| Upstream branch | `avalonia/event-runtime-convergence-plan` |
| Upstream commit / parent gitlink | `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` |
| Initial tracked state | expected inherited parent dirt; upstream clean |
| Current evidence | source, focused/broad tests, generation, exact current-RID artifact, docs, and hygiene |

Any later source mutation invalidates only the affected rows below and must update the implementation anchor before claiming closure.

## Six-Scout Wave

All scouts were read-only, analyzed production source rather than tests or documentation, and returned source citations. Reports are evidence; the owner independently checked the material paths and rejected findings that did not terminate at Candidate B or a current controlled production path.

| Lane | Receipt | Owner-synthesized state |
| --- | --- | --- |
| C1 sidecar canonical truth | `session-id-0041` | `partial`: metadata index/catalog/projectors are present; part ownership and cross-layer physical-order authority remain incomplete |
| Core and wire contracts | `session-id-0040` | `present for Candidate B`: no independent plan-owned contract gap admitted after direct caller review |
| C2 Runtime acquisition owner | `session-id-0039` | `partial`: HTTP acquisition still hands publication to another owner and retains correctness reacquisition paths |
| C3 event topology/lifecycle | `session-id-0038` | `partial`: topology selection is fixed, but connection retirement and advanced wrong-session admission are incomplete |
| C4 reducer and C5 Runtime lifecycle | `session-id-0037` | `partial`: shared transition primitives exist; revert, snapshot, and physical-retirement edges remain incomplete |
| Controls and C6 deletion | `session-id-0036` | `partial`: current disclosure/projection is present; dead top-level transcript supplement code and old refresh/tool residue remain |

## Confirmed Remaining Implementation Mechanisms

The scout reports were consolidated by semantic root mechanism. These nine rows are aliases into C1–C6; they do not authorize new packets or excluded systems.

| ID | Packet | Current source gap | Minimum direct outcome |
| --- | --- | --- | --- |
| R1 | C1 | Part ownership is not closed transactionally. `PartUpdated` validates an existing part collision but does not prove that its parent message belongs to the same session; `PartRemoved` reads by the full owner triple and then deletes by only part/session; ordinary hydration selects parts by message IDs without session containment (`upstream/opencode/packages/core/src/session/projector.ts:375-426`; `upstream/opencode/packages/opencode/src/session/message-v2.ts:110-127`). | Validate the canonical parent owner before part insert/update, delete with the complete owner triple, reconcile the validated owner, and keep hydration session-contained. |
| R2 | C1/C2/C4 | Runtime still treats opaque message IDs as physical order. Current-seam filtering, catalog visibility, selected overlap scope, and active region membership use `CompareOrdinal` on start/marker/message IDs even though canonical sidecar order is `(time_created,id)` and import permits later times with independently ordered IDs (`OpenCodeRuntimeSession.Windowing.cs:288-295,431-450,1422-1431`; `OpenCodeRuntimeSession.cs:9181-9190`; upstream `compaction-catalog.ts:25-35`; `cli/cmd/import.ts:100-116`). | Carry canonical acquired boundary/order membership through Runtime state and remove ID-only ordering authority from seam, revert, and region-scope decisions. Do not add a second ordering protocol. |
| R3 | C2/C6 | One acquisition owner does not remain responsible through publication. Baseline HTTP completion is handed to `RefreshAllAsync` for later installation; a superseded result queues another refresh; selected demand links the shared owner to the initiating caller and automatically restarts the same incomplete/error scope with `CancellationToken.None` (`OpenCodeRuntimeSession.Windowing.cs:535-650,1299-1381,1540-1634`; `OpenCodeRuntimeSession.cs:10684-10874`). Dead `FastTranscriptRepair` admission remains beside the active replacement loop (`OpenCodeRuntimeSession.cs:10323-10339`). | Keep ownership through convergence, validation, atomic publication, settlement, and semantic priority reevaluation; make caller cancellation wait-only unless demand is explicitly retired; remove automatic same-scope correctness reacquisition and obsolete repair admission. |
| R4 | C2/C3 | Connection generation does not retire all owned work. Mandatory reconnect state is only a Boolean and baseline scope identity is session-only; selected publication has no connection epoch; managed queued deliveries have no epoch gate after disconnect; advanced EOF drains queued application before retiring the connection; an old baseline can mutate state before the later epoch check (`OpenCodeRuntimeSession.Windowing.cs:535-565,736-750,1413-1418`; `OpenCodeGlobalEventHub.cs:494-562,2294-2352`; `OpenCodeRuntimeSession.cs:4551-4610,5554-5717`). Lifecycle replacement can also clear state without first entering the event application barrier (`OpenCodeRuntimeSession.cs:1378-1422`). | Put the current connection/application generation into the existing acquisition and delivery ownership checks, close writes and cancel/ignore old work at disconnect, and serialize lifecycle replacement with already-admitted application without holding the barrier across HTTP. |
| R5 | C3 | Advanced selected SSE validates canonical outer/nested ownership but silently drops a well-formed event owned by a different session. The nonmatching branch is needed for managed child routing, but advanced topology reaches the same return path instead of terminal admission failure (`OpenCodeRuntimeSession.cs:5983-6038,6116-6157,6330-6359`). | Fail the advanced selected stream terminally when canonical ownership differs from the requested session; preserve the managed-only child/operator/activity branch. |
| R6 | C4/C5 | Revert authority is not preserved through every mutation and refresh. Optimistic submission clears the cutoff before hidden canonical tail cleanup, and a session-info refresh merge updates cutoff fields without reapplying transcript catalog/current-row visibility (`OpenCodeRuntimeSession.cs:2338-2351,10698-10711,13916-13929`). | Keep the old cutoff until canonical physical cleanup/tombstones are established, and reapply the centralized transcript visibility projection whenever accepted session info changes either cutoff. |
| R7 | C5 | Snapshot import runs the normal authoritative baseline and then starts second status/approval/question response frontiers while event application is open; it later installs those staged values without the normal attempt revision checks (`OpenCodeRuntimeSession.Snapshots.cs:93-167`; normal full baseline at `OpenCodeRuntimeSession.cs:4684-4711`). | Treat the completed normal baseline as live authority and apply only bounded snapshot-owned presentation/preferences afterward; remove duplicate route loads that can overwrite newer accepted events. |
| R8 | C5 | Physical presentation retirement is incomplete. The public set enumerates a mutable tombstone dictionary without its state owner, and exact baseline omission removes resident messages without recording them as physically retired, so Controls cannot prune their persistent detail keys (`OpenCodeRuntimeSession.cs:181-186`; `OpenCodeRuntimeSession.Windowing.cs:250-320`; installation at `OpenCodeRuntimeSession.cs:10713-10734`). Presentation attach/detach/null-selection methods also accept calls after disposal (`OpenCodeRuntimeSession.Windowing.cs:1037-1075,1299-1307`). | Publish an immutable retirement snapshot under existing state synchronization, record exact-scope authoritative physical disappearance, and reject presentation mutation after disposal. |
| R9 | C6 | Bounded alternate/dead code remains. The unused top-level Todo/activity transcript block kinds, factories, projection keys, records, and XAML templates have no production producer while nested tool Todo details remain independently used (`OpenCodeTranscriptBlockViewItems.cs:3-19,151-209`; `OpenCodeControl.axaml:341-370`). Runtime retains the obsolete `FastTranscriptRepair` branch, and Live Smoke retains behavior-bearing archive command/helper aliases for the current compact-region path (`OpenCodeRuntimeSession.cs:10323-10339`; `tools/OpenCodeAvalonia.LiveSmoke/LiveSmokeOptions.cs:5-14,111-121`; `LiveSmokeUiHost.cs:170-196,557-574`). | Delete only the dead top-level supplement graph and obsolete repair branch; preserve nested Todo details and generic diagnostics. Rename/remove archive-specific controlled-tool aliases without changing current compact-region behavior. |

## Implementation And QA Closure — 2026-07-24

| ID | Status | Closure |
| --- | --- | --- |
| R1 | passed | Sidecar projector validates canonical parent ownership, deletes by the complete owner triple, reconciles the validated owner, and hydrates parts with session containment. |
| R2 | passed | Runtime carries canonical `(time_created,id)` physical positions through seam, region, revert, and selected-scope decisions; focused boundary/order tests and upstream pagination tests pass. |
| R3 | passed | One transcript acquisition owner retains fetch-through-publication responsibility, semantic priority re-evaluation replaces automatic same-scope reacquisition, and the obsolete repair branch is deleted. |
| R4 | passed | Connection generation owns baseline/application work. Shared-hub product delivery now has per-admitted-epoch cancellation before Runtime retirement; Runtime disposal cancels/unsubscribes before its final application barrier. Exact managed/advanced source-cut and reconnect/disposal siblings pass. |
| R5 | passed | Advanced selected SSE fails terminally for well-formed wrong-session events while managed child/operator routing remains managed-only. |
| R6 | passed | Revert cutoff survives optimistic mutation and accepted session-info changes reapply centralized transcript visibility. |
| R7 | passed | Snapshot import relies on the normal authoritative baseline and applies only bounded snapshot-owned presentation/preferences afterward. |
| R8 | passed | Physical retirement is published as an immutable synchronized snapshot; exact omission and disposal/presentation mutation edges are closed. |
| R9 | passed | Dead top-level Todo/activity projection, obsolete repair admission, and archive-specific Live Smoke aliases/flag are deleted; `--verify-repeated-compaction-regions` is the clean controlled-tool shape. |

The final lifecycle repair preserves one bounded FIFO observer lane per registration. Product event application captures dequeue settlement without awaiting host callback progress; internal state reaches `Ready`, then a blocked observer receives one queued transcript notification before the distinct idle notification after release. Handler throw, observer removal/lane stop, disposal cancellation, unsubscribe, catalog saturation, accepted-prefix failure, and stale epoch rejection all have focused proof. No second lane, timeout fallback, retry, polling, replay, sequence authority, or topology failover was added.

Final status-liveness stabilization keeps equivalent-idle suppression only for `State == Ready`. A direct accepted `session.updated` revert can hide the running tool or pending approval that justified a waiting state; a later canonical idle must therefore rederive the visible state. Complete canonical status parsing now precedes `_statusRevision` advancement, every valid status advances the freshness fence before awaits/application, malformed status advances nothing, and terminal connection ownership prevents a queued idle from recovering `Faulted`. Deterministic tests also prove duplicate idle completes `Cancelling`, Ready-equivalent idle advances exactly once without duplicate State projection, and direct/managed final transcript notification precedes Ready.

## Findings Not Admitted

- `IOpenCodeSession.Messages` is still required for non-history session behavior and Controls appends only explicit Runtime presentation supplements after semantic projection (`OpenCodeControlViewModel.SemanticProjection.cs:23-46`); it is not a second persisted body store.
- `PhysicallyRetiredTranscriptOwnerIds` is the plan-owned pruning contract, not duplicate transcript authority.
- Separate selected/predecessor residency is explicitly allowed, and current source routes both through `ApplyTranscriptLifecycleTransition`; its existence alone is not a second reducer (`OpenCodeRuntimeSession.Windowing.cs:1087-1202`).
- Candidate B requires opaque cursors and explicitly claims no cross-page database snapshot. Base64url decoding in Runtime, a one-transaction unbounded multi-page response, and an additional own-summary body GET were not admitted.
- The plan coalesces adjacent complete **part** updates and compatible text deltas. A new `message.updated` coalescer or a different key was not admitted.
- Snapshot checkpoint references, generic session-catalog identity hardening, managed `permission.updated`/`session.diff` routing, task-key/render compatibility aliases, and remount-specific drain changes lacked a Candidate B supported-path failure and were omitted.

## Recommended Next Implementation Order

1. Close R1 and R2 so every later Runtime decision consumes one canonical owner/order model.
2. Close R3 and R4 together so acquisition, event application, disconnect, cancellation, and publication have one owner and generation model.
3. Close R5 and R6 on that lifecycle foundation.
4. Close R7 and R8 without adding another baseline, owner ledger, or body store.
5. Delete R9 residue after the live mechanisms no longer reference it.

No replay, source sequence/watermark authority, FIFO, polling, correctness retry, fallback, topology failover, compatibility reader, second reducer/body store, nested scroller, provisional row, or whole-timeline virtualization is authorized.

## Validation State

- Production source inspection: `passed` for C1–C6/R1–R9 and the direct lifecycle sibling inventory.
- Focused status/revert/revision/fault/cancel/order proof: `passed` 8/8 in 3.12s after the initial 7/8 run exposed an over-broad fixture and the exact corrected case passed 1/1 in 7.59s. The fixture now closes the initial run-idle phase before proving a Ready-equivalent duplicate.
- Runtime non-slow proof: `passed` 1,345 with 8 expected skips, 0 failures, in 65.63s; after the canonical suite later hit one child-operator fanout timeout, its exact theory passed 2/2 in 2.98s and the full Runtime project passed again at 1,345 with 8 expected skips in 62.73s.
- Upstream proof remains applicable: `passed` for Core event 53/53, Opencode focused 142 passed/1 skipped, two clean SDK generations, and the unchanged clean upstream source. Typecheck remains `failed` only at the known safe baseline classifications: Core 1 environment-test diagnostic and Opencode 9 signal/environment/task/compaction-test/pagination diagnostics; no error was suppressed and final parent changes do not touch upstream/generated source.
- Exact artifact/all-slow proof: `passed` in 144.12s for the current `linux-x64` sidecar, Runtime 18/18 and Controls 19/19 with no skips/failures. The Runtime count includes both `CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology` rows: advanced (`false`) and managed (`true`).
- Solution build: `passed` with 0 warnings/errors in 4.24s.
- Canonical fast proof: `passed` in the final 185.86s run: Core 34, Runtime 1,345 with 8 expected skips, Controls 549, DebugHost 85, Zellij 327, LSP Broker 13, and Live Smoke 24. The first attempt failed only one child-operator timeout after Runtime had already passed fully; exact 2/2 and full Runtime reruns passed. The second attempt failed only the known Avalonia.Headless compositor thread-ownership initialization in unchanged Zellij test `AllActiveSubagentPanelsOpenWhenChildSessionsArriveBeforeActiveTask`; exact 1/1 passed in 1.22s before the final all-green run. No candidate mutation or suppression followed either transient failure.
- Windows-native visual/lifecycle validation: `not run`; operator-owned if later required by an implementation pass.
- Interactive Live Smoke/provider validation: `not run`; explicitly prohibited for this packet.

## Done Ledger

- [x] Load the complete final architecture plan, prior implementation-gap ledger, and plans routing index.
- [x] Verify the assigned worktree, branch, parent commit, upstream commit, gitlink, and clean initial tracked state.
- [x] Dispatch six read-only production-code-only scout lanes in one wave.
- [x] Receive all six reports and record their receipt identifiers.
- [x] Independently inspect the material source paths and reject non-authorizing or plan-incompatible candidates.
- [x] Consolidate the accepted evidence into R1–R9 without adding C7 or replacement architecture.
- [x] Record the current implementation status and recommended next sequence.
- [x] Implement R1–R9 in the explicitly authorized continuation without C7 or replacement architecture.
- [x] Run focused, generated, exact-artifact, parity, project-fast, and headless rendering proof.
- [x] Finish final-tree build, canonical fast, all-slow, docs/hygiene, and local parent handoff commit.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Investigation environment | clear | All required production source was available at the exact anchors | none |
| Executable validation | complete and passing through focused, Runtime project, exact-artifact all-slow, build, and canonical fast proof | Source findings and status-liveness siblings are backed by final-tree executable proof | no bypass |
| Windows visual/lifecycle proof | operator-owned and not run | No Windows acceptance claim | no WSL interoperability substitute |
| Upstream/parent publication | not requested | No effect on complete local implementation/validation/handoff | retain the clean worktree and local-only gitlink; publish only after later authorization |

## Current Handoff

Candidate B C1–C6/R1–R9 and every reached status-liveness sibling are complete against the retained local upstream/gitlink `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`. Final-tree WSL validation, docs/hygiene, and the normal local parent handoff commit are complete. Windows-native visual/lifecycle and `RuntimeWslLifecycle` proof remain `not run` and operator-owned; interactive app/provider proof was not run; publication was not requested. Preserve the retained worktree and local-only upstream gitlink.
