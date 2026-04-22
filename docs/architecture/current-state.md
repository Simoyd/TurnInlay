# Current State

Last updated: 2026-04-22

This note is the shortest durable answer to "what is true right now?"

## Live Repo Truth
- The repo started empty and is now bootstrapped with docs, planning, and Codex-facing agent setup.
- The repo is now a local git repository.
- `AGENTS.md` is the canonical base file and the core starting point for agents.
- `.github/copilot-instructions.md` points Copilot/Codex back to `AGENTS.md` instead of duplicating policy.
- A custom agent catalog now exists under `.github/agents/` for the six product-planning lanes this repo cares about most.
- The main product boundary is locked as component-first: the reusable Avalonia control is the supported product, and the orchestration engine is sample code.
- The repo philosophy is now explicitly locked against building another supported ADE shell.
- ADE composition is treated as host-owned and business-specific rather than as a product contract this repo should define.
- CLI clients, individual agents, and orchestration loops are treated as black-box backends behind narrow control-facing adapters.
- Embedded editor, browser, and viewer surfaces are now explicitly outside the supported control boundary.
- The contract direction now favors host-hookup methods, callbacks, and event subscriptions so custom ADEs can wire behavior around the control later.
- The sample host direction is to delegate URL and file opens to the operating system instead of embedding those surfaces.
- The upstream strategy is now explicitly minimal-refactor and merge-friendly: prefer additive generic hooks over invasive OpenCode rewrites.
- The active plan required an upstream investigation pass, and that pass is now complete.
- A forked upstream research repo is attached locally as `upstream/opencode`, pointing at `Simoyd/opencode` and tracking upstream `anomalyco/opencode`.
- The upstream investigation found that OpenCode already exposes strong reusable seams through its server, SSE event bus, and generated JS SDK, while the app and desktop packages are whole-shell surfaces rather than embeddable components.
- The investigation also found rich existing UI capabilities upstream for model selection, variants, markdown, thinking, compaction, theme tokens, and shell-level file or link opens.
- Transcript virtualization does not appear to be a first-class upstream message-list abstraction yet, so the Avalonia control should own its own performance strategy on top of upstream message and event data.
- Any new upstream CLI or runtime seams should stay platform-neutral so future non-Avalonia controls could reuse them.
- No solution, packages, or source code exist yet.
- The first implementation authority lives in `plans/2026-04-22-opencode-avalonia-control-first-plan.md`.

## Reference Repo Baseline
This bootstrap was synthesized from tracked repo-owned markdown in three sibling repositories:

- `DayTrading`: `316` tracked Markdown files, used as the primary authority for root `AGENTS.md`, current-state docs, plan discipline, and dispatch-prompt standards
- `Burn Window`: `20` tracked Markdown files, used for fresh-start reading order and explicit current-state/architecture/test wayfinding patterns
- `PnL-Drive`: `24` tracked Markdown files, used for Avalonia-oriented agent docs and `.github/agents/*.agent.md` setup patterns

The transfer target was repo-operating discipline and documentation structure, not domain logic from those repos.

## Locked Product Direction
- Build one reusable Avalonia control first.
- Keep host-facing inputs and outputs explicit and small, even if the control grows richer built-in capabilities.
- Treat the control as a black-box component that can sit inside another app's panel, tab, or workspace.
- Do not treat this repo as the place to build a supported ADE shell.
- Leave workflow composition, shell shape, and business-specific process to host apps.
- Include rich control capabilities such as model selection, markdown, thinking, compaction rendering, and performance-conscious transcript handling, but keep them optional and host-overridable.
- Keep the orchestration engine intentionally minimal and sample-like.
- Keep product assemblies under `src/` and sample assemblies under `samples/`.

## Immediate Next Steps
1. turn the completed upstream investigation into a concrete generic adapter strategy
2. create `OpenCodeAvalonia.sln`
3. add `OpenCodeAvalonia.Core` and `OpenCodeAvalonia.Controls`
4. land the minimum session, message, event, capability, and host-bridge contracts
5. build the first `OpenCodeControl` vertical slice with transcript, composer, status, and cancellation
6. add richer optional control surfaces, then the smallest sample orchestration loop and sample host

## Validation State
- Docs and planning bootstrap complete
- Upstream research complete across six xhigh subagent lanes plus direct local verification against `upstream/opencode`
- No code build or test lanes exist yet

## Reading Order For A Fresh Agent
1. `AGENTS.md`
2. this file
3. `docs/architecture/product-boundary.md`
4. `docs/architecture/repo-map.md`
5. `docs/reference/control-contract.md`
6. `docs/architecture/upstream-opencode-investigation.md`
7. the active dated plan under `plans/`
