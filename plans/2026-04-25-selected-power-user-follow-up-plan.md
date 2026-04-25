# Selected Power User Follow-Up Plan

## Goal
Replan the selected power-user work that was not implemented by the completed power-user roadmap, using the current `origin/dev` implementation as the baseline.

This plan must not reclassify already-landed work as pending. Runtime-backed compact/undo/redo/fork/share/unshare actions, child-session navigation requests, existing-session attach, compaction recall, composer suggestion hardening, lazy new-conversation lifecycle, and host slash-command design are current repo truth.

## Source Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-25-power-user-control-roadmap-plan.md`
- `plans/2026-04-25-cli-ui-parity-nuance-review-plan.md`
- `plans/2026-04-25-cli-ui-residual-parity-implementation-plan.md`
- current code in `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, and `samples/OpenCodeAvalonia.SampleHost`

## Current Implementation Baseline
- The control already has `/`, `@`, and `!` composer suggestions with explicit selected rows, contextual keyboard handling, metadata rows, and file-search loading/empty/error rows.
- Runtime-backed actions are already normalized through `OpenCodeRuntimeActionKind`, `OpenCodeRuntimeActionOption`, `OpenCodeRuntimeActionResult`, and `IOpenCodeRuntimeActionSession`.
- The control exposes runtime-backed actions as slash-first control built-ins: `/compact`, `/summarize`, `/undo`, `/redo`, `/fork`, `/share`, and `/unshare`.
- Child sessions are already normalized through `OpenCodeSessionReference`, `OpenCodeSessionNavigationRequest`, `IOpenCodeSessionNavigationSession`, `OpenCodeChildSessionMessagePart`, and `SessionNavigationRequested`.
- The sample host already demonstrates host-owned existing-session navigation by resetting and restarting one embedded control against `OpenCodeRuntimeConfiguration.ExistingSessionId`.
- Compaction recall is already normalized through `OpenCodeCompactionRangeReference`, `OpenCodeCompactedTranscriptRange`, `IOpenCodeCompactionRecallSession`, and capability-gated control rendering.
- The built-in runtime can start new conversations in runtime-ready/no-session mode and lazily create the upstream session on first prompt, runtime slash command, or one-shot shell command.
- Existing-session attach currently means opening an already-known/upstream-existing session id through `OpenCodeRuntimeConfiguration.ExistingSessionId`; it is useful for child/subagent navigation, fork-result navigation, host session history, and live reconnect if the host UI dies while the background runtime/session remains available. It is not the same as snapshot restore from disk.
- Approvals are composer-contained by default, while questions still render in a separate card above the composer in current XAML.
- `OpenCodeExternalOpenRequest` currently carries only `Kind`, `Target`, and optional `Title`; message/source correlation exists in some view-model paths but is not part of the public external-open request contract.
- There is no control-local command palette model, no prompt history model, no compact decision/approval review surface, and no normalized read-only task/todo progress contract.
- `plans/2026-04-25-transcript-message-group-layout-plan.md` covers one-message-to-one-group transcript presentation. It does not cover the newly clarified work-span collapse UX that groups intermediate work between a user prompt and final assistant output.

## Selected Scope Still Not Implemented
- Control-local command palette for one active control instance.
- OpenCode-aligned prompt history.
- Compact decision/approval review affordance near the composer controls.
- Prompt-to-output work-span collapse for intermediate assistant/tool/reasoning activity, split on compaction boundaries.
- Read-only runtime task/todo progress surface.
- Richer external-open request context for host policy, audit, and routing.

## Explicitly Superseded From The Old Selection
- Compact, undo/redo, and fork are not pending baseline work anymore; only refinements to availability, cursor accuracy, or policy behavior should be handled by later parity work.
- Child-session navigation requests are not pending baseline work anymore; only additional navigation polish or sample proof gaps should be handled by later work.
- Share/unshare were not selected in the stale roadmap, but are already implemented as runtime-backed actions and should be treated as current state, not removed in this plan.
- Compaction recall was not selected in the stale roadmap, but is already implemented and should stay current state as a capability-gated fallback for archived/unavailable ranges. It should not be treated as the primary compaction UX.
- Lazy lifecycle was not selected in the stale roadmap, but is already implemented and should stay current state.

## Main-Thread Convergence Notes
- Power users still need a real command palette. Composer `/`, `@`, and `!` affordances are not enough because OpenCode-style usage also has a `Ctrl+P` command-list/palette path for control/app actions.
- The command palette should be parity-oriented but control-scoped: it should invoke control-local actions and normalized runtime-backed actions without becoming a global ADE shell palette.
- Compaction recall caused confusion because CLI-style behavior generally keeps pre-compaction transcript visible. The primary UX should not be "fetch old compacted content" when the content is already in the transcript.
- The desired compaction-related UX is work-span collapse: the user sees their prompt, a compact one-line "work was done" section for intermediate activity, and the final answer/output.
- If compaction happens between the prompt and final answer, it splits the intermediate work into multiple collapsed spans and also leaves a visible non-collapsed `Compacted` separator row between those spans. The default visible shape becomes prompt, `Working`, `Compacted`, `Working`, final output. Expanding the second `Working` span should show the compaction output/summary first, followed by the work that happened after that compaction boundary.
- Existing-session attach should be explained as opening a known/live upstream session id. Its main current use is host-owned child/subagent/fork navigation around one embedded control, with secondary use cases for host session history and live reconnect when the background runtime survives a host UI crash.

## Boundary Guardrails
- Keep every item scoped to one reusable `OpenCodeControl` instance unless a host explicitly wires host-owned behavior around it.
- Do not add a global ADE shell command palette, top-level navigation system, tabs, file tree, editor, browser, terminal, or workspace manager.
- Do not create host-side tool override/control mediation.
- Keep runtime-owned execution behind normalized contracts; use upstream CLI/TUI/app code as behavior evidence only, not code to port.
- Keep sample-host proof points demonstrative and replaceable.
- Keep public contracts optional and capability-gated so host-provided sessions can implement the subset they support.

## Work Package 1: Control-Local Command Palette
Status: implementation-ready after final shortcut choice.

Scope:
- Add a command-palette model for control-local actions only, separate from raw runtime `/command` execution.
- Include actions that already exist on the control or runtime capability surface: focus composer, cancel active run, retry last turn when available, copy selected/current message if selection exists, open runtime-action commands, and navigation/recall affordances only when capability-backed.
- Reuse the existing command/source vocabulary where possible, but do not ship host command execution as part of this package.
- Keep palette invocation scoped to the control. `Ctrl+P` is the desired parity shortcut when focus is inside the control and not inside a text-editing context that would reasonably own the key; a small toolbar/composer button can exist as an accessible fallback, but it should not replace keyboard-first parity.
- The palette may surface runtime-backed action rows, but those rows must call `IOpenCodeRuntimeActionSession`, not `IOpenCodeCommandSession`.
- Disabled rows must use existing `DisabledReason` metadata or control-local gate explanations.

Validation:
- Controls tests for opening/closing the palette without interfering with composer text editing.
- Controls tests for invoking focus, cancel, retry, and runtime-backed action rows through the correct seams.
- Controls tests proving slash commands still use the composer suggestion path and the palette does not become a global shell command manager.

Stop conditions:
- Stop if shortcut parity requires overriding normal text editing outside a relevant control context.
- Stop if the palette starts pulling in provider/auth/MCP/configuration UI, session tabs, file tree, terminal, or host shell routing.

## Work Package 2: Prompt-To-Output Work-Span Collapse
Status: design-first implementation slice.

Scope:
- Add a transcript presentation model that collapses intermediate assistant/tool/reasoning activity between a user prompt and the final assistant answer/output into one-line expandable work spans.
- The default visible transcript shape for a completed turn should be: user prompt, one collapsed "work was done" row for intermediate activity, and final assistant output.
- If one or more compaction markers occur between the prompt and final output, split the hidden intermediate activity into multiple work spans at those compaction boundaries.
- Render a visible non-collapsed `Compacted` separator row at each compaction boundary between collapsed `Working` rows, so the default shape can be prompt, `Working`, `Compacted`, `Working`, final output.
- When expanding a post-compaction `Working` span, show the compaction output/summary as the first expanded item, followed by the work that happened after that compaction boundary.
- Keep the content in the transcript; this is presentation collapse/expand over visible normalized messages, not compaction recall or archived-range retrieval.
- Preserve active approvals/questions and other required operator inputs outside collapsed spans while they need action.
- Keep final assistant output visible by default and avoid hiding the answer inside a collapsed work span.
- Treat `plans/2026-04-25-transcript-message-group-layout-plan.md` as related but insufficient: that plan groups parts within one message, while this package groups intermediate work across a prompt-to-output turn.

Validation:
- Controls tests for prompt, collapsed work span, final output ordering on a completed turn.
- Controls tests for compaction splitting work into multiple spans, rendering a visible `Compacted` separator outside the collapsed spans, and showing the compaction summary first when the later span is expanded.
- Controls tests that active approval/question UI remains visible and actionable instead of hidden inside a collapsed span.
- Scroll/follow tests proving collapsed and expanded spans preserve bottom-follow and off-bottom reading stability.

Stop conditions:
- Stop if the runtime cannot reliably identify final output boundaries from current normalized messages and session state.
- Stop if the implementation requires changing core `OpenCodeMessage` semantics instead of adding a control-layer presentation projection.
- Stop if the UI hides required operator decisions or final assistant output by default.

## Work Package 3: Prompt History
Status: research-first implementation slice.

Scope:
- Research upstream OpenCode CLI/TUI prompt history behavior before implementation. Confirm navigation keys, multiline draft behavior, edit behavior, busy-state behavior, reset/session scope, and whether history is persisted or session-local.
- Add a control-owned prompt history buffer for submitted user prompts in the built-in composer path.
- Include plain prompt submissions and structured prompt submissions with text; do not try to faithfully reconstruct binary clipboard attachments from history in the first pass.
- Preserve current draft text while browsing history and restore it when the operator exits history navigation without selecting a prior prompt.
- Do not record approval/question responses, shell commands, or runtime action commands as normal prompt history unless upstream behavior explicitly supports a combined history.
- Keep history scoped to one control/session boundary for the first pass unless upstream evidence strongly supports persisted workspace history.

Validation:
- Controls tests for Up/Down or chosen history shortcuts on empty draft, non-empty draft, multiline draft, edited recalled draft, submitted draft, reset, and busy session.
- Controls tests that prompt attachments are not silently replayed from history unless represented safely as text/file prompt parts.
- Docs update with the exact upstream behavior evidence and any intentional deviations.

Stop conditions:
- Stop if upstream behavior is materially different across CLI/TUI/app and no clear reusable-control choice exists.
- Stop if persisted history would require host-owned privacy/storage policy decisions.

## Work Package 4: Decision And Approval Review Surface
Status: design then implementation.

Scope:
- Add a compact composer-adjacent review affordance for pending and recent approval/question interactions.
- Place it near the existing `Attach`/composer control row only if it does not crowd provider/model/agent controls; otherwise use a compact icon/button inside the composer surface.
- Use current normalized `PendingApproval`, `PendingQuestion`, `ApprovalRequested`, and question events as the first data source.
- Add control-owned recent interaction records only for the current active control/session; do not claim durable audit history.
- Keep approval/question execution semantics unchanged: composer-contained handling by default, `HostBridge` only when `RoutePendingRequestsToHostBridge` is explicitly enabled.
- Include enough recent context for operators to see what was allowed, rejected, dismissed, or answered during the active session.

Validation:
- Controls tests for pending approval/question visibility in the review surface.
- Controls tests for recent interaction recording after allow-once, always-allow, reject, question submit, and question dismiss.
- Controls tests proving `HostBridge` routing precedence and reset-aware cancellation remain unchanged.

Stop conditions:
- Stop if the surface becomes a compliance/audit product, host approval-policy editor, or auto-accept toggle.
- Stop if recent records require persisting sensitive tool arguments without an explicit storage/privacy decision.

## Work Package 5: Read-Only Runtime Task Progress
Status: upstream-metadata-gated research slice.

Scope:
- Identify whether the current pinned OpenCode sidecar exposes stable task/todo/subtask progress metadata through events, message parts, tool metadata, or routes.
- If stable metadata exists, add normalized read-only task progress contracts under `OpenCodeAvalonia.Core` and runtime parsing under `OpenCodeAvalonia.Runtime`.
- Render task progress as a compact read-only transcript-adjacent or status-adjacent surface, not as a task manager.
- Treat child-session/subagent references and task progress as related but distinct: navigation requests open sessions; task progress summarizes current work state.
- Keep editing, reordering, assigning, or completing tasks out of scope.

Validation:
- Runtime tests for parsing representative upstream task/todo payloads.
- Controls tests for empty, active, completed, failed, and unsupported task-progress states.
- Docs update explaining the upstream source of truth or deferring implementation if no stable source exists.

Stop conditions:
- Stop if upstream exposes only freeform text with no stable identifiers or status fields.
- Stop if implementation would require inventing local task semantics or scraping assistant prose.
- Stop if the UI starts becoming a project/task-management product surface.

## Work Package 6: Richer External-Open Context
Status: small contract-hardening slice.

Scope:
- Extend `OpenCodeExternalOpenRequest` with optional source/correlation fields such as session id, message id, message part id when available, tool call id, source surface, and display context.
- Preserve the existing `Kind`, `Target`, and `Title` constructor shape if feasible through additive properties or overload-friendly record evolution.
- Populate the new context from transcript file/link actions, message-level open actions, markdown links, tool metadata when available, and sample-host delegated opens.
- Keep host policy/routing ownership outside the control; the control only supplies context.
- Update `IOpenCodeHostBridge.OpenExternalAsync(...)`, public events, sample host logs, and tests to prove the context flows without double-handling.

Validation:
- Core tests for additive request shape and backward-compatible construction if feasible.
- Controls tests for transcript file/link, message action, and markdown/code external-open requests carrying source context.
- Sample-host tests for logging/delegating external opens with context and preserving exact `http`/`https` URL classification.

Stop conditions:
- Stop if richer context would require exposing raw upstream runtime objects.
- Stop if context fields imply the host must embed an editor/browser/viewer.

## Docs And Contract Updates Required During Implementation
- Update `docs/reference/control-contract.md` for any new public event payload, capability, model, method, or lifecycle behavior.
- Update `docs/architecture/current-state.md` when each package lands.
- Update `docs/architecture/product-boundary.md` if command palette, decision review, task progress, or external-open context could be mistaken for shell/product authority.
- Update `docs/architecture/upstream-opencode-investigation.md` if prompt history or task-progress research changes known upstream source-of-truth notes.
- Add a decision note before making any command palette host extension, persisted prompt history, durable approval audit, or task-editing surface public.

## Checklist
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, tests, docs | deliverable: control-local command palette over already-normalized control/runtime actions | verification: controls tests plus `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` | blocker: final shortcut/context choice | done-when: `Ctrl+P` plus accessible fallback invokes a control-scoped palette without becoming a global shell command manager
- [ ] status: pending | owner: design + implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, tests, docs | deliverable: prompt-to-output work-span collapse with compaction boundary splitting | verification: controls scroll/grouping tests plus full build/test | blocker: final-output boundary detection | done-when: users see prompt, collapsed work row(s), and final output by default, with compaction summaries first in expanded post-compaction spans
- [ ] status: pending | owner: research + implementation agent | file scope: upstream research, `src/OpenCodeAvalonia.Controls`, tests, docs | deliverable: OpenCode-aligned prompt history | verification: upstream notes plus controls tests | blocker: upstream behavior confirmation | done-when: history navigation handles draft preservation, multiline prompts, reset, and busy-state behavior predictably
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, tests, docs | deliverable: compact decision/approval review surface | verification: controls tests | blocker: recent-record privacy scope | done-when: pending and recent interactions are inspectable without changing host-bridge approval policy
- [ ] status: pending | owner: research agent | file scope: upstream research, `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, tests, docs | deliverable: read-only task progress if upstream metadata is stable, or explicit defer note if not | verification: runtime/control tests or documented no-go | blocker: upstream stable metadata availability | done-when: task progress is visible as read-only status without inventing local task semantics
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, `samples/OpenCodeAvalonia.SampleHost`, tests, docs | deliverable: richer external-open context | verification: core/control/sample tests plus full build/test | blocker: contract compatibility choice | done-when: host external-open callbacks receive source context without raw upstream objects or embedded viewer assumptions

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Planning Validation
- Current branch was updated by merging `origin/dev` into `ai/power-user-control-plan` inside the assigned worktree.
- Merge conflicts were resolved by preserving current `origin/dev` implementation truth and moving stale selected-but-unimplemented scope into this follow-up plan.
- No product code was changed during this planning pass.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `7`, Runtime `44`, Controls `85`, SampleHost `6`.
- Follow-up discussion addendum locked in `Ctrl+P` as desired command-palette parity, clarified compaction recall as secondary to work-span collapse, captured existing-session attach use cases, and added prompt-to-output work-span collapse as a selected follow-up package.
- Compaction separator addendum clarified that compaction should appear as its own visible `Compacted` line outside collapsed `Working` spans, with the post-compaction span expansion starting with the compaction output/summary.
