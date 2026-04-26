# 2026-04-25 Unified Power-User Parity Completion Plan

## Status
- Status: current integrated execution plan for the four active power-user/parity plan threads.
- Branch: `ai/unified-parity-plan`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-unified-parity-plan`.
- Deliverable: one dependency-ordered implementation plan that completes the confirmed gap closure, residual CLI UI parity, selected power-user follow-up, and transcript message-group layout work without duplicate or conflicting execution.
- Verification for this planning pass: source/docs review, upstream submodule inspection, plan/docs update, and git cleanliness before commit.

## Goal
Complete the ongoing OpenCodeAvalonia power-user and CLI/TUI parity work as one coherent implementation program instead of four competing plan tracks.

The implementation target remains the reusable control-first ADE framework foundation:
- one embeddable `OpenCodeControl` for one active session
- normalized Core contracts and Runtime adapter seams under `src/`
- a sample host that demonstrates host-owned integration patterns without becoming product architecture authority
- no embedded editor, browser, file tree, terminal, tab system, global shell, or host tool override/control seam

## Source Plans Unified
- `plans/2026-04-25-cli-ui-residual-parity-implementation-plan.md`
- `plans/2026-04-25-transcript-message-group-layout-plan.md`
- `plans/2026-04-25-selected-power-user-follow-up-plan.md`
- `plans/2026-04-25-confirmed-gap-closure-plan.md`

Those plans remain source inputs and evidence. This plan is the execution authority for completing their remaining work as a single ordered backlog.

## Additional Source Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-25-power-user-control-roadmap-plan.md`
- `plans/2026-04-25-cli-ui-parity-nuance-review-plan.md`
- current code in `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, `samples/OpenCodeAvalonia.SampleHost`, and related tests
- upstream OpenCode submodule initialized in this worktree at `upstream/opencode`

## User Decisions Captured In This Pass
- Complete all four named plan tracks through one unified dependency-ordered plan.
- Implement transcript message group layout and prompt-to-output work-span collapse as one transcript presentation epic rather than as separate unrelated refactors.
- Work-span collapse must be deterministic and runtime-backed. Do not collapse static historical transcript content using a guessed final-output heuristic.
- `Ctrl+P` opens the control-local command palette even when the composer `TextBox` has focus.
- Passive slash-command argument guidance should render as a separate non-clickable composer hint strip/card, not as a selectable suggestion row.
- Prompt history should include normal prompt and shell-mode drafts in the first implementation, while staying session-local and non-persisted unless a later storage decision says otherwise.
- Read-only task/todo progress should be implemented from upstream `GET /session/{sessionID}/todo` and `todo.updated` metadata instead of remaining research-only.
- Richer external-open context should be included through flat optional properties on `OpenCodeExternalOpenRequest`, preserving the existing constructor shape.
- Share behavior should be control-owned confirmation/copy UX: add current share URI state to runtime-action options, ask before first publish, reuse/copy an existing URL, copy successful share URLs to clipboard, and never auto-open the URL.

## Current Evidence Summary

### Current OpenCodeAvalonia Code
- Composer routing lives mainly in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` through `SubmitComposerDraftAsync`, `SubmitComposerInputAsync`, `RefreshComposerSuggestions`, `ApplyComposerSuggestion`, `TryParseSlashCommandInput`, and `TryParseShellCommandInput`.
- Composer suggestion rows are all `Button` rows today in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, so passive command hints need a distinct non-clickable hint surface or a template split.
- Pending approvals already replace the composer input. Pending questions still render in a separate card above the composer and do not block normal text entry/suggestions.
- Runtime action suggestion execution clears draft/attachments before the action completes, while typed submit clears after awaited success.
- Runtime command submissions currently forward selected file mentions but not all attachment chips.
- Runtime action options are created in `OpenCodeRuntimeSession.CreateRuntimeActionOptions(...)`; current compact/undo/fork gating uses all user messages and does not apply upstream revert visibility filtering.
- Runtime already parses `_shareUri` and `_revertMessageId` from session info and already serializes `OpenCodeCommandInvocation.FileParts` to upstream command `parts` payloads.
- `OpenCodeExternalOpenRequest` currently carries only `Kind`, `Target`, and `Title`; control view items often know message/source context internally but drop it before raising host events.
- The sample host already handles `SessionNavigationRequested` by reset/restart against `OpenCodeRuntimeConfiguration.ExistingSessionId`, but sample-host tests do not prove that behavior.
- Transcript rendering currently binds a `ListBox` to `OpenCodeControlViewModel.Messages`, one `OpenCodeMessageViewItem` per normalized message, with fixed section buckets for text, reasoning, tools, compaction, child sessions, files, diagnostics, and actions.

### Upstream OpenCode Evidence Rechecked
- `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx` filters visible user messages with `m.id < info()?.revert?.messageID` and gates undo/compact/fork from that visible set.
- Upstream share behavior copies an existing share URL when present, otherwise calls share, copies the returned URL, and reports copy/share failures without auto-opening.
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts` looks up a known command before dispatching `/name`, restores drafts on shell/command failure, and records prompt history before submit.
- Upstream keybind docs list `command_list` as `ctrl+p`, history previous/next as `up`/`down`, and input newline as `shift+return`, `ctrl+return`, `alt+return`, and `ctrl+j`.
- Upstream exposes read-only todo metadata through `GET /session/{sessionID}/todo` and `todo.updated` events, with stable fields `content`, `status`, and `priority`.
- Upstream exposes `session.status` as `idle`, `busy`, or `retry`, and message/part update events, but no persisted explicit message-level "final answer for turn" marker was found in the current normalized OpenCodeAvalonia contract.

## Unified Authority And De-Duplication
- `confirmed-gap-closure` and `cli-ui-residual-parity` both include typed dispatch gating, runtime-action draft preservation, and sample-host navigation proof. These become one implementation path in Work Packages 1, 2, 3, and 7 below.
- `cli-ui-residual-parity` adds slash fallback, command hints, command attachment forwarding, pending question composer replacement, share confirmation/copy, and sample-host navigation tests. These are distributed into Work Packages 2 through 7.
- `selected-power-user-follow-up` adds `Ctrl+P`, prompt history, decision/approval review, prompt-to-output work-span collapse, read-only task progress, and richer external-open context. These become Work Packages 8 through 12, with task progress promoted from research-first to implementation based on upstream `GET /session/{sessionID}/todo` and `todo.updated` evidence.
- `transcript-message-group-layout` is folded into Work Package 12 with work-span collapse so there is one transcript projection refactor, not two competing row models.
- The old plans should not be edited as if they are live task trackers during execution. When implementation lands, update this plan plus durable docs; older plans can remain source records.

## Parity Intake

| Requirement | Answer |
| --- | --- |
| User behavior being matched | OpenCode interactive-client command routing, slash suggestions, command arguments, prompt/shell history, question/approval composer precedence, share copy behavior, runtime action availability, todo progress, command palette access, and transcript work visibility. |
| Upstream source of truth | Server routes and events first: `/command`, `/session/{id}/prompt_async`, `/session/{id}/command`, `/session/{id}/shell`, `/session/{id}/share`, `/session/{id}/unshare`, `/session/{id}/revert`, `/session/{id}/unrevert`, `/session/{id}/todo`, `session.status`, `todo.updated`, and message/part events. UI/app/TUI files are behavior evidence only: `prompt-input/submit.ts`, `prompt-input/history.ts`, `use-session-commands.tsx`, `session-composer-state.ts`, `session-todo-dock.tsx`, and keybind docs. |
| Normalized OpenCodeAvalonia contract | Existing session, command, shell, runtime-action, prompt-part, approval/question, navigation, compaction, and external-open contracts plus additive optional contracts for share option state, external-open source context, read-only task progress, prompt history state, command palette items, and deterministic work-span boundaries. |
| Capability and feature-toggle gate | Existing `OpenCodeFeatureToggles` for slash commands, shell commands, runtime actions, child sessions, compaction, diagnostics, and message actions; add optional/capability-backed gates for task progress, command palette rows, decision review, and transcript work-span collapse as needed. |
| App/TUI code that must not be copied | Do not port upstream app/TUI components, command palette implementation, prompt editor, prompt history implementation, share popover, todo dock UI, terminal/file tree/editor/browser surfaces, command template resolution, or shell-level command manager code. Use upstream as behavior evidence and delegate to runtime/server seams. |
| Delegation proof tests | Tests must prove runtime commands call `IOpenCodeCommandSession`, runtime actions call `IOpenCodeRuntimeActionSession`, shell commands call `IOpenCodeShellCommandSession`, unknown/unavailable slash text submits as prompt, share does not auto-open, external opens raise host-owned requests, sample navigation restarts one embedded control, task progress is read-only, and work-span collapse only activates when deterministic boundaries exist. |

## Deterministic Work-Span Boundary Rule
Prompt-to-output collapse must not be based on a static transcript heuristic such as "last assistant-looking message before the next user message."

The implementation must first add a deterministic runtime-backed boundary source:
- A boundary starts when the runtime accepts an operator work submission that can produce transcript work, initially normal prompts and shell drafts, and later runtime command submissions only when a user-visible start message can be identified.
- The runtime records the pre-submit message set and tracks appended/updated messages until upstream reports the active run as complete through `session.status`/`session.idle` and transcript reconciliation has settled.
- The runtime publishes a boundary only when it can identify the user/start message, intermediate work messages, compaction boundary messages, and final output message from observed run events and the idle transition.
- If the runtime cannot identify those facts, the boundary stays incomplete and the control renders the raw message groups uncollapsed.
- Historical or restored transcripts should collapse only when snapshot/runtime data includes persisted deterministic boundaries or a future upstream session-turn route/event supplies them.
- A future upstream seam is allowed if live-event reconstruction is insufficient, but it must be generic and platform-neutral.

## External-Open Context Explanation
Richer external-open context does not make the control open editors, browsers, or viewers. It only adds source/correlation metadata to the existing host-owned external-open request so a host can apply policy, routing, logs, or audit decisions with enough context.

Examples:
- `SourceSurface = "MarkdownLink"`, `MessageId = "msg-123"`, `Target = "https://..."`
- `SourceSurface = "FilePart"`, `MessageId = "msg-124"`, `DisplayContext = "README.md"`
- `SourceSurface = "ToolDetail"`, `ToolCallId = "call-7"`, `Target = "file:///..."`

The existing host bridge/event path remains the only execution path. The control must not embed or choose the viewer.

## Non-Goals
- No global ADE shell command manager.
- No control-owned multi-session tabs, router, back stack, or child-session keybinding doctrine.
- No embedded terminal for `!` commands.
- No embedded editor, browser, file tree, diff viewer, or general file viewer.
- No host-side tool override/control mediation.
- No provider auth/configuration, MCP, skill, command-file, custom-tool, or organization-policy UI.
- No command template preview/resolution clone in Avalonia.
- No prompt draft-to-parts clone beyond the current minimal normalized parts path.
- No persisted prompt history, durable approval audit, or task-management surface without a later explicit privacy/storage decision.
- No broad upstream source rewrite or Avalonia-specific upstream seam.

## Work Package 1: Revert-Aware Runtime Action Gating
Status: completed in `ai/parity-runtime-foundations`.

Scope:
- Add a runtime helper in `OpenCodeRuntimeSession` that returns visible user messages before `_revertMessageId`, excluding the revert message itself to match upstream `m.id < revert` behavior.
- Use visible user messages for `Compact`, `Undo`, and `Fork` disabled reasons.
- Use the last visible user message for undo target selection.
- Keep `Redo` gated by `_revertMessageId`.
- Preserve route/payload behavior for summarize, revert, unrevert, fork, share, and unshare.
- Treat visible restored snapshot messages as visible normalized messages unless a later runtime source marks them unavailable.

Likely files:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`

Validation:
- Runtime tests for no user messages, normal user messages, revert-boundary filtering, undo target selection before `_revertMessageId`, redo enabled/disabled state, and existing route payloads.

Done when:
- Runtime action disabled state and undo target selection match upstream visible-message behavior.

## Work Package 2: Slash, Shell, Command Hint, And Typed Dispatch Correctness
Status: completed in `ai/parity-composer-correctness`.

Scope:
- Change typed slash dispatch so only known enabled runtime commands call `IOpenCodeCommandSession.ExecuteCommandAsync`.
- Keep runtime action built-ins executable only when the exact built-in or alias is enabled and no arguments are present.
- Treat unknown slash text, disabled slash commands, disabled/unavailable runtime-action built-ins, and built-ins with arguments as normal prompt text.
- Respect `ShowSlashCommands`, `ShowRuntimeActions`, and `ShowShellCommands` for both suggestions and typed submit.
- Filter disabled runtime command rows out of suggestions.
- Preserve command argument remainder without trim-heavy rewriting.
- Add a separate passive command hint strip when a known runtime command token is followed by argument text. The hint can show source, description, `$ARGUMENTS`/`$1` hints, model/agent/subtask metadata, and disabled/policy context, but it must not be clickable or intercept Enter/Tab.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Control test: `/notacommand hello` submits as normal prompt and does not call `ExecuteCommandAsync`.
- Control test: disabled `/redo` submits as prompt when no enabled autocomplete command exists.
- Control test: disabled `ShowSlashCommands` and `ShowShellCommands` make `/plain` and `!plain` submit as prompts.
- Control test: enabled known runtime command still executes through `IOpenCodeCommandSession`.
- Control test: enabled shell path still executes through `IOpenCodeShellCommandSession`.
- Control test: selecting `/review` inserts `/review `, suggestions hide, passive hint shows while args are typed, and Enter executes the runtime command with preserved arguments.
- Control test: passive hint never applies from keyboard and never intercepts submit.

Done when:
- Suggestions and typed submit agree on what is executable, and slash-looking text is never converted into unsupported-command errors when the capability/toggle state does not expose that affordance.

## Work Package 3: Command Attachment Forwarding And Composer Transactions
Status: completed in `ai/parity-composer-correctness`.

Scope:
- Forward selected `@file` mention parts plus current composer attachment chips into `OpenCodeCommandInvocation.FileParts` for known runtime slash commands.
- Preserve file, folder, clipboard image, and data URL attachment shape already used for prompt submissions.
- Do not forward attachments to `!` shell unless a later shell-attachment contract is explicitly added.
- Treat prompt, runtime command, shell command, and selected runtime-action submissions as composer transactions.
- Clear draft text, attachments, and suggestions only after the selected operation is accepted successfully.
- Preserve draft text and attachments on failure, including selected runtime-action suggestion failures.
- Add a small internal/test-visible composer attachment helper only if needed for deterministic headless tests; do not add a public host API just for tests.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`

Validation:
- Control test: `/review branch` with a selected file mention and image/file attachment chips sends all file parts in `OpenCodeCommandInvocation.FileParts`.
- Runtime test: command file parts serialize to upstream-compatible `parts` payload for `/session/{id}/command`.
- Negative control test: `!shell` does not consume prompt attachments.
- Control tests for prompt, command, shell, and selected runtime action failure preserving draft text and attachments.
- Control tests for prompt, command, shell, and selected runtime action success clearing draft text and attachments exactly once.
- Existing async error routing through `ErrorRaised` remains intact.

Done when:
- Operators cannot lose draft/attachment state because a composer operation failed, and runtime command payloads carry the same file-part context as prompt submissions where upstream supports it.

## Work Package 4: Pending Question Composer Replacement
Status: completed in `ai/parity-composer-correctness`.

Scope:
- Move/project pending question UI into the composer input surface so questions replace normal prompt entry like approvals do.
- While a question is pending, hide or disable normal prompt text entry, attachment input, slash/file/agent suggestions, and normal send action.
- Keep Stop available when the session can cancel.
- Keep question submit/reject reset-aware and compatible with opt-in `HostBridge` question routing.
- Do not add sample modal dialogs or host-owned question policy by default.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Control test: pending question hides normal prompt entry, attach, and suggestions.
- Control test: Enter in the normal composer does not submit a prompt while a question is pending.
- Control test: question submit/reject still calls `RespondToQuestionAsync`/`RejectQuestionAsync`.
- Existing stale question completion and host-bridge opt-in tests continue to pass.

Done when:
- Pending questions are the active composer input and cannot be bypassed by prompt/command entry.

## Work Package 5: Share Confirmation, Current Share State, And Clipboard Copy
Status: implemented locally in `ai/parity-share-external-sample`.

Scope:
- Add a flat optional `ShareUri` or equivalent current-share field to `OpenCodeRuntimeActionOption` while preserving existing constructor source compatibility.
- Populate share option state from upstream session info `_shareUri` in `OpenCodeRuntimeSession.CreateRuntimeActionOptions(...)`.
- If `/share` is invoked while the session already has a share URL, copy that existing URL without calling the share route and without showing first-share confirmation.
- If the active session is not shared and share consent has not been accepted for the current control instance, show a lightweight in-control confirmation before calling `ExecuteRuntimeActionAsync(Share)`.
- After a successful share route returns a URL, copy it through Avalonia `TopLevel.Clipboard` and show a control-owned success/failure notice.
- If clipboard is unavailable or copy fails, keep the URL visible/copyable and surface a friendly notice without treating the runtime action itself as failed.
- Never auto-open the share URL.

Likely files:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- core/runtime/control tests

Validation:
- Core contract test for additive current-share field on `OpenCodeRuntimeActionOption`.
- Runtime tests that session info share URL populates the share action option.
- Runtime test that share result returns `OpenCodeRuntimeActionResult.ShareUri`.
- Control test that first share shows confirmation and cancel does not execute the runtime action.
- Control test that confirmed share executes the runtime action and copies the returned URL.
- Control test that existing share copies without confirmation or share route execution.
- Control test that clipboard failure surfaces a friendly notice.

Done when:
- Share behaves like upstream interactive clients while preserving the reusable control boundary and never silently opening external URLs.

## Work Package 6: Rich External-Open Context
Status: implemented locally in `ai/parity-share-external-sample`.

Scope:
- Add optional flat init properties to `OpenCodeExternalOpenRequest` while preserving `new OpenCodeExternalOpenRequest(kind, target, title)` construction.
- Include at least `SessionId`, `MessageId`, `MessagePartId` when known, `ToolCallId` when known, `SourceSurface`, and `DisplayContext`.
- Populate context from transcript file actions, markdown links, message-level open actions, tool detail actions when available, and sample host delegated opens.
- If message part ids are not currently normalized, populate `MessagePartId` only where available and do not force a broader part-id contract in this work package.
- Keep host policy/routing outside the control; the control only supplies context.

Likely files:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/SampleHostBridge.cs`
- core/control/sample-host tests

Validation:
- Core test for additive request shape and constructor compatibility.
- Controls tests for markdown link, transcript file, and message action requests carrying source context.
- Sample-host tests for logging/delegating external opens with context and preserving exact `http`/`https` URL classification.

Done when:
- Hosts receive useful source context for external-open policy without raw upstream runtime objects or viewer assumptions.

## Work Package 7: Sample-Host Navigation Proof Tests
Status: implemented locally in `ai/parity-share-external-sample`.

Scope:
- Add deterministic sample-host tests proving `SessionNavigationRequested` is handled by the host, not by control-owned tabs or routing.
- Verify the sample uses `OpenCodeRuntimeConfiguration.ExistingSessionId` and the reset/restart path around the single embedded `OpenCodeControl`.
- Verify debug log/status/back-stack behavior.
- Prefer a small internal test-visible seam over reflection-heavy UI poking if needed to avoid live runtime startup.
- Keep sample navigation non-authoritative: one embedded control, host-owned reset/restart, no tabs, no product shell router.

Likely files:
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml` only if automation names/status visibility need minor testability support
- `tests/OpenCodeAvalonia.SampleHost.Tests/SampleHostTests.cs`

Validation:
- Sample-host test for navigation request handling, existing-session id configuration, status/debug log update, back stack, and exactly one embedded `OpenCodeControl`.

Done when:
- The sample locks the intended host-owned navigation pattern without implying that the reusable control owns routing.

## Work Package 8: Read-Only Runtime Task/Todo Progress
Status: implemented locally on branch `ai/parity-task-progress`.

Scope:
- Add normalized read-only task progress contracts for upstream todo items with stable fields: content, status, and priority.
- Add runtime support for `GET /session/{sessionID}/todo` and `todo.updated` events.
- Add optional/capability-gated task progress surface in the control as compact read-only status/transcript-adjacent UI, not a task manager.
- Treat child-session/subagent references and task progress as distinct: navigation opens sessions, task progress summarizes current work state.
- Do not allow editing, reordering, assigning, checking, or completing tasks from the control.
- Do not scrape assistant prose for tasks. Use only upstream todo route/event or stable tool metadata when it matches the same schema.

Likely files:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- core/runtime/control tests

Validation:
- Core tests for task progress model serialization/value shape.
- Runtime tests for initial todo fetch, `todo.updated` parsing, empty list, active item, completed/cancelled items, and unsupported route fallback.
- Control tests for hidden unsupported state and compact read-only rendering for empty, active, completed, and failed/unknown status values.

Done when:
- Upstream todo progress is visible as read-only control status without inventing local task semantics or a task-management product surface.

Implementation notes:
- Core now defines `OpenCodeTodoItem`, `OpenCodeTodoStatus`, `OpenCodeTodoPriority`, `SupportsTaskProgress`, `TodoItems`, `ShowTaskProgress`, and optional `IOpenCodeTaskProgressSession`.
- Runtime loads initial todo state from `GET /session/{sessionID}/todo`, applies `todo.updated` events, preserves raw unknown status/priority text, and disables the capability when the route is unsupported.
- Control renders compact read-only task chips in the status area only when the capability and feature toggle are enabled; there are no edit, reorder, assign, complete, or prose-scraping paths.

## Work Package 9: Control-Local `Ctrl+P` Command Palette
Status: implemented in `ai/parity-control-power-surfaces`.

Scope:
- Add a control-local command palette model for one active `OpenCodeControl` instance.
- `Ctrl+P` opens the palette when focus is anywhere inside the control, including the composer `TextBox`, per user decision.
- Provide an accessible toolbar/composer fallback button.
- Include control-local actions that already exist: focus composer, cancel active run, retry last turn when available, runtime-backed actions when enabled, navigation/recall affordances only when backed by existing capabilities, and external-open/copy actions only when a clear current target exists.
- Runtime action rows must call `IOpenCodeRuntimeActionSession`, not `IOpenCodeCommandSession`.
- Disabled rows must use `DisabledReason` or control-local gate explanations.
- Do not add global host commands, provider/auth/MCP/configuration UI, file tree, terminal, tabs, or shell routing.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Controls tests for opening/closing the palette through `Ctrl+P` with composer focus and non-composer focus.
- Controls tests for accessible fallback button.
- Controls tests for invoking focus, cancel, retry, and runtime-backed action rows through correct seams.
- Controls tests proving slash commands still use the composer suggestion path and the palette does not become a global shell command manager.

Done when:
- `Ctrl+P` gives power users a control-scoped command palette without expanding the product boundary into a shell command manager.

## Work Package 10: Prompt And Shell History
Status: implemented in `ai/parity-control-power-surfaces`.

Scope:
- Add a control-owned, session-local, non-persisted history buffer for submitted normal prompt drafts and shell-mode drafts.
- Follow upstream direction that prompt history supports both normal and shell modes, with mode restored where feasible.
- Preserve current draft text while browsing history and restore it when the operator exits history navigation.
- Keep binary clipboard/image attachments out of replay in the first pass. Reconstruct only safe text/file/agent textual parts when the control can represent them without guessing.
- Use Up/Down for history only when suggestions are closed and the cursor is at the appropriate boundary. Upstream evidence allows Up from empty prompt/start and Down at end; implementation should preserve normal multiline editing where the cursor is not at a boundary.
- Reset history navigation state on successful submit and control reset/session replacement.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Controls tests for normal prompt history, shell-mode history, mode restoration, empty draft, non-empty draft preservation, multiline cursor boundaries, edited recalled draft, submit reset, busy-state behavior, and reset/session scope.
- Controls tests that binary attachments are not silently replayed from history.

Done when:
- Operators can recall prompt and shell drafts predictably without persisted storage or unsafe attachment replay.

## Work Package 11: Decision And Approval Review Surface
Status: implemented in `ai/parity-control-power-surfaces`.

Scope:
- Add a compact composer-adjacent review affordance for pending and recent approval/question interactions in the current active control/session.
- Use current normalized `PendingApproval`, `PendingQuestion`, `ApprovalRequested`, and question events as the source.
- Record recent ephemeral interactions after allow once, always allow, reject, question submit, and question dismiss.
- Keep records minimal to avoid implying durable audit/compliance storage.
- Preserve execution semantics: composer-contained handling by default and `HostBridge` only when `RoutePendingRequestsToHostBridge` is explicitly enabled.
- Do not add auto-accept toggles, host approval-policy editors, or persistent audit logs.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Controls tests for pending approval/question visibility in the review surface.
- Controls tests for recent interaction records after allow once, always allow, reject, question submit, and question dismiss.
- Controls tests proving `HostBridge` routing precedence and reset-aware cancellation remain unchanged.

Done when:
- Operators can review recent current-session decisions without changing policy, persistence, or host-bridge behavior.

## Work Package 12: Unified Transcript Message Groups And Runtime-Backed Work-Span Collapse
Status: rail/bracket group layout implemented through `ai/unified-parity-gap-remediation`; work-span collapse remains blocked pending deterministic runtime boundaries.

Scope:
- Replace the current large all-purpose message bubble with a rail/group projection where one normalized `OpenCodeMessage` remains one transcript message group.
- Preserve upstream normalized part order inside each message group by projecting ordered child blocks: reasoning, text/markdown, tool, file, compaction, child session, and other supported parts as they appear.
- Coalesce adjacent compatible text/markdown parts only when no non-text part intervenes.
- Move unambiguous copy actions to child blocks; avoid a broad group-level copy for mixed content.
- Keep diagnostics, metadata, and retry at the message group footer.
- Preserve tool expansion identity, default expansion rules, snapshot persistence, and message-level scroll anchoring unless testing proves block-level anchoring is required.
- Add deterministic runtime-backed work-span boundaries before enabling prompt-to-output collapse.
- Collapse intermediate work only when the runtime boundary is complete. Leave incomplete or historical unbounded content uncollapsed.
- Split collapsed work spans at compaction boundary messages and render a visible non-collapsed `Compacted` separator between `Working` rows.
- Expanding a post-compaction work span should show the compaction output/summary first, then the work after that boundary.
- Keep final output visible by default and never hide pending approvals/questions or other required operator decisions inside collapsed spans.

Likely contract shape:
- Add an optional Core model such as `OpenCodeTranscriptWorkBoundary` with turn/work id, start/user message id, intermediate message ids, compaction boundary ids, final output message id, and completion status.
- Add an optional session interface or capability-backed surface, rather than adding required members to `IOpenCodeSession`, so host-provided sessions can opt in gradually.
- Runtime implements the optional boundary surface from live submit/status/message events and snapshots completed boundaries when safe.
- Control consumes boundaries only when capability/interface support exists and boundary status is complete.

Likely files:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- core/runtime/control tests

Validation:
- Core tests for optional work-boundary contract shape and snapshot round trip if boundaries are persisted.
- Runtime tests for boundary creation from prompt submit, message/part updates, `session.status` busy/idle completion, incomplete-boundary fallback, and snapshot import/export where applicable.
- Control tests for one message -> one group rail, ordered child blocks, text coalescing/splitting around tools/compaction, tool expansion persistence, diagnostics/retry footer, and child-block copy targets.
- Control tests for completed turn projection: user prompt, collapsed `Working`, final output.
- Control tests for compaction split projection: prompt, `Working`, `Compacted`, `Working`, final output, and expanded post-compaction span starts with compaction summary.
- Control tests proving active approval/question UI stays visible and actionable instead of being hidden inside a collapsed span.
- Scroll/follow tests proving collapsed and expanded spans preserve bottom-follow and off-bottom reading stability.
- Existing long-transcript, markdown, tool-detail, compaction, and anchor tests must be updated without weakening the guarantees.

Done when:
- The transcript is visually denser and more chronological without changing the normalized message contract, and work-span collapse is deterministic, runtime-backed, and safe for incomplete history.

## Docs And Contract Updates Required During Implementation
- Update `docs/reference/control-contract.md` whenever public models, optional interfaces, methods, events, capabilities, or lifecycle behavior change.
- Update `docs/architecture/current-state.md` after each major implementation phase lands.
- Update `docs/architecture/product-boundary.md` if command palette, decision review, task progress, external-open context, share, or transcript collapse could be mistaken for host shell authority.
- Update `docs/architecture/repo-map.md` when test/project roles change.
- Update `docs/architecture/upstream-opencode-investigation.md` when upstream source-of-truth notes change, especially for prompt history, todo progress, share/revert behavior, or turn-boundary seams.
- Add a decision note before shipping persisted prompt history, durable approval audit, host command execution, task editing, global command palette behavior, or an upstream turn-boundary/source edit.

## Implementation Order
1. Work Package 1: runtime action gating.
2. Work Package 2: slash/shell typed dispatch and command hint strip.
3. Work Package 3: command attachments and composer transactions.
4. Work Package 4: pending question composer replacement.
5. Work Package 5: share state, confirmation, and copy.
6. Work Package 6: external-open context.
7. Work Package 7: sample-host navigation proof tests.
8. Work Package 8: read-only task/todo progress.
9. Work Package 9: `Ctrl+P` command palette.
10. Work Package 10: prompt and shell history.
11. Work Package 11: decision/approval review surface.
12. Work Package 12: unified transcript message groups and runtime-backed work-span collapse.
13. Durable docs updates.
14. Full validation.

This order prioritizes correctness and data-loss prevention before new power surfaces, and defers the highest-risk transcript row-model work until composer/runtime contracts are stable.

## Six-Agent Execution Split
This split is the current dispatch structure for the full implementation pass. It is vertical by behavior seam and dependency order, not strictly file-disjoint, because the remaining power-user work intentionally converges on the composer, runtime/action contracts, and transcript projection.

Each agent owns an exclusive task worktree under `C:\Users\operator\source\repos\worktrees`, branches from fetched `origin/dev`, validates its focused slice, updates docs for landed public behavior, and commits locally without pushing. Agents must verify only the exact worktree parent `C:\Users\operator\source\repos\worktrees` when creating task worktrees; they must not request, read, list, or probe `C:\Users\operator\source\repos` merely to create or verify a task worktree.

| Agent | Branch | Worktree | Owned work packages | Primary file scope | Validation target | Integration order |
| --- | --- | --- | --- | --- | --- | --- |
| Runtime foundations | `ai/parity-runtime-foundations` | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-runtime-foundations` | WP1 | `src/OpenCodeAvalonia.Runtime`, runtime tests, docs | runtime tests plus build if feasible | 1 |
| Composer correctness | `ai/parity-composer-correctness` | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-composer-correctness` | WP2, WP3, WP4 | `src/OpenCodeAvalonia.Controls`, controls tests, docs | controls tests plus build if feasible | 2 |
| Share, external context, sample proof | `ai/parity-share-external-sample` | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-share-external-sample` | WP5, WP6, WP7 | core/runtime/control/sample host, related tests, docs | core/runtime/control/sample-host focused tests plus build if feasible | 3 |
| Read-only task progress | `ai/parity-task-progress` | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-task-progress` | WP8 | core/runtime/control, related tests, docs | core/runtime/control focused tests plus build if feasible | 4 |
| Control power surfaces | `ai/parity-control-power-surfaces` | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-control-power-surfaces` | WP9, WP10, WP11 | `src/OpenCodeAvalonia.Controls`, controls tests, docs | controls tests plus build if feasible | 5 |
| Transcript and work spans | `ai/parity-transcript-workspans` | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-transcript-workspans` | WP12 | core/runtime/control transcript projection, tests, docs | core/runtime/control transcript tests plus full build/test if feasible | 6 |

Dependency notes:
- Composer correctness should close data-loss and typed-dispatch behavior before command palette and history are integrated.
- Share and external context can proceed independently but will likely conflict with composer changes in `OpenCodeControl.axaml.cs`; integration should preserve the transaction semantics from the composer branch.
- Task progress should remain read-only and capability-gated; it must not depend on transcript work-span collapse or invent local task semantics.
- Control power surfaces should avoid host/global shell commands and should not rework composer transaction logic that belongs to the composer correctness branch.
- Transcript and work spans should be integrated last because it may replace the transcript projection model and will need to absorb message-action, external-open-context, task-progress, and decision-surface changes.
- After all six local branches are available, the coordinator should merge or rebase them into one finalized task branch in the integration order above, resolve conflicts inside the coordinator task worktree, run `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`, update this checklist and durable docs, then commit the integrated result locally unless merge-to-`origin/dev` is explicitly authorized.

## Stop Conditions
- Stop and replan if deterministic work-span boundaries cannot be produced from current runtime events without guessing final output.
- Stop and replan if task progress would require scraping assistant prose rather than using `GET /session/{sessionID}/todo`, `todo.updated`, or a stable compatible metadata shape.
- Stop and replan if command palette scope starts pulling in host/global shell commands, provider/auth/MCP/configuration UI, tabs, file tree, terminal, editor, browser, or routing doctrine.
- Stop and replan if share behavior requires organization policy decisions beyond first-share confirmation and local clipboard copy.
- Stop and replan before any upstream source edit; follow the upstream two-workspace policy and keep any upstream seam generic.
- Stop if any implementation requires reverting unrelated user/agent work in the task worktree.

## Validation Target
Focused tests should run after each work package. Full validation for completed implementation remains:

```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

Minimum focused paths by phase:
- Runtime/core changes: `dotnet test tests\OpenCodeAvalonia.Core.Tests\OpenCodeAvalonia.Core.Tests.csproj` and `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`
- Control changes: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`
- Sample-host changes: `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj`

## Checklist

| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| done | `ai/parity-runtime-foundations` | `src/OpenCodeAvalonia.Runtime`, runtime tests | revert-aware runtime action gating | runtime tests, full build, and full test passed | none | compact/undo/fork disabled state and undo target match upstream visible-message behavior |
| complete | `ai/parity-composer-correctness` | `src/OpenCodeAvalonia.Controls`, controls tests | capability/toggle-gated typed slash/shell dispatch plus passive command hint strip | targeted controls tests passed; full solution test passed on rerun | none | unsupported or disabled prefix text submits as prompt and known command args are passively guided |
| complete | `ai/parity-composer-correctness` | controls tests | command attachment forwarding and composer transactions | targeted controls tests passed; full solution test passed | runtime route serialization was already covered by existing runtime payload tests, so no runtime code change was needed | command payloads include file parts and failed operations preserve draft/attachments |
| complete | `ai/parity-composer-correctness` | controls XAML/viewmodel/tests | pending question composer replacement | targeted controls tests passed; full solution test passed | none | pending question is the active composer input and normal prompt entry is unavailable |
| done | `ai/parity-share-external-sample` | core/runtime/controls/tests | share option state, confirmation, clipboard copy | core/runtime/controls tests passed | none | first share asks, existing share copies, URLs never auto-open |
| done | `ai/parity-share-external-sample` | core/controls/sample/tests | richer external-open context | core/control/sample tests passed | message part id remains optional and is populated only where available | host callbacks receive source context without raw upstream objects |
| done | `ai/parity-share-external-sample` | sample host/tests | sample-host navigation proof | sample-host tests passed | none | host handles navigation around one embedded control with `ExistingSessionId` |
| done | `ai/parity-task-progress` | core/runtime/controls/tests/docs | read-only task/todo progress from upstream route/event | `dotnet test tests\OpenCodeAvalonia.Core.Tests\OpenCodeAvalonia.Core.Tests.csproj`; `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`; `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` | none | todo progress is visible as read-only status without task editing |
| done | `ai/parity-control-power-surfaces` | controls/tests/docs | control-local `Ctrl+P` command palette | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed | none | `Ctrl+P` and the accessible fallback open a control-scoped palette, including with composer focus |
| done | `ai/parity-control-power-surfaces` | controls/tests/docs | prompt and shell history | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed | binary attachment replay intentionally excluded | normal and shell drafts can be recalled/restored safely within one session |
| done | `ai/parity-control-power-surfaces` | controls/tests/docs | decision/approval review surface | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed | none | current-session pending/recent interactions are inspectable without policy changes |
| partial | design + implementation agent | core/controls/tests/docs | message group rails plus deterministic runtime-backed work-span collapse | core/control grouping tests plus build/full test where feasible | current runtime events do not identify final-output boundaries without guessing, so collapse is intentionally blocked | message group rails and optional boundary contract landed; collapse remains disabled until runtime/upstream can provide complete boundaries |
| done | implementation agent | docs | docs updates for landed contracts/behavior | docs review during integrated merge | none | current-state/control-contract/product-boundary/repo-map/upstream notes match implementation truth |
| done | implementation agent | solution | full validation | `dotnet build OpenCodeAvalonia.sln` passed; `dotnet test OpenCodeAvalonia.sln` passed with Core `9`, Runtime `51`, Controls `102`, and SampleHost `7` | none | all implementation passes end-to-end validation |

## Planning Pass Validation Notes
- The upstream submodule was initialized inside this task worktree for read-only verification.
- Upstream `use-session-commands.tsx`, `prompt-input/submit.ts`, `prompt-input/history.ts`, `session.status`, `GET /session/{sessionID}/todo`, `todo.updated`, and todo dock files were inspected for behavior evidence.
- Current Core/Runtime/Controls/SampleHost code and tests were inspected for likely seams and validation coverage.
- No product code was changed during this planning pass.

## WP12 Implementation Notes
- Branch/worktree: `ai/parity-transcript-workspans` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-transcript-workspans`.
- Implemented safe message-group work: one normalized `OpenCodeMessage` remains one top-level group, ordered child blocks preserve actual part order, adjacent text/markdown coalesces only before a non-text part intervenes, text/code copy actions are block-local, and diagnostics/retry stay at the group footer.
- Added the optional `OpenCodeTranscriptWorkBoundary` / `IOpenCodeTranscriptWorkBoundarySession` contract shape for deterministic future collapse.
- Stop condition hit for runtime-backed collapse: the current runtime can observe submissions, message/part updates, `session.status`, and `session.idle`, but it cannot identify a final output message as a runtime fact without static transcript guessing. No heuristic collapse was implemented.
- Validation passed: `dotnet build OpenCodeAvalonia.sln`, focused core contract tests, focused transcript controls tests, full controls tests, and `dotnet test OpenCodeAvalonia.sln` with Core `8`, Runtime `44`, Controls `86`, and SampleHost `6`.

## Integrated Coordinator Validation Notes
- Final integrated validation passed: `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`.
- Latest integrated test counts: Core `9`, Runtime `51`, Controls `102`, SampleHost `7`.
- Integration fixed one grouped-transcript binding issue so tool-detail external-open buttons keep `ToolDetail` source context instead of reusing file-part context.
- The transcript resize test now asserts the center-visible anchor strategy used by the control implementation, allowing the same or adjacent realized message when host resize changes variable-height item boundaries.
