# Zellij Visual And Layout Polish Routing Plan

Date: 2026-05-17

## Scope

Record the current handoff state before a set of parallel minor agents works on Zellij SampleHost visuals and layout behavior.

User context: after running both `run-windows.cmd` and `debug-windows.cmd`, the launch/smoke path looked good-ish, but the Zellij sample still felt visually unfinished and some layout behavior was not working as intended.

This plan clarifies that the early Zellij shell proof is complete, while final Zellij parity is not. The current near-term lane is bounded sample-host polish, not a broad product/runtime parity pass.

## Current Allowed Parallel Work

- Visual polish inside `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests.
- Minor sample-local Zellij layout corrections: pane chrome, split sizing, layout cycling/selection, overflow display, operation-button state, workspace/path labeling, status wording, and affordance clarity.
- Obvious accessibility names/focus fixes adjacent to touched Zellij UI.
- Documentation or README clarification when a visible sample behavior changes.

## Not Current Scope For These Minor Parallel Agents

- Pane archive/reopen, destructive retention, runtime delete, runtime kill, or recovered/orphan session truth.
- Snapshot/recovery truth, SampleHost shell-state persistence, or orphan-session restoration.
- Provider/account UI, credential handling, OAuth/account claims, or provider policy.
- Host tool mediation or embedded editor/browser/viewer/terminal surfaces.
- Final WU7/WU10 tool/action/composer/fork parity claims.
- Final WU11 Windows/current-RID validation or RC packaging evidence.
- `samples/OpenCodeAvalonia.SampleOrchestration`, shared sample engines, or moving shell layout into product assemblies.

## Parallel Agent Guidance

- Each write-capable agent must use its own task worktree/branch from `origin/dev` and commit its own scoped work.
- Prefer disjoint file ownership. If two tasks must touch the same Zellij XAML/code/test file, say so up front and keep the patch narrow.
- Keep sample-host behavior under `samples/OpenCodeAvalonia.ZellijSampleHost`; move only genuinely reusable runtime/control fixes under `src/`.
- Do not hide runtime/control failures behind sample-only sidecar pools, fake catalog/provider/session rows, or fallback runtime managers.
- Use `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` for headless shell/layout proof and run broader build/fast tests when changing shared code or project wiring.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Capture user launcher/manual-smoke context | Complete | User reported both `.cmd` launchers smoke-tested and looked good-ish. |
| Clarify current Zellij status for new agents | Complete | Updated `AGENTS.md`, `docs/README.md`, `docs/architecture/current-state.md`, `plans/README.md`, and RC prioritization wording. |
| Preserve final parity boundaries | Complete | This plan and routing docs keep final archive/recovery/provider/composer/fork/tool/WU11 work with owning later units. |
| Validate docs-only update | Complete | Validation evidence below records whitespace, conflict-marker, scoped wording, status, and diff/stat review. |
| Commit task branch | Complete | This task-branch commit records the docs-only routing update; final response reports the commit hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact Zellij visual/layout issue list | Parallel agents may otherwise overlap or polish different rough edges | User/operator issue list or separate agent prompts naming the specific visual/layout defect | The current request asks for orientation docs, not a visual redesign spec | Record bounded categories and require each parallel agent to own a narrow visible defect | User plans to dispatch parallel agents | Open, non-blocking | Each implementation prompt should name the specific visual/layout target and file/surface if known. |
| Final Zellij parity proof | Avoid claiming polished sample visuals as archive/recovery/provider/fork/tool/WU11 completion | Later WU7/WU10, WU9, WU8, post-parity SampleHost reproof, and WU11 validation | This docs task does not implement those units | Explicitly defer those claims | Accepted by current conversation | Deferred | Keep exclusions attached to sample polish handoffs. |

## Validation Plan

- `git diff --check`
- Anchored conflict-marker scan over edited Markdown
- Scoped stale/claim wording review for Zellij final-parity claims
- Product tests: not applicable unless product code, build/test files, runtime behavior, or sidecar expectations change.

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over Markdown returned no conflict marker files.
- Reviewed: scoped stale/claim wording scan for accidental final-Zellij, archive/reopen, WU11, or provider/account completion claims found only deferred/owning-unit wording in the RC prioritization plan.
- Reviewed: `git status --short` and `git diff --stat` showed docs/plans/AGENTS routing updates plus this new plan only.
- Product build/tests: not applicable; this docs-only update changed no product code, public contracts, build/test files, runtime behavior, sidecar expectations, or CI workflow.
