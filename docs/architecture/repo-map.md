# Repo Map

This note is the short wayfinding guide for the current repository layout and current source map.

## Top-Level Layout

| Area | Purpose |
| --- | --- |
| `OpenCodeAvalonia.sln` | Root solution for the first-wave product and test projects |
| `AGENTS.md` | Canonical repo instructions and the core starting point for agents |
| `LICENSE` | Root MIT license for the repo |
| `NOTICE` | Upstream OpenCode attribution and non-affiliation note |
| `README.md` | Front-door overview |
| `.github/copilot-instructions.md` | Thin pointer back to `AGENTS.md` |
| `.github/agents/` | Custom planning agents for common Codex workflows in this repo |
| `docs/architecture/` | Live repo truth, product boundaries, and repo wayfinding |
| `docs/decisions/` | Durable policy and boundary decisions |
| `docs/playbooks/` | Codex workflow, dispatch, and operating playbooks |
| `docs/reference/` | Contract-level reference docs |
| `plans/` | Dated execution plans for nontrivial work |
| `scripts/` | Small repo-local helper scripts, including measured test execution and the sample-host dev sidecar ensure script |
| `src/` | Product code |
| `samples/` | Reference starter code and runnable smoke/debug samples |
| `tests/` | Automated verification |
| `upstream/opencode/` | Forked upstream OpenCode submodule used for seam inspection and merge-friendly additive runtime integration seams; current fork branch includes visible-history append, staged-context, compaction recall, replay metadata, filtered event seams, and the route-backed `GET /session/{sessionID}/turns` source used by the current-RID `1.14.24-avalonia.dev` sidecar proof |

## Current Project Map

| Path | Current role |
| --- | --- |
| `src/OpenCodeAvalonia.Core` | Durable contracts, message models, flags-based session change notifications, session interfaces, status vocabulary, composer/action/navigation/visible-context/compaction recall/work-boundary contracts, compaction-collapse facts, share-state action options, and contextual external-open requests |
| `src/OpenCodeAvalonia.Controls` | Reusable Avalonia `UserControl`, view models, UI-thread-safe control-facing events, reset/start/shutdown lifecycle guards, debug-build-only shutdown timing logs, host-bridge precedence, composer power-user UI, compact-default spacing resources, footer diagnostics flyout/action surfaces, lazy active-session reporting, child-session navigation requests, compaction recall UI, deterministic work-boundary and compaction-summary projection, dense transcript tool rows, compact generated-context disclosure rows for large visible context, direct transcript block visibility bindings, runtime action affordances, share confirmation/copy UX, contextual external-open requests, and black-box path surfaces |
| `src/OpenCodeAvalonia.Runtime` | Reusable OpenCode-backed adapter, custom-sidecar-only runtime resolution with RID-aware app-local/override seams, custom version/provenance checks, no official sidecar fallback, and first-RC proof limited to the selected current-RID sidecar; dev-only repo-local custom fork source launch with no ambient `PATH` executable fallback; HTTP plus SSE transport; lazy new-conversation active-session creation; autosave restore/retention mechanics; accumulated refresh change sets; command failure recovery; active-run polling fallback; existing-session attach; generated prompt message IDs; no-reply message-route visible-context append; normalized parent/finish/summary/synthetic metadata; route-backed authoritative work boundaries and compaction-collapse facts from `GET /session/{sessionID}/turns`; child-session/action routes; share-state reuse; optional staged-context and compaction-recall route seams that fail closed when unsupported; staged-context status clear/reset tracking; and explicit runtime-action route mapping |
| `samples/OpenCodeAvalonia.SampleOrchestration` | Reserved/deferred path for a possible tiny baseline starter helper; not landed because the barebones host does not need it yet |
| `samples/OpenCodeAvalonia.SampleHost` | Runnable Avalonia debug-container host that embeds one `OpenCodeControl`, auto-starts the black-box runtime/control path on window open, keeps pending top configuration editable until the Restart reset/apply/start boundary, runs the control's deterministic shutdown path on window close, logs host events and external-open context, delegates external opens through a sample `HostBridge`, exposes a default-off toggle for opt-in approval/question bridge routing, has an explicitly named visible-context helper that appends generated ASCII context as visible conversation/history without editing the composer or starting an assistant run, and hooks its Debug build to ensure the current-RID repo-recorded fork sidecar is cached and app-local before the sample launches |
| `tests/OpenCodeAvalonia.Core.Tests` | Contract and model tests for the locked first-wave core surface |
| `tests/OpenCodeAvalonia.Controls.Tests` | Headless control behavior tests for the baseline and thin rich surfaces |
| `tests/OpenCodeAvalonia.Runtime.Tests` | Runtime smoke coverage for custom sidecar identity, official-sidecar rejection, fail-closed missing-artifact behavior, persistence restore/retention, create, stream, cancel, fake-server visible-context append, authoritative turn-boundary route mapping/fail-closed/recovery behavior, live custom-sidecar `/turns` proof, live custom-sidecar visible-context provider-capture proof, staged-context status/clear behavior, and optional local-override staged-context route/provider-request proof when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` points at a custom artifact |
| `tests/OpenCodeAvalonia.SampleHost.Tests` | Deterministic sample-host composition, configuration, visible context append/unsupported-runtime behavior, autosave-policy, external-open delegation/context, host-owned navigation proof, and argument parsing smoke tests |
| `tests/OpenCodeAvalonia.SampleOrchestration.Tests` | Reserved path for future sample orchestration smoke coverage; not landed yet |

## Current Docs Map

| Path | Purpose |
| --- | --- |
| `docs/architecture/current-state.md` | Live repo truth and immediate next steps |
| `docs/architecture/cold-start-discovery-feature-considerations.md` | Future-looking feature considerations surfaced by cold-start market/discoverability research |
| `docs/architecture/power-user-control-feature-ideas.md` | Future-looking power-user control feature ideas outside the selected follow-up plan |
| `docs/architecture/adapter-strategy-decision-surface.md` | Decision breakdown for the first OpenCode-backed session adapter |
| `docs/architecture/adapter-strategy-log.md` | Running log of user answers and resulting adapter decisions |
| `docs/architecture/product-boundary.md` | Product-vs-sample boundary |
| `docs/architecture/upstream-opencode-investigation.md` | Concrete upstream seam, branch, and UI-surface findings from step 1 research |
| `docs/architecture/repo-map.md` | This file |
| `docs/README.md` | Human-facing docs index, current authority routes, docs-shape guidance, and first-RC guardrails |
| `docs/reference/control-contract.md` | Planned control inputs, outputs, lifecycle, and ownership split |
| `docs/reference/accessibility-acceptance.md` | Current accessibility acceptance criteria, automated coverage targets, and manual assistive-technology checklist |
| `docs/reference/compatibility-versioning.md` | Current pre-release API, snapshot, sidecar, package, and optional-interface compatibility posture |
| `docs/reference/release-readiness.md` | Current package metadata, CI, sidecar provenance, pack-smoke, and release-readiness stance |
| `docs/reference/website-content-and-seo-handoff.md` | Durable website content, SEO, and AI-readable knowledge-transfer brief for a future frontend implementation |
| `docs/playbooks/agent-dispatch-prompt-standard.md` | Standard for Codex and sub-agent prompts |
| `docs/playbooks/codex-workflow.md` | Repo workflow guidance for Codex in the current bootstrap stage |
| `docs/playbooks/test-selection.md` | Gated test-selection workflow for the measured slow tests, including fast-suite, failed-test rerun, risk-targeted slow-test commands, measured timing snapshots, and timeout-budget guidance |
| `docs/decisions/2026-04-22-repo-bootstrap-and-control-first-boundary.md` | Decision record for the current repo baseline |
| `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md` | Decision record for the control-first ADE framework foundation positioning update |
| `docs/decisions/2026-04-22-black-box-control-modes-runtime-packaging-and-stable-resume.md` | Decision record for integration modes, runtime packaging boundary, and restore posture |
| `docs/decisions/2026-04-22-rich-control-capabilities-and-host-overrides.md` | Decision record for rich built-ins, optional toggles, and host overrides |
| `docs/decisions/2026-04-22-upstream-minimal-refactor-fork-strategy.md` | Decision record for merge-friendly upstream integration strategy |
| `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md` | Decision record for the sample host's tolerant, tabless Zellij `swap_tiled_layout` subset over existing panels |
| `docs/decisions/2026-04-23-remote-dev-and-root-fast-forward.md` | Decision record for remote `dev` authority, task-branch local commits, and root fast-forward synchronization |
| `docs/decisions/2026-04-23-worktree-branch-authority.md` | Decision record for task-worktree branch authority, merge-to-`origin/dev`, protected-root submodule gitlink sync, cleanup, and bare `push it` semantics |
| `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` | Decision record for two-workspace upstream OpenCode updates and required parent repo gitlink commits |
| `docs/decisions/2026-04-27-agent-completion-integrity-gate.md` | Decision record requiring requested-scope completion audits before clean final reporting |
| `docs/decisions/2026-04-27-no-out-of-repo-writes.md` | Decision record removing the user-permission override for out-of-repo writes and requiring blocker plus outside-agent handoff prompts instead |
| `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md` | Decision record requiring source-dependent runtime work to prove or capability-gate the runnable sidecar artifact |
| `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md` | Decision record locking the intended `dotnet run --project samples/OpenCodeAvalonia.SampleHost` dev loop with smart fork-sidecar build/cache and loud tool-failure behavior |
| `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md` | Decision record making the custom fork sidecar the only supported built-in sidecar path and rejecting official OpenCode fallback binaries |
| `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` | Decision record and playbook for publishing task-scoped `upstream/opencode` branches to `Simoyd/opencode` so parent gitlinks are fetchable, including anti-stall rules and failure-reporting requirements |
| `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md` | Decision record locking first RC to single/current-RID sidecar support while preserving RID-aware seams for later packaging |
| `docs/playbooks/docs-maintenance.md` | Docs-as-code cleanup guide, supersession rules, and canonical first-RC sidecar wording |
| `plans/2026-04-22-public-positioning-readme-and-license-plan.md` | Focused execution plan for public positioning, README alignment, and MIT licensing |
| `plans/README.md` | Current plan authority index and historical-plan guidance |
| `plans/2026-04-28-upstream-submodule-process-lock-plan.md` | Execution record for locking the upstream submodule publication workflow into AGENTS, current-state, and decision docs |
| `plans/2026-04-27-agent-completion-integrity-lock-plan.md` | Implementation record for locking incomplete work as an incomplete/problem state rather than clean completion |
| `plans/2026-04-27-external-write-boundary-lock-plan.md` | Execution record for closing the external sidecar cache cleanup and hardening the no-out-of-repo-write boundary |
| `plans/2026-04-23-cold-start-market-discovery-and-readme-optimization-plan.md` | Focused execution plan for cold-start search/discoverability research and README optimization |
| `plans/2026-04-23-website-content-and-seo-knowledge-transfer-plan.md` | Focused execution plan for website content/SEO strategy and frontend knowledge transfer |
| `plans/2026-04-24-readme-why-avalonia-positioning-plan.md` | Focused execution record for the README Why Avalonia positioning addition |
| `plans/2026-04-22-first-five-implementation-lock-plan.md` | Separate execution-lock plan for the first five implementation steps |
| `plans/2026-04-22-contract-and-lifecycle-hardening-lock-plan.md` | Focused execution-lock plan for remaining-work piece 1 |
| `plans/2026-04-22-runtime-streaming-correctness-lock-plan.md` | Focused execution-lock plan for remaining-work piece 2 |
| `plans/2026-04-22-stable-resume-snapshot-and-persistence-lock-plan.md` | Focused execution-lock plan for remaining-work piece 3 |
| `plans/2026-04-22-runtime-product-closure-lock-plan.md` | Completed execution-lock plan for Runtime Product Closure |
| `plans/2026-04-22-control-transcript-performance-baseline-lock-plan.md` | Focused execution-lock plan for the current forward control performance work piece |
| `plans/2026-04-23-explicit-markdown-and-rendering-polish-lock-plan.md` | Focused execution-lock plan for the current forward markdown/rendering work piece |
| `plans/2026-04-23-pre-reference-integration-closure-plan.md` | Completed focused execution plan for the documented product-side closure work before reference integration starts |
| `plans/2026-04-23-pre-reference-integration-full-review.md` | Completed six-lane readiness review before reference integration |
| `plans/2026-04-23-host-integration-readiness-review.md` | Completed six-lane host-integration readiness review before sample/reference implementation |
| `plans/2026-04-23-pre-host-integration-hardening-plan.md` | Completed focused hardening plan closed before sample/reference host work starts |
| `plans/2026-04-23-reference-integration-slice-design-plan.md` | Barebones sample-host debug-container execution record |
| `plans/2026-04-24-reference-integration-epic-closure-plan.md` | Final Reference Integration Slice closure execution record |
| `plans/2026-04-23-sample-default-workspace-and-model-selector-plan.md` | Sample default-workspace and upstream-consistent connected-provider model selector execution record |
| `plans/2026-04-24-opencode-1-14-24-runtime-bump-plan.md` | OpenCode `1.14.24` sidecar pin and local upstream checkout execution record |
| `plans/2026-04-23-opencode-1-14-22-runtime-bump-plan.md` | Historical OpenCode `1.14.22` sidecar pin and local upstream checkout execution record |
| `plans/2026-04-23-composer-attachments-and-enter-submit-plan.md` | Composer paste-attachment and Enter-submit execution record |
| `plans/2026-04-23-control-release-ui-refresh-plan.md` | Release-oriented dark `OpenCodeControl` UI refresh execution record |
| `plans/2026-04-23-transcript-autofollow-and-toolbar-cleanup-plan.md` | Transcript bottom-follow and top-toolbar cleanup execution record |
| `plans/2026-04-24-transcript-bottom-lock-plan.md` | Robust transcript bottom-lock behavior execution record |
| `plans/2026-04-23-compact-active-tool-chips-plan.md` | Compact active-only toolbar tool chips and transcript role-label colors execution record |
| `plans/2026-04-23-collapsible-tool-usage-details-plan.md` | Collapsible transcript tool usage details execution record |
| `plans/2026-04-24-code-block-bottom-clipping-fix-plan.md` | Transcript code-block bottom clipping fix execution record |
| `plans/2026-04-24-transcript-textblock-clipping-fix-plan.md` | Transcript markdown/code `TextBlock` clipping fix execution record |
| `plans/2026-04-24-tool-transcript-rendering-fix-plan.md` | Tool-only transcript display-role and live tool-detail rendering fix execution record |
| `plans/2026-04-24-tool-expander-flicker-fix-plan.md` | Tool detail expander flicker/state persistence fix execution record |
| `plans/2026-04-24-transcript-expander-scroll-stability-plan.md` | Transcript reasoning/tool detail expander scroll stability execution record |
| `plans/2026-04-24-streaming-flicker-fix-plan.md` | Streaming assistant text flicker fix execution record |
| `plans/2026-04-23-composer-controls-and-context-size-plan.md` | Composer-contained selector/action controls and context-size text execution record |
| `plans/2026-04-24-header-title-sync-plan.md` | Upstream session-title/header synchronization execution record |
| `plans/2026-04-24-power-user-composer-ui-plan.md` | Power-user composer UI implementation record for agent selection, `/` commands, `@` mentions, and `!` shell commands |
| `plans/2026-04-25-power-user-control-roadmap-plan.md` | Completed first power-user control roadmap and implementation record after composer parity landed |
| `plans/2026-04-25-cli-ui-parity-nuance-review-plan.md` | Durable six-track review of CLI/TUI UI and use-case parity nuances for the reusable control/sample host, including next candidate parity backlog |
| `plans/2026-04-25-cli-ui-residual-parity-implementation-plan.md` | Implementation-ready plan for residual simple/medium CLI UI parity work not already owned by lazy lifecycle or upstream-seam plans |
| `plans/2026-04-25-inline-run-indicator-plan.md` | Inline assistant/tool run indicator placement execution record |
| `plans/2026-04-25-selected-power-user-follow-up-plan.md` | Current replan for selected but not yet implemented power-user control work after the first roadmap landed |
| `plans/2026-04-25-unified-power-user-parity-completion-plan.md` | Integrated execution record that de-duplicates and orders the confirmed-gap closure, residual CLI UI parity, selected power-user follow-up, and transcript message-group layout work |
| `plans/2026-04-25-unified-parity-gap-remediation-plan.md` | Post-implementation six-lane gap audit and completed remediation record for verified misses in the unified parity pass, including transcript rail/bracket visual correction |
| `plans/2026-04-25-current-slow-test-optimization-plan.md` | One-time current-suite slow-test timing analysis and optimization record for the tests over `1s` in the 2026-04-25 snapshot |
| `plans/2026-04-26-tight-transcript-tools-and-density-plan.md` | Implementation record for dense transcript guardrails, tool-detail row/bubble redesign, deterministic live non-compaction work-span collapse, backend-aligned compact compaction separator rows, and whole-control density exploration |
| `plans/2026-04-26-verticality-design-lock-plan.md` | Follow-up planning lock for default compact verticality decisions, declined density modes/hover footers/responsive modes, accepted spacing tokenization, and scoped message-footer icon direction |
| `plans/2026-04-26-remaining-verticality-closure-plan.md` | Active closure plan for verified remaining verticality/minimization gaps after the verticality lock and working/compaction original-message UI restoration |
| `plans/2026-04-26-control-scrollbar-polish-plan.md` | Focused execution record for non-overlapping professional transcript and code-block scrollbar behavior inside the reusable control |
| `plans/2026-04-26-transcript-collapse-output-regression-plan.md` | Regression plan for restoring later assistant output visibility and suppressing empty `Working` rows when no transcript content is actually collapsed |
| `plans/2026-04-26-compaction-collapse-summary-ui-plan.md` | Implementation record for deterministic compaction-bearing collapse, expandable `Working` rows, expandable `Compacted - <summary preview>` rows, safe replay-metadata fallback, and snapshot preservation |
| `plans/2026-04-26-working-block-original-detail-plan.md` | Implementation record for preserving original hidden transcript messages and nested tool details inside expanded deterministic `Working` rows |
| `plans/2026-04-26-test-timeout-and-timing-plan.md` | Implementation record for measured test timings, wide timeout-budget guidance, and the measured `dotnet test` wrapper |
| `plans/2026-04-26-new-slash-command-plan.md` | Focused execution plan for the control-local `/new` slash command and fresh black-box session restart behavior |
| `plans/2026-04-26-sample-host-auto-start-restart-plan.md` | Focused execution record for sample-host auto-start, editable pending top configuration, and Restart as the reset/apply/start boundary |
| `plans/2026-04-26-deterministic-control-shutdown-plan.md` | Focused execution record for terminal control shutdown, debug-only shutdown timing logs, and sample-host close hookup |
| `plans/2026-04-26-startup-loading-flicker-fix-plan.md` | Focused execution record for removing the final off/power flash from the successful startup overlay handoff |
| `plans/2026-04-23-merge-dev-worktree-cleanup-policy-plan.md` | Merge-to-`origin/dev` root-sync and task-worktree cleanup policy execution record |
| `plans/2026-04-27-root-submodule-sync-policy-plan.md` | Root-sync policy correction requiring initialized submodules to be updated to recorded gitlinks after protected-root fast-forward |
| `plans/2026-04-24-push-it-workflow-clarification-plan.md` | Bare `push it` means merge-to-`origin/dev`, not task-branch push, workflow clarification record |
| `plans/2026-04-24-upstream-opencode-update-workspace-policy-plan.md` | Upstream OpenCode update workspace and parent-commit policy execution record |
| `plans/2026-04-27-context-byte-injection-real-implementation-plan.md` | Historical execution record for the provider-only staged-context interpretation of the context-button requirement, including the ported upstream staged-context seam, local route-containing sidecar artifact proof, and provider-once validation; superseded for the sample path by visible context history |
| `plans/2026-04-27-staged-context-sidecar-completion-plan.md` | Superseded sidecar-artifact completion plan for the provider-only staged-context interpretation of the context button |
| `plans/2026-04-27-visible-context-history-remediation-plan.md` | Historical correction record for replacing hidden/provider-only staging with visible normal conversation/history context injection through the no-reply message route; current validation must use the custom sidecar path |
| `plans/2026-04-27-upstream-seam-consolidation-plan.md` | Execution record for the pushed upstream OpenCode integration seams and parent visible-context contract/runtime/sample update |
| `plans/2026-04-27-fork-sidecar-artifact-provenance-plan.md` | Execution record for building and validating the local Windows x64 fork sidecar artifact from `upstream/opencode` commit `5a259e60eb27d570874a9a44c06c82829b2db093`, including replay metadata provenance, hashes, resolver override proof, publication steps, and live-overflow limitation |
| `plans/2026-04-27-one-step-dev-sidecar-workflow-lock-plan.md` | Doc-only execution record for locking the future one-step smart-cached sample-host dev sidecar workflow without implementing it yet |
| `plans/2026-04-27-one-step-dev-sidecar-workflow-implementation-plan.md` | Implementation record for the sample-host Debug build target and `scripts/ensure-opencode-dev-sidecar.ps1` smart cache/build/copy/stamp workflow for current-RID dev sidecars |
| `plans/2026-04-27-custom-sidecar-only-lock-plan.md` | Active implementation record for removing official sidecar fallback, adding custom sidecar identity/provenance barriers, and updating docs/tests |
| `plans/2026-04-27-deknot-closure-implementation-plan.md` | Historical coordinating ledger for the pre-route-boundary code-reduction and locked-in incomplete work closure pass; superseded for current route-boundary truth by the route-first plan and post-route gap check |
| `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` | Active implementation ledger for the route-first `GET /session/{sessionID}/turns` upstream/runtime seam, current-RID sidecar proof, fail-closed runtime/control consumption, and local reconstruction cleanup |
| `plans/2026-04-28-post-route-boundary-gap-check-plan.md` | Current post-route-boundary implementation gap check recording that `/turns` is closed for the current-RID dev slice while other route-first, validation, release, API, docs, sample, accessibility, and compatibility gaps remain |
| `plans/2026-04-27-sidecar-external-path-cleanup-lock-plan.md` | Historical cleanup lock for the exact preserved sidecar artifact and runtime cache paths; superseded as live cleanup debt by `plans/2026-04-27-external-write-boundary-lock-plan.md` after both exact paths were checked and found absent |
| `plans/2026-04-22-remaining-work-replan.md` | Superseded checkpoint plan that carried the repo through work pieces 1-3 |
| `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md` | Active structured forward plan after work pieces 1-3 |
| `plans/2026-04-22-opencode-avalonia-control-first-plan.md` | Broader structured product roadmap |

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
