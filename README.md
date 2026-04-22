# OpenCodeAvalonia

OpenCodeAvalonia is a custom fork direction for OpenCode centered on one reusable product artifact: an embeddable Avalonia control that exposes the core OpenCode experience as a self-contained black-box component for host apps.

The goal is to let other developers build their own ADEs without first adopting a whole OpenCode desktop shell.

This repo is not trying to ship another supported ADE. OpenCode upstream is already building its own ADE, while this repo focuses on the reusable component that other teams can integrate into their own workflow-specific shells.

## Current Posture
- This repo is currently bootstrapped with docs, planning, and agent setup first.
- The main product boundary is the reusable Avalonia control.
- A lightweight orchestration engine is planned only as sample code to teach host integration.
- ADE shape, shell composition, and business workflow remain host-owned concerns.
- Embedded editors, browsers, and viewers are not part of the supported control boundary.
- The contract should expose small hookup APIs so custom ADEs can subscribe to signals and drive inputs later.
- The intended fork strategy is minimal-refactor and upstream-friendly so OpenCode updates remain easier to merge.
- Any hooks added near the CLI or runtime should stay generic enough for future non-Avalonia controls.
- Rich control features are in scope, including model or variant controls, markdown, thinking, compaction rendering, and high-performance transcript handling, but those built-ins must remain optional and host-overridable.
- Upstream research is attached locally under `upstream/opencode` and summarized in `docs/architecture/upstream-opencode-investigation.md`.
- No source projects are landed yet.

## Product Split
- `src/OpenCodeAvalonia.Core`: durable contracts and normalized models
- `src/OpenCodeAvalonia.Controls`: reusable Avalonia control and related UI-facing types
- `samples/OpenCodeAvalonia.SampleOrchestration`: sample orchestration engine
- `samples/OpenCodeAvalonia.SampleHost`: runnable reference host app

## Repo Docs
- `AGENTS.md`: canonical repo instructions and the core starting point for agents
- `docs/architecture/current-state.md`: live repo truth and immediate next steps
- `docs/architecture/product-boundary.md`: locked product-vs-sample boundary
- `docs/architecture/upstream-opencode-investigation.md`: concrete upstream seam and branch findings from step 1 research
- `docs/architecture/repo-map.md`: wayfinding for the planned repo structure
- `docs/reference/control-contract.md`: planned control inputs, outputs, and lifecycle contract
- `plans/2026-04-22-opencode-avalonia-control-first-plan.md`: first structured product plan synthesized from six planning lanes

## Reference Baseline
This bootstrap was derived from the repo-owned markdown in:

- `DayTrading` as the primary authority for planning and operating-doc discipline
- `Burn Window` for current-state and fresh-start patterns
- `PnL-Drive` for Avalonia-oriented agent docs and custom agent catalog examples

## Next Build Sequence
1. turn the completed upstream research into the concrete generic seam choice
2. create the solution and core projects
3. define the minimal session, message, event, capability, and host-bridge contracts in `OpenCodeAvalonia.Core`
4. land the first embeddable `OpenCodeControl` slice in `OpenCodeAvalonia.Controls`
5. add rich-but-optional control surfaces such as model selection, markdown, thinking, compaction, virtualization, and style hooks
6. add the smallest sample orchestration loop under `samples/`
7. wire a sample host that embeds the control without extra shell assumptions

## Notes
- The control is the product.
- The sample orchestration engine is intentionally secondary.
- The sample is reference glue, not the supported integration model.
- The host app owns the ADE.
- URL and file-open behavior should be delegated to the host or operating system, not embedded into the control.
- Upstream OpenCode code should stay as intact as practical; prefer small additive seams over broad refactors.
- Rich built-ins are allowed inside the control, but they must be optional, styleable, and host-overridable.
- If a future change makes the sample engine more important than the control boundary, that change should be rejected or explicitly documented in a decision record first.
