# 2026-04-25 CLI UI Parity Nuance Review Plan

## Goal
Identify user-visible CLI/TUI parity nuances that still matter for OpenCodeAvalonia's reusable control and lightweight sample host, outside the code-duplication domain.

This is a research and documentation-only pass. It does not implement product features, add ADE shell features, or target OpenCode Desktop as the product shape.

## Executive Summary
- The highest-impact parity gap is still lazy new-session lifecycle: upstream interactive clients can be runtime-ready before an upstream session exists, then create and bind the session on first prompt, slash runtime command, or `!` shell submission. OpenCodeAvalonia currently creates a blank session during built-in startup.
- The second major gap is action availability nuance. OpenCodeAvalonia has normalized runtime actions, but upstream gates `/share`, `/unshare`, `/compact`, `/undo`, `/redo`, and `/fork` on active session id, visible user messages, share state, revert cursor, model availability, and policy/config.
- Composer parity is mostly strong, but command submissions currently carry selected file mentions and not all attachment chips; richer prompt-part construction, command template resolution, and file mention semantics should not grow into a local clone of upstream app code.
- The current control boundary remains right: use normalized runtime routes/events/contracts, keep the control as one active-session operator surface, and keep shell navigation, editors, browsers, terminals, file trees, provider/auth configuration, and command management outside the reusable control.
- The next likely implementation plan should promote lazy new-session lifecycle plus session-action disabled metadata before deeper upstream seam work.

## Source Inputs
- `AGENTS.md`
- `docs/playbooks/agent-dispatch-prompt-standard.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/repo-map.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-25-cli-parity-deduplication-plan.md`
- `plans/2026-04-25-power-user-control-roadmap-plan.md`
- `plans/2026-04-25-slash-runtime-action-parity-plan.md`
- `plans/2026-04-25-composer-suggestions-above-input-plan.md`
- `plans/2026-04-25-inline-run-indicator-plan.md`
- local upstream OpenCode submodule under `upstream/opencode`
- six read-only subagent research tracks covering upstream behavior, current behavior, lifecycle states, composer UX, host boundary, and backlog synthesis

## Assumptions And Boundaries
- Upstream CLI/TUI/app code is behavior evidence only, not implementation material to port.
- CLI/TUI parity should be expressed through normalized runtime contracts, the single-session reusable control, host bridge events, or lightweight sample-host demonstrations.
- Host shell surfaces, embedded editors/viewers/browsers/terminals, provider auth/configuration UI, command-file management, and multi-session routing doctrine stay outside the reusable control boundary.
- Any future upstream work must be generic and platform-neutral.
- The existing anti-duplication plan remains authority for route-first implementation gates. This review adds UI/use-case nuance and backlog prioritization.

## Subagent Coverage
| Track | Scope | Status | Key output |
| --- | --- | --- | --- |
| Upstream CLI/TUI behavior inventory | Upstream docs, app/TUI, CLI, server routes, agents, commands, permissions | completed | Cataloged first-submit session creation, prompt/shell/command submit behavior, runtime actions, permissions, child sessions, keybindings, and shell-level commands |
| Current control/host behavior inventory | `src`, `samples`, `tests`, docs, active plans | completed | Classified current matches, partial matches, intentional differences, tests, and top current gaps |
| Interaction and lifecycle nuance review | State/action matrix across pre-session, ready, running, pending, faulted, compacted, shared, reverted, forked, reset | completed | Identified lazy lifecycle, action disabled metadata, question precedence, active-run queue, share/revert metadata, and selector gating risks |
| Composer and command UX review | Slash commands, built-ins, aliases, `@`, attachments, `!`, keyboard, draft restore, error recovery | completed | Found command attachment forwarding, unknown slash semantics, draft restore, and prompt-part seam opportunities |
| Host-boundary review | Product-vs-sample-vs-host ownership for parity items | completed | Reaffirmed reusable control boundary and listed rejected shell/ADE scope |
| Backlog synthesis review | Existing plan coverage and non-duplicate future backlog | completed | Prioritized lazy lifecycle, composer prompt-part audit, command preview seam, event/snapshot seams, tool descriptors, and sample guardrails |

## Behavior Matrix
| CLI/TUI behavior | Upstream source of truth | Current OpenCodeAvalonia behavior | Parity state | Owner | Suggested next classification |
| --- | --- | --- | --- | --- | --- |
| Startup/new session | Upstream prompt submit creates a session when no route session id exists: `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:317-383`; session route family in `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts` | Built-in runtime startup loads capabilities, then immediately creates or attaches a session in `OpenCodeRuntimeSession.InitializeAsync`: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:138-181` | gap | runtime + control + sample wording | design-needed implementation |
| First prompt submit | Upstream validates model/agent, creates session if needed, then calls prompt flow: `submit.ts:300-390`, `submit.ts:557-569`; server route `/:sessionID/prompt_async`: `session.ts:890-928` | Control requires an active ready session and runtime posts to `/session/{SessionId}/prompt_async`: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1847-1888`; `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:196-255` | partial | runtime + control | runtime/control |
| Runtime slash commands | Runtime command registry route `GET /command`: `upstream/opencode/packages/opencode/src/server/routes/instance/index.ts:183-205`; command route `/:sessionID/command`: `session.ts:930-967` | Runtime loads `/command`, control executes unknown non-built-in slash input as runtime command: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2114-2170`; `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1849-1862` | partial | runtime + control | needs design for unknown raw slash semantics |
| Slash built-in actions | Upstream app exposes session actions with slash names and disabled gates: `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx:359-423`; runtime routes include summarize, fork, share, revert, unrevert | Control built-ins `/compact`, `/summarize`, `/undo`, `/redo`, `/fork`, `/share`, `/unshare` execute through `IOpenCodeRuntimeActionSession`, not upstream `/command`: `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:263-287`; `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:590-611`; `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:2400-2437` | partial | runtime + control + host policy | runtime/control |
| Share/unshare | Upstream copies existing link, hides when sharing disabled, enables unshare only when share URL exists: `use-session-commands.tsx:175-221`, `use-session-commands.tsx:359-379`; routes `session.share` and `session.unshare`: `session.ts:432-528` | Current result can carry `ShareUri`, actions are marked policy-sensitive, but action availability does not yet know share URL/config state: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2327-2358`; `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:273-287` | gap | runtime + host policy + control display | needs design |
| Undo/redo | Upstream aborts active run if needed, reverts previous user message before the revert cursor, restores prompt parts, and redos through revert/unrevert cursor logic: `use-session-commands.tsx:289-331`; routes `session.revert` and `session.unrevert`: `session.ts:1002-1065` | Current undo picks last user message id from visible messages; redo calls `/unrevert` coarsely: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:590-621` | gap | runtime | upstream seam or runtime metadata |
| Compact/summarize | Upstream requires selected model and visible user messages: `use-session-commands.tsx:333-350`, `use-session-commands.tsx:407-413`; route `session.summarize`: `session.ts:533-574` | Runtime sends model payload when available; action option lacks no-message disabled metadata: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:595-600`, `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2086-2097` | partial | runtime + control | runtime/control |
| Fork and child sessions | Upstream fork route and child route: `session.ts:138-166`, `session.ts:369-397`; keybind docs define child navigation: `upstream/opencode/packages/web/src/content/docs/keybinds.mdx:31-34`, `agents.mdx:123-130` | Runtime parses child refs and fork result; control raises `SessionNavigationRequested`; sample host owns reset/reopen navigation: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:608-623`; `docs/reference/control-contract.md:80` | mostly match | host bridge + sample host + runtime | sample-only proof + tests |
| Agent selection and `@agent` | Upstream agents doc defines primary agents and subagents, Tab cycling, and `@` mentions: `upstream/opencode/packages/web/src/content/docs/agents.mdx:18-39`, `agents.mdx:111-130`; route `/agent`: `index.ts:206-227` | Primary agent picker, mentionable agents, and structured `OpenCodePromptAgentMentionPart` are implemented: `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:190-194`; `docs/reference/control-contract.md:77`, `control-contract.md:100` | match | runtime + control | keep |
| `@file` mentions and attachments | Upstream file route `/find/file`: `upstream/opencode/packages/opencode/src/server/routes/instance/file.ts:44-80`; app request builder handles absolute path, URL encoding, line ranges, context comments, images: `build-request-parts.ts:91-201` | Runtime uses `/find/file`; control creates file parts for selected mentions and attachments; slash command invocation currently only forwards file mention parts: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1847-1888`; `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:543-556` | partial | control + runtime + possible upstream seam | quick win plus upstream seam |
| `!` shell command | Upstream app shell path calls `session.shell` and restores draft on failure: `submit.ts:436-452`; route `/:sessionID/shell`: `session.ts:968-999` | Control supports one-shot leading `!`; runtime posts to `/session/{SessionId}/shell`; no embedded terminal: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1865-1868`; `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:511-540` | mostly match | runtime + control | runtime/control after lazy lifecycle |
| Keyboard behavior | Upstream keybind docs include Enter submit, modified Enter newline, Escape interrupt, Ctrl+G cancel popover, Tab agent cycle, child navigation, history keys: `keybinds.mdx:29-64`, `keybinds.mdx:98-118`, `keybinds.mdx:137-155` | Composer suggestions support selected row, Up/Down, Tab/Enter apply, Escape/Ctrl+G dismiss, modified Enter newline; control does not claim global leader key shell behavior: `docs/reference/control-contract.md:77` | partial by design | control + host shell | control for local keys, rejected for global shell keys |
| Approvals and questions | Permission docs define allow/ask/deny and once/always/reject: `permissions.mdx:14-19`, `permissions.mdx:171-180`; question routes are separate in upstream server | Composer-contained approvals exist; questions render in a separate card; host bridge routing is opt-in: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:461-496`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:532-544`; `docs/reference/control-contract.md:69` | partial | control + host bridge | control design-needed for question precedence |
| Tool activity/results | Upstream tool messages and app/TUI summaries are behavior evidence; future tool display descriptors are a known seam candidate: `docs/architecture/upstream-opencode-investigation.md:198-205` | Control renders active tool chips, collapsible tool details, tool-only role, and patch progress visibility; host tool override remains deferred: `docs/reference/control-contract.md:123-125`, `docs/reference/control-contract.md:184-188` | mostly match | runtime + control | upstream seam later |
| Compaction markers and recall | Upstream models compaction events/parts: `docs/architecture/upstream-opencode-investigation.md:85-100`; archived range retrieval remains route-shaped seam candidate | Control renders markers and has capability-gated read-only recall; built-in runtime uses route-shaped `/compacted_range` only when supported: `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:252-261`; `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:574-588` | partial | upstream seam + runtime + control | upstream seam-needed |
| External opens | Upstream app shell separates platform `openLink`/`openPath`: `docs/architecture/upstream-opencode-investigation.md:49-63` | Control raises host external open requests; sample delegates through OS/default handlers; no embedded browser/editor: `docs/reference/control-contract.md:84`, `docs/architecture/product-boundary.md:68` | match | host bridge + sample host | keep |
| Session list/new/tabs/app shell | Upstream TUI/app has session list, tabs, terminal panel, file open, MCP/model dialogs, theme/sidebar/status commands: `use-session-commands.tsx:383-587`; `keybinds.mdx:12-64` | Control intentionally remains one active session and sample host stays lightweight/debug-oriented: `docs/architecture/product-boundary.md:72-105`, `docs/reference/control-contract.md:80` | rejected | host shell | do not pursue in control |

## Ordered Parity Gaps And Subtle Mismatches

### 1. Lazy New-Session Lifecycle
User impact: Starting a new conversation currently creates an upstream blank session immediately, which can create session history noise and make session-only actions look available before upstream interactive clients would allow them.

Upstream evidence:
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:317-383` treats no route session id as a new session, then creates and seeds the session at submit time.
- `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts:890-928` exposes the prompt route once a session id exists.

Current repo evidence:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:138-181` starts the sidecar, loads capabilities, then creates or attaches a session.
- `plans/2026-04-25-cli-parity-deduplication-plan.md:144-158` already names lazy lifecycle as a recommended implementation slice.

Owner and future shape:
- Owner: runtime + control + sample host wording.
- Shape: add runtime-ready/no-active-session state for new conversations, keep eager attach/resume for `ExistingSessionId`, and create/bind the upstream session on first prompt, runtime command, or one-shot shell command that needs a session.
- Implementation class: `runtime`, `control`, `sample host`, `needs design`.

Tests:
- Runtime test that `StartAsync`/initialization loads capabilities without an active session id for new conversations.
- Runtime tests that first prompt, selected runtime command when valid, and `!` shell create and bind a session before dispatch.
- Runtime/control tests that existing-session attach and autosave restore remain eager where required.
- Control tests that session-only actions are hidden or disabled before session creation.
- Sample-host test/wording that Start means runtime/control initialization, not blank session creation.

### 2. Session-Only Action Availability Metadata
User impact: `/share`, `/unshare`, `/compact`, `/undo`, `/redo`, and `/fork` can look usable based only on capability presence, while upstream disables them using session id, visible user messages, share URL, revert cursor, model, active run, and config/policy.

Upstream evidence:
- `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx:359-423` gates share/unshare/undo/redo/compact/fork.
- `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx:289-331` implements undo/redo cursor behavior.

Current repo evidence:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:273-279` already has `DisabledReason` on runtime actions.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2086-2097` creates all action options without state-specific disabled reasons.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:2400-2437` filters suggestions by `IsDisabled` only.

Owner and future shape:
- Owner: runtime supplies action options with current disabled reasons; control renders disabled/hides according to feature policy; host policy can further constrain share/unshare.
- Shape: normalized action availability should include active session existence, user-message count, share URL/config state, revert cursor, selected model availability, run-state restrictions, and host-policy-sensitive display.
- Implementation class: `runtime`, `control`, `host bridge`, `needs design`.

Tests:
- Runtime tests for every action's disabled reason across no session, no messages, shared, unshared, reverted, unreverted, no model, and active run states.
- Control tests that slash suggestions suppress or mark disabled rows consistently and exact slash built-ins throw friendly errors when disabled.
- Host/sample tests that share/unshare do not silently open or copy externally without host policy.

### 3. Command Submission Attachment Forwarding
User impact: A user can attach files/images to the composer, then run a slash runtime command and likely lose attachment chips because the current command invocation forwards only selected file mention parts.

Upstream evidence:
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:455-476` sends image file parts with `session.command`.
- `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts:930-967` accepts `SessionPrompt.CommandInput`.

Current repo evidence:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1849-1862` builds command `FileParts` from `BuildComposerMentionParts(text)` only.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1878-1887` does include attachments for normal structured prompt submission.

Owner and future shape:
- Owner: control maps composer attachments into normalized command file parts; runtime posts them through existing command route mapping.
- Shape: reuse existing `OpenCodePromptFilePart` mapping for command `FileParts`, preserving file/image data URLs and filenames without creating a file tree/viewer.
- Implementation class: quick win in `control` + `runtime` tests.

Tests:
- Control test that `/command args` plus picked/pasted image and file chips creates an `OpenCodeCommandInvocation` with all file parts.
- Runtime test that command file parts map to upstream-compatible `parts` payload.
- Negative test that `!` shell command does not treat attachments as terminal stdin unless a future runtime contract explicitly supports that.

### 4. Draft Clearing, Attachment Restore, And Error Recovery
User impact: Upstream restores the user's prompt on shell/command send failure; OpenCodeAvalonia clears the composer after awaited `SubmitComposerInputAsync`, but selected runtime-action suggestions clear the draft before async action execution and can lose context on failure.

Upstream evidence:
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:408-425` defines clear/restore helpers.
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:436-483` restores on shell and command failures.

Current repo evidence:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1831-1844` clears text, attachments, and suggestions after composer submission returns.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:2538` executes selected runtime actions through UI action flow that does not carry an explicit composer transaction.

Owner and future shape:
- Owner: control.
- Shape: make composer submissions transactional across prompt, command, shell, and selected built-in action paths; preserve or restore draft text, attachments, and mode/suggestion state on failures.
- Implementation class: `control`, `needs design` for exact selected-action draft policy.

Tests:
- Failure tests for prompt submit, runtime command, shell command, and selected `/compact`/`/share` built-ins preserving or restoring draft and attachment chips.
- Success tests that draft clears exactly once after accepted dispatch.

### 5. Question-Pending Composer Precedence
User impact: Pending questions are an active operator input in upstream interaction. In OpenCodeAvalonia questions currently render above the composer while normal text entry remains visible/enabled because only approvals hide the text box.

Upstream evidence:
- Upstream app composer-region code treats permission/question panels as composer-region inputs, and permissions/questions are explicit runtime request types.
- `upstream/opencode/packages/web/src/content/docs/permissions.mdx:171-180` defines approval outcomes.

Current repo evidence:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:461-496` renders a separate question card.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:532-582` hides the text box only for approval through `HasNoPendingApproval`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1754-1763` disables composer entry only for pending approval, not pending question.

Owner and future shape:
- Owner: control + host bridge semantics.
- Shape: make pending question the active composer input or otherwise block normal prompt submission while a question is pending, matching the approval pattern more closely without requiring host dialogs.
- Implementation class: `control`.

Tests:
- Control tests that normal prompt submit and slash suggestions are unavailable during pending question.
- Control tests that answer/reject question actions remain focused and reset-aware.
- Host bridge tests for opt-in question routing continue to pass.

### 6. Unknown Raw Slash Semantics And Command Resolution Preview
User impact: Upstream app checks whether a slash command exists before routing to `session.command`; otherwise the text can proceed through normal prompt behavior. OpenCodeAvalonia currently treats any raw slash shape that is not a built-in as runtime command invocation.

Upstream evidence:
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:455-485` looks up `customCommand` before calling `session.command`.
- `upstream/opencode/packages/web/src/content/docs/commands.mdx:105-211` documents command templates, arguments, shell-output injection, and file references owned by upstream command semantics.

Current repo evidence:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1849-1862` calls `ExecuteCommandAsync` for any parsed slash command that is not an exact built-in action.
- `docs/reference/control-contract.md:190-198` leaves host slash command execution design-only and says raw `/name` remains runtime-owned until an explicit host executor exists.

Owner and future shape:
- Owner: control + runtime contract.
- Shape: explicitly decide whether unknown raw `/name` is a runtime submit, normal prompt, or disabled row; do not infer host command behavior. Add an upstream command-resolution preview seam before rich validation or template previews.
- Implementation class: `needs design`, `upstream seam`.

Tests:
- Control/runtime tests for unknown `/notacommand args` policy.
- Future preview seam tests proving the runtime, not Avalonia, resolves templates, placeholders, model/agent override, subtask behavior, and disabled/policy metadata.

### 7. File Mention URL, Line Range, MCP Resource, And Draft-To-Parts Semantics
User impact: Basic `@file` parity exists, but upstream prompt-part construction handles absolute path normalization, URL encoding, selected line ranges, context comments, agent sources, and image attachment shape. Growing local parsing risks semantic drift.

Upstream evidence:
- `upstream/opencode/packages/app/src/components/prompt-input/build-request-parts.ts:91-201` builds text, file, context, agent, and image request parts.
- `upstream/opencode/packages/opencode/src/server/routes/instance/file.ts:44-80` exposes `/find/file`.

Current repo evidence:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:543-556` uses `/find/file`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1847-1888` builds mention/attachment parts locally.

Owner and future shape:
- Owner: short-term control/runtime hardening; long-term generic upstream compose seam.
- Shape: audit current emitted payloads, harden obvious URL/path cases, and propose a generic `compose/draft-to-parts` route or SDK helper if parity would otherwise require cloning upstream app logic.
- Implementation class: `docs-only` audit first, then `upstream seam` if warranted.

Tests:
- Tests for spaces in Windows paths, folders, quoted mentions, unselected typed mentions, line-range syntax, and data URL attachments.
- Future seam tests that Avalonia delegates prompt-part resolution instead of implementing upstream parsing rules.

### 8. Share/Unshare Host Policy And Copy/Open Behavior
User impact: Sharing can expose data externally. Upstream has config-disabled behavior, copy-existing-link behavior, and success/failure toasts. A reusable control should surface policy and link information without silently owning clipboard, open, or organization policy.

Upstream evidence:
- `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx:175-221` handles share/unshare and copy behavior.
- `use-session-commands.tsx:359-379` hides share commands if config sharing is disabled and disables unshare without a URL.

Current repo evidence:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:273-287` marks share/unshare host-policy-sensitive and can carry `ShareUri` in the result.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:2327-2358` parses `ShareUri` when route output includes it.

Owner and future shape:
- Owner: runtime metadata + host policy + control display.
- Shape: carry share disabled reason, current share URL, and policy sensitivity through runtime action options; let hosts decide copy/open/link display policy.
- Implementation class: `host bridge`, `runtime`, `control`, `needs design`.

Tests:
- Runtime tests for share URL/config-derived disabled reason.
- Control tests that share result is visible but no clipboard/open side effect happens unless host policy supplies one.
- Sample-host optional proof that logs or displays share link without becoming canonical shell UI.

### 9. Revert Cursor And Undo/Redo Prompt Restoration
User impact: Upstream undo/redo is not just route invocation. It tracks a revert cursor and restores prompt parts from the reverted user message. OpenCodeAvalonia's current normalized state is too coarse for exact parity.

Upstream evidence:
- `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx:289-331` uses `info()?.revert?.messageID`, visible user messages, and extracted prompt parts.

Current repo evidence:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:600-601` maps undo/redo to last user message and `/unrevert`.
- `plans/2026-04-25-slash-runtime-action-parity-plan.md:24` records redo as coarse-grained because normalized revert cursor metadata is not yet present.

Owner and future shape:
- Owner: runtime first, possibly upstream seam if route/event state does not expose cursor/prompt parts coherently.
- Shape: normalize revert cursor and reversible prompt parts; restore draft on undo only when safe and representable.
- Implementation class: `runtime`, `upstream seam`.

Tests:
- Runtime parser tests for revert cursor state and action availability.
- Control tests that undo restores draft parts when available and leaves a visible notice when not.
- Redo tests for cursor advance versus full unrevert behavior.

### 10. Active Run Follow-Up Queue And Run-State Mutation Gating
Promotion note, 2026-05-28: this item is no longer future-only. The user explicitly promoted active-run follow-up steering to the RC route, and the local implementation record now lives in `plans/2026-05-03-rc-prioritization-plan.md`.

User impact: Upstream can queue follow-up drafts depending on app state. OpenCodeAvalonia disables submit while running but leaves text editing enabled and has not designed follow-up queue semantics.

Upstream evidence:
- `upstream/opencode/packages/app/src/components/prompt-input/submit.ts:427-432` supports queued follow-up drafts for existing sessions.
- `upstream/opencode/packages/web/src/content/docs/keybinds.mdx:29`, `keybinds.mdx:155` describe interrupt/cancel behavior.

Current repo evidence:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1754-1763` keeps text box enabled when `AllowUserInput` and no approval, while submit is gated by view-model state.
- 2026-05-28 local implementation adds a distinct prompt-only active-run follow-up path and keeps ordinary `SubmitPromptAsync(...)` ready-only; linux-x64 selected-sidecar proof passed through `Risk=RuntimeSidecar`, while broader Windows/current-RID WU11 release evidence remains later.

Owner and future shape:
- Owner: control + runtime for prompt-only follow-up; host-owned/client-owned queue policy remains out of scope unless explicitly promoted.
- Shape: explicit route-first follow-up/steering, not a local queue; do not silently adopt upstream queue wording without tests and host-policy implications.
- Implementation class: `control`, `runtime`, linux-x64 selected-sidecar proof recorded; broader Windows/current-RID WU11 evidence remains later.

Tests:
- Control tests for active-run text editing, submit disabled/enabled state, stop behavior, and no accidental prompt dispatch while running.
- Future queue tests only after a deliberate queue contract exists.

### 11. Sample-Host Child Navigation Proof Coverage
User impact: Product boundary is correct, but a future maintainer could regress sample-host child navigation or turn it into control-owned routing if tests do not make the delegation pattern durable.

Upstream evidence:
- Child-session navigation belongs to upstream interactive shell keybindings and route/session metadata: `upstream/opencode/packages/web/src/content/docs/agents.mdx:123-130`; `session.ts:138-166`.

Current repo evidence:
- `docs/reference/control-contract.md:80` states child sessions raise host navigation requests.
- `samples/OpenCodeAvalonia.SampleHost` demonstrates reset/restart around `ExistingSessionId` according to current-state docs, while sample tests primarily cover composition/config/external opens.

Owner and future shape:
- Owner: sample host + control tests.
- Shape: keep real navigation in sample host, but prove it stays delegation around one control instance rather than product shell doctrine.
- Implementation class: `sample host`, quick test win.

Tests:
- Sample-host test for handling `SessionNavigationRequested`, updating `ExistingSessionId`, and calling reset/restart without adding control tabs.
- Negative control test that the control does not switch sessions internally when it raises navigation request.

### 12. Tool Display Descriptors
User impact: Current tool visibility is strong, but friendly display text and summaries can drift as upstream tools, MCP tools, and custom tools evolve.

Upstream evidence:
- Existing investigation lists generic tool display descriptors as a likely seam: `docs/architecture/upstream-opencode-investigation.md:198-205`.

Current repo evidence:
- `docs/reference/control-contract.md:123-125` describes current control-owned tool-detail visibility and patch-progress derivation.

Owner and future shape:
- Owner: upstream/runtime seam + control fallback.
- Shape: prefer generic upstream tool display metadata over per-tool Avalonia formatting growth.
- Implementation class: `upstream seam-needed`, later priority.

Tests:
- Runtime parser tests for display descriptor fields.
- Control tests that descriptor-first display works while unknown tools fall back to generic details.

### 13. Event Transport And Coherent Session Snapshot
Supersession: session-scoped event cursor replay is no longer retained as an OpenCodeAvalonia-owned roadmap/gap item. Keep the factual current transport posture and route only coherent session snapshot work from this historical review.

Upstream evidence:
- Existing investigation and dedup history listed session-scoped filtered events and a session control snapshot as minimal seam candidates: `docs/architecture/upstream-opencode-investigation.md:198-205`; `plans/2026-04-25-cli-parity-deduplication-plan.md:97-108`. Current routing keeps only snapshot-style reduction from that pair unless upstream later ships stable replay as a new external capability.

Current repo evidence:
- Current-state docs describe best-effort session-filtered SSE, local filtering, unfiltered fallback, polling fallback, refresh coalescing, and stable snapshot behavior.

Owner and future shape:
- Owner: runtime/upstream seam.
- Shape: propose a session control snapshot route, preserving fallback behavior for older sidecars; do not route future work toward session-scoped event cursor replay from this historical plan.
- Implementation class: `upstream seam-needed`.

Tests:
- Runtime tests for filtered event subscription, reconnect, snapshot initialization ordering, and fallback when the route is unavailable.

### 14. Compaction Recall Availability
User impact: Users can see compaction boundaries today; archived recall should only appear when the runtime can retrieve real archived ranges.

Upstream evidence:
- `docs/architecture/upstream-opencode-investigation.md:142-155` records the route-shaped archived-range seam.

Current repo evidence:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:252-261` models compacted ranges.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:574-588` uses a route-shaped recall method.

Owner and future shape:
- Owner: upstream seam + runtime + control.
- Shape: keep recall capability-gated; add generic archived-range retrieval upstream if sidecar support is absent.
- Implementation class: `upstream seam-needed`.

Tests:
- Runtime unsupported-capability fallback tests.
- Control tests that recall affordance is hidden without support and renders read-only ranges with support.
- Upstream route tests if a sidecar/source change adds archived range retrieval.

## Do Not Pursue
These items may exist in CLI/TUI/app behavior but would violate the reusable control boundary or harden shell doctrine if shipped as control features.

| Item | Why not |
| --- | --- |
| OpenCode Desktop/app-shell parity as a target | The product target is a reusable control/framework foundation, not upstream desktop shell cloning |
| Porting upstream `packages/app`, TUI command-palette code, or desktop shell code into `OpenCodeAvalonia.Controls` | Violates route-first/semantic-reference-only rules and creates duplicated UI logic |
| Embedded terminal for `!` | `!` remains one-shot runtime-owned shell execution; control must not become a terminal emulator |
| Product file tree, editor, browser, diff viewer, or general file viewer | Host-owned shell/tool surfaces, not control boundary |
| Control-owned tabs, session router, back stack, or child-session keybinding doctrine | Host owns multi-session routing; control raises navigation requests only |
| Global leader-key or whole-app keybinding map | Upstream TUI keybindings conflict with desktop editing and host shell shortcuts; keep only contextual composer/control keys |
| Provider auth/configuration UI, MCP/skill/custom-tool management, command-file management, organization policy UI | These are host/upstream configuration concerns, not reusable single-session operator UI |
| Host tool override/control mediation through slash commands or samples | Explicitly deferred v1 seam and outside current host slash command design |
| Faking compaction recall, share state, revert cursor, or command resolution from visible transcript only | Runtime truth must come from upstream route/event/metadata or a generic seam |
| Making the sample host the architecture authority | The sample host can demonstrate delegation and navigation, but must stay replaceable and non-authoritative |

## Needs Design Before Implementation
| Topic | Design question | Owner |
| --- | --- | --- |
| Lazy runtime-ready/no-session lifecycle | How should session id, autosave, event loop, capabilities, first command/shell dispatch, and sample wording behave before first session creation? | runtime + control + sample |
| Runtime action availability metadata | Which exact normalized facts drive `DisabledReason`, and which policy-sensitive states must be host-overridable? | runtime + control + host |
| Unknown raw slash command behavior | Should unknown `/name` be runtime-owned error, normal prompt text, or disabled until selected from suggestions? | control + runtime |
| Host slash command executor | How should selected host commands differ from raw runtime slash commands, and how do host failures appear without pretending to be OpenCode output? | host bridge + control |
| Active-run follow-up queue | Should active-run typing queue follow-ups, remain draft-only, or be disabled? | control + runtime |
| Question composer precedence | Should question handling move into the composer surface like approvals, and how should host bridge routing interact? | control + host bridge |
| Share/unshare policy | How are share disabled config, current share URL, clipboard/open behavior, and host organization policy represented? | runtime + host bridge |
| Revert cursor/draft restore | Which upstream state should be normalized so undo/redo can restore prompt parts without guessing from transcript? | runtime + upstream seam |
| Composer draft-to-parts seam | What generic route or SDK helper can resolve text, attachments, selected files, line ranges, agent mentions, and comments? | upstream seam + runtime |
| Command resolution preview | What preview contract exposes template resolution, placeholders, model/agent override, disabled reason, and subtask behavior? | upstream seam + runtime |
| Session snapshot reduction | Which generic snapshot shape reduces adapter logic without coupling to Avalonia? | upstream seam + runtime |

## Candidate Future Features
| Candidate | Category | Why it is next-useful | Existing coverage to avoid duplicating | Likely proof |
| --- | --- | --- | --- | --- |
| Lazy new-session lifecycle parity | design-needed implementation | Highest user-visible mismatch and prerequisite for correct action gating | `plans/2026-04-25-cli-parity-deduplication-plan.md:144-158` | Runtime/control/sample tests for runtime-ready/no-session and first-submit creation |
| Runtime action disabled metadata | quick win after lifecycle design | Makes landed slash built-ins match upstream availability nuance | `plans/2026-04-25-slash-runtime-action-parity-plan.md` | Runtime action matrix tests and control suggestion disabled/hide tests |
| Slash command attachment forwarding | quick win | Fixes likely current loss of attachment chips when running runtime commands | Current composer attachment support in `docs/reference/control-contract.md:75-77` | Control/runtime command payload tests |
| Composer prompt-part duplication audit | docs-only first | Cheap way to decide whether an upstream compose seam is needed | `plans/2026-04-25-cli-parity-deduplication-plan.md:122-132` | Review matrix plus targeted payload tests for high-risk cases |
| Unknown raw slash command policy | design-needed | Prevents accidental behavior drift before host commands are added | `docs/reference/control-contract.md:190-198` | Control/runtime tests for unknown raw slash behavior |
| Draft/attachment restore transaction | quick win/design-needed | Prevents operator input loss on failed commands/actions | Current async error routing in `docs/reference/control-contract.md:83` | Failure and success-path composer transaction tests |
| Question composer precedence | quick win/design-needed | Makes question pending state clearly block prompt input like upstream operator flow | Existing question UI and bridge tests | Controls tests for pending question gates |
| Sample-host child navigation proof tests | sample-only | Locks the host-owned navigation example without adding shell doctrine | `docs/reference/control-contract.md:80`; `docs/architecture/product-boundary.md:102-103` | SampleHost tests for reset/restart against `ExistingSessionId` |
| Command resolution preview | upstream-seam-needed | Enables richer command UX without cloning command template logic | `plans/2026-04-25-cli-parity-deduplication-plan.md:133-143` | Upstream helper/route tests plus runtime/control preview tests |
| Session snapshot | upstream-seam-needed | Reduces startup ordering duplication and race risk | `plans/2026-04-25-cli-parity-deduplication-plan.md:159-168` | Runtime tests for coherent snapshot and fallback |
| Tool display descriptors | upstream-seam-needed | Keeps new upstream/MCP/custom tools readable without per-tool Avalonia updates | `plans/2026-04-25-cli-parity-deduplication-plan.md:170-180` | Descriptor parser/rendering tests |
| Compacted range retrieval | upstream-seam-needed | Enables real recall without faking from visible transcript | `plans/2026-04-25-power-user-control-roadmap-plan.md:133-160` | Upstream route/runtime/control recall tests |
| Model variant/default metadata review | design-needed | Avoids re-deriving selector defaults from incomplete provider fields | `plans/2026-04-25-cli-parity-deduplication-plan.md:107` | Runtime selector metadata tests |
| Permission/question/share policy declaration | design-needed | Helps embedded hosts present policy-sensitive behavior without assuming CLI run-mode defaults | `plans/2026-04-25-cli-parity-deduplication-plan.md:106` | Contract/runtime/control tests for policy metadata |

## Documentation Notes
- `docs/architecture/current-state.md` should mention this review so future parity prompts find it.
- `docs/architecture/repo-map.md` should list this plan under current docs/plans.
- `docs/architecture/product-boundary.md` can use one additional boundary sentence clarifying that CLI/TUI parity is accepted only when it strengthens the reusable single-session operator surface, not OpenCode Desktop/app-shell parity.
- No public control contract changed in this pass; `docs/reference/control-contract.md` should not be changed until lifecycle/action/command behavior changes are implemented.

## Validation
- Validation for this pass is source/docs review plus six read-only subagent research tracks.
- `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` were intentionally not run because this pass changed only documentation and did not change source or tests.

## Research Checklist
| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | subagent 1 | `upstream/opencode` CLI/TUI/app/runtime docs/source | upstream CLI/TUI behavior inventory | read-only report | none | user-visible behavior, gating, defaults, and errors are inventoried |
| completed | subagent 2 | `src`, `samples`, `tests`, docs, active plans | current control/host behavior inventory | read-only report | none | matches, partial matches, differences, and gaps are classified |
| completed | subagent 3 | upstream behavior plus current lifecycle/contracts | interaction and lifecycle nuance review | read-only report | none | action visibility/enabled state across session states is reviewed |
| completed | subagent 4 | composer source, tests, docs, upstream prompt/command code | composer and command UX review | read-only report | none | slash, mentions, attachments, shell mode, keys, drafts, and recovery are reviewed |
| completed | subagent 5 | product boundary docs, sample host, contracts | host-boundary review | read-only report | none | each parity item has an owner or rejection rationale |
| completed | subagent 6 | existing plans/docs plus backlog | backlog synthesis review | read-only report | none | recommendations avoid duplicates and are categorized for later planning |
| completed | coordinating agent | `plans`, `docs/architecture` | durable synthesized review | source/docs review | none | matrix, ordered gaps, do-not-pursue, design-needed, and candidate future features are captured |
