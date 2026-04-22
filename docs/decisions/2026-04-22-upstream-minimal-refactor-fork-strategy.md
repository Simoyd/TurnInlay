# 2026-04-22 Upstream Minimal-Refactor Fork Strategy

## Status
Accepted

## Context
This repo is intended to add a reusable user-control product to OpenCode while still being able to absorb upstream updates over time.

That means the fork strategy matters as much as the UI contract:

- most OpenCode code should remain as intact as practical
- Avalonia-specific concerns should not spread through upstream CLI or runtime code
- new seams may already exist in the beta ADE client or a related upstream branch
- future consumers may want controls for other UI platforms, not just Avalonia

## Decision
1. Prefer additive and minimal changes to upstream OpenCode code.
2. Avoid broad refactors, renames, or architectural rewrites unless a narrow seam cannot solve the problem.
3. If new hooks are needed near the CLI or runtime, design them as generic session, event, or request seams rather than Avalonia-specific APIs.
4. Keep platform-specific UI code in the control layer, not in upstream-generic runtime layers.
5. Before inventing new seams, inspect upstream mainline, the beta ADE client path, and any relevant branch for reusable hooks.
6. If an upstream hook is good enough, consume it instead of replacing it with a fork-local abstraction.

## Consequences
- The first real implementation pass should begin with an upstream investigation step.
- New generic seams should be named and shaped as reusable runtime contracts, not as Avalonia integration glue.
- Future non-Avalonia controls should be able to benefit from the same upstream-generic hooks if they exist.
- If a desired UI behavior would require invasive upstream churn, the default answer should be to look for a thinner adapter path first.
