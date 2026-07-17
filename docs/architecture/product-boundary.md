# Product Boundary

This document defines the stable product-vs-sample split for OpenCodeAvalonia.

## Core Rule
The supported product is a control-first ADE framework foundation anchored by the reusable Avalonia control.

The framework foundation includes the reusable control, reusable runtime, and normalized contracts. The landed `DebugHost` debug/proof host is a secondary starter path that demonstrates one integration pattern without becoming architecture authority or a polished public starter claim.

This repo does not ship one final canonical ADE product or one required ADE shell shape. OpenCode upstream is already building its own ADE, while this repo focuses on the reusable foundation that other teams can integrate into their own shells.

## Philosophy
- ADE workflow is highly subjective and usually tied to one company's or team's internal process.
- This repo should not try to freeze one canonical ADE architecture, window model, or workflow doctrine.
- The supported boundary is a reusable operator component plus reusable runtime/contracts and a debug/proof starter path, with a primary black-box path for normal hosts and a retained advanced escape hatch for power users.
- The framework should own common ADE fundamentals that are broadly reusable and not worth rebuilding in every host: startup/connect, streaming session state, approvals/questions, tool visibility, restore mechanics, and host-handled external-open seams.
- Multi-control hosts should not have to build their own sidecar singleton for the normal black-box path. Shared custom sidecar lifecycle for compatible controls is a reusable runtime concern under `src/OpenCodeAvalonia.Runtime`, while tabs, panes, navigation, workspace chrome, and business workflow remain host-owned shell concerns.
- The framework owns reusable mechanisms and contracts; host apps own business policy, shell composition, storage policy, approval policy, auth/secrets, and surrounding tools.
- CLI clients, individual agents, and orchestration loops should be treated as black-box backends from the control's point of view.
- The fork strategy should preserve upstream mergeability by favoring additive seams over broad rewrites.
- A small early seam set is acceptable when it stays generic and materially improves the supported integration path.
- Any new hook added near the OpenCode CLI or runtime should be generic enough that a future non-Avalonia UI could reuse it.
- Future OpenCode CLI/TUI parity slices should start from the upstream server, SDK-shaped route contracts, event stream, command registry, agent registry, and runtime-owned session behavior; upstream app/TUI code is a behavioral reference, not implementation material to port into the Avalonia control.
- CLI/TUI parity is accepted only when it strengthens the reusable single-session operator surface; OpenCode Desktop/app-shell parity is not a target product for this repo.
- Before inventing new seams, the implementation path should check whether OpenCode's beta ADE client or a related upstream branch already exposes suitable hooks.
- The supported boundary should expose small hookup APIs such as methods, callbacks, commands, and event subscriptions rather than opinionated shell infrastructure.
- The control can be rich and full-featured, but built-in surfaces should be optional and host-overridable instead of becoming shell doctrine.
- Editors, browsers, and viewers belong to the host app or the operating system, not to the supported control boundary.
- Interactive PTY terminals and console panes belong to downstream host apps outside this repo's supported product/sample deliverables. The built-in `!` path remains one-shot runtime-owned shell execution rendered as session/tool output.
- The sample/reference starter path is part of the framework story, but it must stay replaceable and must not harden into the authoritative architecture.

## Framework Foundation
- The reusable control is the anchor artifact and main operator surface.
- `OpenCodeAvalonia.Runtime` and `OpenCodeAvalonia.Core` are part of the supported framework foundation, not disposable demo code.
- The framework should carry the common obvious ADE fundamentals that most hosts should not have to rebuild from scratch.
- The host should still own shell composition, workflow doctrine, auth, secrets, approval policy, storage policy, and surrounding tools.
- The sample/reference starter path should accelerate downstream customization, including prompt/agent-assisted customization later, without becoming the public product contract.

## Deliverable Stack

| Deliverable | Path | Role |
| --- | --- | --- |
| `OpenCodeAvalonia.Core` | `src/OpenCodeAvalonia.Core` | Durable contracts, message models, status enums, session abstractions |
| `OpenCodeAvalonia.Controls` | `src/OpenCodeAvalonia.Controls` | Reusable Avalonia control and related UI-facing types |
| `OpenCodeAvalonia.Runtime` | `src/OpenCodeAvalonia.Runtime` | Reusable OpenCode-backed runtime layer for startup, transport, snapshot mechanics, and supported custom sidecar resolution |
| Debug host | `samples/OpenCodeAvalonia.DebugHost` | Landed one-control smoke/debug/dev-sidecar proof host |
| Sample-host common UI support | `samples/OpenCodeAvalonia.SampleHostCommon` | Narrow lifecycle-neutral sample UI components and fakeable sample DTO/seam types only; not orchestration |
| Zellij-parity sample host | `samples/OpenCodeAvalonia.ZellijSampleHost` | Early richer replaceable host-shell sample that demonstrates Zellij-style layout composition and conservative sample-owned shell recovery around the reusable control without claiming later parity/provider/live-validation work |

`OpenCodeAvalonia.SampleOrchestration` is not a current deliverable or present project. It is permanently rejected by `docs/decisions/2026-05-02-sample-orchestration-rejected.md`.

## Ownership Split

| Concern | Host app owns | Control owns | Runtime or sample/debug starter owns |
| --- | --- | --- | --- |
| ADE workflow composition | yes | no | sample can illustrate only |
| Editor, browser, and viewer surfaces | yes | no | sample may delegate to OS only |
| PTY terminal or console panes | yes, outside this repo's reusable/sample deliverables | no | no; samples keep one-shot `!` shell output only and do not embed terminal panes |
| Shell UI | windowing, docking, navigation, branding, workspace chrome | no | no |
| Session identity | yes | no | can consume host-provided identity |
| Persistence policy | chooses enablement, storage root, autosave timing, and retention policy | may expose convenience import or export hooks and restore methods | owns versioned stable-resume envelope/schema, autosave files, checkpoint-ref handling, and restore mechanics inside host-approved storage roots |
| Transcript rendering | no | yes | provides normalized data |
| Transcript presentation state | chooses whether to call/import/export snapshots and where to store them | owns scroll position, viewport anchoring, and tool-detail expansion overrides | may carry optional presentation state in snapshots without mixing it into transcript message parts |
| Markdown, thinking, and compaction rendering | host may replace | yes by default | provides normalized data and events |
| Model and variant controls | host may replace | yes when capability exists | provides model and variant data |
| Agent, command, mention, and shell-command composer affordances | may replace or provide host commands/palette integration | yes when capability exists | provides agent/command/file discovery and executes runtime-owned prompt, command, and shell requests |
| Child-session navigation | owns routing, back stack, and session switching | raises normalized navigation requests only | provides child/fork session references when available |
| Compaction recall | chooses whether to expose or replace recall UX | renders read-only recalled ranges when capability exists | retrieves archived ranges through a generic runtime/server seam |
| Runtime-backed actions | owns policy-sensitive display and host policy around share/unshare | shows capability-gated action affordances only, asks before first share publish, copies share URLs locally, and never auto-opens them | executes compact, undo/redo, fork, share, and unshare when supported |
| Read-only task progress | owns any real task-management workflow, persistence, assignment, or policy | renders compact read-only progress only when capability/toggle enabled | supplies upstream todo content/status/priority from stable route/event metadata |
| Transcript virtualization and bounded render caches | no | yes | provides compacted or normalized transcript data |
| Draft input and focus state | no | yes | no |
| Runtime startup and asset resolution | may provide overrides only | initiates built-in startup in black-box mode | owns process bootstrap, transport, and interim bundled assets |
| Single-control default workspace selection | owns broader shell/workspace policy, tabs, recents, persistence, and cross-control identity | may choose a local workspace path for one automatic bare control before recorded user content | validates and uses the selected path for runtime scoping |
| Shared sidecar lifecycle | chooses host process and shell layout; may opt into advanced external endpoint only | acquires/releases built-in runtime leases automatically | owns compatible custom sidecar manager, startup coalescing, provenance, and reference-counted process lifetime |
| Run loop | host initiates through control methods and callbacks | surfaces state only | yes |
| Built-in tool execution and activity | no host override in the supported v1 path | renders tool activity and tool results | executes built-in OpenCode tools in black-box mode |
| Host tool override/control | deferred in v1 | no | deferred |
| Link or file opening behavior | yes | raises contextual requests only | sample may use OS shell and log context |
| Approval policy | yes | renders approval requests and session-scoped approval review only | consumes host decisions and may persist sanitized built-in approval history under host-approved storage |
| Theming | host supplies theme tokens and resources | applies them | no |

## Control Boundary
- The control should present one active session at a time.
- The normal built-in path now acquires a shared app/process-level custom sidecar lease automatically when multiple compatible controls exist in one host process. This stays encapsulated in the runtime/control path and does not require hosts to pass endpoints or manage a sidecar singleton.
- Shared sidecar topology must not change the one-active-session-per-control contract: each control owns one operator surface, while any tabs, panes, session lists, and cross-session navigation remain host-owned shell behavior.
- The control should render transcript, status, progress, approvals, errors, and prompt input.
- The control should not assume a top-level `Window`, navigation shell, or DI container.
- The control should expose a primary black-box API so normal hosts do not need to manage a visible session adapter directly.
- A bare `OpenCodeControl` may own a narrow default-home workspace choice and session-menu workspace switcher for one automatic control instance. Host apps still own workspace chrome, recents, persistence, tabs/panes, primary workspace policy, cross-control identity, and business workflow.
- The control should support two mutually exclusive integration modes: built-in black-box startup and an advanced host-provided runtime or session escape hatch, with the black-box path remaining the real supported path.
- Lower-level runtime seams should still be preservable as internal or advanced surfaces so power users have an escape hatch later.
- The public `Session` escape hatch should remain preview/deferred until it is separately hardened.
- Any advanced mode should still respect the same approval, tool-activity, capability, and external-open contracts as the black-box path.
- Session replacement and mode switching should require an explicit `ResetAsync()` or a fresh control instance rather than silent mutation.
- Control-owned sessions should be disposed only through explicit reset/replacement ownership rules, not merely because the control detaches from the visual tree.
- The control may expose session snapshot import or export hooks as convenience over runtime-owned stable-resume semantics.
- The host should still choose enablement, storage root, autosave timing, and retention policy, while product code owns the stable-resume envelope/schema, autosave file layout, and restore mechanics.
- Control-owned transcript presentation state, such as tool-detail expansion overrides, may be exported as optional snapshot metadata. It must stay separate from normalized transcript messages and must not imply host-side tool control.
- Autosave remains opt-in even when a storage root exists.
- Offline restore should target a stable resume point rather than promising exact continuation of arbitrary in-flight runtime internals in the first pass.
- The built-in runtime path restores into a fresh runtime-owned session boundary and carries forward normalized transcript/operator state, not raw upstream in-flight execution internals.
- Pending approvals/questions should restore as pending only when their payload is fully self-contained and directly representable; otherwise restore must downgrade deterministically to `Ready` with a visible notice.
- Workspace/file checkpoint references are best-effort fidelity helpers only; missing or unusable refs must not make import fail.
- The control should prefer upstream-generic runtime hooks over fork-local invasive rewrites when integrating with OpenCode internals.
- The control should expose narrow methods and evented signals so a custom ADE can wire inputs, subscriptions, and external actions around it later.
- When a host supplies `HostBridge`, that bridge is the handler for external opens. Approval and question handling remains composer-contained by default and routes to `HostBridge` only when the host explicitly enables `RoutePendingRequestsToHostBridge`; public control events remain notifications and expose whether the bridge handled the request where relevant.
- The control should support rich secondary capabilities such as model or variant selection, markdown rendering, thinking display, compaction display, and diagnostics when the session exposes them.
- The control should support OpenCode expert composer affordances when the session exposes them: primary agent selection for build/plan/custom agents, `@` file or subagent mention insertion, `/` command completion/execution, and `!` one-shot user shell command submission. These are part of the reusable single-session operator surface, not a new canonical ADE shell.
- The control may also expose local power surfaces for the same one active session, including a `Ctrl+P` command palette, prompt/shell draft history, and a session approvals manager. These surfaces must remain control-scoped: runtime-action palette rows execute through normalized runtime-action contracts, prompt history is not persisted, binary attachments are not replayed from history, and approval review is not a durable compliance audit log, revocation surface, global policy store, broad wildcard/path-matching engine, or host policy editor. Built-in approval display history may persist only as sanitized per-session records under host-approved runtime storage when persistence is enabled; persisted `Always allowed` rows may act only as OCA-local exact same-session grants for the same workspace storage identity, permission, and safe pattern sequence, and the built-in runtime posts sidecar `once` rather than creating upstream sidecar `always` approved rules.
- The built-in runtime/control path should match upstream interactive-client lifecycle at the runtime seam: new conversations may be runtime-ready before an upstream session exists, and the first prompt, runtime slash command, or one-shot shell command creates the upstream session through the route-backed adapter. Session-only actions stay hidden or disabled until an active session and required prior messages exist.
- `/new` clears the current session's manager-visible approval history and built-in persisted active-session grants as part of that active-session reset. It does not add a revocation UI, global policy store, broadened approval matching, sidecar approved-rule clearing, or deletion of unrelated sessions/workspaces/global data; already-created upstream sidecar approved rules from older builds or external policies remain outside the OCA manager.
- Route-backed prompt-to-output work-span collapse is implemented for the built-in runtime when the custom sidecar exposes authoritative `/turns` facts, while the control-local `Ctrl+P` command palette, prompt/shell history, decision/approval review affordance, read-only task progress, and richer external-open context are implemented as single-session operator surfaces behind optional capabilities and host-owned policy/navigation. Work-span collapse is presentation over visible transcript content; detailed projection rules live in `docs/reference/transcript-projection.md`.
- Read-only task progress is implemented only as a compact single-session visibility surface over upstream todo content/status/priority metadata. It is not a task manager and must not add editing, reordering, assigning, completing, persistence, or assistant-prose scraping semantics.
- Runtime-backed work-span collapse requires deterministic runtime boundary data. The control must render raw message groups instead of collapsing when the runtime cannot identify the start message, intermediate messages, compaction boundaries, and final output without static transcript guessing.
- The first visible control pass should be phased: baseline transcript, composer, status, approval, and tool surfaces first, then thin rich surfaces such as model selection, reasoning, compaction markers, diagnostics, and message actions, then markdown and performance polish.
- Those built-ins should be disableable, styleable, and replaceable by host-owned UX when needed.
- The control should use virtualization or other bounded rendering strategies so long transcripts and compacted history remain high performance.
- The control should request external opens instead of embedding browsers, editors, or general viewers.
- External-open context is correlation metadata only. It does not move editor, browser, viewer, routing, or policy ownership from hosts into the reusable control.
- Shell command execution remains runtime-owned and is surfaced as user-executed shell/tool output. The control should not become an embedded terminal emulator or a host-side shell executor.
- Slash command discovery can include runtime commands, MCP prompts, skills, future host commands, and control-local built-ins, but host command execution remains design-only in the current phase and command-file management, MCP/skill/custom-tool configuration, organization policy, and provider/account configuration UI stay outside the control boundary. Provider/account/config CLI parity is conservatively classified for first RC: the selected built-in sidecar exposes only compact connected provider/model facts through `/provider/runtime`, advanced external endpoints retain `/provider`, persisted provider/model/message-model facts remain workspace-private metadata, and optional normalized runtime/host status seams are added only when a concrete OpenCode-owned behavior is explicitly promoted and privacy-classified.
- Subagent and child-session metadata may be displayed or exposed as host navigation requests, but the control should not own multi-session tabs, child-session routing doctrine, or app-level navigation.
- The sample host may demonstrate real child-session navigation and ordinary host-owned sample tabs around reusable single-session controls, but that navigation and tab lifecycle remain host-owned sample shell behavior and must use explicit control lifecycle boundaries rather than turning the control into a tab or router owner.
- The control should be able to survive explicit reset, unload, and rebind without host-side surgery.

See `docs/reference/control-contract.md` for the contract direction.

## Sample Starter Boundary
- The accepted sample direction is split-role: keep a separate debug host for the one-control smoke/debug/dev-sidecar proof loop, and make the richer public sample host the Zellij-parity host shell.
- The landed `samples/OpenCodeAvalonia.DebugHost` implements the one-control debug/proof role. It demonstrates one embedded control, host-owned configuration, visible-context append, delegated external opens, optional host approval/question dialogs, and a limited attach-style navigation proof. Its current child-session Back/navigation path resets/restarts the single control and is not product-quality live subagent navigation; durable multi-session routing/back-stack behavior remains host-owned shell work.
- `samples/OpenCodeAvalonia.SampleHostCommon` may hold narrow shared sample UI support such as the managed WSL workspace picker, including sample DTOs/status/results and fakeable picker/validation seams. It must not own pane/session lifecycle, runtime startup policy, shell persistence/recovery, pane switching, or sample orchestration.
- The early richer Zellij-parity sample host is implemented at `samples/OpenCodeAvalonia.ZellijSampleHost`. It remains host-owned sample behavior, not reusable-control architecture authority; its dynamic pane add/hold-to-close removal is sample shell layout state, not a reusable control lifecycle contract.
- The Zellij sample host may persist and recover sample shell state by default for its manual-smoke path, with explicit opt-out/reset/custom-state switches. This remains sample-owned shell behavior for exact pane/session rebinding through `ExistingSessionId`; it does not synthesize catalog/orphan panes, own runtime archive/delete/retention policy, or add reusable sample orchestration.
- The richer sample host includes ordinary host-owned sample tabs for RC. These are not Zellij `tab` nodes and do not move tab, routing, or workspace ownership into `OpenCodeControl`.
- Advanced sample/playbook material is allowed as implementer guidance for downstream ADE builders, but it must stay scenario-specific, non-packable, and non-authoritative. It should teach how to classify, fork, extend, or host-own niche OpenCode features rather than turning this repo into a permanent wrapper for every upstream route.
- Pane archive/reopen and destructive archive-retention cleanup are future staged work: host/sample-owned archive metadata may be demonstrated later, while real runtime archive/delete/retention requires normalized runtime contracts, catalog archived-state facts, selected-sidecar proof, safety policy, and separate claim-specific validation before claims.
- `samples/OpenCodeAvalonia.SampleOrchestration` is rejected. Do not create it, its tests, or an equivalent shared sample orchestration engine; reusable runtime/session/control integration belongs under `src/`, while sample-shell/demo convenience stays inside the relevant sample host project.
- Sample code must not imply a normalized host tool override/control seam in v1; built-in OpenCode tool execution stays runtime-owned on the supported black-box path.
- The sample host should launch the system browser or default file editor for open requests instead of embedding those surfaces.
- Zellij-style layout is implemented only in the richer sample host, not in the reusable control or debug host. It remains governed by the current sample-host plan and preserves the host-owned shell boundary.
- Sample-shell bootstrapping may be demonstrated inside the debug host or Zellij sample host, but reusable runtime startup, adapter behavior, lifecycle handling, contracts, diagnostics capture mechanics, persistence/restore behavior, and control integration APIs belong under `src/` rather than in sample-only code.
- Product packaging should stay flexible enough to switch from self-contained runtime inclusion to an upstream package dependency later if upstream exposes a suitable distributable artifact.
- If self-contained packaging is needed first, bundled runtime assets should live with the runtime package boundary, not in the control package.

## Non-Goals
- shipping one finished canonical ADE product from this repo
- shipping a full desktop IDE shell as the primary artifact
- competing with OpenCode's own ADE direction
- making a sample orchestration layer or starter host the authoritative framework
- freezing one company-specific workflow into the public API
- embedding a code editor, browser, general file viewer, PTY terminal, or console pane into the supported component
- embedding a code editor, browser, general file viewer, PTY terminal, or console pane into bundled sample hosts as repo-owned work
- exposing every internal OpenCode concept through the first public control surface
- maintaining one-to-one OpenCodeAvalonia wrappers for every upstream OpenCode route or obscure feature indefinitely
- turning OpenCode power-user composer parity into a full upstream TUI/app shell clone
- copying upstream CLI/TUI/app feature logic into product code when a server/runtime seam or a small generic upstream seam can own the behavior instead
- embedding an interactive terminal for `!` shell commands or upstream PTY WebSocket routes
- owning command, MCP, skill, custom tool, provider, account, credential, auth-policy, account/org-policy, token-refresh, OAuth/login/callback, config-mutation, or share-policy configuration UI as shell policy; CLI-equivalent provider/account/config behavior remains OpenCode/provider-owned unless a later plan explicitly promotes optional non-secret status/pass-through seams
- exposing raw runtime bundle paths, Bun or Node layout details, or CLI launch assumptions as part of the public control contract
- turning upstream todo/task visibility into a project-management or task-editing product surface
- forcing a storage model, auth model, or workspace model on host apps
- coupling the control to one provider, one runtime transport, or one host shell

## Current Implementation Slice
Current implementation note, 2026-05-25: the secondary starter slice includes the one-control `DebugHost` debug/proof host and the separate early `OpenCodeAvalonia.ZellijSampleHost` shell proof. The current RC route has implemented layout-aware transcript bottom-follow fix/proof, the early Zellij SampleHost shell proof, default SampleHost manual-smoke shell-state persistence/recovery, WU7/WU10 selected-turn/runtime-action hardening, conservative WU9 provider/account/config classification, and local WU8 snapshot/recovery truth; user-accepted manual screenshots close scoped SampleHost two-workspace tab-level live-pane smoke for `chat`/`chat2` without claiming provider/account parity or WU11. Post-parity sample/smoke reproof and WU11 Windows/current-RID validation remain separate work and are not claimed by the early sample host. Provider/model status and run-target selection consume compact connected OpenCode-owned runtime facts from `/provider/runtime` on the selected built-in sidecar; advanced external endpoints retain `/provider`. Provider IDs/names, model IDs/names/display names, variants, context-window/reasoning/current/preferred facts, and message model metadata are workspace-private snapshot/autosave metadata. Snapshots/autosaves are not share-safe exports; OpenCodeAvalonia-owned status/error/restore/capability metadata is sanitized/rejected for sidecar endpoint/auth/process/credential-adjacent patterns, while transcript/tool content remains workspace-private user data. Provider credentials, provider settings, auth/account/org policy, OAuth URLs/codes, account/org identifiers, token refresh state, raw provider config/options/headers/base URLs, and credential storage stay OpenCode/provider/host-owned unless a future plan explicitly promotes optional non-secret status/pass-through seams.

The product slice is landed through the reusable control, runtime, normalized contracts, and stable-resume behavior. The secondary starter slice currently lands as the one-control `DebugHost` debug/proof host, and the separate richer Zellij-parity sample host is now pre-RC sample/starter work under `samples/OpenCodeAvalonia.ZellijSampleHost`. First RC is single/current-RID only for sidecar support: existing RID-aware resolver/provenance seams stay in place for future packaging, but first RC does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix. Same-workspace and cross-workspace shared app/process sidecar leasing, manager-owned `/global/event` fanout, coherent bootstrap facts, route-backed session catalog/navigation facts, WU7/WU10 selected-turn/runtime-action hardening, conservative WU9 provider/account/config classification, local WU8 snapshot/recovery truth, and the reusable `OpenCodeRuntimeSessionRunner` lifetime wrapper are implemented for the built-in managed runtime path while preserving one active session per control and host-owned shell routing. The layout-aware transcript bottom-follow fix/proof and early Zellij SampleHost shell proof are implemented; the Zellij sample keeps host-owned tabs/layout/pane composition under `samples/`, provisions the current-RID dev sidecar on Debug run/build, and leaves reusable lifecycle/session/control gaps under `src/` if discovered. Broader first-RC shared-topology safety closeout remains scoped to post-parity sample/smoke reproof and WU11 Windows/current-RID validation items. Current engineering gaps remain route-first tool display descriptors, scoped Windows/current-RID validation for changed behavior, and later SampleHost parity reproof/hardening after its owning WU work. Release readiness, compatibility/accessibility execution, and stable API minimization remain later/future-plan scope unless a later plan explicitly opts in; new upstream/runtime seams still require live custom-sidecar proof or fail-closed capability gating. `SampleOrchestration` is rejected and not future-plan scope.
