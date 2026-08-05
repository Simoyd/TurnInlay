# Stuck Read Permission Lifecycle Repair Plan

Date: 2026-08-04

Status: **Plan v1 — implementation-ready; implementation and executable validation have not started**

Planning confidence: high that the reported Stop/old-approval behavior is caused by detached permission waits plus incomplete direct-queue reconciliation; medium-high that the separate accepted-approval freeze is the interruptible reply-settlement ordering defect. The exact suspended instruction in the original 85-minute incident was not captured, so the plan gates each causal mechanism with an early executable falsifier before broad work.

## Decisions for Review

- **None.** The narrow repair preserves the existing control surface and approval policy: one visible actionable request, sequential queue advancement, exact-pattern OCA-local `Always`, and no polling, arbitrary tool deadline, broad grant, or new approval UI.

## Blockers

- **None.** The upstream submodule is not initialized in the planning worktree yet, but initialization there is a normal first implementation step rather than a blocker.

## Human Decisions

- **None.** If an earliest falsification gate proves that correct cancellation or settlement requires a new public protocol, persisted run identity, generalized timeout, or broader approval policy, stop and return for a new decision instead of adding that architecture silently.

## Outcome

Repair the permission lifecycle so that:

1. accepting a permission cannot make the prompt disappear while leaving the tool wait unresolved;
2. Stop cancels the actual permission-waiting tool executions and removes their pending requests before a later prompt can reveal them;
3. answering one of several pending requests immediately exposes the next authoritative request without another prompt or manual refresh; and
4. cancelled tools cannot execute later after a stale approval.

This is not a filesystem-read performance change. Read currently reaches external-directory approval before listing or reading the target, and the user reports that Stop correctly terminalizes the visible Read operations. The defect is the ownership, cancellation, settlement, and projection of their permission waits.

## Incident Evidence And Root Cause

### Confirmed incident facts

- One `read` tool call remained persisted as `running` for approximately 85 minutes with a start timestamp, no end timestamp, and no output/error while four sibling tool calls settled normally.
- The target was an ordinary existing directory outside the selected workspace. Read asks for `external_directory` permission before its ordinary `read` permission and before listing the directory (`upstream/opencode/packages/opencode/src/tool/read.ts:243-300`).
- The sidecar turn itself remained incomplete while heartbeat/event transport remained alive; Avalonia projected the persisted `running` state rather than inventing the stall.
- In the later reproduction, several Reads produced several approval requests, the UI exposed one, Stop changed the tool cards to Error, and a later prompt caused old approval requests to appear.
- There is no evidence that filesystem I/O continued after Stop. The stale work is the permission wait/request lifecycle.

### Source-backed causal mechanisms

1. **Detached tool Effect on AI SDK cancellation.** `SessionTools` receives `ToolExecutionOptions.abortSignal` and puts it on `Tool.Context`, but executes the tool Effect through `EffectBridge.promise(...)`. The bridge calls `Effect.runPromise(...)` without linking that abort signal to interruption of the launched Effect fiber (`effect/bridge.ts:54-75`, `session/tools.ts:45-119`). Stop interrupts the session runner and aborts the AI SDK stream, but a permission-waiting root Effect can therefore remain alive independently.
2. **Permission wait survives until its own Effect ends.** `Permission.ask` inserts `{ request, Deferred }`, publishes `permission.asked`, awaits the Deferred, and removes the map entry only in `Effect.ensuring(...)` (`permission/index.ts:80-120`). Correct fiber interruption already has the desired cleanup semantics; the missing bridge linkage prevents that cleanup from running for the detached tool callback.
3. **Visible tool error does not prove the detached callback stopped.** Processor cleanup waits only 250 ms for registered tool completions and then persists remaining calls as `Tool execution aborted` (`session/processor.ts:914-983`). That explains why Stop can make the cards look terminal while the independently running permission wait and its request remain alive.
4. **Reply visibility precedes waiter settlement.** Permission reply removes the request and publishes `permission.replied` before succeeding/failing its Deferred (`permission/index.ts:122-180`). Interruption or failure after publication but before Deferred settlement can produce the accepted-approval freeze: the request disappears while the Read remains waiting.
5. **Direct Runtime projection drops queue context.** Runtime loads the complete `/permission` array but retains only the first active-session request as `_livePendingApproval` (`OpenCodeRuntimeSession.cs:14748-14787`). Successful direct response clears that singular field but does not synchronously acquire/apply the next direct request (`:3800-3920`, `:4120-4184`). It depends on a later SSE/refresh path, so an already-pending successor can remain hidden until unrelated activity refreshes operator state.
6. **Stop has no direct operator-state reconciliation.** Runtime `CancelAsync` posts `/session/{id}/abort` and waits for subsequent authoritative status/event convergence, but it does not perform a targeted permission/question reconciliation after the abort route succeeds (`OpenCodeRuntimeSession.cs:3268-3312`). Permission cancellation by `ensuring` does not itself publish a `permission.replied` event, so a stale singular Runtime projection can survive even after upstream cleanup.

The permission and question services share the same pending-map/Deferred and delete-publish-settle shape. Questions are therefore a reached same-mechanism sibling: the implementation should use the same interrupt-safe settlement and direct-queue reconciliation rules where their lifecycle is identical, without widening this task into new question UX or policy.

## Locked Behavior

1. **Stop remains run cancellation.** It must cancel the real current execution scope, settle visible tools through the existing terminal error path, and leave no permission/question request owned by those interrupted tool callbacks.
2. **No late execution.** Once the tool callback's abort signal is observed, the Effect must terminate; a later reply, reused grant, or request-id reuse cannot restart or continue the cancelled tool.
3. **One actionable control surface.** Keep public `PendingApproval`/`PendingQuestion` singular and retain the existing composer card, host bridge, unread state, approval manager, and exact stale-click checks. Do not add visible queue chrome or an unbounded pending list.
4. **Sequential authoritative advancement.** After one request is successfully answered, rejected, auto-reused, or removed by cancellation, publish the next current-session request from authoritative sidecar state immediately. Preserve upstream insertion order; do not infer order from transcript rendering.
5. **Exact OCA-local Always.** Continue posting sidecar `once` for OCA `Always` and reusing only a safe persisted grant with the same session/workspace storage identity, permission, and exact ordinal pattern sequence. Do not send sidecar `always`, broaden patterns, or auto-approve a distinct directory.
6. **Existing rejection semantics remain.** A permission `reject` continues rejecting all pending requests for that same session as upstream currently specifies; other sessions remain isolated. Question reject remains request-specific.
7. **No timer-based correctness.** Do not add a general tool timeout, approval timeout, polling loop, watchdog-based queue advancement, refresh-on-every-prompt workaround, retry-with-stale-id path, or timeout abandonment.
8. **No new ownership system by default.** Use the existing session, assistant message, tool call, request, runner fiber, refresh generation, connection ownership, and operator revision identities. Add a persisted run/prompt identifier only if the earliest cancellation proof demonstrates that these identities cannot express the required ownership.
9. **No public protocol/UI expansion.** No new public Core/Control queue collection, route, approval-policy editor, sidecar negotiation, or host shell behavior is expected.

## Mechanism Map

| Stage | Current owner/failure | Required result |
| --- | --- | --- |
| Run cancellation | `/session/{sessionID}/abort` calls `SessionPrompt.cancel`, which cancels the `SessionRunState` runner. | Route success means the current runner interruption has reached every AI SDK tool callback owned by that run. |
| AI SDK tool callback | `SessionTools.execute` receives `abortSignal`, then starts a root Effect through `EffectBridge.promise`. | Pre-aborted signals fail before work; later abort interrupts the exact launched Effect; listeners/fibers are released after settlement. |
| Permission/question await | Service map entry owns request plus Deferred; `ensuring` removes it when the ask Effect ends. | Callback interruption reaches the await, removes the entry, and settles the callback without executing post-permission work. |
| Reply settlement | Pending entry is removed/published before Deferred completion. | Accepted reply has one interruption-safe terminal settlement; no observer can see a resolved request while its waiter remains indefinitely unresolved. |
| Tool terminalization | Processor records `tool-result`/`tool-error`, or cleanup records `Tool execution aborted`. | Exactly one terminal tool outcome; cancellation cannot later produce success/result or touch the target. |
| Sidecar pending set | `/permission` and `/question` expose all current instance requests in insertion order. | Stopped-run requests disappear; unrelated sessions and later genuine requests remain. |
| Runtime projection | Complete route set is reduced to singular direct request plus safe routed-child candidates. | Direct request advances immediately after response/cancel reconciliation, under existing revision/connection fences. |
| Control/host consumers | Composer, manager, unread state, events, HostBridge, and child routing consume singular normalized state. | Existing surfaces update to the next request or no request without duplicate action, stale resurrection, or new UI. |
| Diagnostics | Existing sidecar logs and bounded Runtime permission diagnostics lack a complete per-tool settlement chain. | Add only sanitized lifecycle outcomes needed to distinguish wait, abort, reply settlement, execution, result, and terminal state; retain no paths, patterns, tool inputs, prompt/file content, credentials, or raw payloads. |

## Closed Acceptance

| ID | Requirement |
| --- | --- |
| `PERM-LIFE-01` | A permission reply that the sidecar accepts settles the exact waiting Deferred exactly once even if the reply fiber is interrupted at the event-publication boundary. The request is absent and the ask cannot remain pending. |
| `PERM-LIFE-02` | Aborting an AI SDK tool callback while it is waiting on permission interrupts its Effect, removes its request, settles its callback, and never enters the tool's post-permission filesystem/execute stage. |
| `PERM-LIFE-03` | Four concurrent external Reads can create four requests while one direct approval is shown; Stop makes all four requests absent and all four tools terminal without a later approval or execution. |
| `PERM-LIFE-04` | A new prompt after Stop cannot surface any request from the cancelled run; a genuinely new request from the new run still appears and remains actionable. |
| `PERM-LIFE-05` | Answering the first of multiple direct active-session requests exposes the next pending request without another prompt, polling interval, manual refresh, reconnect, or unrelated SSE event. |
| `PERM-LIFE-06` | A late duplicate action or reply for a removed request is a no-op/not-found outcome and cannot answer the next request, create approval history for it, or execute a cancelled tool. |
| `PERM-LIFE-07` | OCA `Always` remains sidecar `once` plus exact safe local reuse; matching queued requests may be reused only after exact revalidation, while distinct directory/pattern requests remain pending. |
| `PERM-LIFE-08` | Same-session reject-all, other-session isolation, safe parent-routed child selection, direct-over-routed precedence, and question behavior retain their current contracts. |
| `PERM-LIFE-09` | Existing composer approval card, manager, HostBridge, unread identities, monitor restrictions, and public singular approval/question APIs require no visible or public-contract expansion. |
| `PERM-LIFE-10` | Sanitized evidence can identify request wait, reply/cancel settlement, tool execution admission, result/error, and final settlement by existing opaque identities without exporting sensitive values. |
| `PERM-LIFE-11` | The supported current-RID custom sidecar built from the changed exact gitlink passes a deterministic provider-free or test-provider end-to-end cancellation/queue proof; source-only and fake-server proof are supplemental. |

## Same-Mechanism Closure

Included:

- ordinary registered tools and MCP tools that use the same `EffectBridge.promise` callback boundary;
- permission `once`, `always`, reject-all, ask interruption, instance disposal/reload, and concurrent same-/cross-session requests;
- question reply/reject/ask interruption where it shares the same pending Deferred lifecycle;
- active-session direct approval/question projection, safe routed-child projection, OCA-local Always reuse, and response-claim/request-id-reuse fences;
- Stop, idle/status convergence, tool error settlement, new-prompt admission, and current-RID selected-sidecar intake;
- existing control, HostBridge, approval-manager, monitor, unread, and diagnostics consumers as regression surfaces.

Preserved neighboring domains:

- filesystem Read implementation and limits after permission succeeds;
- provider stream semantics unrelated to abort propagation;
- shell/subprocess-specific cancellation already driven by `Tool.Context.abort`;
- approval policy configuration, global rule editing/revocation, and host-owned policy;
- sample-shell layout and visible approval chrome;
- background task/subagent cancellation beyond the reached shared callback and routed-operator mechanisms.

## Earliest Falsification Gates

Run these in order. Do not build broad diagnostics, docs, or compatibility machinery before the corresponding mechanism passes.

### Gate A — abort reaches the real tool Effect

Create one deterministic upstream test around the production AI SDK callback/bridge boundary:

1. start a tool Effect that has published one permission request and is waiting on its Deferred;
2. abort the exact `ToolExecutionOptions.abortSignal`;
3. assert the callback Promise settles as cancelled, the permission list becomes empty, and a post-permission execution sentinel remains untouched;
4. assert pre-aborted input never publishes a request; and
5. assert repeated/late abort cannot create a second terminal outcome.

This gate falsifies the proposed bridge strategy if abort cannot own the launched Effect without changing the AI SDK/public tool contract. If falsified, replan the callback ownership boundary; do not add a timeout.

### Gate B — reply cannot orphan its waiter

Use a deterministic event-publication barrier in the upstream permission and question service tests, with no scheduler sleeps:

1. fork an ask and wait until its request is present;
2. begin reply, stop it at the replied-event publication boundary, and interrupt the reply fiber;
3. release the barrier and prove the ask is terminal and the pending list is empty;
4. repeat for allow, reject, same-session reject-all, and question reply/reject as their settlement shapes require; and
5. prove each affected Deferred and event is terminalized at most once.

This gate falsifies the simple interruption-safe critical section if event delivery contractually must precede Deferred settlement and can itself remain indefinitely blocked. If so, stop and redesign settlement/event observation explicitly rather than retaining the delete-publish-settle window.

### Gate C — direct queue advances without unrelated activity

With the existing .NET fake server, expose three ordered active-session permissions, answer the first, remove it server-side, and deliberately emit no unrelated prompt/status/transcript event. Assert that the Runtime authoritatively reads and publishes the second before the response operation settles or its direct targeted reconciliation drains. Repeat for question and for Stop returning an empty authoritative pending set. Preserve stale response-claim and request-id-reuse tests.

This gate falsifies the targeted one-shot reconciliation strategy if the sidecar reply/abort route can return before its pending set is authoritative. If falsified, use the existing permission/question SSE event plus one owned completion barrier; do not poll.

## Implementation Sequence

### Phase 0 — establish exact upstream workspace and baseline

1. In this assigned parent task worktree, initialize `upstream/opencode` at parent gitlink `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` and create a task-scoped local branch such as `avalonia/stuck-read-permission-lifecycle`.
2. Record parent baseline `29bec18accc96f3e983f6bb239c86f17f3fec2a5`, selected upstream base/gitlink, current version `1.16.2-avalonia.dev`, resolver pin, and SidecarEnsure pin.
3. Add the Gate A/B tests first so the causal failures and intended predictions are executable before production edits.

### Phase 1 — bind AI SDK cancellation to Effect lifetime

1. Give the internal Effect-to-Promise bridge a narrow abort-aware execution path, or equivalently wrap each launched Effect so the supplied `AbortSignal` interrupts that exact root fiber.
2. Handle pre-aborted signals before tool registration/plugin/permission execution and remove abort listeners after success, failure, or interruption.
3. Apply the path to both ordinary registry tools and MCP tools in `SessionTools`; preserve context/workspace restoration and existing result/error mapping.
4. Keep `Tool.Context.abort` for tool implementations that perform their own cancellable I/O. The bridge repair complements rather than replaces those local abort consumers.
5. Prove processor cleanup observes the callback settlement and that no cancelled callback emits a later tool success/result.

Likely upstream touchpoints: `packages/opencode/src/effect/bridge.ts`, `packages/opencode/src/session/tools.ts`, focused bridge/session tests, and existing permission tests.

### Phase 2 — make pending interaction settlement interruption-safe

1. Refactor permission reply around one terminal-settlement operation per captured pending entry. Removal, Deferred success/failure, approved-rule update, and selection of same-session affected entries must have explicit interruption boundaries that cannot strand a waiter.
2. Treat replied events as observation of a terminal decision, not as a prerequisite that can separate visible removal from Deferred settlement indefinitely.
3. Preserve permission behaviors: unknown id fails, `once` settles one, reject settles/rejects all same-session requests, `always` adds only declared safe patterns and settles matching same-session requests, and other sessions remain untouched.
4. Apply the equivalent settlement ordering to question reply/reject because it duplicates the reached delete-publish-settle defect.
5. Keep ask finalizers idempotent so normal reply, abort, instance reload/disposal, and concurrent interruption can all attempt cleanup safely without duplicate terminal effects.

Likely upstream touchpoints: `packages/opencode/src/permission/index.ts`, `packages/opencode/src/question/index.ts`, `test/permission/next.test.ts`, and `test/question/question.test.ts`.

### Phase 3 — reconcile direct operator queues at response and Stop boundaries

1. Replace direct response's clear-only completion with an owned targeted operator reconciliation that applies the authoritative `/permission` set, selects the next active-session request, refreshes safe routed candidates, advances operator revision, rebuilds status, and publishes one coherent change.
2. Use the same existing generation/connection/operator-revision fences as SSE and queued refresh application so an older in-flight route result cannot resurrect a resolved request or overwrite a newer request.
3. After successful `/session/{id}/abort`, run or admit one targeted status/permission/question reconciliation after upstream cancellation has settled. Remove old direct/routed projection while preserving any unrelated session request.
4. Keep normal permission/question SSE as the event-driven fast path and the existing refresh coordinator as repair. Do not add a timer or refresh-on-next-prompt dependency.
5. Ensure OCA-local Always reuse works through the same authoritative successor path: exact matching successors may be answered once each under fresh identity checks; the first nonmatching successor becomes visible. Require monotonic request removal/progress rather than an arbitrary iteration cap.
6. Preserve direct-over-routed precedence and the current safe child filters. Reuse or generalize the existing routed-child immediate-successor behavior rather than adding a second queue owner.

Likely parent touchpoints: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`, its existing partials/internal diagnostics if separation is justified, and `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` plus shared-sidecar/live tests.

### Phase 4 — add bounded lifecycle evidence and update current truth

1. Add only the diagnostics needed to distinguish `permission-wait`, `reply-settled`, `cancelled`, `execute-admitted`, `result/error`, and `tool-settled` for the same opaque request/message/call identities. Reuse existing upstream logging and Runtime diagnostic lanes; do not add a new file spool, service, public host API, or raw payload capture.
2. Keep patterns, paths, tool input/output, prompt/file content, provider/account data, endpoint/auth values, environment values, and raw events out of diagnostic output.
3. Update `docs/architecture/current-state.md` with the corrected cancellation, settlement, and sequential direct-queue behavior.
4. Update `docs/reference/control-contract.md` to state that Stop removes interrupted run-owned pending interactions and that the existing singular surface advances to the next authoritative request without another prompt.
5. Update `docs/architecture/upstream-opencode-investigation.md` with the exact selected-source mechanism and proof.
6. Update the selected source/gitlink pins in `OpenCodeRuntimeSidecarResolver`, SidecarEnsure, compatibility/current authority docs, and pin tests. Do not rewrite historical plan evidence that correctly names the old commit.
7. Add this plan to `plans/README.md` current routing when implementation begins.

### Phase 5 — exact-gitlink artifact proof, validation, and local handoff

1. Commit the clean upstream change locally on the task-scoped `avalonia/...` branch.
2. Record the new gitlink and aligned resolver/SidecarEnsure/docs pins in a local parent candidate before SidecarEnsure or runtime validation.
3. Build/stage the current portable artifact-RID custom sidecar from that exact committed gitlink and run the selected-artifact cancellation/queue proof.
4. Finish parent source, tests, docs, plan ledger, and all required validation; then create the local parent task-branch handoff commit.
5. Retain the worktree while the upstream gitlink is local-only. Publication is not requested and is not a local blocker; a later authorized closeout must publish/verify the exact safe upstream branch before updating parent `origin/dev`.

## Proof Plan

### Upstream focused proof

Run from `upstream/opencode/packages/opencode`, never the parent root:

1. `bun test test/permission/next.test.ts`
2. `bun test test/question/question.test.ts`
3. the focused bridge/session tool test file that owns Gate A
4. any exact upstream failure first after repair, followed by its complete owning file
5. `bun typecheck` if the package's current scripts expose that command for the changed source

Required assertions include pre-abort, abort while waiting, reply-boundary interruption, concurrent asks, same-/cross-session behavior, late reply/not-found behavior, no post-abort execution, and exact once-only settlement. Use Deferred/latch/barrier readiness, not sleep-based race timing.

### Parent deterministic proof

Add focused Runtime tests for:

- three direct active-session approvals advancing in authoritative order without an unrelated event;
- Stop followed by an empty permission/question set clearing the visible request before a new prompt;
- a stale pre-Stop route result and late old request action failing to resurrect/answer the new request;
- exact Always reuse across queued matching requests and non-reuse for a distinct pattern;
- direct-over-routed precedence and safe child request ordering after direct queue drain;
- one coherent Approval/Question/State notification per applied successor state;
- sanitized diagnostic field allowlist and prohibited-value absence.

Controls tests should be changed only if Runtime behavior exposes a control regression. Existing singular card, manager, HostBridge, monitor, and unread tests are the primary reached regression suite; no new visual snapshot is expected because visible UI does not change.

### Selected current-RID artifact proof

Using the repo-selected current-RID custom sidecar built from the exact new gitlink, run a deterministic provider-free or test-provider scenario that:

1. starts four external-directory Reads concurrently;
2. observes four sidecar pending requests while Runtime/Control exposes one direct actionable approval;
3. invokes normal Runtime Stop;
4. proves every request is absent, every Read is terminal, and no target execution occurs later;
5. submits a new prompt/request and proves no old permission identity reappears; and
6. separately answers the first of multiple requests and observes the next immediately.

This proof must traverse the production `/session/{id}/abort`, permission routes/events, tool callback bridge, Runtime reducer, and current custom sidecar artifact. Source tests and the .NET fake server do not replace it.

### Broad validation

1. `dotnet build OpenCodeAvalonia.sln -m:1`
2. `bash scripts/run-fast-tests.sh`
3. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
4. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeLifecycle"`
5. Rerun every failure by exact test name after repair, then rerun its owning broad route.
6. `git diff --check`, changed-file conflict-marker scan, targeted stale permission/cancellation/pin wording scans, secret/private-data review, upstream and parent cleanliness, exact gitlink/pin equality, and complete base-to-tip scope review.

Windows UI/original-session confirmation is operator-owned and **not run** from WSL. It supplements but does not replace the required deterministic selected-artifact proof.

## Proof Limitations

- The original persisted incident proves a permanently running sidecar tool call, not the exact internal instruction where it suspended.
- The reply-ordering defect is source-confirmed but must still be reproduced with Gate B before claiming it caused that exact original call.
- Visible Error cards after Stop prove terminal presentation/persistence, not cancellation of the detached tool callback; Gate A and selected-artifact proof close that distinction.
- Fake-server Runtime tests prove projection/revision behavior only. They do not prove the built sidecar contains the upstream cancellation and settlement repair.
- Operator confirmation against the private original Windows session remains separate manual evidence and cannot be recreated from this WSL workspace.

## Expansion Options

Not current scope:

- a public plural approval/question queue API or new queue UI;
- approval-policy editing, revocation, global grants, or broader Always matching;
- a persisted run/prompt ownership schema when existing fiber/message/tool identities suffice;
- generalized tool deadlines, approval expiry, watchdogs, retries, polling, or prompt-triggered refresh workarounds;
- filesystem Read performance/behavior changes after permission succeeds;
- broad provider-stream, Task/subagent, or shell-process cancellation redesign not reached by the shared mechanism;
- provider/LLM semantic evaluation.

Promote an option only if an earliest gate or final selected-artifact proof falsifies the locked simple route and identifies that exact missing boundary.

## Review Coverage

- Repository authority and current truth: `AGENTS.md`, `plans/README.md`, `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `docs/playbooks/test-selection.md`.
- Upstream cancellation path: session HTTP abort, `SessionPrompt.cancel`, `SessionRunState.cancel`, processor interruption/cleanup, AI SDK tool options, `EffectBridge`, and `SessionTools`.
- Upstream operator state: Permission and Question ask/list/reply/reject/finalizers plus Read's external-directory and read permission sequence.
- Parent operator state: direct/routed pending projections, event fast path, refresh generation/operator revision, response claims, OCA-local Always reuse, cancel, and current tests.
- Sidecar workflow: local upstream branch/commit, parent gitlink/pins, exact current-RID artifact intake, local validation, and deferred publication.

Planning saturation: sufficient for implementation. Every observed symptom has a producer-to-consumer mechanism and an earliest executable falsifier; no unresolved product decision or speculative architecture is required.

## Flat Done Ledger

- [x] Preserve the original persisted-state and user-observed incident evidence.
- [x] Separate filesystem Read stopping from stale permission-wait/request lifecycle.
- [x] Trace Read permission order, Permission pending ownership, reply settlement, AI SDK callback bridging, runner cancellation, and processor cleanup.
- [x] Trace Runtime complete-list loading, singular direct projection, response clearing, event/refresh repair, Always reuse, and Stop behavior.
- [x] Audit the Question service and routed-child projection as reached same-mechanism siblings.
- [x] Lock the existing singular UI, exact-pattern Always, no late execution, no polling, and no generalized timeout behavior.
- [x] Define Gate A for abort-to-Effect ownership.
- [x] Define Gate B for interruption-safe reply settlement.
- [x] Define Gate C for immediate direct queue advancement.
- [x] Define source, fake-server, selected-artifact, broad validation, docs, pin, and local handoff proof.
- [ ] Initialize the upstream submodule in the assigned task worktree and create its task-scoped branch.
- [ ] Implement and pass Gate A cancellation linkage.
- [ ] Implement and pass Gate B permission/question settlement.
- [ ] Implement and pass Gate C Runtime direct queue/cancel reconciliation.
- [ ] Add bounded sanitized lifecycle evidence without a new public diagnostics surface.
- [ ] Update current docs, plan routing, source pins, resolver, SidecarEnsure, and pin tests.
- [ ] Commit the upstream source change and local parent gitlink/pin candidate.
- [ ] Build and prove the exact current-RID selected sidecar.
- [ ] Pass focused, build, fast, `RuntimeSidecar`, `RuntimeLifecycle`, and final hygiene validation.
- [ ] Reconcile this ledger and create the local parent task-branch handoff commit.
- [ ] Operator: confirm the original Windows session no longer freezes or resurfaces old approvals.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed resource/decision | Why it is not available here | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- |
| Original Windows session confirmation | Confirmation against the user's exact private persisted incident | Windows-native packaged app and the user's original local session/state | WSL agents cannot use Windows interop or access the operator's private session | None; deterministic upstream/fake-server/current-RID artifact proof covers the product mechanisms but not that private session | pending; not a local implementation blocker | Operator resumes the original session after receiving the validated build, repeats grant/Stop/new-prompt flows, and captures sanitized diagnostics only if behavior remains. |
| Real provider/LLM | None | No provider account or model judgment is required | The failure is deterministic lifecycle/queue behavior | Use provider-free or deterministic test-provider selected-sidecar proof | not applicable | Keep LLM calls and subjective model-response evaluation out of validation. |
| Upstream publication | Remote recoverability during a later authorized closeout | Explicit closeout authorization plus safe fork branch publication | Publication has not been requested | Complete and commit the full local upstream-plus-parent unit in the retained worktree | not requested; not a blocker | Publish/verify the exact task-scoped upstream branch only during later authorized closeout. |
| Falsified simple strategy | Any gate proves the locked ownership/settlement/reconciliation route insufficient | New human decision for protocol, persisted run identity, or other architecture | No such evidence exists yet | No automatic fallback, timeout, polling, or queue UI | clear | Stop at the falsifying gate and return the evidence plus smallest new decision. |

## Implementation Handoff

Next primary action: **implementation** in `/home/operator/source/repos/worktrees/stuck-read-permission-plan` on `ai/stuck-read-permission-plan`. Start with Phase 0 and Gates A/B, keep the plan as the sole active ledger, and preserve the worktree through the complete local upstream-plus-parent handoff. No implementation, test execution, sidecar build, commit, publication, merge, protected-root mutation, or cleanup has been performed by this planning pass.
