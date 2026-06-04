# Control Contract

This document captures the current host-facing contract for the reusable Avalonia control.

## Core Rule
Host apps should be able to consume one black-box control without needing raw OpenCode runtime objects or a directly managed session object for the normal embedding path.

An internal or advanced session adapter may still wrap a CLI client, agent runtime, local service, remote service, or other black-box implementation. The public control contract should not assume one canonical ADE shell or business workflow above that adapter.

The public integration surface should stay small and evented. A custom ADE should be able to subscribe to control signals, provide inputs, and handle external actions without the control embedding editors, browsers, or viewers itself.

If upstream OpenCode code needs new integration seams, those seams should live at a generic runtime or session layer rather than inside Avalonia-specific code. The goal is to keep fork diff disciplined while still enabling a clean supported integration and future non-Avalonia controls.

See `docs/reference/transcript-projection.md`, `docs/reference/accessibility-acceptance.md`, `docs/reference/compatibility-versioning.md`, and `docs/reference/release-readiness.md` for current transcript rendering, pre-release quality, compatibility, and packaging posture.

## Boundary Summary For Quick Decisions

| Concern | Current owner |
| --- | --- |
| One active operator session presentation, transcript, composer, status, cancellation, approvals/questions display, diagnostics, and control-local affordances | `OpenCodeControl` under `src/OpenCodeAvalonia.Controls` |
| Normalized contracts, messages, capabilities, approvals/questions, snapshots, navigation references, and host-facing DTOs | `src/OpenCodeAvalonia.Core` |
| Sidecar resolution/startup, HTTP/SSE transport, shared leasing, route parsing, snapshots/autosave, catalog/session mechanics, and runtime-owned session lifecycle | `src/OpenCodeAvalonia.Runtime` |
| Shell layout, tabs/panes, workspace chrome, storage/retention policy, approval policy, provider/account UX, credentials, editors, browsers, file viewers, terminals, and business workflow | Downstream host app; bundled samples may illustrate shell layout only and must delegate editor/browser/viewer/terminal surfaces outward |
| Debug/proof one-control loop | `samples/OpenCodeAvalonia.DebugHost` |
| Zellij-style host-owned sample layout proof | `samples/OpenCodeAvalonia.ZellijSampleHost` |

Rejected boundaries remain rejected here too: do not create `SampleOrchestration`, embed editor/browser/file-viewer/PTY surfaces in `OpenCodeControl` or bundled sample hosts, expose managed built-in sidecar endpoint/auth/process internals, or add host tool-control/provider-credential ownership without an explicit future decision.

## Current Public Contract Snapshot
This snapshot is the current implementation authority for host-facing control/runtime behavior. Detailed transcript rendering and compaction projection rules live in `docs/reference/transcript-projection.md`. Later sections labeled as planned or forward-looking are design notes, not public API promises; if a planned name conflicts with this snapshot, this snapshot wins.

Current public control inputs on `OpenCodeControl`:
- `StartupMode`, defaulting to `OpenCodeControlStartupMode.Automatic`. `Automatic` is the normal bare-control path: the control resolves a workspace, starts the built-in runtime in the background after visual attachment, and lets the first prompt/command await that startup. `HostManaged` preserves the explicit host startup path for DebugHost, Zellij SampleHost panes, and advanced hosts that own startup/retry policy.
- `WorkspacePath`, defaulting to the user's home directory when available and the current directory as a fallback. It is used by the automatic built-in startup path when `RuntimeConfiguration` is not supplied and is displayed/edited in the session menu workspace section.
- `RuntimeConfiguration` with `WorkspacePath` required and optional `ExistingSessionId`, `CreateSessionOnStart`, `RestoreLatestAutosaveOnStart`, `SessionTitle`, `ServerEndpoint`, `ServerWorkspacePath`, `AcquisitionKind`, `ExecutionTarget`, `Hostname`, `Port`, `PureMode`, `PreferredAgent`, and `PreferredModel`. `AcquisitionKind` distinguishes built-in current-RID, managed WSL, and external endpoint acquisition; `ExecutionTarget` carries non-secret target metadata such as WSL distro/authority and Linux workspace path without exposing runtime-owned endpoint/auth/process details. External endpoint acquisition requires `ServerEndpoint`, and WSL distro targets require either managed WSL acquisition or an external endpoint. Control startup preflight requires local/current-RID and advanced external endpoint workspace paths to exist on the host, but for managed WSL it validates the public WSL target shape and leaves Linux directory/provisioning proof to the runtime.
- `StorageRoot` for the built-in runtime-owned persistence root when the host wants product-owned snapshot files inside an approved location
- `PersistenceOptions` for host-owned enablement, autosave, and retention settings on the built-in path
- `Session` for the retained advanced escape hatch, still public and marked `EditorBrowsable(Advanced)` but explicitly preview/deferred and mutually exclusive with built-in startup in one active instance
- `HostBridge`
- `RoutePendingRequestsToHostBridge`, defaulting false, for hosts that explicitly want `HostBridge` to own pending approval/question decisions instead of the built-in composer-contained UI
- `AllowUserInput`
- `PlaceholderText`
- `HeaderTitle`, an optional fixed toolbar title; when set, it overrides session-provided/generated title display and is passed to the built-in runtime session creation path so upstream OpenCode's title agent does not replace it
- `HeaderContent`
- `ToolbarContent`, an optional host primary action slot rendered at the right edge of the one-line built-in toolbar
- `ToolbarDetailContent`, an optional host detail slot rendered in the built-in session menu/details surface
- `DiagnosticsEnabled`
- `FeatureToggles` for built-in agent picker, model picker, variant picker, slash commands, agent mentions, file mentions, shell commands, child sessions, runtime actions, read-only task progress, markdown, reasoning, compaction markers, compaction recall, diagnostics, and message-action visibility

Public Avalonia property-system baseline for `OpenCodeControl`:

| Property | Classification | Property model rationale |
| --- | --- | --- |
| `RuntimeConfiguration` | Built-in runtime startup contract input | `DirectProperty` because the value is read by lifecycle methods and is not a style/default visual. |
| `StartupMode` | Built-in startup choreography selector | `DirectProperty` because it gates lifecycle behavior and is not styleable UI state. |
| `WorkspacePath` | Automatic built-in startup workspace input | `DirectProperty` because it is startup/session configuration and menu state, not a theme default. |
| `Session` | Advanced host-provided session escape hatch | `DirectProperty` because assignment validates mode compatibility and immediately binds/unbinds session state. |
| `StorageRoot` | Built-in runtime persistence contract input | `DirectProperty` because it is startup configuration, not a visual default. |
| `PersistenceOptions` | Built-in runtime persistence contract input | `DirectProperty` because it normalizes `null` to disabled options and is consumed by startup behavior. |
| `HostBridge` | Host integration contract input | `DirectProperty` because assignment resets host-bridge await/handled state and resynchronizes pending requests. |
| `RoutePendingRequestsToHostBridge` | Host interaction routing contract input | `DirectProperty` because assignment resets routing state and resynchronizes approvals/questions. |
| `AllowUserInput` | Control behavior gate | `DirectProperty` because assignment resynchronizes session state and affects submit gating. |
| `PlaceholderText` | Visual text input with control-owned state side effects | `DirectProperty` remains acceptable for the current RC because assignment reapplies composer/startup property state; there is no current style/defaulting need that justifies converting it to a `StyledProperty`. |
| `HeaderTitle` | Fixed title/layout contract input | `DirectProperty` remains acceptable for the current RC because assignment resynchronizes title state and also feeds built-in runtime session creation as a fixed title override; it is not just a theme default. |
| `HeaderContent` | Host content slot | `DirectProperty` because assignment updates the header presenter content and visibility; hosts provide content explicitly rather than through control styling. |
| `ToolbarContent` | Host content slot | `DirectProperty` because assignment updates the toolbar presenter content and visibility; hosts provide content explicitly rather than through control styling. |
| `ToolbarDetailContent` | Host content slot | `DirectProperty` because assignment updates the detail presenter and menu-section visibility; hosts provide content explicitly rather than through control styling. |
| `DiagnosticsEnabled` | Control diagnostics behavior gate | `DirectProperty` because assignment resynchronizes transcript/capability presentation and is not a visual default. |
| `FeatureToggles` | Control feature-surface behavior gate | `DirectProperty` because assignment normalizes `null` to defaults and resynchronizes transcript/capability presentation. |
| `HasRecordedUserMessage` | Read-only transcript-derived state output | Read-only `DirectProperty` because it is derived state raised by the control, not a host-styleable input. |

No current public `OpenCodeControl` Avalonia property is a pure styleable visual default. `PlaceholderText`, `HeaderTitle`, and the host content slots are the closest candidates, but current behavior gives them contract or side-effect semantics. Keeping them direct avoids changing source/binary property-field types or introducing new styling promises before a concrete RC need exists.

Current public control outputs on `OpenCodeControl`:
- `ActiveSessionId`, which is `null` while the built-in runtime is initialized but no upstream conversation exists, and becomes non-null after the runtime creates or attaches an active session. Hosts should treat it as correlation/status data for the current control instance, not as a control-owned session router.
- `CurrentRunTarget`, a read-only snapshot of the active session's current `OpenCodeRunTarget` when capabilities expose a current provider/model/variant, plus the current primary agent when available. On the built-in runtime path, exact-session restore hydrates this current target from explicit host/user preference first, then latest valid restored/live message metadata, then current capabilities, then provider default fallback. Stale message metadata is not exposed as an executable target. It is policy-neutral current-control state for host UI affordances; hosts remain responsible for workspace, tab, or future-pane default policy built from it.
- `HasRecordedUserMessage`, a read-only indicator that becomes true only after the active transcript contains an actual recorded user message and returns false when the active conversation is cleared

Current public control methods:
- `StartAsync(...)`
- `ResetAsync()`
- `ShutdownAsync()`, a terminal close/disposal lifecycle path for host app shutdown that cancels control-owned startup, resets control state, waits for in-flight startup serialization, and disposes control-owned sessions without timeout-based abandonment
- `SubmitPromptAsync(string text)`
- `SubmitPromptAsync(string text, IReadOnlyList<OpenCodePromptAttachment> attachments)` when the active session supports structured prompt submissions
- `SubmitPromptAsync(OpenCodePromptSubmission submission)` when a host or future built-in composer surface already has normalized structured prompt parts such as file mentions or agent mentions
- `SubmitActiveRunFollowUpAsync(OpenCodePromptSubmission submission)` for explicit prompt-only follow-up/steering while an existing run is active; ordinary `SubmitPromptAsync(...)` remains ready-state gated
- `StageContextAsync(OpenCodeStagedContext context)` as an advanced `EditorBrowsable(Advanced)` provider-only/custom-artifact seam when the active session and selected custom runtime artifact support staging context for the next manual prompt; unsupported runtime artifacts must fail closed instead of editing the draft, submitting a prompt, or fabricating transcript diagnostics. This is not the normal sample/debug context path. Sessions can additionally implement `IOpenCodeStagedContextStatusSession` so the control can show pending staged byte/token estimates after successful staging.
- `AppendVisibleContextAsync(OpenCodeVisibleContext context)` when the active session supports visible conversation/history append. The built-in runtime uses the OpenCode `POST /session/{sessionID}/message` route with `PromptInput.noReply = true` through the validated custom sidecar path, creates or attaches an active session, appends a visible user/history message, leaves the composer alone, does not raise `PromptSubmitted`, and does not start an assistant run. Unsupported runtime artifacts must fail closed rather than falling back to hidden staging, composer mutation, fake transcript facts, or official sidecars.
- `SetDraftText(string text)`
- `GetDraftText()`
- `AppendDraftText(string text)`
- `CancelCurrentRunAsync()`
- `RetryLastTurnAsync()`
- `FocusComposer()`
- `SetAgentAsync(string agentName)` when the active session supports primary agent selection
- `ExecuteCommandAsync(OpenCodeCommandInvocation invocation)` when the active session supports runtime slash commands
- `ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation)` when the active session supports one-shot shell commands
- `ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action)` when the active session supports runtime-backed actions such as compact, undo/redo, fork, share, or unshare
- `ExecuteRuntimeActionAsync(OpenCodeRuntimeActionInvocation invocation)` for runtime-backed actions that need a normalized invocation context such as a fork source message id
- `RecallCompactedRangeAsync(OpenCodeCompactionRangeReference reference)` when the active session and selected runtime artifact support read-only compaction recall; missing runtime routes must fail closed rather than reconstructing archived ranges from visible transcript shape.
- `SetModelAsync(OpenCodeModelSelection selection)`
- `SetVariantAsync(string? variant)`
- `ExportSessionSnapshotAsync()` when the active session supports snapshots
- `ImportSessionSnapshotAsync(...)` when the active session supports snapshots

Current public control events:
- `PromptSubmitted`
- `StartupRequested`, raised when the unstarted/reset startup overlay affordance is activated so a host that owns pane/session bookkeeping can call its normal startup path
- `RecordedUserMessageStateChanged`, raised when `HasRecordedUserMessage` changes after transcript synchronization
- `CancelRequested`
- `SessionStateChanged`
- `MessageInvoked`
- `ApprovalRequested`
- `ExternalOpenRequested`
- `SessionNavigationRequested`, raised when a child-session or fork affordance asks the host to navigate to another session; the control does not switch sessions by itself
- `ErrorRaised`

Current event behavior notes:
- `OpenCodeSessionChangeKind` is now a `[Flags]` change set. A single `OpenCodeSessionChangedEventArgs.Kind` value may report multiple changed lanes such as `Transcript | Approval | State`, and consumers should use flag checks rather than assuming exactly one lane.
- `OpenCodeSessionChangeKind.Title` reports session title updates separately from status changes; the built-in control uses it to refresh the toolbar title without treating title changes as transcript rebuilds.
- Public `OpenCodeControl` events are raised on `Dispatcher.UIThread`, so Avalonia host subscribers can update UI directly from those callbacks. Fire-and-forget lifecycle/error notifications that originate on a background thread are posted to the UI dispatcher instead of blocking the caller; awaited public async methods continue awaiting their event delivery before completing.
- `DebugHost` live diagnostics use friend-only/internal control and runtime snapshot seams plus debug-host-owned DTOs. Those diagnostics are a debug/proof aid for live transcript projection bugs, not a stable public `OpenCodeControl` host API and not a host tool-control seam.
- `ApprovalRequested` is edge-triggered for both pending approvals and pending questions; refreshes of the same pending request id do not re-raise the event.
- When `HostBridge` is set, it remains the handler for external opens and the control does not also invoke the OS default opener. `ExternalOpenRequested` stays available as a notification path, and `OpenCodeExternalOpenRequestedEventArgs.HandledByHostBridge` identifies the explicit bridge path for observers. Without `HostBridge`, a wired `ExternalOpenRequested` subscriber owns the request and suppresses the control-owned default OS open. Accepted external targets default to opening through the OS default app/browser only when neither `HostBridge` nor an `ExternalOpenRequested` subscriber is wired. Approval and question routing to `HostBridge` is opt-in through `RoutePendingRequestsToHostBridge`; otherwise public events plus built-in inline UI remain the host interaction path. Event args expose `HandledByHostBridge` where relevant.
- `MessageInvoked` now covers message/code/tool-field copy and open-external actions raised by the built-in transcript surfaces. Latest-user-turn retry remains available through non-transcript affordances such as the command palette rather than a transcript message button.
- `SubmitPromptAsync(string text)` rejects non-empty prompts when `AllowUserInput` is false, when a question is pending, and unless the active session state is `Ready`; the ordinary public submit methods keep that ready-only contract.
- In `Automatic` mode, the first prompt, runtime slash command, shell command, or runtime action waits for the shared background startup task before capability-dependent parsing/execution. Automatic startup does not set `CreateSessionOnStart`; the upstream conversation is still created lazily by the runtime when the first real operation needs it. Startup failure is surfaced in control state, the workspace menu status, and through `ErrorRaised`; the workspace menu keeps the failure detail actionable by directing the operator to change the workspace before sending again or restart the host after built-in fail-stop. Draft clearing/restoration is transactional against the submitted draft version, so the captured draft is submitted exactly once and newer text typed while startup is pending is preserved.
- `SubmitPromptAsync(string text, IReadOnlyList<OpenCodePromptAttachment> attachments)` allows attachment-only submissions, but requires the active session to implement `IOpenCodePromptSubmissionSession` when attachments are present.
- `SubmitPromptAsync(OpenCodePromptSubmission submission)` uses the same input/state gate. Plain text-only submissions still fall back to `IOpenCodeSession.SubmitAsync(string)`, while attachments or structured `Parts` require `IOpenCodePromptSubmissionSession`.
- `SubmitActiveRunFollowUpAsync(OpenCodePromptSubmission submission)` and the built-in composer active-run `Send` action use the separate `IOpenCodeActiveRunPromptSession` path. It is available only for prompt text/attachments/structured prompt parts while `AllowUserInput` is true, an active session is `Running` or `WaitingForTool`, no approval/question is pending, cancellation remains available, and `OpenCodeSessionCapabilities.SupportsActiveRunPromptFollowUp` is true. The visible primary action label remains `Send` in both ready and active follow-up states so compact Send/Stop rails stay stable. It preserves the draft/attachments on unsupported, pre-accept, HTTP, or sidecar rejection failures. It does not route slash commands, runtime actions, `/new`, one-shot shell commands, staged context, visible context append, or host-owned queue policy through active-run follow-up.
- Accepted active-run follow-up user messages may render a compact `Queued` adornment above the visible user bubble while normalized transcript facts show them behind an unfinished assistant message. The adornment is control projection metadata, not a message part, local queue, queue policy, or provider-consumption signal; it clears when the prior assistant has a normalized completion fact or later assistant activity starts after the follow-up.
- `HasRecordedUserMessage` is transcript-derived, not submit-click-derived: it remains false for runtime-ready or session-created empty conversations and flips only when synchronized messages include a user-role message.
- The built-in composer submits on plain Enter. Shift+Enter and Control+Enter insert a newline instead of submitting.
- The session menu includes a control-owned workspace section for the automatic path, implemented through the reusable `OpenCodeWorkspaceSelector` surface under `OpenCodeAvalonia.Controls`. It shows the current path, supports change/home/browse/apply/cancel affordances, validates that the selected local path exists, preserves an empty edit draft until apply/cancel, and allows switching only before recorded user content and while no startup/submission/workspace operation is in progress. In `HostManaged`, the section is read-only/disabled because the host owns workspace policy.
- Pasting local files or folders into the built-in composer adds attachment chips backed by upstream-compatible `file://` prompt parts. Pasting a clipboard bitmap adds a PNG `data:` attachment. Plain text paste remains text insertion when no file or bitmap data is present.
- The built-in composer also exposes an `Attach` action for file picker selection and accepts drag/drop file attachments when Avalonia exposes file storage items for the platform.
- The built-in composer exposes power-user affordances when the active session advertises support: a compact primary agent selector immediately left of a single compact run-target selector for provider/model/variant, `/` command suggestions and execution through `IOpenCodeCommandSession`, `@` mention insertion for mentionable agents and file/folder search results, and `!` one-shot shell submission through `IOpenCodeShellCommandSession`. The run-target trigger displays the current provider/model/variant display string from session capabilities using `provider · model · variant` grammar and opens an upward in-control picker whose displayed selections are one-way projections of that committed session target. The variant picker prepends a control-private `Default` display row whenever explicit variants are available; that row maps to semantic `null`, displays for omitted/null or stale current variants, and selecting it delegates through `SetVariantAsync(null)` without sending or persisting a literal `Default` variant. Explicit variant rows still delegate through `SetVariantAsync(<variant>)`; no-op picker open/close churn does not clear variants or select another model, and model reapplication preserves the current variant when the target model supports it. It also exposes `/new` as a control-local built-in command for ready control-owned black-box sessions; `/new` delegates to `IOpenCodeConversationLifecycleSession` and clears the active conversation in-process without restarting the initialized runtime/server, matching upstream CLI/TUI `session.new` route-home behavior. Typed slash and shell-looking submissions execute only when the matching capability, feature toggle, optional session interface, and known enabled command/action are exposed; unknown, disabled, unavailable, or argument-bearing runtime-action slash text falls through as a normal prompt. Direct command execution also rejects unknown, disabled, or unsupported commands before reaching the runtime command route. The composer suggestion card stays inside the darker input surface and renders above the draft text box, keeps an explicit selected suggestion, supports contextual Up/Down navigation, Tab/Enter application when applicable, Escape/Control+G dismissal, and Shift/Control/Alt+Enter or Control+J newline insertion.
- Known enabled runtime slash commands show a passive, non-clickable argument hint strip after the command token has arguments. Runtime command submissions forward selected `@file` mention parts plus current attachment chips as file parts; `!` shell submissions do not receive prompt attachments.
- Prompt, active-run follow-up, runtime command, shell command, and selected runtime-action composer submissions are transactional: draft text, attachments, and suggestion state clear only after the selected operation is accepted successfully, and failures preserve the operator's draft and attachment chips while routing errors through the existing error path. Disabled, unavailable, hidden, unknown, or argument-bearing slash text still follows the normal ready-state prompt/fallback transaction rules.
- `Ctrl+P` opens a control-local command palette while focus is anywhere inside the control, including the composer `TextBox`; the session menu exposes an accessible `Command palette...` action for the same surface. Palette rows are limited to current-control actions and capability-backed runtime actions. Runtime-action rows call `IOpenCodeRuntimeActionSession` and never dispatch through slash-command execution, slash commands remain composer-owned through `IOpenCodeCommandSession`, and retry is enabled only when a retryable turn is available.
- The built-in composer keeps a session-local, non-persisted prompt/shell history buffer. Up/Down navigate history only when suggestions are closed and the caret is at the appropriate multiline boundary; the current draft is restored when leaving history navigation. Shell history restores the `!` draft shape, executed runtime slash commands are not replayed from prompt history, and binary clipboard/image attachments are not replayed from history.
- Pending approval/question interactions remain inline in the composer as the current actionable context. Resolved current-session approval/question outcomes are exposed as ephemeral `Recent decisions` rows in the existing session menu instead of piling up above the prompt; while a pending interaction is visible, the composer shows only a one-line hint when prior decisions are available. The records cover allow-once, always-allow, reject, question submit, and question dismiss outcomes only; they do not change `HostBridge` precedence, add auto-accept toggles, persist audit records, or expose host approval-policy editing.
- File mention search is non-blocking and can show loading, empty, and error rows without preventing normal prompt entry.
- The `!` composer path is explicitly one-shot runtime-owned shell execution; the control does not become an embedded terminal emulator.
- Upstream PTY terminal/WebSocket UI is outside the reusable control boundary. It is an interactive console surface like an external editor/browser/viewer, not the LLM/session transport and not the same feature as one-shot `!` shell execution.
- Pending questions now replace normal prompt entry inside the composer input surface, like pending approvals. While a question is pending, normal prompt text entry, prompt attachments, suggestions, and the normal send action are unavailable; Stop remains available when the session can cancel, and question submit/dismiss still call `RespondToQuestionAsync`/`RejectQuestionAsync` or the opt-in host bridge path.
- Child sessions are surfaced through `OpenCodeSessionCapabilities.ChildSessions`, `OpenCodeChildSessionMessagePart`, and `SessionNavigationRequested` events. Fork runtime-action results also raise `SessionNavigationRequested` when the runtime returns a child/fork session reference. Host apps own actual routing, tabs, panes, and catalog UI; the reusable control remains one active session per instance.
- Compaction recall is read-only transcript inspection. Normal transcript UI no longer shows a separate `Show compacted range` button or separate `Compaction` event row. When deterministic compaction-collapse facts are available, represented archived transcript history is hidden from the top-level transcript behind expandable `Compacted - <summary preview>` archive rows. Expanding an archive reveals original compacted normalized messages with the same nested transcript/tool rendering used elsewhere. Row-local runtime recall runs only when the feature toggle is enabled, the active capability/route state is known supported, the row has a valid recall reference, and no safe local archive detail is available; system/protocol compaction machinery by itself is not safe local archive detail. The public `RecallCompactedRangeAsync(...)` method remains read-only: it returns the recalled range to the host without mutating the transcript.
- Current compaction projection keeps separate valid route-backed compactions as separate archive rows, carries each non-latest compaction's real summary and replay/fallback prompt into the following archive when one exists, keeps the latest compaction's summary and replay/fallback prompt as top-level rows, preserves final output visibility, hides represented runtime machinery, and filters raw prompt source/replay/fallback ids by represented semantic projection id rather than same visible text.
- During live compaction, provisional in-progress boundaries may be exposed from explicit compaction marker plus summary-message parent metadata while authoritative `/turns` refresh is stale. Live summary text can overlay stale preview data, compatible provisional compactions merge with still-consistent boundaries, and invalid facts fail closed when no current live compaction candidate exists. Detailed live and deterministic projection rules live in `docs/reference/transcript-projection.md`.
- Runtime-backed actions are optional and capability-gated through `OpenCodeRuntimeActionOption`. Compact, undo, and fork availability follows the upstream visible-message rule by considering only current live user messages before the active revert boundary, not imported snapshot messages, and undo targets the last visible live user message. Fork posts a normalized source `messageID` to the runtime route, using an explicit `OpenCodeRuntimeActionInvocation.SourceMessageId` when supplied and otherwise the last visible live user message; an unknown, imported, or reverted source message id fails closed before posting. `Share` and `Unshare` are policy-sensitive and should be displayed as runtime/host-policy actions rather than silent control-owned shell behavior. The built-in control UX exposes available runtime-backed session actions as slash-first control built-ins (`/compact`, `/summarize`, `/undo`, `/redo`, `/fork`, `/share`, and `/unshare`) while still executing them through `IOpenCodeRuntimeActionSession` instead of upstream `/command`; `/new` is separate from those runtime-backed actions and uses the control lifecycle. Direct runtime-action execution rejects missing or disabled current capability rows before posting the existing local action route mapping.
- `OpenCodeRuntimeActionOption.ShareUri` carries current share state when the runtime knows the active session is already shared. Built-in `/share` asks for confirmation before first publish in the current control instance, copies the returned or existing URL to the clipboard, shows the URL for manual copy if clipboard access fails, and never auto-opens the URL.
- Built-in async UI interaction paths now route submit, keyboard-submit, retry, copy, open, model, and variant failures through `ErrorRaised` instead of surfacing as unhandled UI-thread exceptions.
- External-open URL classification treats only exact `http` and `https` schemes as URLs; accepted non-URL external targets such as files or relative/path-like targets are surfaced as file/external targets for host policy and default OS opening when no host route is wired. Unsafe absolute schemes from Markdown content, such as `javascript:` and `data:`, do not create open affordances. The default OS opener applies a final guard that only accepts the control's known accepted surfaces (`MarkdownLink`, `FilePart`, and `ToolDetail`) and allows only exact `http`/`https` URL requests, `file:` requests, Windows drive paths, and non-absolute relative/path-like targets; unsupported absolute schemes and raw/fallback requests remain inert. When the control is configured for managed WSL, control-owned default OS opening is additionally suppressed for file targets, including Linux paths and `/mnt/<drive>` paths, so host apps must intentionally handle, map, or ignore WSL file opens; managed WSL URL targets may still use the normal URL default route when no host route is wired. `OpenCodeExternalOpenRequest` also carries optional flat context fields (`SessionId`, `MessageId`, `MessagePartId`, `ToolCallId`, `SourceSurface`, and `DisplayContext`) so hosts can route, log, or audit opens without receiving raw runtime objects or embedding viewers.
- Markdown parsing/rendering is an internal Controls-layer implementation detail. Markdig is used behind normalized render items only and is not exposed through public control, Core, runtime, transcript snapshot, or host contracts. Markdown link affordances still raise the existing external-open path only for renderer-accepted `http`, `https`, `file`, or relative/path-like targets, and expose the real target through tooltip/help text and `DisplayContext` so labels cannot hide destinations; unsafe absolute schemes remain visible inert text. If neither `HostBridge` nor an `ExternalOpenRequested` subscriber is wired for an accepted request, the reusable control delegates to the OS default app/browser.
- Markdown rich-selection line/span/link models are also internal to `OpenCodeAvalonia.Controls`. Joined rich prose islands can expose accepted link labels as selectable native text with Ctrl/Cmd-click and context-menu open/copy actions, but no Markdig type, rich token type, or link span model is part of the public Core/control contract.

Current first-wave runtime and session contract shape:
- `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()` is the host-level explicit reset for sidecar startup failure latches. Latches are scoped by acquisition target so managed WSL failures do not poison built-in current-RID startup and different WSL distro targets do not share the wrong fail-stop bucket. The reset does not expose sidecar endpoint/auth/process internals and does not kill currently running healthy leases. Pane-level and sample-host retry/reset affordances should not call it implicitly; sample shells should distinguish recoverable pre-start configuration blocks from actual runtime startup failures before applying fail-stop UX.
- `OpenCodeRuntimeSessionRunner` is the normal reusable runtime-owned lifetime wrapper for one built-in session when a host or sample shell needs session continuity independent of whether an `OpenCodeControl` is currently visible. It composes `OpenCodeRuntime.StartSessionAsync(...)`, exposes the owned `IOpenCodeSession` for the existing `OpenCodeControl.Session` attachment path, treats `Detach()`/`Attach()` as hidden observation state only, and disposes/releases the owned session and sidecar lease only when the runner is disposed. Its hidden notifications are intentionally minimal and de-duplicated: busy-to-ready, busy-to-faulted/error, pending approval/question, and session catalog invalidation while detached. Busy-to-faulted/error dedupe is scoped to one busy cycle, so the same error text in a later busy cycle raises a new hidden notification. It does not implement delete/archive/destructive close semantics, host shell tabs/panes, selected-turn fork behavior, or sidecar security policy.
- `IOpenCodeSession` now includes `SubmitAsync`, `CancelAsync`, `RetryLastTurnAsync`, `SetModelAsync`, `SetVariantAsync`, `RespondToApprovalAsync`, `RespondToQuestionAsync`, and `RejectQuestionAsync`
- `IOpenCodePromptSubmissionSession` is an optional extension for sessions that support structured prompt submissions with text plus `OpenCodePromptAttachment` file/image parts; `OpenCodeRuntimeSession` implements it for the built-in path.
- `IOpenCodeActiveRunPromptSession` is an optional extension for sessions that can persist prompt-only follow-up/steering messages while a run is active without widening ordinary ready-only `SubmitAsync` semantics. `OpenCodeRuntimeSession` implements it through the existing selected sidecar prompt route and fails closed before posting when pending operator state exists, cancellation is unavailable, the active run state is not eligible, or a previous optimistic prompt is still awaiting reconciliation.
- `OpenCodePromptSubmission` now also supports an optional ordered `Parts` list. Existing text plus attachment submission remains supported, while future composer work can preserve upstream-compatible structure through `OpenCodePromptTextPart`, `OpenCodePromptFilePart`, and `OpenCodePromptAgentMentionPart`.
- `IOpenCodeAgentSession`, `IOpenCodeCommandSession`, `IOpenCodeShellCommandSession`, and `IOpenCodeFileMentionSession` are optional extensions for agent selection, runtime slash command execution, one-shot user shell commands, and file mention search. Agent and runtime slash-command discovery comes from `OpenCodeSessionCapabilities.AvailableAgents` and `OpenCodeSessionCapabilities.AvailableCommands`, not separate public list methods.
- `IOpenCodeStagedContextStatusSession` is an optional companion to `IOpenCodeStagedContextSession` for pending staged-context visibility after a successful runtime stage call. It exposes count, UTF-8 byte count, and estimated token count for provider-only context that is waiting to be consumed by the next prompt; it is status metadata only and must not be projected as transcript content or authoritative provider usage. The built-in runtime clears the tracked staged status after prompt submission, explicit staged-context clear, and active-conversation reset.
- `IOpenCodeVisibleContextSession` is an optional extension for appending host/generated context as visible ordinary session history without starting an assistant run. The built-in runtime maps it to the OpenCode `POST /session/{sessionID}/message` route with `noReply = true` through the custom sidecar and immediately merges the returned user message into normalized transcript state. This is the sample/debug context-button path; provider-only `IOpenCodeStagedContextSession` is a separate advanced/source-artifact seam. The old fork-only `/context/history` visible-context route is retired for the selected custom sidecar line.
- `IOpenCodeConversationLifecycleSession` is an optional extension for clearing the current active conversation while preserving the initialized runtime/server. The built-in runtime implements it for `/new` parity by returning to runtime-ready/no-active-session state and relying on existing lazy session creation for the next prompt, runtime slash command, or shell command; `/new` does not restart the sidecar, reacquire a shared lease, or restore workspace autosaves.
- `IOpenCodeSessionCatalogSession` is an optional advanced extension for host-owned catalog/navigation flows. The built-in runtime implements workspace-scoped route-backed catalog reads through `GET /session`, `GET /session/{id}`, and `GET /session/{id}/children`, filters out returned rows that explicitly identify a different workspace/directory, accepts internally proven Windows mapped-drive-to-UNC aliases for those workspace metadata checks, applies local search/limit filtering over retained rows, exposes `OpenCodeSessionCatalogItem` with normalized references, timestamps, share URL/state, and workspace path when the runtime provides them, and raises `SessionCatalogInvalidated` for same-directory or proven mapped-drive/UNC-alias global `session.created`, `session.updated`, `session.deleted`, and directory-bearing `server.connected` events after catalog route support is proven, including catalog-only managed global-event subscription while no active session exists. Directoryless `server.connected` remains global. Direct `ListChildSessionsAsync(id)` fails closed with `NotSupportedException` when the child route is missing or unsupported; active transcript refresh remains resilient and can preserve transcript-discovered child references. It does not synthesize catalog rows from autosaves, persist catalog state in snapshots, implement cursor replay, or route the control to another session by itself. `ExistingSessionId` is host-owned attach/resume by id, wins over latest-autosave recovery on startup, accepts internally proven mapped-drive/UNC alias metadata, and fails closed when returned session metadata explicitly identifies another workspace.
- `IOpenCodeCompactionRecallSession` and `IOpenCodeRuntimeActionSession` are optional extensions for read-only compacted transcript recall and runtime-backed compact/undo/redo/fork/share/unshare actions. Runtime action invocation can carry an optional source message id for selected-turn fork behavior; unsupported session implementations may ignore that context through the default interface method, while the built-in runtime honors it for fork and fails closed when it is not a current live source message. Child-session discovery is capability/model-based through `OpenCodeSessionCapabilities.ChildSessions`; the built-in runtime merges route-backed child rows with child/subtask transcript references and keeps parent/source message/tool-call metadata when present. The control may project runtime actions into private control-local `/` suggestions, but selected built-ins and exact built-in slash submits do not call `IOpenCodeCommandSession`.
- `IOpenCodeTranscriptWorkBoundarySession` is an optional extension for deterministic runtime-backed transcript work boundaries. The built-in runtime now implements it from the custom sidecar's authoritative `GET /session/{sessionID}/turns` route instead of reconstructing prompt spans locally. Route facts are mapped to normalized `OpenCodeTranscriptWorkBoundary` values only after the start message, intermediate ids, compaction boundary ids, final output id, and optional compaction-collapse facts are internally consistent and backed by visible transcript messages. During live compaction summary streaming, the built-in runtime may temporarily publish an incomplete provisional compaction boundary from explicit normalized compaction marker metadata plus the summary message's parent relationship so the control does not fall back to raw rows while `/turns` catches up, and live summary-message text may update the summary text/preview on an existing route-backed compaction boundary without downgrading its final-output, replay, post-compaction, or completion facts. The control hides explicit `compaction_continue`/`compaction_replay` rows, projects real replay prompt content when present before post-summary assistant output, and uses display-only original/source fallback only for complete no-replay boundaries; `compaction_continue` alone never creates an early fake/original prompt. Repeated valid route-backed compaction-collapse facts are de-duplicated by compaction projection identity rather than only by start message, so separate compaction markers can produce separate archive rows even when their hidden source ids overlap. Same-text duplicate replay suppression still waits until the boundary is sufficiently complete. Missing routes disable durable route-backed work-boundary support; malformed or inconsistent route facts fail closed for the current refresh while allowing later valid route responses to recover. The control must not infer collapse ranges from static transcript shape alone.
- A live provisional compaction boundary may exist before summary text is non-blank, but only while the summary message is still the unfinished live tail; once the summary text arrives, that real text replaces the neutral pending preview.
- `IOpenCodeSession` exposes normalized `Messages`, `ToolActivities`, `PendingApproval`, `PendingQuestion`, `Capabilities`, `State`, `StatusText`, and `LastError`
- `IOpenCodeSession.Title` exposes the normalized upstream session title. The built-in runtime normalizes upstream default timestamp titles such as `New session - <timestamp>` to `New session`, updates it from `session.updated` events and refresh reconciliation, and preserves it in stable snapshots when available.
- runtime command failures on submit, cancel, approval response, question response, and question rejection set `LastError`, notify the `Error` lane, force a refresh, and remain `Faulted` only if that refresh cannot recover server state
- Accepted prompt-result failures reported by explicit runtime error events or equivalent terminal error statuses are normalized by the built-in runtime: runtime-owned error text is sanitized and bounded, `LastError` is set, the `Error` lane is notified, the accepted user prompt remains visible, a compact transcript-visible terminal error row is appended through existing text-part metadata, prompt in-flight state is cleared, and the session returns to a recoverable state when no approval/tool/busy state remains. Reattaching an existing idle session whose latest user turn has no terminal assistant output adds a neutral interrupted transcript row instead of fabricating a provider failure, and unblocks subsequent prompt submission. This behavior does not add a public message-part type or host-facing API.
- the built-in managed runtime path uses the automatic shared app/process-level custom sidecar lease manager when `ServerEndpoint` is null. Compatible same-workspace and cross-workspace sessions share one process lease when launch options, acquisition target, selected sidecar identity, and launch environment match; per-workspace lease state keeps reference counts and bootstrap caches, and normal runtime HTTP clients keep `x-opencode-directory` request scoping. Built-in current-RID launches and managed WSL launches are distinct acquisition modes. Managed WSL requires `AcquisitionKind = ManagedWsl` plus a WSL distro `ExecutionTarget` with an absolute Linux workspace path; runtime-owned generated endpoint/auth/process details remain private and ephemeral. Built-in launches are loopback-only (`127.0.0.1`, `localhost`, or `::1`) and use generated internal Basic auth for per-session HTTP requests and the manager-owned `/global/event` stream. Each lease entry owns one synchronized internal `/global/event` hub and fans out parsed `{ directory, payload }` envelopes to active matching `OpenCodeRuntimeSession` subscribers by normalized directory, internally proven Windows mapped-drive/UNC alias, Linux server path for WSL targets, and authoritative uppercase `payload.properties.sessionID`: directory or alias-matched subscribers win first, and if none exists for the same session id the managed hub may deliver that session-scoped event by session id while marking the directory mismatch as tolerated in diagnostics. Same-directory or proven alias session catalog invalidations are also delivered to a catalog-only subscriber after route support is proven when no active session exists. Missing directory is accepted only for `server.connected` and `server.heartbeat`; non-matching session ids, directory-scoped non-session/catalog events, and diagnostic-only sync variants remain isolated by directory and are not broadcast across workspaces. Missing or incompatible `/global/event` fails closed for the managed path and does not silently fall back to `/event`.
- the built-in binary sidecar process starts from a neutral existing local/app-data/home-like directory rather than from the selected workspace. This process CWD is not a workspace identity signal: selected UNC, mapped-drive, and local workspaces continue to be carried by runtime session configuration, per-workspace lease state, and `x-opencode-directory` request scoping so OpenCode can load the correct workspace context and `AGENTS.md`.
- managed WSL launch exports generated credentials through an allowlisted WSL launch environment and does not inherit arbitrary host `WSLENV`. Runtime-owned managed WSL endpoint/auth/process details remain private and ephemeral, and invalid acquisition/target combinations fail closed before sidecar lease acquisition.
- advanced `ServerEndpoint`, direct injected `HttpClient`, and non-managed internal test paths retain the older SSE loop: connect to `/event?sessionID=<active session id>` once an active upstream session exists, keep local current-session filtering for every event, fall back to plain `/event` for that runtime instance when the filtered connection is rejected or fails before any event, and preserve `server.connected` refresh reconciliation plus active-run polling fallback. `ServerWorkspacePath` is an advanced external-endpoint-only override for the server-side workspace path sent in `x-opencode-directory` and used for external endpoint session/catalog/attach workspace matching; it does not affect built-in sidecar launch or lease identity, and supplying it without `ServerEndpoint` still fails closed. Managed WSL uses `ExecutionTarget.WorkspacePath` for the Linux server path instead of public `ServerEndpoint`/`ServerWorkspacePath`. Neither path implements cursor replay, `Last-Event-ID`, persisted events, snapshot cursor state, route-support booleans, or dynamic sidecar support claims.
- the built-in runtime keeps per-session state isolation while holding a reference-counted lease to the selected custom sidecar process. Disposing or resetting one control releases only that control's lease and terminates the process only when it is the last compatible consumer. Advanced `ServerEndpoint` startup bypasses this manager, receives URI-shape validation only, and remains a host-owned external-server trust boundary. No public sidecar manager, global event hub, endpoint lease, PID, binary-path, generated credential, or desktop envelope contract is exposed.
- on Windows, the runtime-owned built-in sidecar process is launched inside private fail-closed Job Object containment before it is allowed to run; Linux/macOS do not yet claim equivalent hard parent-death containment. This does not expose public sidecar endpoint, auth, process, PID, or Job Object handles.
- Hosts may start multiple different `OpenCodeControl` instances concurrently through normal built-in `StartAsync(...)` calls, including the common `Task.WhenAll(...)` host pattern. Runtime-owned shared lease/bootstrap/global-event coordination handles compatible sidecar sharing internally; only concurrent `StartAsync(...)` calls on the same control instance are serialized by that control's lifecycle gate.
- text-bearing message parts now carry explicit `OpenCodeTextFormat`, `IsSynthetic`, and selected safe metadata so markdown and compaction implementation prompts remain structured normalized concerns at the contract boundary
- message metadata can preserve normalized runtime relationship/completion facts such as `ParentMessageId`, `FinishReason`, `CompletedAt`, `IsSummaryMessage`, per-message primary agent, and provider/model/variant selection without exposing raw upstream message objects
- tool message parts preserve optional input, raw detail metadata, and additive display descriptors when the payload or host-provided session exposes those fields, so transcript tool usage can show more than the final summary/output string without exposing a host tool-control seam. `OpenCodeToolMessagePart.DisplayDescriptor` is display-only: it can provide header, title, status text, details, and patch-progress hints, but it does not describe execution, host decisions, mediation, overrides, or tool-control policy.
- `OpenCodeSessionCapabilities` now includes `SupportsMarkdown`, and the built-in runtime/parser path preserves explicit markdown metadata when upstream payloads surface `format`/`markdown` hints while defaulting assistant `text` parts to Markdown when upstream omits those hints
- `OpenCodeSessionCapabilities.AvailableModels` now contains connected-provider models from upstream `/provider.connected` when that field is present, excludes deprecated upstream model rows, and carries provider display names through `OpenCodeModelOption.ProviderName` without exposing raw upstream provider objects.
- `OpenCodeRunTarget` is the narrow normalized read model for an active control/session run target. It combines the current `OpenCodeModelSelection` with an optional current primary agent and does not carry host workspace/default policy.
- `OpenCodeModelOption.ContextWindowTokens` carries optional selected-model context-window metadata when the runtime can parse it from provider model data; the control uses it only to calculate a context-size percentage when token diagnostics are also available.
- Provider/model facts are the only first-RC provider/account/config surface. The built-in runtime reads normalized provider ids/names, model ids/names/display names, variants, context-window/reasoning/current/preferred facts, and message model metadata from OpenCode-owned `/provider` and message/session payloads. It does not expose provider credentials, auth headers, OAuth URLs/codes, access or refresh tokens, account/org identifiers, raw provider config/options/headers/base URLs, `/provider/auth`, OAuth callback/authorize, `/config`, `PATCH /config`, or `/config/providers` as product support. Optional provider/account/config status pass-through is not promoted.
- `OpenCodeSessionCapabilities` now carries additive composer power-user metadata when available: `SupportsAgentSelection`, `SupportsAgentMentions`, `SupportsFileMentions`, `SupportsSlashCommands`, `SupportsShellCommands`, `SupportsActiveRunPromptFollowUp`, `AvailableAgents`, `CurrentAgent`, and `AvailableCommands`. On the built-in runtime path, provider/model, agent, and command rows come from one coherent bootstrap operation over the selected artifact's `GET /provider`, `GET /agent`, and `GET /command` routes. `200` plus valid parse is treated as current supported truth, `404` is unsupported/empty/hidden, and malformed, incompatible, or transient route failures are unknown/empty/hidden with diagnostics. Managed same-key lease entries share those runtime bootstrap facts; advanced `ServerEndpoint`, direct injected `HttpClient`, and non-managed internal paths keep per-session bootstrap behavior. Snapshot import does not trust historical provider/model/agent/command rows: imported affordances are replaced with current bootstrap discovery when supported, or forced unavailable when unsupported/unknown. Automatic provider/agent fallback is not recorded as explicit preference; explicit `PreferredModel`/`PreferredAgent` and `SetModelAsync`/`SetVariantAsync`/`SetAgentAsync` selections win when still available, while valid restored/live message model and agent metadata can hydrate the current run target for exact-session restore when no explicit preference exists.
- `OpenCodeSessionCapabilities` now also carries `SupportsChildSessions`, `ChildSessions`, `SupportsStagedContext`, `SupportsVisibleContextHistory`, `SupportsCompactionRecall`, `SupportsRuntimeActions`, `RuntimeActions`, `SupportsTaskProgress`, `TodoItems`, `SupportsAuthoritativeWorkBoundaries`, and `SupportsSessionCatalog` for optional navigation, staged provider-only context, visible context-history append, recall, runtime action, read-only task-progress, route-backed transcript collapse, and host-owned session catalog affordances. It also carries explicit `Unknown`/`Supported`/`Unsupported` route-state properties for visible context history, staged context, compaction recall, authoritative work boundaries, task progress, and session catalog. On the built-in runtime path, those route states are operational fail-closed projections for this repo's selected custom sidecar, not dynamic sidecar-version negotiation and not mutable authority imported from snapshots or host-provided capability objects; the `Supports*` booleans remain effective UI affordance flags and are false while support is unknown, except that valid imported local work-boundary facts and live provisional compaction boundaries can preserve restored/live projection without claiming current authoritative `/turns` route support. Runtime actions, todo rows, and child-session rows are session overlays recomputed from current session facts and existing session/action state; snapshot-imported rows are historical only. Imported preferred model/variant, restored model rows, and restored message model metadata are not executable when current provider bootstrap exposes no current model rows, so prompt payloads omit stale model/variant selection in that state.
- The built-in runtime keeps a latest prompt with only non-terminal assistant/tool activity out of `Ready` even if upstream status temporarily reports idle after tool completion; ordinary direct and control-mediated prompt submission remains blocked until a terminal assistant response arrives or the operator cancels/stops the active run. Explicit active-run prompt follow-up uses `IOpenCodeActiveRunPromptSession` instead, tracks each accepted follow-up with a distinct prompt id, and blocks another follow-up while any optimistic prompt is still awaiting reconciliation. Active status wording is phase-safe and derived from observable facts in current-turn message order: `Starting response` before assistant activity, `Compacting context` only when the latest relevant activity is a compaction marker/summary, `Responding` for later visible assistant text activity, `Thinking` for later reasoning-only activity, `Using tools` for pending/running tools, and `Working` for completed/error tool evidence, replay/continue waits, ambiguous incomplete-turn, or post-tool continuation. A duplicate implicit assistant preamble is not treated as terminal merely because it has text and no finish reason when it repeats earlier tool-use assistant text. Authoritative `/turns` facts also fail closed when a complete boundary points its final output across an intervening user prompt instead of to the same prompt chain, when the advertised final output is still a non-terminal assistant/tool-calls message rather than a terminal assistant answer, or when an implicit final output duplicates intermediate tool-use preamble text. The control builds collapsed `Working` detail only from the filtered hidden-message set that excludes final outputs and already-claimed hidden spans, preventing duplicate `Working` rows from reusing the same tool messages.
- `OpenCodeTodoItem` is a normalized read-only task-progress model over upstream todo metadata with `Content`, `Status`, and `Priority`; unknown status/priority values preserve raw strings for display without inventing local task semantics.
- `IOpenCodeTaskProgressSession` is an optional session extension for sessions that expose current read-only todo/task progress. The built-in runtime implements it from upstream `GET /session/{sessionID}/todo` and `todo.updated` events; unsupported routes disable the capability and keep the control surface hidden.
- when no preferred model is supplied and no valid restored/live message metadata exists, the built-in runtime uses the upstream `/provider.default` model for the first connected provider that exposes one, then falls back to the first connected model.
- Hosts can set a startup model from outside the control by assigning `OpenCodeControl.RuntimeConfiguration.PreferredModel` before `StartAsync(...)`; DebugHost demonstrates this by defaulting its explicit built-in startup path to `openai/gpt-5.5 (low)` and by applying changed configuration only across an explicit debug-host-owned Start / Restart boundary that calls `ResetAsync()` before a fresh `StartAsync()`.
- Hosts can set a startup session title from outside the control by assigning `OpenCodeControl.RuntimeConfiguration.SessionTitle` before `StartAsync(...)`, or can set `OpenCodeControl.HeaderTitle` when the toolbar title is layout-owned and should remain pinned even if upstream later generates a session title.
- Hosts can reopen an existing session in the built-in runtime path by setting `OpenCodeControl.RuntimeConfiguration.ExistingSessionId` before `StartAsync(...)`; if the runtime returns explicit session workspace metadata, it must match the configured workspace or an internally proven Windows mapped-drive/UNC alias of that workspace, otherwise startup fails closed. Replacing the active session still requires `ResetAsync()` first.
- New built-in conversations default to lazy upstream session creation. `StartAsync(...)` initializes the runtime/control and exposes runtime-scope provider/model/agent/command/file-search capabilities with `ActiveSessionId == null`; the first prompt, runtime slash command, or `!` shell command creates the upstream session and immediately dispatches through the same route-backed path. Hosts that explicitly require the old eager blank-session behavior can set `OpenCodeRuntimeConfiguration.CreateSessionOnStart = true`. `OpenCodeRuntimeConfiguration.RestoreLatestAutosaveOnStart` defaults true for startup compatibility; `/new` does not run startup again, so it cannot rehydrate a previous autosave and instead leaves the same runtime initialized with no active session until the next submit creates one.
- `IOpenCodeHostBridge` currently covers approval requests, question requests, and external-open requests only; there is still no normalized host tool-request/decision seam in v1
- Host-provided slash commands are not public execution APIs in this phase. Future host command discovery/execution should remain source-separated from runtime, MCP, skill, and control built-ins; raw `/name` submit remains runtime-owned until an explicit host executor contract is added.
- `IOpenCodeSnapshotSession` now exports and imports a versioned runtime-owned stable-resume envelope on the built-in runtime path
- The built-in runtime startup path is custom-sidecar-only and 1:1 version-locked to this repo's selected sidecar identity. `OpenCodeAvalonia.Runtime` accepts override/app-local sidecar binaries only when they match the repo-selected custom sidecar identity for the current repo/task version; the current selected identities are release `1.15.10-avalonia.20260524.1` and stamped dev `1.15.10-avalonia.dev`. `1.15.10-avalonia.*` is a family marker, not a dynamic compatibility promise for arbitrary custom suffixes. Selected dev sidecars require provenance stamps checked for RID, version, parent gitlink, upstream commit, and executable hash. Official `anomalyco/opencode` sidecars, old official runtime caches, ambient `PATH` executables, and arbitrary standalone servers are unsupported. First-RC built-in startup support is single/current-RID only: the control and runtime may use RID-aware app-local probing and provenance checks, but the supported RC contract is start with the selected validated custom sidecar for this RID or fail closed, not discover or acquire a full multi-RID sidecar set. Built-in launch hostnames are restricted to `127.0.0.1`, `localhost`, and `::1`; generated internal Basic auth is applied through the selected sidecar's `OPENCODE_SERVER_USERNAME`/`OPENCODE_SERVER_PASSWORD` support and is never a public setting. The repo-local `upstream/opencode` plus Bun lane is retained only as an explicit dev-source mode behind `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1`, and it must point at a custom fork source checkout with the current custom routes, diagnostics, and workspace-routing markers.
- Generated sidecar Basic-auth credentials are internal connection details, not public options or host-facing API values. OpenCodeAvalonia must not expose them through public contracts/APIs, lease identity, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, or OpenCodeAvalonia-owned snapshot metadata. Runtime and DebugHost diagnostics hard-disable raw sidecar payload export; diagnostic entries keep metadata only even when raw diagnostics are requested. Because the selected sidecar receives generated credentials through `OPENCODE_SERVER_USERNAME`/`OPENCODE_SERVER_PASSWORD` like Desktop, inherited environment visibility inside upstream-owned sidecar shell/tool/plugin execution is upstream runtime behavior rather than an OpenCodeAvalonia public-contract guarantee or RC blocker by itself.
- Shared sidecar leasing does not relax custom-sidecar validation or startup security. Built-in shared startup leases the same selected custom sidecar identity that single-control startup accepts, uses the same loopback-only/generated-auth connection posture, fails closed for unauthorized or forbidden responses rather than retrying unauthenticated, and releases any partially acquired internal lease if startup fails before the session is returned to the host. The first built-in managed launch-resolution, process-startup, or endpoint-validation failure latches a shared fail-stop state; later built-in startup attempts fail fast without resolving or launching another sidecar until app restart/recreate or host-level `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()`. Caller cancellation does not latch, and advanced `ServerEndpoint` mode remains host-owned/exempt. Current implemented sharing covers compatible same-workspace and cross-workspace built-in sessions through synchronized manager-owned `/global/event` fanout, per-workspace runtime bootstrap facts, route-backed session catalog/navigation facts, focused approval/question/cancellation request scoping, shared-session fanout survival proof, WU7/WU10 selected-turn/runtime-action hardening, conservative WU9 provider/account/config classification, local WU8 snapshot/recovery truth, and startup/connection security for the managed built-in path; broader shared-topology release safety still requires Windows/current-RID validation work and later manual closeout evidence.

Advanced host-provided session compatibility posture:
- The public `Session` property, `SessionProperty`, `StageContextAsync`, base/optional `IOpenCode*Session` contracts, staged-context models, session-changed event args/kind, and direct `OpenCodeRuntimeSession` constructors are retained as `EditorBrowsable(Advanced)` escape hatches, not the recommended black-box host path.
- A host-provided session must implement the base `IOpenCodeSession` state, capability, message, tool, approval/question, model, lifecycle, and change-notification semantics consistently enough for the control to render one active session.
- Optional interfaces such as prompt submissions, agent selection, runtime commands, shell commands, file mentions, visible context, staged context, child navigation, compaction recall, runtime actions, task progress, work boundaries, and snapshots should be implemented only when the corresponding capability data is coherent; unsupported optional behavior should be absent or fail closed rather than partially advertised.
- The control does not dispose host-provided sessions, does not own multi-session routing for them, and still requires explicit reset or a fresh control instance before mode/session replacement.
- No broad third-party session compatibility suite exists yet, so release-facing claims should not present host-provided `Session` as a hardened adapter framework.

Current implemented rich built-ins:
- release-oriented dark-mode visual system owned by the reusable control, including layered charcoal surfaces, transcript rail groups with compact child surfaces, compact toolbar/status treatment, styled callout cards, blue right-side user rails, green assistant rails, and a single rounded composer input surface
- full-control off/startup overlay owned by the reusable control: the unstarted/reset state covers the underlying chrome behind a blurred/defocused snapshot layer, blocks underlying input without graying the control, leaves host toolbar slots available for startup recovery chrome, and shows a large power glyph that raises `StartupRequested`; `StartAsync()` switches that overlay to a custom circular spinner while the built-in runtime session is being created, and a short spinner-to-control fade reveals the normal control once startup binds a session without briefly returning to the off/power presentation
- one-line toolbar title display that follows upstream-generated session titles by default while respecting fixed host `HeaderTitle` overrides; the normal built-in row shows the status dot, title, session-menu button, compact context-size readout, and visible right-edge host `ToolbarContent`
- shell-owned `ToolbarContent` remains a visible right-edge primary action slot, while shell-owned `ToolbarDetailContent` is presented in the constrained session menu/details surface; hosts should treat that detail slot as finite-width flyout content and use trimming/tooltips for long text rather than expecting the menu to widen or scroll horizontally
- compact active-only tool activity chips in the session menu instead of reserving inline toolbar rows while the menu is closed
- composer-contained compact run-target selector that displays the connected provider/model/variant as `provider · model · variant` text and opens an upward picker with provider-filtered model and variant controls
- composer-contained compact primary agent picker (`build`, `plan`, and custom primary agents), plus `@`, `/`, and `!` composer affordances for file/subagent mentions, runtime slash commands, control built-in session actions, and user-executed one-shot shell commands, with the suggestion card above the draft text box inside the darker input surface
- composer-contained approval actions, send and stop actions, plus compact header context-size text derived from the latest total-token diagnostic or current sidecar-style input-token diagnostic and shown without a visible `Context` prefix, with a percentage when selected-model context-window metadata exists; when the active session exposes pending staged-context status, the header readout adds an explicit approximate staged contribution such as `+~2K staged` instead of fabricating transcript token diagnostics
- compact read-only task-progress chips in the session menu when the active session advertises `SupportsTaskProgress`; the control does not edit, reorder, assign, complete, or scrape tasks
- explicit markdown-formatted text rendering with safe text fallback for raw/unsupported HTML-like content
- fenced code-block copy and lightweight syntax highlighting
- collapsible reasoning section rendered before assistant output so visible transcript chronology follows reasoning then response; reasoning uses the same dense one-line disclosure grammar as tool details and exposes a visible scoped copy action
- inline thinking/activity indicator in the active assistant transcript group for busy assistant/tool states, with a lightweight animated ellipsis and no new host-facing API
- dense collapsible transcript tool usage details with a bare one-line toggle row, title, status, call id, input, output, error, optional descriptor-backed display hints, patch progress, and parsed metadata when available, including when the original tool message is revealed inside an expanded deterministic `Working` span
- derived `apply_patch` progress details inside the existing tool-detail surface, showing patch phase, affected files, and addition/deletion counts from streamed tool input while the patch is pending or running; this is visibility-only and does not create host-side tool mediation
- tool-only upstream assistant messages remain assistant transcript groups with tool child blocks carrying tool identity/styling, and pending/running tool detail expanders open by default so live tool output remains visibly separate from assistant text
- compaction markers plus deterministic compaction projections when runtime-backed collapse facts are available; expandable `Compacted - <summary preview>` archive rows reveal original compacted transcript content after filtering raw prompt ids represented by semantic prompt projections, separate valid route-backed compactions can each keep their own top-level archive row under a single-open expansion policy, original prompts remain after the archive surface when no following archive absorbs them, optional post-compaction `Working` rows and final outputs stay visible, and separate complete-compaction event wrappers stay out of the normal projection
- current compaction archive carry-forward: non-latest compaction summary and replay/fallback prompt content are revealed from the following archive detail; the latest compaction summary and replay/fallback prompt remain root transcript rows because no later archive can absorb them yet, and expanded detail removes represented raw prompt source/replay/fallback ids without same-text filtering unrelated prompts
- structured diagnostics behind the existing role-colored transcript rail so diagnostics stay discoverable without visible transcript rows or a footer debug button; rail hover and focus open the same non-hit-testable beside-rail popup, pointer exit from the rail closes it immediately, and timestamp metadata is included as the first debug row for timestamped messages
- scoped message/code/tool-field copy and open-external actions with contextual source metadata for markdown links, file parts, and tool-detail targets when available; message-level copy uses one compact side icon with an accessible name/tooltip, while external opens stay inline on the link/file/tool surface that owns the target
- compact muted completed-turn footers on eligible terminal assistant outputs, showing the message primary agent and/or the same `provider · model · variant` connector display grammar used by the composer run-target selector, based on per-message metadata rather than the current selected run target, and rendered below the message rail group so role rails do not extend through the footer line
- file or URL external open requests
- pasted, picked, or drag/dropped file/folder prompt attachments plus clipboard-bitmap prompt attachments with lightweight composer chips
- first DebugHost/readiness hooks: automation names on composer, submit/cancel, approval/question actions, model/variant selectors, major transcript actions, and the debug-host shell controls touched by the current starter path, plus resource-key brushes for the main status/transcript/tool/approval/question/error surfaces
- composer-contained approvals: pending approval requests replace normal prompt entry with allow-once, always-allow, and reject actions inside the composer/input surface so approval is the active operator input rather than a separate modal or warning band
- control-local command palette opened by `Ctrl+P` or the session menu `Command palette...` action, scoped to the active control/session and normalized runtime actions
- session-local prompt/shell history with draft preservation, no runtime slash-command replay, and no binary attachment replay
- compact composer-adjacent decision review for pending/recent current-session approvals and questions

The power-user control additions are tracked through `plans/2026-04-25-unified-power-user-parity-completion-plan.md`, the remediation record `plans/2026-04-25-unified-parity-gap-remediation-plan.md`, the tight transcript density record `plans/2026-04-26-tight-transcript-tools-and-density-plan.md`, the compaction-summary record `plans/2026-04-26-compaction-collapse-summary-ui-plan.md`, the working-collapse UI restoration record `plans/2026-04-26-working-collapse-original-ui-restoration-plan.md`, the compaction archive restoration record `plans/2026-04-30-compaction-archive-restore-plan.md`, and the repeated archive projection correction `plans/2026-04-30-multiple-compaction-archives-plan.md`. Richer external-open context metadata, read-only todo/task display through upstream todo metadata, the control-local command palette, prompt/shell history, compact decision-review surface, message-group transcript rails, live deterministic work-boundary projection, dense tool rows, and archive-backed deterministic compaction summaries are implemented.

## Current Transcript Rendering Rules
- Transcript items are reused by stable message id instead of clearing and rebuilding the full transcript collection on normal session refreshes.
- Transcript visual density is a core control guardrail. Future transcript work should think in lines of text: collapsed operational affordances should be compact rows, bubble padding and inter-block gaps should stay close to one quarter to one half line where readable, and horizontal spacing should be tightened in proportion so dense vertical rhythm does not look lopsided.
- The control uses one compact default presentation rather than host/user-facing density modes. `CompactMode` has been removed, and broad structural spacing resources maintain the compact default without introducing mode behavior. Those resources cover representative toolbar, header context, transcript, diagnostics, detail, composer, command, and decision surfaces while preserving accepted semantic geometry and typography constraints.
- Message-level actions stay discoverable rather than hover-only. Copy renders as one compact side control beside and bottom-aligned with the selected message content block; assistant messages with multiple text blocks get one copy control anchored to the last suitable text bubble rather than one copy button per text segment. Transcript message-level retry is not rendered, even for retry-capable user prompt rows; command palette retry remains separate. Footer-level message actions are not rendered, and the old message-level `Open` footer target is removed. Diagnostics are secondary metadata on the role rail rather than footer actions; the beside-rail popup opens on hover and focus for pointer and keyboard reachability, is non-hit-testable, and closes on rail pointer exit instead of treating popup content as part of the hover target. Share/runtime actions, code-block/tool-field copy actions, and inline external-open affordances remain separate scoped controls.
- Open/share behavior remains outside the current verticality slice. The first compact-footer pass should not make share more visible, should not redesign external-open routing, and should leave deeper open/share polish for later targeted cleanup and manual review.
- One normalized `OpenCodeMessage` remains one top-level transcript plain-rail group. The group root is not a large role-colored bubble/card; the control projects ordered child blocks inside the rail rather than flattening message parts into separate transcript rows or regrouping multiple messages together.
- Text blocks live in the shared full-width message content lane but align by role. User text bubbles right-align and shrink to content for short prompts while still using the available width before wrapping for long prompts; assistant and tool text bubbles remain left-aligned. Expanded `Working` regions reuse the normal nested message template from a full-width compact rail host rather than escaping the content lane with negative margins, and rails render as plain vertical lines with a contrast backplate plus a slightly thicker role-colored stroke so original assistant and working rails remain visible inside gray collapse details without moving the established left rail tiers. User message rails sit in a narrow right-side rail lane next to the user content edge instead of sharing the left assistant rail stack. Synthetic `Working` rows keep assistant-colored rails while suppressing their headers; compaction summaries render as ordinary assistant messages.
- Child blocks preserve normalized message part order. Adjacent compatible text or markdown parts are coalesced only while no non-text part intervenes; tools, files, compaction markers, child-session references, and reasoning split text into separate visible blocks.
- Message-level copy lives beside and bottom-aligned with the message's selected content block when available. Inline markdown link, file, child-session, and tool-detail open affordances stay on their owning content surfaces instead of using a message footer. Diagnostics, timestamp, and token/cost metadata live in the role-rail debug popup. Fenced code blocks and tool input/output/error fields keep their own scoped copy buttons where the copied content is narrower than the whole message.
- Flags-based `OpenCodeSessionChangeKind` values now drive selective control/view-model sync so transcript, state, approval/question, tool-activity, and capability lanes do not all rebuild together by default while still allowing coalesced multi-lane notifications.
- The transcript surface uses an explicit `ScrollViewer#TranscriptScrollViewer` plus non-selecting `ItemsRepeater#TranscriptItems` with `NonVirtualizingStackLayout`, bounded per-message render caches, and bounded markdown parse/render caches. The top-level transcript host must not create `ListBoxItem` wrappers, hover row wash, or selected row state; message groups own their own focus/actions inside the template. This preserves the measured variable-height path because the previous virtualized transcript direction caused disruptive scrollbar extent jumps in large mixed transcripts.
- When `SupportsMarkdown` and the `ShowMarkdown` toggle are both enabled, markdown-formatted text is rendered as structured headings, paragraphs, quote/list markers, horizontal rules, fenced code blocks, and external-open affordances rather than as a separate browser/document surface.
- Markdown transcript text and fenced code-block token text use explicit line metrics so Avalonia font fallback does not under-measure and vertically clip rendered text.
- Transcript and fenced-code scrollbars must not overlay readable content. The transcript reserves a vertical gutter, keeps whole-transcript horizontal scrolling disabled, and uses scoped dark scrollbar styling; fenced code blocks keep localized horizontal scrolling with a reserved bottom scrollbar row so the final code line remains readable.
- When markdown is disabled or unavailable, the same message parts fall back to raw text rendering without changing the normalized transcript model.
- Raw HTML and unsupported HTML-like content remain text/safe-rendered; they do not become live embedded UI or browser content.
- The current renderer is intentionally block-oriented: inline emphasis, inline code, and strike markers are simplified into text rather than styled spans, and full CommonMark features such as tables, nested lists, task lists, and raw HTML rendering are out of scope.
- Repeated streaming updates touch the active tail message rather than force a full transcript collection reset.
- On the built-in runtime path, `message.updated`, `message.part.updated`, and text/reasoning `message.part.delta` SSE events are applied to a runtime-owned live transcript cache so assistant output can populate while generation is still in flight. Full transcript refresh remains the reconciliation fallback for reconnects, unsupported part shapes, out-of-order events, and stable-boundary updates.
- For a known live text or reasoning part, shorter in-flight `message.part.updated` replacements and stale full-refresh snapshots preserve the longer accumulated text already built from deltas so the visible assistant output does not regress to individual fragments while the model is still generating. After tool use, a live terminal assistant answer for the latest user turn is also preserved across stale ready/idle refreshes until the full snapshot catches up, so the final streamed answer is not removed merely because the runtime has become ready before `/message` reflects it. Equal-or-longer full transcript refresh data remains the reconciliation authority.
- When a message has both reasoning and assistant text, the control renders the reasoning section before the text output rather than below it.
- While a session is starting, running, using tools, or cancelling, the control renders a compact thinking/activity indicator inside the latest assistant transcript group after the rendered message blocks and any bubble-attached assistant copy row. The indicator is derived from session state/status text plus current observable message state, normalizes legacy host/runtime final-response waiting display text to safe activity wording, and stays inside control-owned presentation state.
- The transcript uses an explicit user-intent bottom-lock behavior. While follow mode is locked and no operator scroll gesture is active, new output, streaming tail growth, bursty tail resizing, realized markdown/code-block growth, non-interactive tool/detail expansion, delayed layout corrections, resize/reflow, and layout extent changes keep the transcript pinned to the newest content. Wheel, keyboard navigation, and scrollbar/thumb gestures temporarily suspend follow correction; if that explicit input leaves the transcript away from the bottom, follow mode unlocks and later layout drift or output does not snap the operator back down. Follow mode relocks only when the transcript reaches the actual bottom, or when the operator reaches the bottom position captured at the start of the gesture and layout extent corrections then settle through normal bottom-follow. Raw scroll offset/layout drift without user input is still forced back to the bottom and does not count as operator opt-out.
- When the operator is not bottom-locked, the control captures the center-visible realized message as a viewport anchor and restores that anchor after transcript resize, text reflow, and detail expansion/collapse. This preserves message-group-level position while keeping the reader's visible position stable instead of treating scroll offset alone as the source of truth.
- Manual interaction with a transcript detail expander is treated as operator inspection: the clicked detail is used as the high-priority viewport anchor while layout settles, tool expansion state is preserved by stable, privacy-safe message/tool identity across transcript refreshes and control snapshot export/import, and bottom-follow pauses until the operator returns to the bottom through normal transcript scroll input.
- The control session header is a compact one-line toolbar for the status dot, session title, session menu button, bounded context-size readout, and visible host `ToolbarContent`. The context readout sits immediately left of the host toolbar slot, omits the visible `Context` prefix, and keeps `Context size` automation identity plus value help/tooltip text. Status text, command-palette access, host `ToolbarDetailContent`, active tool chips, child-session navigation, and read-only task progress are presented through the session menu instead of reserving inline toolbar rows while the menu is closed.
- Transcript tool usage renders as collapsed-by-default dense one-line toggle rows. The collapsed row identifies the tool/status with no default card chrome, and the same row becomes the labeled header for a tight expanded group-box-style detail bubble showing the normalized details available on the message part. This remains a visibility surface only; it does not create host-side tool override/control mediation.
- When the tool is `apply_patch` and its input contains a parseable `patchText`, the control derives a patch-progress section from the patch envelope headers. Pending/running patch details show the phase, affected files, and addition/deletion counts before the final tool output arrives; exact per-file completion is not claimed because upstream does not emit per-file write-progress events in the current black-box path.
- When upstream reports a message whose visible content is only tool parts, the control keeps that transcript item as an assistant group and lets embedded tool details carry the tool identity; mixed assistant text/tool messages use the same assistant group with embedded tool details.
- When upstream reports a settled assistant message with no visible text, reasoning, tool, compaction, child-session, or file parts, the control keeps the protocol message visible as a non-copyable one-line notice: `Response opened. No visible Content.` While that empty assistant message is still the live transcript tail in an active turn, the control suppresses the notice and uses the inline activity indicator instead; the notice appears once the run settles or a later message arrives. This notice is presentation-only and does not become transcript text, copy payload, or synthetic assistant content.
- Completed terminal assistant outputs can show a compact muted footer after their normal transcript blocks. The footer uses per-message metadata, not the current picker state, and renders `agent - provider · model · variant`, model-only, or agent-only depending on which fields are present. It is suppressed for streaming/intermediate assistant messages, tool-call finishes, unknown finishes, summary messages, synthetic `Working`/`Compacted` archive rows, and messages with no agent or model metadata; expanded `Working` and `Compacted` detail uses the normal nested message template, so archived original terminal assistant outputs show their own footers while synthetic archive rows do not.
- Pending/running tool detail expanders open by default; completed/error details remain collapsed by default to preserve compact transcript history.
- Prompt-to-output work-span collapse is implemented for authoritative route-backed built-in runtime boundaries. Complete non-compaction turns project as prompt, compact expandable `Working`, and final output only when `SupportsAuthoritativeWorkBoundaries` is true and at least one real intermediate transcript message is hidden. Complete, settled, and live compaction-bearing turns project an expandable `Compacted - <summary preview>` archive row first, show display-only original prompt content without a visible title only once the boundary is complete or explicit replay/continue metadata is visible, include optional post-compaction expandable `Working`, and keep the final output visible when route-provided summary-bearing compaction facts are internally consistent. Expanding the archive row reveals the original compacted normalized messages with normal nested message/tool details. Early in-progress compactions without replay/continue metadata show the archive row plus the real summary assistant row and do not synthesize an original prompt yet; in-progress compactions may additionally keep the real summary assistant row visible after the archive/original-prompt surface once metadata arrives, so live text and the inline activity indicator stay on the runtime summary message; that row uses phase-safe activity wording rather than legacy final-response waiting text. Complete compactions do not project a separate `Compaction` event wrapper. Explicit replay/continue metadata rows are hidden as soon as they are visible for the compaction, while duplicate same-text replay prompts inside the compacted turn are suppressed only after the boundary is sufficiently complete even when a sidecar omits that replay id from the collapse facts; prior-turn final outputs already represented by compaction facts are hidden from the top-level transcript; and the current compaction turn's final assistant output is never hidden by compaction projection. Plain prompt/final turns render as ordinary user and assistant groups; unavailable, imported without facts, historical, ambiguous, disabled-marker, malformed replay, malformed-route, or inconsistent route/host-provided compaction content remains raw. The control must not collapse from static transcript shape alone.
- Current compaction prompt correction supersedes the older `continue`-trigger wording in the previous compatibility sentence: `compaction_continue` text stays hidden and never creates an early fake/original prompt by itself, real `compaction_replay` content is projected after the archive/summary region when present before post-summary assistant output, and complete no-replay fallback prompts carry display-only projection diagnostics.
- Expanded `Working` rows are detail-preserving projections, not summaries. They retain the original hidden normalized messages in deterministic order and render them as the same normal transcript message groups used outside collapse, including role rails, markdown/code/link blocks, reasoning, nested tool toggles with original title, call id, status, input, output, error, details, external targets, patch progress, rail-hover diagnostics with timestamp metadata, and scoped message/tool copy/open actions. The `Working` row remains the first-level collapse; nested tool rows keep their own expansion state keyed to the original hidden message/tool identity. There is no overarching bordered working bubble around the expanded contents.
- Backend-aligned compaction projection now uses an expandable `Compacted - <summary preview>` archive row as the visible compaction archive surface. Deterministic compaction facts hide represented archived history while preserving the real summary assistant row after the archive surface, projecting real replay prompt content when present, using diagnostic-marked display-only original/source fallback only for complete no-replay boundaries, preserving optional post-compaction `Working`, and preserving final assistant output visibility; complete compactions do not add an extra `Compaction` event row.
- Streamed summary text updates the real summary assistant row and/or route-backed summary data for live compaction projections instead of a synthetic `Compaction` event row.
- DebugHost's context helper uses `AppendVisibleContextAsync(OpenCodeVisibleContext)` to append generated ASCII context as visible conversation/history for the next manual prompt through the custom sidecar's no-reply message route. It does not submit a prompt, edit the composer draft, emit diagnostics, bind a fake transcript session, or create compaction-collapse facts. Successful append makes the generated context real transcript/history, while automatic context-pressure compaction remains runtime-owned and can only be shown when the real runtime emits authoritative compaction metadata after a later manual prompt. Large generated-context messages render as a compact generated-context disclosure row with preview, full copy, and expanded inspection instead of fake `Working` or `Compacted` semantics.
- Fork artifact provenance for replay metadata is recorded in `plans/2026-04-27-fork-sidecar-artifact-provenance-plan.md`: the produced binary contains `compaction_replay`, `compaction_replay_source_message_id`, and `compaction_continue`, but full live provider overflow replay remains unclaimed until a deterministic packaged-binary overflow harness proves it end to end.
- `plans/2026-04-30-compaction-archive-restore-plan.md` supersedes the normal-message compaction projection from `plans/2026-04-30-compaction-normal-message-plan.md`; current compaction projection keeps the expandable archive row when deterministic facts exist.

## Current Lifecycle Rules
- `ResetAsync()` is the explicit lifecycle boundary for an active control instance.
- `ShutdownAsync()` is the explicit terminal lifecycle boundary for host app close or control disposal. It cancels control-owned startup/lifecycle work, detaches and clears the control through the same reset state, waits for any in-flight built-in startup to finish or observe cancellation, and disposes the detached session only when the control owns it. It intentionally does not impose a timeout or abandon owned session disposal.
- `StartAsync(...)` is valid only when `Session` is null and no active session is currently bound.
- After `ShutdownAsync()` has been requested, built-in `StartAsync(...)` is no longer a valid restart path for that control instance; hosts that need to start again should create a fresh control instance.
- Before startup and after reset, the control remains visually present but operationally blocked by a full-surface control-owned overlay. During built-in `StartAsync(...)`, the same overlay remains active with startup progress until the new session is safely bound; this is presentation state only and does not add a host shell contract.
- For new built-in conversations, `StartAsync(...)` initializes the OpenCode runtime without creating a blank upstream session unless `ExistingSessionId`, `CreateSessionOnStart`, or autosave restore requires an active session.
- `ActiveSessionId` remains `null` during the runtime-ready/no-session state and becomes non-null after the runtime creates or attaches an upstream session.
- Pre-session capabilities are limited to runtime-scope data such as providers/models, agents, slash command metadata, shell-command support, and file search. Session-only runtime actions, child-session navigation, compaction recall, approvals/questions, and snapshots require an active session.
- Concurrent `StartAsync(...)` calls on the same control instance are serialized; different control instances may still start concurrently through normal built-in startup, and a started control-owned session is disposed if lifecycle changes prevent binding it to the control.
- Any active session replacement or mode switch requires `ResetAsync()` first or a fresh control instance.
- `ResetAsync()` detaches control subscriptions, clears control-owned UI state, clears the public `Session` binding, and returns the control to the empty/uninitialized state.
- `ResetAsync()` disposes the active session only when the control created that session through the black-box path.
- Host-provided sessions are never disposed by the control during `ResetAsync()`.
- Host-provided sessions are also not disposed by `ShutdownAsync()`; shutdown detaches them so host ownership remains intact.
- Control-owned sessions are not auto-disposed merely because the control detaches from the visual tree.
- Debug builds emit a single `Debug.WriteLine(...)` shutdown timing summary from `ShutdownAsync()` with segment and total durations. Release builds do not allocate or write these timing logs.
- Opt-in host-bridge approval and question calls receive reset-aware cancellation tokens, abandoned awaits are cancelled through the control lifecycle, and completions are applied only when the originating bridge generation, session instance, and request id still match the active pending request.
- Public UI-affecting methods `SetDraftText(...)`, `AppendDraftText(...)`, and `FocusComposer()` marshal to the Avalonia UI thread when called from background host code.

## Current Stable Resume Rules
- The built-in black-box path now accepts `StorageRoot` and `PersistenceOptions`, but autosave remains opt-in even when a storage root exists.
- Stable snapshots preserve the normalized session title when available so restored sessions can keep the same toolbar identity.
- When persistence is enabled and a compatible autosave exists under `StorageRoot`, built-in startup restores that latest autosave automatically into a fresh runtime-owned session boundary unless `ExistingSessionId` is set. Explicit `ExistingSessionId` attach wins over latest-autosave recovery.
- When persistence is enabled for an explicit `ExistingSessionId` attach, the runtime may restore narrow OpenCodeAvalonia-owned synthetic terminal prompt-result rows from the same storage root after refreshing the authoritative upstream transcript. This only covers sanitized prompt error/interrupted rows that reference the exact same session and an existing prompt; terminal-row storage identities are route-specific: local/current-RID built-in rows use normalized workspace path plus session id, managed WSL rows use `managed-wsl:<authority>|<linux-path>` plus session id, and explicit external rows use endpoint plus request/server workspace path plus session id. Endpoint auth, process details, and secrets are not persisted in the identity. It is not normal transcript, streamed-token, tool-history, queued/follow-up UI state, local steering queue, draft, or assistant-output persistence. Queued follow-up adornment and active-run follow-up presentation state are recomputed from the current normalized transcript/session state; they are not written to `StorageRoot`, snapshots, terminal-row files, or SampleHost shell state.
- `OpenCodeSessionSnapshot` is now a versioned stable-resume envelope with captured state, restored state, transcript/messages, tool activity, model/variant/agent metadata, pending interaction payloads when safely representable, checkpoint references, and restore notices. Snapshots and autosaves are workspace-private metadata artifacts, not share-safe exports. Persisted provider/model/message-model metadata may include provider ids/names, model ids/names/display names, variants, context-window, reasoning/current/preferred facts, message model metadata, route states, status/error/restore notices, transcript/tool content, and snapshot presentation state, but export/autosave sanitization and import validation must prevent OpenCodeAvalonia-owned provider API keys, auth headers, OAuth URLs/codes, access/refresh tokens, `auth.json`, raw provider config/options/headers/base URLs, account/org identifiers, token-refresh state, sidecar endpoint/auth/process internals, or raw diagnostic payloads from persisting as owned metadata.
- Snapshot runtime semantics remain runtime-owned. `OpenCodeControl.ExportSessionSnapshotAsync()` and `ImportSessionSnapshotAsync(...)` additionally decorate supported snapshots with optional control-owned `OpenCodeTranscriptPresentationState` so transcript detail expansion overrides can round-trip without embedding UI state into message parts. Control import applies presentation state only after runtime import succeeds, so a rejected runtime import preserves the previous presentation state.
- Transcript presentation state persists only stable operator overrides, not default expansion rules. Pending/running tools still default open, completed/error tools still default collapsed, `Working` and `Compacted` summary rows default collapsed, and imported overrides are keyed by stable detail identity that avoids raw tool input in the persisted key. Only stable tool, `Working`, and generated-context detail keys round-trip; volatile compaction-summary, reasoning, and unknown detail keys are ignored on import/export.
- Snapshot import on the built-in path requires a fresh, quiescent runtime session. Hosts should start a new built-in session and then import the snapshot. Runtime import prevalidates schema, required structure, duplicate message ids, and OpenCodeAvalonia-owned metadata safety before creating or attaching an upstream session or mutating restored runtime state.
- Restore targets the last recoverable stable boundary rather than exact in-flight continuation. Running, cancelling, and active-tool snapshots restore to the most recent stable boundary with a visible notice.
- Pending approvals/questions restore as pending only when the snapshot contains a fully self-contained, directly representable payload. In the built-in path they resume as local pending UI state for operator review, not as exact raw upstream in-flight continuation.
- Pending approvals/questions that are not safely representable downgrade deterministically to `Ready` with a visible restore notice.
- Workspace/file checkpoint references are persisted best-effort. Missing/unusable refs and workspace mismatch do not fail import; they add visible fidelity-downgrade notices instead.
- Autosave retention protects the latest recoverable snapshot per session directory, then applies any additional workspace-wide limit across session directories inside the approved storage root.
- Unsupported snapshot schema versions and unsafe OpenCodeAvalonia-owned metadata fail clearly during import before runtime state mutation.

## V1 Tool Execution Stance
- Built-in OpenCode tool execution remains part of the supported v1 black-box path.
- Tool activity and tool-result visibility remain part of the control's built-in transcript and status surfaces.
- Host-side tool override/control mediation is explicitly deferred and is not part of the current normalized public contract.
- The sample/reference path may demonstrate host approval/question decisions, external-open delegation, and tool activity visibility, but must not create a sample-only host tool override framework or imply one exists in the product contract.

## Future Host Slash Command Design
- Host slash commands remain design-only in the current implementation. There is no public host command provider or executor API yet.
- Runtime command sources remain distinct as `RuntimeCommand`, `Mcp`, and `Skill`. Control-local built-ins remain private to the control, and host slash commands remain design-only until a real host command provider/executor contract exists.
- Raw `/name arguments` submit remains runtime-only until an explicit host executor exists. A future selected host suggestion may execute through a host command contract, but typing the same raw name should not silently bypass the runtime route.
- Future command discovery should include name, description, hints, keybind display, agent/model override metadata, disabled reason, policy metadata, and whether the command runs as a subtask.
- Future host command invocation should carry the selected command identity, raw argument text, parsed argument payload when available, current prompt parts, and policy context without exposing raw OpenCode runtime objects.
- Future host command failures should surface as control status/transcript events that are visibly host-owned, not as OpenCode runtime command output.
- Host commands must not imply host-side tool override/control mediation; that remains a separate deferred seam.

## Ownership Split

| Concern | Host | Control | Session or runtime adapter |
| --- | --- | --- | --- |
| ADE workflow shape | yes | no | no |
| Editor, browser, or viewer surface | yes | no | no |
| workspace identity | yes | no | consumes host value |
| shell layout and navigation | yes | no | no |
| persistence location and retention | chooses enablement, storage root, autosave timing, and retention policy | may expose convenience import or export hooks and restore methods | owns snapshot and cache format details |
| transcript rendering | no | yes | supplies normalized message updates |
| input draft, focus, scroll, selection | no | yes | no |
| run loop, streaming, cancellation | initiates through control or commands | surfaces state | yes |
| approvals and tool policy | yes | surfaces approval UI | requests and consumes decisions |
| URL and file open behavior | yes | raises request only | may propose request |

## Integration Modes

### Black-box mode
- Host provides `RuntimeConfiguration` plus optional `StorageRoot`, `PersistenceOptions`, and host-bridge inputs.
- Control owns startup, shutdown, and runtime or session disposal for the built-in path.
- The built-in path uses the supported runtime-owned sidecar flow by default and does not require downstream Bun or a repo-local upstream checkout.
- `StartAsync(...)` is valid only in this mode.
- `StartAsync(...)` is guarded per control instance against concurrent calls and reset/session-assignment races; if a built-in session starts but cannot be bound, the control disposes that session before rethrowing.
- Control-level snapshot methods are convenience passthroughs over the runtime snapshot seam in this mode.
- Built-in OpenCode tools and tool activity remain enabled in this mode for v1.

### Advanced mode
- Host provides a conforming `Session` or equivalent runtime seam.
- Control does not invoke built-in startup in this mode.
- The advanced path must still surface approvals, tool activity visibility, capabilities, diagnostics, and external-open requests through the same normalized contracts.
- This path remains preview/deferred in the current pass and is contained by explicit reset/rebind rules rather than treated as a separately hardened supported lane.

### Mode rules
- `Session` is mutually exclusive with the built-in startup path in one active control instance.
- Lifecycle ownership follows the creator of the active runtime or session.
- `StartAsync(...)` is valid only when `Session` is null and no active session is bound.
- Any active session replacement, including changing `Session` or switching modes, requires `ResetAsync()` first or a fresh control instance.
- `ResetAsync()` clears the active binding and disposes the session only when the control owns it.
- Switching modes must not happen through silent mutation or silent active-session replacement.

The sections below remain useful as forward contract direction, but the snapshot above is the current implementation authority. Do not treat planned names in the following sections as shipped public API unless they also appear in the current snapshot; agents optimizing current behavior should prefer the snapshot and linked reference docs before these planned notes.

## Planned Control Inputs
- `RuntimeConfiguration` or equivalent startup settings for the built-in OpenCode-backed path, with `workspace path` as the primary required input and additional runtime options as optional overrides
- an optional eager-session flag for hosts that need a blank upstream session before first operator input, while the default new-conversation path stays runtime-ready/no-session until first submit
- an optional fixed session title for the built-in OpenCode-backed path when the host wants to prevent upstream title generation from renaming a layout-owned session
- `StorageRoot` or equivalent storage-policy input for snapshot or cache-backed restore when the built-in path manages persisted session state
- `PersistenceOptions` or equivalent host-owned enablement, autosave, and retention settings for the built-in path
- `Session`: optional advanced host-provided session adapter for one conversation for the retained preview/deferred power-user escape hatch and mutually exclusive with built-in startup
- `HostBridge`: optional host callback surface for external opens and, when `RoutePendingRequestsToHostBridge` is enabled, approvals and questions
- `RoutePendingRequestsToHostBridge`: optional boolean for hosts that explicitly want pending approval/question decisions routed out of the built-in UI
- `AllowUserInput`: enables or disables prompt entry
- `PlaceholderText`: prompt placeholder text
- `HeaderTitle`: optional fixed toolbar title override
- `HeaderContent`: optional host-supplied content above the transcript
- `ToolbarContent`: optional host-supplied toolbar action content at the right edge of the one-line built-in toolbar
- `ToolbarDetailContent`: optional host-supplied toolbar detail content in the session menu/details surface
- `DiagnosticsEnabled`: shows or hides diagnostics affordances
- `FeatureToggles`: optional host-controlled toggles for built-in secondary surfaces such as model picker, reasoning, compaction markers, markdown, diagnostics, and default message actions
- `StyleKeys` or equivalent style resources: host theming hooks for transcript, markdown, selectors, traces, compaction markers, and status surfaces

## Planned Control Methods And Commands
- `StartAsync(...)` for the built-in runtime-backed path only
- `ResetAsync()` as the explicit lifecycle and mode-transition boundary
- `SubmitPromptAsync(string text)`
- `SubmitPromptAsync(string text, IReadOnlyList<OpenCodePromptAttachment> attachments)` for structured prompt submissions when supported by the active session
- `SetDraftText(string text)`
- `GetDraftText()`
- `AppendDraftText(string text)`
- `CancelCurrentRunAsync()`
- `RetryLastTurnAsync()`
- `FocusComposer()`
- no public `ClearTranscript()` contract exists in the current snapshot; future clearing behavior would require an explicit session/runtime contract
- `SetModelAsync(OpenCodeModelSelection selection)` only when the session exposes model-selection capability
- `SetVariantAsync(string? variant)` only when the session exposes variant capability
- `RecallCompactedRangeAsync(...)` only if the host or adapter supports archived transcript recall
- `ExportSessionSnapshotAsync()` as a control-level convenience only if the underlying runtime or session supports offline restore snapshots
- `ImportSessionSnapshotAsync(...)` as a control-level convenience only if the underlying runtime or session supports offline restore snapshots

## Planned Control Events And Signals
- `PromptSubmitted`
- `StartupRequested`
- `RecordedUserMessageStateChanged`
- `CancelRequested`
- `SessionStateChanged`
- `MessageInvoked`
- `ApprovalRequested`
- `ExternalOpenRequested`
- `ErrorRaised`
- `ModelSelectionRequested`
- `VariantSelectionRequested`
- `CompactionInvoked`
- `SessionNavigationRequested` for child-session, parent-session, or fork-result navigation requests that hosts own and route outside the control
- `TranscriptVirtualizationStateChanged` only if surfaced as diagnostics rather than purely internal behavior

The exact Avalonia shape is not locked yet. These may surface as CLR events, commands, callbacks, or observable state, but the public contract should support host subscription to these signals.

## Planned Control Outputs
- normalized transcript messages
- session state
- busy and cancelability state
- current status text
- pending approval state
- current tool activity
- last error surface
- external open requests for URLs or files that the host or sample can delegate to the operating system
- current model and variant metadata
- optional reasoning or thinking state and optional compacted-history markers
- capability metadata so the host can decide whether to use built-in surfaces or external ones
- session snapshot data only when the active session abstraction supports offline restore
- normalized metadata sufficient for future auxiliary UI such as message ids, timestamps, approval records, tool records, compaction markers, diagnostics items, and message-action capability flags

## Planned Session State Model
- `Uninitialized`
- `Initializing`
- `Ready`
- `Running`
- `WaitingForTool`
- `WaitingForApproval`
- `Cancelling`
- `Faulted`
- `Disposed`

## Planned Capability Surface

The control should be capability-driven rather than assumption-driven. If a session does not expose a capability, the built-in UI for that capability should disappear or stay read-only.

Likely capability groups:
- model and variant selection
- markdown rendering
- reasoning or thinking visibility
- compaction markers and archived-history recall
- child-session references and host-owned navigation requests
- approval handling
- diagnostics visibility
- message actions such as copy, retry, or external open
- offline snapshot export or import for restore flows

Illustrative direction:

```csharp
public interface IOpenCodeSessionCapabilities
{
    bool SupportsModelSelection { get; }
    bool SupportsVariantSelection { get; }
    bool SupportsReasoning { get; }
    bool SupportsCompactionMarkers { get; }
    bool SupportsArchivedHistoryRecall { get; }

    IReadOnlyList<OpenCodeModelOption> AvailableModels { get; }
    OpenCodeModelSelection? CurrentModel { get; }
    IReadOnlyList<string> AvailableVariants { get; }
    string? CurrentVariant { get; }
}
```

## Recommended Interface Direction

The adapter is the seam. The control should not know whether the backing implementation is a CLI client, a direct agent runtime, a local process, or a remote orchestrator.

For the primary embedding path, that seam may remain hidden behind the control API so hosts can treat the control as a single black-box object.

When the runtime wants a URL or file opened, it should request that through the host boundary rather than expecting an embedded browser or file viewer.

When hosts want restore behavior without depending on a still-running runtime session, product code needs a runtime or session snapshot seam. The host should still own enablement, storage root, autosave timing, and retention policy, while product code can own snapshot and cache format details.

The first supported restore contract should target a stable resume point: recover conversation state and important metadata, then continue from a clean stable boundary rather than requiring exact continuation of arbitrary in-flight runtime internals.

When changes are needed inside upstream OpenCode code, prefer generic session, event, and request hooks over Avalonia-specific APIs or broad refactors. Investigate existing upstream hooks first, especially around the beta ADE client path, before designing new ones.

The public control contract should not expose raw runtime bundle paths, Bun or Node layout assumptions, or concrete CLI launch details even if the first shipping path temporarily bundles runtime assets in a repo-owned runtime package.

If the advanced mode remains public, any supplied session or runtime implementation must still honor the same approval, tool-activity, capability, diagnostics, and external-open contracts as the built-in black-box path.

The first adapter should also normalize upstream session events into richer control-facing concepts for:
- text and markdown message content
- reasoning and thinking content
- compaction events and compacted transcript boundaries
- model and variant metadata
- approval and question states

```csharp
public interface IOpenCodeSession : IAsyncDisposable
{
    string SessionId { get; }
    OpenCodeSessionState State { get; }
    IReadOnlyList<OpenCodeMessage> Messages { get; }

    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SubmitAsync(string text, CancellationToken cancellationToken = default);
    Task CancelAsync(CancellationToken cancellationToken = default);

    event EventHandler<OpenCodeSessionChangedEventArgs> Changed;
}

public interface IOpenCodeSnapshotSession
{
    Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default);
    Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default);
}

public interface IOpenCodeHostBridge
{
    Task<OpenCodeApprovalDecision> RequestApprovalAsync(OpenCodeApprovalRequest request, CancellationToken cancellationToken = default);
    Task<OpenCodeQuestionResponse> RequestQuestionAsync(OpenCodeQuestionRequest request, CancellationToken cancellationToken = default);
    Task OpenExternalAsync(OpenCodeExternalOpenRequest request, CancellationToken cancellationToken = default);
}
```

## Rendering Expectations
The first control slice should render:

- transcript messages for user, assistant, system, and tool-status entries
- prompt composer
- submit and stop actions
- explicit busy or status indicator
- composer-contained approval actions when the session requests one
- friendly error surface with retry path
- visible tool activity and related run-state surfaces

The next thin rich slice should render, when capabilities exist:

- model and variant display or selection when available
- reasoning or thinking display when available
- compaction markers or summarized-history markers when available
- diagnostics surface
- standard message actions such as copy, retry, or external open

The full intended control should also support, when capabilities exist:

- markdown rendering with code-block copy affordances
- broad enough data and events for future side-panel or auxiliary UI without reopening the core contract

It should not render:

- an embedded code editor
- an embedded browser
- a general file viewer pane

## Performance And Memory Requirements
- The transcript must be virtualized or otherwise bounded so long sessions do not realize the full visual tree at once.
- Markdown parsing should be incremental or cached per message revision rather than reparsing the whole transcript on every delta.
- Streaming updates should mostly touch the active tail message, not force full transcript rerenders.
- Compacted transcript ranges should render as lightweight markers or summary cards rather than retaining unlimited expanded history in memory.
- Reasoning or thinking surfaces should be collapsible and, by default, should not force heavy layout when hidden.
- The control should be able to evict rich render artifacts for older or compacted content without losing host-owned persistence.

## Built-In Surfaces And Host Overrides
- Built-ins such as model selector, markdown renderer, reasoning display, compaction marker UI, diagnostics flyout disclosure, and message actions should exist in the control.
- Each built-in should be individually disableable.
- Hosts should be able to replace those built-ins with external UI while still driving the same underlying session methods and signals.
- Styling should use normal Avalonia theming primitives rather than requiring hosts to fork the control template just to restyle common surfaces.

## First Slice Exclusions
Defer these until the basic boundary is proven:

- canonical ADE shell abstractions such as pane managers, project explorers, or company-specific workflow surfaces
- embedded code editing, web browsing, or general file viewing surfaces
- multi-session management inside the control
- docked IDE shell behavior
- provider-specific settings or credential UI inside the control; CLI-equivalent provider/account/config behavior is conservatively classified for first RC as OpenCode-owned provider/model facts only, and any future auth/config seam must stay OpenCode/provider-owned, optional, replaceable, non-secret by default, privacy-classified, and explicitly promoted before implementation
- persistent storage owned by the control itself
- exact continuation of arbitrary in-flight runtime state after restore
- plugin architecture or general extension marketplace concepts
- broad multimodal attachment workflows
- archived-history recall after compaction unless the runtime seam proves it cheaply
- every optional rich built-in at full fidelity at once; phase them behind the same capability and override model

## Acceptance Bar For V1
- a host can embed the control without adopting a full OpenCode app shell
- a host can wrap the control around its own subjective ADE workflow without adopting any sample/debug starter shell
- a host can subscribe to control signals and drive inputs programmatically for later custom ADE hookup
- URLs and file-open actions can be delegated outward instead of requiring embedded viewers
- any upstream OpenCode runtime changes are narrow, additive, and generic enough to preserve mergeability and future non-Avalonia reuse
- the control contract already leaves room for richer optional capabilities such as model selection, markdown, reasoning, and compaction without forcing hosts to use the built-in UI for them
- the host can use the control as a single black-box object for the normal path and still receive stable state back
- the public `Session` escape hatch remains honest as a preview/deferred path and requires explicit reset before active-session replacement or mode switching
- built-in OpenCode tools and tool activity remain available in the supported black-box path even though host tool override/control is deferred
- transcript updates stream live
- cancellation works cleanly
- snapshot export or import restores the session to a stable resume point rather than requiring exact in-flight continuation
- the public control contract does not depend on bundled executable paths or raw upstream runtime layout details
- the control can reset and rebind to a different session without leaking host assumptions
