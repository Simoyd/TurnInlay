# Task Metadata Fix Golden Plan

Last updated: 2026-06-11

## Purpose

This is the locked plan and current implementation status for the proven running `task` child-session metadata race documented in `docs/architecture/task-metadata-drop-bug.md`.

## Decision Summary

Implement the proper synchronization fix in this order when implementation is authorized:

1. **Option 1: register/ensure the parent tool row before local tool execution can call `ctx.metadata(...)`.**
2. **Option 2: persist exact task child-session origin when the child session is created or reused.**
3. **Only if Options 1 and 2 fail validation, add Option 3: exact pending metadata replay inside `SessionProcessor`.**

Keep OCA fail-closed. Do not add fallback matching from `/children`, order, title, agent, count, newest child, parent-only membership, or provider metadata.

## Current Implementation Status

Source implementation for Options 1 and 2 now exists in local upstream commit `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f` and the parent repo expects that gitlink. The source changes are:

- `SessionProcessor.Handle.registerToolCall(...)` idempotently ensures the exact parent tool row.
- `SessionTools.resolve(...)` calls that registration before invoking local `item.execute(args, ctx)`.
- `TaskTool.execute(...)` persists child session `metadata.taskOrigin` with parent session id, parent assistant message id, task tool-call id, child session id, agent/model facts, and background flag when applicable.
- OCA runtime parsing treats `/children` rows as source-binding authority only when that exact persisted `taskOrigin` tuple is present; parent-only membership and legacy top-level `/children` source fields remain non-authoritative.
- DebugHost Task Truth copy JSON includes OCA-side redacted transition/join facts for parent task metadata presence, exact-origin child rows, runtime lifecycle candidates, published session-bound tasks, and task navigation projection. The earlier upstream task-specific trace was removed after it proved the race, so the fork fix stays focused on functional metadata behavior.

Option 3 remains unimplemented. Add it only if copied DebugHost Task Truth JSON from a rebuilt current-RID custom sidecar proves an exact-id miss after Options 1 and 2.

## Recommendation Table

| Rank | Option | What it changes | Why it is in/out | Decision |
| --- | --- | --- | --- | --- |
| 1 | Register before local tool execution | Add an exact-id processor registration/ensure step before `SessionTools.resolve(...)` invokes `item.execute(args, ctx)` | Removes the proven race at the source using exact `toolCallId`; small enough to maintain in the fork | **Do first** |
| 2 | Persist exact child-session origin | Store parent session id, parent assistant message id, parent task `toolCallId`, and child session id when `TaskTool.execute(...)` creates/reuses the child session | Gives durable/recovery truth without guessing; makes `/children` authoritative only when it carries exact source identity | **Do with Option 1** |
| 3 | Pending metadata replay | If `updateToolCall(toolCallId, update)` misses, retain a bounded processor/run-scoped exact-id pending update and apply it when the row is registered | Legitimate defensive reducer tolerance, but it handles the race after it occurs rather than preventing it | **Only if 1+2 fail** |
| 4 | AI SDK lifecycle hook | Use AI SDK `experimental_onToolCallStart` to register before `execute` | Experimental callback, callback failures are non-disruptive, and it does not cover every runtime path | **Not preferred** |
| 5 | Processor owns all tool execution | Move tool execution ownership into processor/event runtime | Real long-term architecture fix, but too broad and likely hard to rebase across upstream updates | **Do not choose for this fork fix** |
| 6 | Expand native runtime | Use native runtime ordering more broadly | Helpful for supported providers, but AI SDK fallback can still have the race | **Not sufficient alone** |
| 7 | First-class metadata/progress events | Add formal exact-id metadata/progress event contract | Real long-term contract cleanup, but broad and likely hard to maintain in a custom fork | **Do not choose for this fork fix** |

## Why Options 1 And 2 Are The Locked Path

The proven bug is:

```text
TaskTool.execute has child session id
ctx.metadata(...) tries to write parent task state metadata
SessionProcessor.updateToolCall(...) misses because the parent tool row is not registered yet
the metadata update is dropped
later ensureToolCall(...) creates the visible row without state.metadata.sessionId/sessionID
```

Option 1 changes that sequence to:

```text
SessionTools.resolve has exact toolCallId before local tool execute
processor registers/ensures parent tool row
TaskTool.execute creates/reuses child session
ctx.metadata(...) updates an existing row
later stream events update the same row idempotently
```

Option 2 adds durable recovery truth:

```text
child session source = parent session + parent assistant message + task toolCallId
```

Together, they fix both live running-time metadata and route/bootstrap recovery without any heuristic child matching.

## Why Option 3 Is Not First

Option 3 was the original narrow repair idea: hold exact missed metadata and replay it when the row appears. That is a real fix because it is keyed by exact `toolCallId`, not by fallback matching.

It is not first because Options 1 and 2 should remove the proven race and add durable source truth. Option 3 should be added only if validation still shows an exact-id ordering path where metadata can arrive before a row despite Option 1, or if a non-`SessionTools.resolve(...)` path bypasses the new registration point.

## Fork-Maintenance Boundary

Options 5 and 7 are valid upstream architecture directions, but they are not the recommended custom-fork fix. They would likely touch broad tool runtime, event schema, projector, prompt loop, AI SDK/native runtime, and client contract surfaces. That creates high rebase/merge risk as upstream OpenCode continues to change.

The locked plan intentionally stays near the bug:

- `SessionTools.resolve(...)` tool execution entry;
- `SessionProcessor` exact tool-call registration/update behavior;
- `TaskTool.execute(...)` child-session creation metadata;
- DebugHost/Task Truth diagnostics for OCA-side state/join proof.

## Required Implementation Shape

### Option 1 Requirements

- Add a narrow, idempotent processor API such as `registerToolCall(...)` or a safe public `ensureToolCall(...)` equivalent for tool-execution entry.
- Call it from `SessionTools.resolve(...)` before invoking local `item.execute(args, ctx)`.
- Use exact `options.toolCallId` and exact tool name.
- Preserve existing input, provider metadata, provider-executed flag, running state, result, error, and completion semantics when later stream events arrive.
- Prevent duplicate parent tool rows and duplicate V2 tool input events.

### Option 2 Requirements

- When `TaskTool.execute(...)` creates or reuses a child session, persist exact origin metadata that includes:
  - parent session id;
  - parent assistant message id;
  - parent task tool-call id;
  - child session id;
  - task agent/model/background facts as appropriate.
- Treat `/children` rows as authoritative for task binding only when they carry that exact source tuple.
- Keep parent-only child membership as enrichment/bootstrap data only.

### Option 3 Requirements, If Needed

- Store only exact-id pending updates keyed by `toolCallId` inside the current `SessionProcessor` context.
- Keep the pending map in memory only, run-scoped, and bounded.
- Replay pending metadata immediately when `ensureToolCall(...)` creates/registers the same tool-call id.
- Delete entries on apply, complete, fail, settle, cancel, cleanup, and run end.
- Do not persist this cache and do not expose it as product behavior.

## Required Diagnostics And Copy-JSON Verification

The implementation must include enough redacted diagnostics for DebugHost `Copy Task Truth JSON` to prove whether Options 1 and 2 worked at the OCA/runtime boundary. The operator should be able to run DebugHost, reproduce the running multi-task scenario, click `Copy Task Truth JSON`, paste the JSON into the agent conversation, and have the agent verify parent task metadata, exact child-origin rows, lifecycle publication, and navigation projection without reading sidecar logs, SQLite, caches, temp files, or stdout.

### Required Diagnostic Signals

Task Truth should include bounded redacted signals for each relevant task row:

- final parent task row `state.metadata.sessionId`/`sessionID` presence;
- exact persisted child-session `taskOrigin` tuple presence as OCA parsed child-session source facts;
- OCA runtime live/route observations for the parent task row;
- OCA `ChildTaskLifecycles` / `SessionBoundTasks` publication;
- active chip/transcript detail navigation target presence.

All identifiers must remain pass-scoped opaque tokens. Do not export raw prompts, full outputs, tool inputs, headers, credentials, env vars, raw ids, provider/model/account values, paths, raw payloads, or raw metadata values.

### Expected Good Sequence After Options 1 And 2

For every running `task` row that creates/reuses a foreground child session, the copied JSON should prove these effects:

1. Parent task row has `stateMetadataChildSessionPresent=true` while running.
2. OCA parses the same child row with exact `taskOrigin` source tuple for parent session, parent message, task tool call, and child session.
3. OCA observes the same parent row with authoritative state metadata in live or route transitions.
4. OCA publishes a deterministic `SessionBoundTask` for the same parent message/tool-call/child tuple.
5. Join rows have `firstDropLayer=none` for the exact task tuple.
6. Active chip and expanded transcript detail report `canOpenChildSession=true` for that exact task when the task is active/visible.

### Failure Pattern That Triggers Option 3

Do not add Option 3 unless rebuilt-current-RID proof shows a real exact-id out-of-order path after Options 1 and 2, such as:

```text
child-session exact taskOrigin tuple exists for same parent message/tool-call
parent row still lacks state.metadata.sessionId/sessionID while running
OCA transition log never observes authoritative child metadata for that parent task row
```

If this appears after Option 1 was implemented, investigate whether a code path bypassed the registration-before-execute API. If bypass is real and local, fix the bypass first. Add Option 3 only when exact-id replay is still needed for a legitimate ordering boundary.

## Validation Plan

Minimum validation for implementation/live acceptance:

- Unit/source tests proving `ctx.metadata(...)` succeeds when invoked before any provider stream `tool-call` event.
- Tests proving later stream events update the same row, not a duplicate row.
- Tests proving child-session origin metadata is written and route `/children` binding only uses exact origin tuple.
- Tests proving parent-only `/children` rows still do not create task navigation truth.
- DebugHost Task Truth tests for OCA transition/join fields, redaction, token stability, and bounded output.
- Live/operator DebugHost copy-JSON proof for concurrent running tasks.

Product success is not proven until the copied Task Truth JSON shows the expected good sequence for previously broken running task rows.

## Non-Goals

- No OCA fallback matching by `/children`, order, title, agent, count, newest child, parent-only membership, or provider metadata.
- No UI-only clickable workaround.
- No broad processor-owned tool runtime rewrite for this fix.
- No first-class event schema redesign for this fix.
- No claim that official upstream binaries are fixed without smoke proof.
- No claim that source-only tests prove live provider behavior without DebugHost copy-JSON evidence.
