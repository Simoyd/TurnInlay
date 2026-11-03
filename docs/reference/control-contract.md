# Control Contract

This is the current source/API contract for the reusable Avalonia control and native V2 Runtime. It is not a guarantee of reliability, security, platform support or release fitness. APIs remain preview; see [alpha status](alpha-status-and-known-limitations.md) and [compatibility](compatibility-versioning.md). The [native clean-break decision](../decisions/2026-11-01-native-v2-clean-break.md) authorizes direct replacement, not legacy migration.

## Ownership And Integration

| Concern | Owner |
| --- | --- |
| One active session's transcript, composer, status, operator affordances and presentation lifetime | `OpenCodeControl` |
| Normalized DTOs, capabilities, optional session interfaces and references | `OpenCodeAvalonia.Core` |
| Native HTTP/SSE, sidecar resolution/launch/leasing, session mechanics, read models and reference persistence | `OpenCodeAvalonia.Runtime` |
| Workspace identity, shell/navigation, storage/retention policy, credentials/provider UX, approval policy and surrounding tools | Host |
| One-control proof loop / early multi-pane shell | DebugHost / Zellij SampleHost, respectively |

The normal host embeds one black-box `OpenCodeControl`; it does not manage raw sidecar endpoint/auth/process objects. The advanced `Session` path is host-owned and preview, not a hardened third-party adapter framework. A reusable gap belongs under `src/`, not in a sample orchestration engine. Neither product nor bundled samples embed editor/browser/file-viewer/PTY surfaces or own host tool mediation. `IOpenCodeHostBridge` handles approvals, questions and external opens, not tool execution or provider credentials.

## Current Public Contract Snapshot

### Inputs

- `StartupMode` defaults to `Automatic`: visual attachment starts the built-in runtime in the background; the first eligible operation awaits startup. `HostManaged` leaves startup choreography to the host.
- `WorkspacePath` supplies the automatic workspace and session-menu workspace selector. Default is home when available, otherwise current directory. `RuntimeConfiguration` supplies explicit startup configuration.
- `RuntimeConfiguration` includes `WorkspacePath`, `ExistingSessionId`, `CreateSessionOnStart`, `RestoreLatestAutosaveOnStart`, `SessionTitle`, `ServerEndpoint`, `ServerWorkspacePath`, `AcquisitionKind`, `ExecutionTarget`, `Hostname`, `Port`, `PureMode`, `PrivateSidecarStateRoot`, `PreferredAgent` and `PreferredModel`. Native API permission is owned by the private profile's `experimental.avalonia.native_api_access` file setting, default off; the earlier preview `AllowNativeApiAccess` property and host-process environment opt-in are removed. [Native API access](native-api-access.md) owns file precedence and the deliberate full-authority connection grant.
- `AcquisitionKind` distinguishes built-in current-RID, managed WSL and external endpoint. Managed WSL requires an explicit supported distro and absolute Linux target workspace; external acquisition requires `ServerEndpoint`. `ServerWorkspacePath` is external-only. Control preflight checks local workspace existence for local/external startup, but leaves managed Linux path proof to Runtime.
- `StorageRoot` and `PersistenceOptions` are host-approved persistence inputs. Autosave is opt-in. Managed WSL additionally requires a versioned environment storage root even when snapshot persistence is disabled, to isolate its sidecar state.
- `Session` is mutually exclusive with built-in startup in one active control. It and direct Runtime constructors, optional session interfaces and `StageContextAsync` remain advanced preview seams.
- `HostBridge`; `RoutePendingRequestsToHostBridge` defaults false. Without that opt-in, approvals/questions stay in the built-in UI.
- `AllowUserInput`; `InteractionMode` defaults `Interactive`. `Monitor` suppresses operator mutation while retaining display/observation.
- `AllowMonitorChildSessionApprovalActions` defaults false. Hosts may enable it only for controlled child/subagent monitor panes: it permits the child's direct approval and approval debug-copy action, not questions, routed parent actions, prompts, Stop, model changes or other mutation.
- `PlaceholderText`, fixed `HeaderTitle`, `HeaderContent`, primary `ToolbarContent`, finite-width session-menu `ToolbarDetailContent`, `DiagnosticsEnabled`, and `FeatureToggles`.
- Feature toggles cover model/agent/variant selection, mentions, commands/shell, child navigation, runtime actions, task progress, Markdown/reasoning, compaction/recall, diagnostics and message actions. Capabilities and optional interfaces must also agree; a toggle does not manufacture support.

Current `OpenCodeControl` inputs use `DirectProperty`, including startup/configuration, lifecycle, host slots and behavior-bearing visual inputs. `HasRecordedUserMessage` and `HasUnreadOperatorInput` are read-only direct properties. This documents existing property contracts, not a new styling promise. Resource keys, including `OpenCodeControlReasoningBrush`, remain the narrow theming path.

### Outputs

- `ActiveSessionId` is null while initialized without a native conversation; it becomes non-null after creation/attach.
- `CurrentRunTarget` exposes normalized model/variant and primary agent, not host workspace/default policy.
- `ChildSessions`, `ChildTaskLifecycles` and `SessionBoundTasks` are defensively copied navigation/lifecycle/presentation facts. Task identity is structural `{ ParentSessionId, SourceMessageId, ToolCallId }`; StableIds are `v2:<base64url parent>.<base64url message>.<base64url call>`.
- `HasRecordedUserMessage` follows actual synchronized user history, not a submit click or empty session.
- `HasUnreadOperatorInput` is transient control-owned completion/actionable-input state, not persisted shell or runtime state. The built-in header dot follows it.

### Methods

| Family | Surface |
| --- | --- |
| Lifecycle | `StartAsync`, `ResetAsync`, terminal `ShutdownAsync`, `DrainPresentationAsync` |
| Prompt | `SubmitPromptAsync(string)`, text-plus-attachments and structured-submission overloads, `SubmitActiveRunFollowUpAsync`, `CancelCurrentRunAsync`, `RetryLastTurnAsync` |
| Context | `AppendVisibleContextAsync`; advanced `StageContextAsync` |
| Draft/focus | `SetDraftText`, `GetDraftText`, `AppendDraftText`, `FocusComposer` |
| Selection and execution | `SetModelAsync`, `SetVariantAsync`, `SetAgentAsync`, `ExecuteCommandAsync`, `ExecuteShellCommandAsync`, `ExecuteRuntimeActionAsync` including source-aware invocation |
| References | `ExportSessionSnapshotAsync`, `ImportSessionSnapshotAsync` |
| Advanced diagnostic correlation | `CreatePermissionDebugInfoParentSourceSnapshot`, `CreatePermissionDebugInfoEventRefreshStatusSnapshot`, only after host binding validation |

### Events

`PromptSubmitted`, `StartupRequested`, `RecordedUserMessageStateChanged`, `CancelRequested`, `SessionStateChanged`, `MessageInvoked`, `ApprovalRequested`, `PendingInteractionStateChanged`, `ExternalOpenRequested`, `SessionNavigationRequested`, `ChildSessionsChanged`, `ChildTaskLifecyclesChanged`, `TaskStarted`, `TaskFinished`, `UnreadOperatorInputStateChanged`, `PermissionDebugInfoRequested`, and `ErrorRaised` remain control signals, not raw native event envelopes.

Public control events run on `Dispatcher.UIThread`. Background fire-and-forget notifications are posted; awaited public operations retain their delivery semantics. UI-affecting draft/focus methods marshal to that thread. `OpenCodeSessionChangeKind` is flags-based; consumers must not assume a single lane. Title, transcript, state, capabilities, interactions and activity have distinct lanes. Async interaction failures reach `ErrorRaised` rather than escaping as unhandled UI exceptions.

## Lifecycle Rules

- Built-in startup is valid only with no bound session and no public `Session`. Same-control starts serialize; different controls may start concurrently and share compatible internal process leases.
- Startup is lazy by default: initialize transport/catalogs without an empty native session. Explicit `ExistingSessionId`, valid enabled autosave restore or `CreateSessionOnStart` requests an active session. Explicit ID wins over autosave. Exact-ID attach validates native identity and adopts its canonical execution location, including a conversation moved while detached.
- Automatic startup failure remains visible and actionable. Draft clearing/restoration is version-owned so a failed old submission cannot overwrite newly typed text.
- Active session/mode replacement requires `ResetAsync` or a fresh control. Reset detaches subscriptions, clears UI/public binding and disposes only control-created sessions. Host-provided sessions survive reset and shutdown.
- `ShutdownAsync` is terminal for that control instance: cancel startup, await lifecycle settlement and owned disposal without timeout abandonment. Restart requires a fresh control.
- Visual detach alone does not dispose the session. Hidden controls retain required non-transcript observation but defer presentation work, then apply one cumulative catch-up when visible.
- Await `DrainPresentationAsync` before visually detaching/replacing an owner with active transcript presentation. Retirement cancels and drains selected reads, parsers and queued callbacks; obsolete completion cannot publish into the new lifetime.
- The pane's configured root workspace and the conversation's execution directory are distinct. Native `session.moved` follows the same conversation from root to worktree, back to root and onward to another worktree without changing host workspace identity, session ID, presentation owner or process lease. Placement comes from the reduced canonical session state, not arbitrary envelope paths or the move tool's admission response.
- Runtime follows explicit native moves; it does not interpret Git push/cleanup commands or relocate a conversation when its working directory is deleted. In a continuous worktree conversation, return the native session to root at a completed move boundary before removing the old worktree. This requires no application configuration change.
- `/new` calls `IOpenCodeConversationLifecycleSession.StartNewConversationAsync`: retire selection/subscription/presentation, reset execution location/catalogs to the original resolved pane root, clear that root's enabled exact autosave reference, retain initialized transport/lease, and wait for the next content operation to create a new session **at the root**. It does **not** move/delete the old native session, revoke its rules, erase its native approval metadata or rerun startup restoration.
- `OpenCodeRuntimeSessionRunner` owns one session independently of control visibility. Attach/detach changes observation, not lifetime; disposal releases the session. Hidden notifications cover busy-to-ready/fault, pending interaction and catalog invalidation. It is not a shell router, archive/delete service or sample orchestration layer.

## Native Session And Event Transport

Runtime initializes through `/api/info` and location resolution, then uses `/api/session` and the shared native `/api/event`. Native events carry `type`, `data`, optional location and existing durable position metadata; there is no wrapped V1 payload adapter.

- Built-in compatible sessions lease one manager-owned process/hub. Attached and verified-child events route by exact native session identity regardless of placement, so an asynchronous move consumer cannot lose already-arriving destination events. Workspace-wide catalog subscribers still require their selected location and never receive locationless execution facts. Location shutdown is checked against effective placement in the ordered session consumer; shutdown of a former location cannot fault a moved conversation.
- Subscribe before reading the authoritative baseline; reconcile covered and newer native events atomically using native sequence/watermark facts. No `Last-Event-ID`, durable client replay, polling, alternate event endpoint or second reducer/store is provided.
- Advanced external sessions may reconnect after classified EOF/network/5xx/connect-or-idle loss on the **same** `/api/event` route, after the existing one-second session-owned delay. They dispose/drain the old subscription and reacquire a fresh authoritative baseline; writes reject during the gap. Cancellation ends the recovery lifetime. Malformed protocol, auth and read-model/handler failures are terminal. Built-in current-RID and managed WSL terminal stream failures do not automatically reconnect.
- Exact `BuiltInCurrentRid` accepts complete native event and transcript bodies rather than truncating large success payloads. External/managed-WSL SSE retains 80 MiB logical UTF-8 event and 80 MiB + 4 KiB physical-line limits; breach fails delivery, never truncates. Native identity/envelope/ownership and canonical read-model validation precede publication. These claims do not override independent context/snapshot/rendering bounds or imply unlimited rich UI rendering.
- Each subscriber has its own single-reader delivery lane; cancellation/disposal drains it and prevents queued callbacks from succeeding after retirement. Diagnostics are metadata-only; payload byte measurements may be unavailable rather than reserializing bodies merely for diagnostics.
- A live move queues catalog refresh on the existing catalog consumer, not the ordered session consumer. Slow catalog I/O therefore cannot block a return move or prevent its old-location result/failure from being retired; the catalog subscription owns queued work cancellation, failure observation and disposal.

## Prompt, Pending Input And Stop

- Ordinary control submission remains Ready-gated and honors user-input/question gates. Attachments require structured prompt support. Runtime maps text, files and agent mentions to native prompt fields; model/agent selection is session-owned.
- Native `/prompt` receives a preallocated inbox ID. Durable admission is distinct from visible message delivery and provider execution. Identical text can be separate admissions; Runtime does not retry uncertain writes or fabricate accepted output.
- `IOpenCodeActiveRunPromptSession` admits prompt-only follow-up while the existing run is eligible and no operator interaction blocks it. `IOpenCodePendingInputSession` exposes pending IDs, queue/steer changes and cancellation before delivery. These are native durable inbox operations, not a local host queue.
- Stop posts `/api/session/{id}/interrupt` with `resume=false`, then cancels pending inbox items by ID. Native execution/events own terminal truth; an HTTP return is not proof that all later events have arrived or that the provider completed successfully.
- Retry is available only for the eligible latest failed/interrupted user prompt with no active execution/input. Earlier or archived failures, successful turns and active/pending states do not authorize it. Retry dispatch is a new explicit operation, not automatic recovery of an uncertain admission.
- Retry stages native revert but never commits it eagerly. Native prompt preparation must succeed before native admission commits the staged revert; cancellation or preparation rejection leaves the original recoverable through Redo. An uncertain transport write is not retried or treated as proof of admission: reattach to native authority.
- Native `experimental.retryHistory` supplies historical budget/positions/timestamps/disposition. Native policy permits ten general retries and separately three timeout retries. Controls displays those producer facts; it does not retain the old five-retry policy or infer exhausted/successful output from UI state.

## Context

- The header shows the latest recorded assistant token total in the current transcript window, not cumulative session spend. Native Runtime supplies `tokens.total` as input + output + reasoning + cache read + cache write, matching native `TokenUsage.total`; the existing control adds any separately labelled staged estimate and calculates a percentage when the selected model has a known context limit. Missing or unusable usage remains unknown, not an invented zero. Compaction-request usage is not the replacement context size and does not populate this diagnostic. Live step settlement, reattach and selected historical messages share the same normalization; expanding old history does not replace the current header count.
- `AppendVisibleContextAsync` uses `/api/experimental/session/{id}/visible-context`: an ordinary persisted visible user/history message marked as host-visible context, without waking execution. It can create/attach a lazy session; it neither edits the composer nor raises `PromptSubmitted`. The returned mutation enters current state and later baseline history. DebugHost's context helper uses this path.
- Advanced staged context uses `/api/experimental/session/{id}/staged-context`, not transcript rows. Stage is idle-only, replaces by ID and supports explicit clear-by-ID/all. Existing per-item limits are 4,096 UTF-16 units for ID/label and 512 Ki UTF-16 units for text.
- Staged bodies live in the native session's private row. Explicit manual prompt admission binds them; provider-attempt commitment consumes them. They do not automatically restore after dispatch and do not enter transcript, compact bodies, snapshots or diagnostics. Body-free count/UTF-8-byte/estimated-token status is not authoritative provider usage. Admission alone does not mean consumption.
- Caller cancellation can stop before dispatch. After dispatch the native transaction and Runtime lifetime/deadline own the write. Malformed successful receipts or uncertain transport outcomes fail closed without a blind retry; recreate the connection to load native authority. No draft, prompt or synthetic-transcript fallback exists.

## Catalogs, Commands And Actions

- Runtime reads native `/api/provider`, `/api/model`, `/api/model/default`, `/api/agent` and `/api/command` in the current execution location and reloads them on relocation. Each read captures one location for the entire catalog; an old-location completion cannot publish into a moved session. Superseded old-location failures are discarded too (for example, after removing a completed worktree), while current-location failures remain errors; no read is automatically retried. It validates catalog identities, duplicate rows, enabled model facts and variants before publishing normalized display/execution choices. Missing context limits remain unknown.
- Public catalog data is allowlisted: IDs/names, variants, context/reasoning facts, defaults and current selections. Raw provider settings, request headers/body overlays, credentials, account/org/OAuth data and provider-config mutation are not product contracts. No special legacy provider route survives for external endpoints.
- Native session catalog uses `/api/session` with execution-directory/search filters and opaque continuation cursors. Child listing is exact-parent scoped rather than directory scoped, because children can retain another location. Later pages follow the cursor rather than reconstructing its filters. Exact lookup/attach/fork validate identity and native placement, not equality with the pane root; directory-filtered lists still reject unrelated locations. Catalog entries come from native authority, not autosave files. Hosts own navigation.
- `/api/fs/find` backs file mentions in the execution directory; stale-location search results are discarded after a move. Location routes carry explicit location queries, while native session routes resolve current placement by exact ID; Runtime does not mutate a shared directory HTTP header. Runtime commands execute `/api/session/{id}/command`; one-shot shell uses `/shell`. This is not a terminal emulator. Native todo metadata maps to read-only `OpenCodeTodoItem`; there is no old todo HTTP route.
- Compact posts `/api/session/{id}/compact` with a preallocated ID and steer delivery. Admission is not compaction completion. Typed native compaction messages/events and the transcript read model own presentation.
- Undo posts `/api/session/{id}/revert/stage` with current user `messageID` and `files=true`; Redo deletes `/revert`. These follow native revert semantics, not a promise of transcript-only rollback. The selected prompt is not restored into the draft.
- Fork posts `/api/session/{id}/fork` with optional `before`; response identity/location must identify a new fork of the source. `SupportedSourceMessageIds` gates selected-message actions; foreign, assistant or unavailable sources reject before dispatch.
- Native sharing has no route: Share/Unshare are absent from native capabilities and reject before HTTP. General action types remain for a host-supplied session that explicitly supports them; they do not create a built-in compatibility service.

## Permissions, Forms And Child Ownership

- Direct approvals use native session permission replies. `Always` appends native **session** rules marked `experimental.inherit=false`, then sends `once`; it never grants project-wide native `always`. Native child creation and fork projection exclude only rules explicitly marked non-inheritable, preserving intentional native/host policy inheritance and the owning session's grant on reattach. Routed Always uses the same marker on the child owner. A failed/uncertain reply does not fabricate resolved display history. Old completion cannot remove a replacement pending request.
- Successful decision history is stored in the owning native session's `ocaApprovalHistory` metadata, independent of host snapshot autosave. It is a display history, not a compliance log or separate OCA grant engine. `/new` clears the current presentation, not the old session's stored rules/history.
- Native Forms map typed visible fields/options to question UI, including scalar/multiselect answers and cancellation. Active direct approval or question takes precedence over both routed child kinds. Controls recheck clicked `(SessionId, RequestId)` before answering.
- Native `subagent` tool state carries typed experimental origin: exact parent session/message/call, child session, prompt, agent and fresh/resumed/background facts. Generic experimental invocation receipts provide current/routing/tool/count/timing/result facts. Duplicate/ambiguous, mismatched, reverted or stale origins cannot authorize routing.
- Client rechecks displayed pending facts and current foreground receipt immediately before routed mutation; the native interaction endpoint independently checks exact invocation/prompt, pending wire facts and running tool ownership. Background jobs, including resume of a still-running background job, do not become foreground routing authority.
- Parent/child directory moves do not erase verified invocation identity or implicitly move the other session. Receipts retain the parent/child/prompt/tool and workspace-identity checks; routed permission/form handling resolves the child's actual location-owned service, not the parent's current directory.
- Routed Always rules/history belong only to the child session. Confirmed history projects into the parent only when child message/tool identity belongs to that invocation. Parent and child reload preserve Always despite native once echoes; unrelated resumed history is not borrowed.
- Current and explicitly selected parent history share one child projection owner. Generation/selection retirement prevents late receipt reads after deselection/reset/disposal. The full child result remains the native parent tool body; activity caches discard receipt output and do not crawl/store child transcript bodies.
- Public fresh-only `TaskStarted`/`TaskFinished` semantics and host navigation ownership remain. A native receipt can provide per-invocation activity/count/duration for resumed calls without inventing a fresh task event. Raw child prompts/output/errors are not activity-line content.
- The bounded session approvals manager is review/pending-action UI, not a policy editor/revocation surface. Host-bridge routing remains opt-in, generation/request-owned and reset-cancellable; controls/bridges do not write a second history record.

## Transcript And Presentation

[Transcript projection](transcript-projection.md) owns the detailed renderer/read-model rules. Core messages remain normalized; upstream objects do not become host UI contracts.

- Native canonical messages plus existing sequence numbers are body authority. The generic experimental transcript read model returns coherent current rows, pending inbox, completed-region descriptors and watermark. Startup does not read archived bodies. Selection reads one complete region and optional separate predecessor summary; no extra compaction body table exists.
- One Runtime presentation owner and one expanded region; read cancellation, generation/selection fencing and drains prevent stale publication. History is copy-only, including failed archived prompts. There is one transcript scroller and no control-owned second body loader.
- Current user prompts, Working and successful Final rows retain canonical identities. Native follow-up uses actual inbox/user/working/final facts, not a fabricated continuation notice. Failed/interrupted compaction remains visible without a successful region or Final.
- Work in the current unfinished suffix remains directly visible. Runtime permits its completed interval to group under Working only after recorded native turn completion covers a successful assistant Final; a completed provider step alone is insufficient. Previously completed intervals keep their existing disclosures, and the same rule applies after reattach. No forced-open/forced-close timer or new disclosure state is introduced.
- Native tool IDs normalize into existing Core names/presentation facts. The upgrade does not redesign chrome/layout. Raw detail/copy remains source-preserving while collapsed title/activity fields remain bounded and safe.
- Stable-row reuse, off-thread Markdown parsing, below-input-priority one-batch presentation, hidden deferral and stale-parser retirement remain control-owned. One pending Markdown revision keeps the last accepted structured result; safe renderer failure/oversize fallbacks remain visible.
- User-intent bottom lock follows new content until explicit scrolling leaves the bottom. Non-following readers retain a realized message anchor; manual detail inspection pauses follow and anchors the clicked detail. Tool expansion/focus identities survive compatible replacement without stealing focus after operator movement.

## Composer, Unread And External Opens

- Enter submits; Shift+Enter/Control+Enter insert a newline. Exact Control+T cycles available variants, including the private semantic-null Default row, only when eligible and outside suggestion/IME handling.
- Session/startup errors and control-action failures are visible in a conditional **Session error** card in the existing composer notice stack, without opening a menu. The explanation wraps, is selectable and automation-labelled, remains visible in Monitor mode, and does not steal focus or add retry/dismiss behavior. A later submission rejection preserves the causal runtime error and draft. Authoritative error clearing, reset or a new session clears the notice. Async failures retain their originating lifecycle/history/bridge ownership and recheck it on the UI thread before updating the notice or raising `ErrorRaised`; retired work cannot contaminate a replacement session.
- Ready and eligible active-follow-up actions both say `Send`; active follow-up never routes commands/actions/context through that admission path. Queued adornment is transient presentation, not proof of provider consumption.
- `@` mentions, runtime `/` commands, control-local action aliases (`/compact`, `/summarize`, `/undo`, `/redo`, `/fork`) and one-shot `!` remain capability-gated. Unknown/disabled/argument-bearing action text follows ordinary prompt rules. `/new` is separate lifecycle behavior. Attachments survive the compact command transaction; newer drafts are never overwritten by old failure restoration.
- `Ctrl+P` and the session menu open a control-local command palette. Retry is an eligible latest-turn action, not a new transcript retry button. Prompt/shell history is volatile and editor-first; it does not replay binary attachments or executed slash commands.
- Pending approvals/questions replace ordinary composer input; Stop remains available when cancelable. The monitor exception is direct-child approval-only. The session menu exposes bounded approval-manager access, not an unbounded row list.
- Completion unread requires newly observed eligible completed output, not initial/restored history or generic Ready. Pending unread keys exact kind/session/request, honors direct-over-routed precedence, and does not resurrect acknowledged identities. Interactive pending unread is not suppressed by `AllowUserInput=false`; generic Monitor has none. Eligible completion clears after about three seconds of actual composer focus, pending unread after equivalent dwell in its own visible surface or request disappearance. Pending-first completion can remain latent; an older completion suppressed by a later request does not reappear.
- Accepted external targets raise contextual host requests. `HostBridge` owns them when present; otherwise a subscribed `ExternalOpenRequested` handler owns them. Only with neither does the control use the OS default opener. No embedded viewer/browser is added.
- Exact `http`/`https`, `file`, drive and relative/path-like targets are accepted by known surfaces. Unsafe schemes remain inert. Default local opening resolves safe relative paths against the workspace and strips source line suffix/fragments; host callbacks retain original targets. Managed-WSL file targets require explicit host handling/mapping; URLs may use the ordinary default route.
- Markdown links keep selectable labels, exact target context and keyboard/context actions; plain drag/click selects, Ctrl/Cmd-click opens only a verified link hit. Diagnostics/debug copy expose bounded allowlisted correlation facts, not raw payloads, credentials, file contents or prompt bodies.

## Snapshots And Persistence

- `OpenCodeSessionSnapshot.CurrentSchemaVersion` is **3**. It is a body-free exact-session reference with bounded title/status/error/preferences/notices/checkpoints and optional presentation state, not a session database backup. The serialized envelope limit remains 8 MiB. Older schemas reject; no reader/migration/alias is provided.
- Host autosave requires `PersistenceOptions.Enabled`, `AutosaveEnabled` and a nonblank approved `StorageRoot`. Runtime writes one original-root-keyed reference under `native-v2`; moves do not change its filename or snapshot workspace. An explicit session ID wins at startup, and reopening the exact ID resolves its current native execution location. This is not the former per-session snapshot-retention engine.
- Import requires matching workspace, valid current schema/session identity and no active execution, then attaches live native authority. It does not replay transcript, approvals, inbox, tool activity or cached task state from a snapshot. Controls applies optional presentation state only after successful Runtime import.
- Presentation state retains stable operator overrides for rendered tool/Working/generated-context owners only. Reasoning/compaction selection and unloaded/deselected owners are volatile. Tool rows default collapsed for every status; no old pending/running-default-open rule remains.
- Session rules and approval history live in native session metadata, not snapshot files. Native sidecar state uses fresh private `data/opencode-v2.db`; old external data is untouched and never automatically imported.

## Launch And Security Boundary

- Built-in support is exact custom-source/version/current-RID/name/hash/provenance locked; [immutable launch](../decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md) and [startup security](../decisions/2026-05-04-sidecar-startup-connection-security.md) remain binding. Official binaries, stale caches, ambient PATH, source launch, arbitrary suffixes and dynamic sidecar negotiation are unsupported.
- Built-in launch is loopback-only with generated header-only Basic auth, fixed username `opencode` and owned `OPENCODE_PASSWORD`. Query tokens/cookies are not alternate authentication. PureMode selects the existing empty plugin source, not an obsolete `--pure` CLI flag.
- Ordinary control APIs, lease identity, provenance and diagnostics remain secret-free. Only the explicit [native API connection channel](native-api-access.md) and protected profile registration expose the opted-in endpoint/credentials to trusted clients. Controlled tool/subprocess environments scrub sidecar-only variables while preserving ordinary provider/user environment; in-process plugins can still observe their own process environment, so this is not a sandbox guarantee.
- Private profile isolation uses `OPENCODE_AVALONIA_ENVIRONMENT_ROOT`; it does not rewrite generic HOME/XDG/user roots. Managed WSL has its distinct native state scope and allowlisted launch environment, not inherited arbitrary `WSLENV`.
- Linux executes sealed copied bytes; Windows retains verified namespaces/file handles, validates the suspended process image and uses Job Object containment. Managed WSL retains descriptor/sealed-byte verification. macOS built-in launch remains unavailable. No platform proof is inferred from source presence.
- Failed initialization releases acquired leases. Built-in startup failure latches remain target-scoped; explicit host `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()` clears them without killing healthy leases. Caller cancellation does not latch; sample pane retries must not silently reset them.

## Validation And Excluded Work

Accepted native source and Linux/current-RID proof are in [current state](../architecture/current-state.md); all intermediate failures and bounded receipts remain in [validation history](../architecture/2026-11-01-sidecar-validation-history.md). Independent source review and targeted repair verification are complete. Windows, managed-WSL execution, GUI/manual provider quality and release acceptance are not claimed.

Host command executors, host tool override/mediation, provider/account UI, full desktop shell parity, broad third-party adapter compatibility and multi-RID distribution remain excluded/deferred unless explicitly promoted. Historical V1 plans preserve evidence, not current routes, retry policy or persistence requirements.
