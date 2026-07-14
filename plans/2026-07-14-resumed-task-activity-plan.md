# Resumed Task Per-Invocation Activity Plan

Date: 2026-07-14

Status: In progress

## Goal

Make each exact foreground resumed Task invocation show its own running child activity and final count/duration secondary line without inheriting tools or timing from earlier turns in the reused child session.

## Locked Approach

- Extend the repo-selected custom sidecar Task metadata with one private preallocated child-turn message id used identically by the parent Task metadata, child `taskOrigin`, and child prompt.
- Require Runtime agreement among exact structural Task origin, resolved child session, supplied `task_id` when present, and the child-turn boundary before resumed activity is publishable.
- Keep one bounded state-plus-stream lifecycle: initialize only the exact turn, merge canonical `message.part.updated` edges, and reinitialize the same turn on reconnect. Do not parse `message.updated.parts[]`, poll child messages, infer the latest turn, or add a fallback path.
- Aggregate final count/duration only from assistant messages owned by the exact child-turn user message. Keep prior task-key receipts immutable after child reuse.
- Keep approval/question routing policy unchanged; resumed activity eligibility must not broaden operator-interaction routing.
- Reuse the existing control secondary-line slot and grammar. No new UI affordance or layout is required.

## Done Ledger

- [x] Reproduce and trace the fresh-only exclusion across Core, Runtime, Controls, selected-sidecar tests, and docs.
- [x] Audit upstream ordering and reject runtime-only latest-user inference as non-authoritative.
- [x] Obtain explicit authorization to extend the repo-selected custom sidecar metadata contract.
- [x] Add the exact child-turn boundary in the custom sidecar, commit it as `f6211c5e223b8f3a322d7b9ee2858025126145a2`, and publish it on `Simoyd/opencode` branch `avalonia/resumed-task-turn-boundary`; focused Bun execution is blocked by the missing existing preload dependency and no install is authorized.
- [x] Parse and validate exact supplied-child and turn-boundary authority in Runtime.
- [x] Isolate resumed running state/live edges, final aggregation, receipts, and Task lifecycle events per invocation.
- [x] Preserve prior receipts, malformed/inexact/background exclusion, operator-routing policy, lifecycle cancellation/reconnect bounds, conflict-aware message/tool identity, turn-scoped retry exclusion, and source-revision invalidation in deterministic coverage.
- [x] Update deterministic Runtime/Controls/selected-sidecar/snapshot tests and current docs; runnable selected-sidecar execution remains pending publication/provisioning.
- [ ] Run focused validation, canonical fast tests, and every matching slow risk group.
- [ ] Run minimal authorized real-provider Live Smoke proof for fresh then resumed use of one child.
- [ ] Complete independent lifecycle review, final diff/security/artifact checks, and task-branch commits.

## Manual Blocker And Bypass Ledger

- **Custom-sidecar contract:** explicitly authorized by the user. The boundary remains private and is not added to public control contracts.
- **Real-provider access:** available through the existing opt-in Live Smoke profile. Up to 30 Live Smoke calls are authorized; deterministic proof comes first and calls will be used sparingly.
- **Model nondeterminism:** prompts can request sequential tools and child reuse but cannot guarantee response content. Mechanical target, binding, boundary, event, summary, and rendered-control observations remain authoritative; no LLM judge or scorecard will be added.
- **Windows GUI smoke:** not requested. Headless Live Smoke is authorized; desktop app launch remains manual/operator-owned.
- **Fallback/bypass:** none authorized. Missing, conflicting, stale, or out-of-bound turn authority fails closed.
- **Upstream source test:** `bun test test/tool/task.test.ts --preload ./test/preload.ts --filter "execute resumes an existing task session from task_id"` is blocked by `preload not found "@opentui/solid/preload"`. No dependency installation is authorized, so the supported exact-source build route must supply artifact proof after publication.
- **Upstream publication:** resolved with explicit user authorization. Commit `f6211c5e223b8f3a322d7b9ee2858025126145a2` is reachable from `Simoyd/opencode` branch `avalonia/resumed-task-turn-boundary`; no parent branch was pushed.

## Review Ledger

- Root-cause investigate task `session-id-0266` verified the cross-layer fresh-only root cause, rejected latest-user inference, identified the exact upstream boundary requirement, and enumerated coupled acquisition, routing, receipt, sample, snapshot, test, and docs surfaces.
- Comprehensive review task `session-id-0265` found five P1 mechanisms: route-refresh turn loss, order-dependent running ownership/identity conflicts, session-scoped supplied retries, receipt pruning without source-revision validation after origin movement, and ambiguous outer session authority.
- The write owner repaired all five mechanisms and added route authorization, both-order ownership/part/call conflict, snapshot conflict, retry/idle isolation, source-revision eviction, and duplicate/cross-alias session-id regressions. Targeted re-review on the same task returned `targeted-verified` with no remaining P0-P2 findings for those mechanisms.
- Deterministic candidate proof passed for 218 Runtime acquisition/shared-sidecar/route/parsing regressions and 2 focused Controls projection regressions. The solution build passed with sidecar provisioning explicitly disabled; the normal build route is not yet proof because the parent gitlink cannot safely record the unpublished commit.

## Acceptance

One reused child session must produce two separate exact parent Task rows. The resumed row must show running activity and a final count/duration derived only from its new child turn; the first row's receipt must remain unchanged. Nonexistent/mismatched supplied ids, missing/conflicting turn boundaries, malformed/ambiguous/background origins, stale events, and unrelated operator routes must remain fail-closed. Final Live Smoke must show the existing rendered secondary-line UI for the resumed row without fallback behavior.
