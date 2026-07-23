# Candidate B Transcript History — Code-Only Implementation Gap Reassessment

Date: 2026-07-23

Phase: **six-lane production-source reassessment complete — implementation deferred to a later prompt**

Authority: `plans/2026-07-21-transcript-history-architecture-plan-final.md` remains the sole behavioral authority. This record supersedes only the source-completion status in `plans/2026-07-22-transcript-history-implementation-gap-analysis.md`; it does not add C7, change Candidate B, or promote excluded architecture.

## Decisions for Review

- Candidate B remains the implementation direction. The current tree needs direct completion inside C1–C6, not a replacement architecture.
- The prior “C1–C6 source closure implemented” claim is reopened by current production-source evidence at parent `b02240eb3ffcf85688694f3c9de63e8cd3e3d15d` and upstream `1636d0bd185b90ed282e130d95c4dcf950a50866`.
- Controls' visible compact disclosure and stable semantic timeline are substantially present. Remaining work is concentrated in canonical ownership/order, Runtime acquisition and connection ownership, revert/snapshot/presentation lifecycle, and bounded deletion residue.
- This was source-only analysis. No build, test, restore, generation, sidecar launch, application launch, rendering check, or Windows validation ran.

## Blockers

- Investigation blockers: none.
- Later implementation blockers established by this review: none.
- Implementation and executable validation were intentionally not performed in this prompt.

Human decisions: none.

## Exact Review Anchor

| Surface | Reviewed state |
| --- | --- |
| Worktree | `/home/operator/source/repos/worktrees/event-runtime-convergence-plan` |
| Parent branch | `ai/event-runtime-convergence-plan` |
| Parent commit | `b02240eb3ffcf85688694f3c9de63e8cd3e3d15d` |
| Upstream branch | `avalonia/event-runtime-convergence-plan` |
| Upstream commit / parent gitlink | `1636d0bd185b90ed282e130d95c4dcf950a50866` |
| Initial tracked state | clean |
| Review evidence | production source only; tests and product docs excluded |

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

- Production source inspection: `passed` for the bounded six-lane inventory and owner source checks.
- Build/test/generated/artifact/rendering validation: `not run` by this investigation-only scope.
- Windows-native visual/lifecycle validation: `not run`; operator-owned if later required by an implementation pass.
- Product behavior completion: not claimed.

## Done Ledger

- [x] Load the complete final architecture plan, prior implementation-gap ledger, and plans routing index.
- [x] Verify the assigned worktree, branch, parent commit, upstream commit, gitlink, and clean initial tracked state.
- [x] Dispatch six read-only production-code-only scout lanes in one wave.
- [x] Receive all six reports and record their receipt identifiers.
- [x] Independently inspect the material source paths and reject non-authorizing or plan-incompatible candidates.
- [x] Consolidate the accepted evidence into R1–R9 without adding C7 or replacement architecture.
- [x] Record the current implementation status and recommended next sequence.
- [ ] Implement R1–R9 in a later explicitly authorized prompt.
- [ ] Run the plan-required focused, generated, exact-artifact, parity, fast, slow-risk, rendering, build, and operator-owned proof after implementation.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Investigation environment | clear | All required production source was available at the exact anchors | none |
| Executable validation | not requested in this prompt | Source findings are not executable proof | no source-only bypass; run after implementation |
| Windows visual/lifecycle proof | operator-owned and not run | No Windows acceptance claim | no WSL interoperability substitute |
| Upstream/parent publication | not requested | No effect on local investigation record | none |

## Current Handoff

The current tree is not source-complete against Candidate B. Work should resume from R1–R9 in this file, preserving the existing Controls affordance and the architecture exclusions above.
