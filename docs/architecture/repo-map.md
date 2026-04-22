# Repo Map

This note is the short wayfinding guide for the current repository layout and planned source map.

## Top-Level Layout

| Area | Purpose |
| --- | --- |
| `AGENTS.md` | Canonical repo instructions and the core starting point for agents |
| `README.md` | Front-door overview |
| `.github/copilot-instructions.md` | Thin pointer back to `AGENTS.md` |
| `.github/agents/` | Custom planning agents for common Codex workflows in this repo |
| `docs/architecture/` | Live repo truth, product boundaries, and repo wayfinding |
| `docs/decisions/` | Durable policy and boundary decisions |
| `docs/playbooks/` | Codex workflow, dispatch, and operating playbooks |
| `docs/reference/` | Contract-level reference docs |
| `plans/` | Dated execution plans for nontrivial work |
| `src/` | Future product code |
| `samples/` | Future sample code |
| `tests/` | Future automated verification |
| `upstream/opencode/` | Forked upstream OpenCode research sub-repo used for seam inspection and merge-friendly planning |

## Planned Project Map

| Path | Planned role |
| --- | --- |
| `src/OpenCodeAvalonia.Core` | Durable contracts, message models, session interfaces, status vocabulary |
| `src/OpenCodeAvalonia.Controls` | Reusable Avalonia control and related UI models |
| `samples/OpenCodeAvalonia.SampleOrchestration` | Baseline sample run loop and host mediation logic |
| `samples/OpenCodeAvalonia.SampleHost` | Runnable host embedding example |
| `tests/OpenCodeAvalonia.Core.Tests` | Contract and model tests |
| `tests/OpenCodeAvalonia.Controls.Tests` | Control behavior and state-transition tests |
| `tests/OpenCodeAvalonia.SampleOrchestration.Tests` | Sample orchestration smoke coverage |

## Current Docs Map

| Path | Purpose |
| --- | --- |
| `docs/architecture/current-state.md` | Live repo truth and immediate next steps |
| `docs/architecture/product-boundary.md` | Product-vs-sample boundary |
| `docs/architecture/upstream-opencode-investigation.md` | Concrete upstream seam, branch, and UI-surface findings from step 1 research |
| `docs/architecture/repo-map.md` | This file |
| `docs/reference/control-contract.md` | Planned control inputs, outputs, lifecycle, and ownership split |
| `docs/playbooks/agent-dispatch-prompt-standard.md` | Standard for Codex and sub-agent prompts |
| `docs/playbooks/codex-workflow.md` | Repo workflow guidance for Codex in the current bootstrap stage |
| `docs/decisions/2026-04-22-repo-bootstrap-and-control-first-boundary.md` | Decision record for the current repo baseline |
| `docs/decisions/2026-04-22-rich-control-capabilities-and-host-overrides.md` | Decision record for rich built-ins, optional toggles, and host overrides |
| `docs/decisions/2026-04-22-upstream-minimal-refactor-fork-strategy.md` | Decision record for merge-friendly upstream integration strategy |
| `plans/2026-04-22-opencode-avalonia-control-first-plan.md` | First structured product plan |

## Custom Agent Catalog

| Agent file | Focus |
| --- | --- |
| `.github/agents/control-surface-planner.agent.md` | Embeddable control boundary and public surface |
| `.github/agents/session-lifecycle-planner.agent.md` | Session ownership, startup, shutdown, and resumability |
| `.github/agents/contract-boundary-planner.agent.md` | Host-control-runtime contract boundaries |
| `.github/agents/sample-orchestration-planner.agent.md` | Minimal sample orchestration loop |
| `.github/agents/ux-operator-reviewer.agent.md` | Operator UX, approvals, diagnostics, accessibility, theming |
| `.github/agents/delivery-packaging-planner.agent.md` | Repo structure, milestones, packaging, validation |

## Fresh Reading Order
1. `AGENTS.md`
2. `docs/architecture/current-state.md`
3. `docs/architecture/product-boundary.md`
4. this repo map
5. `docs/reference/control-contract.md`
6. `docs/architecture/upstream-opencode-investigation.md`
7. the latest relevant dated plan under `plans/`
