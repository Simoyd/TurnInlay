# First Release Parity Implementation Plan

Date: 2026-05-03

## Scope

Define the sequential implementation plan for the first-release Desktop/CLI parity scope locked in `plans/2026-05-03-first-release-desktop-parity-scope-plan.md`.

This plan is intentionally production-seam oriented. It rejects temporary product interfaces, placeholder runtime managers, sample-only orchestration, fake capability rows, fake product behavior, and dynamic sidecar-version negotiation. Fake servers and test doubles are allowed only as supplemental validation tools for parser/control/lifecycle behavior; runtime availability claims require proof against the repo-selected current-RID custom sidecar path or explicit fail-closed behavior for a not-yet-landed repo sidecar seam.

## Review Input

| Lane | Task id | Scope | Result used |
| --- | --- | --- | --- |
| xhigh implementation planning | `session-id-1158` | Read-only first-release implementation sequencing | Recommended eleven dependency-ordered work units from sidecar truth through live current-RID validation, plus no-temporary/fake seam guardrails. |
| xhigh sidecar policy review | `session-id-1157` | Read-only 1:1 custom sidecar policy lock | Recommended explicit repo-sidecar version lock decision and warned that `/global/capabilities` should not be used for arbitrary sidecar negotiation. |
| xhigh corrected item 1 planning | `session-id-1156` | Read-only Work Unit 1 replan under 1:1 sidecar policy | Confirmed no product knot remains; Work Unit 1 should avoid `/global/capabilities` and use repo-pinned sidecar identity plus existing route fail-closed guards. |

## Product Guardrails

- Normal multi-control support must be automatic and runtime-owned; do not make hosts pass a shared `ServerEndpoint` or manage a sidecar singleton for the supported path.
- Do not claim shared-sidecar readiness while the default built-in path still starts one sidecar process per control.
- Do not hide missing `/global/event` support behind silent fallback behavior in the shared topology.
- Do not trust snapshots, fixtures, cached capabilities, or local guesses as current route/artifact truth.
- Do not treat sidecar truth as runtime negotiation for arbitrary versions. One repo version supports one repo-selected custom sidecar identity; sidecar-version changes must reevaluate the affected source/artifact truth in that task.
- Do not introduce sample orchestration, sample-only runtime managers, Desktop native IPC, embedded PTY/editor/browser/viewer surfaces, or Desktop TypeScript/Solid composer ports.
- Do not add OpenCodeAvalonia credential storage, auth policy, provider policy, settings ownership, or host tool-control mediation in this first-release parity pass.
- Do not persist process endpoints, PIDs, raw sidecar internals, or fake session lists built from autosave files.
- If an upstream source seam is required, follow the upstream submodule workflow and prove the runnable sidecar artifact or capability-gate/fail closed.

## Sequential Work Units

### 1. Sidecar Truth And Capability Baseline

Goal: preserve custom current-RID sidecar-only startup and make repo-pinned selected-artifact truth explicit before shared topology builds on it.

Touched areas:
- `src/OpenCodeAvalonia.Runtime` resolver, provenance, route-support, and capability loading code.
- Runtime tests for resolver/capability fail-closed behavior.
- `docs/reference/control-contract.md`, `docs/reference/compatibility-versioning.md`, and current plan validation notes when behavior changes.

Upstream source of truth:
- `opencode --version` for the repo-selected custom sidecar identity.
- App-local dev provenance stamp when present.
- Selected sidecar route probes such as health/status and current route-support checks.

Product contract to land:
- A production internal selected-artifact state consumed by built-in runtime sessions and the future manager.
- Operational unknown/unsupported route state must hide or reject unsupported behavior rather than fabricate capabilities.
- No public raw binary/path/process contract.
- No new `/global/capabilities` route or dynamic sidecar capability negotiation unless a later plan separately justifies it for the repo-selected sidecar contract rather than arbitrary sidecar support.

Validation gate:
- Resolver positive/negative tests for official, PATH, old-cache, missing, stale, and arbitrary custom-suffix artifact cases.
- Fail-closed tests for unsupported operational route responses.
- `Risk=RuntimeSidecar` live proof against the repo-selected current-RID custom artifact before stronger support claims.

Done when:
- Unsupported artifacts and arbitrary non-selected custom suffixes fail closed.
- Missing routes produce unknown/unsupported operational route state.
- Later work units can depend on one selected artifact truth source.

### 2. Automatic Shared Sidecar Leasing

Goal: replace per-control default process ownership with an automatic runtime-owned app/process lease manager.

Touched areas:
- `OpenCodeAvalonia.Runtime` process startup and ownership types, including `OpenCodeRuntimeSession` and `OpenCodeServerProcess` call paths.
- Runtime lifecycle tests.
- Control/runtime contract docs for the default built-in path.

Upstream source of truth:
- OpenCode Desktop one-server-many-session topology.
- Existing custom sidecar launch path accepted by this repo.

Product contract to land:
- Internal shared lease manager keyed by compatible custom artifact and launch options.
- Per-control active session state remains isolated.
- Host-provided `ServerEndpoint` remains advanced only and is not the normal sharing mechanism.

Validation gate:
- Lifecycle tests with process factories proving startup coalescing, reference counting, and disposal behavior.
- Two controls/two sessions/one sidecar-process proof with the supported current-RID custom sidecar.

Done when:
- Concurrent built-in controls coalesce onto one validated custom sidecar.
- `ResetAsync()`/`ShutdownAsync()` releases only the current control lease unless it is the last compatible consumer.
- No host endpoint boilerplate is needed for normal sharing.

### 3. Manager-Owned `/global/event` Demux And Fanout

Goal: move shared-topology event ownership into the runtime manager and feed sessions normalized session-scoped changes.

Touched areas:
- Runtime SSE loop/event parser/fanout code.
- Runtime diagnostics for event source state.
- Runtime tests for global event envelopes and isolation.

Upstream source of truth:
- `/global/event` SSE stream with wrapped `{ directory, payload }` event shape.
- Current raw `/event` payload parser as reusable inner payload parser, not as the shared-manager stream.

Product contract to land:
- Manager unwraps by `payload`, demuxes by `directory`, and routes by `payload.properties.sessionID` where present.
- Controls and sessions receive normalized session-scoped events only.
- Shared topology fails closed or blocks if the selected custom sidecar lacks the required global stream behavior.

Validation gate:
- Fake SSE envelope tests for wrapped global events, unmatched sessions, reconnect, disposal, and malformed payloads.
- Live current-RID sidecar proof for `/global/event`, or a documented blocker/capability gate if unavailable.

Done when:
- Two sessions receive only their own events from one manager stream.
- No silent fallback hides `/global/event` shape or artifact gaps in shared topology.

### 4. Coherent Bootstrap And Capability Snapshot

Goal: load provider/model/agent/command/action/session route state coherently under the shared manager so UI affordances reflect current artifact truth.

Touched areas:
- Runtime capability loading and refresh code.
- `OpenCodeSessionCapabilities` mapping.
- Snapshot import downgrade/scrubbing tests.
- Control capability-driven UI tests where affordances depend on capability state.

Upstream source of truth:
- Provider/model routes.
- Agent discovery.
- `GET /command`.
- Session/status/action route responses and events.

Product contract to land:
- One effective runtime capability snapshot with explicit unknown/supported/unsupported route states plus per-session overlays.
- Snapshot import cannot promote stale command/action/session capability rows into current truth.

Validation gate:
- Route matrix tests for providers, agents, commands, actions, sessions, permissions, questions, and unsupported responses.
- Snapshot import downgrade tests.
- Fast control/runtime tests for hidden/disabled affordances.

Done when:
- UI never advertises stale imported or unproven capabilities.
- Later lifecycle, safety, composer, and tool work can consume one capability truth source.

### 5. Session Lifecycle, Catalog, Resume, And Navigation Facts

Goal: close one-control/one-active-session lifecycle plus CLI-equivalent list/resume/new/fork/child/subagent facts without moving routing into the control.

Touched areas:
- Core session/navigation contracts.
- Runtime session creation/attach/catalog/resume/fork/child mapping.
- `OpenCodeControl` navigation event behavior and tests.
- Debug host only as host-owned proof when needed.

Upstream source of truth:
- Session create/attach/get routes: `POST /session`, `GET /session/{id}`, and host-owned `ExistingSessionId` attach.
- Workspace catalog routes: `GET /session` and `GET /session/{id}/children`; no upstream resume route is invented.
- Child/fork session route/event data, plus same-directory `/global/event` session-created/updated/deleted invalidation.

Product contract to land:
- Production session catalog and host-owned attach/resume-by-id contract separated from control-owned routing.
- `OpenCodeControl` keeps one active session and emits host-owned `SessionNavigationRequested` for child/fork navigation.
- `/new` clears the active conversation while preserving initialized runtime/server and does not restore latest autosaves.

Validation gate:
- Runtime route tests for create/attach/list/resume/new/fork/children.
- Control tests for navigation events and one-active-session behavior.
- Live current-RID sidecar proof for session list/resume if claiming support.

Done when:
- Hosts can list/resume through normalized data where upstream supports it.
- Fork/child navigation emits host-owned requests.
- Missing session-list/resume support is capability-gated or recorded as an upstream/artifact blocker, not faked from autosaves.

### 6. Safety Semantics Under Shared Topology

Goal: prove approvals/questions/permissions/cancellation remain session-scoped under shared leasing and event fanout.

Touched areas:
- Runtime permission/question/cancel route handling.
- HostBridge routing and control UI tests.
- Session state and pending request reconciliation.

Upstream source of truth:
- Permission/question list and response routes.
- `session.abort` or current cancellation route.
- Permission/question/session events from the selected event stream.

Product contract to land:
- Existing approval/question/cancel contracts hardened for shared topology.
- Pending decisions are correlated to the correct active session/control.

Validation gate:
- Two-session tests for simultaneous approvals/questions and cancellation.
- HostBridge routing tests for handled/unhandled decisions.
- Polling/event reconciliation tests after reply/reject/cancel.

Done when:
- Simultaneous decisions do not leak across controls.
- Cancellation affects only the active session.
- Host-mediated policy remains optional and explicit.

### 6A. Cross-Workspace Shared Sidecar Isolation

Goal: promote Desktop-like one-process sidecar sharing across multiple runtime workspaces into first-RC scope without moving workspace ownership into host tabs or sample orchestration.

Touched areas:
- Runtime shared lease keying and sidecar process manager.
- Per-request workspace directory/header handling.
- Manager-owned `/global/event` directory filtering and session fanout.
- Session catalog, child-session, approval/question/cancellation, tool/action, shell/file operation, and diagnostics isolation tests.

Upstream source of truth:
- OpenCode's one-server-many-session behavior, request directory scoping, and `/global/event` `{ directory, payload }` envelopes.
- Repo-local runtime workspace configuration, not host tab identity.

Product contract to land:
- Compatible built-in controls in one host process can share one repo-selected custom sidecar across different normalized workspace directories when launch/provenance settings are compatible.
- Runtime workspace means the OpenCode working directory plus launch/provenance context; sample/host tabs remain shell UI and do not define runtime isolation.
- If cross-workspace isolation cannot be proven on the selected sidecar, the runtime fails closed or records a blocker instead of silently creating sidecar pools while claiming one-process cross-workspace support.

Validation gate:
- Runtime tests with at least two different workspace directories sharing one sidecar process and one manager-owned `/global/event` stream.
- Proof that events, session catalogs, child refs, approvals, questions, cancellation, tool activity, runtime actions, shell/file operations, diagnostics, and refresh/reconciliation are filtered by both directory and session where applicable.
- Tests or live proof that reset/shutdown in one workspace does not terminate or corrupt the other workspace's session.
- Sample-host smoke with host-owned tabs spanning same-workspace and different-workspace controls after the runtime proof lands.

Done when:
- Cross-workspace one-process sharing is validated as runtime-owned behavior, not sample-host orchestration.
- Directory and session leakage tests pass for the selected current-RID custom sidecar path or the feature remains blocked/fail-closed with the blocker recorded.

### 7. Tool And Runtime Action Visibility

Goal: recheck OpenCode-owned tool/action activity through shared event/bootstrap state without adding host tool mediation.

Touched areas:
- Runtime protocol parsing for message/tool parts and tool activities.
- Runtime actions for compact/summarize/undo/redo/fork/share/unshare.
- Transcript/control rich-surface tests.

Upstream source of truth:
- Message and tool part events/payloads.
- Runtime action routes for summarize/revert/unrevert/fork/share/unshare and related status.

Product contract to land:
- Display-only tool/action contract remains runtime-owned.
- `OpenCodeRuntimeActionOption` stays capability-gated and fail-closed.
- No host tool override/control seam in this parity pass.

Validation gate:
- Fake protocol tests for tool/action event mapping and disabled/unsupported actions.
- Control rich-surface tests for per-session rendering.
- Live sidecar smoke for representative action behavior where feasible.

Done when:
- Tool activity/results/actions render per session.
- Unsupported or disabled actions fail closed.
- No product API suggests host-side tool mediation.

### 8. Snapshot, Autosave, Import, And Export Truth Under Shared Topology

Goal: make stable resume truthful when sessions are backed by shared sidecar leases.

Touched areas:
- Runtime snapshot export/import code.
- Autosave retention and restore tests.
- Control-contract docs for snapshot semantics.

Upstream source of truth:
- Normalized runtime snapshot contract.
- Current session route truth after restore/attach.

Product contract to land:
- Snapshots persist normalized transcript/operator/session state only.
- Snapshots never persist process endpoint, PID, lease id, raw sidecar internals, or host-owned policy.
- Pending approvals/questions restore only when self-contained and current-route-compatible; otherwise downgrade visibly.

Validation gate:
- Snapshot roundtrip tests with two leased sessions.
- Autosave retention tests.
- Import downgrade tests for stale sidecar/capability/session state.

Done when:
- Import/export/autosave work under shared topology without process leakage or cross-session overwrite.
- Missing or stale runtime facts fail closed to visible safe state.

### 9. Provider, Account, And Config CLI Pass-Through Audit

Goal: audit upstream CLI/runtime provider/account/config behavior and land only minimum pass-through/status plumbing that does not transfer credential or policy ownership.

Touched areas:
- Runtime provider/account/config route parsing or upstream seam plan.
- Optional replaceable pass-through UI only if the runtime contract exists and stays policy-neutral.
- Docs/decision updates for any discovered CLI parity blocker.

Upstream source of truth:
- OpenCode CLI/runtime provider/account/config routes, commands, or source behavior.
- Not Desktop settings UI by itself.

Product contract to land:
- Replaceable pass-through/status contract only.
- No credential storage, auth policy, organization policy, app settings, or provider settings ownership in OpenCodeAvalonia.

Validation gate:
- Route/source audit notes.
- Parser/transport tests for provider/account status when routes exist.
- Explicit manual QA acceptance checkpoint before claiming real OAuth/account behavior.
- Upstream source plus runnable sidecar artifact proof if a new route is required.

Done when:
- CLI-equivalent behavior is passed through, explicitly unsupported/fail-closed, or blocked with named upstream/artifact work.
- No OpenCodeAvalonia credential or auth responsibility is introduced.

### 10. Composer Affordance Reproof Under Shared Manager

Goal: prove current C# composer resolver and runtime-backed affordances still work through the final shared manager topology.

Touched areas:
- `OpenCodeControl` composer behavior.
- Runtime command/shell/file mention/session lifecycle adapters.
- Control composer tests and runtime route tests.

Upstream source of truth:
- Agent discovery.
- File search.
- `GET /command` and `/session/{id}/command`.
- Prompt submit route.
- `/session/{id}/shell`.
- Runtime action routes.

Product contract to land:
- Existing structured prompt, `@`, attachments, runtime `/`, private runtime-action aliases, `/new`, and one-shot `!` contracts remain the production path.
- Rich Desktop file-range/comment/context compose semantics stay deferred unless explicitly promoted.

Validation gate:
- Control composer tests for draft transaction preservation, lazy session creation, and affordance visibility.
- Runtime route tests for command/shell/prompt/file search/action dispatch.
- Live sidecar command/shell smoke where feasible.

Done when:
- Drafts clear only after accepted operations.
- Failures preserve operator draft/attachments.
- Command/shell/action execution and fail-closed behavior survive shared topology.

### 11. Windows Current-RID Live Validation Closeout

Goal: prove the integrated first-release parity path on the supported Windows/current-RID custom sidecar path.

Touched areas:
- Active implementation plan validation section.
- `docs/architecture/current-state.md` and release/compatibility references only after proof exists.

Upstream source of truth:
- Supported app-local or override custom sidecar only.
- Current recorded `upstream/opencode` gitlink and sidecar provenance.

Product contract to land:
- No new API contract; this is the evidence gate before stronger first-release support claims.

Validation gate:
- `dotnet build OpenCodeAvalonia.sln`.
- Fast test suite per `docs/playbooks/test-selection.md`.
- Risk-targeted slow groups for changed runtime/control areas.
- `Risk=RuntimeSidecar` with strict `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing to the validated custom current-RID artifact.
- Manual QA checkpoint only for real provider/account/OAuth claims.

Done when:
- First-release parity claims are backed by local live custom-sidecar proof, not fake-server-only tests.
- Any unavailable artifact/provider/manual proof is recorded in the active plan ledger and final status.

## Hard Dependencies

1. Sidecar truth must land before every route/event support claim.
2. Shared leasing must land before shared `/global/event` fanout.
3. `/global/event` fanout must land before multi-session safety, tool, and cancellation isolation can be claimed.
4. Coherent bootstrap/capability state must land before lifecycle, safety, composer, and tool affordances are considered release-ready.
5. Session catalog/navigation should land before snapshot truth and provider polish because restore/import and host navigation need stable session identity facts.
6. Provider/account/config pass-through should wait until the shared runtime foundation is stable; real provider/OAuth proof requires explicit manual QA acceptance.
7. Cross-workspace one-process sharing has landed as WU6A before final sample-host, sidecar security, WU11, and RC packaging evidence claims; later work must build on that scoped same-process path rather than reclassifying it as pending.
8. Composer and tool polish should run after shared topology so the final supported path, not the old per-control process path, is what gets proven.

## Known Risks And Blockers

| Item | Requirement at risk | Action |
| --- | --- | --- |
| Missing or stale custom current-RID sidecar artifact | Runtime availability proof | Block implementation claim until artifact is built/selected/proven, or capability-gate/fail closed. |
| `/global/event` route absent or incompatible | Shared manager event fanout | Stop and raise the route/artifact gap; do not silently fallback while claiming shared topology. |
| Session list/resume route missing | CLI session parity | Audit upstream CLI/runtime source; add upstream generic seam plus artifact proof or record unsupported/fail-closed behavior. |
| Broader shared-topology proof incomplete after WU6A | Release-grade shared topology across different workspaces/AGENTS contexts | Build on the landed request/event/bootstrap/catalog/pending-decision isolation proof and complete later tool/action, snapshot, provider/account, composer, host-bridge, and sidecar-security proof without inventing sidecar pools as a substitute for the one-process feature. |
| Duplicate controls attached to one upstream session | State and decision leakage | Require an explicit policy before claiming supported duplicate attach behavior. |
| Provider/account/OAuth proof unavailable | Provider pass-through claims | Use parser/transport tests only for route shape; real provider claims need manual QA acceptance. |
| Upstream source route needed | Runtime artifact availability | Follow submodule publication and sidecar artifact intake gate before product code depends on the route. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dispatch one xhigh implementation planning lane | Complete | `session-id-1158`. |
| Define sequential work units | Complete | Work units 1-11 in this plan. |
| Capture no temporary/fake product seam guardrails | Complete | Product guardrails section. |
| Capture dependencies and blockers | Complete | Hard dependencies plus known risks/blockers sections. |
| Update routing docs | Complete | `plans/README.md`, `docs/architecture/current-state.md`, `docs/reference/desktop-parity-seams.md`, `plans/2026-05-03-first-release-desktop-parity-scope-plan.md`, and `AGENTS.md`. |
| Validate docs-only plan changes | Complete | Validation section records whitespace, conflict-marker, stale allowance, and diff review evidence. |
| Lock 1:1 repo sidecar version policy | Complete | Added `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md` and aligned sidecar/runtime/compatibility docs. |
| Re-plan Work Unit 1 under version lock | Complete | Corrected planning lane `session-id-1156`; no `/global/capabilities` route for arbitrary sidecar negotiation. |
| Validate docs-only sidecar policy changes | Complete | Validation section records whitespace, conflict-marker, policy-wording search, and diff review evidence. |
| Resolve Work Unit 1 dependency merge conflicts | Complete | Local merge commit `041a8c0` integrates `ai/shared-sidecar-topology` while preserving newer DebugHost/Zellij/sample-orchestration boundary wording and locked sidecar policy wording. |
| Implement Work Unit 1 sidecar truth baseline | Complete | `OpenCodeRuntimeSidecarResolver` now exposes an internal selected sidecar identity, accepts only release `1.14.24-avalonia.20260427.1` or stamped dev `1.14.24-avalonia.dev`, rejects arbitrary custom suffixes, requires dev provenance stamps, and carries identity on resolved sidecars for future manager work. |
| Add Work Unit 1 resolver/provenance tests | Complete | Runtime tests cover explicit selected identity, official-version rejection, arbitrary custom-suffix rejection, release without dev stamp, dev missing/stale provenance failure, dev matching provenance success, missing custom artifact failure, source-gitlink guard, and existing operational route fail-closed cases. |
| Update Work Unit 1 durable docs | Complete | Updated `AGENTS.md`, `README.md`, current-state, sidecar policy, version-lock policy, compatibility, control-contract, release-readiness, and this plan to reflect exact selected release/dev sidecar identities. |
| Validate Work Unit 1 | Complete | Validation section records targeted tests, build, fast suite, and live `Risk=RuntimeSidecar` proof against the task-worktree app-local dev sidecar. |
| Implement Work Unit 2 same-workspace shared sidecar leasing | Complete | Built-in `OpenCodeRuntimeSession` now acquires an internal reference-counted shared lease when `ServerEndpoint` is null; lease keys include normalized workspace, hostname, port, pure mode, selected executable/version/identity, expected fork commit, and a private launch-environment fingerprint, while excluding session id, title, model/agent, storage, host bridge, UI state, and autosave settings. |
| Preserve external-server and per-session transport boundaries for Work Unit 2 | Complete | Host-supplied `ServerEndpoint` bypasses the manager; each runtime session keeps its own `HttpClient`, state, active session id, `/event?sessionID=<active session id>` request, local event filtering, polling, and refresh behavior. No `/global/event`, public sidecar manager, public endpoint lease, PID, binary path, dynamic sidecar negotiation, cross-workspace sharing, or sample orchestration was added. |
| Add Work Unit 2 manager and runtime-session tests | Complete | New focused tests cover concurrent same-key acquire coalescing, reference-count disposal, last-lease process disposal, startup failure retry, cancellation, different key separation, exited process non-reuse, built-in lease-provider use, `ServerEndpoint` bypass, per-session event requests/filtering, and one shared lease surviving another session's disposal. |
| Update Work Unit 2 durable docs | Complete | Updated `AGENTS.md`, `README.md`, current-state, control-contract, desktop-parity seams, compatibility/versioning, release-readiness, and this plan to distinguish implemented same-workspace leasing from pending `/global/event` fanout, cross-workspace sharing, and broader shared-topology safety proof. |
| Validate Work Unit 2 | Complete | Validation section records targeted lifecycle/session tests, solution build, fast suite with exact failed-test rerun, `Risk=RuntimePolling`, and live current-RID `Risk=RuntimeSidecar` proof for two built-in sessions sharing one selected sidecar process. |
| Implement Work Unit 3 manager-owned `/global/event` demux/fanout | Complete | `OpenCodeSharedSidecarLeaseManager` lease entries now own an internal `OpenCodeGlobalEventHub`; managed built-in sessions subscribe to that hub instead of starting `/event?sessionID`, while advanced `ServerEndpoint`, direct injected `HttpClient`, and non-managed internal paths retain the old per-session event loop and fallback. |
| Add Work Unit 3 global event parser/isolation behavior | Complete | The hub opens one `/global/event` stream per lease key/process, parses wrapped `{ directory, payload }` envelopes, accepts missing directory only for `server.connected`/`server.heartbeat`, compares normalized directories, routes bus-style `payload.properties.sessionID` events to matching active subscribers, treats `server.connected` as reconciliation, treats heartbeat as liveness only, records sync variants as diagnostic-only, reconnects without cursor replay/`Last-Event-ID`, and fails closed for missing/incompatible managed global streams. |
| Add Work Unit 3 fake-server tests | Complete | Runtime tests cover two same-workspace managed sessions using one `/global/event` and zero `/event?sessionID`, same directory/session match, same directory/other session isolation, other directory/matching session isolation, no-session-id ignore, connected reconciliation, heartbeat liveness, malformed envelope no fallback, sync diagnostic-only variants, `/global/event` 404 fail-closed, raw non-envelope fail-closed, reconnect without replay headers, and external/direct non-managed per-session event behavior. |
| Update Work Unit 3 durable docs | Complete | Updated `AGENTS.md`, current-state, control-contract, desktop-parity seams, compatibility/versioning, release-readiness, and this plan to distinguish implemented manager-owned `/global/event` fanout from pending broader safety semantics, tool/action visibility, coherent bootstrap, session lifecycle/catalog, snapshot/provider/composer work, and live validation closeout. |
| Validate Work Unit 3 | Complete | Validation section records targeted global event/per-session event tests, solution build, fast suite, `Risk=RuntimePolling`, and live current-RID `Risk=RuntimeSidecar` proof against the app-local dev sidecar produced by the build. |
| Implement Work Unit 4 coherent bootstrap/capability state | Complete | Built-in runtime now loads `/provider`, `/agent`, and `/command` as one bootstrap operation, maps `200` plus valid parse to supported rows, `404` to unsupported/empty/hidden, and malformed/incompatible/transient failures to unknown/empty/hidden diagnostics. Managed shared lease entries cache bootstrap facts for same-key sessions; advanced `ServerEndpoint`, direct `HttpClient`, and non-managed paths remain per-session. |
| Preserve per-session overlays for Work Unit 4 | Complete | Effective capabilities are rebuilt from shared bootstrap facts plus current session overlays for runtime actions, todos, child-session rows, route states, transcript facts, approvals, questions, and current action state. Runtime actions are recomputed from current messages/share/revert state and fail closed with refresh on execution errors. |
| Harden Work Unit 4 snapshot import truth | Complete | Snapshot import treats provider/model/agent/command/action/todo/child-session rows and route states as historical only; current route/bootstrap facts win, unavailable imported preferred model/variant/agent selections downgrade to current defaults/selectable rows, and valid local work-boundary projection facts can remain without claiming current `/turns` support. |
| Add Work Unit 4 focused tests | Complete | Runtime tests cover provider/agent/command supported, 404 unsupported, malformed, and transient failure states; shared-manager tests prove two managed sessions share bootstrap facts while runtime-action overlays stay isolated; snapshot tests prove stale rows and imported runtime actions are not promoted and imported unavailable model/variant/agent selections downgrade to current facts. |
| Update Work Unit 4 durable docs | Complete | Updated `AGENTS.md`, `README.md`, current-state, control-contract, desktop-parity seams, compatibility/versioning, release-readiness, plan index, and this plan to distinguish implemented coherent bootstrap/capability state from still-pending session lifecycle/catalog, safety, tool/action visibility/descriptor, snapshot truth, provider/account, composer reproof, and live closeout work. |
| Validate Work Unit 4 | Complete | Validation section records focused runtime tests, runtime session/shared-manager suite, solution build, fast suite, `Risk=RuntimePolling`, and live current-RID `Risk=RuntimeSidecar` proof against the app-local dev sidecar produced by the build. |
| Implement Work Unit 5 session lifecycle/catalog/navigation facts | Complete | `OpenCodeRuntimeSession` now implements `IOpenCodeSessionCatalogSession` with `GET /session`, `GET /session/{id}`, and `GET /session/{id}/children`; `ExistingSessionId` attaches without latest-autosave restore; `/new` clears active conversation state while preserving the initialized runtime/lease; fork and child references carry parent/source metadata where available. |
| Preserve Work Unit 5 control/host boundary | Complete | `OpenCodeControl` remains one active session and emits existing `SessionNavigationRequested` requests for child/fork navigation; no router, tab manager, catalog UI, sample orchestration, autosave-backed fake catalog, new upstream route, dynamic sidecar negotiation, or `/global/capabilities` behavior was added. |
| Add Work Unit 5 focused tests | Complete | Runtime/core/control tests cover catalog list/get/filter/route-state, unsupported list fail-closed behavior, existing-session-over-autosave startup, route/transcript child merge, fork source metadata, same-directory global catalog invalidation without replay cursor claims, `/new` shared-lease preservation and next-submit session creation, and control child/fork navigation metadata. |
| Update Work Unit 5 durable docs | Complete | Updated `AGENTS.md`, `README.md`, current-state, product-boundary, repo-map, control-contract, desktop-parity seams, compatibility/versioning, release-readiness, transcript projection, plan index, and this plan to distinguish implemented route-backed session lifecycle/catalog/navigation facts from remaining safety/tool/snapshot/provider/composer/live-closeout work. |
| Validate Work Unit 5 | Complete with follow-up direct proof gap now closed | Original validation section records focused contract/runtime/control tests, runtime session/shared-manager suite, solution build, fast suite, `Risk=RuntimePolling`, and broad live current-RID `Risk=RuntimeSidecar` proof against the app-local dev sidecar produced by the build; the 2026-05-03 direct proof gap closure below adds the missing live calls to `IOpenCodeSessionCatalogSession.ListSessionsAsync`, `GetSessionAsync`, `ListChildSessionsAsync`, and `ExistingSessionId` attach/resume. |
| Commit task-branch handoff | Complete | Local task branch commit `2f5473e2090b` created for Work Unit 5 implementation and validation evidence; a follow-up docs-only handoff commit records this completed ledger row. |
| Close Work Unit 5 direct live catalog/resume proof gap | Complete | Added `CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach` to `OpenCodeRuntimeSmokeTests`; validation below records focused live selected-sidecar proof, full `Risk=RuntimeSidecar`, solution build, and fast suite. |
| Close final Work Unit 1-5 gap bundle | Complete | `plans/2026-05-03-wu1-5-final-gap-closure-plan.md` records the final closure for stale imported model execution with zero current provider rows, no-active-session catalog invalidation, explicit child-route fail-closed behavior, and stale docs/sidecar wording alignment. |
| Implement Work Unit 6A cross-workspace shared sidecar isolation | Complete | `plans/2026-05-03-cross-workspace-sidecar-isolation-plan.md` records lease-key workspace removal, per-workspace bootstrap caches, directoryless shared `/global/event` hub with per-subscriber directory/session filtering, workspace-scoped session catalog/query handling, explicit session-info mismatch rejection, and approval/question pending-request guards. |
| Add Work Unit 6A fake-server and live proof | Complete | Focused fake-server tests cover one global stream, per-workspace bootstrap/catalog/event isolation, request headers/query, shell/file/cancel scoping, and pending approval/question guards; live `Risk=RuntimeSidecar` covers two different workspaces sharing one selected sidecar process with catalog isolation. |
| Update Work Unit 6A durable docs | Complete | Updated AGENTS, README, current-state, product-boundary, control-contract, desktop parity seams/decision, compatibility/versioning, release-readiness, shared-topology decision, plan index, RC prioritization, and this plan. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for Work Units 1-5 and WU6A | None | None | None | None | Not needed | Clear | Continue |

## Validation

Docs-only validation required for this planning work:

- Initial plan validation before commit `96e65c6`: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only; Markdown conflict-marker search passed with no matches; stale wording search found only intended guardrail lines; diff/stat reviewed.
- Sidecar version-lock policy validation: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only; Markdown conflict-marker search passed with no matches; policy-wording search found the intended repo-selected sidecar, dynamic-negotiation, and `/global/capabilities` guardrail lines; diff/stat reviewed.

Product build/test/live sidecar proof is not required for this plan-only change. It is required for the implementation work units before support claims are made.

Work Unit 1 validation:

- Dependency merge conflict validation: `git diff --check` passed; anchored Markdown conflict-marker search across `AGENTS.md`, `docs`, and `plans` passed before merge commit `041a8c0`.
- Initial broad targeted smoke command `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSmokeTests"` failed because it intentionally included live `Risk=RuntimeSidecar` tests while `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was not set. This was an environment selection issue, not a code failure; the live proof was rerun after the solution build produced the app-local sidecar.
- Targeted resolver/non-slow smoke tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSmokeTests&Speed!=Slow"` passed: 6 passed, 0 failed.
- Operational route fail-closed tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~FailsClosed|FullyQualifiedName~Route404"` passed: 11 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; the DebugHost build target produced the repo-local app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 123, DebugHost 20, Controls 170; 328 total passed, 0 failed.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar"` passed: 12 passed, 0 failed.

Work Unit 2 validation:

- Targeted shared sidecar manager/session tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests"` passed: 9 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; the DebugHost build target produced the app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- First fast suite run: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed only `OpenCodeAvalonia.Runtime.Tests.OpenCodeSharedSidecarLeaseManagerTests.ConcurrentSameKeyAcquireCoalescesStartup` because the fake process-factory key used the real environment fingerprint and parallel fast tests could mutate environment variables between concurrent fake acquires. The fake key was corrected to a deterministic test-only fingerprint; product lease keys still include the real private launch-environment fingerprint.
- Exact failed-test rerun: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeSharedSidecarLeaseManagerTests.ConcurrentSameKeyAcquireCoalescesStartup"` passed: 1 passed, 0 failed.
- Runtime polling risk group: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimePolling"` passed: 2 passed, 0 failed.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar"` passed: 13 passed, 0 failed. This includes `TwoBuiltInRuntimeSessionsShareOneSelectedSidecarProcess`, proving two built-in runtime sessions on the same normalized workspace coalesce to one selected custom sidecar process for this Work Unit 2 slice.
- Final fast suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 132, DebugHost 20, Controls 170; 337 total passed, 0 failed.

Work Unit 3 validation:

- Targeted manager-owned global event tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests"` passed: 10 passed, 0 failed. Coverage includes one `/global/event` stream for two same-workspace managed sessions, zero managed `/event?sessionID` requests, fanout/isolation by directory and session id, connected reconciliation, heartbeat liveness, malformed envelope no fallback, sync diagnostic-only handling, `/global/event` 404 fail-closed, raw non-envelope fail-closed, reconnect without `Last-Event-ID`, and external `ServerEndpoint` per-session fallback preservation.
- Focused legacy per-session event tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~EventStream"` passed: 7 passed, 0 failed, proving direct/non-managed test paths still use `/event?sessionID` and the existing unfiltered `/event` fallback.
- Final combined focused event rerun after the cancellation-link correction: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~EventStream"` passed: 14 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; the DebugHost build target refreshed the app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 139, DebugHost 20, Controls 170; 344 total passed, 0 failed.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` passed: Runtime 13 passed, 0 failed; other projects reported no matching tests. This exercises the repo-selected current-RID custom sidecar path after managed sessions require `/global/event` rather than falling back to per-session `/event`.

Work Unit 4 validation:

- Focused bootstrap/import/runtime-action/shared-manager command: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Bootstrap|FullyQualifiedName~ImportSnapshot|FullyQualifiedName~RuntimeActionExecution|FullyQualifiedName~SharedManagedSessionsShareBootstrapFacts"` initially failed `RuntimeActionExecutionErrorsFailClosedAndRefreshCurrentState` because the test expected `Ready` after a refresh of a transcript containing a user-only unfinished turn; the expectation was corrected to `Running`, and the rerun passed: 11 passed, 0 failed.
- Runtime session and shared-manager suite command: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` passed: 141 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; the DebugHost build target refreshed the app-local dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 145, DebugHost 20, Controls 170; 350 total passed, 0 failed.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` passed: Runtime 13 passed, 0 failed; other projects reported no matching tests. This exercises the repo-selected current-RID custom sidecar path after managed sessions share bootstrap facts in addition to shared leasing and `/global/event` fanout.

Work Unit 5 validation:

- Initial solution build: `dotnet build OpenCodeAvalonia.sln` failed only because `samples/OpenCodeAvalonia.DebugHost/obj/Debug/net8.0/OpenCodeAvalonia.DebugHost.dll` was locked by another process; product/runtime/control/test assemblies compiled before the locked DebugHost write failed. This remains a validation environment blocker until the lock is cleared or the build is rerun successfully.
- Focused core contract tests: `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --filter "OpenCodeContractsTests"` passed: 15 passed, 0 failed.
- Focused runtime lifecycle/catalog tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ExistingSessionIdWinsOverLatestAutosaveRecovery|RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes|RuntimeSessionCatalogFailsClosedWhenListRouteIsMissing|RuntimeMergesRouteChildrenWithTranscriptChildReferences|RuntimeRecallsCompactedRangeAndExecutesActionsThroughRoutes|GlobalSessionEventsInvalidateWorkspaceCatalogWithoutReplayCursorClaim|StartNewConversationClearsActiveSessionWithoutRestartingSharedSidecar"` passed after fixing test-server routing and transcript child source metadata: 7 passed, 0 failed.
- Focused control navigation tests: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "ChildSessionAffordancesRaiseHostNavigationRequests|RuntimeForkSlashCommandFeedsHostOwnedNavigationPath"` passed: 2 passed, 0 failed.
- Runtime session and shared-manager suite command: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` passed: 147 passed, 0 failed.
- Serial solution build after the initial parallel contention: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors and confirmed the app-local dev sidecar was current.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 151, Controls 170, DebugHost 20; 356 total passed, 0 failed.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 13 passed, 0 failed; other projects reported no matching tests. This exercises the repo-selected current-RID custom sidecar path after Work Unit 5's route-backed session lifecycle/catalog/navigation changes.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1` passed: Runtime 2 passed, 0 failed; other projects reported no matching tests.
- Final standard solution build rerun: `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors; the earlier DebugHost DLL lock did not recur.

Work Unit 5 direct live catalog/resume proof gap closure validation:

- Gap distinction: the earlier broad Work Unit 5 `Risk=RuntimeSidecar` pass proved the selected current-RID sidecar still worked after the WU5 implementation, but it did not directly call `IOpenCodeSessionCatalogSession`, `ListSessionsAsync`, `GetSessionAsync`, `ListChildSessionsAsync`, or `ExistingSessionId` attach/resume. The new focused live smoke test closes that direct proof gap.
- Sidecar setup: `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1` passed with 0 warnings and 0 errors after building/refreshing the app-local current-RID dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Focused direct live proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSmokeTests.CustomSidecarArtifactSupportsSessionCatalogAndExistingSessionAttach" -m:1` passed: 1 passed, 0 failed. The test uses a poisoned `PATH`, disables dev source launch, disables project config, uses a fake OpenAI-compatible provider, creates a unique ignored workspace, starts a built-in runtime session with `CreateSessionOnStart = true` and `RestoreLatestAutosaveOnStart = false`, directly calls `ListSessionsAsync`, `GetSessionAsync`, and `ListChildSessionsAsync`, disposes the first runtime session, starts a fresh built-in runtime session with `ExistingSessionId`, verifies the active session id, and verifies the prompt sentinel persisted in the attached transcript.
- Full live sidecar risk group: with the same `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 14 passed, 0 failed; other projects reported no matching tests.
- Serial solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors.
- Serial fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 151, Controls 170, DebugHost 20; 356 total passed, 0 failed.

Final Work Unit 1-5 gap bundle closure validation is recorded in `plans/2026-05-03-wu1-5-final-gap-closure-plan.md`.

Work Unit 6A cross-workspace shared sidecar isolation validation:

- Focused shared sidecar tests: `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests|FullyQualifiedName~OpenCodeSharedSidecarLeaseManagerTests"` passed: 25 passed, 0 failed. Rerun after the lease-cache lock correction also passed: 25 passed, 0 failed.
- Initial fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed only `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes` because the old expectation did not account for explicit workspace filtering; the expectation was corrected and the exact failed-test rerun passed: 1 passed, 0 failed.
- Solution build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 8 `NU1900` warnings from the unavailable MyGet vulnerability-data source and 0 errors; the DebugHost build target refreshed the app-local current-RID dev sidecar at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native` with version `1.14.24-avalonia.dev`.
- Fast suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 159, Controls 170, DebugHost 20; 364 total passed, 0 failed, with the same `NU1900` warnings.
- Runtime polling risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1` passed: Runtime 2 passed, 0 failed; other projects had no matching tests, with the same `NU1900` warnings.
- Live current-RID sidecar proof: with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/win-x64/native`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` passed: Runtime 15 passed, 0 failed; other projects had no matching tests, with the same `NU1900` warnings. This includes cross-workspace one-process process coalescing and catalog isolation against the repo-selected current-RID dev sidecar.
