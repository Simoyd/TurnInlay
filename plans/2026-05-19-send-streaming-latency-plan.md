# Send And Streaming Latency Plan

Date: 2026-05-19

Branch: `ai/latency-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-latency-plan`

Status: ready for separate implementation prompt; max-confidence review complete; no product implementation in this task.

## Goal

Fix two related responsiveness problems in the reusable runtime/control path without changing product boundaries:

1. A submitted user message should appear in the transcript immediately after Send/Enter instead of waiting for `/prompt_async`, SSE, polling, or refresh reconciliation.
2. Assistant streamed text should update at near-live cadence instead of appearing in roughly one-second chunks.

## User Request Boundary

- Requested now: create this Markdown plan and use max-confidence review for patch 1 and patch 2.
- Explicitly not requested now: implement the patches.
- Later implementation should happen only after a separate implementation prompt.

## Authority Inputs

- `AGENTS.md`: protected-root/task-worktree workflow, runtime/control product boundary, current-RID sidecar validation honesty, active-plan ledger requirements.
- `worktree-flow` skill: task worktree, local branch, and local commit handoff rules for write work.
- `max-confidence` skill: heavier pre-implementation review, parent-owned plan artifact, read-only review lanes, stop before implementation.
- `avalonia` skill: keep UI/control code thin and runtime/session behavior behind normalized contracts.
- Prior read-only root-cause lanes from this conversation:
  - `session-id-1025`: send-list lag and partial streaming cause investigation.
  - `session-id-1024`: streaming delta/root-cause investigation.
  - `session-id-1022`: implementation option ranking.

## Current Evidence Summary

### Send lag

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Composer.cs` routes normal Send/Enter to `SubmitPromptAsync` without appending a local transcript row.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` awaits `activeSession.SubmitAsync` and raises `PromptSubmitted` after the runtime call completes; it does not own authoritative transcript state.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:451-490` creates `promptMessageId`, posts `/session/{SessionId}/prompt_async`, then queues refresh/polling; it does not mutate `Messages` before the HTTP call returns.
- Sidecar-created user messages can arrive through SSE/refresh, but the local UI depends on that route, which explains visible delay.

### Streaming lag

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2337-2377` and `2429-2496` apply live `message.part.updated`/`message.part.delta` while holding `_refreshLock`.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:3103-3193` holds the same `_refreshLock` across full refresh work, including multiple HTTP requests and boundary capture.
- SSE event readers await event handlers before continuing, so refresh work can backpressure later delta handling.
- The explicit streaming notification throttle is small (`12` characters or `50 ms`) and is not a plausible primary cause of one-second chunks.
- UI markdown/render projection may be a secondary cost after runtime event delivery is fixed, but it should not be the first patch.

## Scope

### Patch 1: Runtime-owned optimistic submitted user message

Add a pending user message to runtime session state immediately after creating `promptMessageId` and before awaiting `/prompt_async`.

Expected shape:

1. Build an `OpenCodeMessage` with:
   - `Id = promptMessageId`.
   - `Role = User`.
   - `CreatedAt = DateTimeOffset.UtcNow` or the repo's existing clock convention if one is found.
   - text/attachment/part-derived visible parts that match current transcript projection as closely as current contracts allow.
   - selected model/agent metadata when available and consistent with current semantics.
2. Insert/upsert into `_liveMessages` in stable transcript order.
3. Mark it pending live/local state so stale refresh cannot remove it before sidecar catches up.
4. Rebuild combined state and notify `Transcript | State` immediately.
5. On `/prompt_async` success, keep normal refresh/polling as reconciliation.
6. On `/prompt_async` failure before sidecar accepts the message, remove or explicitly fail the optimistic row; do not leave ghost transcript state.
7. When sidecar SSE/refresh returns the authoritative message with the same ID, reconcile without duplicate rows.
8. Track rollback eligibility separately from pending-live preservation so a failed HTTP submit does not remove a row already accepted by same-ID SSE/refresh.
9. Preserve current control submit semantics: `PromptSubmitted` remains accepted-submit notification after `SubmitAsync` returns, and composer clear/restore behavior stays unchanged unless a later UX patch explicitly changes it.

Patch 1 defaults from max-confidence review:

- Runtime-owned optimistic state remains the default; do not add a public pending-message contract for this patch.
- Build the optimistic row from the same submitted payload branch posted to sidecar. If structured `submission.Parts` are present, mirror current runtime behavior and do not also render `Attachments` locally.
- Represent text and file prompt inputs with existing message part contracts; do not invent an agent-mention transcript part. Agent mentions may contribute their source text where current prompt/message contracts support it, then rely on authoritative sidecar refresh for richer details.
- Use effective selected model/agent metadata, empty diagnostics, and conservative action availability. Do not enable retry or other affordances solely from an unaccepted local row unless rollback/accepted-state behavior explicitly supports it.
- Use a monotonic tail timestamp for local ordering, then let authoritative refresh replace created-time details.
- Roll back on non-cancel submit failure and caller cancellation before acceptance; do not roll back after sidecar/SSE has accepted the same `promptMessageId`.
- Clear optimistic/pending bookkeeping on active-session reset, new conversation, and dispose paths.

Primary files likely touched later:

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- Possibly a narrow runtime test helper/fake-server extension if current tests cannot delay `/prompt_async` without blocking other routes.

### Patch 2: Decouple live SSE mutation from full refresh locking

Allow live message/part delta application to proceed while full refresh awaits network calls.

Expected shape:

1. Split the current `_refreshLock` responsibility into clearer scopes, or shorten refresh critical sections so the lock is not held across HTTP awaits.
2. Preserve a serialized state-merge critical section for `_liveMessages`, part IDs, pending live state, `Messages`, capabilities, work-boundary state, and notification-triggering state.
3. Keep full refresh as reconciliation; it should merge refreshed snapshots with newer live SSE state instead of overwriting it.
4. Preserve ordering semantics for events that target the same message/part.
5. Do not weaken polling/reconnect fallback in the first streaming patch; reduce polling contention only as a later patch if evidence still shows refresh storms.
6. Add a regression test where refresh is intentionally stalled and `message.part.delta` still updates runtime `Messages` before refresh completes.

Patch 2 defaults from max-confidence review:

- Treat patch 2 as a lock-role split, not lock removal and not an event-reader rewrite.
- Preserve sequential SSE handler processing for event ordering; the first fix is to stop refresh HTTP awaits from holding the live state lock.
- Keep one short state-mutation/merge lock for `_liveMessages`, part IDs, pending live/optimistic sets, `Messages`, work boundaries, capabilities, pending approval/question, todo/tool/status state, title/share/revert/busy/retry state, streaming throttle counters, and notification-derived state.
- Use a separate refresh single-flight guard for refresh/poll/recovery work.
- Fetch refresh snapshots outside the state lock, but defer or isolate side effects from loader helpers before doing so. Several current loaders update route/capability/session state and cannot be blindly moved outside the lock.
- Reacquire the state lock once to merge fetched snapshots against current live state, recheck session/generation, and preserve newer live deltas when refresh completion order is stale.
- Consider a local live transcript revision counter as a conservative safeguard: capture before refresh network work, increment on live transcript mutation, and force live-state preservation when refresh raced with live deltas.
- Never invoke session `Changed` handlers while holding the state-merge lock; capture the change kind, release the lock, then notify.

Primary files likely touched later:

- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- Possibly `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Snapshots.cs` if lock/merge helpers already live or should live there.

## Out Of Scope

- Do not implement in this planning task.
- Do not add control-local fake transcript rows as the primary send-lag fix; runtime owns session truth for all host consumers.
- Do not change public control/runtime contracts unless implementation proof shows no internal path can satisfy the behavior.
- Do not change upstream sidecar event semantics for these patches.
- Do not introduce broad UI renderer rewrites, virtualization changes, or markdown incremental parsing until runtime event delivery is proven smooth.
- Do not remove polling/reconnect fallback in patch 2.
- Do not claim live sidecar/manual performance proof from source-only or fake-server tests.

## Implementation Sequence For Later Prompt

1. Re-read `AGENTS.md`, load `worktree-flow` and `avalonia`, verify task worktree/branch/status.
2. Implement patch 1 with focused tests and commit only if requested implementation scope includes durable handoff.
3. Implement patch 2 after patch 1 is green, keeping the lock change minimal and local to runtime session state/refresh mechanics.
4. Run focused runtime tests first, then fast suite and risk-targeted tests required by touched runtime/event behavior.
5. Perform or request manual/live DebugHost smoke only after source tests pass; record any unavailable manual/live proof in this plan ledger.

## Acceptance Criteria

Patch 1:

- Submitted user message appears in `IOpenCodeSession.Messages` before the delayed `/prompt_async` call completes.
- A failed submission does not leave a ghost optimistic message.
- Authoritative sidecar refresh/SSE with the same `messageID` does not duplicate the user message.
- Control consumers benefit through normal session `Changed` events; no control-only echo is required.

Patch 2:

- `message.part.delta` updates runtime `Messages` while a full refresh is stalled in HTTP work.
- Stale refresh cannot overwrite newer live streaming text.
- Existing message/part update, compaction boundary, status, approval/question, tool activity, and capability behavior remains covered by existing tests or targeted additions.
- Streaming notification throttle remains at the current small cadence unless tests prove a different threshold is needed.

## Validation Strategy For Later Implementation

- Focused runtime tests:
  - delayed `/prompt_async` optimistic message visibility before the delay gate is released;
  - failed delayed submit removes the optimistic row after exception;
  - caller cancellation before acceptance rolls back, while same-ID accepted SSE/refresh prevents rollback;
  - no duplicate after authoritative refresh/SSE with the same `messageID`;
  - structured text/file prompt parts render honestly without unsupported fake agent-mention transcript parts;
  - stalled refresh does not block live `message.part.delta` application;
  - multiple deltas preserve order while refresh is stalled;
  - stale/short refresh released after newer live deltas does not replace accumulated streaming text with fragments.
- Test helper expectations:
  - Add narrow deterministic `TaskCompletionSource`/gate support to `FakeOpenCodeServer` for delayed `/prompt_async` and stalled refresh routes if existing helpers cannot express those races.
  - Prefer causality assertions over elapsed-time assertions: the row or delta must be visible before the gate is released.
- Existing relevant runtime tests:
  - `MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments`.
  - Existing submit/session/catalog/status tests affected by changed state transitions.
- Broader validation after code changes:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"`.
  - `Risk=RuntimeSidecar` or exact sidecar smoke only when claiming current-RID sidecar route/event proof.
  - `git diff --check` and conflict-marker scan.
- Control validation:
  - Runtime tests are sufficient if only runtime session behavior changes and existing control tests continue to cover session-driven transcript updates.
  - Add or update control tests only if implementation touches composer clear/restore behavior, scroll behavior, rendering, or public control behavior.
- Manual/live proof:
  - DebugHost or sample-host smoke measuring send-to-row latency and observing streamed text cadence against the current-RID custom sidecar.
  - If manual/live proof is unavailable in the implementation turn, record it as not run/deferred; do not claim runtime/artifact performance completion from fake-server tests alone.

## Max-Confidence Review Plan

Planned read-only investigate/xhigh lanes:

1. `session-id-1010`: runtime state and optimistic-message correctness.
2. `session-id-1009`: concurrency/locking/SSE ordering correctness.
3. `session-id-1008`: testability and fake-server/live-validation strategy.
4. `session-id-1007`: control/UI/performance integration fit.

Reviewer agents must not edit files, update this plan, run builds/tests/restores, create worktrees, stage, commit, push, merge, or clean up.

## Synthesized Review Findings

- No lane found a human-needed product decision or true blocker.
- Patch 1 needs two private bookkeeping concepts: pending-live preservation for stale refresh and rollback eligibility for not-yet-accepted HTTP submit. That avoids both ghost rows and accidental removal after same-ID sidecar acceptance.
- Patch 1 should not change public contracts or control submit events. It should use existing message part/action/metadata contracts conservatively and defer richer sidecar-authored details to authoritative refresh.
- Patch 2 should split lock roles instead of removing serialization. Live SSE handlers should remain sequential; refresh should become fetch-then-apply, with side-effecting loader helpers audited before any HTTP awaits are moved outside the state lock.
- Refresh completion order is not freshness order. The implementation should merge against current live state at apply time and optionally use a live transcript revision counter to preserve newer live deltas.
- Tests need deterministic gates in `FakeOpenCodeServer` for delayed `/prompt_async` and stalled refresh, plus causality assertions that prove updates happen before gates release.
- Runtime-only changes should be sufficient for the control initially because `OpenCodeControl` already syncs from `IOpenCodeSession.Messages`; composer clear-first and UI renderer optimization remain follow-ups unless later measured evidence requires them.
- Manual/live current-RID sidecar smoke remains necessary for final perceived latency claims after implementation; fake-server tests prove mechanics only.

## Defaults And Decisions Made

- Use runtime-owned optimistic state, not control-only local echo, because `IOpenCodeSession` is the source of transcript truth for reusable control and host consumers.
- Keep patch 1 and patch 2 separate for safer validation and rollback.
- Keep polling/reconnect fallback unchanged in patch 2; only reduce contention after evidence proves it remains necessary.
- Treat UI markdown/render optimization as follow-up only if runtime delivery is smooth but visible rendering remains chunky.
- Preserve current composer clear-on-success and draft-restore-on-failure behavior in patches 1 and 2; earlier clear/restore is a separate UX patch.
- Do not notify session/control handlers while holding new state locks.

## Human-Needed Decisions

- None identified. The plan uses conservative repo-local defaults.

## Gaps, Concerns, And Blockers

- Patch 1 must define exact rollback vs failed-visible behavior for a submission accepted locally but rejected before sidecar persistence; default is remove the optimistic row when `/prompt_async` throws before acceptance.
- Patch 1 must ensure prompt parts/attachments render honestly; if current contracts cannot represent attachments locally, the implementation should display text immediately and rely on authoritative refresh for richer attachment detail rather than inventing unsupported fake parts.
- Patch 2 has real concurrency risk; implementation should prefer minimal lock-scope reduction over a broad event-pipeline rewrite.
- Patch 2 must audit side-effecting refresh loaders before moving HTTP awaits outside the state lock; blindly moving existing calls would be unsafe.
- Current `FakeOpenCodeServer` may need small gated-response helpers to test these races deterministically.
- Live/manual latency proof may require operator environment and current-RID sidecar availability; source tests can prove mechanics but not final perceived performance.

## Plan-Only Validation Evidence

- passed: `git diff --check`.
- passed: conflict-marker scan over edited plan Markdown using the repository search tool after `rg` was unavailable in this shell.
- not applicable: product build/tests; this task only created and indexed a Markdown plan and did not touch product code, contracts, runtime behavior, build files, or tests.

## Flat Done Ledger

- [x] Loaded `worktree-flow` before write work.
- [x] Loaded `max-confidence` for this plan.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-latency-plan` on branch `ai/latency-plan` from `origin/dev`.
- [x] Created initial dated plan artifact.
- [x] Run max-confidence read-only review lanes.
- [x] Synthesize review findings into this plan.
- [x] Run docs-only validation for the plan artifact.
- [x] Prepare the plan-only handoff commit.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Handoff Notes For Later Implementation

- This plan is not an implementation record yet; it is a reviewed handoff for future implementation.
- Later implementation should continue from a valid task worktree/branch under the repo workflow and update this plan with implementation evidence if it remains the active plan.
- Do not promote UI renderer optimization into the implementation scope unless patch 1 and patch 2 leave a measured visible streaming gap.
