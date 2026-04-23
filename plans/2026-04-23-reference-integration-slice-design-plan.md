# 2026-04-23 Reference Integration Slice Design Plan

## Status
Ready For Implementation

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
- Approval and question handling flow through `HostBridge`; public events may be logged or displayed as notifications, but the bridge is the handler when present.
- External file and URL opens flow through `HostBridge.OpenExternalAsync(...)` and delegate to the operating system or host callback. The sample must not embed a browser, editor, or file viewer.
- Tool activity is visible through the built-in control surface. The sample must not introduce host tool override/control mediation or imply that v1 supports it.
- If the sample host includes dynamic panel layout, it should follow the accepted Zellij-style `swap_tiled_layout` subset: selectable layout modes over existing host-owned panels only, no startup panes, no app tabs, no command/plugin/editor execution, and tolerant diagnostics for ignored unsupported Zellij features.
- The sample orchestration project, if used in this slice, stays thin starter glue and does not wrap the product runtime into a second authoritative run-loop abstraction.

## Implementation Scope
- create `samples/OpenCodeAvalonia.SampleHost` as a runnable Avalonia app that embeds one `OpenCodeControl`
- create `samples/OpenCodeAvalonia.SampleOrchestration` only if a small shared sample helper materially reduces host code repetition
- add sample projects to `OpenCodeAvalonia.sln`
- wire black-box startup from selected workspace and optional sample storage root
- implement a sample `IOpenCodeHostBridge` for approvals, questions, and external opens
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
- approval and question prompts are handled through the sample host bridge without double-handling through event subscribers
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
- [ ] status: pending | owner: sample implementation agent | file scope: `samples/OpenCodeAvalonia.SampleHost`, solution file | deliverable: runnable black-box sample host | verification: build plus sample host smoke | blocker: none | done-when: host embeds and starts one control instance without advanced session mode
- [ ] status: pending | owner: sample implementation agent | file scope: `samples/OpenCodeAvalonia.SampleOrchestration` if needed | deliverable: tiny optional starter helper only | verification: build/test | blocker: none | done-when: helper remains removable and non-authoritative
- [ ] status: pending | owner: sample implementation agent | file scope: sample tests/docs | deliverable: sample smoke coverage and docs sync | verification: `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: acceptance criteria and boundary notes are durable
