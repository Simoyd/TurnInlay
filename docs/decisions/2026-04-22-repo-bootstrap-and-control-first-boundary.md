# 2026-04-22 Repo Bootstrap And Control-First Boundary

## Status
Accepted

## Supersession Note
This remains the bootstrap decision for the repo layout and initial control-first boundary. Current product positioning is now the control-first ADE framework foundation in `docs/architecture/product-boundary.md` and `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md`; current workflow mechanics are governed by `AGENTS.md` and later worktree/branch decision records. DayTrading, BurnWindow, and PnL-Drive are historical source inspirations only; `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md` records that OpenCodeAvalonia is the current authority. The initially proposed `.github/agents/` catalog has been removed; `.github/copilot-instructions.md` remains as the only GitHub-hosted agent instruction pointer.

Supersession note, 2026-05-02: initial references to sample orchestration are superseded. `SampleOrchestration` is rejected by `docs/decisions/2026-05-02-sample-orchestration-rejected.md`.

Supersession note, 2026-05-08: Decision rows below that place sample orchestration second or describe a sample orchestration layer are historical only. Current starter paths are the one-control DebugHost and the Zellij sample host; common runtime/session/control integration belongs under `src/`.

Supersession note, updated 2026-11-01: the broad nontrivial-plan rule in Decision 11 and the former category-based triggers are superseded by `AGENTS.md` and the current correction in `docs/decisions/2026-07-12-proportional-workflow-coordination-and-purpose-routing.md`. Ordinary authorized implementation uses a lightweight acceptance checklist; formal planning and evidence ownership follow those current authorities. The original decision below remains historical context, not a new-plan prerequisite.

## Context
The repository started empty but the product direction was already clear:

- build a custom fork of OpenCode
- make an embeddable Avalonia control the primary reusable artifact
- keep any orchestration engine baseline and sample-like
- set the repo up for Codex-friendly planning and implementation

To avoid inventing a doc structure from scratch, the repo bootstrap reviewed the tracked repo-owned Markdown in three sibling repositories:

- `DayTrading` as the strongest source inspiration for planning discipline, root `AGENTS.md`, current-state docs, repo maps, and dispatch standards
- `Burn Window` for fresh-start reading order and durable current-state plus architecture wayfinding
- `PnL-Drive` for Avalonia-oriented agent docs and catalog patterns

## Decision
1. Use a root `AGENTS.md` as the canonical instruction surface and core starting point for agents.
2. Keep `.github/copilot-instructions.md` as a thin pointer back to `AGENTS.md` instead of duplicating repo policy.
3. Use a DayTrading-style `docs/` layout with `architecture`, `decisions`, `playbooks`, and `reference` as the durable doc categories.
4. Lock the product boundary as control-first: reusable Avalonia control first, sample orchestration second.
5. Lock the repo philosophy against shipping a supported ADE shell from this repo.
6. Treat ADE workflow, shell shape, and business-specific process as host-owned concerns.
7. Treat CLI clients, individual agents, and orchestration implementations as black-box backends behind narrow adapters.
8. Treat the sample orchestration layer as illustrative glue rather than a reusable framework.
9. Keep future product code under `src/`, sample code under `samples/`, and verification under `tests/`.
10. Keep repo-specific agent operating policy centralized in `AGENTS.md`; no `.github/agents/` catalog is currently maintained.
11. Use dated plans under `plans/` for nontrivial work and keep multi-agent coordination durable there.

## Consequences
- Future agents have one clear reading order and one authority stack.
- The repo is ready for Codex planning and implementation work before source code lands.
- The reusable control boundary is harder to accidentally erode with sample-host or sample-engine convenience.
- Future work should reject product APIs that assume one canonical ADE shell or one business workflow.
- Sample host and sample orchestration code should stay easy to replace and must not become the supported downstream integration doctrine.
- When code scaffolding begins, it should follow the paths and boundaries already documented here rather than inventing a second repo shape.
