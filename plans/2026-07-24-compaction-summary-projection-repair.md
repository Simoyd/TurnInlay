# Compaction Summary Projection Repair Ledger

Date: 2026-07-24

Status: **summary and active-run repairs, required WSL validation, hygiene, and local handoff complete**

Authority: Candidate B in `plans/2026-07-21-transcript-history-architecture-plan-final.md` remains the sole transcript behavioral authority. This ledger records the deterministic latest-summary/predecessor regression, the admitted review repairs, and the independently reached active-run slow-suite proof repair. It does not create C7, reopen architecture, or authorize replay, polling, fallback, a second body store/reducer, compatibility, provisional rows, or visible UI changes.

## Repair Boundary

- Preserve ordinary persisted V1 summary messages and parts as body authority.
- Project the newest visible completed summary exactly once as a normal current-seam top-level message after descriptors.
- Preserve the prior summary exactly once as separately loaded continuity at the start of a later selected region.
- Require coherent baseline authority to contain one exact valid terminal summary while tolerating legitimate incremental live removal/partial re-add ordering.
- Prove repeated compaction, revert/unrevert, catalog invalidation, restart/body-free import, selection retirement/reselection, collapse/re-expand, disposal, and protocol suppression without external provider, LLM evaluation, app launch, or Live Smoke execution.
- Resolve the required all-slow active-run failure through its owning admission/test synchronization mechanism without skip, retry, delay, retagging, assertion weakening, or shared-manager reset.

## Summary Root Cause And Direct Repair

The selected sidecar already persisted each completed terminal summary as an ordinary V1 assistant message and bound its exact identity to the descriptor. Runtime baseline hydration retained that summary, but `OpenCodeTranscriptSemanticClassifier.Classify(...)` unconditionally discarded every `IsSummaryMessage`. The inherited repair admitted the newest descriptor identity, but still loaded/cut the seam after the newest resident descriptor. Revert could hide region 2 while the resident seam remained cut after marker 2, leaving region 1 visible without summary 1.

Runtime now resolves revert visibility before loading the seam and uses the newest visible descriptor marker for initial, invalidated, converged, and live current-seam boundaries. A visibility change that changes that boundary admits the existing single coherent baseline owner; no second load system exists. Revert therefore reacquires after marker 1 and unrevert after marker 2.

The classifier now owns one reusable terminal-summary predicate shared with predecessor validation. Strict coherent baseline classification requires the requested identity exactly once, assistant/summary role, exact marker parent, terminal non-error finish, usable ordinary non-synthetic text, no active tool, and no compaction/replay/continuation carrier. Incremental live classification uses the same predicate but suppresses an absent/partial row rather than faulting, preserving valid event ordering until coherent reacquisition. Selected-region classification still requests no top-level summary and suppresses all summary bodies.

## Active-Run Slow-Suite Root Cause And Direct Repair

The broad Runtime slow suite failed twice at `CustomSidecarArtifactAcceptsActiveRunPromptFollowUpWithFakeProvider` while its isolated rerun passed. A bounded helper-driven sequence of its immediate artifact predecessor plus the failing test reproduced the failure deterministically: 1 passed/1 failed, with `SubmitActiveRunPromptAsync` correctly rejecting while public state was `Running`.

The failure was not a leaked sidecar lease or environment variable. `SubmitAsync` returns after POST commit while its optimistic prompt identity may still await authoritative message reconciliation. The smoke test's “user message exists” condition accepted that optimistic row. Runtime correctly blocks another follow-up while `_optimisticRollbackMessageIds` is nonempty, but the optional session contract and Controls exposed only broad support plus coarse state, so callers had no exact current-admission fact.

`IOpenCodeActiveRunPromptSession.CanSubmitActiveRunPrompt` now exposes the existing Runtime admission predicate. Controls and the controlled LiveSmoke caller consume it; the smoke test waits through `Changed` notifications for that exact fact rather than adding a delay, retry, or polling loop. Focused Runtime proof verifies true → false while optimistic → true after authoritative reconciliation. The previously failing predecessor sequence then passed 2/2 through the current-RID sidecar helper.

## Mechanism Closure Inventory

| Edge | Disposition |
| --- | --- |
| Persisted summary producer and marker relation | proved unaffected: upstream `deriveCompletedRegion` requires one assistant summary parented to the marker, nonempty finish, no summary error, and nonempty canonical text before recording exact id/preview. |
| Catalog summary/predecessor fields | proved unaffected: ordered catalog projection carries exact `summaryMessageID` and prior `precedingSummaryMessageID`; Runtime validates the chain. |
| Wire/schema/generated handoffs | proved unaffected: no upstream route, schema, generated output, or gitlink changed. |
| Core summary contracts | proved unaffected: existing descriptor/current-row/selected-body/predecessor-row facts suffice. The separate preview active-run interface gained exact current admission and all controlled callers were updated. |
| Runtime catalog visibility and current seam | affected/repaired: baseline resolves visibility first and loads/cuts from the newest visible marker; strict summary authority applies at coherent publication. |
| Initial/restart baseline and body-free import | affected through common baseline and proved: exact top-level role is reacquired from persisted authority; snapshots carry no bodies/roles. |
| Catalog invalidation | affected/repaired/proved: full metadata plus visible-boundary seam replacement remains atomic; malformed/missing requested authority fails closed. |
| Live update/removal/re-add | affected/repaired/proved: absent/partial exact summary is temporarily suppressed without terminal fault, reappears once when structurally valid, and passes later strict catalog validation. |
| Revert/unrevert | affected/repaired/proved: region 2 hidden yields summary 1 once top-level; unrevert yields summary 2 once top-level and summary 1 only as region-2 predecessor. |
| Selected/predecessor residency | proved/reused: selected bodies suppress summary carriers; exact predecessor acquisition uses the shared strict predicate and publishes one `PrecedingSummary`. |
| Selection retirement/reselection/disposal | proved by the repeated-compaction test plus existing disposal/presentation contract suites; retired region 2 clears on revert and rematerializes after unrevert/reselection. |
| Physical retirement | proved through existing authoritative omission/rematerialization tests; no new retirement store or alias exists. |
| Replay/continuation suppression | proved by classifier production-path tests; requested summaries bearing those roles fail strict authority. |
| Controls top-level/nested projection | proved unaffected/strengthened: descriptors precede current rows; predecessor is first nested; stable identities survive collapse/re-expand without duplication. |
| Direct/managed event topologies | proved unaffected: both feed the same common baseline/live classifier; no topology-specific summary path changed. |
| Active-run slow-suite state | affected/repaired: exact admission is now public on the optional interface, consumed by Controls/tool caller, and used for event-driven deterministic proof. |
| Shared lease/environment ownership | investigated/proved unaffected by the failure: per-test roots and lease disposal remain intact; no reset or cleanup workaround was added. |

## Preserved Red And Failure Evidence

- Pre-summary-repair exact command failed 0/1 in 298 ms at `Assert.Single(history.TranscriptBaseline.CurrentRows)` because the collection was empty after one completed compaction. Production was not reset to rerun red.
- The inherited post-repair broad slow runs both failed Runtime 17/18 and passed Controls 19/19 at `CustomSidecarArtifactAcceptsActiveRunPromptFollowUpWithFakeProvider`; its isolated helper rerun passed 1/1 in 18s.
- The bounded pre-active-run-repair predecessor sequence reproduced the same rejection: Runtime 1 passed/1 failed, `Active-run follow-up is not allowed while the OpenCode session is 'Running'` at `SubmitPromptCoreAsync`.

## Current Validation State

| Proof | Result |
| --- | --- |
| Exact formerly red summary regression plus strict classifier/authority/lifecycle cases | `passed`: 22/22 in 711 ms |
| Runtime exact active-run admission transitions | `passed`: 2/2 in 417 ms |
| Controls active-run/follow-up focused group | `passed`: 9/9 in 3s |
| Core advanced-contract focused test | `passed`: 1/1 in 2 ms |
| Bounded predecessor → formerly failing active-run artifact sequence | `passed`: 2/2 in 21s through the sidecar helper |
| Runtime affected non-slow suite | `passed`: 1,357 with 8 expected skips in 73s |
| Controls affected non-slow suite | `passed`: 549/549 in 67s |
| Final solution build | `passed`: 0 warnings/errors in 5.33s |
| Canonical fast first final run | `failed`: unchanged Zellij headless compositor thread-ownership initialization in `SlowShellStateSaveDoesNotBlockNavigationAndCoalescesFollowUpState`; all other projects passed |
| Exact Zellij failure then full Zellij project | `passed`: 1/1 in 1s, then 327/327 in 63s; no candidate mutation or suppression |
| Final canonical fast suite | `passed`: Core 34, Runtime 1,357 with 8 expected skips, Controls 549, DebugHost 85, Zellij 327, LSP Broker 13, deterministic LiveSmoke tests 24 |
| Final helper-driven all-slow suite | `passed`: Runtime 18/18 and Controls 19/19 |
| Live Smoke / external provider / LLM evaluation / app launch | `not run`: explicitly prohibited |
| Windows-native / `RuntimeWslLifecycle` | `not run`: WSL interoperability prohibited; operator-owned |
| Upstream tests/generation/typecheck | `not applicable`: upstream source, schemas, routes, generated output, pins, and gitlink are unchanged |

One exploratory focused wave ran independent project builds concurrently and hit shared-output file contention in the Runtime command while Controls passed; the Runtime tests were rerun serialized and passed. A guessed Core filter matched no test; the actual contract test then passed. Neither tooling-selection result is candidate validation evidence.

## Done Ledger

- [x] Verify retained worktree, branch, parent/upstream tips, recorded gitlink, inherited dirt, and ignored sensitive-artifact boundary.
- [x] Read Candidate B, current completion ledger, repair ledger, current truth/contracts, and test-selection policy in full.
- [x] Preserve the deterministic pre-repair red evidence and inherited candidate.
- [x] Repair visible-boundary acquisition/convergence and strict/transient summary classification without alternate authority.
- [x] Add focused missing/duplicate/nonterminal/active-tool/protocol, revert/unrevert, removal/re-add, invalidation, restart/import, and reselection proof.
- [x] Preserve and rerun Controls top-level/nested/collapse behavior through affected suites.
- [x] Reproduce and root-cause the active-run broad-order failure with a bounded predecessor sequence.
- [x] Add exact active-run current admission, update controlled callers/docs, and pass focused plus predecessor-sequence proof.
- [x] Update current truth, transcript projection, control contract, plan routing, and this ledger without C7.
- [x] Run final solution build, canonical fast, and complete helper-driven all-slow validation.
- [x] Inspect final parent/upstream diff/history/hygiene, stage only task files, and create the normal local parent commit.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Live Smoke/external-provider proof | explicitly prohibited and not run | No external provider/model-response or prior evidence is used as executable proof | deterministic application tests only; no bypass of assigned proof |
| Existing ignored `artifacts/live-smoke/` evidence | retained sensitive evidence; path not inspected | Must remain unstaged, unread, and undeleted | none |
| Windows-native validation | not run from WSL | No Windows acceptance claim | no interoperability substitute |
| Publication/merge/cleanup | not authorized | Local task commit only; retained worktree remains | none |
| Required all-slow proof | complete: Runtime 18/18 and Controls 19/19 | Former active-run blocker is resolved in broad order | no skip/filter/retry/suppression |

## Decisions for Review

None. No new limit, alternate path, or material default was introduced.
