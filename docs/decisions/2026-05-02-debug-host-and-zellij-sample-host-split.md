# Debug Host And Zellij Sample Host Split

Date: 2026-05-02

Status: Accepted

## Decision
OpenCodeAvalonia will keep a separate debug host for the single-control development and proof loop, and the richer public sample host direction is the Zellij-parity host shell.

The split is:

- Debug host: one embedded `OpenCodeControl`, boring startup/reset/smoke behavior, diagnostics, current-RID dev-sidecar proof, and minimal host-owned wiring around the control.
- Sample host: a richer replaceable sample shell that demonstrates host-owned composition around the reusable control, with Zellij-style layout parity as the promoted sample-layout direction.
- Sample orchestration: not a current project and not required by this decision; it remains an optional future helper only if repeated sample-shell/demo glue justifies a tiny replaceable state-machine library after product-worthy integration code has moved under `src/`.

The currently landed `samples/OpenCodeAvalonia.SampleHost` still contains the single-control debug/proof implementation until a later implementation plan performs the physical split or rename. Agents must not infer from this decision that the split has already been implemented in project layout.

## Boundaries
- The debug host remains the default place for one-control smoke testing, debug diagnostics, and dev-sidecar workflow proof.
- The Zellij-parity sample host may demonstrate layout, pane composition, and host-owned shell behavior, but it must not become the product architecture authority.
- Zellij parity is limited to sample-host shell/layout behavior unless a later plan explicitly expands scope. It does not move editor, browser, terminal, workflow, command execution, provider configuration, or tool-control ownership into the reusable control.
- Product code under `src/` remains the supported control/runtime/contracts foundation. Reusable runtime startup or adapter behavior belongs under `src/OpenCodeAvalonia.Runtime`, not in sample-only code.
- `samples/OpenCodeAvalonia.SampleOrchestration` must not be created from historical canonical-layout plans. Create it only after a current plan identifies repeated sample-shell/demo glue that should be factored into a small, replaceable helper after product-worthy integration code has been moved under `src/`.

## Rationale
The existing one-control sample is valuable as a deterministic debug and smoke path. A richer Zellij-style sample has a different purpose: showing downstream hosts how shell composition can surround the reusable control without making that shell part of the product boundary.

Keeping these roles separate prevents the debug loop from becoming noisy and prevents the richer sample from being mistaken for the supported ADE product.

## Consequences
- Current docs and plans should route single-control smoke/debug behavior to the future debug host role, even while the physical project is still `samples/OpenCodeAvalonia.SampleHost`.
- Current docs and plans should route Zellij layout work to the future sample-host role, not to the reusable control.
- A later implementation plan is needed to choose project names, migration order, tests, README updates, and whether existing `SampleHost` is renamed or copied before the Zellij sample is built.
- Release and package claims are unchanged: sample hosts remain non-packable samples, and first RC remains single/current-RID for sidecar support.
