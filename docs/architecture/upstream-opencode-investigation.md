# Upstream OpenCode Investigation (Historical V1)

This is retained pre-native research, not a current protocol or selected-source reference. Its paths/routes, 1.19.5 identity, processor/Task owners and statements using “current” describe the investigated V1 baseline. Native 2.2.5 replaces that engine; use [current state](current-state.md), [control contract](../reference/control-contract.md) and [transcript projection](../reference/transcript-projection.md). No old route, migration or compatibility implementation is authorized by this record.

Last updated: 2026-09-07

This note captures the concrete findings from step 1 upstream research.

## Scope
- canonical upstream inspected: `anomalyco/opencode`
- legacy or redirected owner also visible: `sst/opencode`
- local fork attached for inspection: `upstream/opencode` via `Simoyd/opencode`
- default upstream branch: `dev`

## Key Findings

### 1. Upstream already has a reusable runtime transport layer
The strongest existing seam is not the TUI or desktop shell. It is the server plus SDK surface.

Relevant paths:
- `upstream/opencode/packages/sdk/js/src/v2/client.ts`
- `upstream/opencode/packages/sdk/js/src/v2/server.ts`
- `upstream/opencode/packages/sdk/js/src/v2/gen/sdk.gen.ts`
- `upstream/opencode/packages/sdk/js/src/v2/gen/types.gen.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts`
- `upstream/opencode/packages/opencode/src/server/routes/global.ts`

Notable evidence:
- generated session APIs such as `promptAsync`, `status`, permissions, messages, and summary or compaction endpoints
- typed SSE event shapes such as `session.status`, `session.compacted`, `workspace.restore`, message updates, and more

Implication:
- the first Avalonia adapter should be built on top of server plus SDK style contracts, not by forking the upstream app shell

### 2. The current desktop or ADE-adjacent path is a whole shell, not an embeddable component
Relevant paths:
- `upstream/opencode/packages/app/src/app.tsx`
- `upstream/opencode/packages/app/src/index.ts`
- `upstream/opencode/packages/desktop/src/index.tsx`
- `upstream/opencode/packages/desktop-electron/src/renderer/index.tsx`

Concrete evidence:
- desktop shells mount `AppInterface`
- `packages/app` exports `AppBaseProviders` and `AppInterface`
- this is a shared shell surface, not a reusable single-session control boundary
- follow-up topology investigation on 2026-05-03 confirmed the desktop app uses one app-level sidecar/server for many sessions, with app-level routing/session selection and global event demux rather than one sidecar process per session or view

Implication:
- do not try to fork `packages/app` into Avalonia parity
- consume runtime transport and session state, not the upstream app shell
- OpenCodeAvalonia should match the useful runtime topology by implementing an internal shared custom sidecar manager for compatible controls, while still avoiding desktop shell ownership in the reusable control
- desktop-native IPC and PTY terminal UI are not reusable runtime seams for this repo: IPC exists because upstream desktop has a web renderer, while PTY is an interactive terminal surface outside the reusable control boundary

### 3. Shell-owned open behavior is already separate from runtime state
Relevant paths:
- `upstream/opencode/packages/app/src/context/platform.tsx`
- `upstream/opencode/packages/desktop/src/index.tsx`
- `upstream/opencode/packages/desktop-electron/src/renderer/index.tsx`

Concrete evidence:
- `Platform` exposes `openLink` and optional `openPath`
- desktop shells implement those behaviors
- app pages invoke `platform.openLink(...)` or `platform.openPath(...)`

Implication:
- this matches the repo philosophy: external open behavior should stay host-owned or OS-delegated
- if upstream needs a new seam, it should be a generic external-open request, not an Avalonia-specific viewer hook

### 4. Rich control capabilities already exist conceptually upstream
Relevant paths:
- model selection: `upstream/opencode/packages/app/src/components/dialog-select-model.tsx`
- model visibility and variants: `upstream/opencode/packages/app/src/context/models.tsx`
- current model and variant behavior: `upstream/opencode/packages/app/src/context/local.tsx`
- model commands: `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx`
- markdown renderer: `upstream/opencode/packages/ui/src/components/markdown.tsx`
- compaction UI: `upstream/opencode/packages/ui/src/components/session-turn.tsx`, `message-part.tsx`
- thinking or reasoning UI: `upstream/opencode/packages/ui/src/components/session-turn.tsx`, `message-part.tsx`
- theme tokens: `upstream/opencode/packages/ui/src/theme/resolve.ts`

Concrete evidence:
- current upstream UI already supports model choosing and variant cycling
- upstream markdown rendering already includes caching, streaming-aware chunking, DOM sanitization, and code-copy affordances
- upstream message parts already include `reasoning` and `compaction`
- upstream theme tokens already include markdown-related tokens

Implication:
- the Avalonia control should support these capabilities too
- but they should be exposed as optional built-ins behind generic contracts and feature toggles

### 5. Upstream already models compaction as real session behavior
Relevant paths:
- `upstream/opencode/packages/sdk/js/src/v2/gen/types.gen.ts`
- `upstream/opencode/packages/opencode/test/session/compaction.test.ts`
- `upstream/opencode/packages/plugin/src/index.ts`

Concrete evidence:
- event type `session.compacted`
- message-part type `compaction`
- compaction config exists in generated types
- plugin hooks such as `experimental.session.compacting` exist

Implication:
- compaction should be rendered as a first-class transcript boundary in the control
- the control should not keep unbounded transcript UI state when upstream compaction already exists

### 6. Upstream has file virtualization, but transcript virtualization is not the obvious reusable seam
Relevant paths:
- `upstream/opencode/packages/ui/src/components/file.tsx`
- `upstream/opencode/packages/ui/src/pierre/virtualizer.ts`

Concrete evidence:
- file and diff viewers use a virtualizer for large content
- the current transcript or session-turn surface does not appear to expose a reusable virtualized message-list abstraction

Implication:
- transcript virtualization should be owned by the Avalonia control layer
- do not assume upstream already solved transcript virtualization for this use case

### 7. Upstream power-user composer features are runtime-backed, not TUI-only
Relevant paths:
- agent list and built-ins: `upstream/opencode/packages/opencode/src/agent/agent.ts`
- agent configuration loader: `upstream/opencode/packages/opencode/src/config/agent.ts`
- command list and custom/MCP/skill command loader: `upstream/opencode/packages/opencode/src/command/index.ts`
- command configuration loader: `upstream/opencode/packages/opencode/src/config/command.ts`
- session routes: `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts`
- instance routes: `upstream/opencode/packages/opencode/src/server/routes/instance/index.ts`
- file search route: `upstream/opencode/packages/opencode/src/server/routes/instance/file.ts`
- app prompt input: `upstream/opencode/packages/app/src/components/prompt-input.tsx`
- app prompt submit: `upstream/opencode/packages/app/src/components/prompt-input/submit.ts`
- app prompt part builder: `upstream/opencode/packages/app/src/components/prompt-input/build-request-parts.ts`
- upstream docs: `upstream/opencode/packages/web/src/content/docs/agents.mdx`, `commands.mdx`, `tui.mdx`, `keybinds.mdx`

Concrete evidence:
- `GET /agent` exposes built-in and configured agents. Built-in primary agents include `build` and `plan`; built-in subagents include `general` and `explore`.
- Upstream docs now describe build/plan as primary agents; older mode terminology is deprecated in favor of agent configuration.
- `POST /session/{sessionID}/prompt_async` accepts text, file, agent, and subtask prompt parts, so `@` file references and `@` subagent mentions can be represented as structured prompt data rather than plain text conventions.
- `GET /command` exposes runtime/custom/MCP/skill commands, and `POST /session/{sessionID}/command` executes command templates with arguments, model/agent overrides, and subtask behavior.
- `POST /session/{sessionID}/shell` executes a one-shot user shell command in the session workspace and records the result as a `bash` tool part; this is the upstream `!command` path and is not an embedded terminal.
- `GET /find/file` supports file/folder discovery for future `@` mention autocomplete.

Implication:
- OpenCodeAvalonia should keep using the upstream server/runtime seam instead of forking the upstream app/TUI shell.
- The missing product surface is a normalized composer-command seam and Avalonia-native UI over it: primary agent selector, `@` mentions, `/` commands, and `!` shell command submission.
- Slash command lists should combine runtime commands with future control-local and host-provided commands; upstream `/command` does not represent every app/TUI command palette action.
- Shell command execution and command template execution remain runtime-owned. The control should surface results and approvals, not become a host-side shell executor or tool-override framework.

### 8. Child sessions, actions, and compact history need normalized adapter seams
Relevant upstream route families already identified from local inspection:
- `/session/{sessionID}/children`
- `/session/{sessionID}/fork`
- historical sharing through POST/DELETE `/session/{sessionID}/share`; 1.19.5 rejects publishing and DELETE only clears a local link
- `/session/{sessionID}/revert` and `/session/{sessionID}/unrevert`
- summary or compaction-related routes/events such as `session.compacted`

Current implementation note:
- OpenCodeAvalonia has normalized contracts and runtime adapter calls for child-session references, existing-session attach, compact history, and compact/undo/redo/fork actions. Optional Share/Unshare contracts remain for supporting external/custom sessions, but the selected 1.19.5 sidecar no longer advertises them.
- Historical note: no upstream OpenCode source edit was made in the original investigation pass. Intermediate fork work later added `/turns` and `/compacted_range`; Candidate B deleted both cleanly.
- The current custom sidecar exposes the body-free cursor-paged `GET /session/{sessionID}/compaction` catalog. Runtime loads ordinary message pages only for the current seam and the one selected compact region, then publishes semantic transcript rows to Controls.

Implication:
- Compact-history behavior should continue to use metadata-only upstream authority plus ordinary persisted message bodies rather than reintroducing a second range/body route or Avalonia-specific upstream logic.

### 9. CLI parity should be route-first and anti-duplication gated
Relevant upstream areas re-checked during the 2026-04-25 parity review:
- session routes: `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts`
- command registry and command source metadata: `upstream/opencode/packages/opencode/src/command/index.ts`
- instance routes for agents, commands, files, providers, permissions, questions, and events
- app prompt input and request-part builder: `upstream/opencode/packages/app/src/components/prompt-input/submit.ts` and `build-request-parts.ts`
- upstream UI transcript and tool rendering components as semantic reference only

Concrete evidence:
- Most OpenCodeAvalonia power-user parity is already backed by upstream runtime routes: agents, commands, prompt parts, file search, shell commands, child sessions, fork/revert/summarize actions, provider/model data, permissions, questions, and message/tool events. Sharing is retired on the selected 1.19.5 source.
- The most likely remaining duplication pressure is in composer draft-to-prompt-part construction, command resolution/preview, event reconnect filtering, coherent startup snapshots, and friendly tool display descriptors.
- The upstream CLI/TUI/app surfaces include useful behavior but are shell/UI-coupled. They should not be ported directly into `OpenCodeAvalonia.Controls`.
- The runtime adapter now matches upstream first-submit lifecycle more closely for new conversations: startup can stop at runtime-ready/no-session, then first prompt, runtime slash command, or one-shot shell command creates the upstream session and dispatches through `/session/{id}/prompt_async`, `/command`, or `/shell` routes.
- Current composer prompt-part duplication is narrow and temporary: OpenCodeAvalonia serializes normalized text/file/agent prompt parts to upstream-compatible payloads, while richer upstream app semantics such as comment context, file selection query construction, optimistic parts, and full draft-to-parts resolution remain candidates for a future generic compose seam rather than code to port.
- Current command preview duplication is intentionally avoided: OpenCodeAvalonia lists upstream command metadata and executes selected runtime commands through `/session/{id}/command`, but does not clone upstream template expansion, placeholder resolution, MCP prompt rendering, skill loading, or subtask execution semantics.
- Current tool display logic primarily consumes upstream tool part `state.title`, `output`, `error`, `metadata`, and input fields. The only notable local tool-specific presentation is derived `apply_patch` progress, which remains a temporary visibility helper until upstream exposes generic tool display descriptors.
- Current read-only task progress uses stable upstream todo metadata only: initial state comes from `GET /session/{sessionID}/todo`, live updates come from `todo.updated`, and the normalized contract is limited to content, status, and priority.
- Current OpenCodeAvalonia derives semantic `Ordinary`, `Replay`, `Working`, `Final`, and `PrecedingSummary` rows from normalized current-seam and compact-region facts. It does not consume a separate turn/work-boundary route.

Implication:
- Future parity slices should include a parity-intake gate that names the upstream source of truth, the normalized OpenCodeAvalonia contract, the capability/feature toggle, the app/TUI code that must not be copied, and the tests that prove delegation rather than duplication.
- If a behavior only exists in upstream UI code and materially reduces duplication, prefer a small generic route or SDK seam such as composer draft-to-parts, command resolution preview, session control snapshots, tool display descriptors, or archived compaction range retrieval. Session-scoped event cursor replay is not retained as an OpenCodeAvalonia-owned seam obligation.
- Todo/task progress is route/event-backed and should remain read-only in OpenCodeAvalonia unless upstream exposes a broader generic task-management contract and this repo makes a separate product-boundary decision.
- Prompt-to-output projection remains Runtime-owned and fact-derived; app/TUI transcript grouping code still must not be ported into the Avalonia control.
- Lazy session startup reduces the need for a pre-session readiness upstream seam in the near term, but a runtime-scope capability snapshot would still reduce client-side capability bootstrapping order if upstream adds one later.

### 10. Selected-sidecar historical transcript responses are complete `WithParts` values

Historically verified at then-selected upstream commit `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`:

- `packages/opencode/src/server/routes/instance/httpapi/groups/session.ts` declares ordinary message-page success as an array of `SessionV1.WithParts` and exact-message success as one `SessionV1.WithParts`.
- `packages/opencode/src/server/routes/instance/httpapi/handlers/session.ts` validates an opaque `before` cursor, obtains a complete `MessageV2.page(...)`, and serializes all page items in one JSON response; exact retrieval returns the complete `MessageV2.get(...)` result. Neither route defines a message/response byte, depth, token, property, or node maximum.
- `packages/opencode/src/cli/cmd/tui/context/sync.tsx` requests and materializes complete 100-message pages.
- The shared Desktop app path uses `packages/app/src/context/directory-sync.ts` for an initial 80-message page and `packages/app/src/pages/layout.tsx` for 200-message prefetch pages, materializing normal generated-SDK response data rather than a part-range or chunk protocol.

Implication:

- TUI/Desktop code is precedent for complete-page consumption, not product authority for OpenCodeAvalonia UI or shell behavior.
- For exact `BuiltInCurrentRid` historical ordinary-page and exact-message success responses, the repo-selected sidecar is the compatibility authority. OpenCodeAvalonia keeps its own strict complete validation and typed ownership checks but does not add an aggregate size/complexity profile that can reject an otherwise schema-valid complete selected-sidecar response.
- OpenCodeAvalonia's fixed 50-message ordinary page is a transport batch with opaque-cursor exhaustion, not a total-history or total-body limit. No adaptive smaller page, truncation, retry-with-less-data, second body store, streamed-part protocol, or upstream source change follows from this precedent.
- This historical-response finding does not by itself apply to visible-context `noReply`, live SSE envelopes, metadata/catalog, child-task, snapshot, error, Controls presentation, `ManagedWsl`, or host-supplied `ExternalEndpoint` boundaries. The selected live-event precedent is recorded separately below.

### 11. Selected global events are serialized and consumed as complete JSON values

Historically verified at then-selected upstream commit `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`:

- `packages/opencode/src/server/routes/instance/httpapi/handlers/global.ts` eagerly subscribes to the global bus, creates one event value, and supplies `JSON.stringify(data)` as the SSE event `data`; it does not define a chunk/part/reference protocol for one logical event.
- `packages/opencode/src/server/routes/instance/httpapi/groups/global.ts` declares `/global/event` as the typed `GlobalEventSchema`, including complete registered payload properties.
- `packages/sdk/js/src/v2/gen/core/serverSentEvents.gen.ts` accumulates complete SSE chunks, joins all `data:` lines for one event, parses the resulting JSON value, and only then yields it to the client.

Implication:

- For the exact trusted `BuiltInCurrentRid` acquisition path, the selected sidecar remains the compatibility authority for a complete schema-valid live event. OpenCodeAvalonia retains strict complete UTF-8/SSE/JSON/envelope/duplicate/ownership/routing validation but does not impose its own physical-line, aggregate-event, decoded-code-unit, normalized-memory, or fixed-depth success profile.
- This is complete-event consumption, not a new chunking, partial-message, body-reference, replay, polling, retry, or fallback protocol. Existing shared-hub subscriber/catalog topology and the sole Runtime reducer remain unchanged.
- `ManagedWsl`, host-supplied `ExternalEndpoint`, visible-context `noReply` HTTP responses, metadata/catalog, child-task, snapshot, error, and Controls presentation bounds remain independent.

### 12. Permission waits have one Effect owner and one pending-entry settlement owner

The historical 1.19.5 selection `cdc77abf2ea24c182abd6ea4060a3f303d2daccf` adds the single-target build correction to merge `4722f138748966c35caca78bd110cdecc4f8b12a`, whose ordered parents are prior custom source `21b1c4eb4e9284b033f07fbcb5433dd3fb92a265` and official v1.19.5 `810c0eba1a7348036f8bdf61e6632d0c36c6876c`. It retained the then-current runtime/auth/retry/Task/import owners and absent workflows. Its incoming changes and exact proof remain in [historical Sidecar 1.19.5 Intake](2026-11-01-sidecar-validation-history.md#sidecar-1195-intake), not current native selection. The following behavior describes that retained V1 baseline:

- ordinary, generic MCP, all three MCP-resource callbacks, and reached nested plugin tool callbacks run their exact tool Effect through the callback's existing abort signal; executable ToolRegistry-to-SessionTools proof covers the plugin's nested `ask`, pre-abort, repeated abort, request removal, callback rejection, late-reply NotFound, and absence of post-permission execution;
- Permission and Question pending maps retain one entry containing the request and its Deferred. Reply/reject/disposal claim or remove that exact entry and settle the Deferred even when observational terminal-event publication is interrupted;
- rejection-derived tool errors set the processor's existing blocked fact; after tool cleanup, that same cleanup owner persists assistant `finish:"stop"` and completion before `process()` returns `stop`. Blocked rejection has precedence over compaction, while ordinary `tool-calls`, ordinary tool errors, and `continue_loop_on_deny=true` retain continuation behavior;
- reply events remain observations rather than a second correctness owner, and no EventV2, Runner, processor mirroring, tombstone, timeout, retry, polling, or alternate reducer mechanism is required;
- production-generated request ids remain the supported model. A removed late/duplicate request is absent or a no-op and cannot act on a successor.

Implication:

- OpenCodeAvalonia Runtime repairs its singular projection from authoritative `/permission` and `/question` route truth after responses and from transcript/status/permission/question truth after Stop. It does not infer waiter completion from SSE or clone upstream pending ownership.
- Current-RID selected-sidecar proof is required in addition to Bun/source tests because Runtime consumes this exact upstream behavior through the stamped artifact.
- Exact selected-sidecar proof approves one of four external Reads, rejects the next without Stop, observes one Completed and three Error tools with no unanswered execution, reaches Runtime Ready, and admits a terminal same-session successor.

## Branch Findings

### Relevant branch comparisons
- `feature/session-handoff`
  - diverged from `dev`
  - touches `packages/opencode/src/session/handoff.ts`, `packages/opencode/src/server/routes/session.ts`, SDK generated files, and several performance or spec docs
  - likely relevant to session transfer or reuse concerns

- `feature/workspace-domain`
  - diverged from `dev`
  - touches server, session, workspace, storage, and SDK surfaces broadly
  - likely relevant to future workspace-aware or ADE-aware routing, but much wider than the desired first control seam

- `fix/beta-stack-aware-sync`
  - only touched beta workflow scripts in the observed compare
  - not a meaningful embeddable-control seam target by itself

## Recommended Integration Direction
1. Start from existing upstream server plus SDK plus SSE seams.
2. Build the first .NET adapter without changing upstream if possible.
3. Normalize only the subset of events and session state needed by the control.
4. Add upstream seams only when a real blocker is proven.
5. Keep any upstream seam generic and UI-platform-neutral.

## Minimal Upstream Seams Most Likely To Help Later
- landed for the current-RID dev slice: the metadata-only `GET /session/{sessionID}/compaction` catalog with ordinary persisted-message pagination for selected bodies
- managed built-in event transport uses one listener-first `/global/event` stream per shared lease; advanced external-endpoint transport uses the selected per-session event projection. Each fresh connection runs the same authoritative Runtime baseline while accepted events continue reducing. Neither topology uses polling, replay, topology fallback, or a second reducer.
- composer draft-to-prompt-parts resolution so clients do not clone upstream file/image/context/mention semantics
- command-resolution preview so clients do not clone template, placeholder, subtask, agent, or model override semantics
- coherent single-session control snapshots for startup/resume without duplicating route ordering logic
- generic tool display descriptors so native controls do not hardcode every upstream tool's friendly summary behavior
- a generic external-open request event if host-owned open behavior needs runtime participation
- small client-generic session controller helpers over the existing route set

## Avoid
- forking `packages/app` into a second shell
- large-scale upstream code moves or renames
- Avalonia-specific logic in upstream runtime layers
- sample-driven upstream refactors
