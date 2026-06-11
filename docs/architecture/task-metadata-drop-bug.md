# Proven Task Metadata Drop Bug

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
- Not proven until implemented and tested: whether buffering/replaying missed metadata updates fixes every remaining live clickability case, though it directly targets the proven failure path.

## Upstream Versus OCA Customization Conclusion

Conclusion: this is an OpenCode upstream bug by source semantics. Our custom OpenCode fork exposes and traces the bug; it does not create the core metadata-drop behavior.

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

OCA custom-diff review from official `v1.16.2` commit `76c631d198f9ff620e15468e45f3457d50481b57` to custom submodule commit `ca0710c44bcf49fa1562d040c48d03f04d4ccdf1` found no custom change that introduces the lossy ordering:

- `packages/opencode/src/tool/task.ts` adds redacted `StreamDiagnostics.recordTaskMetadata(...)` calls before/after the existing `ctx.metadata(...)` call.
- `packages/opencode/src/session/tools.ts` wraps the existing `updateToolCall(...)` call so the diagnostic trace can record whether it matched or missed.
- `packages/opencode/src/session/processor.ts` records `updateToolCall` miss/success, `ensureToolCall` create/existing, and provider running-update booleans; it does not add or remove replay behavior.
- `packages/opencode/src/session/llm.ts` wraps the LLM event stream for diagnostics only.
- `packages/opencode/src/session/llm/ai-sdk.ts` was unchanged by the OCA custom diff inspected for this investigation.

Therefore, the correct classification is:

```text
Bug source: official OpenCode upstream source semantics
OCA customization role: additive diagnostics/custom sidecar plumbing that observed the upstream race
OCA UI/runtime role: fail-closed consumer when upstream provides no authoritative child-session metadata
```

## Recommended Fix Shape

Do not fix this in OCA by guessing.

Fix the upstream/custom-sidecar metadata publication path instead:

1. In `SessionProcessor`, keep a tiny in-memory pending metadata/update map keyed by `toolCallID` inside the current processor context.
2. If `updateToolCall(toolCallID, update)` misses, store the pending update instead of dropping it.
3. When `ensureToolCall(...)` creates/registers that same tool call, immediately apply the pending update to the new part.
4. Delete the pending entry after it applies.
5. Delete stale pending entries when a tool call finishes, errors, settles, or the assistant message/run ends.
6. Keep it in memory only, scoped to one active processor/run, with a small defensive cap.

Acceptable alternate fix: ensure the tool call is registered before tool execution can call `ctx.metadata(...)`.

Non-goals:

- no `/children` matching fallback
- no order/title/agent/count matching
- no provider-id matching
- no parent-only matching
- no persistent cache
- no UI workaround
