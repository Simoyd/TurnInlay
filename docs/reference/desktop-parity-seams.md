# Desktop Parity Seams

> This is a source/seam classification reference, not evidence that the listed paths are usable or supported. OpenCodeAvalonia is a security-unaudited alpha; functional status is authoritative only in `docs/reference/alpha-status-and-known-limitations.md`.

This reference captures the current seam-level parity posture between OpenCode Desktop and OpenCodeAvalonia. It is intentionally concise and decision-oriented so future work can survive context compaction without re-litigating the same transport and shell boundaries.

## Mental Model

The [native V2 decision](../decisions/2026-11-01-native-v2-clean-break.md) supersedes old V1 endpoint/event-shape requirements in this reference, not the shared-runtime, product-boundary or security requirements.

OpenCode Desktop and OpenCodeAvalonia both talk to OpenCode runtime state through HTTP/SSE server routes. The difference is not the core runtime transport; the difference is which layer owns native shell concerns.

| Layer | OpenCode Desktop | OpenCodeAvalonia |
| --- | --- | --- |
| Native host layer | Tauri/Electron main process | Avalonia/.NET host process |
| Native bridge | IPC between web renderer and native host | Not needed for product code; .NET already runs native/in-process |
| Runtime transport | HTTP/SSE to OpenCode server/sidecar; WebSocket only for PTY terminal | HTTP/SSE to OpenCode server/sidecar |
| Runtime ownership target | One app-level sidecar/server with many sessions | Promoted direction: one app/process-level validated custom sidecar with many per-control sessions |
| UI shell | Desktop app owns routes, tabs/navigation, app settings, terminal/editor/browser-style surfaces | Host apps own shell composition; reusable control owns one active session surface |

## Venn Summary

| Common To Both | Desktop-Only Or Shell-Owned | OpenCodeAvalonia-Specific |
| --- | --- | --- |
| HTTP routes for sessions, prompts, messages, status, providers, agents, commands, shell, permissions, questions, actions, files, todos, and events | Native IPC for renderer-to-host operations | Custom-sidecar-only artifact validation |
| SSE event stream for runtime/session state | Tauri/Electron updater, window controls, notifications, native storage, WSL/display settings | Normalized .NET contracts and `OpenCodeControl` events |
| Runtime-owned tool execution | Native file/folder picker bridge | `HostBridge` for approval/question/external-open routing |
| One sidecar/server can host many sessions | PTY terminal WebSocket UI | Local stable snapshots/autosave/import/export |
| App/client filters events into current view state | Desktop app routing/session list/pane composition | Avalonia transcript projection, compact-region recall, and control-local command palette |

## Desktop Parity Decisions

| Decision | Keep Same As Desktop? | Why |
| --- | --- | --- |
| Runtime communication is HTTP/SSE server routes | Yes | This is the real sidecar/runtime seam and keeps upstream mergeability. |
| One sidecar/server can host many sessions | Yes | Desktop proves this topology; multi-control hosts should not start one sidecar per control. |
| Shared event fanout should be manager-owned | Yes for the built-in managed path | Desktop uses app-wide event demux. OpenCodeAvalonia centralizes shared-sidecar events in runtime, not in host or control orchestration. Same-workspace and cross-workspace internal process sharing now use one manager-owned fanout path. |
| `/global/event` is the managed shared-manager stream | Yes for built-in leases | Its wrapped `{ directory, payload }` shape fits one-server-many-session fanout; the runtime manager unwraps/demuxes by normalized directory and authoritative uppercase session id so matching session-scoped payloads survive mapped-drive directory alias mismatches without leaking other-session or directory-scoped events. |
| Native IPC bridge | No | Desktop needs IPC because the UI is a web renderer. Avalonia/.NET is already native code, so product code should call runtime/OS/host callbacks directly. |
| Tauri/Electron updater/window/storage/WSL bridge | No | These are desktop shell concerns, not reusable control/runtime contracts. |
| PTY terminal WebSocket UI | No for reusable control | PTY is an embedded interactive console/terminal pane, not LLM chat transport. It belongs with external editor/browser/viewer/terminal shell surfaces. |
| One-shot `!` shell command | Yes | This is runtime-owned session behavior through `/session/{sessionID}/shell`, not a terminal emulator. |
| Desktop app command palette implementation | No | OpenCodeAvalonia may provide control-local actions, but should delegate runtime commands/actions through normalized contracts rather than porting app shell code. |
| External open behavior | Same split, different mechanism | Desktop uses `Platform.openLink/openPath`; OpenCodeAvalonia raises contextual open requests to the host. |
| Provider/auth/config UI | Split | Desktop-shell settings UI is not core control parity. WU9 conservatively classifies first-RC provider/account/config parity as OpenCode-owned provider/model facts only: keep credential/auth/OAuth/account/config mutation and provider-settings behavior out of OpenCodeAvalonia support, and add optional non-secret status/pass-through seams only after an explicit promoted host-framework need is privacy-classified. |
| Full desktop shell parity | No | This repo ships a reusable control-first ADE framework foundation, not OpenCode Desktop in Avalonia. |

## Interactive Decision Ledger

This ledger tracks the current user walkthrough state. Rows marked `Locked` are accepted product direction for future implementation planning. Rows marked `Pending` are the next decision candidates and must not be treated as accepted until the user explicitly locks them.

| # | Decision | State | Current lock or pending question |
| --- | --- | --- | --- |
| 1 | Sidecar topology | Cross-workspace runtime slice and startup security implemented | Built-in compatible sessions now use one runtime-owned shared validated custom sidecar per compatible process lease key, with per-workspace lease/bootstrap state, per-session leases, loopback-only launch validation, generated internal Basic auth, and no host-owned singleton endpoint plumbing in the normal path. Directory/request/event/session isolation and connection-security behavior are enforced in runtime tests and current-RID sidecar smoke coverage; repo-local `AGENTS.md` instruction-context isolation remains deferred for later user manual/live host sample validation and is not claimed as completed proof. |
| 2 | Event stream model | Locked and implemented for managed path | `/global/event` is the shared-sidecar event source for the runtime-owned fanout manager. Missing or incompatible stream shape fails closed instead of silently hiding behind fallback behavior; cursor replay remains unsupported. |
| 3 | PTY/WebSocket terminal boundary | Locked | Interactive PTY terminal/WebSocket UI is outside `OpenCodeControl`; one-shot `!` command parity remains in scope as normalized runtime/session output. |
| 4 | Native IPC/Tauri/Electron bridge | Locked with parity blocker | Do not port Desktop native IPC as a mechanism while Avalonia/.NET has equivalent native capability. If parity requires a missing Avalonia/.NET host callback or runtime seam, raise that gap to the user as a blocker. |
| 5 | Desktop shell surfaces | Locked with WU9 provider/account/config classification | Editor panes, browser panes, file viewers, updater UI, window controls, and terminal panes are not reusable-control requirements. WU9 classifies provider/account/config behavior conservatively for first RC: consume OpenCode-owned provider/model facts, keep credential/auth/OAuth/account/config mutation and provider-settings UI out of product support, and promote any optional non-secret status/pass-through seam only after a concrete privacy-classified host-framework need. |
| 6 | Composer command parity | Locked | Keep CLI/runtime composer parity in scope through normalized prompt parts, `@` mentions, runtime `/` commands, private control-local runtime-action aliases, `/new`, and one-shot `!` shell commands. Keep the current C# composer resolver as the supported implementation, use Desktop/app behavior as a semantic reference, and promote an upstream generic compose-resolution seam only if richer file-range/comment/context semantics become current scope. Command preview/resolution is polish, not a current Desktop parity blocker. |
| 7 | Provider/account/config CLI parity | Locked provider/model-only; status/pass-through unpromoted | Provider credentials, account state, auth policy, provider policy, provider settings, OAuth flows, and config mutation remain OpenCode/provider/host-owned. OpenCodeAvalonia consumes OpenCode-owned provider/model facts; optional replaceable non-secret status/pass-through seams require a later promoted, privacy-classified host-framework need. Missing credential UI is not a blocker by itself. |
| 8 | Session lifecycle/navigation parity | Locked with CLI-gap escalation | Keep one active session per control while exposing CLI-equivalent new/resume/session-list/child-session facts through normalized contracts and host navigation requests. Subagent/child-session navigation parity is required; any CLI-supported session list/resume flow not exposed by the control/runtime is a parity blocker, not a shell-only dismissal. |
| 9 | Approval/question/permission parity | Locked | Match upstream CLI runtime approval/question/permission semantics while keeping final policy and optional dialogs host-mediated. |
| 10 | Tool/action visibility parity | Locked for parity pass; advanced override deferred | CLI-equivalent tool/action activity and results are in scope for visibility. Host tool override/control is a later advanced option to keep in the roadmap, not part of this desktop/CLI parity pass. |
| 11 | File/mention/attachment parity | Locked | Preserve CLI-equivalent file search, `@` mentions, and prompt attachments through upstream-compatible prompt parts or a future compose seam, without embedding a file browser/editor. |
| 12 | Persistence/settings/auth/storage boundary | Locked | Host app preferences/settings, storage location, retention policy, workspace identity, app-shell persistence, and native storage mechanisms are host-owned. Provider/account UI is not required for first RC; optional provider/account pass-through/status UI may be promoted later only over OpenCode CLI/runtime-owned behavior and must not own secrets, credential storage, auth policy, provider policy, account/org policy, or app settings. |

## First-Release Parity Scope

First release should target a reusable OpenCode operator control/runtime foundation, not an Avalonia clone of OpenCode Desktop. CLI/TUI/Desktop parity is current scope only when it strengthens the embedded single-session operator surface or the reusable runtime foundation behind it.

Support tier rule: product-supported wrappers belong under `src` only for the reusable operator/runtime foundation. Host shell, settings, and niche ADE behaviors should be handled through illustrative samples or implementer playbooks, and obscure upstream OpenCode route families should become OpenCodeAvalonia contracts only after explicit promotion. This repo must not promise a permanent one-to-one wrapper for every OpenCode API.

Do now for first release:

- preserve custom current-RID sidecar validation and fail-closed unsupported-artifact behavior;
- preserve loopback-only built-in sidecar launch and generated internal Basic auth without public credential storage or auth settings, while treating the `OPENCODE_SERVER_USERNAME`/`OPENCODE_SERVER_PASSWORD` sidecar environment handoff as Desktop-equivalent runtime behavior rather than a guarantee that upstream-owned shell/tool/plugin children cannot observe inherited environment;
- preserve automatic shared app/process custom sidecar leasing before claiming multi-control host readiness, including cross-workspace process sharing with request/event/session/directory isolation while deferring repo-local `AGENTS.md` instruction-context isolation to later user manual/live host sample validation;
- preserve manager-owned `/global/event` demux/fanout for the managed built-in path, or raise sidecar/event gaps as blockers;
- keep one active session per control while exposing session list, resume, new conversation, fork, and child/subagent navigation facts through normalized contracts and host navigation requests;
- match upstream runtime approval, question, permission, cancellation, and safety semantics while keeping policy/dialog ownership host-mediated;
- surface OpenCode-owned tool/action activity and results without adding host tool mediation;
- preserve file search, `@` mentions, prompt attachments, runtime `/` commands, private runtime-action aliases, `/new`, and one-shot `!` within the current C# composer resolver;
- match selected TUI/Desktop Compact lifecycle on the existing `/summarize` route: exact `/compact` or `/summarize` text clears after local request start, attachments remain, provider completion does not hold the control task or Stop, and persisted events—not the detached HTTP response—own compaction presentation;
- preserve the WU9 provider/account/config classification: compact connected provider/model facts from selected-sidecar `/provider/runtime` remain the built-in first-RC surface while advanced external endpoints retain `/provider`; provider auth, account/OAuth behavior, config mutation, credential storage, and provider-settings UI remain unsupported unless a later plan explicitly promotes a non-secret status/pass-through seam;
- keep snapshot/autosave/import/export truthful under shared topology without persisting raw sidecar/process internals;
- validate changed runtime/control seams with current-RID Windows proof against the repo-selected custom sidecar and fail-closed tests for operational route failures.

## Locked Out Of The Reusable Product

These are not first-release omissions. They are locked out of the reusable product/control boundary unless a future durable decision explicitly changes that boundary:

- full OpenCode Desktop shell parity as a product target;
- Tauri/Electron native IPC as a mechanism;
- embedded PTY terminal/WebSocket terminal UI inside `OpenCodeControl`;
- embedded editor, browser, or general file-viewer panes inside `OpenCodeControl`;
- OpenCodeAvalonia-owned credential storage, auth policy, provider policy, or provider settings ownership;
- `SampleOrchestration` or an equivalent sample orchestration engine;
- speculative separate sidecar pools without firm user confirmation;
- porting Desktop TypeScript/Solid composer internals into Avalonia product code.

## Host-Owned Scope

These may exist in downstream host apps outside this repo, but they are not OpenCodeAvalonia reusable product obligations or bundled sample-host deliverables:

- app routes, tabs, panes, docking, navigation stack, workspace chrome, and window layout;
- updater UI, window controls, app preferences, native settings, and workspace identity;
- storage location, retention policy, autosave enablement policy, and app-shell persistence;
- surrounding editor, browser, file viewer, and terminal surfaces;
- approval policy and optional approval/question dialogs;
- provider/account UX and credential handling; optional replaceable OpenCode-owned non-secret status/pass-through UI may exist only after a concrete host-framework need is promoted;
- command/MCP/skill/custom-tool configuration UI and organization policy.

## Advanced Or Deferred OpenCodeAvalonia Work

These are possible future OpenCodeAvalonia work items, but they are not first-release parity blockers and require explicit promotion before implementation:

- host slash command provider/executor contracts;
- host tool override/control mediation;
- advanced typed clients or implementer playbooks for niche OpenCode route families;
- richer Desktop compose semantics such as selected file ranges, comments, synthetic notes, comment metadata, mentions inside comments, and optimistic message-part projection;
- deeper command preview/template expansion/side-effect previews beyond current `GET /command` metadata;
- multi-RID sidecar distribution, package acquisition, signing/checksum policy, release CI evidence, non-Windows validation, and package release readiness;
- formal accessibility validation;
- broader stable API minimization.

Zellij-parity public sample-host work is not reusable-control/Desktop-product parity. It is promoted separately as pre-RC sample/starter scope by `plans/2026-05-03-rc-prioritization-plan.md`, now split into an early host-owned shell proof after transcript bottom-follow fix/proof and a later post-parity reproof. The early slice must stay sample-shell behavior and must not claim WU7 tool/action visibility, WU8 recovery truth, WU9 provider/account behavior, WU10 composer/fork parity, or WU11 final live evidence.

RC polish promotion: payload-derived tool display cleanup, command badges/hints from existing `GET /command`, disabled/unsupported wording, current composer affordance cleanup, sample-host usability/docs polish, and adjacent accessibility names/focus fixes are now pre-RC polish when they use current payloads/routes/contracts and do not create new product seams.

## Next Parity Plan Shape

The current first-release implementation route is `plans/2026-05-03-first-release-parity-implementation-plan.md`, with the final Work Unit 1-5 gap closure recorded in `plans/2026-05-03-wu1-5-final-gap-closure-plan.md`. Work Units 1-5, the runtime session-runner foundation, the cross-workspace/WU6 isolation slice, sidecar startup/connection security, WU7/WU10 selected-turn/runtime-action hardening, conservative WU9 provider/account/config classification, and local WU8 snapshot/recovery truth are implemented on the stacked prevalidation branch: sidecar truth, shared sidecar leasing, `/global/event` fanout, workspace-scoped bootstrap/capability state, route-backed session lifecycle/catalog/navigation facts, no-active-session catalog invalidation, child-route fail-closed behavior, cross-workspace directory/session event isolation, explicit workspace filtering for catalog/get/children rows, active-session pending request scoping for approvals/questions/cancellation, loopback-only built-in launch validation, generated internal Basic auth, endpoint-shape validation, fail-closed unauthorized responses, workspace-private snapshot/autosave/import/export semantics, and the current first-RC provider/model-only support boundary. Repo-local `AGENTS.md` instruction-context isolation is deliberately not claimed as completed proof until later user manual/live host sample validation. The optimized RC route keeps provider/account/config support conservative and still requires post-parity sample/smoke reproof plus Windows/current-RID live validation before broader release claims.

The six-gap shared-topology hardening pass tightened that implemented scope by synchronizing shared global-event hub creation, adding focused concurrent shared-hub, cross-workspace approval/question, shared-session fanout survival, and explicit `403` fail-closed tests, and omitting raw diagnostic payloads for ignored/session-mismatched events.

Each runtime-seam implementation must name the upstream route/event/source of truth, the normalized OpenCodeAvalonia contract, the repo-selected sidecar identity/proof, and the validation that proves delegation rather than app/TUI code porting. Do not introduce temporary product interfaces, placeholder managers, fake capability rows, fake product behavior, or dynamic sidecar negotiation for arbitrary versions; test doubles can prove parser/control behavior but cannot substitute for supported runtime artifact proof.

## Event Stream Posture

Current built-in runtime behavior:

- one `OpenCodeRuntimeSession` state object and one `HttpClient` per control/session;
- compatible built-in sessions acquire an internal reference-counted lease to one repo-selected custom sidecar process when `ServerEndpoint` is null; process lease identity excludes workspace path, while per-workspace lease state keeps reference counts and bootstrap caches;
- built-in launched sidecars are loopback-only and use generated internal Basic auth for per-session HTTP requests and the manager-owned `/global/event` stream;
- generated credential redaction/no-public-leak guarantees apply to OpenCodeAvalonia-owned contracts/APIs, lease identity, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, and OpenCodeAvalonia-owned snapshot metadata; upstream-owned sidecar shell/tool/plugin inherited environment visibility remains Desktop-equivalent runtime behavior;
- advanced host-supplied `ServerEndpoint` bypasses the shared manager;
- managed built-in sessions subscribe to one synchronized manager-owned `/global/event` hub per lease key/process, and catalog-only invalidation subscribes after route-backed catalog support is proven even when no active session exists;
- the manager unwraps `{ directory, payload }`, accepts missing directory only for `server.connected`/`server.heartbeat`, dispatches directory-bearing events by normalized directory first, falls back to authoritative uppercase `payload.properties.sessionID` only for same-session managed events when no same-session directory match exists, treats connected as reconciliation or catalog invalidation, treats heartbeat as liveness only, and treats sync variants as diagnostic-only in the current slice;
- local session-id isolation remains active inside `OpenCodeRuntimeSession` before applying events, and ignored/session-mismatched diagnostics omit raw payloads even when raw diagnostics are requested;
- missing or incompatible `/global/event` fails closed for the managed path instead of falling back to `/event`;
- advanced `ServerEndpoint`, direct injected `HttpClient`, and non-managed internal test paths use the fixed acknowledged `/event?sessionID=<active session id>` selected projection; missing, malformed, or incompatible selected projection fails terminally without a plain `/event` fallback.

Shared sidecar direction:

- current cross-workspace process leasing and manager-owned event fanout are in place for the built-in managed path;
- runtime request/event/session/directory isolation is enforced by workspace-scoped HTTP headers, global-event directory demux, explicit catalog/get/children workspace filtering, active-session approval/question/cancellation request scoping, focused shared-session fanout survival tests, and unsafe diagnostic raw-payload omission;
- controls receive normalized session-scoped changes, not raw desktop app event envelopes;
- repo-local `AGENTS.md` instruction-context isolation remains deferred for later user manual/live host sample validation and is not part of the completed request/event/session/directory isolation proof;
- broader shared-topology safety now excludes provider/account/config support expansion from first-RC claims; local WU8 snapshot/recovery truth is implemented, while live Windows/current-RID validation remains a later work unit;
- do not add another layer of silent event fallbacks for shared topology. The selected custom sidecar must support the required stream shape, or shared topology must fail closed until a plan explicitly accepts a narrower degraded mode.

## Native Bridge Posture

OpenCode Desktop's native bridge is for web-renderer limitations and app-shell features. It is not the LLM/session transport.

OpenCodeAvalonia does not need an equivalent IPC layer because Avalonia/.NET is already the native host layer. Product code should use:

- `OpenCodeAvalonia.Runtime` for sidecar resolution, startup, shared sidecar leasing, manager-owned event fanout, HTTP/SSE, route parsing, and snapshots;
- `OpenCodeControl` methods/events for host-facing lifecycle and interaction;
- `HostBridge` and `ExternalOpenRequested` for host-owned decisions;
- host app services for shell-specific windows, tabs, update flows, native settings, editors, browsers, file viewers, and terminals.

If a Desktop native-bridge operation corresponds to a missing Avalonia/.NET host callback or runtime route that is needed for OpenCode CLI parity, that missing seam is a planning blocker rather than a reason to port Tauri/Electron IPC.

Provider/account/config parity follows the same rule but with an additional security boundary: OpenCodeAvalonia should stay hands-off for provider credentials and consume OpenCode-owned provider/model state. Optional non-secret status/pass-through seams require a concrete promoted, privacy-classified host-framework need, and must not add provider auth, OAuth flows, config mutation, credential storage, auth policy, provider policy, account/org policy, token refresh, or broader security responsibility of their own.

An optional OpenCodeAvalonia provider/account user control is not required for first RC. If later promoted, it must be replaceable host-framework UI over OpenCode CLI/runtime-owned behavior, keep secrets in OpenCode/provider-owned flows, and avoid becoming a credential store, auth policy engine, organization settings owner, or general app-preferences surface.

Tool parity follows a visibility-first boundary for this pass. The control should show OpenCode-owned tool/action activity and results, and RC polish may improve labels, status text, detail grouping, parsed metadata, and patch/apply-progress hints when derived from existing payloads. It should not add host override/control, custom tool execution, or tool-policy ownership for this parity pass. Host tool override/control remains a later advanced option that requires a separate explicit plan and contract decision before implementation.

The shared coordinator should be magic and internal. The normal host path should not require a pre-started coordinator or manually supplied endpoint: if a compatible control starts and no compatible lease exists, `OpenCodeAvalonia.Runtime` starts one with defaults. Cross-workspace process sharing is implemented with runtime-level request/event/session/directory isolation across different working directories. Repo-local `AGENTS.md` instruction-context isolation remains deferred for later user manual/live host sample validation and must not be treated as completed proof yet. Separate sidecar pools are not the target solution for this RC feature; if a future live sidecar validation finds a directory-routing regression, report the blocker and fail closed rather than adding silent fallback pools.

## PTY Terminal Posture

PTY means pseudo-terminal: a live interactive console with stdin/stdout, cursor/control sequences, long-running commands, and interactive programs. It is separate from the LLM chat/session connection.

OpenCodeAvalonia's reusable control must not embed PTY terminal UI. The accepted shell bucket is the same as editors, browsers, and file viewers: downstream host apps outside this repo may own those surfaces, but OpenCodeAvalonia product code and bundled samples should not become embedded terminal/editor/browser/viewer surfaces.

The supported core control shell command path remains one-shot runtime-owned `!` execution through `/session/{sessionID}/shell`, with results rendered as session/tool output.

## Composer Command Posture

Composer parity is a CLI/runtime parity concern, not a Desktop app-shell clone. OpenCodeAvalonia should keep supporting the runtime-backed power-user composer surface that belongs inside one active session:

- structured prompt submissions with text, file/image attachments, file parts, and agent mention parts;
- `@` file and agent/subagent mention suggestions when capability metadata exposes them;
- runtime `/` command discovery through `GET /command` and execution through `/session/{sessionID}/command`;
- capability-dependent private control-local slash aliases such as `/compact`, `/summarize`, `/undo`, `/redo`, and `/fork` that execute through normalized runtime-action contracts rather than pretending every slash affordance is an upstream command; `/share` and `/unshare` remain optional contracts for supporting custom sessions/external endpoints, but are unavailable on the selected 1.19.5 sidecar;
- `/new` as control-local conversation lifecycle behavior that preserves the initialized runtime/server;
- one-shot `!` shell submission through `/session/{sessionID}/shell` without embedding PTY terminal UI.

The accepted implementation posture is to keep the current C# composer resolver and review Desktop/app behavior as the semantic reference. The duplicated part is narrow draft-to-prompt-part resolution, not runtime command or prompt execution. Current parity does not require Desktop's richer review-app compose behavior such as selected file ranges, file comments, synthetic comment notes, comment-origin metadata, mentions inside comments, or optimistic message-part projection.

If those richer file-range/comment/context semantics become current product scope, prefer a generic upstream/runtime compose-resolution seam so multiple clients can share semantics. Do not port Desktop's TypeScript/Solid composer internals into Avalonia product code, and do not treat host slash commands or Desktop app-wide command-palette actions as runtime commands. Host command discovery/execution remains design-only until a separate host command contract is explicitly promoted.

Command preview/resolution is not a current parity blocker. Desktop/app currently exposes command names, descriptions, keybinds, command source badges, and runtime-provided hints; current command badge/hint polish from existing `GET /command` data is pre-RC polish. Command template expansion, MCP/skill/custom command semantics, subtask behavior, agent/model overrides, and execution remain runtime-owned. OpenCodeAvalonia's existing fail-closed discovery and runtime execution path is the required parity path; deeper previews of expanded templates or side effects remain future polish unless separately promoted.

## Review Questions

Use these to grill future context after compaction:

1. Is the feature runtime/session data, or is it shell/native UI?
2. If desktop uses IPC for it, is that only because its UI is a web renderer?
3. Can this be represented as HTTP/SSE route data behind normalized contracts?
4. Does the feature require an editor, browser, file viewer, terminal, updater, window manager, or provider-auth shell?
5. Would putting it in `OpenCodeControl` force one ADE workflow or shell doctrine onto hosts?
6. Can multiple controls use one sidecar without the host passing endpoints or managing lifecycle?
7. Is there live current-RID custom-sidecar proof before claiming support?
8. Is this a shipped behavior, promoted direction, future consideration, or rejected shell concern?
9. Is the behavior actually OpenCode CLI/runtime parity hidden inside a Desktop settings surface?
