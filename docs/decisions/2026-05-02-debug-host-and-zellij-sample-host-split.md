# Debug Host And Zellij Sample Host Split

Date: 2026-05-02

Status: Accepted

## Decision
OpenCodeAvalonia will keep a separate debug host for the single-control development and proof loop, and the richer public sample host direction is the Zellij-parity host shell.

The split is:

- Debug host: one embedded `OpenCodeControl`, boring startup/reset/smoke behavior, diagnostics, current-RID dev-sidecar proof, and minimal host-owned wiring around the control.
- Sample host: a richer replaceable sample shell that demonstrates host-owned composition around the reusable control, with Zellij-style layout parity as the promoted sample-layout direction.
- Sample orchestration: rejected. The split does not require or permit a `SampleOrchestration` project, layer, or shared orchestration engine.

Implementation update, 2026-05-03: the physical rename for the one-control debug/proof implementation has landed at `samples/OpenCodeAvalonia.DebugHost` with tests under `tests/OpenCodeAvalonia.DebugHost.Tests`. Agents must not recreate `samples/OpenCodeAvalonia.SampleHost` as part of the richer sample-host work.

RC prioritization update, 2026-05-03: the richer Zellij-parity sample host is promoted into pre-RC sample/starter scope. This does not change the product boundary: the sample remains host-owned shell/layout behavior and must not become reusable-control architecture authority.

Implementation update, 2026-05-05: the early richer sample host now lives at `samples/OpenCodeAvalonia.ZellijSampleHost` with tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`. It demonstrates host-owned tabs, panes, Zellij-style swap layout parsing/cycling, workspace path/override shell state, pane chrome, explicit `OpenCodeControl` start/reset around the built-in runtime path, Debug current-RID dev-sidecar ensure/copy behavior matching DebugHost, close-time shutdown of started or pending panes through a sample-local `OpenCodeControl.ShutdownAsync` delegate seam, and async operation button state across shell re-render, but it does not claim provider/account, recovery, pane off/archive, host tool mediation, embedded editor/browser/viewer/terminal, or final WU11 live-validation behavior.

Stage A dynamic pane update, 2026-05-07: the Zellij sample host now includes sample-owned `+ Pane` add and hold-to-close visible pane removal for layout testing. Visible removal is deliberate UI removal of a sample shell pane; started idle panes first attempt graceful `OpenCodeControl` shutdown and remain visible if shutdown fails. This update does not implement or claim runtime archive, delete, retention cleanup, force-kill, pane-off persistence, recovered/orphan session truth, or product `OpenCodeControl` contract changes.

Future archive/retention routing, 2026-05-07: Stage B may add host/sample-owned archived pane/session metadata and reopen UX after sample shell state requirements are explicit, still without runtime deletion. Stage C may add real runtime archive/delete/retention only after normalized runtime APIs, catalog archived-state fields, sidecar proof, safety policy, and snapshot/recovery truth are implemented. Automatic destructive deletion stays disabled unless explicitly enabled; if enabled in a future retention policy, it should keep the most recent `100` archived root sessions or all archived root sessions from the last `30 days`, whichever keeps more, and delete only archived inactive candidates outside both rules.

Sample tabs update, 2026-05-03: ordinary host-owned sample tabs are also pre-RC sample-host scope. They are not Zellij `tab` semantics, do not belong to `OpenCodeControl`, and do not define runtime workspace identity. Cross-workspace one-process sidecar sharing is promoted separately as pre-RC runtime scope by `plans/2026-05-03-rc-prioritization-plan.md`.

## Boundaries
- The debug host remains the default place for one-control smoke testing, debug diagnostics, and dev-sidecar workflow proof.
- The Zellij-parity sample host may demonstrate layout, pane composition, and host-owned shell behavior, but it must not become the product architecture authority.
- Dynamic pane add/remove in the Zellij sample host is sample-owned layout testing behavior, not runtime archive/delete behavior and not a product contract.
- The sample host may demonstrate ordinary host-owned tabs around one or more control/panel compositions. Runtime workspace remains the OpenCode working directory plus launch/provenance context, not the host tab identity.
- Zellij parity is limited to sample-host shell/layout behavior unless a later plan explicitly expands scope. It does not move editor, browser, terminal, workflow, command execution, provider configuration, or tool-control ownership into the reusable control.
- Product code under `src/` remains the supported control/runtime/contracts foundation. Reusable runtime startup or adapter behavior belongs under `src/OpenCodeAvalonia.Runtime`, not in sample-only code.
- `samples/OpenCodeAvalonia.SampleOrchestration` must not be created from historical canonical-layout plans or future sample-host work. Reusable integration belongs under `src/`; sample-shell convenience stays in the relevant sample host project.

## Rationale
The existing one-control sample is valuable as a deterministic debug and smoke path. A richer Zellij-style sample has a different purpose: showing downstream hosts how shell composition can surround the reusable control without making that shell part of the product boundary.

Keeping these roles separate prevents the debug loop from becoming noisy and prevents the richer sample from being mistaken for the supported ADE product.

## Consequences
- Current docs and plans should route single-control smoke/debug behavior to `samples/OpenCodeAvalonia.DebugHost`.
- Current docs and plans should route Zellij layout work to the future sample-host role, not to the reusable control.
- Later post-parity SampleHost reproof is still needed before claiming tool/action, provider/account, snapshot/recovery, composer/fork, pane off/archive/delete/retention, or final live-validation behavior.
- Release and package claims are unchanged: sample hosts remain non-packable samples, and first RC remains single/current-RID for sidecar support.
