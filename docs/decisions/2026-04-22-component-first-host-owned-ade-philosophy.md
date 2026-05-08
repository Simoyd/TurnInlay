# 2026-04-22 Component-First Host-Owned ADE Philosophy

## Status
Accepted

## Supersession Note
The control remains the anchor artifact, but the current public/product positioning is the broader control-first ADE framework foundation: reusable control plus reusable runtime/contracts, with `DebugHost` as the one-control debug/proof starter artifact and `ZellijSampleHost` as the richer host-owned sample shell. Current product boundary authority is `docs/architecture/product-boundary.md` and `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md`.

Supersession note, 2026-05-02: initial references to a sample orchestration engine are superseded. `SampleOrchestration` is rejected by `docs/decisions/2026-05-02-sample-orchestration-rejected.md`.

Supersession note, 2026-05-08: Decision rows below that say a sample orchestration engine exists are historical only. Current starter paths are `samples/OpenCodeAvalonia.DebugHost` and `samples/OpenCodeAvalonia.ZellijSampleHost`; reusable integration belongs under `src/` rather than a sample orchestration layer.

## Context
The repo was already locked around a control-first boundary, but the philosophy needed to be stated more explicitly:

- OpenCode upstream is already building its own ADE
- this repo should not compete by building another supported ADE shell
- ADE workflow is subjective and usually coupled to one company's or team's internal process
- the reusable value here is the session or operator component that other hosts can embed

## Decision
1. The supported product from this repo is one reusable Avalonia control plus its narrow contracts.
2. This repo does not ship a supported ADE shell.
3. Host apps own ADE composition, workflow shape, shell UI, and business-specific process.
4. CLI clients, individual agents, and orchestration implementations are black-box backends behind session or host adapters.
5. The sample orchestration engine and sample host exist only to teach one baseline integration pattern.
6. The sample layer should be treated as reference glue, closer to a batch file or build script than a reusable framework.
7. Embedded editors, browsers, and viewers are outside the supported control boundary.
8. The supported integration surface should stay small and evented so hosts can subscribe to signals and drive inputs around the control.
9. When URLs or files need to open, the sample host should delegate to the operating system instead of embedding those surfaces.
10. The fork strategy should preserve upstream mergeability by keeping most OpenCode code intact and favoring small additive seams over broad refactors.
11. Any new upstream CLI or runtime hooks should be generic and UI-platform-neutral so future non-Avalonia controls could reuse them.
12. Before creating new hooks, the implementation path should inspect OpenCode's beta ADE client and any relevant branch for seams that already exist.

## Consequences
- Do not add product APIs that assume a canonical pane model, explorer model, project system, or company workflow.
- Do not let sample host or sample orchestration types leak into product assemblies.
- Do not make embedded code editing, web browsing, or general file viewing a requirement for the component to be useful.
- Keep open-target behavior and other external actions as host-handled requests rather than built-in viewer panes.
- Prefer wrappers, adapters, events, and small hook points over moving or rewriting large parts of upstream OpenCode code.
- Keep Avalonia-specific code out of any upstream-generic seam that might later support another UI platform.
- Treat upstream-hook investigation as a required first step rather than assuming new seams are needed.
- Evaluate future features by whether they strengthen the reusable component boundary for downstream ADE builders.
- If a future change would make the sample more authoritative than the component, it should be rejected or require a new decision record.
