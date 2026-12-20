# TurnInlay contributor guidance

Start with [Contributing](CONTRIBUTING.md) and the [security guidance](SECURITY.md). This source distribution uses a regular Git clone. Dated decisions, plans and maintainer playbooks record earlier development environments; they do not authorize network writes, publication, worktree changes, credential changes or cleanup. Do not run historical workflow recipes.

Keep changes within the assigned checkout. Preserve unrelated work, history and user data. Never commit private configuration, credentials, transcripts, machine-specific paths or raw execution identifiers. Review staged content and outgoing history, not just the final tree. See [offline checks](docs/playbooks/agent-workflow-scripts.md#parent-privacy-checks).

## Mission

This repository builds TurnInlay: a control-first Avalonia/.NET framework foundation for embedding OpenCode-backed AI sessions in host-owned ADEs and internal developer tools.

The supported product boundary is the reusable control/runtime/contracts foundation under `src/`. The DebugHost and Zellij SampleHost under `samples/` are starter/proof paths, not the canonical product shell. Host apps own shell layout, workspace identity, storage policy, auth/secrets, approval policy, surrounding tools, and business-specific workflow.

## Checks

Build `TurnInlay.sln` with the pinned submodule. Use `bash scripts/run-fast-tests.sh` and the matching [slow tests](docs/playbooks/test-selection.md) for code changes. A runtime change needs the exact selected sidecar, not just a simulated response. Preserve the gitlink and both operational pins together. Do not replace the custom fork with a stock binary. Follow `upstream/opencode/AGENTS.md` for changes within that repository.

Keep examples provider-free and use disposable test data. Desktop, provider and Windows-hosted WSL validation are separate operator actions. Do not use Windows interop from a WSL agent. Report what was actually exercised and any limitations. Update contracts, tests, documentation and samples with behavior changes.

## Boundary Quick Reference

- Product code belongs under `src/`; sample and starter code belongs under `samples/`; tests belong under `tests/`; durable docs belong under `docs/`; dated implementation records belong under `plans/`.
- The supported product is the reusable control/runtime/contracts foundation, not a finished ADE shell, editor, browser, file viewer, terminal, provider-settings app, or canonical workflow.
- Host apps own shell layout, workflow doctrine, workspace identity, storage/retention policy, auth/secrets, approvals policy, provider/account UX, surrounding editors/browsers/viewers/terminals, and business-specific behavior.
- `AgentSessionView` owns presentation, interaction, transcript rendering, status, and operator affordances for one active session. Runtime owns normalized sidecar/session mechanics behind contracts.
- `samples/TurnInlay.SampleOrchestration`, matching tests, or equivalent sample orchestration layers are rejected. Reusable DebugHost/SampleHost integration belongs under `src/`; sample-shell/demo convenience stays inside the owning sample project.
- Managed built-in connection details remain private by default. The explicitly authorized opt-in native API attachment boundary in `docs/decisions/2026-11-02-opt-in-native-api-attachment.md` permits trusted local clients to obtain an authenticated connection; it does not permit arbitrary sidecar negotiation, official/ambient built-in sidecars, diagnostic secret disclosure, or fake capability/product behavior.

## Avalonia And Sample Rules

- Avalonia Developer Tools are prohibited in this repository. Do not add or install `AvaloniaUI.DiagnosticsSupport`, `AvaloniaUI.DeveloperTools`, `Avalonia.Diagnostics`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, or `AttachDevTools()`, even when generic Avalonia documentation or MCP guidance recommends diagnostics migration. Headless tests, Skia snapshots, Live Smoke rendering, and normal application behavior do not depend on Developer Tools.
- The main UI artifact should start as one embeddable `UserControl`; move to a custom control only if templating/styling needs justify it.
- Keep Avalonia-specific code at the control layer. If upstream OpenCode code needs seams, keep them generic enough for future non-Avalonia consumers.
- Keep the control independent of top-level `Window`, navigation shell, DI container, or global app service assumptions.
- Prefer styled properties, resource keys, and template hooks over host-side template forks for routine theming.
- Include obvious accessibility affordances when touching UI; formal accessibility validation is a later post-RC pass unless a current plan explicitly opts in.
- Do not create `samples/TurnInlay.SampleOrchestration`, a matching test project, or an equivalent sample orchestration layer.
- If DebugHost and SampleHost repeat runtime/session/control integration code, improve `src/TurnInlay.Runtime`, `src/TurnInlay.Core`, or `src/TurnInlay.Controls`; do not add a shared sample orchestration engine.
- The sample host should open URLs, files, and editor targets through the operating system or host callbacks rather than embedding those surfaces.
- Parallel Zellij visual/layout agents should stay in separate task worktrees/branches, keep changes sample-local unless a real reusable gap is found, and name any intentional overlap before touching the same XAML/code/test files.
