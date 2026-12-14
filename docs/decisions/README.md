# Decision Index

This index routes agents to current durable decisions. Decision records are historical evidence plus policy; when later decisions narrow earlier ones, use the current route below and preserve older records as context.

## Current Process Decisions

| Area | Current decision |
| --- | --- |
| Parent secrets, privacy and history separation | `docs/decisions/2026-12-13-parent-privacy.md`: staged checks, outgoing-history checks and operator publication boundaries |
| Worktree and branch authority | Current WSL repo parameters in `AGENTS.md` plus reusable procedure in the `worktree-flow` skill; durable policy record in `docs/decisions/2026-04-23-worktree-branch-authority.md`, narrowed by the preflight-first workflow and `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` |
| Agent integration and remote-mutation boundary | `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`: parent and permanent-upstream local `dev_local` integration, offline task initialization, normal read/fetch/Bash/web/LSP capability, and no agent Internet mutation |
| Same-prompt worker consolidation | `docs/decisions/2026-11-15-worker-worktree-consolidation.md`: useful parallel writes remain isolated; their coordinator integrates and removes terminal worker branches/worktrees before handoff through retained-task containment, without waiting for `dev_local` |
| Historical remote `dev` and operator publication/root sync | `docs/decisions/2026-04-23-remote-dev-and-root-fast-forward.md` plus the operator-owned PowerShell routes; not ordinary agent authority |
| No out-of-repo writes | `docs/decisions/2026-04-27-no-out-of-repo-writes.md` |
| Completion integrity | `docs/decisions/2026-04-27-agent-completion-integrity-gate.md`, implemented by `AGENTS.md` |
| Manual blocker and bypass ledger | `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` |
| Manual QA acceptance checkpoints | `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md` |
| Avalonia Developer Tools | Prohibited by `docs/decisions/2026-07-17-no-avalonia-devtools.md`; supersedes the temporary DEBUG-only support decision and restores the repository-wide exclusion |
| Agent workflow preflight and helper scripts | `docs/decisions/2026-05-08-preflight-first-agent-workflow.md`, narrowing `docs/decisions/2026-04-28-agent-workflow-scripts.md` |
| Cleanup readiness scale and exact generated owners | `docs/decisions/2026-11-04-cleanup-readiness-finishing.md`: complete checked NUL inventories, in-process ownership, exact Astro/build leaves and guarded empty-metadata/generated-observability SQLite owners |
| Proportional review/planning and purpose-based agent routing | `docs/decisions/2026-07-12-proportional-workflow-coordination-and-purpose-routing.md` |
| Windows task-worktree cleanup | `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` as Windows-only historical/platform cleanup guidance, not the WSL default workflow |
| Upstream submodule local completion and deferred publication process | Current local-authority extension in `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`; manual publication context in `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` |
| Baseline agent policy history | `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md`, narrowed by the proportional-workflow decision |
| Philosophy and workflow hardening history | `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md`, narrowed by the proportional-workflow decision |
| Future-consideration promotion gate | `docs/decisions/2026-05-02-future-consideration-promotion-gate.md` |

## Current Product And Runtime Decisions

| Area | Current decision |
| --- | --- |
| Selected OpenCode 2.5.1 | [Native upgrade, activation and proof](2026-12-13-native-251.md): asynchronous children, conditional compaction and private V2 continuity. |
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

## Boundary Decision Route

| Question | Read |
| --- | --- |
| What is the supported product boundary? | `docs/architecture/product-boundary.md`, `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md`, and `docs/decisions/2026-04-22-component-first-host-owned-ade-philosophy.md` |
| Does code belong under `src/`, `samples/`, tests, docs, or plans? | `docs/architecture/repo-map.md` placement table plus `docs/architecture/product-boundary.md` |
| Is sample orchestration allowed? | No; use `docs/decisions/2026-05-02-sample-orchestration-rejected.md` and `docs/decisions/2026-05-02-sample-common-code-product-boundary.md` |
| Which starter host owns a behavior? | `docs/decisions/2026-05-02-debug-host-and-zellij-sample-host-split.md` and current sample-host plans routed by `plans/README.md` |
| Is a Desktop/TUI feature product scope or host shell scope? | `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md` and `docs/reference/desktop-parity-seams.md` |
| Does an upstream source edit need Internet publication before parent implementation/build/test/local closeout? | No. Complete the upstream-plus-parent unit, then use the permanent local upstream authority for authorized closeout. Runtime-consuming proof still follows the artifact intake gate; later human publication is upstream first and parent second. |

## Agent Rules

- Treat `AGENTS.md` as the current operational procedure when it overlaps a process decision.
- Treat `docs/architecture/current-state.md` as current implementation truth when it overlaps older implementation assumptions.
- Treat `plans/README.md` as the dated-plan hazard index before reading old plans.
- Do not infer that an older decision's silence on ledgers, worktrees, sidecars, or completion integrity relaxes current policy.
- Do not infer that future-looking, deferred, research-only, historical, or transient conversational items are current obligations unless the user explicitly promotes them under `docs/playbooks/future-consideration-promotion-gate.md`.
