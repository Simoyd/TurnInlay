# Session-Local Task Binding Failure Handoff

Date: 2026-07-15

Status: Historical investigation handoff; superseded for current repair routing

## Supersession Note

A full dump of the still-broken Zellij SampleHost process proved the exact root cause after this handoff was written: the pong Runtime's managed-global subscriber queue reached its hardcoded capacity of 64, `OpenCodeGlobalEventHub` faulted and stopped that subscriber, and `OpenCodeRuntimeSession` silently retained the faulted subscription. The same dump showed the ChildSessions route remained `Supported` and retained queue entries included current-session, diagnostic/catalog, and unrelated same-directory traffic.

Use `plans/2026-07-15-global-event-subscriber-overflow-repair-plan.md` as the current authority for evidence, reasoning, scope, and the selected no-fallback repair. The ranked theories and proposed diagnosis strategy below are retained only as historical investigation context and must not guide implementation.

## Purpose

Preserve the exact symptoms, database evidence, event evidence, scope corrections, working theories, and proposed automated diagnosis strategy for a fresh foreground Task that completed successfully but remained a generic `Tool — task` row without child navigation or the normal activity/duration line.

This handoff is intended for a later max-reasoning source review. It separates proven facts from hypotheses so reviewers do not turn a plausible race into an assumed root cause or add retries/fallbacks before reproducing the failed invariant.

## Current Scope

The only current issue is the fresh, correctly parented pong/Pane behavior in one long-lived SampleHost pane/runtime:

- the Task tool creates and completes a real child session;
- the parent receives the child result;
- the sidecar persists the correct parent, child, Task origin, source message, tool call, child turn, and child edge events;
- the control nevertheless renders a generic completed Task row;
- the child-navigation affordance is absent;
- the normal second line containing child activity/tool count and elapsed time is absent;
- later fresh Tasks in that pane show the same broken presentation;
- a new pane works against the same app/shared sidecar;
- recreating the environment/runtime from copied persisted state also restores correct behavior.

Do not broaden this work into background Task support, Day Trading workflow policy, portable packaging, environment migration, or a generic Task presentation redesign.

## Explicit Scope Correction: Disregard The Day Trading Cross-Parent Resume

A separate Day Trading occurrence used a nonblank `task_id` loaded from a repository-policy handoff file. Its child session retained a different durable parent while its latest Task origin moved to the active parent. That database fact was real, but the operator identified why the agent intentionally reused the ID and explicitly removed that documentation/guardrail issue from this task.

Do not use the Day Trading cross-parent resume as the explanation for the pong failure. Do not repair or further investigate that workflow in this task.

## Exact Pong Reproduction

### Active parent

- Parent session: `session-id-0260`
- Workspace: `/home/operator/source/repos/OpenCodeAvalonia`
- Target: managed WSL, `Ubuntu-24.04`
- Model/agent shown by the SampleHost: `openai/gpt-5.6-sol`, `build`
- The pane had been long-lived and the conversation had been compacted once according to the operator.

### Task submission

A brand-new Scout Task was dispatched with:

- description: `Output pong`
- prompt: output exactly `pong`
- `task_id`: blank
- background mode: absent/false

The Task tool returned child session `session-id-0243` and the child returned `pong` successfully.

### Broken visible result

The parent transcript rendered:

- `Tool — task: Output pong — Completed`
- no child-navigation affordance;
- no specialized `Scout Task — Output pong — Completed` first line;
- no second-line child activity/tool-count/duration summary.

The expanded tool card still showed valid parent/child metadata and a completed result. Therefore the upstream Task execution completed while the Runtime/Controls binding and presentation did not converge.

## Direct Sidecar Database Evidence

The exact records were queried read-only from:

`/home/operator/.local/state/opencodeavalonia/v0.1/sidecar-state/data/opencode.db`

No auth/config content or unrelated transcript content was inspected.

### Durable session identity

For child `session-id-0243`:

- durable `session.parent_id` = `session-id-0260`;
- workspace/directory = `/home/operator/source/repos/OpenCodeAvalonia`;
- `metadata.taskOrigin.parentSessionId` = `session-id-0260`;
- `metadata.taskOrigin.sourceMessageId` = `message-id-0004`;
- `metadata.taskOrigin.toolCallId` = `call-id-0001`;
- `metadata.taskOrigin.childTurnMessageId` = `message-id-0005`.

### Parent Task identity

Parent Task part `part-id-0001` records:

- parent message = `message-id-0004`;
- status = `completed`;
- supplied `task_id` = blank;
- metadata parent = `session-id-0260`;
- metadata child = `session-id-0243`;
- metadata child turn = `message-id-0005`.

### Child turn

The child contains the expected new user turn and a completed assistant turn. The child assistant completed normally with no recorded message error.

### Proven conclusion

The pong child is not mis-parented. Parent identity, child identity, source message, tool call, child turn, and Task origin agree exactly. The generic presentation cannot be explained by the Day Trading cross-parent mechanism.

## Direct Persisted Edge Evidence

The child aggregate has a complete persisted event stream:

- sequence 0: `session.created.1`;
- sequence 1: `session.updated.1` with the exact Task origin;
- sequence 2: `session.next.model.switched.1`;
- subsequent child message/part/session updates through sequence 16;
- later `session.updated.1` events at child sequences 5, 7, and 15 retain the exact parent and Task origin.

The `session.created.1` edge contains:

- child ID `session-id-0243`;
- parent ID `session-id-0260`.

The subsequent `session.updated.1` edges contain:

- the same durable parent;
- Task-origin parent `session-id-0260`;
- source message `message-id-0004`;
- tool call `call-id-0001`;
- child session `session-id-0243`.

### Proven conclusion

The sidecar persisted the correct child creation and identity edges. The failure is downstream of sidecar persistence: event delivery/consumption, route reconciliation, lifecycle projection, bound-Task publication, or Controls presentation.

Persisted events prove what the sidecar committed; they do not by themselves prove that the active Runtime instance consumed every edge.

## Second Fresh Task In The Same Broken Pane

A later brand-new Scout Task requested exact output `Pane`:

- `task_id`: blank;
- child session: `session-id-0241`;
- tool result completed and returned `Pane`;
- expanded metadata identified the active parent and new child;
- visible presentation remained generic and still lacked child navigation and the second line.

This second occurrence was operator-observed from the expanded tool card. It was not separately database-correlated because the pong record already provides the complete direct identity and edge proof.

## Recovery And Isolation Observations

### New pane works

The operator opened a new pane in the same running SampleHost. Fresh Tasks worked there while the original pane/session remained broken.

This is strong evidence against:

- provider-wide failure;
- sidecar-process-wide Task failure;
- app-wide event-stream failure;
- generic inability to create child sessions;
- platform-specific Task execution failure.

A new pane creates a new control/runtime-session instance. The isolation pattern therefore points toward state retained by the broken pane's `OpenCodeRuntimeSession` or a session-scoped subscription/reconciliation owner.

### Copied persisted state works in a fresh dev runtime

The operator copied the v0.1 Windows and managed-WSL state into the `source-dev` profile and launched current source with `run-windows.cmd`. The Windows shell state and managed-WSL sidecar state must both be copied because the UI is on Windows while managed-WSL conversations live under the WSL profile.

After the correct WSL state was available, fresh Task behavior worked in the copied environment. The same persisted conversations can therefore work under a fresh environment/runtime process.

This is evidence against persisted conversation corruption as a sufficient cause. Because profile identity, sidecar process, and Runtime process changed together, it does not prove that SampleHost restart alone is sufficient, although restart is expected to clear the same process-local state.

### Lock-file copy failure

A transient state-copy complaint about a lock file was unrelated to the 404s seen during the first dev launch. Those 404s occurred because shell state referenced managed-WSL sessions while only the Windows profile had initially been copied. The missing sessions lived in the WSL v0.1 sidecar database.

## What The Symptom Means In Current Presentation Semantics

The generic first line is significant:

- Controls specializes a Task row only when it receives a usable verified `OpenCodeSessionBoundTask`;
- navigation and child summary data are attached to that verified binding;
- parent tool metadata and parent tool elapsed time are not treated as sufficient child authority;
- therefore a generic first line plus missing navigation plus missing second line means the control did not receive or accept a usable exact bound Task for that invocation.

The child itself completed. This is a binding/reconciliation failure, not proof that the agent failed to run.

## Ruled Out Or Materially Downgraded

### Ruled out for pong

- Cross-parent child reuse: exact pong parentage is correct.
- Nonblank `task_id`: pong and Pane were fresh Tasks with blank `task_id`.
- Experimental `background=true`: absent for these Tasks.
- Child execution failure: both children returned successful results.
- Sidecar failure to persist child edges: correct creation/update edges exist.
- Windows-versus-Linux sidecar behavior as the primary mechanism: equivalent visible symptoms occurred with Windows app-local and managed-WSL contexts, while the correctly parented pong failure is downstream in shared .NET Runtime/Controls behavior.
- A deterministic transcript-length display fallback: the same persisted conversation works in a fresh Runtime. Length may still increase race probability.

### Separate ruled-out lookalike

Earlier Live Smoke proved that deliberately enabled experimental background Tasks produce a persistent generic completed row by current foreground-only projection policy. The operator did not enable that mode, and pong has foreground/fresh identity. Keep that result as a separate lookalike only.

## Most Important Diagnostic Clue

The broken state is sticky for one pane/runtime while another pane works against the same shared sidecar. This points away from a one-frame render race and toward a monotonic or retained per-runtime-session state transition that does not recover when later valid child facts arrive.

The likely invariant violation is:

> A valid fresh child can be correctly created, persisted, completed, and returned to the parent, yet the owning Runtime instance never converges from generic Task metadata to one exact bound Task.

## Ranked Root-Cause Theories

These remain hypotheses until the exact pong sequence or an automated equivalent reproduces the failure inside the .NET Runtime/control test boundary.

### 1. Child-session route support becomes sticky `Unsupported`

This is the strongest current source-level theory because it matches the session-local, restart-cleared behavior.

Prior source inspection found:

- optional-document transport maps HTTP 404 to `null`;
- a null `/session/{id}/children` response marks the `ChildSessions` route unsupported;
- later child requests short-circuit while unsupported;
- that route envelope is Runtime-instance state and is not reset by active-session clearing.

Candidate race:

1. Parent Task metadata identifies a child before child creation is route-visible.
2. Runtime performs an early child lookup and receives a transient 404/null.
3. Runtime permanently marks the child route unsupported for that pane/runtime.
4. Correct child creation/update edges arrive later.
5. Reconciliation never performs authoritative child discovery again.
6. Every later fresh Task in that pane remains generic until a new Runtime instance is created.

This theory must be verified against current code and reproduced. Do not add retries merely because it fits.

### 2. Per-session edge subscription/replay race

The child aggregate begins at its own sequence 0 while the parent aggregate already has a high event sequence. A parent-owned Runtime may learn the child ID between subscription/replay boundaries and fail to subscribe/replay the new aggregate. Persisted edges would be correct while the active Runtime never consumes them.

Questions:

- How does a parent Runtime discover and subscribe to a newly created child aggregate?
- Can creation occur between parent metadata processing and child edge registration?
- Is the child creation edge routed globally even when the aggregate was previously unknown?
- Does reconnect/replay include dynamically discovered child aggregates?
- Can an aggregate cursor or deduplication key incorrectly suppress child sequence 0/1 after a high parent sequence?

### 3. Synchronization generation, cancellation, or stale-publication race

Heavy parallel agent activity may cause overlapping message refresh, child refresh, event processing, and control synchronization. A newer valid child snapshot may be cancelled or overwritten by an older empty result.

Questions:

- Are sync generations compared before every publication?
- Can one refresh cancel the only operation that learned the child?
- Can an empty/stale child snapshot publish after a richer edge-derived snapshot?
- Can state-lock contention drop an event or leave reconciliation pending indefinitely?

### 4. Lifecycle rejection is retained without reconsideration

Runtime may see an incomplete child candidate before Task origin or structural parent metadata is complete, reject exact projection, and never reconsider after later correct facts arrive.

Questions:

- Which caches retain rejected/inferred candidates?
- Which event kinds invalidate/rebuild lifecycle projection?
- Does a later `session.updated.1` with exact Task origin force reconciliation?
- Can completion arrive before exact binding and freeze only generic presentation?

### 5. Long conversation, compaction, and high event count increase race probability

Conversation length is not a sufficient cause because the same persisted conversation works in a fresh Runtime. It may be a trigger through:

- paged/trimmed message synchronization;
- compaction-related reprojection;
- higher event volume and coalescing;
- longer refreshes overlapping child creation;
- more cancellation/state-lock contention.

Do not search for an intentional display-size fallback first. Compare short and synthetic long/compacted sessions under identical event timing.

## Prior Live Smoke Evidence And Its Limit

The existing Live Smoke harness exercised:

- fresh and same-child foreground Tasks;
- one and two active parent sessions;
- one, three, five, and ten child Tasks;
- Tasks born and completed while the target control was detached;
- full-turn inactive-workspace lifecycle;
- compaction before later Tasks;
- 12 through 42 workspace switches;
- current-RID Linux selected-sidecar runs.

Those runs remained healthy. They prove that tab detachment, compaction, same-parent resume, and moderate event churn are not sufficient. They did not reproduce a pane-local poisoned Runtime state or the exact high-parallel timing that preceded the operator's real failure.

Do not spend more provider budget repeating the same healthy topology.

## Required Automated Diagnosis Strategy

### Principle

Reproduce before repairing. Use the exact pong facts first. Artificial failures and timing permutations are secondary tools, not substitutes for the exact sequence.

### Stage 1: exact deterministic sequence

Drive the real Runtime/event-hub/control code with this factual order:

1. Parent Task part appears with a blank supplied `task_id` and identifies a new child.
2. Child `session.created.1` records the correct parent.
3. Child `session.updated.1` records exact Task origin.
4. Child user/assistant turns run and complete.
5. Parent Task completes with the correct child metadata/result.

Assert eventual convergence:

- exactly one bound child Task;
- child navigation available;
- specialized `Scout Task` presentation;
- final child activity/duration summary.

If exact replay fails, trace the first divergence and stop theorizing.

### Stage 2: controlled race matrix

If exact replay is healthy, vary only evidenced boundaries:

- parent metadata before/after child creation;
- child creation before/after child-route lookup;
- initial children response empty, 404, or valid;
- child origin before/after child message completion;
- parent completion before/after child reconciliation;
- overlapping refresh generation/cancellation;
- separate parent/child aggregate delivery and replay;
- short versus synthetic long/compacted parent state;
- one versus many concurrent parent sessions and children.

The mechanical failure condition is:

> Sidecar truth has one correctly parented completed child and the parent Task identifies it, but Runtime still publishes no usable exact bound Task after a bounded convergence interval.

### Stage 3: automated stress

Run thousands of deterministic/fuzzed schedules without provider calls. Stop on the first invariant failure and preserve the seed/schedule. Minimize that schedule into a stable regression.

### Stage 4: live confirmation

Use provider-backed Live Smoke only after the deterministic mechanism is selected and repaired. Live confirmation should be one automated bounded run, not an operator-driven diagnostic loop.

## Automatic Diagnostic Trace Required On Failure

Use a bounded redacted ring buffer or equivalent test evidence. Capture automatically:

- Runtime instance and active parent token;
- child-route support state and every transition;
- child-route request generation and HTTP classification;
- event source, aggregate token, sequence, type, received/ignored decision;
- subscription/replay registration and cursor state;
- synchronization generation, cancellation, lock acquisition, and publication decision;
- lifecycle candidate identity and exact rejection reason;
- bound-Task publication/removal;
- completion receipt and activity-summary publication;
- final Controls presentation classification.

Exclude prompts, outputs, transcript text, credentials, raw auth, filesystem contents, and unrelated sessions.

## Max-Reasoning Review Lanes

Use independent read-only review lanes only when they are materially distinct:

1. Child route support and 404/null/unsupported state transitions.
2. Global event hub, aggregate discovery, replay, cursor, reconnect, and edge routing.
3. Runtime synchronization generations, cancellation, locks, stale publication, and lifecycle cache invalidation.
4. Exact Task lifecycle/binding authority and Controls presentation handoff.
5. Deterministic replay/stress harness design using existing repository test infrastructure.

Reviewers should return source-backed candidate mechanisms, all affected state transitions, and the smallest proof needed to accept or reject each theory. They must not implement fixes or recommend generic retries without a reproduced causal chain.

## Questions The Review Must Answer

1. Which exact per-`OpenCodeRuntimeSession` state survives after one child discovery failure?
2. Can any transient 404/null permanently disable future child discovery?
3. Does `ClearActiveSessionState()` reset every child-route, event, lifecycle, and reconciliation state owner?
4. How does a parent Runtime begin observing a child aggregate created after parent subscription?
5. Can parent and child per-aggregate sequences be conflated or deduplicated incorrectly?
6. What operation guarantees eventual authoritative child reconciliation after Task metadata identifies a child?
7. Can an older empty refresh publish after newer exact edge state?
8. Can cancellation or state-lock contention drop the only reconciliation trigger?
9. Are rejected lifecycle candidates rebuilt when Task origin becomes exact?
10. Why does a new pane/runtime recover while the old pane remains broken against the same shared sidecar?

## Repair Gate

Do not select a product repair until one automated reproducer identifies the first invalid transition. In particular, do not yet add:

- generic retry loops;
- unconditional polling;
- fallback identity matching by title/order;
- fabricated child durations;
- relaxed parent/source/tool identity checks;
- broad cache resets;
- platform-specific workarounds.

The correct repair must restore convergence while preserving exact child authority, route security, cancellation semantics, and shared-sidecar isolation.

## Definition Of Success

- The exact or minimized race fails deterministically before the fix.
- The first invalid Runtime/event/lifecycle transition is identified from automatic evidence.
- The narrow repair addresses that transition rather than masking it.
- The regression proves navigation, specialized Task grammar, and final activity/duration.
- High-parallel deterministic stress remains healthy across many schedules.
- One automated live-provider confirmation passes.
- No manual screenshots, repeated keyboard diagnostics, or multi-day operator evidence loop is required.

## Flat Done Ledger

- [x] Reproduce a fresh completed child with generic Task presentation in a real long-lived pane.
- [x] Prove pong parent/child/source/tool/turn identity directly from the sidecar database.
- [x] Prove correct persisted child creation/update edges.
- [x] Prove the child executed and returned successfully.
- [x] Observe a second fresh Task with the same broken presentation in the same pane.
- [x] Observe that a new pane works against the same app/shared sidecar.
- [x] Observe recovery under a fresh dev environment/runtime using copied persisted state.
- [x] Remove the Day Trading cross-parent documentation/guardrail issue from scope.
- [x] Record ruled-out explanations, ranked theories, and the automated diagnosis strategy.
- [ ] Complete max-reasoning source review across the distinct lanes above.
- [ ] Build the exact deterministic replay and automated invariant detector.
- [ ] Identify the first invalid state transition.
- [ ] Select and implement a narrow repair only after causal proof.
- [ ] Validate deterministic stress and one automated live confirmation.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed evidence or decision | Bypass/fallback | Status | Next action |
| --- | --- | --- | --- | --- | --- |
| Exact in-memory failure branch | Persisted sidecar truth is correct but does not reveal Runtime consumption/state | Deterministic replay or automatic bounded Runtime trace showing first divergence | Do not infer from generic UI alone | Active | Max-reasoning source review, then automated reproducer |
| Manual operator iteration | Repeated screenshots/debug-copy cycles consume days and often miss transient state | Automatic stop condition and redacted failure dump | Do not require another manual Ctrl+Alt+Shift+D loop | Rejected as primary route | Build automatic evidence capture into test/harness path |
| Provider nondeterminism/cost | Live provider scheduling is slow and noisy | Deterministic no-provider stress first | Preserve live smoke for final confirmation only | Controlled | Do not repeat prior healthy provider matrix |
| Product repair | No exact invalid transition is selected yet | Reproducer plus first-divergence evidence | No retries, polling, relaxed identity, or broad reset by assumption | Blocked on root cause | Review and reproduce before implementation |
| Day Trading cross-parent resume | Separate repo-policy handoff behavior could distract this task | Operator explicitly removed it from scope | Do not investigate or repair it here | Out of scope | Ignore during review |

## Validation Status

- Sidecar database identity correlation: passed, read-only exact-ID queries.
- Persisted child edge correlation: passed, read-only exact-aggregate queries.
- Fresh child provider execution: passed; pong and Pane returned successfully.
- Correct UI binding/presentation in the original pane: failed; generic row, no navigation, no second line.
- New-pane comparison: passed by operator observation; fresh Tasks present correctly there.
- Fresh-runtime/copied-state comparison: passed by operator observation.
- Deterministic Runtime reproduction: not run; this is the next engineering proof.
- Product fix validation: not applicable; no product fix is included.

## Durable Context And Related Files

- This handoff: `plans/2026-07-15-session-local-task-binding-failure-handoff.md`
- Earlier broad investigation and Live Smoke evidence: `plans/2026-07-15-persistent-generic-task-row-investigation-plan.md`
- Current Runtime implementation: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- Transport classification: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs`
- Global event fanout: `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
- Controls binding eligibility: `src/OpenCodeAvalonia.Controls/OpenCodeSessionBoundTaskEligibility.cs`
- Task presentation fallback: `src/OpenCodeAvalonia.Controls/OpenCodeToolPresentation.cs`
- Live Smoke harness: `tools/OpenCodeAvalonia.LiveSmoke/`
- Runtime/control tests: `tests/OpenCodeAvalonia.Runtime.Tests/` and `tests/OpenCodeAvalonia.Controls.Tests/`

Raw v0.1 databases, credentials, copied profiles, and local screenshots are operational evidence only and must not be committed.
