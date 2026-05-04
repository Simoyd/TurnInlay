# Desktop Parity Seam Decisions

Date: 2026-05-03

## Status

Accepted.

## Decision

OpenCodeAvalonia should pursue desktop parity at the sidecar/runtime seam, not at the desktop shell implementation seam.

The reusable product should keep the same kind of runtime communication as OpenCode Desktop: HTTP/SSE route consumption over a local OpenCode server/sidecar, with one validated custom sidecar able to host many sessions. It should intentionally differ where Desktop is a native app shell around a web renderer: Tauri/Electron IPC, window/updater/native-settings plumbing, terminal panes, file/editor/browser surfaces, and app-wide routing remain outside the reusable control boundary.

First release should target an honest reusable OpenCode operator control/runtime foundation. Parity work belongs in first-release scope only when it is needed for the embedded single-session operator surface, the runtime foundation that lets hosts embed multiple controls safely, or fail-closed truth about supported sidecar capabilities.

## Locked Classifications

| Seam | Classification | Product posture |
| --- | --- | --- |
| HTTP routes and SSE events | Runtime seam | Keep and normalize behind `OpenCodeAvalonia.Runtime` and `OpenCodeAvalonia.Core`. |
| Shared one-server-many-session sidecar | Runtime topology | Implement through a runtime-owned shared custom sidecar manager; do not require host singleton management. |
| `/global/event` | Managed runtime event fanout | Implemented for the built-in shared manager with parser/demux, same-workspace and scoped cross-workspace directory/session isolation, and fail-closed handling; do not swap directly into unmanaged per-control session code. |
| Tauri/Electron native IPC | Shell bridge | Do not port. Avalonia/.NET is already the native layer. |
| `Platform.openLink/openPath` behavior | Host-owned shell action | Keep equivalent as `ExternalOpenRequested`/`HostBridge`, not embedded viewers. |
| PTY terminal WebSocket UI | External terminal surface | Do not implement inside the reusable control. Host/sample shells may own terminal panes later if explicitly planned. |
| One-shot `!` shell command | Runtime session behavior | Keep through `/session/{sessionID}/shell`; it is not an embedded terminal. |
| Desktop app command palette/session router | Shell UI | Do not port. Control-local palette may expose current-control actions only. |
| Provider/auth/updater/window/storage settings | Split shell vs CLI parity | Updater/window/storage settings stay host/app policy. Provider/account/config behavior must be audited against OpenCode CLI/runtime parity before exclusion; route CLI-equivalent behavior through normalized runtime/host contracts where applicable. |

## User Walkthrough Locks

The user confirmed these locks during the planning/design walkthrough:

| # | Lock | Confirmation state |
| --- | --- | --- |
| 1 | One runtime-owned shared custom sidecar per app/process is the target topology for future built-in multi-control support. | Explicitly accepted. |
| 2 | `/global/event` is the shared-sidecar event source for the runtime-owned fanout manager on the implemented same-workspace and scoped cross-workspace built-in path. | Explicitly accepted and implemented for the managed built-in path with directory/session isolation proof. |
| 2a | If shared-event implementation exposes gaps in event shape, ordering, lifecycle, session correlation, replay, or sidecar artifact support, those gaps are blockers to raise to the user rather than silently hiding with fallback behavior. | Explicitly accepted as implementation escalation rule. |
| 3 | Interactive PTY terminal/WebSocket UI is outside the reusable `OpenCodeControl`; one-shot `!` shell command parity remains a normalized runtime/session behavior. | Explicitly accepted. |
| 4 | Desktop native IPC should not be ported as a mechanism while Avalonia/.NET provides equivalent native capability. Missing Avalonia parity or runtime seams needed for parity are blockers to raise to the user. | Explicitly accepted with parity-blocker condition. |
| 5a | Editor panes, browser panes, file viewers, updater UI, window controls, and terminal panes are not reusable-control requirements. | Explicitly accepted for listed non-CLI shell surfaces. |
| 5b | Provider/account/config behavior must not be dismissed as desktop shell-only until audited against OpenCode CLI/runtime parity; CLI-parity gaps are blockers. | Explicitly accepted as audit/blocker rule. |
| 6 | Composer command parity is locked as CLI/runtime composer parity, not Desktop app-shell cloning: keep structured prompt parts, `@` mentions, runtime `/` commands, private control-local runtime-action aliases, `/new`, and one-shot `!`; keep the C# resolver while using Desktop/app as semantic reference; treat richer file-range/comment/context compose behavior and command previews as future route-first polish unless explicitly promoted. | Explicitly accepted after follow-up review. |
| 7 | Provider/account/config CLI parity should pass through OpenCode CLI/runtime-owned mechanisms only; OpenCodeAvalonia must not add credential storage, auth policy, or extra security responsibility. | Explicitly accepted. |
| 8 | Session lifecycle/navigation parity should keep one active session per control while exposing CLI-equivalent new/resume/session-list/child-session facts through normalized contracts and host navigation requests; subagent/child-session navigation parity is required, and any CLI-supported session list/resume flow not exposed by the control/runtime is a blocker. | Explicitly accepted with CLI-gap escalation. |
| 9 | Approval/question/permission parity should match upstream CLI runtime semantics while keeping final policy and optional dialogs host-mediated. | Explicitly accepted. |
| 10 | Tool/action visibility parity is in scope for this parity pass; host tool override/control is locked as a later advanced option, not current parity scope. | Explicitly accepted. |
| 11 | File/mention/attachment parity should preserve CLI-equivalent file search, `@` mentions, and prompt attachments through upstream-compatible prompt parts or a future compose seam, without embedding a file browser/editor. | Explicitly accepted. |
| 12a | The shared sidecar coordinator must be magic/internal for the normal host path. If no coordinator is running when a control starts, runtime should start one with defaults. Optional settings/manual start are allowed as advanced conveniences only. | Explicitly accepted. |
| 12b | Different working directories and repo-local `AGENTS.md` files should share the same sidecar when runtime-compatible. Separate sidecar pools are explicitly out of scope unless the user gives firm confirmation later. | Explicitly accepted; no separate pools without firm confirmation. |
| 12c | Host app preferences/settings, storage location, retention policy, workspace identity, app-shell persistence, and native storage mechanisms are host-owned. Provider/account UI may exist as an optional OpenCodeAvalonia pass-through user control over OpenCode CLI/runtime behavior, but OpenCodeAvalonia must not own credential storage, auth policy, or app preferences. | Explicitly accepted. |

Composer command parity is now locked after follow-up review.

## First-Release Versus Deferred Scope

First-release parity scope:

- custom current-RID sidecar validation and fail-closed unsupported-artifact behavior;
- automatic shared app/process custom sidecar leasing before multi-control readiness is claimed;
- manager-owned `/global/event` demux/fanout when shared sidecar topology lands;
- one-control/one-active-session lifecycle plus normalized session list, resume, new conversation, fork, and child/subagent navigation facts;
- approval, question, permission, cancellation, and safety semantics with host-mediated policy/dialog options;
- OpenCode-owned tool/action visibility without host tool override/control;
- current composer parity for file search, `@` mentions, prompt attachments, runtime `/` commands, private runtime-action aliases, `/new`, and one-shot `!`;
- provider/account/config CLI parity audit and pass-through/status plumbing only where OpenCode runtime owns the behavior;
- snapshot/autosave/import/export truth under shared topology;
- current-RID Windows validation and fail-closed capability tests for changed runtime/control seams.

Locked out of the reusable product/control boundary unless a future durable decision explicitly changes that boundary:

- full OpenCode Desktop shell parity as a product target;
- Tauri/Electron native IPC as a mechanism;
- embedded PTY terminal/WebSocket terminal UI inside `OpenCodeControl`;
- embedded editor, browser, or general file-viewer panes inside `OpenCodeControl`;
- OpenCodeAvalonia-owned credential storage, auth policy, provider policy, or provider settings ownership;
- `SampleOrchestration` or an equivalent sample orchestration engine;
- speculative separate sidecar pools without firm user confirmation;
- porting Desktop TypeScript/Solid composer internals into Avalonia product code.

Host-owned rather than reusable-product scope:

- app routes, tabs, panes, docking, navigation stack, workspace chrome, window layout, updater UI, window controls, app preferences, native settings, and workspace identity;
- storage location, retention policy, autosave enablement policy, and app-shell persistence;
- surrounding editor, browser, file viewer, and terminal surfaces;
- approval policy and optional approval/question dialogs;
- provider/account UX and credential handling, except optional replaceable pass-through/status UI;
- command/MCP/skill/custom-tool configuration UI and organization policy.

Advanced or deferred OpenCodeAvalonia work unless separately promoted:

- host slash command provider/executor contracts;
- host tool override/control mediation;
- richer Desktop compose semantics such as selected file ranges, comments, synthetic notes, comment metadata, comment mentions, and optimistic message-part projection;
- command template/side-effect previews beyond runtime discovery/execution;
- multi-RID sidecar distribution, package acquisition, signing/checksum policy, release CI evidence, non-Windows validation, and package release readiness;
- formal accessibility validation;
- broader stable API minimization.

Zellij-parity public sample-host work is not reusable-control/Desktop-product parity. It is promoted separately as pre-RC sample/starter scope by `plans/2026-05-03-rc-prioritization-plan.md`, and must stay host-owned sample-shell behavior.

## Rationale

Desktop IPC exists because the upstream UI is a web renderer that cannot directly own native process, OS, picker, updater, and window operations. OpenCodeAvalonia is native .NET/Avalonia code, so adding a Tauri/Electron-like IPC bridge would duplicate indirection without improving runtime parity.

This is a mechanism decision, not permission to ignore missing parity. If a parity behavior cannot be expressed through current Avalonia/.NET host callbacks, runtime routes, or normalized contracts, the missing seam must be raised as a blocker.

Provider/account/config parity must not transfer credential or auth responsibility into OpenCodeAvalonia. The product should pass through OpenCode-owned CLI/runtime behavior and fail or block honestly when that pass-through is unavailable.

Host app settings and storage policy stay host-owned. OpenCodeAvalonia can provide reusable mechanics and optional OpenCode provider/account pass-through UI, but it must not become the app-preferences, credential-storage, auth-policy, retention-policy, workspace-identity, or app-shell persistence owner.

Tool/action parity for this pass is visibility parity: OpenCode owns execution, while the control surfaces activity and results. Host tool override/control remains an advanced future option and must not be slipped into the current parity pass without a separate explicit promotion.

Shared sidecar coordination is runtime-owned and should default automatically. Compatibility across different workspaces, agents, and repo-local `AGENTS.md` files is implemented for the scoped built-in one-process path through directory-scoped requests and event filtering; later gaps should be resolved against that single-sidecar target rather than by introducing speculative sidecar pools.

PTY terminal support is an interactive console surface, not the LLM/session transport. It belongs in the same ownership bucket as external editors, browsers, and file viewers. The reusable `OpenCodeControl` should continue to expose one-shot runtime shell execution as transcript/tool output without becoming a terminal emulator.

Composer command parity follows the runtime-route-first boundary. The current C# composer resolver may duplicate a narrow amount of Desktop/app draft-to-prompt-part logic because the Desktop implementation is TypeScript/Solid UI code rather than a reusable runtime seam. That duplication is acceptable while the supported scope is text, attachments, file/agent mentions, runtime commands, control-local runtime-action aliases, `/new`, and one-shot shell commands. Desktop's richer review-app compose features such as selected file ranges, file comments, synthetic comment notes, comment metadata, mentions inside comments, and optimistic message-part projection are not current reusable-control parity requirements. If those semantics become current scope, prefer a generic upstream/runtime compose-resolution seam instead of porting Desktop internals into Avalonia.

Command preview/resolution is not a current parity blocker. Runtime command discovery and execution are already the parity path; deeper previews of expanded templates, command side effects, MCP/skill rendering, or subtask details are future polish unless separately promoted.

## Consequences

- Future parity work should start by naming the upstream route/event/source of truth and the normalized OpenCodeAvalonia contract.
- If a desktop behavior is only app shell code, do not port it unless there is a generic runtime seam or a host-facing control event that preserves product boundaries.
- Shared sidecar event fanout should be solved in `OpenCodeAvalonia.Runtime`, not by making hosts wire `/global/event` themselves.
- Release and compatibility docs must not claim PTY terminal, desktop shell, or native IPC parity for the reusable control.
- Future composer work should keep host slash commands source-separated from runtime commands, MCP/skill commands, and private control-local built-ins until a separate host command provider/executor contract is explicitly promoted.
- The next parity implementation plan should sequence shared sidecar leasing, `/global/event` fanout, coherent bootstrap/capability state, safety/lifecycle seams, shared-topology snapshot truth, provider/account pass-through audit, composer recheck, and tool display descriptors.
