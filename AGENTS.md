# AGENTS.md

## Mission
This repository exists to build a custom fork of OpenCode whose primary product is an embeddable Avalonia control that exposes the core OpenCode experience as a reusable black-box component for host apps.

The intended downstream use case is other developers building their own ADEs around that control.

This repo is not trying to ship another supported ADE shell. OpenCode upstream is already building its own ADE, and ADE workflow shape is intentionally left to downstream hosts.

The secondary artifact is a lightweight sample orchestration engine that demonstrates one baseline integration pattern. It is sample code, not the main product boundary.

## Current Repo Truth
- This repo is currently bootstrapped with docs, planning, and agent setup first.
- No solution or product implementation code is landed yet.
- A forked upstream OpenCode research repo is now attached locally under `upstream/opencode`.
- Step 1 upstream research is complete and captured in `docs/architecture/upstream-opencode-investigation.md`.
- DayTrading is the primary authority for repo-operating patterns and planning discipline.
- Burn Window and PnL-Drive were used as secondary references for agent catalogs, repo wayfinding, and Avalonia-oriented doc organization.
- The durable product boundary is captured in `docs/architecture/product-boundary.md`.
- The current implementation starting point is `plans/2026-04-22-opencode-avalonia-control-first-plan.md`.

## Fundamental Guardrails
1. Docs must stay current on every substantive response.
   If scope, boundaries, architecture, contracts, workflow, or validation expectations change, update repo docs in the same turn.

2. Every agent must have the full current `AGENTS.md` before substantive work.
   After resume, compaction, or context loss, reload this file first.

3. Keep all durable writes inside this repository workspace unless the user explicitly authorizes otherwise.

4. Preserve the control-first product boundary.
   The reusable Avalonia control is the product. Sample orchestration, demo hosts, and convenience tooling must not silently become the real architecture authority.

5. Keep host-facing contracts small and stable.
   Hide raw OpenCode runtime details behind normalized control-facing and host-facing interfaces.

6. Keep product code and sample code separate.
   Product code belongs under `src/`. Sample and teaching code belongs under `samples/`.

7. Avoid stray top-level notes.
   Durable docs belong under `docs/` and plans belong under `plans/`.

## Fresh Agent Start Here
Read these in order when getting oriented:

1. `AGENTS.md`
2. `docs/architecture/current-state.md`
3. `docs/architecture/product-boundary.md`
4. `docs/architecture/repo-map.md`
5. `docs/reference/control-contract.md`
6. `docs/architecture/upstream-opencode-investigation.md`
7. the latest relevant file under `plans/`

## Product Boundary
Treat these as locked until a durable decision record changes them:

- Primary artifact: a reusable Avalonia control that can be embedded in another app.
- This repo does not ship a supported ADE.
- Secondary artifact: a sample orchestration engine that demonstrates one baseline ADE loop.
- Host apps own ADE composition, workspace identity, persistence policy, approvals policy, surrounding shell UI, and business-specific workflow.
- Host apps also own integrated code editors, browsers, file viewers, and other surrounding tool surfaces.
- The control owns presentation, interaction, transcript rendering, status, and operator affordances for one active session.
- CLI clients, individual agents, and orchestration internals should stay behind black-box adapters whenever possible.
- The sample orchestration engine must stay small, replaceable, and obviously non-authoritative.

See `docs/architecture/product-boundary.md` and `docs/reference/control-contract.md`.

## Repo Philosophy
- Treat the reusable control as the supported component boundary for downstream ADE builders.
- Treat ADE shape as subjective and business-specific rather than as a product contract this repo should freeze.
- Treat CLI clients, individual agents, and orchestration implementations as black-box runtime concerns behind narrow session or host adapters.
- Prefer an upstream-friendly fork strategy: keep OpenCode changes as additive and minimal so future upstream updates stay mergeable.
- Avoid broad refactors to upstream OpenCode code unless a narrow additive seam cannot solve the problem.
- If OpenCode CLI/runtime hooks are needed, make them generic and platform-neutral rather than Avalonia-specific so other UI platforms could reuse them later.
- Before designing new seams, investigate whether OpenCode's beta ADE client or a related upstream branch already exposes suitable hooks.
- Prefer narrow integration APIs such as methods, callbacks, and event subscriptions over heavyweight shell abstractions.
- Support rich control capabilities inside the component when useful, but keep them optional and host-overridable rather than mandatory shell doctrine.
- Do not turn the supported product boundary into an embedded editor, browser, or file-viewer shell.
- Think of the sample orchestration layer as reference glue, closer to a batch file or build script than a canonical IDE framework.
- Reject changes that turn the sample host or sample engine into the de facto product.

## Subagent Defaults
- When the user explicitly asks for subagents in this repo, default to `gpt-5.4`.
- Use `xhigh` reasoning for product planning, architecture, contract design, bug diagnosis, and other work where weak planning would create false boundaries or expensive rewrites.
- Use `high` reasoning for normal implementation work unless the task is clearly trivial.
- If the tooling exposes explicit controls, set the model and reasoning level deliberately instead of relying on inheritance.
- Prefer `2` to `3` agents for normal parallel work.
- Use up to `6` total agents only for clearly separated, bounded tracks.
- Keep the root/integration agent responsible for synthesis, durable docs, and final boundary decisions.

## Canonical Repo Layout
If starting from the current empty baseline, use this structure.

```text
.
├─ AGENTS.md
├─ README.md
├─ .github/
│  ├─ copilot-instructions.md
│  └─ agents/
├─ docs/
│  ├─ architecture/
│  ├─ decisions/
│  ├─ playbooks/
│  └─ reference/
├─ plans/
├─ src/
│  ├─ OpenCodeAvalonia.Core/
│  └─ OpenCodeAvalonia.Controls/
├─ samples/
│  ├─ OpenCodeAvalonia.SampleOrchestration/
│  └─ OpenCodeAvalonia.SampleHost/
└─ tests/
   ├─ OpenCodeAvalonia.Core.Tests/
   ├─ OpenCodeAvalonia.Controls.Tests/
   └─ OpenCodeAvalonia.SampleOrchestration.Tests/
```

## Planning Default
Before any multi-file task or any task that changes product boundaries:

1. inspect current repo truth
2. create or update a dated plan in `plans/YYYY-MM-DD-<slug>.md`
3. list assumptions and unknowns
4. implement or investigate
5. update durable docs in the same turn

When more than one workspace or agent is active, keep a flat checklist in the active dated plan with:

- status
- owner
- file scope
- deliverable
- verification
- blocker
- done-when

Do not leave important multi-agent state only in chat.

## Dispatch Prompt Standard
Sub-agent prompts are procedural scaffolding, not new product authority.

Every real dispatch should:

1. tell the assignee to read `AGENTS.md` first
2. point the assignee to the current repo authority docs for that area
3. tell the assignee to derive implementation and validation details from current repo state
4. assign one owned work unit with a clear boundary
5. require end-to-end completion inside that boundary, including docs and validation
6. leave blockers and residual risk explicit if the unit cannot close fully

See `docs/playbooks/agent-dispatch-prompt-standard.md`.

## Avalonia Implementation Rules
- The main UI artifact should start as one embeddable `UserControl`.
- Move to a custom control only if templating or styling needs justify the extra complexity.
- Keep Avalonia-specific code at the control layer. If upstream OpenCode code needs new seams, keep those seams generic enough for future non-Avalonia controls.
- The control must not assume a top-level `Window`, navigation shell, DI container, or global app service graph.
- The control should expose a narrow host-facing session adapter plus simple display options.
- The control should also expose small host-hookup APIs such as methods, callbacks, commands, or event subscriptions for custom ADE wiring.
- The control should include rich secondary capabilities such as model or variant selection, markdown rendering, thinking display, compaction display, diagnostics, and message actions when the session exposes those capabilities.
- Those built-ins must be disableable and replaceable so hosts can move parts of the experience outside the control if they want.
- The control should own local presentation state such as draft input, selection, focus, scroll state, and visual status.
- The host should own workspace identity, persistence location, shell layout, auth, secrets, and cross-session management.
- Do not embed code editors, browsers, or general file viewers into the supported control boundary.
- Transcript rendering must stay high-performance: prefer virtualization, bounded caches, and compaction-aware rendering so long sessions do not blow up memory.
- Prefer styled properties, resource keys, and template hooks over host-side template forks for routine theming.
- First slice should support one control instance bound to one active session with one active run.

## Sample Orchestration Rules
- Keep sample orchestration under `samples/`.
- The sample engine should teach one readable run loop, not become a framework.
- Treat the sample engine as illustrative glue code, not as the supported downstream integration model.
- The sample host should open URLs, files, and editor targets through the operating system or host callbacks rather than embedding those surfaces.
- Approvals and tool execution boundaries should be host-mediated by default.
- Do not let the sample force invasive upstream runtime changes if a narrower adapter or hook will do.
- If sample convenience conflicts with the reusable control boundary, the control boundary wins.
- Do not let sample-only types leak into product assemblies.

## Validation Expectations
Once code exists, the standard validation path should be:

```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

Add stronger targeted validation when it becomes available, especially for:

- core contract invariants
- control state transitions
- streaming and cancellation behavior
- approval and tool-mediation behavior
- sample host smoke flow

If validation is blocked, document the exact blocker honestly in the final response and relevant docs.

## Update Guidance
- Update `docs/architecture/current-state.md` when live repo truth changes.
- Update `docs/architecture/product-boundary.md` when product-vs-sample boundaries change.
- Update `docs/reference/control-contract.md` when public control inputs, outputs, or lifecycle rules change.
- Update `docs/architecture/repo-map.md` when paths or project layout change.
- Add a decision note under `docs/decisions/` when a change should become durable repo policy.
