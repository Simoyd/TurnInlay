# Decision Index

Use [current state](../architecture/current-state.md) for the selected version and [Contributing](../../CONTRIBUTING.md) for setup. Dated records can name older products, APIs, branches and private maintainer procedures. They do not grant permissions or define a workflow for this checkout.

## Current Product And Runtime Decisions

| Area | Current decision |
| --- | --- |
| Selected OpenCode 2.5.1 | [TurnInlay cutover](../reference/turninlay-cutover.md) and [original upgrade, activation and proof](2026-12-13-native-251.md): asynchronous children, conditional compaction and private V2 continuity. |
| Control-first framework boundary | `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md` and `docs/decisions/2026-04-22-component-first-host-owned-ade-philosophy.md` |
| Native V2 and legacy clean break | `docs/decisions/2026-11-01-native-v2-clean-break.md`: native 2.2.5 replaces V1-only protocol restrictions; no V1 compatibility or legacy-session migration; product behavior and safety boundaries remain required |
| TUI / SampleHost phase one | `docs/decisions/2026-11-05-tui-parity-phase-one.md`: D1–D9 notice/file/draft/action/Stop/project-approval behavior, authorized private override reset and home classification; QA remains incomplete |
| Black-box control modes and stable resume | `docs/decisions/2026-04-22-black-box-control-modes-runtime-packaging-and-stable-resume.md` |
| Rich control capabilities and host overrides | `docs/decisions/2026-04-22-rich-control-capabilities-and-host-overrides.md` |
| Upstream minimal-refactor fork strategy | `docs/decisions/2026-04-22-upstream-minimal-refactor-fork-strategy.md` |
| Upstream OpenCode workspace policy | `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` |
| Custom sidecar identity and immutable launch | `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md`, narrowing `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md` and `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md` |
| Sidecar startup and connection security | `docs/decisions/2026-05-04-sidecar-startup-connection-security.md` |
| Opt-in local native API attachment | `docs/decisions/2026-11-02-opt-in-native-api-attachment.md`: generic authenticated connection scopes, profile ownership and explicit foreground lifetimes; no AuthSwitcher policy or global service |
| Native compaction continuation and retention | `docs/decisions/2026-11-03-native-compaction-controls.md`: independent pause and summary-only controls in OpenCode, durable queued-result preservation and unfinished child handoffs |
| Background activity and parent interaction | `docs/decisions/2026-11-03-background-activity.md`: native live-job authority, exact foreground/background routing, compact queued results and lossless demand-read shell output |
| Private-owner native restart recovery | `docs/decisions/2026-11-04-native-restart-recovery.md`: reuse native recovery after exclusive profile ownership, preserve native outcomes and reconcile All Active panes |
| Managed sidecar process containment | `docs/decisions/2026-05-28-managed-sidecar-process-containment.md` |
| Shared app/process sidecar topology | `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md` |
| Desktop parity seam posture | `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md` |
| One-step dev sidecar workflow | `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md` |
| Upstream runtime artifact intake gate | `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`, narrowed to immutable exact-dev consumption by `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md` |
| First-RC current-RID sidecar scope | `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md` |
| Upstream submodule local completion and task-branch publication | `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` |
| Accessibility validation timing | `docs/decisions/2026-04-28-accessibility-post-rc-validation-policy.md` |
| Debug host and Zellij sample host split | `docs/decisions/2026-05-02-debug-host-and-zellij-sample-host-split.md` |
| Sample common code product boundary | `docs/decisions/2026-05-02-sample-common-code-product-boundary.md` |
| Sample orchestration rejected | `docs/decisions/2026-05-02-sample-orchestration-rejected.md` |
| Sample host Zellij subset | `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md`, promoted by the debug-host/sample-host split and RC prioritization plan as pre-RC richer sample-host layout scope |
