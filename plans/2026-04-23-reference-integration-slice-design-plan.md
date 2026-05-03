# 2026-04-23 Reference Integration Slice Design Plan

## Status
Completed; final closure pass landed in `plans/2026-04-24-reference-integration-epic-closure-plan.md`

Supersession note, 2026-05-01: this plan remains historical execution evidence for the first debug-container sample.

Promotion note, 2026-05-02: the debug-host/Zellij-sample-host split decision promotes Zellij parity as the richer sample-host direction while preserving a separate one-control debug host. `samples/OpenCodeAvalonia.SampleOrchestration` is now rejected by `docs/decisions/2026-05-02-sample-orchestration-rejected.md`; this historical plan must not be used to create that project, layer, namespace, package, or equivalent shared sample orchestration engine.

## First-Pass Cut
This pass intentionally narrows the reference integration slice to a barebones sample host debug container. The goal is to run the existing control in a host, smoke major control functionality, and expose integration issues quickly, not to polish a starter ADE.

The six-agent planning pass for this turn converged on this minimum:
- create only `samples/OpenCodeAvalonia.SampleHost` for now
- use black-box `OpenCodeControl` startup only
- attach a crude sample `HostBridge` for external opens plus explicit default-off approval/question dialog routing
- add a simple host debug log for control events and bridge calls
- add deterministic sample-host composition/configuration tests that do not require provider credentials or a live runtime
- reject `samples/OpenCodeAvalonia.SampleOrchestration`; repeated product-worthy integration glue belongs under `src/`, while sample-shell/demo convenience stays inside sample host projects

## Assumptions And Unknowns
Assumptions:
- the first host sample should favor visible debug controls over polished ADE layout
- the sample uses black-box control mode only and never sets the preview/deferred `Session` path
- workspace identity is host/sample-owned through a command-line argument or editable text box
- sample storage and autosave are host/sample-owned and opt-in
- external opens flow through `HostBridge`; approvals/questions use the control's composer-contained UI by default and route to `HostBridge` only when the host explicitly opts into `RoutePendingRequestsToHostBridge`
- built-in OpenCode tool execution remains runtime-owned in v1

Unknowns:
- whether the local machine has provider credentials and runtime-sidecar access for a full manual prompt smoke
- whether the first debug host will expose enough issue detail without a later side panel for snapshots/model/runtime metadata
- whether repeated sample-host glue indicates a product seam under `src/` or only local sample-shell/demo convenience inside sample host projects

## Why This Plan Exists
The pre-host hardening pass closed the product-side gate needed before sample/reference host work starts. This plan defines the first sample/reference implementation slice so the sample code can demonstrate one integration path without becoming product authority.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-23-pre-host-integration-hardening-plan.md`
- `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md`
- current product code under `src/`
- current tests under `tests/`

## Locked Design For The Slice
- The sample host uses black-box control mode only: it supplies `RuntimeConfiguration`, optional `StorageRoot`, `PersistenceOptions`, and `HostBridge`, then calls `StartAsync()`.
- The sample does not use the preview/deferred host-provided `Session` escape hatch.
- The sample host chooses one workspace path at startup through a simple host-owned prompt or argument; the control does not discover or own workspace identity.
- The sample storage root is host-owned and sample-local, under an obvious application data or temporary sample path rather than inside product assemblies.
- Autosave is opt-in in the sample UX. The sample may expose a simple checkbox/default setting, but it must make clear that hosts own persistence policy.
- Approval and question handling stays composer-contained by default; public events may be logged or displayed as notifications, and `HostBridge` handles approvals/questions only when `RoutePendingRequestsToHostBridge` is explicitly enabled.
- External file and URL opens flow through `HostBridge.OpenExternalAsync(...)` and delegate to the operating system or host callback. The sample must not embed a browser, editor, or file viewer.
- Tool activity is visible through the built-in control surface. The sample must not introduce host tool override/control mediation or imply that v1 supports it.
- If the sample host includes dynamic panel layout, it should follow the accepted Zellij-style `swap_tiled_layout` subset: selectable layout modes over existing host-owned panels only, no startup panes, no app tabs, no command/plugin/editor execution, and tolerant diagnostics for ignored unsupported Zellij features.
- Do not add a sample orchestration project in this slice; reusable integration belongs under `src/`, and sample-shell/demo convenience stays inside sample host projects.

## Implementation Scope
- create `samples/OpenCodeAvalonia.SampleHost` as a runnable Avalonia app that embeds one `OpenCodeControl`
- do not create `samples/OpenCodeAvalonia.SampleOrchestration`; route repeated integration needs to product code under `src/` and keep any sample-only convenience local to sample host projects
- add sample projects to `OpenCodeAvalonia.sln`
- wire black-box startup from selected workspace and optional sample storage root
- implement a sample `IOpenCodeHostBridge` for external opens plus opt-in approval/question dialogs
- show status/error surfaces from the control rather than duplicating transcript or runtime state in sample-only product doctrine
- optionally add a sample-host panel layout interpreter for `swap_tiled_layout` files if the host shell grows beyond one embedded control surface; this interpreter must stay under sample code and outside the reusable control contract
- add focused sample smoke coverage once the sample project exists

## Out Of Scope
- advanced host-provided `Session` mode hardening or sample use
- host tool override/control mediation
- embedded code editor, browser, or general file viewer
- multi-session management or canonical ADE shell doctrine
- full Zellij layout support, including startup layout execution, app tabs, command panes, editor panes, plugin panes, floating layouts, embedded config, or exact terminal-cell/runtime semantics
- CI/package/release posture work deferred until after host integration
- secured remote `ServerEndpoint` UX or auth/header policy

## Acceptance Criteria
- a developer can run the sample host, choose or provide a workspace, start the built-in runtime path, submit a prompt, cancel a running turn, and see transcript/tool/status updates through `OpenCodeControl`
- approval and question prompts use composer-contained control UI by default, with sample host-bridge dialogs available only through an explicit opt-in path and without double-handling through event subscribers
- external opens use OS delegation or host callbacks and do not embed viewer surfaces
- optional sample autosave writes only under the sample-owned storage root selected by the host/sample
- sample docs and code state plainly that built-in tool execution remains runtime-owned in v1
- sample smoke tests prove the host can instantiate the control, bind host bridge policy, and exercise the non-runtime UI path deterministically
- if dynamic panel layout lands in this slice, docs/tests prove unsupported Zellij features are ignored or reported cleanly and that panel-count changes can fall back to another usable `swap_tiled_layout` mode when the selected mode does not support the current count

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`
- any focused sample smoke command added by the implementation pass

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `samples/OpenCodeAvalonia.SampleHost`, solution file | deliverable: runnable black-box sample host debug container | verification: `dotnet build OpenCodeAvalonia.sln` | blocker: none | done-when: host embeds and starts one control instance without advanced session mode
- [x] status: superseded/rejected | owner: root implementation agent | file scope: `samples/OpenCodeAvalonia.SampleOrchestration` | deliverable: no sample orchestration layer; repeated integration belongs under `src/` | verification: docs supersession review | blocker: none | done-when: the historical helper wording cannot route future creation
- [x] status: done | owner: root implementation agent | file scope: sample tests | deliverable: deterministic sample smoke coverage | verification: `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: composition, bridge binding, and configuration mapping are covered without requiring a live runtime
- [x] status: done | owner: root implementation agent | file scope: `README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, this plan | deliverable: docs reflect the landed debug-container sample host and non-authoritative boundary | verification: docs reviewed against implemented sample behavior plus build/test output | blocker: none | done-when: README run instructions, repo map, current state, and plan status match the sample exactly

## Implementation Notes
- Landed `samples/OpenCodeAvalonia.SampleHost` as an Avalonia desktop app with one embedded `OpenCodeControl`.
- The sample host exposes only debug-container chrome: workspace path, sample storage root, autosave checkbox, start/reset buttons, sample status text, and host debug log.
- Startup config uses black-box mode only by setting `RuntimeConfiguration`, optional `StorageRoot`, `PersistenceOptions`, and `HostBridge`, then calling `StartAsync()`.
- The sample host never sets `Session`; advanced host-provided session mode remains out of this sample pass.
- The sample `HostBridge` includes crude approval/question dialogs for the opt-in host-routed path and delegates external opens to the OS/default handler, with an injected callback seam used by tests.
- The sample host exposes a visible startup toggle for host-routed approval/question dialogs; it defaults off so composer-contained handling remains the normal product demonstration.
- No sample orchestration project was created in this pass.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
- Automated sample-host smoke coverage now runs in `tests/OpenCodeAvalonia.SampleHost.Tests` without provider credentials or live runtime startup, including default-off and opt-in `RoutePendingRequestsToHostBridge` mapping.
- Interactive GUI smoke was not launched in this turn because the sample host is a desktop app that stays open for operator testing.

## Manual Smoke Command
```bash
dotnet run --project samples/OpenCodeAvalonia.SampleHost/OpenCodeAvalonia.SampleHost.csproj -- --workspace "<path-to-workspace>"
```

Optional autosave smoke path:
```bash
dotnet run --project samples/OpenCodeAvalonia.SampleHost/OpenCodeAvalonia.SampleHost.csproj -- --workspace "<path-to-workspace>" --storage-root "<sample-storage-path>" --autosave true
```

## Residual Risks / Follow-ups
- Full runtime/manual prompt smoke still depends on local sidecar reachability and provider credentials.
- Approval/question dialogs are intentionally crude, default-off, and should be treated as a debug surface only.
- The sample host does not yet include snapshot import/export buttons or a richer diagnostics side panel.
- The Zellij-style layout subset remains deferred because this first debug container only needs one control plus one log panel.
- If sample hosts start accumulating repeated startup or policy glue, route product-worthy integration back into `src/`; keep sample-shell/demo convenience local to the sample host projects.
