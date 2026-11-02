# Proven Task Metadata Drop Bug (Historical V1)

Retained V1 incident evidence, not a diagnosis of the native 2.2.5 engine. The linked historical golden plan and processor repairs do not authorize recreating removed V1 owners. Current native binding/guard behavior is in [control contract](../reference/control-contract.md#permissions-forms-and-child-ownership), with exact proof routed by [current state](current-state.md).

Last updated: 2026-06-11

## Summary

The current non-clickable running `task` rows are caused by an OpenCode upstream timing race that is present in official upstream source, not by Avalonia UI rendering, not by OCA failing to parse available authoritative metadata, and not by OCA custom sidecar modifications introducing the core lossy ordering.

Plain English:

1. OpenCode creates a child session for a `task` tool.
2. OpenCode tries to attach that child-session id to the parent task row.
3. Sometimes it tries before the parent tool row exists in `SessionProcessor` state.
4. `SessionProcessor.updateToolCall(...)` misses and drops the metadata update.
5. The parent task row appears later and gets provider/top-level metadata, but the authoritative child-session id is gone.
6. OCA refuses to guess, so the task chip/detail remains visible but non-clickable.

The authoritative mapping remains:

```text
active parent session + parent message id + task tool call id + part.state.metadata.sessionId/sessionID
```

`/children` rows are membership/enrichment/bootstrap data only. Parent-only, order, title, agent, count, provider id, or `/children` source-id-first matching remains rejected.

## Evidence Sources

- Live DebugHost Task Truth capture `capture:23`
  - captured at `2026-06-11T04:40:53.5613974+00:00`
  - `upstreamTaskMetadataTrace.droppedEventCount = 0`
  - `upstreamTaskMetadataTrace.overflow = false`
- Live DebugHost Task Truth capture `capture:24`
  - captured at `2026-06-11T04:41:18.3358301+00:00`
  - same failure shape persisted over time
  - `upstreamTaskMetadataTrace.droppedEventCount = 0`
  - `upstreamTaskMetadataTrace.overflow = false`
- Current implementation source paths:
  - `upstream/opencode/packages/opencode/src/tool/task.ts`
  - `upstream/opencode/packages/opencode/src/session/tools.ts`
  - `upstream/opencode/packages/opencode/src/session/processor.ts`
  - `upstream/opencode/packages/opencode/src/session/llm.ts`
  - `upstream/opencode/packages/opencode/src/session/llm/ai-sdk.ts`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeTaskTruthDiagnostics.cs`

## Good Row: Proof The OCA Path Works

In the same live run, one row worked:

- OCA task row: `toolCall:3`
- OCA child session: `childSession:4`
- Runtime lifecycle: `lifecycle.accepted-explicit`
- Control projection: `control.published`
- Active chip: `chip.target-found`
- Transcript detail: `decoration.target-set`

The matching upstream trace token stream was `upstreamToolCall:16`:

1. `processor.ensureToolCall.created`
2. `task.metadata.publish.attempted` with `upstreamChildSession:18`
3. `processor.updateToolCall.success`
4. `stateMetadataChildSessionPresent=true`
5. `task.metadata.update.applied`
6. `task.metadata.publish.completed`
7. later `processor.tool-call.running-update` still had `stateMetadataChildSessionPresent=true`

Conclusion: when upstream successfully attaches `state.metadata.sessionId`, OCA binds and renders the task row as clickable in the same UI/session/run.

## Broken Row 1: `toolCall:5`

OCA state:

- task row exists and is running
- no lifecycle candidate
- no `SessionBoundTask`
- active chip reason: `chip.task-no-session-bound-task`
- transcript detail reason: `decoration.no-session-bound-task`
- repeated SSE/route observations:
  - `stateMetadataPresent=false`
  - `topLevelMetadataPresent=true` after provider running update
  - `stateMetadataChildSessionPresent=false`
  - `authoritativeChildSessionPresent=false`
  - terminal reason `task-metadata.present-without-authoritative-child`

Matching upstream trace token stream was `upstreamToolCall:19`:

1. `task.metadata.publish.attempted`
   - child token present: `upstreamChildSession:20`
2. `processor.updateToolCall.miss`
   - same tool-call token
   - `updateMatched=false`
   - row was not registered yet
3. `task.metadata.update.no-registered-toolcall`
   - same tool-call token
   - same child token still present
4. `task.metadata.publish.completed`
   - metadata publication returned from the tool's point of view, but no part was updated
5. later `processor.ensureToolCall.created`
   - same tool-call token
   - proves the row was created after the missed metadata update
6. later `processor.tool-call.running-update`
   - `stateMetadataChildSessionPresent=false`
   - `topLevelProviderMetadataPresent=true`

Conclusion: OpenCode had the child-session id but dropped the update before the task row existed.

## Broken Row 2: `toolCall:6`

OCA state:

- task row exists and is running
- no lifecycle candidate
- no `SessionBoundTask`
- active chip reason: `chip.task-no-session-bound-task`
- transcript detail reason: `decoration.no-session-bound-task`
- repeated SSE/route observations:
  - `stateMetadataPresent=false`
  - `topLevelMetadataPresent=true` after provider running update
  - `stateMetadataChildSessionPresent=false`
  - `authoritativeChildSessionPresent=false`
  - terminal reason `task-metadata.present-without-authoritative-child`

Matching upstream trace token stream was `upstreamToolCall:21`:

1. `task.metadata.publish.attempted`
   - child token present: `upstreamChildSession:22`
2. `processor.updateToolCall.miss`
   - same tool-call token
   - `updateMatched=false`
   - row was not registered yet
3. `task.metadata.update.no-registered-toolcall`
   - same tool-call token
   - same child token still present
4. `task.metadata.publish.completed`
   - metadata publication returned from the tool's point of view, but no part was updated
5. later `processor.ensureToolCall.created`
   - same tool-call token
   - proves the row was created after the missed metadata update
6. later `processor.tool-call.running-update`
   - `stateMetadataChildSessionPresent=false`
   - `topLevelProviderMetadataPresent=true`

Conclusion: this independently reproduces the same metadata-drop race in the same run.

## Why This Rules Out OCA UI As The Primary Failure

- The same capture contains a working task row and two broken task rows.
- The working row proves OCA can parse, publish, and render clickable task navigation when authoritative state metadata exists.
- The broken rows repeatedly lack authoritative `state.metadata.sessionId` in OCA's SSE and route observations.
- OCA cannot safely map the broken rows to orphan child sessions by parent alone because there are multiple running task rows and multiple orphan child sessions under the same parent.
- Guessing would risk opening the wrong child session.

## What Is Proven

- Proven: OpenCode/custom-sidecar drops `task` child-session metadata when `ctx.metadata(...)` runs before `ensureToolCall(...)` registers the tool call.
- Proven: after the drop, later provider running updates can produce a visible running task row with top-level/provider metadata but no authoritative child-session id.
- Proven: OCA correctly fails closed for those rows.
- Proven: OCA route refresh/repair cannot recover when upstream route state also lacks `state.metadata.sessionId`.
- Proven: the decisive upstream trace was not lost to diagnostic overflow in these captures.
- Proven by source comparison: the same lossy ordering exists in official OpenCode upstream source; OCA custom sidecar changes instrument the path but do not introduce the underlying race.

## What Is Not Proven

- Not proven by this investigation: the runtime frequency or provider-specific reproduction rate of the bug in an unmodified official OpenCode binary. The conclusion that official upstream source contains the bug is source-level evidence, not an official-binary smoke test.
- Not proven by this branch without rebuilt-current-RID/manual provider proof: whether the implemented source fix resolves every remaining live clickability case. The options below are source-level fix analysis and current fork status; Options 1 and 2 are implemented in local upstream commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f`, while Option 3 remains conditional and unimplemented.

## Upstream Versus OCA Customization Conclusion

Conclusion: this is an OpenCode upstream bug by source semantics. The earlier diagnostic-only custom fork exposed and traced the bug; it did not create the core metadata-drop behavior.

Official/local release-base evidence from OpenCode `v1.16.2` tag commit `76c631d198f9ff620e15468e45f3457d50481b57`:

- `packages/opencode/src/tool/task.ts:158-168` builds task metadata with `parentSessionId` and `sessionId`, then calls `ctx.metadata({ title, metadata })` before child prompt execution.
- `packages/opencode/src/session/tools.ts:53-66` implements `ctx.metadata(...)` by directly calling `processor.updateToolCall(options.toolCallId, ...)` and writing the metadata into the parent tool part state.
- `packages/opencode/src/session/processor.ts:176-196` implements `readToolCall(...)` / `updateToolCall(...)`; when the tool call is not already in `ctx.toolcalls`, `updateToolCall(...)` returns `undefined` and does not persist or replay the update.
- `packages/opencode/src/session/processor.ts:299-349` registers tool calls only when `ensureToolCall(...)` later observes tool stream events such as `tool-input-*` or `tool-call`.
- `packages/opencode/src/session/processor.ts:472-521` handles the later `tool-call` event by calling `ensureToolCall(...)`, then updating the running state and top-level provider metadata. It does not replay a previously missed task metadata update, so `state.metadata.sessionId` remains absent after the miss.

Official upstream source review on 2026-06-11 found the same shape in `sst/opencode` `v1.17.3` and current `dev` raw source:

- `TaskTool.execute` still publishes `parentSessionId` / `sessionId` through `ctx.metadata(...)`.
- `SessionTools.resolve` still maps `ctx.metadata(...)` to `processor.updateToolCall(...)`.
- `SessionProcessor.updateToolCall(...)` still returns `undefined` on missing registered tool calls without a pending-update buffer or replay.
- `SessionProcessor.ensureToolCall(...)` still registers the tool call only when later stream events are processed.
- The AI SDK adapter still converts `fullStream` tool events into processor events; upstream does not establish a source-level guarantee that a processor tool row is registered before tool execution can call `ctx.metadata(...)`.

OCA custom-diff review from official `v1.16.2` commit `76c631d198f9ff620e15468e45f3457d50481b57` to earlier diagnostic-only custom submodule commit `ca0710c44bcf49fa1562d040c48d03f04d4ccdf1` found no custom change that introduced the lossy ordering:

- `packages/opencode/src/tool/task.ts` added redacted `StreamDiagnostics.recordTaskMetadata(...)` calls before/after the existing `ctx.metadata(...)` call.
- `packages/opencode/src/session/tools.ts` wrapped the existing `updateToolCall(...)` call so the diagnostic trace could record whether it matched or missed.
- `packages/opencode/src/session/processor.ts` recorded `updateToolCall` miss/success, `ensureToolCall` create/existing, and provider running-update booleans; it did not add or remove replay behavior.
- `packages/opencode/src/session/llm.ts` wrapped the LLM event stream for diagnostics only.
- `packages/opencode/src/session/llm/ai-sdk.ts` was unchanged by the OCA custom diff inspected for this investigation.

Therefore, the correct classification is:

```text
Bug source: official OpenCode upstream source semantics
OCA customization role: additive diagnostics/custom sidecar plumbing that observed the upstream race
OCA UI/runtime role: fail-closed consumer when upstream provides no authoritative child-session metadata
```

## Proper Fix Options And Current Implementation

This section records source-level fix analysis and the current targeted fork implementation. Do not fix this in OCA by guessing. The locked implementation route and proof gate live in `docs/architecture/task-metadata-fix-golden-plan.md`.

Current source status: local upstream commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` implements register-before-local-tool-execution plus exact child-session `metadata.taskOrigin` persistence and removes the temporary task-specific upstream trace after proof. Option 3 exact pending replay is not implemented and remains conditional on rebuilt-current-RID DebugHost Task Truth proof that Options 1 and 2 still leave an exact-id miss.

### Recommended Near-Term Fix: Register Before Local Tool Execution

Best practical fix: make the parent tool row exist before any local tool execution can call `ctx.metadata(...)`.

In `SessionTools.resolve(...)`, OpenCode already has the exact AI SDK tool-call id (`options.toolCallId`) and the exact tool name (`item.id`) before invoking `item.execute(args, ctx)`. A proper synchronization fix is to add a narrow processor API that idempotently registers/ensures that tool call before the tool executes. Then `ctx.metadata(...)` can update an existing row instead of racing a later stream event.

Why this is a real fix:

- It uses exact `toolCallId` identity, not heuristic matching.
- It removes the proven ordering race at the source where local tool execution begins.
- It generalizes to all tools using `ctx.metadata(...)`, including `task`, `shell`, `edit`, and `websearch`.
- Later `tool-input-*` / `tool-call` stream events can still update the same row with input/provider metadata through idempotent processor handling.

Implementation requirements, now covered by `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` source:

- Add a narrow processor handle method such as `registerToolCall(...)` or expose a safe `ensureToolCall(...)` equivalent for tool-execution entry.
- Keep registration idempotent by `toolCallId` so later stream events do not duplicate rows or V2 tool-input events.
- Preserve later provider metadata, input, running-state, result, error, and completion behavior.
- Add tests for both orderings: stream event first then metadata, and tool execution/metadata first then stream event.

### Recommended Durable Fix: Persist Exact Child-Session Origin

Best durable companion fix: when `TaskTool.execute(...)` creates or reuses the child session, persist an exact task origin link on that child session.

The task tool already knows the exact tuple at child-session creation time:

- parent session id
- parent assistant message id
- parent task tool-call id
- child session id
- task agent/model/background facts

A proper durable link is now stored initially in session metadata as `metadata.taskOrigin` and can later be promoted to a first-class schema/column shape. Its logical shape is:

```text
source.type = task
source.parentSessionId = <parent session>
source.parentMessageId = <parent assistant message>
source.toolCallId = <task tool call>
```

Why this is a real fix:

- It gives clients an authoritative child-to-parent-task edge without title/order/agent guessing.
- It lets `/children` become authoritative only when the child row carries the exact parent message id and tool-call id.
- It improves restart, route bootstrap, and historical recovery even when live parent-row stream timing is imperfect.
- It keeps OCA's fail-closed model intact: parent-only child membership still is not enough.

Recommended pairing: implement this with registration-before-execution. Registration fixes live parent rows; exact child origin fixes durable cross-reference recovery.

### Defensive Processor Fix: Replay Exact Pending Updates

Acceptable lower-level fix: make `SessionProcessor.updateToolCall(...)` monotonic by retaining exact missed updates until the row is registered.

If `updateToolCall(toolCallID, update)` misses, store the small pending update or equivalent metadata value in the current `SessionProcessor` context, keyed by exact `toolCallID`. When `ensureToolCall(...)` later creates/registers the same call id, immediately apply the pending update and delete it.

Why this is real:

- It uses exact `toolCallId` identity.
- It makes the event reducer tolerant of either ordering.
- It directly fixes the proven `updateToolCall.miss` / later `ensureToolCall.created` path.

Why it is ranked below registration-before-execution:

- It tolerates the race after it occurs instead of removing the source ordering problem.
- It needs careful composition if several metadata/progress updates arrive before row registration.

Guardrails for a future implementation:

- Scope the pending map to one processor/run only.
- Keep it bounded with a tiny cap.
- Delete entries on apply, complete, fail, settle, cancel, cleanup, and run end.
- Preserve status/input/provider metadata behavior when replaying.

### AI SDK Lifecycle Hook Option

AI SDK v6 documents `experimental_onToolCallStart`, called before a tool's `execute` function runs and carrying the typed tool call with `toolCallId`, tool name, and input. OpenCode currently does not use this callback.

This could register the tool call before AI SDK invokes `execute`, but it is a weaker recommendation because:

- the callback is experimental;
- callback errors are documented as caught and non-disruptive, which is a poor contract for critical persistence/synchronization;
- it couples processor state through `LLM.stream(...)` plumbing;
- it helps the AI SDK path only unless equivalent contracts are maintained for native/custom runtimes.

This option is acceptable only if OpenCode intentionally adopts AI SDK lifecycle callbacks as part of its tool runtime contract. Otherwise, prefer OpenCode-owned registration in `SessionTools.resolve(...)`.

### Long-Term Architecture Option: Processor Owns Tool Execution

Clean long-term fix: stop letting AI SDK execute local tools behind the processor's back. Give the provider/runtime tool schemas, let the normalized stream emit exact `tool-call` events, have `SessionProcessor` register durable state, then dispatch local tool execution and publish progress/result/error from that single owner.

This is architecturally strongest because:

- the processor owns one ordered tool lifecycle;
- parent row creation, input, metadata/progress, result, error, and completion are sequenced in one place;
- local tool execution cannot emit metadata before the processor knows the tool-call id;
- it aligns with the newer native runtime shape where `tool-call` events are emitted before `ToolRuntime.dispatch(...)` settles local tools.

Cost: this is a larger tool-runtime refactor and should not be treated as the minimal bug fix unless OpenCode is already moving tool execution ownership into the processor/event runtime.

### Native Runtime Coverage Option

Expanding the native `@opencode-ai/llm` runtime can avoid this race for supported providers because the native path emits provider `tool-call` events and then dispatches local tools, so the processor can observe/register the call before local execution settles. This is useful but not sufficient alone while AI SDK fallback remains active for unsupported providers/configurations.

### First-Class Tool Metadata/Event Contract

Long-term contract fix: formalize tool metadata/progress as first-class events keyed by exact assistant message id and tool-call id, such as `Tool.MetadataUpdated` or a richer `Tool.Progress` contract, instead of ad hoc `ctx.metadata(...)` mutation that can silently miss. The projector/reducer must be order-tolerant or enforce registration-before-metadata so metadata events are never dropped.

This is best considered alongside the processor-owned tool execution architecture. It is not needed for the minimal fix if registration-before-execution plus exact child origin are implemented first.

### Rejected Non-Fixes

The following remain rejected because they can open the wrong child session or hide missing upstream truth:

- `/children` matching by order, title, agent, count, or newest child.
- Parent-only child-session matching.
- Provider metadata matching, including OpenAI item ids.
- Sleep/retry delays around `ctx.metadata(...)` instead of an explicit lifecycle contract.
- Waiting for row registration without a guaranteed non-deadlocking signal.
- Relying on completed task result metadata only when the required behavior is running-time clickability.
- OCA-side repair from current `/children` data without exact parent message/tool-call origin.
- UI-only workarounds that make ambiguous rows clickable.

### Recommendation Summary

Recommended future fix order:

1. Register/ensure the parent tool call before local tool execution can call `ctx.metadata(...)`.
2. Persist exact task child-session origin at child-session creation time.
3. Optionally add processor-scoped pending update replay as defensive reducer tolerance.
4. Longer term, move tool execution and metadata/progress into a single first-class processor/event runtime contract.

The golden plan narrows that order further: implement Options 1 and 2 first, and add Option 3 only if DebugHost Task Truth copy-JSON validation shows an exact-id out-of-order path remains.
